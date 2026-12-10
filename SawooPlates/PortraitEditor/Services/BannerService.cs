using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using ActionSheet = Lumina.Excel.Sheets.Action;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.Exd;
using SawooPlates.PortraitEditor.Enums;
using SawooPlates.PortraitEditor.Utils;
using TerraFX.Interop.DirectX;

namespace SawooPlates.PortraitEditor.Services;

public unsafe class BannerService(IPluginLog _logger, ExcelService _excelService, TextService _textService)
{

    public BgraImage? GetCurrentCharaViewImage()
    {
        var agent = AgentBannerEditor.Instance();
        if (agent->EditorState == null || agent->EditorState->CharaView == null)
            return null;

        var charaViewTexture = RenderTargetManager.Instance()->GetCharaViewTexture(agent->EditorState->CharaView->ClientObjectIndex);
        if (charaViewTexture == null || charaViewTexture->D3D11Texture2D == null)
            return null;

        return BgraImage.FromTexture2D((ID3D11Texture2D*)charaViewTexture->D3D11Texture2D);
    }

    public bool IsBannerBgUnlocked(uint id)
    {
        if (!_excelService.TryGetRow<BannerBg>(id, out var bannerBg))
            return false;

        return IsBannerConditionUnlocked(bannerBg.UnlockCondition.RowId);
    }

    public bool IsBannerFrameUnlocked(uint id)
    {
        if (!_excelService.TryGetRow<BannerFrame>(id, out var bannerFrame))
            return false;

        return IsBannerConditionUnlocked(bannerFrame.UnlockCondition.RowId);
    }

    public bool IsBannerDecorationUnlocked(uint id)
    {
        if (!_excelService.TryGetRow<BannerDecoration>(id, out var bannerDecoration))
            return false;

        return IsBannerConditionUnlocked(bannerDecoration.UnlockCondition.RowId);
    }

    /// <summary>True when the expression's emote is unlocked; "None" always is.</summary>
    public bool IsExpressionUnlocked(uint id)
    {
        if (id == 0)
            return true;

        if (!_excelService.TryGetRow<BannerFacial>(id, out var facial))
            return false;

        var emote = facial.Emote.RowId;
        return emote == 0 || FFXIVClientStructs.FFXIV.Client.Game.UI.UIState.Instance()->IsEmoteUnlocked((ushort)emote);
    }

    /// <summary>The portrait parts that depend on what you have.</summary>
    public enum PortraitPart { Background, Frame, Accent, Pose, Expression }

    /// <summary>
    /// Whether the open Portrait Editor offers the row for its gear set (the list the game checks on Save).
    /// Null while no editor is open.
    /// </summary>
    public bool? EditorOffers(PortraitPart part, ushort id)
    {
        var agent = AgentBannerEditor.Instance();
        if (agent == null || agent->EditorState == null || !AddonUtil.IsAddonOpen(AgentId.BannerEditor))
            return null;

        var state = agent->EditorState;
        return part switch
        {
            PortraitPart.Background => Offered(&state->Backgrounds, id),
            PortraitPart.Frame => Offered(&state->Frames, id),
            PortraitPart.Accent => Offered(&state->Accents, id),
            PortraitPart.Pose => Offered(&state->Poses, id),
            _ => Offered(&state->Expressions, id),
        };
    }

    private readonly Dictionary<string, System.Reflection.PropertyInfo?> _jobColumns = [];

    /// <summary>True when the pose can be used by the job; poses of one job (battle stances...) can't go on another job's portrait.</summary>
    public bool IsPoseForJob(uint poseId, byte jobId)
    {
        if (jobId == 0 || !_excelService.TryGetRow<BannerTimeline>(poseId, out var pose))
            return true;

        var category = pose.AcceptClassJobCategory;
        if (category.RowId == 0 || !category.IsValid || !_excelService.TryGetRow<ClassJob>(jobId, out var job))
            return true;

        // ClassJobCategory has one column per job, named by its abbreviation
        var abbreviation = job.Abbreviation.ExtractText();
        if (!_jobColumns.TryGetValue(abbreviation, out var column))
            _jobColumns[abbreviation] = column = typeof(ClassJobCategory).GetProperty(abbreviation);

        return column?.GetValue(category.Value) is not bool allowed || allowed;
    }

