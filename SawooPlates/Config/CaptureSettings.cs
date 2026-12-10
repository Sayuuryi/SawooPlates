namespace SawooPlates.Config;

public class CaptureSettings
{
    /// <summary>Keep portraits from plates, party and MVP screens in Recent.</summary>
    public bool KeepInRecent = true;

    public int MaxHistorySize = 200;

    /// <summary>One entry per player: a newer portrait replaces the older one.</summary>
    public bool NewestPerPlayer = true;

    /// <summary>Entries not seen for this many days leave Recent. 0 keeps them.</summary>
    public int MaxAgeDays = 7;

    /// <summary>Buttons over plates and portrait screens, and the right-click menu entry.</summary>
    public bool ShowButtons = true;
}
