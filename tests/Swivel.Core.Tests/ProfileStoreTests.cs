using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Swivel.Tests;

[TestClass]
public sealed class ProfileStoreTests
{
    private string _dir = "";

    [TestInitialize]
    public void Init()
    {
        _dir = Path.Combine(Path.GetTempPath(), "swivel-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (!Directory.Exists(_dir)) return;
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(_dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.Delete(_dir, recursive: true);
    }

    private string FilePath => Path.Combine(_dir, ProfileStore.FileName);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static readonly TimeProvider Noon = new FixedClock(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));

    private static Profile SampleProfile(string name = "Side portrait") => new()
    {
        Name = name,
        Hotkey = new Hotkey(HotkeyModifiers.Control | HotkeyModifiers.Alt, 0x31),
        Displays =
        {
            new DisplaySettings
            {
                DevicePath = @"\\?\DISPLAY#DEL4321#5&abc&0&UID1#{e6f07b5f}", FriendlyName = "DELL U2720Q",
                EdidManufacturer = 0x10AC, EdidProduct = 0x4321, X = 0, Y = 0, Width = 3840, Height = 2160,
                RefreshNumerator = 59997, RefreshDenominator = 1000, Primary = true, ColorProfile = "Dell sRGB.icm",
            },
            new DisplaySettings
            {
                DevicePath = @"\\?\DISPLAY#HUI1560#5&def&0&UID2#{e6f07b5f}", FriendlyName = "Kamvas \"Pro\" 16 ✏️ ü",
                EdidManufacturer = 0x2309, EdidProduct = 0x1560, X = -1080, Y = -200, Width = 1080, Height = 1920,
                Rotation = DisplayRotation.Portrait, RefreshNumerator = 60, RefreshDenominator = 1,
            },
        },
    };

    [TestMethod]
    public void Load_NoFile_IsEmptyWithoutError()
    {
        var store = ProfileStore.Load(_dir, out var error);
        Assert.IsNull(error);
        Assert.IsEmpty(store.Profiles);
        Assert.IsFalse(store.SavingBlocked);
    }

    [TestMethod]
    public void Load_NoFolder_IsEmptyWithoutError()
    {
        var store = ProfileStore.Load(Path.Combine(_dir, "missing"), out var error);
        Assert.IsNull(error);
        Assert.IsEmpty(store.Profiles);
    }

    [TestMethod]
    public void SaveThenLoad_RoundTripsEveryField()
    {
        var store = new ProfileStore(_dir);
        store.Profiles.Add(SampleProfile());
        store.Profiles.Add(new Profile { Name = "Drawing 'quoted' \"name\" 日本", Displays = { new DisplaySettings { Width = 1920, Height = 1080 } } });
        store.Save();

        var loaded = ProfileStore.Load(_dir, out var error);
        Assert.IsNull(error);
        Assert.HasCount(2, loaded.Profiles);

        var p = loaded.Profiles[0];
        var want = SampleProfile();
        Assert.AreEqual(want.Name, p.Name);
        Assert.AreEqual(want.Hotkey, p.Hotkey);
        Assert.HasCount(2, p.Displays);
        for (int i = 0; i < 2; i++)
        {
            var a = want.Displays[i];
            var b = p.Displays[i];
            Assert.AreEqual(a.DevicePath, b.DevicePath);
            Assert.AreEqual(a.FriendlyName, b.FriendlyName);
            Assert.AreEqual(a.EdidManufacturer, b.EdidManufacturer);
            Assert.AreEqual(a.EdidProduct, b.EdidProduct);
            Assert.AreEqual((a.X, a.Y, a.Width, a.Height), (b.X, b.Y, b.Width, b.Height));
            Assert.AreEqual(a.Rotation, b.Rotation);
            Assert.AreEqual((a.RefreshNumerator, a.RefreshDenominator), (b.RefreshNumerator, b.RefreshDenominator));
            Assert.AreEqual(a.Primary, b.Primary);
            Assert.AreEqual(a.ColorProfile, b.ColorProfile);
        }
        Assert.AreEqual("Drawing 'quoted' \"name\" 日本", loaded.Profiles[1].Name);
        Assert.IsNull(loaded.Profiles[1].Hotkey);
    }

    [TestMethod]
    public void Save_WritesReadableJson()
    {
        var store = new ProfileStore(_dir);
        store.Profiles.Add(SampleProfile());
        store.Save();
        string json = File.ReadAllText(FilePath);
        StringAssert.Contains(json, "\"rotation\": \"Portrait\"");
        StringAssert.Contains(json, "\"text\": \"Ctrl+Alt+1\"");
        StringAssert.Contains(json, "Kamvas \\\"Pro\\\" 16 ✏️ ü");
        Assert.DoesNotContain("refreshHz", json);
        Assert.DoesNotContain("summary", json);
    }

    [TestMethod]
    public void Save_IsAtomic_NoTempFileLeftAndCreatesFolder()
    {
        string folder = Path.Combine(_dir, "nested");
        var store = new ProfileStore(folder);
        store.Profiles.Add(SampleProfile());
        store.Save();
        store.Profiles[0].Name = "Renamed";
        store.Save(); // second save replaces an existing file

        CollectionAssert.AreEqual(new[] { ProfileStore.FileName }, Directory.GetFiles(folder).Select(Path.GetFileName).ToArray());
        Assert.AreEqual("Renamed", ProfileStore.Load(folder, out _).Profiles.Single().Name);
    }

    [TestMethod]
    public void Save_OverwritesStaleTempFileFromACrash()
    {
        File.WriteAllText(FilePath + ".tmp", "half a file");
        var store = new ProfileStore(_dir);
        store.Profiles.Add(SampleProfile());
        store.Save();
        Assert.IsFalse(File.Exists(FilePath + ".tmp"));
        Assert.HasCount(1, ProfileStore.Load(_dir, out _).Profiles);
    }

    [TestMethod]
    public void Save_WriteFails_KeepsExistingFileIntact()
    {
        var store = new ProfileStore(_dir);
        store.Profiles.Add(SampleProfile());
        store.Save();
        string before = File.ReadAllText(FilePath);

        Directory.CreateDirectory(FilePath + ".tmp"); // the temp file can't be written, like a full disk
        store.Profiles.Clear();
        Assert.Throws<Exception>(() => store.Save());

        Assert.AreEqual(before, File.ReadAllText(FilePath));
    }

    [TestMethod]
    public void Load_CorruptJson_KeepsBackupAndReturnsEmptyWithMessage()
    {
        File.WriteAllText(FilePath, "{ \"profiles\": [ { \"name\": ");
        var store = ProfileStore.Load(_dir, out var error, Noon);

        Assert.IsEmpty(store.Profiles);
        Assert.IsFalse(store.SavingBlocked);
        string backup = FilePath + ".bad-20261218-120000";
        Assert.IsTrue(File.Exists(backup));
        Assert.AreEqual("{ \"profiles\": [ { \"name\": ", File.ReadAllText(backup));
        Assert.IsNotNull(error);
        StringAssert.Contains(error, backup);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("not json")]
    [DataRow("{\"profiles\": [{\"name\": \"A\", \"displays\": [{\"rotation\": \"Sideways\"}]}]}")]
    public void Load_UnreadableContent_IsBackedUp(string content)
    {
        File.WriteAllText(FilePath, content);
        var store = ProfileStore.Load(_dir, out var error, Noon);
        Assert.IsEmpty(store.Profiles);
        Assert.IsNotNull(error);
        Assert.IsFalse(store.SavingBlocked);
        Assert.IsTrue(File.Exists(FilePath + ".bad-20261218-120000"));
    }

    [TestMethod]
    public void Load_CorruptTwiceInSameSecond_SecondBackupGetsNewName()
    {
        // Before the fix, the second load's backup name collided, the copy failed and saving was blocked.
        File.WriteAllText(FilePath, "garbage");
        ProfileStore.Load(_dir, out _, Noon);
        var second = ProfileStore.Load(_dir, out var error, Noon);

        Assert.IsFalse(second.SavingBlocked);
        Assert.IsTrue(File.Exists(FilePath + ".bad-20261218-120000-2"));
        StringAssert.Contains(error!, ".bad-20261218-120000-2");
    }

    [TestMethod]
    public void Load_CorruptAndBackupFails_BlocksSavingAndKeepsOriginal()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Needs a read-only folder (Unix permissions). The locked-file test covers Windows.");
            return;
        }