    /// <summary>
    /// True when the open editor lists the row for its gear set. That list is what the game checks on Save:
    /// unlocked rows only, and for poses only the gear set's job. An empty list (not built yet) doesn't block anything.
    /// </summary>
    private static bool Offered(AgentBannerEditorState.Dataset* dataset, ushort id)
    {
        if (dataset->UnlockedEntriesCount == 0)
            return true;

        for (var i = 0; i < dataset->UnlockedEntriesCount; i++)
        {
            var entry = dataset->UnlockedEntries[i];
            if (entry != null && entry->RowId == id && entry->Row != 0)
                return true;
        }

        return false;
    }

    public bool IsBannerTimelineUnlocked(uint id)
    {
        if (!_excelService.TryGetRow<BannerTimeline>(id, out var bannerTimeline))
            return false;

        return IsBannerConditionUnlocked(bannerTimeline.UnlockCondition.RowId);
    }

    // last answer per condition; the game's row cache isn't always loaded, so without this
    // the answer would jump between unlocked and locked from one frame to the next
    private readonly Dictionary<uint, bool> _unlockCache = [];

    public bool IsBannerConditionUnlocked(uint id)
        => TryGetBannerConditionUnlocked(id) ?? false;

    /// <summary>Null when the game hasn't loaded the condition yet and there is no earlier answer.</summary>
    public bool? TryGetBannerConditionUnlocked(uint id)
    {
        if (id == 0)
            return true;

        var exdModule = UIModule.Instance()->GetExcelModuleInterface()->ExdModule;
        if (exdModule != null)
        {
            var bannerConditionSheet = exdModule->GetSheetByName("BannerCondition");
            if (bannerConditionSheet != null)
            {
                var row = exdModule->GetRowBySheetAndRowId(bannerConditionSheet, id);
                if (row != null && row->Data != null)
                    return _unlockCache[id] = ExdModule.GetBannerConditionUnlockState(row->Data) == 0;
            }
        }

        return _unlockCache.TryGetValue(id, out var known) ? known : null;
    }

    private readonly Dictionary<uint, List<string>?> _poseJobs = [];

    /// <summary>
    /// The jobs that can use a pose, or null when it isn't tied to a few jobs (general poses).
    /// Job poses (battle stances, job actions) show that job's weapon, so they need a gear set of that job.
    /// </summary>
    public List<string>? GetPoseJobs(uint poseId)
    {
        if (_poseJobs.TryGetValue(poseId, out var cached))
            return cached;

        List<string>? jobs = null;
        if (_excelService.TryGetRow<BannerTimeline>(poseId, out var pose) && pose.AcceptClassJobCategory.RowId != 0)
        {
            jobs = [];
            foreach (var job in _excelService.GetSheet<ClassJob>())
            {
                if (job.RowId == 0 || job.Abbreviation.IsEmpty || !IsPoseForJob(poseId, (byte)job.RowId))
                    continue;

                // jobs only, not the classes they come from (Gladiator when Paladin is there too)
                if (IsBaseClass(job))
                    continue;

                jobs.Add(job.Name.ExtractText());
            }

            // many jobs: a general pose
            if (jobs.Count == 0 || jobs.Count > 6)
                jobs = null;
        }

        _poseJobs[poseId] = jobs;
        return jobs;
    }

    /// <summary>True for a class that a job grows out of, like Gladiator for Paladin.</summary>
    private bool IsBaseClass(ClassJob job)
        => _excelService.GetSheet<ClassJob>().Any(j => j.RowId != job.RowId && j.ClassJobParent.RowId == job.RowId);

