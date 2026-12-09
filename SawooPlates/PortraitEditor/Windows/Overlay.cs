using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;

using Dalamud.Interface.Windowing;
using SawooPlates.Config;
using SawooPlates.PortraitEditor;
using SawooPlates.PortraitEditor.Enums;
using SawooPlates.PortraitEditor.Services;
using SawooPlates.PortraitEditor.Utils;
using SawooPlates.PortraitEditor.Windows;
using SawooPlates.PortraitEditor.Windows.Dialogs;
using SawooPlates.PortraitEditor.Windows.MenuBarButtons;
using SawooPlates.PortraitEditor.Windows.Overlays;

namespace SawooPlates.PortraitEditor.Windows;

public abstract unsafe class Overlay : SimpleWindow, IDisposable, IOverlay
{
    private readonly PluginConfig _pluginConfig;
    private readonly ExcelService _excelService;
    private readonly MenuBarState _state;

    private readonly ImRaii.StyleDisposable _windowPadding = new();
    private IDisposable? _theme;

    protected uint DefaultImGuiTextColor { get; set; }

    private bool _isDisposed;

    protected Overlay(WindowSystem windowSystem, TextService textService, PluginConfig pluginConfig, ExcelService excelService, MenuBarState state)
        : base(windowSystem, textService)
    {
        _pluginConfig = pluginConfig;
        _excelService = excelService;
        _state = state;
        Initialize();
    }


    public bool IsWindow
    {
        get; set
        {
            field = value;
            AllowBackgroundBlur = value;
        }
    }

    public virtual OverlayType Type => OverlayType.Full;

    private void Initialize()
    {
        DisableWindowSounds = true;
        RespectCloseHotkey = false;

        IsWindow = ImGuiHelpers.GlobalScale > 1;
        UpdateWindow();
    }

    public override void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true; // do this first, or else... recursion
            OnClose();
            base.Dispose();
        }
    }

    public override void OnClose()
    {
        _windowPadding.Dispose();

        ToggleUiVisibility(true);

        _state.CloseOverlay(GetType());

        base.OnClose();
    }

    public override bool DrawConditions()
    {
        var agnet = AgentBannerEditor.Instance();
        var addon = AddonUtil.GetAddon<AddonBannerEditor>(AgentId.BannerEditor);

        if (agnet == null || addon == null || agnet->EditorState == null || !addon->IsReady)
            return false;

        var isContextMenuOpen = addon->NumBlockingAddons != 0;
        var isCloseDialogOpen = agnet->EditorState->CloseDialogAddonId != 0;

        return IsOpen && !isContextMenuOpen && !isCloseDialogOpen;
    }

    public override void Update()
    {
        if (!IsOpen)
            return;

        IsWindow = ImStyle.Scale > 1;

        var agent = AgentBannerEditor.Instance();
        var isCloseDialogOpen =
            agent != null
            && agent->EditorState != null
            && agent->EditorState->CloseDialogAddonId != 0;

        ToggleUiVisibility(IsWindow || isCloseDialogOpen);
    }

    public override void PreDraw()
    {
        // the theme's colors and corners; padding stays as is, since the overlay fills the editor's own area
        _theme = SawooPlates.Windows.Theme.Push(spacing: false, overGame: true);

        DefaultImGuiTextColor = ImGui.GetColorU32(ImGuiCol.Text);

        if (!IsWindow)
        {
            if (Type == OverlayType.LeftPane)
                _windowPadding.Push(ImGuiStyleVar.WindowPadding, Vector2.Zero);

            WindowColor
                .Push(ImGuiCol.Text, GetLabelColor())
                .Push(ImGuiCol.WindowBg, 0);
        }

        UpdateWindow();
        base.PreDraw();
    }

    public override void Draw()
    {
        _windowPadding.Dispose();
    }

    public override void PostDraw()
    {
        base.PostDraw();
        _theme?.Dispose();
        _theme = null;
    }

    private void UpdateWindow()
    {
        if (!AddonUtil.TryGetAddon<AtkUnitBase>(AgentId.BannerEditor, out var addon))
            return;

        if (!IsWindow)
        {
            Flags |= ImGuiWindowFlags.NoSavedSettings;
            Flags |= ImGuiWindowFlags.NoDecoration;
            Flags |= ImGuiWindowFlags.NoMove;
            SizeCondition = ImGuiCond.Always;

            var scale = addon->Scale;

            if (Type == OverlayType.Full)
            {
                var windowNode = (AtkResNode*)addon->WindowNode;

                Position = ImGui.GetMainViewport().Pos + addon->Position + new Vector2(8, 40) * scale;
                Size = (windowNode->Size - new Vector2(16, 56)) * scale;
            }
            else if (Type == OverlayType.LeftPane)
            {
                Flags |= ImGuiWindowFlags.AlwaysAutoResize;

                var leftPane = addon->GetNodeById(20);

                Position = ImGui.GetMainViewport().Pos + addon->Position + leftPane->Position * scale;
                Size = leftPane->Size * scale;

                SizeConstraints = null;
            }
        }
        else
        {
            Flags &= ~ImGuiWindowFlags.NoSavedSettings;
            Flags &= ~ImGuiWindowFlags.NoDecoration;
            Flags &= ~ImGuiWindowFlags.NoMove;
            Flags &= ~ImGuiWindowFlags.AlwaysAutoResize;

            SizeCondition = ImGuiCond.Appearing;
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(400, 500),
                MaximumSize = new Vector2(4069),
            };

            Position = null;
            Size = null;
        }
    }

    private void ToggleUiVisibility(bool visible)
    {
        var addon = AddonUtil.GetAddon<AddonBannerEditor>(AgentId.BannerEditor);
        if (addon == null)
            return;

        addon->GetNodeById(20)->ToggleVisibility(visible); // LeftPane

        if (Type != OverlayType.LeftPane)
        {
            addon->GetNodeById(107)->ToggleVisibility(visible); // RightPane
            addon->GetNodeById(135)->ToggleVisibility(visible); // VerticalSeparatorNode
            addon->GetNodeById(2)->ToggleVisibility(visible); // ControlsHint
            addon->GetNodeById(131)->ToggleVisibility(visible); // CopyEquimentButton
            addon->GetNodeById(133)->ToggleVisibility(visible); // SaveButton
            addon->GetNodeById(134)->ToggleVisibility(visible); // CloseButton
            addon->GetNodeById(136)->ToggleVisibility(visible); // LowerHorizontalLine
        }
    }

    protected Color GetSectionColor()
    {
        return !GameMisc.IsLightTheme || IsWindow ? Color.Gold : Color.FromUIColor(3, true, Color.Gold);
    }

    protected Color GetLabelColor(bool isEnabled = true)
    {
        return IsWindow
            ? (isEnabled ? Color.Text : Color.Text700)
            : (isEnabled ? Color.FromUIColor(2, true, Color.Text) : Color.FromUIColor(3, true, Color.Text700));
    }
}
