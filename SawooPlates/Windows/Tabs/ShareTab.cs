using Dalamud.Utility;
using SawooPlates.Capture;
using SawooPlates.PortraitEditor.Enums;

namespace SawooPlates.Windows.Tabs;

/// <summary>
/// Share page: what's on the clipboard (portrait code, plate style code, JSON or the site's summary) with
/// buttons to use it, and your own portrait and plate as codes and JSON for ffxivcharacrad.xyz.
/// </summary>
public sealed class ShareTab(
    ShareService share,
    PortraitActions actions,
    ApplyControls applyControls,
    PlateItems plateItems,
    PlateRenderer plateRenderer,
    PresetDetailPanel portraitPanel,
    CaptureThumbnailService thumbnails,
    CaptureService captures,
    ITextureProvider textures,
    ExcelService excel)
{
    public const string Site = "https://www.ffxivcharacrad.xyz/";

    private const string SavePopup = "Save as preset##ShareSave";

    private bool _readOnce;
    private bool _showPreview;
    private bool _openSave;
    private string _saveName = string.Empty;
    private SharedCode? _saveTarget;

    public void Draw()
    {
        // the game only notices copies made while it's in front: read once when the page opens
        if (!_readOnce)
        {
            _readOnce = true;
            share.ReadClipboard(tell: false);
        }

        // two tabs, so neither gets too long: what came in, and what goes out
        using (var tabs = ImRaii.TabBar("##ShareTabs"))
        {
            if (tabs)
            {
                using (var tab = ImRaii.TabItem("Clipboard"))
                {
                    if (tab)
                        Scroll("Clipboard", DrawClipboard);
                }

                var flags = _showPreview ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
                _showPreview = false;
                using (var tab = ImRaii.TabItem("Preview", flags))
                {
                    if (tab)
                        Scroll("Preview", DrawCompare);
                }

                using (var tab = ImRaii.TabItem("Export"))
                {
                    if (tab)
                    {
                        Scroll("Export", () =>
                        {
                            DrawOwnPortrait();
                            DrawOwnPlate();
                            DrawFiles();
                        });
                    }
                }
            }
        }

        DrawSavePopup();
    }

    private static void Scroll(string id, Action draw)
    {
        ImGui.Spacing();
        using var child = ImRaii.Child($"##Share{id}");
        if (child)
            draw();
    }

    /// <summary>Called when the page is left, so it reads the clipboard again next time.</summary>
    public void OnHidden() => _readOnce = false;

    private void DrawClipboard()
    {
        var code = share.Clipboard;
        using (Ui.Card("Clipboard", "Clipboard", FontAwesomeIcon.Clipboard, code == null ? "nothing to use" : ShareService.Describe(code)))
            DrawClipboardActions(code);

        if (code != null)
            DrawParts(code);
    }

    private void DrawClipboardActions(SharedCode? code)
    {
        // what's there, as chips on one line
        Ui.Chip("Portrait code", code?.Portrait != null, FontAwesomeIcon.UserCircle);
        ImGui.SameLine(0, 6 * Ui.Scale);
        Ui.Chip("Plate style code", code?.Plate != null, FontAwesomeIcon.IdCard);
        if (code != null)
        {
            ImGui.SameLine(0, 6 * Ui.Scale);
            Ui.Chip(code.Kind switch
            {
                SharedCodeKind.Document => "JSON",
                SharedCodeKind.Text => "Summary text",
                _ => "Code",
            }, false);
        }

        ImGui.Spacing();

        if (code == null)
        {
            using (ImRaii.PushColor(ImGuiCol.Text, Ui.Dim))
            using (ImRaii.TextWrapPos(0))
                ImGui.TextUnformatted("Copy a portrait code (HTPS), a plate style code (CCTC), or the summary or JSON of a plate on ffxivcharacrad.xyz.");

            ImGui.Spacing();
            DrawReadAgain();
            ImGui.SameLine();
            if (Ui.Button(FontAwesomeIcon.Globe, "Open ffxivcharacrad.xyz"))
                Util.OpenLink(Site);
            return;
        }

        var preset = code.Portrait;
        var plate = code.Plate;
        var previewPreset = preset ?? captures.Own?.Preset ?? new PortraitPresetData();
        var imageId = OwnImage;
        Action<PlateDesignData, float> preview = (design, width) => plateRenderer.Draw(design, previewPreset, thumbnails, imageId, width);

        // first row: use all of it
        if (preset != null)
        {
            applyControls.DrawPortrait(preset, ImportFlags.All, label: "Apply clipboard portrait");
            ImGui.SameLine();
        }

        if (plate != null)
        {
            applyControls.DrawPlate(plate, preset, preview, "Clipboard", label: "Use clipboard plate style");
            ImGui.SameLine();
        }

        if (Ui.Button(FontAwesomeIcon.Save, "Save as preset", preset == null,
                preset == null ? "Only a portrait can be saved as a preset." : "Keeps it in Presets, with the plate design when there is one."))
        {
            _saveTarget = code;
            _saveName = code.Source is { Length: > 0 } source && source != SharedDocument.DefaultSource ? source : $"Shared {DateTime.Now:d MMM HH:mm}";
            _openSave = true;
        }

        // second row: only some parts, the preview, and reading again
        if (preset != null)
        {
            if (Ui.Button(FontAwesomeIcon.ListUl, "Choose portrait parts...", !actions.CanApplyOrOpen,
                    "Pick what to take: background, frame, accent, pose, expression, camera, lighting..."))
                actions.Apply(preset, ImportFlags.All, choose: true);
            ImGui.SameLine();
        }

        if (plate != null)
        {
            if (Ui.Button(FontAwesomeIcon.ListUl, "Choose plate parts...", tooltip: "Pick which rows to use: base plate, borders, backing, pattern, frames, accent."))
                applyControls.ChoosePlateParts(plate, preset, preview, "Clipboard");
            ImGui.SameLine();
        }

        if (Ui.Button(FontAwesomeIcon.Eye, "Preview", tooltip: "Your plate now next to the same plate with this code."))
            _showPreview = true;

        ImGui.SameLine();
        DrawReadAgain();
    }

    private void DrawReadAgain()
    {
        if (Ui.Button(FontAwesomeIcon.Sync, "Read again", tooltip: "Reads the clipboard again, for codes copied while the game was in the background."))
            share.ReadClipboard();
    }

    /// <summary>Every part in the code with whether you have it, like in Recent and Presets, then camera and lighting.</summary>
    private void DrawParts(SharedCode code)
    {
        var preset = code.Portrait ?? new PortraitPresetData();
        var hasPortrait = code.Portrait != null;
        var capture = new CapturedPortrait { Preset = preset, Plate = code.Plate, JobId = code.ClassJobId };

        Ui.Section("Parts", code.Plate != null ? "plate design" : "portrait");

        // the job, when a JSON document says it
        if (code.ClassJobId != 0 && excel.TryGetRow<ClassJob>(code.ClassJobId, out var job))
        {
            Ui.JobIcon(textures, code.ClassJobId, ImGui.GetTextLineHeight() * 1.3f);
            ImGui.SameLine(0, 6 * Ui.Scale);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(job.Name.ExtractText());
        }

        plateItems.DrawStatus(capture, includePortrait: hasPortrait);
        ImGui.Spacing();
        plateItems.Draw(capture, preset, showGearNote: false, includePortrait: hasPortrait);

        if (hasPortrait)
        {
            Ui.Section("Camera and lighting");
            portraitPanel.DrawValues(preset);
        }

        ImGui.Dummy(new Vector2(0, 10 * Ui.Scale));
    }

    /// <summary>Your character, when your own plate was opened once; otherwise an empty portrait slot.</summary>
    private Guid OwnImage => captures.HasOwnImage ? CaptureService.OwnImageId : Guid.Empty;

    /// <summary>Your plate now, and the same plate with the code on it, side by side and large.</summary>
    private void DrawCompare()
    {
        var code = share.Clipboard;
        if (code == null)
        {
            using (Ui.Card("PreviewEmpty", "Preview", FontAwesomeIcon.Eye, "nothing on the clipboard"))
            {
                DrawReadAgain();
                ImGui.SameLine();
                if (Ui.Button(FontAwesomeIcon.Globe, "Open ffxivcharacrad.xyz"))
                    Util.OpenLink(Site);
            }

            return;
        }

        var own = captures.Own;
        var imageId = OwnImage;

        // the code changes the portrait, the plate, or both; whatever it leaves alone stays yours
        var nowPreset = own?.Preset;
        var nowPlate = own?.Plate;
        var newPreset = code.Portrait ?? nowPreset ?? new PortraitPresetData();
        var newPlate = code.Plate ?? (code.Portrait != null ? nowPlate : null);
        var showPlates = newPlate != null;

        if (own == null || imageId == Guid.Empty)
        {
            using (Ui.Card("PreviewMe", "Your character", FontAwesomeIcon.User, "not loaded yet"))
            {
                if (Ui.AccentButton(FontAwesomeIcon.IdCard, "Open my plate", tooltip: "Your character and plate show up in the preview once your plate has been opened."))
                    share.OpenOwnPlate();
            }
        }

        var gap = 16 * Ui.Scale;
        var avail = ImGui.GetContentRegionAvail().X;
        var sideBySide = nowPreset != null && (avail - gap) / 2 >= (showPlates ? 360 : 220) * Ui.Scale;

        void Draw(PortraitPresetData preset, PlateDesignData? plate, float width)
        {
            if (showPlates && plate != null)
                plateRenderer.DrawFitted(plate, preset, thumbnails, imageId, width);
            else
                portraitPanel.DrawPortrait(preset, thumbnails, imageId, Math.Min(width / 0.6f, 560 * Ui.Scale)); // portraits are 3:5
        }

        if (nowPreset == null)
        {
            Ui.Section("With the code");
            Draw(newPreset, newPlate, avail);
            return;
        }

        if (sideBySide)
        {
            using var table = ImRaii.Table("##Compare", 2, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.NoPadOuterX);
            if (!table)
                return;

            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            Ui.Section("Now");
            Draw(nowPreset, nowPlate, ImGui.GetContentRegionAvail().X);

            ImGui.TableNextColumn();
            Ui.Section("With the code");
            Draw(newPreset, newPlate, ImGui.GetContentRegionAvail().X);
        }
        else
        {
            Ui.Section("Now");
            Draw(nowPreset, nowPlate, avail);
            Ui.Section("With the code");
            Draw(newPreset, newPlate, avail);
        }

        ImGui.Dummy(new Vector2(0, 10 * Ui.Scale));
    }

    private void DrawOwnPortrait()
    {
        var preset = share.EditorPortrait();
        using var card = Ui.Card("OwnPortrait", "My portrait", FontAwesomeIcon.UserEdit, preset == null ? "open your Portrait Editor" : "from the Portrait Editor");

        if (preset == null)
        {
            ImGui.TextColored(Ui.Dim, "Open your Portrait Editor to copy the portrait you're making.");
            return;
        }

        if (Ui.AccentButton(FontAwesomeIcon.Copy, "Copy portrait code", tooltip: "HTPS code, as on ffxivcharacrad.xyz."))
            share.CopyPortraitCode(preset);

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.FileCode, "Copy JSON", tooltip: "Portrait code with every value and its name, to post on ffxivcharacrad.xyz."))
            share.CopyDocument(preset, null);

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.FileDownload, "Save JSON"))
            share.SaveDocument(preset, null, "portrait");

        if (Ui.Button(FontAwesomeIcon.Image, "Copy portrait picture", tooltip: "The portrait as it looks now, with frame and accent. Paste it on ffxivcharacrad.xyz with Ctrl+V."))
            share.ExportImage(null, preset, share.FromEditor(), save: false, "portrait");

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.FileImage, "Save portrait picture (PNG)"))
            share.ExportImage(null, preset, share.FromEditor(), save: true, "portrait");
    }

    private void DrawOwnPlate()
    {
        var open = share.OwnPlateOpen;
        using var card = Ui.Card("OwnPlate", "My Adventurer Plate", FontAwesomeIcon.IdCard, open ? "open" : "closed");

        if (!open)
        {
            ImGui.TextColored(Ui.Dim, "Open your Adventurer Plate to copy its design and portrait.");
            ImGui.Spacing();
            if (Ui.Button(FontAwesomeIcon.IdCard, "Open my plate"))
                share.OpenOwnPlate();
            return;
        }

        // read on click: the plate can change while it's open
        if (Ui.AccentButton(FontAwesomeIcon.Copy, "Copy plate style code", tooltip: "CCTC code, as on ffxivcharacrad.xyz.") && Read() is { Plate: { } plate })
            share.CopyPlateCode(plate);

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.UserCircle, "Copy portrait code") && Read() is { } forPortrait)
            share.CopyPortraitCode(forPortrait.Preset);

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.FileCode, "Copy JSON", tooltip: "Portrait and plate design together.") && Read() is { } both)
            share.CopyDocument(both.Preset, both.Plate, both.JobId);

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.FileDownload, "Save JSON") && Read() is { } toSave)
            share.SaveDocument(toSave.Preset, toSave.Plate, toSave.Name, toSave.JobId);

        if (Ui.Button(FontAwesomeIcon.Image, "Copy plate picture", tooltip: "Your plate with your character, transparent around it. Paste it on ffxivcharacrad.xyz with Ctrl+V.")
            && Read() is { } toCopy)
            share.ExportImage(toCopy.Plate, toCopy.Preset, share.FromOpenPlate(), save: false, toCopy.Name);

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.FileImage, "Save plate picture (PNG)") && Read() is { } toPng)
            share.ExportImage(toPng.Plate, toPng.Preset, share.FromOpenPlate(), save: true, toPng.Name);
    }

    private CapturedPortrait? Read()
    {
        var plate = share.OwnPlate();
        if (plate == null)
            share.NotReady();
        return plate;
    }

    private void DrawFiles()
    {
        using var card = Ui.Card("Files", "Files", FontAwesomeIcon.FolderOpen);
        ImGui.TextColored(Ui.Dim, share.ExportFolder);
        ImGui.Spacing();
        if (Ui.Button(FontAwesomeIcon.FolderOpen, "Open folder"))
            share.OpenExportFolder();

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.Globe, "Open ffxivcharacrad.xyz"))
            Util.OpenLink(Site);
    }

    private void DrawSavePopup()
    {
        if (_openSave)
        {
            ImGui.OpenPopup(SavePopup);
            _openSave = false;
        }

        ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f));
        using var popup = ImRaii.PopupModal(SavePopup, ImGuiWindowFlags.AlwaysAutoResize);
        if (!popup)
            return;

        if (_saveTarget is not { Portrait: { } preset } target)
        {
            ImGui.CloseCurrentPopup();
            return;
        }

        ImGui.TextUnformatted("Name:");
        ImGui.SetNextItemWidth(320 * Ui.Scale);
        if (ImGui.IsWindowAppearing())
            ImGui.SetKeyboardFocusHere();
        var enter = ImGui.InputText("##ShareSaveName", ref _saveName, 100, ImGuiInputTextFlags.EnterReturnsTrue);

        ImGui.Spacing();
        var size = new Vector2(120 * Ui.Scale, 0);
        using (ImRaii.Disabled(string.IsNullOrWhiteSpace(_saveName)))
        {
            if ((ImGui.Button("Save", size) || enter) && !string.IsNullOrWhiteSpace(_saveName))
            {
                actions.SaveAsPreset(new CapturedPortrait { Preset = preset, Plate = target.Plate, JobId = target.ClassJobId }, _saveName);
                _saveTarget = null;
                ImGui.CloseCurrentPopup();
            }
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel", size))
        {
            _saveTarget = null;
            ImGui.CloseCurrentPopup();
        }
    }
}
