using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using SawooPlates.Core.Models;
using SawooPlates.Core.Presets;

namespace SawooPlates.Core.Share;

/// <summary>What a name in the JSON document is for, to look it up in the game data.</summary>
public enum ShareName
{
    ClassJob,
    Background,
    Frame,
    Decoration,
    Pose,
    Expression,
    BasePlate,
    TopBorder,
    BottomBorder,
    PlateDecoration,
}

/// <summary>Game name of a row, or null when unknown.</summary>
public delegate string? ShareNameLookup(ShareName kind, uint id);

/// <summary>
/// The JSON document (schemaVersion 1) ffxivcharacrad.xyz reads and offers for download:
/// both codes, plus every value spelled out with its game name. Property names are read in any letter case.
/// </summary>
public static class SharedDocument
{
    public const int SchemaVersion = 1;
    public const string DefaultSource = "SawooPlates";

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep game names readable in any language
    };

    // ---- reading

    /// <summary>Null when the text isn't such a document or has nothing usable in it.</summary>
    public static SharedCode? Read(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            if (Get(root, "schemaVersion") is { } version && Int(version) is not SchemaVersion)
                return null;

            var portraitNode = Obj(root, "portrait");
            var styleNode = Obj(root, "cardStyle");

            // a code wins over the spelled-out values, as on the site
            PortraitPresetData? portrait = null;
            if (Str(root, "htpsCode") is { Length: > 0 } htps && PortraitPresetData.TryParse(htps, out var fromCode))
                portrait = fromCode;
            else if (portraitNode is { } p)
                portrait = ReadPortrait(p);

            var plate = Str(root, "cctcCode") is { Length: > 0 } cctc ? PlateStyleCode.FromExportedString(cctc) : null;
            if (plate == null && styleNode is { } s)
                plate = ReadStyle(s);

            if (portrait == null && plate == null)
                return null;

            var job = portraitNode is { } pn && Obj(pn, "classJob") is { } jobNode ? (byte)Math.Clamp(Id(jobNode), 0, 255) : (byte)0;
            return new SharedCode(portrait, plate, SharedCodeKind.Document, job) { Source = Str(root, "source") };
        }
    }

    private static PortraitPresetData? ReadPortrait(JsonElement portrait)
    {
        if (Obj(portrait, "design") is not { } design
            || Obj(portrait, "character") is not { } character
            || Obj(portrait, "lighting") is not { } lighting
            || Obj(portrait, "camera") is not { } camera
            || Obj(lighting, "ambient") is not { } ambient
            || Obj(lighting, "directional") is not { } directional)
            return null;

        return new PortraitPresetData
        {
            BannerBg = (ushort)IdOf(design, "background"),
            BannerFrame = (ushort)IdOf(design, "frame"),
            BannerDecoration = (ushort)IdOf(design, "decoration"),
            BannerTimeline = (ushort)IdOf(character, "pose"),
            AnimationProgress = (float)Num(character, "animationProgress"),
            Expression = (byte)IdOf(character, "expression"),
            HeadDirection = Direction(Obj(character, "headDirection")),
            EyeDirection = Direction(Obj(character, "eyeDirection")),
            AmbientLightingBrightness = Byte(ambient, "brightness"),
            AmbientLightingColorRed = Byte(ambient, "r"),
            AmbientLightingColorGreen = Byte(ambient, "g"),
            AmbientLightingColorBlue = Byte(ambient, "b"),
            DirectionalLightingBrightness = Byte(directional, "brightness"),
            DirectionalLightingColorRed = Byte(directional, "r"),
            DirectionalLightingColorGreen = Byte(directional, "g"),
            DirectionalLightingColorBlue = Byte(directional, "b"),
            DirectionalLightingVerticalAngle = (short)Math.Round(Num(directional, "verticalAngle")),
            DirectionalLightingHorizontalAngle = (short)Math.Round(Num(directional, "horizontalAngle")),
            CameraPosition = Vec4(Obj(camera, "position")),
            CameraTarget = Vec4(Obj(camera, "target")),
            CameraZoom = Byte(camera, "zoom"),
            ImageRotation = (short)Math.Round(Num(camera, "imageRotation")),
        };
    }

    private static PlateDesignData ReadStyle(JsonElement style) => new()
    {
        InvertPortraitPlacement = Get(style, "invertPortraitPlacement") is { ValueKind: JsonValueKind.True },
        BasePlate = (ushort)IdOf(style, "basePlate"),
        TopBorder = (byte)IdOf(style, "topBorder"),
        BottomBorder = (byte)IdOf(style, "bottomBorder"),
        Decorations =
        [
            (ushort)IdOf(style, "backing"),
            (ushort)IdOf(style, "patternOverlay"),
            (ushort)IdOf(style, "portraitFrame"),
            (ushort)IdOf(style, "plateFrame"),
            (ushort)IdOf(style, "accent"),
        ],
    };

    private static HalfVec2 Direction(JsonElement? node)
        => node is { } n ? new HalfVec2((Half)Num(n, "xRad"), (Half)Num(n, "yRad")) : default;

    private static HalfVec4 Vec4(JsonElement? node)
        => node is { } n ? new HalfVec4((Half)Num(n, "x"), (Half)Num(n, "y"), (Half)Num(n, "z"), (Half)Num(n, "w")) : default;

    private static JsonElement? Get(JsonElement obj, string name)
    {
        foreach (var property in obj.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                return property.Value;
        }

        return null;
    }

    private static JsonElement? Obj(JsonElement obj, string name)
        => Get(obj, name) is { ValueKind: JsonValueKind.Object } value ? value : null;

    private static string? Str(JsonElement obj, string name)
        => Get(obj, name) is { ValueKind: JsonValueKind.String } value ? value.GetString()?.Trim() : null;

    private static double Num(JsonElement obj, string name) => Get(obj, name) is { } value ? Double(value) : 0;

    private static double Double(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
        _ => 0,
    };

    private static int? Int(JsonElement value) => value.ValueKind is JsonValueKind.Number or JsonValueKind.String ? (int)Math.Round(Double(value)) : null;

    private static byte Byte(JsonElement obj, string name) => (byte)Math.Clamp(Math.Round(Num(obj, name)), 0, 255);

    /// <summary>A named entry is {"id": 12, "name": "..."}; a bare number works too.</summary>
    private static int Id(JsonElement node) => node.ValueKind == JsonValueKind.Object
        ? Math.Max(0, (int)Math.Round(Num(node, "id")))
        : Math.Max(0, Int(node) ?? 0);

    private static int IdOf(JsonElement obj, string name) => Get(obj, name) is { } node ? Id(node) : 0;

    // ---- writing

    /// <summary>
    /// The document for a portrait and/or plate design, readable by ffxivcharacrad.xyz.
    /// </summary>
    public static string Write(PortraitPresetData? portrait, PlateDesignData? plate, byte classJobId = 0,
        ShareNameLookup? names = null, DateTimeOffset? exportedAt = null, string source = DefaultSource, DecorationComponent? componentOf = null)
    {
        if (portrait == null && plate == null)
            throw new ArgumentException("Nothing to write: no portrait and no plate design.");

        var root = new JsonObject
        {
            ["schemaVersion"] = SchemaVersion,
            ["exportedAt"] = (exportedAt ?? DateTimeOffset.UtcNow).ToString("O", CultureInfo.InvariantCulture),
            ["source"] = source,
            ["htpsCode"] = portrait?.ToExportedString(),
            ["cctcCode"] = plate == null ? null : PlateStyleCode.ToExportedString(plate, componentOf),
            ["portrait"] = portrait == null ? null : WritePortrait(portrait, classJobId, names),
            ["cardStyle"] = plate == null ? null : WriteStyle(plate, names, componentOf),
        };

        return root.ToJsonString(WriteOptions);
    }

    private static JsonObject WritePortrait(PortraitPresetData p, byte classJobId, ShareNameLookup? names)
    {
        JsonObject Named(ShareName kind, uint id) => new()
        {
            ["id"] = id,
            ["name"] = (id == 0 ? null : names?.Invoke(kind, id)) ?? string.Empty,
        };

        var portrait = new JsonObject();
        if (classJobId != 0)
            portrait["classJob"] = Named(ShareName.ClassJob, classJobId);

        portrait["design"] = new JsonObject
        {
            ["background"] = Named(ShareName.Background, p.BannerBg),
            ["frame"] = Named(ShareName.Frame, p.BannerFrame),
            ["decoration"] = Named(ShareName.Decoration, p.BannerDecoration),
        };
        portrait["character"] = new JsonObject
        {
            ["pose"] = Named(ShareName.Pose, p.BannerTimeline),
            ["animationProgress"] = Round(p.AnimationProgress),
            ["expression"] = Named(ShareName.Expression, p.Expression),
            ["headDirection"] = Direction(p.HeadDirection),
            ["eyeDirection"] = Direction(p.EyeDirection),
        };
        portrait["lighting"] = new JsonObject
        {
            ["ambient"] = new JsonObject
            {
                ["brightness"] = p.AmbientLightingBrightness,
                ["r"] = p.AmbientLightingColorRed,
                ["g"] = p.AmbientLightingColorGreen,
                ["b"] = p.AmbientLightingColorBlue,
                ["hex"] = Hex(p.AmbientLightingColorRed, p.AmbientLightingColorGreen, p.AmbientLightingColorBlue),
            },
            ["directional"] = new JsonObject
            {
                ["brightness"] = p.DirectionalLightingBrightness,
                ["r"] = p.DirectionalLightingColorRed,
                ["g"] = p.DirectionalLightingColorGreen,
                ["b"] = p.DirectionalLightingColorBlue,
                ["hex"] = Hex(p.DirectionalLightingColorRed, p.DirectionalLightingColorGreen, p.DirectionalLightingColorBlue),
                ["verticalAngle"] = p.DirectionalLightingVerticalAngle,
                ["horizontalAngle"] = p.DirectionalLightingHorizontalAngle,
            },
        };
        portrait["camera"] = new JsonObject
        {
            ["position"] = Vec4(p.CameraPosition),
            ["target"] = Vec4(p.CameraTarget),
            ["zoom"] = p.CameraZoom,
            ["imageRotation"] = p.ImageRotation,
        };

        return portrait;
    }

    private static JsonObject WriteStyle(PlateDesignData plate, ShareNameLookup? names, DecorationComponent? componentOf)
    {
        JsonObject Named(ShareName kind, uint id) => new()
        {
            ["id"] = id,
            ["name"] = (id == 0 ? null : names?.Invoke(kind, id)) ?? string.Empty,
        };

        var slots = PlateStyleCode.ToSlots(plate, componentOf);
        JsonObject Slot(int slot) => Named(ShareName.PlateDecoration, slots[slot]);

        return new JsonObject
        {
            ["invertPortraitPlacement"] = plate.InvertPortraitPlacement,
            ["basePlate"] = Named(ShareName.BasePlate, plate.BasePlate),
            ["patternOverlay"] = Slot(1),
            ["backing"] = Slot(0),
            ["topBorder"] = Named(ShareName.TopBorder, plate.TopBorder),
            ["bottomBorder"] = Named(ShareName.BottomBorder, plate.BottomBorder),
            ["portraitFrame"] = Slot(2),
            ["plateFrame"] = Slot(3),
            ["accent"] = Slot(4),
        };
    }

    private static JsonObject Direction(HalfVec2 v)
    {
        var x = (double)v.X;
        var y = (double)v.Y;
        return new JsonObject
        {
            ["xRad"] = Round(x),
            ["yRad"] = Round(y),
            ["horizontalDeg"] = Math.Round(x * 180 / Math.PI, 1),
            ["verticalDeg"] = Math.Round(y * 180 / Math.PI, 1),
        };
    }

    private static JsonObject Vec4(HalfVec4 v) => new()
    {
        ["x"] = Round((double)v.X),
        ["y"] = Round((double)v.Y),
        ["z"] = Round((double)v.Z),
        ["w"] = Round((double)v.W),
    };

    private static double Round(double value) => double.IsFinite(value) ? Math.Round(value, 3) : 0;

    private static string Hex(byte r, byte g, byte b) => $"#{r:x2}{g:x2}{b:x2}";
}
