using Dalamud.Interface.Textures;
using Lumina.Data.Files;
using SawooPlates.PortraitEditor.Utils;
using SawooPlates.Windows;

namespace SawooPlates.Capture;

/// <summary>
/// Builds a picture of a whole Adventurer Plate, or of a portrait alone, from the game's own textures and a saved
/// portrait image. Parts are placed as <see cref="PlateRenderer"/> places them on screen; everything around the
/// plate stays transparent, so the picture can be pasted on ffxivcharacrad.xyz as it is.
/// </summary>
public sealed class PlateImageService(IPluginLog log, IDataManager dataManager, ITextureProvider textures, ExcelService excel, PlateRenderer renderer)
{
    /// <summary>Pixels per layout unit: the portrait slot is 256 units wide, so the portrait keeps about its own size.</summary>
    private const float Scale = 2f;

    /// <summary>Native size of a portrait image.</summary>
    private const uint PortraitW = 576, PortraitH = 960;

    /// <summary>
    /// The plate with the portrait in it, or the portrait alone when <paramref name="plate"/> is null.
    /// <paramref name="portrait"/> is the character image (with or without background); it isn't disposed here.
    /// Can run on any thread. Null when nothing could be built.
    /// </summary>
    public BgraImage? Build(PlateDesignData? plate, PortraitPresetData preset, BgraImage? portrait, bool frameKnown = true, bool decorationKnown = true)
    {
        try
        {
            using var portraitImage = BuildPortrait(preset, portrait, frameKnown, decorationKnown);
            if (plate == null)
                return portraitImage.Clone();

            var layers = renderer.BuildLayers(plate);
            var (minX, minY, maxX, maxY) = PlateRenderer.Bounds(layers);
            var canvas = BgraImage.Create(Px(maxX - minX), Px(maxY - minY));

            foreach (var layer in layers)
            {
                var x = (int)MathF.Round((layer.X - minX) * Scale);
                var y = (int)MathF.Round((layer.Y - minY) * Scale);
                var w = Px(layer.W);
                var h = Px(layer.H);

                if (layer.IsPortrait)
                {
                    using var slot = portraitImage.Clone();
                    slot.Resize(w, h);
                    canvas.DrawAt(slot, x, y);
                    continue;
                }

                using var part = LoadIcon(layer.IconId, w, h);
                if (part != null)
                    canvas.DrawAt(part, x, y);
            }

            return canvas;
        }
        catch (Exception ex)
        {
            log.Error(ex, "Could not build the plate image");
            return null;
        }
    }

    /// <summary>Background, character, frame and accent, at the portrait's own size.</summary>
    private BgraImage BuildPortrait(PortraitPresetData preset, BgraImage? portrait, bool frameKnown, bool decorationKnown)
    {
        var image = BgraImage.Create(PortraitW, PortraitH);

        void Add(uint iconId)
        {
            using var layer = LoadIcon(iconId, PortraitW, PortraitH);
            if (layer != null)
                image.DrawAt(layer, 0, 0);
        }

        if (excel.TryGetRow<BannerBg>(preset.BannerBg, out var bg))
            Add((uint)bg.Image);

        if (portrait != null)
        {
            using var character = portrait.Clone();
            if (character.Width != PortraitW || character.Height != PortraitH)
                character.Resize(PortraitW, PortraitH);
            image.DrawAt(character, 0, 0);
        }

        if (frameKnown && excel.TryGetRow<BannerFrame>(preset.BannerFrame, out var frame))
            Add((uint)frame.Image);

        if (decorationKnown && excel.TryGetRow<BannerDecoration>(preset.BannerDecoration, out var decoration))
            Add((uint)decoration.Image);

        return image;
    }

    private BgraImage? LoadIcon(uint iconId, uint width, uint height)
    {
        if (iconId == 0 || !textures.TryGetIconPath(new GameIconLookup(iconId), out var path))
            return null;

        var file = dataManager.GetFile<TexFile>(path);
        if (file == null)
            return null;

        var image = BgraImage.FromTexFile(file);
        if (image.Width != width || image.Height != height)
            image.Resize(width, height);
        return image;
    }

    private static uint Px(float units) => (uint)Math.Max(1, MathF.Round(units * Scale));
}
