using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Swivel.Tests;

[TestClass]
public sealed class HotkeyTextTests
{
    private const uint Ctrl = HotkeyModifiers.Control, Alt = HotkeyModifiers.Alt, Shift = HotkeyModifiers.Shift, Win = HotkeyModifiers.Win;

    [TestMethod]
    public void ModifierFlags_MatchRegisterHotKey()
    {
        // winuser.h MOD_ALT / MOD_CONTROL / MOD_SHIFT / MOD_WIN. Saved files store these numbers.
        CollectionAssert.AreEqual(new uint[] { 0x1, 0x2, 0x4, 0x8 }, new[] { Alt, Ctrl, Shift, Win });
    }

    [TestMethod]
    [DataRow(Ctrl | Alt, 0x31u, "Ctrl+Alt+1")]
    [DataRow(Ctrl | Alt | Shift | Win, 0x41u, "Ctrl+Alt+Shift+Win+A")]
    [DataRow(Win, 0x70u, "Win+F1")]
    [DataRow(Ctrl, 0x87u, "Ctrl+F24")]
    [DataRow(Alt, 0x60u, "Alt+Num 0")]
    [DataRow(Ctrl, 0x6Bu, "Ctrl+Num Plus")]
    [DataRow(Ctrl, 0xBBu, "Ctrl+=")]
    [DataRow(Ctrl, 0xBDu, "Ctrl+-")]
    [DataRow(Ctrl | Shift, 0x21u, "Ctrl+Shift+PageUp")]
    [DataRow(Ctrl, 0xE2u, "Ctrl+Key 0xE2")]
    public void Format_AndParseBack(uint mods, uint key, string text)
    {
        var hotkey = new Hotkey(mods, key);
        Assert.AreEqual(text, hotkey.ToString());
        Assert.AreEqual(text, hotkey.Text);
        Assert.IsTrue(HotkeyText.TryParse(text, out var parsed));
        Assert.AreEqual(hotkey, parsed);
    }

    [TestMethod]
    public void EveryNamedKey_RoundTripsWithEveryModifierSet()
    {
        for (uint vk = 1; vk < 0xFF; vk++)
        {
            if (HotkeyText.IsModifierKey(vk)) continue;
            for (uint mods = 1; mods <= HotkeyModifiers.All; mods++)
            {
                var hotkey = new Hotkey(mods, vk);
                Assert.IsTrue(HotkeyText.TryParse(hotkey.ToString(), out var parsed), hotkey.ToString());
                Assert.AreEqual(hotkey, parsed, hotkey.ToString());
            }
        }
    }

    [TestMethod]
    public void KeyNames_AreUnique()
    {
        var names = Enumerable.Range(1, 254).Select(vk => HotkeyText.KeyName((uint)vk)).ToList();
        Assert.HasCount(names.Count, names.Distinct(System.StringComparer.OrdinalIgnoreCase));
    }

    [TestMethod]
    [DataRow("ctrl + alt + a", Ctrl | Alt, 0x41u)]
    [DataRow("Control+Shift+num 5", Ctrl | Shift, 0x65u)]
    [DataRow("Alt+F12", Alt, 0x7Bu)]
    public void Parse_IsForgiving(string text, uint mods, uint key)
    {
        Assert.IsTrue(HotkeyText.TryParse(text, out var parsed));
        Assert.AreEqual(new Hotkey(mods, key), parsed);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("Ctrl+")]
    [DataRow("+A")]
    [DataRow("Ctrl+Alt")]          // modifiers only
    [DataRow("Ctrl+Shift")]
    [DataRow("Ctrl+Ctrl+A")]       // repeated modifier
    [DataRow("Hyper+A")]
    [DataRow("Ctrl+Banana")]
    [DataRow("Ctrl+A+B")]
    [DataRow("Ctrl+Key 0x10")]     // Shift's virtual key
    [DataRow("Ctrl+Key 0x00")]
    [DataRow("Ctrl+Key 0x1FF")]
    [DataRow("Ctrl+Key 0xZZ")]
    public void Parse_RejectsInvalidText(string? text)
    {
        Assert.IsFalse(HotkeyText.TryParse(text, out var parsed));
        Assert.IsNull(parsed);
    }

    [TestMethod]
    [DataRow(Ctrl, 0x41u, true)]
    [DataRow(Alt, 0x31u, true)]
    [DataRow(Win | Shift, 0x70u, true)]
    [DataRow(0u, 0x41u, false)]          // no modifier
    [DataRow(Shift, 0x41u, false)]       // Shift alone isn't enough
    [DataRow(Ctrl, 0u, false)]           // no key
    [DataRow(Ctrl, 0x11u, false)]        // the key is Ctrl itself
    [DataRow(Ctrl, 0xA0u, false)]        // left Shift
    [DataRow(Ctrl, 0x5Bu, false)]        // left Win
    [DataRow(Ctrl, 0xFFu, false)]
    [DataRow(Ctrl | 0x4000u, 0x41u, false)] // MOD_NOREPEAT belongs to registration, not the saved shortcut
    public void IsAllowed(uint mods, uint key, bool allowed)
    {
        Assert.AreEqual(allowed, HotkeyText.IsAllowed(new Hotkey(mods, key)));
    }

    [TestMethod]
    public void IsAllowed_Null_IsFalse() => Assert.IsFalse(HotkeyText.IsAllowed(null));

    [TestMethod]
    public void Hotkeys_WithSameKeys_AreEqual()
    {
        // App.SetHotkey relies on value equality to spot a clash with another layout.
        Assert.AreEqual(new Hotkey(Ctrl | Alt, 0x31), new Hotkey(Ctrl | Alt, 0x31));
        Assert.AreNotEqual(new Hotkey(Ctrl | Alt, 0x31), new Hotkey(Ctrl, 0x31));
    }
}
