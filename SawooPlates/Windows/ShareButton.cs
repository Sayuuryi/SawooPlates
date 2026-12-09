using SawooPlates.Capture;

namespace SawooPlates.Windows;

/// <summary>"Share" button with a menu: portrait code, plate style code, JSON and pictures, in the ffxivcharacrad.xyz formats.</summary>
public sealed class ShareButton(ShareService share)
{
    /// <param name="imagePath">The saved portrait image, for the plate picture.</param>
    public void Draw(string id, PortraitPresetData preset, PlateDesignData? plate, string name, byte jobId = 0, string? imagePath = null,
        bool frameKnown = true, bool decorationKnown = true)
    {
        var popup = $"##SharePopup{id}";
        if (Ui.Button(FontAwesomeIcon.ShareAlt, "Share", tooltip: "Codes, JSON and pictures for ffxivcharacrad.xyz and Sawoo Plates."))
            ImGui.OpenPopup(popup);

        using var menu = ImRaii.Popup(popup);
        if (menu)
            DrawItems(preset, plate, name, jobId, imagePath, frameKnown, decorationKnown);
    }

    /// <summary>The menu entries alone, for a right-click menu.</summary>
    public void DrawItems(PortraitPresetData preset, PlateDesignData? plate, string name, byte jobId = 0, string? imagePath = null,
        bool frameKnown = true, bool decorationKnown = true)
    {
        if (ImGui.MenuItem("Copy portrait code (HTPS)"))
            share.CopyPortraitCode(preset, name);

        if (ImGui.MenuItem("Copy plate style code (CCTC)", string.Empty, false, plate != null))
            share.CopyPlateCode(plate!);

        if (ImGui.MenuItem(plate != null ? "Copy JSON (portrait and plate)" : "Copy JSON"))
            share.CopyDocument(preset, plate, jobId);

        if (ImGui.MenuItem("Save JSON file"))
            share.SaveDocument(preset, plate, name, jobId);

        if (imagePath != null)
        {
            ImGui.Separator();
            var what = plate != null ? "plate" : "portrait";
            if (ImGui.MenuItem($"Copy {what} picture"))
                share.ExportImage(plate, preset, ShareService.FromFile(imagePath), save: false, name, frameKnown, decorationKnown);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("With the character, transparent around the plate. Paste it on ffxivcharacrad.xyz with Ctrl+V.");
            if (ImGui.MenuItem($"Save {what} picture (PNG)"))
                share.ExportImage(plate, preset, ShareService.FromFile(imagePath), save: true, name, frameKnown, decorationKnown);
        }

        ImGui.Separator();
        if (ImGui.MenuItem("Open export folder"))
            share.OpenExportFolder();
    }
}
