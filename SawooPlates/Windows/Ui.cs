using Dalamud.Interface.Components;
using Dalamud.Interface.Textures;
using SawooPlates.Capture;

namespace SawooPlates.Windows;

/// <summary>Small drawing helpers shared by the tabs, so everything looks the same.</summary>
public static class Ui
{
    public static readonly Vector4 Good = new(0.47f, 0.84f, 0.47f, 1f);
    public static readonly Vector4 Bad = new(0.96f, 0.50f, 0.42f, 1f);
    public static readonly Vector4 Warn = new(0.95f, 0.78f, 0.35f, 1f);

    /// <summary>Accent color of the current theme.</summary>
    public static Vector4 Accent => Theme.Current.Accent;

    public static float Scale => ImGuiHelpers.GlobalScale;

    public static Vector4 Dim => ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled];

    /// <summary>
    /// A rounded panel with a soft border and a title, for one group of things on a page.
    /// Its height follows what's drawn in it. Returns what to dispose when the content is done.
    /// </summary>
    public static IDisposable Card(string id, string title, FontAwesomeIcon icon, string? note = null)
    {
        var t = Theme.Current;
        var padding = new Vector2(14, 12) * Scale;

        // this ImGui has no auto-height child: use the height the content took last frame
        var key = ImGui.GetID($"##Card{id}");
        var height = CardHeights.TryGetValue(key, out var h) ? h : 80 * Scale;

        using (ImRaii.PushColor(ImGuiCol.ChildBg, t.Surface).Push(ImGuiCol.Border, t.Border))
        using (ImRaii.PushStyle(ImGuiStyleVar.ChildRounding, 10f * Scale).Push(ImGuiStyleVar.ChildBorderSize, 1f).Push(ImGuiStyleVar.WindowPadding, padding))
            ImGui.BeginChild($"##Card{id}", new Vector2(-1, height), true, ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);

        Icon(icon, t.Accent);
        ImGui.SameLine(0, 8 * Scale);
        ImGui.TextUnformatted(title);
        if (note != null)
        {
            ImGui.SameLine(0, 10 * Scale);
            ImGui.TextColored(Dim, note);
        }

        ImGui.Dummy(new Vector2(0, 2 * Scale));

        return new CardScope(key, padding.Y);
    }

    private static readonly Dictionary<uint, float> CardHeights = [];

    private sealed class CardScope(uint key, float padding) : IDisposable
    {
        public void Dispose()
        {
            // where the content ended, plus the bottom padding
            CardHeights[key] = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + padding;
            ImGui.EndChild();
            ImGui.Dummy(new Vector2(0, 4 * Scale));
        }
    }

    /// <summary>Big title of a page with a short line under it.</summary>
    public static void PageHeader(string title, string subtitle)
    {
        using (ImRaii.PushColor(ImGuiCol.Text, Theme.Current.Text))
        using (ImRaii.PushFont(UiBuilder.DefaultFont))
        {
            ImGui.SetWindowFontScale(1.25f);
            ImGui.TextUnformatted(title);
            ImGui.SetWindowFontScale(1f);
        }

        ImGui.TextColored(Dim, subtitle);

        // thin accent line that fades out
        var pos = ImGui.GetCursorScreenPos() + new Vector2(0, 4 * Scale);
        var width = ImGui.GetContentRegionAvail().X;
        var accent = ImGui.ColorConvertFloat4ToU32(Theme.Current.Accent);
        var clear = ImGui.ColorConvertFloat4ToU32(Theme.WithAlpha(Theme.Current.Accent, 0f));
        ImGui.GetWindowDrawList().AddRectFilledMultiColor(pos, pos + new Vector2(width * 0.6f, 2 * Scale), accent, clear, clear, accent);
        ImGui.Dummy(new Vector2(0, 12 * Scale));
    }

    /// <summary>Small rounded label, filled when <paramref name="on"/>.</summary>
    public static void Chip(string text, bool on, FontAwesomeIcon? icon = null)
    {
        var t = Theme.Current;
        var padding = new Vector2(8, 2) * Scale;
        var iconText = icon?.ToIconString();
        Vector2 iconSize;
        using (ImRaii.PushFont(UiBuilder.IconFont))
            iconSize = iconText != null ? ImGui.CalcTextSize(iconText) : Vector2.Zero;

        var textSize = ImGui.CalcTextSize(text);
        var gap = iconText != null ? 5 * Scale : 0;
        var size = new Vector2(iconSize.X + gap + textSize.X, Math.Max(iconSize.Y, textSize.Y)) + padding * 2;
        var pos = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();

        var fill = on ? Theme.AccentSoft : Theme.WithAlpha(t.TextMuted, 0.10f);
        var color = on ? t.Accent : t.TextMuted;
        draw.AddRectFilled(pos, pos + size, ImGui.ColorConvertFloat4ToU32(fill), size.Y / 2);
        draw.AddRect(pos, pos + size, ImGui.ColorConvertFloat4ToU32(Theme.WithAlpha(color, 0.45f)), size.Y / 2);

        var x = pos.X + padding.X;
        if (iconText != null)
        {
            using (ImRaii.PushFont(UiBuilder.IconFont))
                draw.AddText(new Vector2(x, pos.Y + (size.Y - iconSize.Y) / 2), ImGui.ColorConvertFloat4ToU32(color), iconText);
            x += iconSize.X + gap;
        }

        draw.AddText(new Vector2(x, pos.Y + (size.Y - textSize.Y) / 2), ImGui.ColorConvertFloat4ToU32(color), text);
        ImGui.Dummy(size);
    }

    /// <summary>Button filled with the accent color, for the main action of a card.</summary>
    public static bool AccentButton(FontAwesomeIcon icon, string text, bool disabled = false, string? tooltip = null)
    {
        var accent = Theme.Current.Accent;
        using var colors = ImRaii.PushColor(ImGuiCol.Button, Theme.WithAlpha(accent, 0.85f), !disabled)
            .Push(ImGuiCol.ButtonHovered, accent, !disabled)
            .Push(ImGuiCol.ButtonActive, Theme.Mix(accent, Vector4.One, 0.2f), !disabled)
            .Push(ImGuiCol.Text, Theme.OnAccent, !disabled);
        return Button(icon, text, disabled, tooltip);
    }

    /// <summary>Gold section title with a count, followed by a separator.</summary>
    public static void Section(string title, string? right = null)
    {
        ImGui.Spacing();
        var left = ImGui.GetCursorScreenPos().X;
        var width = ImGui.GetContentRegionAvail().X;
        ImGui.TextColored(Accent, title);
        if (right != null)
        {
            // count or note at the right edge, away from the title
            ImGui.SameLine();
            var x = Math.Max(ImGui.GetCursorScreenPos().X, left + width - ImGui.CalcTextSize(right).X);
            ImGui.SetCursorScreenPos(new Vector2(x, ImGui.GetCursorScreenPos().Y));
            ImGui.TextColored(Dim, right);
        }

        ImGui.Separator();
        ImGui.Spacing();
    }

    /// <summary>
    /// Top row: the picture at a fixed size with <paramref name="beside"/> next to it. Below: everything else,
    /// in an area that scrolls by itself. The window's size never changes the picture.
    /// When there's no room next to the picture, <paramref name="beside"/> is drawn at the end of the lower area.
    /// </summary>
    public static void DetailLayout(string id, float visualWidth, Action visual, Action beside, Action below)
    {
        var gap = 14 * Scale;
        var roomBeside = ImGui.GetContentRegionAvail().X - visualWidth - gap >= 220 * Scale;

        using (ImRaii.Group())
            visual();

        var visualHeight = ImGui.GetItemRectSize().Y;

        if (roomBeside)
        {
            ImGui.SameLine(0, gap);
            using var child = ImRaii.Child($"##{id}Beside", new Vector2(-1, visualHeight), false);
            if (child)
                beside();
        }

        ImGui.Dummy(new Vector2(0, 6 * Scale));

        using var lower = ImRaii.Child($"##{id}Below", new Vector2(-1, -1), false);
        if (!lower)
            return;

        below();

        if (!roomBeside)
        {
            ImGui.Spacing();
            beside();
        }
    }

    /// <summary>Width of the picture: a fixed size, the same whatever the window size.</summary>
    public static float VisualWidth(bool hasPlate) => (hasPlate ? 480 : 200) * Scale;

    public static bool Button(FontAwesomeIcon icon, string text, bool disabled = false, string? tooltip = null)
    {
        bool clicked;
        using (ImRaii.Disabled(disabled))
            clicked = ImGuiComponents.IconButtonWithText(icon, text);

        if (tooltip != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(tooltip);

        return clicked && !disabled;
    }

    /// <summary>Full width of an icon-only button, padding included, to place it against the right edge.</summary>
    public static float IconButtonWidth(FontAwesomeIcon icon)
    {
        using (ImRaii.PushFont(UiBuilder.IconFont))
            return ImGui.CalcTextSize(icon.ToIconString()).X + ImGui.GetStyle().FramePadding.X * 2;
    }

    public static bool IconButton(string id, FontAwesomeIcon icon, string tooltip, bool disabled = false)
    {
        bool clicked;
        using (ImRaii.PushId(id))
        using (ImRaii.Disabled(disabled))
            clicked = ImGuiComponents.IconButton(icon);

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(tooltip);

        return clicked && !disabled;
    }

    /// <summary>
    /// Trash button that only works while Ctrl is held, so nothing gets deleted by a stray click.
    /// Turns red while Ctrl is down.
    /// </summary>
    public static bool CtrlDeleteButton(string id, string what, string? text = null)
    {
        var ctrl = ImGui.GetIO().KeyCtrl;
        bool clicked;

        using (ImRaii.PushId(id))
        using (ImRaii.PushColor(ImGuiCol.Text, Bad, !ctrl))
        {
            clicked = text == null
                ? ImGuiComponents.IconButton(FontAwesomeIcon.Trash)
                : ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Trash, text);
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(ctrl ? what : $"{what}\nHold Ctrl and click.");

        return clicked && ctrl;
    }

    public static void Icon(FontAwesomeIcon icon, Vector4? color = null)
    {
        using (ImRaii.PushColor(ImGuiCol.Text, color ?? Vector4.One, color != null))
        using (ImRaii.PushFont(UiBuilder.IconFont))
            ImGui.Text(icon.ToIconString());
    }

    /// <summary>Check, cross or question mark, with a tooltip saying where it is or how to get it.</summary>
    public static void OwnBadge(Ownership ownership, bool tooltip = true)
    {
        switch (ownership.State)
        {
            case OwnState.Have:
                Icon(FontAwesomeIcon.Check, Good);
                if (tooltip && ImGui.IsItemHovered())
                    ImGui.SetTooltip(ownership.Where is { } where ? $"You have this ({where})" : "You have this");
                break;

            case OwnState.Missing:
                Icon(FontAwesomeIcon.Times, Bad);
                if (tooltip && ImGui.IsItemHovered())
                {
                    using var tip = ImRaii.Tooltip();
                    ImGui.TextColored(Bad, "You don't have this");
                    if (ownership.Hint != null)
                    {
                        using (ImRaii.TextWrapPos(ImGui.GetFontSize() * 22))
                            ImGui.TextUnformatted(ownership.Hint);
                    }
                }
                break;

            default:
                Icon(FontAwesomeIcon.Question, Dim);
                if (tooltip && ImGui.IsItemHovered() && ownership.Hint != null)
                {
                    using var tip = ImRaii.Tooltip();
                    using (ImRaii.TextWrapPos(ImGui.GetFontSize() * 22))
                        ImGui.TextUnformatted(ownership.Hint);
                }
                break;
        }
    }

    /// <summary>Draws a game texture scaled to fit inside a square box, centered, keeping its aspect ratio.</summary>
    /// <summary>Draws a game image as large as fits in the box, keeping its shape.</summary>
    public static void ImageFit(ITextureProvider textures, uint iconId, Vector2 box)
    {
        if (iconId == 0
            || !textures.TryGetFromGameIcon(new GameIconLookup(iconId), out var texture)
            || !texture.TryGetWrap(out var wrap, out _))
        {
            ImGui.Dummy(box);
            return;
        }

        var scale = Math.Min(box.X / wrap.Width, box.Y / wrap.Height);
        ImGui.Image(wrap.Handle, new Vector2(wrap.Width, wrap.Height) * scale);
    }

    public static void IconFit(ITextureProvider textures, uint iconId, float box)
    {
        var start = ImGui.GetCursorPos();
        if (iconId != 0
            && textures.TryGetFromGameIcon(new GameIconLookup(iconId), out var texture)
            && texture.TryGetWrap(out var wrap, out _))
        {
            var w = (float)wrap.Width;
            var h = (float)wrap.Height;
            var scale = box / Math.Max(w, h);
            var size = new Vector2(w * scale, h * scale);
            ImGui.SetCursorPos(start + (new Vector2(box) - size) / 2f);
            ImGui.Image(wrap.Handle, size);
        }

        ImGui.SetCursorPos(start);
        ImGui.Dummy(new Vector2(box));
    }

    public static void JobIcon(ITextureProvider textures, byte jobId, float size)
    {
        if (jobId == 0)
        {
            ImGui.Dummy(new Vector2(size));
            return;
        }

        textures.DrawIcon(62100u + jobId, size);
    }

    /// <summary>A small colored square for a dye, with its name next to it.</summary>
    public static void DyeChip(uint rgb, string name)
    {
        var size = ImGui.GetTextLineHeight() * 0.8f;
        var pos = ImGui.GetCursorScreenPos() + new Vector2(0, (ImGui.GetTextLineHeight() - size) / 2f);
        var color = new Vector4(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(pos, pos + new Vector2(size), ImGui.ColorConvertFloat4ToU32(color), 2f * Scale);
        draw.AddRect(pos, pos + new Vector2(size), ImGui.GetColorU32(ImGuiCol.Border), 2f * Scale);
        ImGui.Dummy(new Vector2(size, ImGui.GetTextLineHeight()));
        ImGui.SameLine(0, 4 * Scale);
        ImGui.TextColored(Dim, name);
    }

    /// <summary>Centered icon, title and one line of text for empty lists.</summary>
    public static void EmptyState(FontAwesomeIcon icon, string title, string text)
    {
        var avail = ImGui.GetContentRegionAvail();
        var left = ImGui.GetCursorPosX(); // centered in the space that's left, not from the window's edge
        var wrap = Math.Min(avail.X - 40 * Scale, 360 * Scale);
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + Math.Max(0, avail.Y * 0.3f));

        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            var iconSize = ImGui.CalcTextSize(icon.ToIconString());
            ImGui.SetCursorPosX(left + (avail.X - iconSize.X) / 2f);
            ImGui.TextColored(Dim, icon.ToIconString());
        }

        ImGui.Spacing();
        var titleSize = ImGui.CalcTextSize(title);
        ImGui.SetCursorPosX(left + (avail.X - titleSize.X) / 2f);
        ImGui.TextUnformatted(title);

        var textSize = ImGui.CalcTextSize(text, wrapWidth: wrap);
        ImGui.SetCursorPosX(left + (avail.X - textSize.X) / 2f);
        using (ImRaii.PushColor(ImGuiCol.Text, Dim))
        using (ImRaii.TextWrapPos(ImGui.GetCursorPosX() + wrap))
            ImGui.TextUnformatted(text);
    }

    public static string TimeAgo(DateTimeOffset time)
    {
        var span = DateTimeOffset.UtcNow - time;
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes}m ago";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours}h ago";
        if (span.TotalDays < 30) return $"{(int)span.TotalDays}d ago";
        return time.ToLocalTime().ToString("d MMM yyyy");
    }

    public static FontAwesomeIcon SourceIcon(CaptureSource source) => source switch
    {
        CaptureSource.PartyPortrait => FontAwesomeIcon.Users,
        CaptureSource.MvpVote => FontAwesomeIcon.Trophy,
        _ => FontAwesomeIcon.IdCard,
    };

    public static string SourceName(CaptureSource source) => source switch
    {
        CaptureSource.PartyPortrait => "Party portrait",
        CaptureSource.MvpVote => "MVP vote",
        _ => "Adventurer Plate",
    };
}
