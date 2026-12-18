using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Swivel;

/// <summary>Matches Windows' DISPLAYCONFIG_ROTATION values.</summary>
public enum DisplayRotation
{
    Landscape = 1,
    Portrait = 2,
    LandscapeFlipped = 3,
    PortraitFlipped = 4,
}

/// <summary>One monitor's settings inside a saved layout.</summary>
public sealed class DisplaySettings
{
    /// <summary>Stable monitor identity (from the monitor's EDID and connector). Used to find it again after a reboot.</summary>
    public string DevicePath { get; set; } = "";
    public string FriendlyName { get; set; } = "Display";
    public ushort EdidManufacturer { get; set; }
    public ushort EdidProduct { get; set; }

    /// <summary>Desktop position and size in pixels, as Windows Settings shows it (portrait is taller than wide).</summary>
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    public DisplayRotation Rotation { get; set; } = DisplayRotation.Landscape;
    public uint RefreshNumerator { get; set; }
    public uint RefreshDenominator { get; set; }
    public bool Primary { get; set; }

    /// <summary>ICC profile file name, or null to leave colour alone.</summary>
    public string? ColorProfile { get; set; }

    [JsonIgnore]
    public double RefreshHz => RefreshDenominator == 0 ? 0 : (double)RefreshNumerator / RefreshDenominator;

    [JsonIgnore]
    public bool IsPortrait => Rotation is DisplayRotation.Portrait or DisplayRotation.PortraitFlipped;
}

/// <summary>A global shortcut. Modifiers use the MOD_* flags from RegisterHotKey (see <see cref="HotkeyModifiers"/>); Key is a virtual-key code.</summary>
public sealed record Hotkey(uint Modifiers, uint Key)
{
    /// <summary>Written to the JSON so the file stays readable. Ignored when reading.</summary>
    public string Text => ToString();

    public override string ToString() => HotkeyText.Format(this);
}

public sealed class Profile
{
    public string Name { get; set; } = "";
    public Hotkey? Hotkey { get; set; }
    public List<DisplaySettings> Displays { get; set; } = new();

    [JsonIgnore]
    public string Summary => string.Join("  ·  ", Displays
        .OrderByDescending(d => d.Primary)
        .Select(d => $"{d.FriendlyName} {(d.IsPortrait ? "portrait" : "landscape")}"));
}
