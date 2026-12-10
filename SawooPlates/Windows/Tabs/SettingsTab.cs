using Dalamud.Interface.ImGuiSeStringRenderer;
using Lumina.Text.ReadOnly;
using SawooPlates.Capture;
using SawooPlates.Config;
using SawooPlates.PortraitEditor;

namespace SawooPlates.Windows.Tabs;

public sealed class SettingsTab(
    IDalamudPluginInterface pluginInterface,
    TextService textService,
    PluginConfig pluginConfig,
    CaptureService captureService,
    PresetImporter presetImporter,
    ShareService shareService,
    IServiceProvider serviceProvider)
{
    private const string Prefix = "Editor.Config";

    private string? _importMessage;

    public void Draw()
    {
        var changed = false;

        changed |= DrawAppearance();
        changed |= DrawCaptureSettings();
        changed |= DrawPortraitEditorSettings();
        changed |= DrawSharing();

        if (changed)
            pluginConfig.Save();
    }

    private bool DrawCaptureSettings()
    {
        var settings = pluginConfig.Capture;
        var changed = false;

        if (Group("Recent", FontAwesomeIcon.History))
        {
            changed |= DrawOwnBool("KeepInRecent", ref settings.KeepInRecent);
            changed |= DrawOwnBool("ShowButtons", ref settings.ShowButtons);

            if (DrawBool("NewestPerPlayer", "One entry per player",
                    "A newer portrait of someone replaces the older one, so Recent lists people rather than every portrait they had.", ref settings.NewestPerPlayer))
            {
                captureService.TrimHistory();
                changed = true;
            }

            ImGui.Spacing();
            ImGui.TextUnformatted("Remove players not seen for");
            ImGui.SetNextItemWidth(220 * ImStyle.Scale);
            var ageIndex = Math.Max(0, Array.IndexOf(AgeDays, settings.MaxAgeDays));
            if (ImGui.Combo("##MaxAge", ref ageIndex, AgeLabels, AgeLabels.Length))
            {
                settings.MaxAgeDays = AgeDays[ageIndex];
                captureService.TrimHistory();
                changed = true;
            }

            ImGui.Spacing();
            ImGui.TextUnformatted(textService.Translate("SawooPlates.Settings.MaxHistorySize.Label"));
            ImGui.SetNextItemWidth(220 * ImStyle.Scale);
            if (ImGui.SliderInt("##MaxHistory", ref settings.MaxHistorySize, 10, 1000))
            {
                settings.MaxHistorySize = Math.Clamp(settings.MaxHistorySize, 10, 1000);
                captureService.TrimHistory();
                changed = true;
            }

            ImGui.Spacing();
        }

        return changed;
    }

    private static readonly int[] AgeDays = [1, 3, 7, 14, 30, 0];
    private static readonly string[] AgeLabels = ["1 day", "3 days", "7 days", "14 days", "30 days", "Never remove"];

    private bool DrawPortraitEditorSettings()
    {
        var config = pluginConfig.PortraitEditor;
        var changed = false;

        if (Group("Portrait Editor", FontAwesomeIcon.UserEdit))
        {
            var onlyMissing = pluginConfig.ApplySummaryOnlyWhenMissing;
            if (DrawBool("ApplySummaryOnlyWhenMissing", "Show the apply summary only when something stays as yours",
                    "Before a portrait is applied, a summary lists what goes on and what stays yours. Turn this on to skip it when everything can be applied.", ref onlyMissing))
            {
                pluginConfig.ApplySummaryOnlyWhenMissing = onlyMissing;
                changed = true;
            }

            var enableTools = pluginConfig.EnablePortraitEditorTools;
            if (DrawOwnBool("EnablePortraitEditorTools", ref enableTools))
            {
                pluginConfig.EnablePortraitEditorTools = enableTools;
                changed = true;
                serviceProvider.GetRequiredService<PortraitEditorModule>().RefreshMenuBar();
            }

            if (presetImporter.SourceExists)
            {
                ImGui.Spacing();
                if (Ui.Button(FontAwesomeIcon.FileImport, $"Import presets from {PresetImporter.SourcePlugin}",
                        tooltip: "Copies presets, tags and thumbnails. Presets you already have are skipped.\nNothing is changed or deleted on either side, and a backup is saved first."))
                {
                    try
                    {
                        var result = presetImporter.ImportAll();
                        _importMessage = result.Imported == 0
                            ? "Nothing new to import."
                            : $"Imported {result.Imported} presets.";
                    }
                    catch (Exception ex)
                    {
                        _importMessage = $"Couldn't import: {ex.Message}";
                    }
                }

                if (_importMessage != null)
                {
                    ImGui.SameLine();
                    ImGui.TextColored(Ui.Dim, _importMessage);
                }
            }
        }

        if (Group("Gear and portrait", FontAwesomeIcon.Tshirt))
        {
            var glamourer = pluginInterface.InstalledPlugins.Any(p => p.IsLoaded && p.InternalName == "Glamourer");

            // the sub-option sits in the text column, so its box lines up with the label above it
            changed |= DrawBool("NotifyGearChecksumMismatch", ref config.NotifyGearChecksumMismatch, drawAfterDescription: () =>
            {
                if (glamourer)
                    ImGui.TextColored(Ui.Dim, "With Glamourer on, gear it changes by itself can also show this message.");

                ImGui.Spacing();
                using var disabled = ImRaii.Disabled(!config.NotifyGearChecksumMismatch);
                changed |= DrawBool("IgnoreDoHDoL", ref config.IgnoreDoHDoL);
            });
        }

        return changed;
    }

    /// <summary>Theme swatches: a click switches the look right away.</summary>
    private bool DrawAppearance()
    {
        if (!Group("Appearance", FontAwesomeIcon.Palette))
            return false;

        var changed = false;
        var scale = ImStyle.Scale;
        var size = new Vector2(150, 46) * scale;
        var gap = 8 * scale;
        var perRow = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + gap) / (size.X + gap)));

        for (var i = 0; i < Theme.All.Count; i++)
        {
            var palette = Theme.All[i];
            if (i % perRow != 0)
                ImGui.SameLine(0, gap);

            if (Swatch(palette, size, palette == Theme.Current))
            {
                Theme.Use(palette.Name);
                pluginConfig.Theme = palette.Name;
                changed = true;
            }
        }

        ImGui.Spacing();
        return changed;
    }

    private static bool Swatch(ThemePalette palette, Vector2 size, bool selected)
    {
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton($"##Theme{palette.Name}", size);
        var hovered = ImGui.IsItemHovered();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        var draw = ImGui.GetWindowDrawList();
        var rounding = 8f * ImStyle.Scale;
        uint U(Vector4 c) => ImGui.ColorConvertFloat4ToU32(c);

        draw.AddRectFilled(pos, pos + size, U(palette.Background), rounding);
        // sidebar strip and a card, like a tiny window
        draw.AddRectFilled(pos, pos + new Vector2(size.X * 0.22f, size.Y), U(palette.Sidebar), rounding, ImDrawFlags.RoundCornersLeft);
        var card = pos + new Vector2(size.X * 0.28f, size.Y * 0.52f);
        draw.AddRectFilled(card, card + new Vector2(size.X * 0.64f, size.Y * 0.32f), U(palette.Surface), 4 * ImStyle.Scale);
        // accent dot centered on the name's line
        var textY = size.Y * 0.10f;
        draw.AddCircleFilled(pos + new Vector2(size.X * 0.11f, textY + ImGui.GetTextLineHeight() / 2), 5 * ImStyle.Scale, U(palette.Accent));
        draw.AddText(pos + new Vector2(size.X * 0.28f, textY), U(palette.Text), palette.Name);

        var border = selected ? palette.Accent : hovered ? Theme.WithAlpha(palette.Accent, 0.6f) : palette.Border;
        draw.AddRect(pos, pos + size, U(border), rounding, ImDrawFlags.None, selected ? 2.5f * ImStyle.Scale : 1f);
        return clicked;
    }

    private string? _folderInput;

    private bool DrawSharing()
    {
        if (!Group("Sharing", FontAwesomeIcon.ShareAlt))
            return false;

        var changed = false;
        ImGui.TextUnformatted("Folder for saved JSON files");
        _folderInput ??= pluginConfig.ExportFolder;
        ImGui.SetNextItemWidth(Math.Min(460 * ImStyle.Scale, ImGui.GetContentRegionAvail().X - 220 * ImStyle.Scale));
        if (ImGui.InputTextWithHint("##ExportFolder", shareService.ExportFolder, ref _folderInput, 260))
        {
            pluginConfig.ExportFolder = _folderInput.Trim();
            changed = true;
        }

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.FolderOpen, "Open"))
            shareService.OpenExportFolder();

        ImGui.SameLine();
        if (Ui.Button(FontAwesomeIcon.Undo, "Default", string.IsNullOrEmpty(pluginConfig.ExportFolder)))
        {
            pluginConfig.ExportFolder = _folderInput = string.Empty;
            changed = true;
        }

        ImGuiHelpers.SeStringWrapped(ReadOnlySeString.FromText("Leave it empty for a SawooPlates folder in Pictures."), new SeStringDrawParams() { Color = Color.Text700.ToUInt() });
        ImGui.Spacing();
        return changed;
    }

    /// <summary>A collapsible group, open by default.</summary>
    private static bool Group(string title, FontAwesomeIcon icon)
    {
        ImGui.Spacing();
        var open = ImGui.CollapsingHeader($"{title}##Group{title}", ImGuiTreeNodeFlags.DefaultOpen);

        // icon drawn over the header, right-aligned
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            var text = icon.ToIconString();
            var size = ImGui.CalcTextSize(text);
            ImGui.GetWindowDrawList().AddText(new Vector2(max.X - size.X - 8 * ImStyle.Scale, min.Y + (max.Y - min.Y - size.Y) / 2f),
                ImGui.GetColorU32(ImGuiCol.TextDisabled), text);
        }

        if (open)
            ImGui.Spacing();

        return open;
    }

    private bool DrawOwnBool(string fieldName, ref bool value)
    {
        var label = textService.Translate($"SawooPlates.Settings.{fieldName}.Label");
        textService.TryGetTranslation($"SawooPlates.Settings.{fieldName}.Description", out var description);
        return DrawBool(fieldName, label, description, ref value);
    }

    private bool DrawBool(string fieldName, ref bool value, Action? drawAfterLabel = null, Action? drawAfterDescription = null)
    {
        var label = textService.Translate($"{Prefix}.{fieldName}.Label");
        textService.TryGetTranslation($"{Prefix}.{fieldName}.Description", out var description);
        return DrawBool(fieldName, label, description, ref value, drawAfterLabel, drawAfterDescription);
    }

    private static bool DrawBool(string id, string label, string? description, ref bool value, Action? drawAfterLabel = null, Action? drawAfterDescription = null)
    {
        using var pushId = ImRaii.PushId(id);

        var result = false;

        using (var table = ImRaii.Table("##Bool", 2, ImGuiTableFlags.NoSavedSettings))
        {
            if (table)
            {
                ImGui.TableSetupColumn("Checkbox", ImGuiTableColumnFlags.WidthFixed, ImStyle.FrameHeight);
                ImGui.TableSetupColumn("Text", ImGuiTableColumnFlags.WidthStretch);

                ImGui.TableNextRow();
                ImGui.TableNextColumn();

                result = ImGui.Checkbox("##Input", ref value);

                ImGui.TableNextColumn();

                // first line centered on the checkbox
                ImGui.AlignTextToFramePadding();
                ImGui.TextWrapped(label);

                if (ImGui.IsItemClicked())
                {
                    value = !value;
                    result = true;
                }

                drawAfterLabel?.Invoke();

                if (!string.IsNullOrEmpty(description))
                {
                    ImGuiHelpers.SeStringWrapped(ReadOnlySeString.FromText(description), new SeStringDrawParams() { Color = Color.Text700.ToUInt() });
                }

                drawAfterDescription?.Invoke();
            }
        }

        ImCursor.Y += -ImStyle.ItemSpacing.Y / 2;

        return result;
    }

}
