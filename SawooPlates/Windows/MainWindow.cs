using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using SawooPlates.Capture;
using SawooPlates.Config;
using SawooPlates.Windows.Tabs;

namespace SawooPlates.Windows;

/// <summary>
/// The Sawoo Plates window: pages on a sidebar at the left, the open page at the right, in the chosen theme.
/// </summary>
public sealed class MainWindow : Window
{
    public enum Tab { Recent, Presets, Share, Settings, About }

    private sealed record Page(Tab Tab, string Label, FontAwesomeIcon Icon, string Subtitle, Action Draw);

    private readonly IDalamudPluginInterface _pluginInterface;
    private readonly PresetsTab _presetsTab;
    private readonly ShareTab _shareTab;
    private readonly ShareService _share;
    private readonly Page[] _pages;
    private readonly Dictionary<Tab, float> _hover = [];

    private Tab _current = Tab.Recent;
    private bool _steppedAside;
    private IDisposable? _theme;
    private IDisposable? _windowPadding;

    public MainWindow(IDalamudPluginInterface pluginInterface, PluginConfig config, RecentTab recentTab, PresetsTab presetsTab, ShareTab shareTab,
        SettingsTab settingsTab, ShareService share, WindowHandoff handoff)
        : base("Sawoo Plates##SawooPlatesMain")
    {
        _pluginInterface = pluginInterface;
        _presetsTab = presetsTab;
        _shareTab = shareTab;
        _share = share;

        Theme.Use(config.Theme);

        _pages =
        [
            new(Tab.Recent, "Recent", FontAwesomeIcon.History, "Plates and portraits you've seen lately.", recentTab.Draw),
            new(Tab.Presets, "Presets", FontAwesomeIcon.Th, "Your saved portraits, with tags and thumbnails.", presetsTab.Draw),
            new(Tab.Share, "Share", FontAwesomeIcon.ShareAlt, "Portrait and plate codes, from and for ffxivcharacrad.xyz.", shareTab.Draw),
            new(Tab.Settings, "Settings", FontAwesomeIcon.Cog, "How Sawoo Plates looks and behaves.", settingsTab.Draw),
            new(Tab.About, "About", FontAwesomeIcon.InfoCircle, "Commands and links.", DrawAbout),
        ];

        // out of the way while an editor it opened is in use, back when that editor closes
        handoff.Visibility += visible =>
        {
            if (!visible && IsOpen)
            {
                _steppedAside = true;
                IsOpen = false;
            }
            else if (visible && _steppedAside)
            {
                _steppedAside = false;
                IsOpen = true;
            }
        };

        Size = new Vector2(1180, 780);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(860, 600),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
        Flags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
    }

    public void Open(Tab tab)
    {
        Select(tab);
        _steppedAside = false;
        IsOpen = true;
        BringToFront();
    }

    /// <summary>Opens Presets with one preset selected.</summary>
    public void ShowPreset(Guid id)
    {
        _presetsTab.Select(id);
        Open(Tab.Presets);
    }

    private void Select(Tab tab)
    {
        if (_current == Tab.Share && tab != Tab.Share)
            _shareTab.OnHidden();
        _current = tab;
    }

    public override void PreDraw()
    {
        _theme = Theme.Push();
        // the sidebar reaches the window's edges; pages get their own padding
        _windowPadding = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
    }

    public override void PostDraw()
    {
        _windowPadding?.Dispose();
        _windowPadding = null;
        _theme?.Dispose();
        _theme = null;
    }

    public override void Draw()
    {
        // children below use the normal padding again
        _windowPadding?.Dispose();
        _windowPadding = null;

        DrawSidebar();
        ImGui.SameLine(0, 0);
        DrawContent();
    }

    // ---- sidebar

    private void DrawSidebar()
    {
        var t = Theme.Current;
        var width = 200 * Ui.Scale;

        using var color = ImRaii.PushColor(ImGuiCol.ChildBg, t.Sidebar);
        using var style = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(10, 14) * Ui.Scale)
            .Push(ImGuiStyleVar.ChildRounding, 0f);
        using var child = ImRaii.Child("##Sidebar", new Vector2(width, -1), false, ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar);
        if (!child)
            return;