    public string GetBannerTimelineName(uint id)
    {
        if (!_excelService.TryGetRow<BannerTimeline>(id, out var bannerTimeline))
            return _textService.GetAddonText(624); // Unknown


        var poseName = bannerTimeline.Name.ToString();

        if (string.IsNullOrEmpty(poseName) && bannerTimeline.Type != 0)
        {
            if (bannerTimeline.AdditionalData.TryGetValue<ActionSheet>(out var actionRow))
                poseName = actionRow.Name.ToString();
            else if (bannerTimeline.AdditionalData.TryGetValue<Emote>(out var emoteRow))
                poseName = emoteRow.Name.ToString();
        }

        return !string.IsNullOrEmpty(poseName)
            ? poseName
            : _textService.GetAddonText(624);
    }

    /// <summary>
    /// Writes a preset into the open Portrait Editor. Parts the editor doesn't offer for this gear set (locked, or a pose
    /// of another job) stay as they are, since the game refuses to save them. Returns the names of those parts.
    /// </summary>
    public List<string> ImportPresetToState(PortraitPresetData? preset, ImportFlags importFlags = ImportFlags.All)
    {
        var skipped = new List<string>();
        if (preset == null)
            return skipped;

        if (!AddonUtil.TryGetAddon<AddonBannerEditor>(AgentId.BannerEditor, out var addonBannerEditor))
            return skipped;

        _logger.Debug("Importing Preset {exportedString} with ImportFlags {importFlags}", preset.ToExportedString(), importFlags.ToString());

        var state = AgentBannerEditor.Instance()->EditorState;
        var bannerEntry = state->BannerEntry;

        bool Allowed(ImportFlags flag, bool unlocked, AgentBannerEditorState.Dataset* dataset, ushort id, string name, bool zeroIsNone = false)
        {
            if (!importFlags.HasFlag(flag))
                return false;

            // codes from ffxivcharacrad.xyz use 0 for "not in this code"; it isn't a choice the game accepts on Save
            if (id == 0 && !zeroIsNone)
                return false;

            if (unlocked && Offered(dataset, id))
                return true;

            skipped.Add(name);
            return false;
        }

        var bgAllowed = Allowed(ImportFlags.BannerBg, IsBannerBgUnlocked(preset.BannerBg), &state->Backgrounds, preset.BannerBg, "background");
        var frameAllowed = Allowed(ImportFlags.BannerFrame, IsBannerFrameUnlocked(preset.BannerFrame), &state->Frames, preset.BannerFrame, "frame");
        var decorationAllowed = Allowed(ImportFlags.BannerDecoration, IsBannerDecorationUnlocked(preset.BannerDecoration), &state->Accents, preset.BannerDecoration, "accent");
        var poseAllowed = Allowed(ImportFlags.BannerTimeline, IsBannerTimelineUnlocked(preset.BannerTimeline), &state->Poses, preset.BannerTimeline, "pose");
        var expressionAllowed = Allowed(ImportFlags.Expression, IsExpressionUnlocked(preset.Expression), &state->Expressions, preset.Expression, "expression", zeroIsNone: true);

        // read current portrait and then overwrite what the flags allow below
        var tempPortraitData = stackalloc ExportedPortraitData[1];

        state->CharaView->ExportPortraitData(tempPortraitData);

        var hasBgChanged =
            bgAllowed &&
            tempPortraitData->BannerBg != preset.BannerBg;

        var hasFrameChanged =
            frameAllowed &&
            bannerEntry.BannerFrame != preset.BannerFrame;

        var hasDecorationChanged =
            decorationAllowed &&
            bannerEntry.BannerDecoration != preset.BannerDecoration;

        var hasBannerTimelineChanged =
            poseAllowed &&
            tempPortraitData->BannerTimeline != preset.BannerTimeline;

        var hasExpressionChanged =
            expressionAllowed &&
            tempPortraitData->Expression != preset.Expression;

        var hasAmbientLightingBrightnessChanged =
            importFlags.HasFlag(ImportFlags.AmbientLightingBrightness) &&
            tempPortraitData->AmbientLightingBrightness != preset.AmbientLightingBrightness;

        var hasAmbientLightingColorChanged =
            importFlags.HasFlag(ImportFlags.AmbientLightingColor) && (
                tempPortraitData->AmbientLightingColorRed != preset.AmbientLightingColorRed ||
                tempPortraitData->AmbientLightingColorGreen != preset.AmbientLightingColorGreen ||
                tempPortraitData->AmbientLightingColorBlue != preset.AmbientLightingColorBlue
            );

        var hasDirectionalLightingBrightnessChanged =
            importFlags.HasFlag(ImportFlags.DirectionalLightingBrightness) &&
            tempPortraitData->DirectionalLightingBrightness != preset.DirectionalLightingBrightness;

        var hasDirectionalLightingColorChanged =
            importFlags.HasFlag(ImportFlags.DirectionalLightingColor) && (
                tempPortraitData->DirectionalLightingColorRed != preset.DirectionalLightingColorRed ||
                tempPortraitData->DirectionalLightingColorGreen != preset.DirectionalLightingColorGreen ||
                tempPortraitData->DirectionalLightingColorBlue != preset.DirectionalLightingColorBlue
            );

        var hasDirectionalLightingVerticalAngleChanged =
            importFlags.HasFlag(ImportFlags.DirectionalLightingVerticalAngle) &&
            tempPortraitData->DirectionalLightingVerticalAngle != preset.DirectionalLightingVerticalAngle;

        var hasDirectionalLightingHorizontalAngleChanged =
            importFlags.HasFlag(ImportFlags.DirectionalLightingHorizontalAngle) &&
            tempPortraitData->DirectionalLightingHorizontalAngle != preset.DirectionalLightingHorizontalAngle;

        var hasAnimationProgressChanged =
            importFlags.HasFlag(ImportFlags.AnimationProgress) &&
            !tempPortraitData->AnimationProgress.IsApproximately(preset.AnimationProgress, 0.01f);

        var hasCameraPositionChanged =
            importFlags.HasFlag(ImportFlags.CameraPosition) &&
            !tempPortraitData->CameraPosition.IsApproximately(preset.CameraPosition.ToGame());

        var hasCameraTargetChanged =
            importFlags.HasFlag(ImportFlags.CameraTarget) &&
            !tempPortraitData->CameraTarget.IsApproximately(preset.CameraTarget.ToGame());

        var hasHeadDirectionChanged =
            importFlags.HasFlag(ImportFlags.HeadDirection) &&
            !tempPortraitData->HeadDirection.IsApproximately(preset.HeadDirection.ToGame());

        var hasEyeDirectionChanged =
            importFlags.HasFlag(ImportFlags.EyeDirection) &&
            !tempPortraitData->EyeDirection.IsApproximately(preset.EyeDirection.ToGame());

        var hasCameraZoomChanged =
            importFlags.HasFlag(ImportFlags.CameraZoom) &&
            tempPortraitData->CameraZoom != preset.CameraZoom;

        var hasImageRotationChanged =
            importFlags.HasFlag(ImportFlags.ImageRotation) &&
            tempPortraitData->ImageRotation != preset.ImageRotation;

        if (hasBgChanged)
        {
            _logger.Debug("- BannerBg changed from {oldValue} to {newValue}",
                tempPortraitData->BannerBg,
                preset.BannerBg);

            bannerEntry.BannerBg = preset.BannerBg;
            tempPortraitData->BannerBg = preset.BannerBg;

            addonBannerEditor->Dropdowns[1].Dropdown->SelectItem(GetUnlockedIndex(&state->Backgrounds, preset.BannerBg));
        }

        if (hasFrameChanged)
        {
            _logger.Debug("- BannerFrame changed from {oldValue} to {newValue}",
                bannerEntry.BannerFrame,
                preset.BannerFrame);

            state->SetFrame(preset.BannerFrame);

            addonBannerEditor->Dropdowns[2].Dropdown->SelectItem(GetUnlockedIndex(&state->Frames, preset.BannerFrame));
        }

        if (hasDecorationChanged)
        {
            _logger.Debug("- BannerDecoration changed from {oldValue} to {newValue}",
                bannerEntry.BannerDecoration,
                preset.BannerDecoration);

            state->SetAccent(preset.BannerDecoration);

            addonBannerEditor->Dropdowns[3].Dropdown->SelectItem(GetUnlockedIndex(&state->Accents, preset.BannerDecoration));
        }

        if (hasBgChanged || hasFrameChanged || hasDecorationChanged)
        {
            _logger.Debug("- Preset changed");

            var presetIndex = state->GetPresetIndex(bannerEntry.BannerBg, bannerEntry.BannerFrame, bannerEntry.BannerDecoration);
            if (presetIndex < 0)
            {
                presetIndex = addonBannerEditor->NumPresets - 1;

                addonBannerEditor->Dropdowns[0].Dropdown->List->SetItemCount(addonBannerEditor->NumPresets); // increase to maximum, so "Custom" is displayed
            }

            addonBannerEditor->Dropdowns[0].Dropdown->SelectItem(presetIndex);
        }

        if (hasBannerTimelineChanged)
        {
            _logger.Debug("- BannerTimeline changed from {oldValue} to {newValue}",
                tempPortraitData->BannerTimeline,
                preset.BannerTimeline);

            bannerEntry.BannerTimeline = preset.BannerTimeline;
            tempPortraitData->BannerTimeline = preset.BannerTimeline;

            addonBannerEditor->Dropdowns[4].Dropdown->SelectItem(GetUnlockedIndex(&state->Poses, preset.BannerTimeline));
        }

        if (hasExpressionChanged)
        {
            _logger.Debug("- Expression changed from {oldValue} to {newValue}",
                tempPortraitData->Expression,
                preset.Expression);

            bannerEntry.Expression = preset.Expression;
            tempPortraitData->Expression = preset.Expression;

            addonBannerEditor->Dropdowns[5].Dropdown->SelectItem(GetSortedIndex(&state->Expressions, preset.Expression));
        }

        if (hasAmbientLightingBrightnessChanged)
        {
            _logger.Debug("- AmbientLightingBrightness changed from {oldValue} to {newValue}",
                tempPortraitData->AmbientLightingBrightness,
                preset.AmbientLightingBrightness);

            tempPortraitData->AmbientLightingBrightness = preset.AmbientLightingBrightness;

            addonBannerEditor->AmbientLightingBrightnessSlider->SetValue(preset.AmbientLightingBrightness);
        }

        if (hasAmbientLightingColorChanged)
        {
            _logger.Debug("- AmbientLightingColor changed from {oldR}, {oldG}, {oldB} to {newR}, {newG}, {newB}",
                tempPortraitData->AmbientLightingColorRed,
                tempPortraitData->AmbientLightingColorGreen,
                tempPortraitData->AmbientLightingColorBlue,
                preset.AmbientLightingColorRed,
                preset.AmbientLightingColorGreen,
                preset.AmbientLightingColorBlue);

            tempPortraitData->AmbientLightingColorRed = preset.AmbientLightingColorRed;
            tempPortraitData->AmbientLightingColorGreen = preset.AmbientLightingColorGreen;
            tempPortraitData->AmbientLightingColorBlue = preset.AmbientLightingColorBlue;

            addonBannerEditor->AmbientLightingColorRedSlider->SetValue(preset.AmbientLightingColorRed);
            addonBannerEditor->AmbientLightingColorGreenSlider->SetValue(preset.AmbientLightingColorGreen);
            addonBannerEditor->AmbientLightingColorBlueSlider->SetValue(preset.AmbientLightingColorBlue);
        }

        if (hasDirectionalLightingBrightnessChanged)
        {
            _logger.Debug("- DirectionalLightingBrightness changed from {oldValue} to {newValue}",
                tempPortraitData->DirectionalLightingBrightness,
                preset.DirectionalLightingBrightness);

            tempPortraitData->DirectionalLightingBrightness = preset.DirectionalLightingBrightness;

            addonBannerEditor->DirectionalLightingBrightnessSlider->SetValue(preset.DirectionalLightingBrightness);
        }

        if (hasDirectionalLightingColorChanged)
        {
            _logger.Debug("- DirectionalLightingColor changed from {oldR}, {oldG}, {oldB} to {newR}, {newG}, {newB}",
                tempPortraitData->DirectionalLightingColorRed,
                tempPortraitData->DirectionalLightingColorGreen,
                tempPortraitData->DirectionalLightingColorBlue,
                preset.DirectionalLightingColorRed,
                preset.DirectionalLightingColorGreen,
                preset.DirectionalLightingColorBlue);

            tempPortraitData->DirectionalLightingColorRed = preset.DirectionalLightingColorRed;
            tempPortraitData->DirectionalLightingColorGreen = preset.DirectionalLightingColorGreen;
            tempPortraitData->DirectionalLightingColorBlue = preset.DirectionalLightingColorBlue;

            addonBannerEditor->DirectionalLightingColorRedSlider->SetValue(preset.DirectionalLightingColorRed);
            addonBannerEditor->DirectionalLightingColorGreenSlider->SetValue(preset.DirectionalLightingColorGreen);
            addonBannerEditor->DirectionalLightingColorBlueSlider->SetValue(preset.DirectionalLightingColorBlue);
        }

        if (hasDirectionalLightingVerticalAngleChanged)
        {
            _logger.Debug("- DirectionalLightingVerticalAngle changed from {oldValue} to {newValue}",
                tempPortraitData->DirectionalLightingVerticalAngle,
                preset.DirectionalLightingVerticalAngle);

            tempPortraitData->DirectionalLightingVerticalAngle = preset.DirectionalLightingVerticalAngle;

            addonBannerEditor->DirectionalLightingVerticalAngleSlider->SetValue(preset.DirectionalLightingVerticalAngle);
        }

        if (hasDirectionalLightingHorizontalAngleChanged)
        {
            _logger.Debug("- DirectionalLightingHorizontalAngle changed from {oldValue} to {newValue}",
                tempPortraitData->DirectionalLightingHorizontalAngle,
                preset.DirectionalLightingHorizontalAngle);

            tempPortraitData->DirectionalLightingHorizontalAngle = preset.DirectionalLightingHorizontalAngle;

            addonBannerEditor->DirectionalLightingHorizontalAngleSlider->SetValue(preset.DirectionalLightingHorizontalAngle);
        }

        if (hasAnimationProgressChanged)
        {
            _logger.Debug("- AnimationProgress changed from {oldValue} to {newValue}",
                tempPortraitData->AnimationProgress,
                preset.AnimationProgress);

            tempPortraitData->AnimationProgress = preset.AnimationProgress;
        }

        if (hasCameraPositionChanged)
        {
            _logger.Debug("- CameraPosition changed from {oldX}, {oldY}, {oldZ}, {oldW} to {newX}, {newY}, {newZ}, {newW}",
                tempPortraitData->CameraPosition.X,
                tempPortraitData->CameraPosition.Y,
                tempPortraitData->CameraPosition.Z,
                tempPortraitData->CameraPosition.W,
                preset.CameraPosition.X,
                preset.CameraPosition.Y,
                preset.CameraPosition.Z,
                preset.CameraPosition.W);

            tempPortraitData->CameraPosition = preset.CameraPosition.ToGame();
        }

        if (hasCameraTargetChanged)
        {
            _logger.Debug("- CameraTarget changed from {oldX}, {oldY}, {oldZ}, {oldW} to {newX}, {newY}, {newZ}, {newW}",
                tempPortraitData->CameraTarget.X,
                tempPortraitData->CameraTarget.Y,
                tempPortraitData->CameraTarget.Z,
                tempPortraitData->CameraTarget.W,
                preset.CameraTarget.X,
                preset.CameraTarget.Y,
                preset.CameraTarget.Z,
                preset.CameraTarget.W);

            tempPortraitData->CameraTarget = preset.CameraTarget.ToGame();
        }

        if (hasHeadDirectionChanged)
        {
            _logger.Debug("- HeadDirection changed from {oldX}, {oldY} to {newX}, {newY}",
                tempPortraitData->HeadDirection.X,
                tempPortraitData->HeadDirection.Y,
                preset.HeadDirection.X,
                preset.HeadDirection.Y);

            tempPortraitData->HeadDirection = preset.HeadDirection.ToGame();
        }

        if (hasEyeDirectionChanged)
        {
            _logger.Debug("- EyeDirection changed from {oldX}, {oldY} to {newX}, {newY}",
                tempPortraitData->EyeDirection.X,
                tempPortraitData->EyeDirection.Y,
                preset.EyeDirection.X,
                preset.EyeDirection.Y);

            tempPortraitData->EyeDirection = preset.EyeDirection.ToGame();
        }

        if (hasCameraZoomChanged)
        {
            _logger.Debug("- CameraZoom changed from {oldValue} to {newValue}",
                tempPortraitData->CameraZoom,
                preset.CameraZoom);

            tempPortraitData->CameraZoom = preset.CameraZoom;

            addonBannerEditor->CameraZoomSlider->SetValue(preset.CameraZoom);
        }

        if (hasImageRotationChanged)
        {
            _logger.Debug("- ImageRotation changed from {oldValue} to {newValue}",
                tempPortraitData->ImageRotation,
                preset.ImageRotation);

            tempPortraitData->ImageRotation = preset.ImageRotation;

            addonBannerEditor->ImageRotation->SetValue(preset.ImageRotation);
        }

        state->CharaView->ImportPortraitData(tempPortraitData);

        addonBannerEditor->PlayAnimationCheckbox->AtkComponentButton.IsChecked = false;
        addonBannerEditor->HeadFacingCameraCheckbox->AtkComponentButton.IsChecked = false;
        addonBannerEditor->EyesFacingCameraCheckbox->AtkComponentButton.IsChecked = false;

        state->SetHasChanged(
            state->HasDataChanged ||
            hasBgChanged ||
            hasFrameChanged ||
            hasDecorationChanged ||
            hasBannerTimelineChanged ||
            hasExpressionChanged ||
            hasAmbientLightingBrightnessChanged ||
            hasAmbientLightingColorChanged ||
            hasDirectionalLightingBrightnessChanged ||
            hasDirectionalLightingColorChanged ||
            hasDirectionalLightingVerticalAngleChanged ||
            hasDirectionalLightingHorizontalAngleChanged ||
            hasAnimationProgressChanged ||
            hasCameraPositionChanged ||
            hasCameraTargetChanged ||
            hasHeadDirectionChanged ||
            hasEyeDirectionChanged ||
            hasCameraZoomChanged ||
            hasImageRotationChanged
        );

        _logger.Debug("Import complete");
        return skipped;
    }

    private static int GetUnlockedIndex(AgentBannerEditorState.Dataset* dataset, ushort id)
    {
        for (var i = 0; i < dataset->UnlockedEntriesCount; i++)
        {
            var entry = dataset->UnlockedEntries[i];
            if (entry->RowId == id && entry->Row != 0)
                return i;
        }

        return 0;
    }

    private static int GetSortedIndex(AgentBannerEditorState.Dataset* dataset, ushort id)
    {
        for (var i = 0; i < dataset->SortedEntriesCount; i++)
        {
            var entry = dataset->SortedEntries[i];
            if (entry->RowId == id && entry->Row != 0)
                return i;
        }

        return 0;
    }
}