        File.WriteAllText(FilePath, "garbage");
        File.SetUnixFileMode(_dir, UnixFileMode.UserRead | UnixFileMode.UserExecute); // can't create the backup

        var store = ProfileStore.Load(_dir, out var error, Noon);

        Assert.IsTrue(store.SavingBlocked);
        Assert.IsNotNull(error);
        StringAssert.Contains(error, "won't save");
        store.Profiles.Add(SampleProfile());
        Assert.ThrowsExactly<IOException>(store.Save);
        Assert.AreEqual("garbage", File.ReadAllText(FilePath));
    }

    [TestMethod]
    public void Load_FileLockedByAnotherProgram_BlocksSavingAndKeepsOriginal()
    {
        File.WriteAllText(FilePath, "{\"profiles\": []}");
        ProfileStore store;
        string? error;
        using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            store = ProfileStore.Load(_dir, out error, Noon);

        Assert.IsTrue(store.SavingBlocked);
        Assert.IsNotNull(error);
        Assert.ThrowsExactly<IOException>(store.Save);
        Assert.AreEqual("{\"profiles\": []}", File.ReadAllText(FilePath));
        Assert.IsFalse(Directory.GetFiles(_dir).Any(f => f.Contains(".bad-")));
    }

    [TestMethod]
    [DataRow("null")]
    [DataRow("{}")]
    [DataRow("{\"profiles\": null}")]
    [DataRow("{\"version\": 1, \"profiles\": []}")]
    public void Load_EmptyOrNullProfiles_IsEmptyWithoutError(string json)
    {
        File.WriteAllText(FilePath, json);
        var store = ProfileStore.Load(_dir, out var error);
        Assert.IsNull(error);
        Assert.IsEmpty(store.Profiles);
    }

    [TestMethod]
    public void Load_HandEditedNulls_AreNormalisedOrSkippedWithCount()
    {
        File.WriteAllText(FilePath, """
        {
          "profiles": [
            null,
            { "name": "No displays", "displays": null },
            { "name": null, "displays": [ { "width": 10, "height": 10 } ] },
            { "name": "   ", "displays": [ { "width": 10, "height": 10 } ] },
            { "name": "  Good  ", "displays": [ null, { "devicePath": null, "friendlyName": null, "width": 10, "height": 10 }, { "friendlyName": " " } ] }
          ]
        }
        """);
        var store = ProfileStore.Load(_dir, out var error);

        var good = store.Profiles.Single();
        Assert.AreEqual("Good", good.Name);
        Assert.HasCount(2, good.Displays);
        Assert.AreEqual("", good.Displays[0].DevicePath);
        Assert.AreEqual("Display", good.Displays[0].FriendlyName);
        Assert.AreEqual("Display", good.Displays[1].FriendlyName);
        Assert.AreEqual("4 saved layouts were incomplete (no name or no screens) and skipped.", error);
        Assert.IsFalse(store.SavingBlocked);
    }

    [TestMethod]
    public void Load_SingleSkippedLayout_UsesSingularMessage()
    {
        File.WriteAllText(FilePath, "{\"profiles\": [null]}");
        ProfileStore.Load(_dir, out var error);
        Assert.AreEqual("1 saved layout was incomplete (no name or no screens) and skipped.", error);
    }

    [TestMethod]
    [DataRow(0u, 0x41u)]     // no modifier: would steal "A" from every app
    [DataRow(4u, 0x41u)]     // Shift only
    [DataRow(2u, 0u)]        // no key
    [DataRow(2u, 0x11u)]     // Ctrl+Ctrl
    [DataRow(0x4002u, 0x41u)] // unknown flag bits
    public void Load_HotkeyThatCouldntBeSetInTheApp_IsDroppedWithMessage(uint mods, uint key)
    {
        File.WriteAllText(FilePath,
            $"{{\"profiles\": [{{\"name\": \"A\", \"hotkey\": {{\"modifiers\": {mods}, \"key\": {key}}}, \"displays\": [{{}}]}}]}}");
        var store = ProfileStore.Load(_dir, out var error);
        Assert.IsNull(store.Profiles.Single().Hotkey);
        Assert.IsNotNull(error);
        StringAssert.Contains(error, "shortcut");
    }

    [TestMethod]
    public void Load_ValidHotkey_IgnoresHandEditedText()
    {
        File.WriteAllText(FilePath,
            "{\"profiles\": [{\"name\": \"A\", \"hotkey\": {\"modifiers\": 3, \"key\": 50, \"text\": \"nonsense\"}, \"displays\": [{}]}]}");
        var store = ProfileStore.Load(_dir, out var error);
        Assert.IsNull(error);
        Assert.AreEqual(new Hotkey(3, 50), store.Profiles.Single().Hotkey);
        Assert.AreEqual("Ctrl+Alt+2", store.Profiles.Single().Hotkey!.ToString());
    }

    [TestMethod]
    public void Find_IsCaseInsensitive_AndReturnsNullWhenAbsent()
    {
        var store = new ProfileStore(_dir);
        store.Profiles.Add(SampleProfile("Drawing"));
        store.Profiles.Add(SampleProfile("Side portrait"));
        Assert.AreSame(store.Profiles[0], store.Find("DRAWING"));
        Assert.AreSame(store.Profiles[1], store.Find("side PORTRAIT"));
        Assert.IsNull(store.Find("Gaming"));
    }

    [TestMethod]
    public void ManyLayouts_RoundTrip()
    {
        // The user asked whether more than two layouts are supported: there's no limit.
        var store = new ProfileStore(_dir);
        for (int i = 0; i < 25; i++) store.Profiles.Add(SampleProfile($"Layout {i}"));
        store.Save();
        var loaded = ProfileStore.Load(_dir, out var error);
        Assert.IsNull(error);
        CollectionAssert.AreEqual(store.Profiles.Select(p => p.Name).ToList(), loaded.Profiles.Select(p => p.Name).ToList());
    }
}