        // title
        ImGui.Dummy(new Vector2(0, 2 * Ui.Scale));
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 6 * Ui.Scale);
        Ui.Icon(FontAwesomeIcon.IdBadge, t.Accent);
        ImGui.SameLine(0, 8 * Ui.Scale);
        using (ImRaii.PushColor(ImGuiCol.Text, t.Text))
        {
            ImGui.SetWindowFontScale(1.15f);
            ImGui.TextUnformatted("Sawoo Plates");
            ImGui.SetWindowFontScale(1f);
        }

        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 6 * Ui.Scale);
        ImGui.TextColored(t.TextMuted, $"v{_pluginInterface.Manifest.AssemblyVersion}");
        ImGui.Dummy(new Vector2(0, 10 * Ui.Scale));

        foreach (var page in _pages)
            NavItem(page);

        DrawClipboardStatus();
    }

    private void NavItem(Page page)
    {
        var t = Theme.Current;
        var size = new Vector2(ImGui.GetContentRegionAvail().X, 34 * Ui.Scale);
        var pos = ImGui.GetCursorScreenPos();
        var selected = _current == page.Tab;

        if (ImGui.InvisibleButton($"##Nav{page.Tab}", size))
            Select(page.Tab);

        var hovered = ImGui.IsItemHovered();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

        // fade the hover in and out
        var target = hovered ? 1f : 0f;
        var value = _hover.GetValueOrDefault(page.Tab);
        value += (target - value) * Math.Min(1f, ImGui.GetIO().DeltaTime * 14f);
        _hover[page.Tab] = value;

        var draw = ImGui.GetWindowDrawList();
        var rounding = 7f * Ui.Scale;
        if (selected)
        {
            draw.AddRectFilled(pos, pos + size, ImGui.ColorConvertFloat4ToU32(Theme.AccentSoft), rounding);
            draw.AddRectFilled(pos + new Vector2(0, 7 * Ui.Scale), pos + new Vector2(3 * Ui.Scale, size.Y - 7 * Ui.Scale),
                ImGui.ColorConvertFloat4ToU32(t.Accent), 2f * Ui.Scale);
        }
        else if (value > 0.01f)
        {
            draw.AddRectFilled(pos, pos + size, ImGui.ColorConvertFloat4ToU32(Theme.WithAlpha(t.SurfaceHovered, 0.9f * value)), rounding);
        }

        var textColor = selected ? t.Accent : Theme.Mix(t.TextMuted, t.Text, value);
        var x = pos.X + 14 * Ui.Scale + value * 2 * Ui.Scale;

        string icon = page.Icon.ToIconString();
        Vector2 iconSize;
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            iconSize = ImGui.CalcTextSize(icon);
            draw.AddText(new Vector2(x + (18 * Ui.Scale - iconSize.X) / 2, pos.Y + (size.Y - iconSize.Y) / 2), ImGui.ColorConvertFloat4ToU32(textColor), icon);
        }

        var labelSize = ImGui.CalcTextSize(page.Label);
        draw.AddText(new Vector2(x + 28 * Ui.Scale, pos.Y + (size.Y - labelSize.Y) / 2), ImGui.ColorConvertFloat4ToU32(selected ? t.Text : textColor), page.Label);

        ImGui.Dummy(new Vector2(0, 2 * Ui.Scale));
    }

    /// <summary>At the bottom of the sidebar: what's on the clipboard, a click away from using it.</summary>
    private void DrawClipboardStatus()
    {
        var t = Theme.Current;
        var code = _share.Clipboard;
        var height = 56 * Ui.Scale;
        var bottom = ImGui.GetWindowHeight() - ImGui.GetStyle().WindowPadding.Y - height;
        if (ImGui.GetCursorPosY() < bottom)
            ImGui.SetCursorPosY(bottom);

        var pos = ImGui.GetCursorScreenPos();
        var size = new Vector2(ImGui.GetContentRegionAvail().X, height);
        if (ImGui.InvisibleButton("##ClipboardStatus", size))
            Select(Tab.Share);

        var hovered = ImGui.IsItemHovered();
        if (hovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(code == null ? "Copy a code on ffxivcharacrad.xyz to use it here." : "Open Share to use it.");
        }

        var draw = ImGui.GetWindowDrawList();
        var on = code != null;
        draw.AddRectFilled(pos, pos + size, ImGui.ColorConvertFloat4ToU32(hovered ? t.SurfaceHovered : t.Surface), 8 * Ui.Scale);
        draw.AddRect(pos, pos + size, ImGui.ColorConvertFloat4ToU32(on ? Theme.WithAlpha(t.Accent, 0.6f) : t.Border), 8 * Ui.Scale);

        var padding = new Vector2(10, 9) * Ui.Scale;
        using (ImRaii.PushFont(UiBuilder.IconFont))
            draw.AddText(pos + padding, ImGui.ColorConvertFloat4ToU32(on ? t.Accent : t.TextMuted), FontAwesomeIcon.Clipboard.ToIconString());
        draw.AddText(pos + padding + new Vector2(22 * Ui.Scale, 0), ImGui.ColorConvertFloat4ToU32(t.Text), "Clipboard");
        draw.AddText(pos + padding + new Vector2(0, ImGui.GetTextLineHeightWithSpacing()), ImGui.ColorConvertFloat4ToU32(on ? t.Accent : t.TextMuted),
            code == null ? "No code" : Capitalize(ShareService.Describe(code)));
    }

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    // ---- content

    private void DrawContent()
    {
        var page = _pages.First(p => p.Tab == _current);

        using var style = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(20, 16) * Ui.Scale);
        using var child = ImRaii.Child("##Content", new Vector2(-1, -1), false, ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar);
        if (!child)
            return;

        style.Pop();
        Ui.PageHeader(page.Label, page.Subtitle);

        using var pageChild = ImRaii.Child($"##{page.Tab}Content");
        if (pageChild)
            page.Draw();
    }

    private void DrawAbout()
    {
        using (Ui.Card("AboutPlugin", "Sawoo Plates", FontAwesomeIcon.IdBadge, $"{_pluginInterface.Manifest.AssemblyVersion} · by Sayuuryi"))
        {
            using (ImRaii.TextWrapPos(0))
                ImGui.TextColored(Ui.Dim, "Extra tools for the Portrait Editor and Adventurer Plates: preset codes, a preset library, plates you've seen, and plate designs you can use.");
            ImGui.Spacing();
            if (Ui.Button(FontAwesomeIcon.Globe, "GitHub"))
                Util.OpenLink("https://github.com/Sayuuryi/SawooPlates");
        }

        using (Ui.Card("AboutCommands", "Commands", FontAwesomeIcon.Terminal))
        {
            Command("/splates", "Open this window");
            Command("/splates share", "Open Share");
            Command("/splates config", "Open the settings");
        }

        using (Ui.Card("AboutCodes", "Codes", FontAwesomeIcon.ShareAlt))
        {
            using (ImRaii.TextWrapPos(0))
            {
                ImGui.TextColored(Ui.Dim, "Portrait codes (HTPS), plate style codes (CCTC) and the JSON files are the same as on ffxivcharacrad.xyz, " +
                                          "so codes can be copied between the site and the game in both directions.");
            }

            ImGui.Spacing();
            if (Ui.Button(FontAwesomeIcon.Globe, "Open ffxivcharacrad.xyz"))
                Util.OpenLink(ShareTab.Site);
        }
    }

    private static void Command(string command, string text)
    {
        ImGui.TextColored(Ui.Accent, command);
        ImGui.SameLine(170 * Ui.Scale);
        ImGui.TextUnformatted(text);
    }
}
