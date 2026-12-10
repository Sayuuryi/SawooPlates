using SawooPlates.Core.Models;
using SawooPlates.Core.Presets;
using SawooPlates.Core.Share;

namespace SawooPlates.Tests;

public class SharedCodeTests
{
    private const string PortraitCode = "SFRQUwEA2DMiNJM7ADyeKD4o8igAPPr/yAEAbxKDOg0AAAAAcrGCLf///xqFALP/MzMzf3UBSgBJAQ==";

    private static readonly PlateDesignData Plate = new()
    {
        BasePlate = 0x0102,
        TopBorder = 7,
        BottomBorder = 9,
        Decorations = [11, 22, 33, 44, 0],
        InvertPortraitPlacement = true,
    };

    [Fact]
    public void PlateCodeHasTheSiteLayout()
    {
        var bytes = PlateStyleCode.ToBytes(Plate);

        // offsets as ffxivcharacrad.xyz reads them
        Assert.Equal(22, bytes.Length);
        Assert.Equal("CCTC"u8.ToArray(), bytes[..4]);
        Assert.Equal(1, BitConverter.ToUInt16(bytes, 4));
        Assert.Equal(1, bytes[6]);
        Assert.Equal(0x0102, BitConverter.ToUInt16(bytes, 7));
        Assert.Equal(7, bytes[9]);
        Assert.Equal(9, bytes[10]);
        Assert.Equal(4, bytes[11]); // up to the last used slot
        Assert.Equal(11, BitConverter.ToUInt16(bytes, 12)); // backing
        Assert.Equal(22, BitConverter.ToUInt16(bytes, 14)); // pattern overlay
        Assert.Equal(33, BitConverter.ToUInt16(bytes, 16)); // portrait frame
        Assert.Equal(44, BitConverter.ToUInt16(bytes, 18)); // plate frame
        Assert.Equal(0, BitConverter.ToUInt16(bytes, 20));  // accent
    }

