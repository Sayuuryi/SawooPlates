using System.IO;
using System.Text;
using System.Threading.Tasks;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using SawooPlates.Config;
using SawooPlates.PortraitEditor;
using SawooPlates.PortraitEditor.Services;
using SawooPlates.PortraitEditor.Utils;

namespace SawooPlates.Capture;

/// <summary>
/// Codes and JSON files to share portraits and plate designs, in the formats ffxivcharacrad.xyz
/// uses: portrait code (HTPS), plate style code (CCTC) and the JSON document with both.
/// </summary>
public sealed class ShareService(
    IPluginLog log,
    IFramework framework,
    PluginConfig pluginConfig,
    ExcelService excel,
    BannerService bannerService,
    ClipboardService clipboard,
    CaptureService captureService,
    CharaCardSource charaCard,
    PortraitActions actions,
    PlateImageService plateImages)
{
    public string ExportFolder => string.IsNullOrWhiteSpace(pluginConfig.ExportFolder)
        ? Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SawooPlates")
        : pluginConfig.ExportFolder;

    // ---- what's on the clipboard

    public SharedCode? Clipboard => clipboard.ClipboardCode;

    /// <summary>Reads the Windows clipboard again and says what was found.</summary>
    public void ReadClipboard(bool tell = true)
    {
        _ = framework.Run(async () =>
        {
            var code = await clipboard.ReadClipboard().ConfigureAwait(false);
            if (!tell)
                return;

            if (code == null)
                captureService.Notify("No portrait or plate code on the clipboard.", NotificationType.Info);
            else
                captureService.Notify($"Clipboard: {Describe(code)}.", NotificationType.Info);
        });
    }

    public static string Describe(SharedCode code) => (code.Portrait, code.Plate) switch
    {
        (not null, not null) => "portrait and plate design",
        (not null, null) => "portrait",
        _ => "plate design",
    };

    // ---- your own portrait and plate

    /// <summary>The portrait in your open Portrait Editor, or null when it's closed. Framework thread.</summary>
    public PortraitPresetData? EditorPortrait() => actions.CanApply ? PortraitPresetExtensions.FromState() : null;

    /// <summary>True while your own Adventurer Plate is open.</summary>
    public unsafe bool OwnPlateOpen
    {
        get
        {
            var agent = AgentCharaCard.Instance();
            return agent != null && agent->Data != null && agent->Data->CanEdit && AddonUtil.IsAddonOpen(CharaCardSource.AddonName);
        }
    }

    /// <summary>Your open Adventurer Plate (portrait and design), without keeping it in Recent. Null when it isn't open.</summary>
    public CapturedPortrait? OwnPlate() => OwnPlateOpen ? charaCard.ReadOpen() : null;

    public void NotReady()
        => captureService.Notify("Your plate hasn't finished loading. Try again in a moment.", NotificationType.Warning);

    /// <summary>Opens your own Adventurer Plate.</summary>
    public unsafe void OpenOwnPlate()
    {
        framework.RunOnFrameworkThread(() =>
        {
            var control = FFXIVClientStructs.FFXIV.Client.Game.Control.Control.Instance();
            var agent = AgentCharaCard.Instance();
            if (control == null || control->LocalPlayer == null || agent == null)
            {
                captureService.Notify("Your Adventurer Plate can't be opened right now.", NotificationType.Warning);
                return;
            }

            agent->OpenCharaCard((FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject*)control->LocalPlayer);
        });
    }

    // ---- copying

    public void CopyPortraitCode(PortraitPresetData preset, string? who = null) => actions.CopyCode(preset, who);

    public void CopyPlateCode(PlateDesignData plate)
        => Copy(PlateStyleCode.ToExportedString(plate, ComponentOf), "Plate style code copied. Paste it on ffxivcharacrad.xyz or in another Sawoo Plates.");

    public void CopyDocument(PortraitPresetData? portrait, PlateDesignData? plate, byte jobId = 0)
        => Copy(Document(portrait, plate, jobId), "JSON copied. Paste it on ffxivcharacrad.xyz to fill in a new post.");

    private void Copy(string text, string done)
    {
        _ = framework.Run(async () =>
        {
            if (await clipboard.SetClipboardText(text).ConfigureAwait(false))
                captureService.Notify(done);
            else
                captureService.Notify("Couldn't copy to the clipboard. Try again.", NotificationType.Warning);
        });
    }

    // ---- pictures

    /// <summary>
    /// Builds the picture of the plate (or of the portrait alone when <paramref name="plate"/> is null) and copies it,
    /// or saves it as PNG when <paramref name="save"/> is set. <paramref name="loadPortrait"/> runs in the background;
    /// its image is disposed afterwards.
    /// </summary>
    public void ExportImage(PlateDesignData? plate, PortraitPresetData preset, Func<BgraImage?> loadPortrait, bool save, string name,
        bool frameKnown = true, bool decorationKnown = true)
    {
        var what = plate != null ? "Plate" : "Portrait";
        _ = Task.Run(async () =>
        {
            using var portrait = SafeLoad(loadPortrait);
            using var image = plateImages.Build(plate, preset, portrait, frameKnown, decorationKnown);
            if (image == null)
            {
                captureService.Notify($"Couldn't make the {what.ToLowerInvariant()} picture.", NotificationType.Error);
                return;
            }

            if (save)
            {
                try
                {
                    Directory.CreateDirectory(ExportFolder);
                    var path = Path.Join(ExportFolder, $"{SafeName(name)}-{DateTime.Now:yyyyMMdd-HHmmss}.png");
                    image.SaveAsPng(path);
                    captureService.Notify($"Saved {Path.GetFileName(path)}.");
                }
                catch (Exception ex)
                {
                    log.Warning(ex, "Could not save the picture");
                    captureService.Notify($"Couldn't save the picture: {ex.Message}", NotificationType.Error);
                }

                return;
            }

            await clipboard.SetClipboardImage(image).ConfigureAwait(false);
            captureService.Notify($"{what} picture copied. Press Ctrl+V on ffxivcharacrad.xyz to upload it.");
        });
    }

    /// <summary>A saved portrait image (from Recent or Presets), or nothing when the file isn't there.</summary>
    public static Func<BgraImage?> FromFile(string path) => () => File.Exists(path) ? BgraImage.FromFile(path) : null;

    /// <summary>Your open Adventurer Plate's portrait, taken now (draw thread), or null.</summary>
    public Func<BgraImage?> FromOpenPlate()
    {
        var image = charaCard.GrabOpenImage();
        return () => image;
    }

    /// <summary>The character in your open Portrait Editor, taken now, or null.</summary>
    public Func<BgraImage?> FromEditor()
    {
        var image = bannerService.GetCurrentCharaViewImage();
        return () => image;
    }

    private BgraImage? SafeLoad(Func<BgraImage?> load)
    {
        try
        {
            return load();
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Could not load the portrait image");
            return null;
        }
    }

    // ---- files

    /// <summary>Saves the JSON document in the export folder. Returns the file, or null when it failed.</summary>
    public string? SaveDocument(PortraitPresetData? portrait, PlateDesignData? plate, string name, byte jobId = 0)
    {
        try
        {
            Directory.CreateDirectory(ExportFolder);
            var path = Path.Join(ExportFolder, $"{SafeName(name)}-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.WriteAllText(path, Document(portrait, plate, jobId), new UTF8Encoding(false));
            captureService.Notify($"Saved {Path.GetFileName(path)}.");
            return path;
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Could not save the JSON file");
            captureService.Notify($"Couldn't save the file: {ex.Message}", NotificationType.Error);
            return null;
        }
    }

    public void OpenExportFolder()
    {
        try
        {
            Directory.CreateDirectory(ExportFolder);
            Util.OpenLink(ExportFolder);
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Could not open the export folder");
        }
    }

    private static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return clean.Length == 0 ? "plate" : clean[..Math.Min(clean.Length, 60)];
    }

    // ---- the document

    private string Document(PortraitPresetData? portrait, PlateDesignData? plate, byte jobId)
        => SharedDocument.Write(portrait, plate, jobId, Name, componentOf: ComponentOf);

    /// <summary>The type of a plate decoration, so codes keep each one in its own slot.</summary>
    private byte ComponentOf(ushort id) => excel.TryGetRow<CharaCardDecoration>(id, out var row) ? row.Component : (byte)0;

    /// <summary>Game names for the JSON document, in the client's language.</summary>
    private string? Name(ShareName kind, uint id)
    {
        string? text = kind switch
        {
            ShareName.ClassJob => excel.TryGetRow<ClassJob>(id, out var job) ? job.Name.ExtractText() : null,
            ShareName.Background => excel.TryGetRow<BannerBg>(id, out var bg) ? bg.Name.ExtractText() : null,
            ShareName.Frame => excel.TryGetRow<BannerFrame>(id, out var frame) ? frame.Name.ExtractText() : null,
            ShareName.Decoration => excel.TryGetRow<BannerDecoration>(id, out var deco) ? deco.Name.ExtractText() : null,
            ShareName.Pose => bannerService.GetBannerTimelineName(id),
            ShareName.Expression => excel.TryGetRow<BannerFacial>(id, out var facial) && excel.TryGetRow<Emote>(facial.Emote.RowId, out var emote)
                ? emote.Name.ExtractText()
                : null,
            ShareName.BasePlate => excel.TryGetRow<CharaCardBase>(id, out var basePlate) ? basePlate.Name.ExtractText() : null,
            ShareName.TopBorder or ShareName.BottomBorder => excel.TryGetRow<CharaCardHeader>(id, out var header) ? header.Name.ExtractText() : null,
            ShareName.PlateDecoration => excel.TryGetRow<CharaCardDecoration>(id, out var plateDeco) ? plateDeco.Name.ExtractText() : null,
            _ => null,
        };

        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
