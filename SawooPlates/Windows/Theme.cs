namespace SawooPlates.Windows;

/// <summary>Colors of one look. Everything else is worked out from these.</summary>
public sealed record ThemePalette(
    string Name,
    Vector4 Background,
    Vector4 Sidebar,
    Vector4 Surface,
    Vector4 SurfaceHovered,
    Vector4 Accent,
    Vector4 Text,
    Vector4 TextMuted,
    Vector4 Border);

/// <summary>
/// The look of the Sawoo Plates windows: a dark (or light) palette with one accent color.
/// <see cref="Push"/> styles everything drawn until it's disposed; game overlays use <see cref="Common.OverlayStyle"/>.
/// </summary>
public static class Theme
{
    private static Vector4 Rgb(int r, int g, int b, float a = 1f) => new(r / 255f, g / 255f, b / 255f, a);

    private static ThemePalette Dark(string name, Vector4 accent, Vector4 tint) => new(
        name,
        Background: Mix(Rgb(15, 15, 19, 0.97f), tint, 0.10f),
        Sidebar: Mix(Rgb(11, 11, 14, 1f), tint, 0.08f),
        Surface: Mix(Rgb(28, 28, 34, 1f), tint, 0.14f),
        SurfaceHovered: Mix(Rgb(40, 40, 48, 1f), accent, 0.18f),
        Accent: accent,
        Text: Rgb(236, 234, 230),
        TextMuted: Rgb(150, 148, 156),
        Border: WithAlpha(accent, 0.28f));

    public static readonly IReadOnlyList<ThemePalette> All =
    [
        Dark("Sawoo Gold", Rgb(217, 186, 125), Rgb(60, 48, 24)),
        Dark("Midnight", Rgb(120, 162, 255), Rgb(20, 32, 70)),
        Dark("Sakura", Rgb(244, 150, 190), Rgb(70, 26, 48)),
        Dark("Jade", Rgb(96, 212, 160), Rgb(14, 60, 44)),
        Dark("Amethyst", Rgb(178, 140, 255), Rgb(44, 26, 76)),
        Dark("Crimson", Rgb(232, 96, 104), Rgb(72, 16, 22)),
        Dark("Ocean", Rgb(84, 200, 232), Rgb(12, 48, 64)),
        Dark("Ember", Rgb(250, 152, 80), Rgb(72, 34, 12)),
        Dark("Forest", Rgb(160, 204, 104), Rgb(30, 54, 18)),
        Dark("Rose Gold", Rgb(232, 170, 150), Rgb(66, 38, 34)),
        Dark("Slate", Rgb(176, 186, 204), Rgb(30, 36, 46)),
        // parchment rather than white, so it doesn't glare
        new("Ivory",
            Background: Rgb(224, 216, 200, 0.98f),
            Sidebar: Rgb(206, 196, 177),
            Surface: Rgb(235, 228, 214),
            SurfaceHovered: Rgb(219, 206, 180),
            Accent: Rgb(146, 98, 28),
            Text: Rgb(32, 28, 22),
            TextMuted: Rgb(96, 87, 74),
            Border: Rgb(146, 98, 28, 0.42f)),
    ];

    public static ThemePalette Current { get; private set; } = All[0];

    public static IReadOnlyList<string> Names { get; } = All.Select(t => t.Name).ToList();

    /// <summary>Switches to the named theme; unknown names fall back to the first.</summary>
    public static void Use(string? name)
        => Current = All.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    public static bool IsLight(ThemePalette palette) => Luma(palette.Background) > 0.5f;

