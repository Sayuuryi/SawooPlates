using System.Text.Json;
using System.Text.RegularExpressions;
using SawooPlates.Core.Models;
using SawooPlates.Core.Presets;

namespace SawooPlates.Core.Share;

/// <summary>Where a shared code came from.</summary>
public enum SharedCodeKind
{
    /// <summary>The text is one portrait code (HTPS).</summary>
    PortraitCode,

    /// <summary>The text is one plate style code (CCTC).</summary>
    PlateCode,

    /// <summary>A JSON document like the ones ffxivcharacrad.xyz reads and offers for download.</summary>
    Document,

    /// <summary>Codes found inside other text, like the summary the site copies.</summary>
    Text,
}

/// <summary>A portrait and/or plate design read from text. At least one of the two is set.</summary>
public sealed partial record SharedCode(PortraitPresetData? Portrait, PlateDesignData? Plate, SharedCodeKind Kind, byte ClassJobId = 0)
{
    /// <summary>Title the JSON document carried, if any.</summary>
    public string? Source { get; init; }

    /// <summary>
    /// Reads whatever was copied: a portrait code, a plate style code, a JSON document, or text that has
    /// codes in it. Null when nothing in it can be used.
    /// </summary>
    public static SharedCode? Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var trimmed = text.Trim();

        if (trimmed.StartsWith('{'))
            return SharedDocument.Read(trimmed);

        var compact = Whitespace().Replace(trimmed, string.Empty);
        if (PortraitPresetData.TryParse(compact, out var portrait))
            return new SharedCode(portrait, null, SharedCodeKind.PortraitCode);

        if (PlateStyleCode.FromExportedString(compact) is { } plate)
            return new SharedCode(null, plate, SharedCodeKind.PlateCode);

        // codes inside other text: the site's summary has "HTPS：..." and "CCTC：..." lines
        PortraitPresetData? foundPortrait = null;
        PlateDesignData? foundPlate = null;
        foreach (Match match in Token().Matches(trimmed))
        {
            if (foundPortrait == null && PortraitPresetData.TryParse(match.Value, out var p))
                foundPortrait = p;
            else if (foundPlate == null && PlateStyleCode.FromExportedString(match.Value) is { } d)
                foundPlate = d;

            if (foundPortrait != null && foundPlate != null)
                break;
        }

        return foundPortrait == null && foundPlate == null
            ? null
            : new SharedCode(foundPortrait, foundPlate, SharedCodeKind.Text);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    // a Base64 run long enough to be a code (the plate code is 32 characters, the portrait code 80)
    [GeneratedRegex(@"[A-Za-z0-9+/]{24,}={0,2}")]
    private static partial Regex Token();
}
