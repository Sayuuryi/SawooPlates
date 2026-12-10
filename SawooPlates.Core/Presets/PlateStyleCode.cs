using SawooPlates.Core.Models;

namespace SawooPlates.Core.Presets;

/// <summary>The decoration type (CharaCardDecoration.Component, 1 to 5) of a decoration row, 0 when unknown.</summary>
public delegate byte DecorationComponent(ushort decorationId);

/// <summary>
/// Plate style code ("CCTC v1"), the Adventurer Plate design as text. It's the format
/// ffxivcharacrad.xyz uses, so codes copied there work here and the other way round.
/// 22 bytes, little-endian, then Base64:
/// magic "CCTC", version (u16), invert portrait placement (u8), base plate (u16), top border (u8),
/// bottom border (u8), number of decorations (u8), then five decoration slots (u16 each), one per type:
/// backing, pattern overlay, portrait frame, plate frame, accent.
/// </summary>
/// <remarks>
/// The game keeps a plate's decorations as a short list in any order, each row knowing its own type; the code keeps
/// them by slot. Reading takes all five slots (the site does the same), whatever the count says. Writing puts each
/// decoration in the slot of its type when a <see cref="DecorationComponent"/> lookup is given.
/// </remarks>
public static class PlateStyleCode
{
    public const int Magic = 0x43544343; // "CCTC"
    public const ushort CurrentVersion = 1;
    public const int Length = 22;
    public const int Slots = 5;

    /// <summary>Slot names, in the order the code stores them.</summary>
    public static readonly string[] SlotNames = ["Backing", "Pattern Overlay", "Portrait Frame", "Plate Frame", "Accent"];

    public static string ToExportedString(PlateDesignData design, DecorationComponent? componentOf = null)
        => Convert.ToBase64String(ToBytes(design, componentOf));

    public static byte[] ToBytes(PlateDesignData design, DecorationComponent? componentOf = null)
    {
        var bytes = new byte[Length];
        var span = bytes.AsSpan();

        BitConverter.TryWriteBytes(span[0..], Magic);
        BitConverter.TryWriteBytes(span[4..], CurrentVersion);
        span[6] = design.InvertPortraitPlacement ? (byte)1 : (byte)0;
        BitConverter.TryWriteBytes(span[7..], design.BasePlate);
        span[9] = design.TopBorder;
        span[10] = design.BottomBorder;

        var slots = ToSlots(design, componentOf);

        // up to the last used slot, so readers that stop at the count still see every part
        var count = 0;
        for (var i = 0; i < Slots; i++)
        {
            BitConverter.TryWriteBytes(span[(12 + i * 2)..], slots[i]);
            if (slots[i] != 0)
                count = i + 1;
        }

        span[11] = (byte)count;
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

        // every slot: a code may count only the used ones while keeping them in their own slots
        var decorations = new ushort[Slots];
        for (var i = 0; i < Slots; i++)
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

    /// <summary>
    /// The five slots of a design. With <paramref name="componentOf"/>, each decoration goes in the slot of its type;
    /// without it the decorations are taken to be in slot order already.
    /// </summary>
    public static ushort[] ToSlots(PlateDesignData design, DecorationComponent? componentOf = null)
    {
        var slots = new ushort[Slots];
        if (componentOf == null)
        {
            for (var i = 0; i < Math.Min(design.Decorations.Length, Slots); i++)
                slots[i] = design.Decorations[i];
            return slots;
        }

        var unplaced = new List<ushort>();
        foreach (var id in design.Decorations)
        {
            if (id == 0)
                continue;

            var slot = componentOf(id) - 1;
            if (slot is >= 0 and < Slots && slots[slot] == 0)
                slots[slot] = id;
            else
                unplaced.Add(id);
        }

        // rows the lookup doesn't know keep a free slot rather than being dropped
        foreach (var id in unplaced)
        {
            var free = Array.IndexOf(slots, (ushort)0);
            if (free < 0)
                break;
            slots[free] = id;
        }

        return slots;
    }

    /// <summary>The decoration in a slot (see <see cref="SlotNames"/>), 0 when empty.</summary>
    public static ushort Slot(PlateDesignData design, int slot, DecorationComponent? componentOf = null)
        => slot is >= 0 and < Slots ? ToSlots(design, componentOf)[slot] : (ushort)0;

    /// <summary>True when two designs use the same parts; the order of the decorations doesn't matter.</summary>
    public static bool SameDesign(PlateDesignData a, PlateDesignData b)
        => a.BasePlate == b.BasePlate && a.TopBorder == b.TopBorder && a.BottomBorder == b.BottomBorder
           && a.InvertPortraitPlacement == b.InvertPortraitPlacement
           && a.Decorations.Where(d => d != 0).Order().SequenceEqual(b.Decorations.Where(d => d != 0).Order());
}
