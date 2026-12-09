using SawooPlates.Core.Models;

namespace SawooPlates.Core.Presets;

/// <summary>
/// Plate style code ("CCTC v1"), the Adventurer Plate design as text. It's the format
/// ffxivcharacrad.xyz uses, so codes copied there work here and the other way round.
/// 22 bytes, little-endian, then Base64:
/// magic "CCTC", version (u16), invert portrait placement (u8), base plate (u16), top border (u8),
/// bottom border (u8), number of decorations (u8), then the game's five decoration slots (u16 each):
/// backing, pattern overlay, portrait frame, plate frame, accent.
/// </summary>
public static class PlateStyleCode
{
    public const int Magic = 0x43544343; // "CCTC"
    public const ushort CurrentVersion = 1;
    public const int Length = 22;
    public const int Slots = 5;

    /// <summary>Slot names, in the order the code stores them.</summary>
    public static readonly string[] SlotNames = ["Backing", "Pattern Overlay", "Portrait Frame", "Plate Frame", "Accent"];

    public static string ToExportedString(PlateDesignData design) => Convert.ToBase64String(ToBytes(design));

    public static byte[] ToBytes(PlateDesignData design)
    {
        var bytes = new byte[Length];
        var span = bytes.AsSpan();

        BitConverter.TryWriteBytes(span[0..], Magic);
        BitConverter.TryWriteBytes(span[4..], CurrentVersion);
        span[6] = design.InvertPortraitPlacement ? (byte)1 : (byte)0;
        BitConverter.TryWriteBytes(span[7..], design.BasePlate);
        span[9] = design.TopBorder;
        span[10] = design.BottomBorder;

        var count = Math.Min(design.Decorations.Length, Slots);
        span[11] = (byte)count;
        for (var i = 0; i < count; i++)
            BitConverter.TryWriteBytes(span[(12 + i * 2)..], design.Decorations[i]);

        return bytes;
    }

    /// <summary>Null for anything that isn't a version 1 plate style code.</summary>
    public static PlateDesignData? FromExportedString(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(input.Trim());
        }
        catch (FormatException)
        {
            return null;
        }

        return FromBytes(bytes);
    }

    public static PlateDesignData? FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < Length
            || BitConverter.ToInt32(bytes[0..]) != Magic
            || BitConverter.ToUInt16(bytes[4..]) != CurrentVersion)
            return null;

        // same as reading the plate itself: the first "number of decorations" slots
        var count = Math.Min((int)bytes[11], Slots);
        var decorations = new ushort[count];
        for (var i = 0; i < count; i++)
            decorations[i] = BitConverter.ToUInt16(bytes[(12 + i * 2)..]);

        return new PlateDesignData
        {
            InvertPortraitPlacement = bytes[6] != 0,
            BasePlate = BitConverter.ToUInt16(bytes[7..]),
            TopBorder = bytes[9],
            BottomBorder = bytes[10],
            Decorations = decorations,
        };
    }

    /// <summary>The decoration in a slot (see <see cref="SlotNames"/>), 0 when empty.</summary>
    public static ushort Slot(PlateDesignData design, int slot)
        => slot < design.Decorations.Length ? design.Decorations[slot] : (ushort)0;
}
