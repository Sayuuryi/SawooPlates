using System.IO;
using Dalamud.Interface.ImGuiNotification;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using SawooPlates.Config;
using SawooPlates.PortraitEditor.Enums;
using SawooPlates.PortraitEditor.Services;
using SawooPlates.PortraitEditor.Windows;
using SawooPlates.PortraitEditor.Windows.Overlays;

namespace SawooPlates.Capture;

/// <summary>What can be done with a captured portrait: save, apply, copy.</summary>
public sealed class PortraitActions(
    IPluginLog log,
    IFramework framework,
    PluginConfig pluginConfig,
    TextService textService,
    CaptureService captureService,
    ClipboardService clipboardService,
    BannerService bannerService,
    ThumbnailService presetThumbnails,
    MenuBarState menuBarState,
    MenuBar menuBar,
    WindowHandoff handoff)
{
    public const string CapturedTagName = "Saved";

    public void CopyCode(PortraitPresetData preset, string? who = null)
    {
        _ = framework.Run(async () =>
        {
            await clipboardService.SetClipboardPortraitPreset(preset).ConfigureAwait(false);

            captureService.Notify(who == null
                ? textService.Translate("SawooPlates.Notification.CodeCopied")
                : textService.Translate("SawooPlates.Notification.CodeCopiedFrom", who));
        });
    }

    /// <summary>Saves a capture into the Preset Browser. Returns the new preset.</summary>
    public SavedPreset SaveAsPreset(CapturedPortrait capture, string name)
    {
        var config = pluginConfig.PortraitEditor;

        // the same portrait and plate design saved before: reuse it
        var code = capture.Preset.ToExportedString();
        var existing = config.Presets.FirstOrDefault(p => p.Preset?.ToExportedString() == code && SamePlate(p.Plate, capture.Plate));
        if (existing != null)
        {
            if (existing.Gear is not { Count: > 0 } && capture.Gear.Count > 0)
            {
                existing.Gear = [.. capture.Gear];
                pluginConfig.Save();
            }

            captureService.Notify($"Already saved as \"{existing.Name}\".");
            return existing;
        }

        var tag = config.PresetTags.FirstOrDefault(t => t.Name == CapturedTagName);
        if (tag == null)
        {
            tag = new SavedPresetTag(CapturedTagName);
            config.PresetTags.Add(tag);
        }

        var preset = new SavedPreset(Guid.CreateVersion7(), name.Trim(), capture.Preset with { }, [tag.Id]) { Plate = capture.Plate, Gear = capture.Gear.Count > 0 ? [.. capture.Gear] : null };

        var source = captureService.GetImagePath(capture.Id);
        if (File.Exists(source))
        {
            try
            {
                File.Copy(source, presetThumbnails.GetPortraitThumbnailPath(preset.Id), true);
            }
            catch (Exception ex)
            {
                log.Warning(ex, "Could not copy capture image to the preset");
            }
        }

        config.Presets.Insert(0, preset);
        pluginConfig.Save();

        captureService.Notify(textService.Translate("SawooPlates.Notification.SavedAsPreset", preset.Name));
        return preset;
    }

    private static bool SamePlate(PlateDesignData? a, PlateDesignData? b)
    {
        if (a == null || b == null)
            return a == b;

        return PlateStyleCode.SameDesign(a, b);
    }

    /// <summary>True when the Portrait Editor is open and a portrait can be applied to it.</summary>
    public unsafe bool CanApply
    {
        get
        {
            var agent = AgentBannerEditor.Instance();
            return agent != null && agent->EditorState != null && AddonUtil.IsAddonOpen(AgentId.BannerEditor);
        }
    }

    /// <summary>True when a portrait can be applied now, or the Portrait Editor can be opened for your current gearset first.</summary>
    public unsafe bool CanApplyOrOpen
    {
        get
        {
            if (CanApply)
                return true;

            var gearsets = RaptureGearsetModule.Instance();
            return gearsets != null && gearsets->IsValidGearset(gearsets->CurrentGearsetIndex);
        }
    }

    /// <summary>A gear set, for picking whose portrait to change.</summary>
    public readonly record struct Gearset(int Id, string Name, byte JobId, bool Current);

    /// <summary>Your gear sets in the game's order. Framework thread.</summary>
    public unsafe List<Gearset> Gearsets()
    {
        var list = new List<Gearset>();
        var module = RaptureGearsetModule.Instance();
        if (module == null)
            return list;

        for (var i = 0; i < 100; i++)
        {
            if (!module->IsValidGearset(i))
                continue;

            var entry = module->GetGearset(i);
            if (entry != null)
                list.Add(new Gearset(i, entry->NameString, entry->ClassJob, i == module->CurrentGearsetIndex));
        }

        return list;
    }

    /// <summary>The editor is open and its character has loaded, so an import isn't overwritten by the editor's own load.</summary>
    private unsafe bool EditorReady
    {
        get
        {
            if (!CanApply)
                return false;

            var agent = AgentBannerEditor.Instance();
            return agent->IsAddonReady() && agent->EditorState->CharaView != null && agent->EditorState->CharaView->CharaViewPortraitCharacterLoaded;
        }
    }

    /// <summary>Import flags for a capture: everything except fields the source did not store.</summary>
    public static ImportFlags GetImportFlags(CapturedPortrait capture)
    {
        var flags = ImportFlags.All;
        if (!capture.FrameKnown)
            flags &= ~ImportFlags.BannerFrame;
        if (!capture.DecorationKnown)
            flags &= ~ImportFlags.BannerDecoration;
        return flags;
    }

    /// <summary>Applies a capture to the open Portrait Editor (see <see cref="Apply(PortraitPresetData, ImportFlags)"/>).</summary>
    public void Apply(CapturedPortrait capture, bool? choose = null)
        => Apply(capture.Preset, GetImportFlags(capture), choose);

    /// <summary>
    /// Applies a preset to the Portrait Editor, opening it first when it's closed: for <paramref name="gearset"/>,
    /// or for your current gear set (the portrait your Adventurer Plate shows) when none is given.
    /// With <paramref name="choose"/> (or Ctrl held) it opens Advanced Import so the user picks the fields.
    /// </summary>
    public void Apply(PortraitPresetData preset, ImportFlags flags = ImportFlags.All, bool? choose = null, int? gearset = null)
    {
        var pick = choose ?? ImGui.GetIO().KeyCtrl;
        if (pick && !pluginConfig.EnablePortraitEditorTools)
        {
            captureService.Notify("Choosing parts needs the Portrait Editor tools. Turn them on in Settings.", NotificationType.Warning);
            return;
        }

        if (CanApply)
        {
            framework.RunOnFrameworkThread(() => ApplyWhenReady(preset, flags, pick, DateTime.UtcNow.AddSeconds(10)));
            return;
        }

        framework.RunOnFrameworkThread(() =>
        {
            log.Information("Apply: opening the Portrait Editor for gear set {gearset}", gearset?.ToString() ?? "current");
            if (!OpenEditor(gearset, fallback: false))
            {
                captureService.Notify(textService.Translate("SawooPlates.Notification.OpenEditorFirst"), NotificationType.Warning);
                return;
            }

            handoff.StepAside(() => CanApply);
            WaitForEditor(preset, flags, pick, gearset, DateTime.UtcNow, triedFallback: false);
        });
    }

    /// <summary>The game's own way first; when that opens nothing, the Portrait Editor's own entry point.</summary>
    private unsafe bool OpenEditor(int? gearset, bool fallback)
    {
        var gearsets = RaptureGearsetModule.Instance();
        if (gearsets == null)
            return false;

        var id = gearset ?? gearsets->CurrentGearsetIndex;
        if (!gearsets->IsValidGearset(id))
            return false;

        if (!fallback)
        {
            var agent = AgentGearSet.Instance();
            if (agent == null)
                return false;

            agent->OpenBannerEditorForGearset(id);
            return true;
        }

        // the editor counts only enabled gear sets
        for (var enabled = 0; enabled < 100; enabled++)
        {
            if (gearsets->ResolveIdFromEnabledIndex((byte)enabled) != id)
                continue;

            var editor = AgentBannerEditor.Instance();
            if (editor == null)
                return false;

            editor->OpenForGearset(enabled);
            return true;
        }

        return false;
    }

    /// <summary>Waits for the editor window; tries the other way to open it once, then gives up quickly so the window comes back.</summary>
    private void WaitForEditor(PortraitPresetData preset, ImportFlags flags, bool pick, int? gearset, DateTime started, bool triedFallback)
    {
        if (CanApply)
        {
            log.Information("Apply: Portrait Editor is open");
            ApplyWhenReady(preset, flags, pick, DateTime.UtcNow.AddSeconds(10));
            return;
        }

        var waited = DateTime.UtcNow - started;
        if (!triedFallback && waited > TimeSpan.FromSeconds(1.5))
        {
            log.Information("Apply: the editor didn't open, trying its own entry point");
            OpenEditor(gearset, fallback: true);
            triedFallback = true;
        }
        else if (waited > TimeSpan.FromSeconds(4))
        {
            log.Warning("Apply: the Portrait Editor didn't open");
            handoff.Restore();
            captureService.Notify("The Portrait Editor didn't open (it can't while in combat or in some duties). Nothing was changed.", NotificationType.Warning);
            return;
        }

        _ = framework.RunOnTick(() => WaitForEditor(preset, flags, pick, gearset, started, triedFallback), TimeSpan.FromMilliseconds(200));
    }

    private void ApplyWhenReady(PortraitPresetData preset, ImportFlags flags, bool pick, DateTime giveUpAt)
    {
        // choosing parts happens in the menu bar's Advanced Import, so that has to be there too
        if (EditorReady && (!pick || menuBar.IsOpen))
        {
            // give the editor a moment to finish setting up before changing it
            _ = framework.RunOnTick(() =>
            {
                if (CanApply)
                    ApplyNow(preset, flags, pick, attempt: 1);
            }, TimeSpan.FromMilliseconds(600));
            return;
        }

        if (!CanApply || DateTime.UtcNow > giveUpAt)
        {
            log.Warning("Apply: the Portrait Editor wasn't ready (open: {open})", CanApply);
            captureService.Notify("The Portrait Editor didn't finish loading. Nothing was changed; try again.", NotificationType.Warning);
            return;
        }

        _ = framework.RunOnTick(() => ApplyWhenReady(preset, flags, pick, giveUpAt), TimeSpan.FromMilliseconds(200));
    }

    private void ApplyNow(PortraitPresetData preset, ImportFlags flags, bool pick, int attempt)
    {
        // pick which parts to take; otherwise apply everything right away
        if (pick)
        {
            log.Information("Apply: opening Advanced Import");
            clipboardService.ClipboardPreset = preset;
            clipboardService.CurrentImportFlags = flags;
            menuBarState.OpenOverlay<AdvancedImportOverlay>();
            return;
        }

        var skipped = bannerService.ImportPresetToState(preset, flags);
        log.Information("Apply: applied (attempt {attempt}, left out: {skipped})", attempt, skipped.Count == 0 ? "nothing" : string.Join(", ", skipped));

        // the editor can still be loading the saved portrait and put it back over ours: check, and apply again if so
        _ = framework.RunOnTick(() =>
        {
            if (!CanApply)
                return;

            if (Took(preset, flags, skipped))
            {
                if (skipped.Count == 0)
                    captureService.Notify("Applied to your portrait. Press Save in the Portrait Editor to keep it.");
                else
                    captureService.Notify($"Applied without the {string.Join(", ", skipped)}: not available for this gear set, so yours stay. Press Save to keep it.",
                        NotificationType.Warning);
                return;
            }

            if (attempt < 4)
            {
                log.Information("Apply: the editor changed it back, applying again");
                ApplyNow(preset, flags, pick: false, attempt + 1);
            }
            else
            {
                log.Warning("Apply: the editor kept its own portrait after {attempts} tries", attempt);
                captureService.Notify("The Portrait Editor didn't take the portrait. Try Apply again.", NotificationType.Warning);
            }
        }, TimeSpan.FromMilliseconds(700));
    }

    private static bool Near(HalfVec2 a, HalfVec2 b) => Math.Abs((float)a.X - (float)b.X) < 0.02f && Math.Abs((float)a.Y - (float)b.Y) < 0.02f;

    /// <summary>True when the editor shows what was applied (parts that were left out don't count).</summary>
    private bool Took(PortraitPresetData preset, ImportFlags flags, List<string> skipped)
    {
        var now = SawooPlates.PortraitEditor.PortraitPresetExtensions.FromState();

        bool Same(ImportFlags flag, string part, bool equal) => !flags.HasFlag(flag) || skipped.Contains(part) || equal;

        // 0 means the code doesn't have that part, so it was left alone
        return Same(ImportFlags.BannerBg, "background", preset.BannerBg == 0 || now.BannerBg == preset.BannerBg)
               && Same(ImportFlags.BannerFrame, "frame", preset.BannerFrame == 0 || now.BannerFrame == preset.BannerFrame)
               && Same(ImportFlags.BannerDecoration, "accent", preset.BannerDecoration == 0 || now.BannerDecoration == preset.BannerDecoration)
               && Same(ImportFlags.BannerTimeline, "pose", preset.BannerTimeline == 0 || now.BannerTimeline == preset.BannerTimeline)
               && Same(ImportFlags.Expression, "expression", now.Expression == preset.Expression)
               // a new pose loads its animation a moment later and can start it over, turning the character away from the camera
               // (checked as "not back at the start", since a playing animation moves on by itself)
               && Same(ImportFlags.AnimationProgress, "pose", preset.AnimationProgress < 1f || now.AnimationProgress >= 0.5f)
               && Same(ImportFlags.HeadDirection, string.Empty, Near(now.HeadDirection, preset.HeadDirection))
               && Same(ImportFlags.EyeDirection, string.Empty, Near(now.EyeDirection, preset.EyeDirection))
               && Same(ImportFlags.CameraZoom, string.Empty, now.CameraZoom == preset.CameraZoom)
               && Same(ImportFlags.ImageRotation, string.Empty, now.ImageRotation == preset.ImageRotation);
    }

    /// <summary>Deletes a preset from the Preset Browser together with its thumbnail.</summary>
    public void DeletePreset(SavedPreset preset)
    {
        try
        {
            var path = presetThumbnails.GetPortraitThumbnailPath(preset.Id);
            if (File.Exists(path))
                File.Delete(path);
            presetThumbnails.Invalidate(preset.Id);
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Could not delete thumbnail of preset {id}", preset.Id);
        }

        pluginConfig.PortraitEditor.Presets.Remove(preset);
        pluginConfig.Save();
    }
}