    public static Vector4 Mix(Vector4 a, Vector4 b, float t)
        => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, a.W);

    public static Vector4 WithAlpha(Vector4 color, float alpha) => color with { W = alpha };

    private static float Luma(Vector4 c) => 0.299f * c.X + 0.587f * c.Y + 0.114f * c.Z;

    /// <summary>Accent fill for the selected item and filled buttons.</summary>
    public static Vector4 AccentSoft => WithAlpha(Current.Accent, IsLight(Current) ? 0.22f : 0.20f);

    /// <summary>Text drawn on top of the accent color.</summary>
    public static Vector4 OnAccent => Luma(Current.Accent) > 0.55f ? new Vector4(0.08f, 0.07f, 0.06f, 1f) : Vector4.One;

    /// <summary>Styles a whole window with the current theme until disposed.</summary>
    /// <param name="spacing">False for windows laid out to fit a game window: they keep their own padding and spacing.</param>
    /// <param name="overGame">For windows drawn over a game window: a light theme turns dark there, so text stays readable over the game's art.</param>
    public static IDisposable Push(bool spacing = true, bool overGame = false)
    {
        var t = overGame && IsLight(Current) ? Dark(Current.Name, Current.Accent, Rgb(60, 48, 24)) : Current;
        var scale = ImGuiHelpers.GlobalScale;

        var frame = Mix(t.Surface, t.Background, 0.35f);
        var button = Mix(t.Surface, t.Accent, 0.10f);

        var colors = ImRaii.PushColor(ImGuiCol.WindowBg, t.Background)
            .Push(ImGuiCol.ChildBg, Vector4.Zero)
            .Push(ImGuiCol.PopupBg, WithAlpha(Mix(t.Surface, t.Background, 0.2f), 0.98f))
            .Push(ImGuiCol.ModalWindowDimBg, new Vector4(0, 0, 0, 0.45f))
            .Push(ImGuiCol.Border, t.Border)
            .Push(ImGuiCol.BorderShadow, Vector4.Zero)
            .Push(ImGuiCol.Text, t.Text)
            .Push(ImGuiCol.TextDisabled, t.TextMuted)
            .Push(ImGuiCol.TextSelectedBg, WithAlpha(t.Accent, 0.35f))
            .Push(ImGuiCol.FrameBg, frame)
            .Push(ImGuiCol.FrameBgHovered, Mix(frame, t.Accent, 0.12f))
            .Push(ImGuiCol.FrameBgActive, Mix(frame, t.Accent, 0.22f))
            .Push(ImGuiCol.TitleBg, t.Sidebar)
            .Push(ImGuiCol.TitleBgActive, Mix(t.Sidebar, t.Accent, 0.12f))
            .Push(ImGuiCol.TitleBgCollapsed, t.Sidebar)
            .Push(ImGuiCol.MenuBarBg, t.Sidebar)
            .Push(ImGuiCol.ScrollbarBg, Vector4.Zero)
            .Push(ImGuiCol.ScrollbarGrab, WithAlpha(t.TextMuted, 0.30f))
            .Push(ImGuiCol.ScrollbarGrabHovered, WithAlpha(t.Accent, 0.55f))
            .Push(ImGuiCol.ScrollbarGrabActive, WithAlpha(t.Accent, 0.80f))
            .Push(ImGuiCol.CheckMark, t.Accent)
            .Push(ImGuiCol.SliderGrab, WithAlpha(t.Accent, 0.75f))
            .Push(ImGuiCol.SliderGrabActive, t.Accent)
            .Push(ImGuiCol.Button, button)
            .Push(ImGuiCol.ButtonHovered, Mix(button, t.Accent, 0.28f))
            .Push(ImGuiCol.ButtonActive, Mix(button, t.Accent, 0.45f))
            .Push(ImGuiCol.Header, Mix(t.Surface, t.Accent, 0.14f))
            .Push(ImGuiCol.HeaderHovered, Mix(t.Surface, t.Accent, 0.26f))
            .Push(ImGuiCol.HeaderActive, Mix(t.Surface, t.Accent, 0.38f))
            .Push(ImGuiCol.Separator, WithAlpha(t.Border, t.Border.W * 0.9f))
            .Push(ImGuiCol.SeparatorHovered, WithAlpha(t.Accent, 0.6f))
            .Push(ImGuiCol.SeparatorActive, t.Accent)
            .Push(ImGuiCol.ResizeGrip, WithAlpha(t.Accent, 0.15f))
            .Push(ImGuiCol.ResizeGripHovered, WithAlpha(t.Accent, 0.45f))
            .Push(ImGuiCol.ResizeGripActive, WithAlpha(t.Accent, 0.75f))
            .Push(ImGuiCol.Tab, t.Surface)
            .Push(ImGuiCol.TabHovered, Mix(t.Surface, t.Accent, 0.30f))
            .Push(ImGuiCol.TabActive, Mix(t.Surface, t.Accent, 0.22f))
            .Push(ImGuiCol.TableHeaderBg, t.Surface)
            .Push(ImGuiCol.TableBorderStrong, t.Border)
            .Push(ImGuiCol.TableBorderLight, WithAlpha(t.Border, t.Border.W * 0.6f))
            .Push(ImGuiCol.TableRowBgAlt, WithAlpha(t.Surface, 0.35f))
            .Push(ImGuiCol.NavHighlight, t.Accent);

        var style = ImRaii.PushStyle(ImGuiStyleVar.WindowRounding, 10f * scale)
            .Push(ImGuiStyleVar.ChildRounding, 8f * scale)
            .Push(ImGuiStyleVar.FrameRounding, 6f * scale)
            .Push(ImGuiStyleVar.PopupRounding, 8f * scale)
            .Push(ImGuiStyleVar.GrabRounding, 6f * scale)
            .Push(ImGuiStyleVar.TabRounding, 6f * scale)
            .Push(ImGuiStyleVar.ScrollbarRounding, 8f * scale)
            .Push(ImGuiStyleVar.ScrollbarSize, 10f * scale)
            .Push(ImGuiStyleVar.FramePadding, new Vector2(9, 5) * scale, spacing)
            .Push(ImGuiStyleVar.ItemSpacing, new Vector2(8, 6) * scale, spacing)
            .Push(ImGuiStyleVar.WindowBorderSize, 1f)
            .Push(ImGuiStyleVar.FrameBorderSize, 0f)
            .Push(ImGuiStyleVar.PopupBorderSize, 1f);

        return new Scope(style, colors);
    }

    private sealed class Scope(IDisposable style, IDisposable colors) : IDisposable
    {
        public void Dispose()
        {
            colors.Dispose();
            style.Dispose();
        }
    }
}
