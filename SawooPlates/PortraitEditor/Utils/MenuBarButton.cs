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

namespace SawooPlates.PortraitEditor.Utils;

public class MenuBarButton
{
    public virtual string Key { get; set; } = string.Empty;
    public virtual FontAwesomeIcon Icon { get; set; }
    public virtual string? TooltipText { get; set; } = null;
    public virtual bool IsActive { get; set; }
    public virtual bool IsDisabled { get; set; }

    public void Draw()
    {
        if (Icon == FontAwesomeIcon.None || string.IsNullOrEmpty(Key))
            return;

        var active = IsActive;
        var disabled = IsDisabled;

        // an open tool's button is lit in the theme's accent
        var accent = SawooPlates.Windows.Theme.Current.Accent;
        using var color = ImRaii
            .PushColor(ImGuiCol.Button, SawooPlates.Windows.Theme.WithAlpha(accent, 0.85f), active)
            .Push(ImGuiCol.ButtonActive, accent, active)
            .Push(ImGuiCol.ButtonHovered, accent, active)
            .Push(ImGuiCol.Text, SawooPlates.Windows.Theme.OnAccent, active);

        if (ImGuiUtils.IconButton(Key, Icon, TooltipText, disabled: disabled) && !disabled)
        {
            OnClick();
        }
    }

    public virtual void OnClick()
    {

    }
}