    [Fact]
    public void PlateCodeRoundTrips()
    {
        var code = PlateStyleCode.ToExportedString(Plate);
        var back = PlateStyleCode.FromExportedString(code);

        Assert.NotNull(back);
        Assert.Equal(Plate.BasePlate, back.BasePlate);
        Assert.Equal(Plate.TopBorder, back.TopBorder);
        Assert.Equal(Plate.BottomBorder, back.BottomBorder);
        Assert.Equal(Plate.InvertPortraitPlacement, back.InvertPortraitPlacement);
        Assert.Equal(Plate.Decorations, back.Decorations);
        Assert.Equal(code, PlateStyleCode.ToExportedString(back));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not base64 !!")]
    [InlineData(PortraitCode)] // a portrait code isn't a plate code
    [InlineData("Q0NUQwIAAAAAAAAAAAAAAAAAAAAAAAAA")] // version 2
    [InlineData("Q0NUQwEA")] // too short
    public void BadPlateCodesAreRejected(string code)
        => Assert.Null(PlateStyleCode.FromExportedString(code));

    [Fact]
    public void ReadsAPortraitCode()
    {
        var shared = SharedCode.Read("  " + PortraitCode + "\n");

        Assert.NotNull(shared);
        Assert.Equal(SharedCodeKind.PortraitCode, shared.Kind);
        Assert.Equal(PortraitCode, shared.Portrait!.ToExportedString());
        Assert.Null(shared.Plate);
    }

    [Fact]
    public void ReadsAPlateCode()
    {
        var shared = SharedCode.Read(PlateStyleCode.ToExportedString(Plate));

        Assert.NotNull(shared);
        Assert.Equal(SharedCodeKind.PlateCode, shared.Kind);
        Assert.Null(shared.Portrait);
        Assert.Equal(Plate.Decorations, shared.Plate!.Decorations);
    }

    [Fact]
    public void ReadsTheSiteSummary()
    {
        var plateCode = PlateStyleCode.ToExportedString(Plate);
        var summary = $"""
            【肖像参数（HTPS v1）】
            - 背景/装饰框/装饰物：#188 / #0 / #0
            - 镜头缩放/旋转：200 · 29°

            【分享代码】
            - HTPS：{PortraitCode}
            - CCTC：{plateCode}
            """;

        var shared = SharedCode.Read(summary);

        Assert.NotNull(shared);
        Assert.Equal(SharedCodeKind.Text, shared.Kind);
        Assert.Equal(PortraitCode, shared.Portrait!.ToExportedString());
        Assert.Equal(plateCode, PlateStyleCode.ToExportedString(shared.Plate!));
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("SGVsbG8gd29ybGQgdGhpcyBpcyBub3QgYSBjb2Rl")]
    [InlineData("{\"schemaVersion\": 1}")]
    [InlineData("{\"schemaVersion\": 2, \"htpsCode\": \"" + PortraitCode + "\"}")]
    [InlineData("{ broken")]
    public void NothingUsableGivesNull(string text)
        => Assert.Null(SharedCode.Read(text));

    [Fact]
    public void DocumentRoundTrips()
    {
        var portrait = PortraitPresetData.FromExportedString(PortraitCode)!;
        var json = SharedDocument.Write(portrait, Plate, classJobId: 19, names: (kind, id) => $"{kind} {id}");

        var shared = SharedCode.Read(json);

        Assert.NotNull(shared);
        Assert.Equal(SharedCodeKind.Document, shared.Kind);
        Assert.Equal(19, shared.ClassJobId);
        Assert.Equal(SharedDocument.DefaultSource, shared.Source);
        Assert.Equal(PortraitCode, shared.Portrait!.ToExportedString());
        Assert.Equal(PlateStyleCode.ToExportedString(Plate), PlateStyleCode.ToExportedString(shared.Plate!));
        Assert.Contains("\"BasePlate 258\"", json);
    }

    [Fact]
    public void DocumentWithoutCodesUsesTheValues()
    {
        // what the site shows for plate #38, written out in full, but without the codes
        const string json = """
            {
              "SchemaVersion": 1,
              "Source": "CharaCard",
              "Portrait": {
                "ClassJob": { "Id": 0, "Name": "" },
                "Design": { "Background": { "Id": 188, "Name": "x" }, "Frame": { "Id": 0 }, "Decoration": { "Id": 0 } },
                "Character": {
                  "Pose": { "Id": 9 }, "AnimationProgress": 9.199, "Expression": { "Id": 28 },
                  "HeadDirection": { "XRad": 1.18, "YRad": -0.544 }, "EyeDirection": { "XRad": 0.348, "YRad": 0.087 }
                },
                "Lighting": {
                  "Ambient": { "Brightness": 50, "R": 206, "G": 14, "B": 23 },
                  "Directional": { "Brightness": 172, "R": 215, "G": 115, "B": 71, "VerticalAngle": -116, "HorizontalAngle": -16 }
                },
                "Camera": {
                  "Position": { "X": -0.891, "Y": 0.032, "Z": 0.71, "W": 1 },
                  "Target": { "X": -0.013, "Y": -0.035, "Z": -0.016, "W": 1 },
                  "Zoom": 200, "ImageRotation": 29
                }
              },
              "CardStyle": {
                "InvertPortraitPlacement": true,
                "BasePlate": { "Id": 3 }, "PatternOverlay": { "Id": 5 }, "Backing": { "Id": 4 },
                "TopBorder": { "Id": 2 }, "BottomBorder": { "Id": 6 },
                "PortraitFrame": { "Id": 7 }, "PlateFrame": { "Id": 8 }, "Accent": { "Id": 0 }
              }
            }
            """;

        var shared = SharedCode.Read(json);

        Assert.NotNull(shared);
        var p = shared.Portrait!;
        Assert.Equal(188, p.BannerBg);
        Assert.Equal(9, p.BannerTimeline);
        Assert.Equal(28, p.Expression);
        Assert.Equal(200, p.CameraZoom);
        Assert.Equal(29, p.ImageRotation);
        Assert.Equal(-116, p.DirectionalLightingVerticalAngle);
        Assert.Equal(206, p.AmbientLightingColorRed);
        Assert.Equal(1.18, (double)p.HeadDirection.X, 2);

        var plate = shared.Plate!;
        Assert.True(plate.InvertPortraitPlacement);
        Assert.Equal(3, plate.BasePlate);
        Assert.Equal(2, plate.TopBorder);
        Assert.Equal(6, plate.BottomBorder);
        Assert.Equal(new ushort[] { 4, 5, 7, 8, 0 }, plate.Decorations);
    }

    [Fact]
    public void PlateCodeReadsEverySlotWhateverTheCount()
    {
        // count says 2, but the parts sit in the portrait frame, plate frame and accent slots
        var bytes = PlateStyleCode.ToBytes(Plate);
        bytes[11] = 2;
        Array.Clear(bytes, 12, 10);
        BitConverter.TryWriteBytes(bytes.AsSpan(16), (ushort)33);
        BitConverter.TryWriteBytes(bytes.AsSpan(18), (ushort)44);
        BitConverter.TryWriteBytes(bytes.AsSpan(20), (ushort)55);

        var plate = PlateStyleCode.FromBytes(bytes)!;

        Assert.Equal(new ushort[] { 0, 0, 33, 44, 55 }, plate.Decorations);
    }

    [Fact]
    public void PlateCodePutsEachDecorationInTheSlotOfItsType()
    {
        // the game's own order: accent, backing, plate frame
        var design = new PlateDesignData { BasePlate = 3, Decorations = [55, 11, 44] };
        byte Component(ushort id) => id switch { 11 => 1, 44 => 4, 55 => 5, _ => 0 };

        var bytes = PlateStyleCode.ToBytes(design, Component);

        Assert.Equal(5, bytes[11]); // up to the accent slot
        Assert.Equal(11, BitConverter.ToUInt16(bytes, 12)); // backing
        Assert.Equal(0, BitConverter.ToUInt16(bytes, 14)); // pattern overlay
        Assert.Equal(0, BitConverter.ToUInt16(bytes, 16)); // portrait frame
        Assert.Equal(44, BitConverter.ToUInt16(bytes, 18)); // plate frame
        Assert.Equal(55, BitConverter.ToUInt16(bytes, 20)); // accent

        Assert.True(PlateStyleCode.SameDesign(design, PlateStyleCode.FromBytes(bytes)!));
    }

    [Fact]
    public void DocumentNamesEachSlotByType()
    {
        var design = new PlateDesignData { BasePlate = 3, Decorations = [55, 11] };
        byte Component(ushort id) => id == 11 ? (byte)1 : (byte)5;

        var json = SharedDocument.Write(null, design, componentOf: Component);
        var read = SharedCode.Read(json)!;

        var style = System.Text.Json.Nodes.JsonNode.Parse(json)!["cardStyle"]!;
        Assert.Equal(11, (int)style["backing"]!["id"]!);
        Assert.Equal(55, (int)style["accent"]!["id"]!);
        Assert.Equal(0, (int)style["patternOverlay"]!["id"]!);
        Assert.Equal(new ushort[] { 11, 0, 0, 0, 55 }, read.Plate!.Decorations);
    }
}
