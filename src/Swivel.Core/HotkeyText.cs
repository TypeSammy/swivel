using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Swivel;

/// <summary>The MOD_* flags RegisterHotKey takes (winuser.h).</summary>
public static class HotkeyModifiers
{
    public const uint Alt = 0x1;
    public const uint Control = 0x2;
    public const uint Shift = 0x4;
    public const uint Win = 0x8;
    public const uint All = Alt | Control | Shift | Win;
}

/// <summary>
/// Turns a shortcut into text such as "Ctrl+Alt+1" and back, and says which shortcuts Swivel accepts.
/// Pure: no Windows calls, so it is unit-tested on any OS.
/// </summary>
public static class HotkeyText
{
    // Virtual-key codes (winuser.h) that get a readable name. Letters, digits, numpad digits and F-keys are added below.
    private static readonly Dictionary<uint, string> Names = BuildNames();
    private static readonly Dictionary<string, uint> Codes =
        Names.ToDictionary(kv => kv.Value, kv => kv.Key, StringComparer.OrdinalIgnoreCase);

    private static Dictionary<uint, string> BuildNames()
    {
        var names = new Dictionary<uint, string>
        {
            [0x08] = "Backspace", [0x13] = "Pause", [0x20] = "Space",
            [0x21] = "PageUp", [0x22] = "PageDown", [0x23] = "End", [0x24] = "Home",
            [0x25] = "Left", [0x26] = "Up", [0x27] = "Right", [0x28] = "Down",
            [0x2C] = "PrintScreen", [0x2D] = "Insert", [0x2E] = "Delete",
            [0x6A] = "Num *", [0x6B] = "Num Plus", [0x6D] = "Num -", [0x6E] = "Num .", [0x6F] = "Num /",
            [0x91] = "ScrollLock",
            [0xBA] = ";", [0xBB] = "=", [0xBC] = ",", [0xBD] = "-", [0xBE] = ".", [0xBF] = "/",
            [0xC0] = "`", [0xDB] = "[", [0xDC] = "\\", [0xDD] = "]", [0xDE] = "'",
        };
        for (uint vk = 0x30; vk <= 0x39; vk++) names[vk] = ((char)vk).ToString();        // 0-9
        for (uint vk = 0x41; vk <= 0x5A; vk++) names[vk] = ((char)vk).ToString();        // A-Z
        for (uint vk = 0x60; vk <= 0x69; vk++) names[vk] = "Num " + (vk - 0x60);          // numpad 0-9
        for (uint vk = 0x70; vk <= 0x87; vk++) names[vk] = "F" + (vk - 0x70 + 1);         // F1-F24
        return names;
    }

    /// <summary>Virtual keys that are modifiers themselves (Shift, Ctrl, Alt, left/right variants, Win keys).</summary>
    public static bool IsModifierKey(uint vk) =>
        vk is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5);

    /// <summary>
    /// True if Swivel will register this shortcut: at least one of Ctrl, Alt or Win (Shift alone would take a
    /// normal typing key away from every app), a real key that isn't itself a modifier, and no unknown flags.
    /// </summary>
    public static bool IsAllowed(Hotkey? hotkey) =>
        hotkey is not null
        && (hotkey.Modifiers & ~HotkeyModifiers.All) == 0
        && (hotkey.Modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Win)) != 0
        && hotkey.Key is > 0 and < 0xFF
        && !IsModifierKey(hotkey.Key);

    public static string KeyName(uint vk) =>
        Names.TryGetValue(vk, out var name) ? name : $"Key 0x{vk:X2}";

    public static string Format(Hotkey hotkey)
    {
        var parts = new List<string>();
        if ((hotkey.Modifiers & HotkeyModifiers.Control) != 0) parts.Add("Ctrl");
        if ((hotkey.Modifiers & HotkeyModifiers.Alt) != 0) parts.Add("Alt");
        if ((hotkey.Modifiers & HotkeyModifiers.Shift) != 0) parts.Add("Shift");
        if ((hotkey.Modifiers & HotkeyModifiers.Win) != 0) parts.Add("Win");
        parts.Add(KeyName(hotkey.Key));
        return string.Join("+", parts);
    }

    /// <summary>
    /// Reads text written by <see cref="Format"/>, e.g. "Ctrl+Alt+1". Case and spaces around "+" don't matter.
    /// Returns false for empty text, unknown names, a repeated modifier, or no key (e.g. "Ctrl+Alt").
    /// It doesn't check <see cref="IsAllowed"/>: "Shift+A" parses.
    /// </summary>
    public static bool TryParse(string? text, out Hotkey? hotkey)
    {
        hotkey = null;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Split('+').Select(p => p.Trim()).ToArray();
        uint mods = 0;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            uint flag = parts[i].ToLowerInvariant() switch
            {
                "ctrl" or "control" => HotkeyModifiers.Control,
                "alt" => HotkeyModifiers.Alt,
                "shift" => HotkeyModifiers.Shift,
                "win" => HotkeyModifiers.Win,
                _ => 0,
            };
            if (flag == 0 || (mods & flag) != 0) return false;
            mods |= flag;
        }

        string keyText = parts[^1];
        uint vk;
        if (Codes.TryGetValue(keyText, out uint known)) vk = known;
        else if (keyText.StartsWith("Key 0x", StringComparison.OrdinalIgnoreCase)
                 && uint.TryParse(keyText.AsSpan(6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint raw)
                 && raw is > 0 and < 0xFF)
            vk = raw;
        else return false;

        if (IsModifierKey(vk)) return false;
        hotkey = new Hotkey(mods, vk);
        return true;
    }
}
