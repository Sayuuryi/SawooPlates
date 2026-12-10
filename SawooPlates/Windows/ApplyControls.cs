using SawooPlates.Capture;
using SawooPlates.Config;
using SawooPlates.PortraitEditor.Enums;
using SawooPlates.PortraitEditor.Services;
using PortraitPart = SawooPlates.PortraitEditor.Services.BannerService.PortraitPart;

namespace SawooPlates.Windows;

/// <summary>
/// "Apply to my portrait" and "Use plate design" buttons.
/// Before a portrait is applied, a summary shows what goes on and what stays yours (and why);
/// Ctrl+click lets you pick which parts to use.
/// </summary>
public sealed class ApplyControls(
    PortraitActions actions,
    PlateDesignApplier designApplier,
    PlateItems plateItems,
    PlatePartsWindow partsWindow,
    ITextureProvider textures,
    BannerService bannerService,
    ExcelService excel,
    PluginConfig pluginConfig)
{
    private const string ConfirmPortraitPopup = "Apply portrait##SawooConfirmPortrait";

    /// <summary>One portrait part and whether it will be applied; <see cref="Why"/> says why not.</summary>
    private sealed record PlanRow(PlateItems.PartInfo Part, bool Applies, string? Why);

    private sealed record Plan(string Target, List<PlanRow> Rows, bool Settings)
    {
        public bool AllApply => Rows.All(r => r.Applies);
    }

    private PortraitPresetData? _pendingPreset;
    private ImportFlags _pendingFlags;
    private int? _pendingGearset;
    private Plan? _pendingPlan;


    private string? _openPopup;

    /// <param name="preview">Draws a plate design at a width; used for the preview in the choose-parts window.</param>
    public void Draw(PortraitPresetData preset, PlateDesignData? plate, ImportFlags flags, bool frameKnown = true, bool decorationKnown = true,
        Action<PlateDesignData, float>? preview = null, string? title = null)
    {
        DrawPortrait(preset, flags, frameKnown, decorationKnown);

        if (plate != null)
        {
            ImGui.SameLine();
            DrawPlate(plate, preset, preview, title);
        }
    }

    /// <summary>"Apply to my portrait", with a menu to pick another gear set.</summary>
    public void DrawPortrait(PortraitPresetData preset, ImportFlags flags, bool frameKnown = true, bool decorationKnown = true, string label = "Apply to my portrait")
    {
        var canPortrait = actions.CanApplyOrOpen;

        void Apply(int? gearset)
        {
            if (ImGui.GetIO().KeyCtrl)
            {
                actions.Apply(preset, flags, choose: true, gearset: gearset);
                return;
            }

            var plan = BuildPlan(preset, flags, frameKnown, decorationKnown, gearset);
            if (plan.AllApply && pluginConfig.ApplySummaryOnlyWhenMissing)
                actions.Apply(preset, flags, gearset: gearset);
            else
                Ask(ConfirmPortraitPopup, () => { _pendingPreset = preset; _pendingFlags = flags; _pendingGearset = gearset; _pendingPlan = plan; });
        }

        if (Ui.Button(FontAwesomeIcon.Magic, label, !canPortrait))
            Apply(null);

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            using var tip = ImRaii.Tooltip();
            if (canPortrait)
            {
                var plan = BuildPlan(preset, flags, frameKnown, decorationKnown, null);
                DrawPlan(plan);
                ImGui.Spacing();
                ImGui.TextColored(Ui.Dim, "Hold Ctrl while clicking to choose which parts to apply.");
            }
            else
            {
                ImGui.TextUnformatted("Your Portrait Editor can't be opened right now.");
            }
        }

        // right against the button: the same portrait, on another gear set
        ImGui.SameLine(0, 2 * Ui.Scale);
        var menu = $"##GearsetMenu{ImGui.GetID(label)}";
        if (Ui.IconButton($"Gearsets{label}", FontAwesomeIcon.CaretDown, "Apply to another gear set's portrait", disabled: !canPortrait))
            ImGui.OpenPopup(menu);

        using (var popup = ImRaii.Popup(menu))
        {
            if (popup)
                DrawGearsetMenu(Apply);
        }

        DrawPopups();
    }

    private void DrawGearsetMenu(Action<int?> apply)
    {
        ImGui.TextColored(Ui.Dim, "Apply to the portrait of");
        ImGui.Separator();

        // the open editor already belongs to one gear set
        if (actions.CanApply)
        {
            if (ImGui.MenuItem("The open Portrait Editor"))
                apply(null);
            return;
        }

        var gearsets = actions.Gearsets();
        if (gearsets.Count == 0)
        {
            ImGui.TextColored(Ui.Dim, "No gear sets");
            return;
        }

        var icon = ImGui.GetTextLineHeight();
        using var child = ImRaii.Child("##Gearsets", new Vector2(260 * Ui.Scale, Math.Min(gearsets.Count, 12) * ImGui.GetTextLineHeightWithSpacing() + 4 * Ui.Scale));
        foreach (var gearset in gearsets)
        {
            using var id = ImRaii.PushId(gearset.Id);
            var start = ImGui.GetCursorPos();
            if (ImGui.Selectable($"##{gearset.Id}", false, ImGuiSelectableFlags.None, new Vector2(0, icon)))
            {
                apply(gearset.Id);
                ImGui.CloseCurrentPopup();
            }

            // job icon, number and name on one line, inside the row
            ImGui.SetCursorPos(start);
            Ui.JobIcon(textures, gearset.JobId, icon);
            ImGui.SameLine(0, 6 * Ui.Scale);
            ImGui.TextUnformatted($"{gearset.Id + 1}. {gearset.Name}");
            if (gearset.Current)
            {
                ImGui.SameLine(0, 6 * Ui.Scale);
                ImGui.TextColored(Ui.Accent, "current");
            }
        }
    }

    /// <summary>What applying will change on the target portrait, part by part.</summary>
    private Plan BuildPlan(PortraitPresetData preset, ImportFlags flags, bool frameKnown, bool decorationKnown, int? gearset)
    {
        // where it goes: the open editor, the picked gear set, or the current one
        string target;
        byte jobId = 0;
        var editorOpen = actions.CanApply;
        if (editorOpen)
        {
            target = "the open Portrait Editor";
        }
        else
        {
            var gearsets = actions.Gearsets();
            var picked = gearset is { } id ? gearsets.FirstOrDefault(g => g.Id == id) : gearsets.FirstOrDefault(g => g.Current);
            target = picked.Name is { Length: > 0 } ? $"{picked.Id + 1}. {picked.Name}" : "your current gear set";
            jobId = picked.JobId;
        }

        var jobName = jobId != 0 && excel.TryGetRow<ClassJob>(jobId, out var job) ? job.Name.ExtractText() : "this job";

        var rows = new List<PlanRow>();
        foreach (var part in plateItems.GetParts(null, preset, "Portrait", frameKnown, decorationKnown))
        {
            (PortraitPart Part, ushort Id, ImportFlags Flag)? slot = part.Kind switch
            {
                "Background" => (PortraitPart.Background, preset.BannerBg, ImportFlags.BannerBg),
                "Frame" => (PortraitPart.Frame, preset.BannerFrame, ImportFlags.BannerFrame),
                "Accent" => (PortraitPart.Accent, preset.BannerDecoration, ImportFlags.BannerDecoration),
                "Pose" => (PortraitPart.Pose, preset.BannerTimeline, ImportFlags.BannerTimeline),
                "Expression" => (PortraitPart.Expression, (ushort)preset.Expression, ImportFlags.Expression),
                _ => null,
            };

            string? why = null;
            var absent = slot is { Part: not PortraitPart.Expression, Id: 0 }; // 0: the code doesn't have it
            if (absent || part.Own.State == OwnState.Unknown || (slot != null && !flags.HasFlag(slot.Value.Flag)))
                why = "not in this portrait";
            else if (part.Own.State == OwnState.Missing)
                why = "you don't have it";
            else if (slot is { Part: PortraitPart.Pose } pose && !editorOpen && !bannerService.IsPoseForJob(pose.Id, jobId))
                why = $"not for {jobName}";
            else if (slot != null && bannerService.EditorOffers(slot.Value.Part, slot.Value.Id) == false)
                why = "not available for this gear set";

            rows.Add(new PlanRow(part, why == null, why));
        }

        const ImportFlags settings = ImportFlags.CameraPosition | ImportFlags.CameraTarget | ImportFlags.CameraZoom | ImportFlags.ImageRotation
                                     | ImportFlags.AmbientLightingBrightness | ImportFlags.AmbientLightingColor | ImportFlags.DirectionalLightingBrightness
                                     | ImportFlags.DirectionalLightingColor | ImportFlags.HeadDirection | ImportFlags.EyeDirection;
        return new Plan(target, rows, (flags & settings) != 0);
    }

    /// <summary>The plan as two lists: what goes on, and what stays yours with the reason.</summary>
    private void DrawPlan(Plan plan)
    {
        ImGui.TextUnformatted("Apply to:");
        ImGui.SameLine();
        ImGui.TextColored(Ui.Accent, plan.Target);

        var applies = plan.Rows.Where(r => r.Applies).ToList();
        var stays = plan.Rows.Where(r => !r.Applies).ToList();

        void Rows(IEnumerable<PlanRow> rows, FontAwesomeIcon icon, Vector4 color)
        {
            var size = ImGui.GetTextLineHeight();
            foreach (var row in rows)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                Ui.Icon(icon, color);

                ImGui.TableNextColumn();
                ImGui.TextColored(Ui.Dim, row.Part.Kind);

                ImGui.TableNextColumn();
                Ui.IconFit(textures, row.Part.IconId, size);
                ImGui.SameLine(0, 6 * Ui.Scale);
                ImGui.TextUnformatted(row.Part.Name);

                ImGui.TableNextColumn();
                if (row.Why != null)
                    ImGui.TextColored(Ui.Dim, row.Why);
            }
        }

        // one table for both lists, so every column lines up
        using var table = ImRaii.Table("##Plan", 4, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoPadOuterX);
        if (!table)
            return;

        void Title(string text, Vector4 color)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.Dummy(new Vector2(0, 2 * Ui.Scale));
            ImGui.TableNextColumn();
            ImGui.Dummy(new Vector2(0, 2 * Ui.Scale));
            ImGui.TextColored(color, text);
        }

        if (applies.Count > 0 || plan.Settings)
        {
            Title("Will be applied", Ui.Good);
            Rows(applies, FontAwesomeIcon.Check, Ui.Good);
            if (plan.Settings)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                Ui.Icon(FontAwesomeIcon.Check, Ui.Good);
                ImGui.TableNextColumn();
                ImGui.TextColored(Ui.Dim, "Settings");
                ImGui.TableNextColumn();
                ImGui.TextUnformatted("Camera, lighting, head and eyes");
            }
        }

        if (stays.Count > 0)
        {
            Title("Stays as yours", Ui.Bad);
            Rows(stays, FontAwesomeIcon.Times, Ui.Bad);
        }
    }

    /// <summary>
    /// "Use plate design". Parts you don't have are left as they are on your plate.
    /// <paramref name="preset"/> is only used for the preview; without one an empty portrait is shown.
    /// </summary>
    public void DrawPlate(PlateDesignData plate, PortraitPresetData? preset = null, Action<PlateDesignData, float>? preview = null, string? title = null,
        string label = "Use plate design")
    {
        preset ??= new PortraitPresetData();
        var plateParts = plateItems.GetParts(new CapturedPortrait { Preset = preset, Plate = plate }, preset, "Plate");
        var plateMissing = Missing(plateParts);
        var canPlate = designApplier.CanUse;

        if (Ui.Button(FontAwesomeIcon.IdCard, label, !canPlate))
        {
            if (ImGui.GetIO().KeyCtrl)
                partsWindow.Show(title ?? string.Empty, plate, plateParts, preview, designApplier.Use);
            else
                designApplier.Use(plate, PlateDesignApplier.Parts.All);
        }

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            using var tip = ImRaii.Tooltip();
            if (canPlate)
            {
                ImGui.TextUnformatted("Opens Edit Plate on your Adventurer Plate with a list of what to pick in each row.");
                ImGui.TextColored(Ui.Dim, "Hold Ctrl while clicking to choose which parts to use.");
                if (plateMissing.Count > 0)
                    ImGui.TextColored(Ui.Dim, "Parts you don't have are skipped and yours stay.");
            }
            else
            {
                ImGui.TextUnformatted("Your Adventurer Plate can't be opened right now.");
            }

            plateItems.DrawMissingList(plateMissing);
        }
    }

    /// <summary>Opens the window to pick which parts of a plate design to use (same as Ctrl+click on "Use plate design").</summary>
    public void ChoosePlateParts(PlateDesignData plate, PortraitPresetData? preset = null, Action<PlateDesignData, float>? preview = null, string? title = null)
    {
        preset ??= new PortraitPresetData();
        var parts = plateItems.GetParts(new CapturedPortrait { Preset = preset, Plate = plate }, preset, "Plate");
        partsWindow.Show(title ?? string.Empty, plate, parts, preview, designApplier.Use);
    }

    private static List<PlateItems.PartInfo> Missing(List<PlateItems.PartInfo> parts)
        => parts.Where(p => p.Own.State == OwnState.Missing).ToList();

    private void Ask(string popup, Action setup)
    {
        setup();
        _openPopup = popup;
    }


    private void DrawPopups()
    {
        if (_openPopup != null)
        {
            ImGui.OpenPopup(_openPopup);
            _openPopup = null;
        }

        // --- what will be applied, before applying
        ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.Appearing, new Vector2(0.5f));
        using (var popup = ImRaii.PopupModal(ConfirmPortraitPopup, ImGuiWindowFlags.AlwaysAutoResize))
        {
            if (popup.Success && _pendingPreset is { } pendingPreset && _pendingPlan is { } plan)
            {
                DrawPlan(plan);

                ImGui.Spacing();
                ImGui.Separator();
                ImGui.Spacing();

                var onlyMissing = pluginConfig.ApplySummaryOnlyWhenMissing;
                if (ImGui.Checkbox("Only show this when something stays as yours", ref onlyMissing))
                {
                    pluginConfig.ApplySummaryOnlyWhenMissing = onlyMissing;
                    pluginConfig.Save();
                }

                ImGui.Spacing();

                if (Ui.AccentButton(FontAwesomeIcon.Magic, "Apply"))
                {
                    actions.Apply(pendingPreset, _pendingFlags, choose: false, gearset: _pendingGearset);
                    _pendingPreset = null;
                    ImGui.CloseCurrentPopup();
                }

                ImGui.SameLine();
                if (Ui.Button(FontAwesomeIcon.ListUl, "Choose parts..."))
                {
                    actions.Apply(pendingPreset, _pendingFlags, choose: true, gearset: _pendingGearset);
                    _pendingPreset = null;
                    ImGui.CloseCurrentPopup();
                }

                ImGui.SameLine();
                if (Ui.Button(FontAwesomeIcon.Times, "Cancel"))
                {
                    _pendingPreset = null;
                    ImGui.CloseCurrentPopup();
                }
            }
            else if (popup.Success)
            {
                ImGui.CloseCurrentPopup();
            }
        }
    }
}
