using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Swivel.Tests;

[TestClass]
public sealed class MonitorMatcherTests
{
    private const string DellPath = @"\\?\DISPLAY#DEL4321#5&1&UID1";
    private const string PenPath = @"\\?\DISPLAY#HUI1560#5&2&UID2";

    private static DisplaySettings Saved(string path, string name, ushort mfr, ushort product,
        int x = 0, int y = 0, int w = 1920, int h = 1080, DisplayRotation rot = DisplayRotation.Landscape) =>
        new() { DevicePath = path, FriendlyName = name, EdidManufacturer = mfr, EdidProduct = product, X = x, Y = y, Width = w, Height = h, Rotation = rot };

    private static ConnectedMonitor Connected(long adapter, uint id, string path, string name, ushort mfr, ushort product,
        bool active = true, bool available = true) =>
        new(new TargetId(adapter, id), path, name, mfr, product, active, available);

    private static Profile ProfileOf(params DisplaySettings[] displays) => new() { Name = "Test", Displays = displays.ToList() };

    [TestMethod]
    public void SameMonitors_AfterLuidChange_Match()
    {
        var saved = ProfileOf(Saved(DellPath, "Dell", 1, 1), Saved(PenPath, "Pen", 2, 2));
        // Adapter LUIDs are different after a reboot; device paths are the same.
        var now = new[] { Connected(999, 7, PenPath, "Pen", 2, 2), Connected(999, 3, DellPath, "Dell", 1, 1) };

        var match = MonitorMatcher.Match(saved.Displays, now);

        Assert.IsEmpty(match.Missing);
        Assert.AreEqual(new TargetId(999, 3), match.Matched[0].Monitor.Target);
        Assert.AreEqual(new TargetId(999, 7), match.Matched[1].Monitor.Target);
    }

    [TestMethod]
    public void DevicePath_IsCaseInsensitive()
    {
        var match = MonitorMatcher.Match(new[] { Saved(DellPath, "Dell", 0, 0) }, new[] { Connected(1, 1, DellPath.ToLowerInvariant(), "Dell", 0, 0) });
        Assert.IsEmpty(match.Missing);
    }

    [TestMethod]
    public void DevicePathChanged_SameEdid_MatchesByEdid()
    {
        var saved = new[] { Saved(PenPath, "Pen", 2, 2) };
        var now = new[] { Connected(1, 1, DellPath, "Dell", 1, 1), Connected(1, 2, @"\\?\DISPLAY#HUI1560#other-port", "Pen", 2, 2) };

        var match = MonitorMatcher.Match(saved, now);

        Assert.IsEmpty(match.Missing);
        Assert.AreEqual(new TargetId(1, 2), match.Matched.Single().Monitor.Target);
    }

    [TestMethod]
    public void NoEdid_AndDevicePathChanged_IsMissing()
    {
        var match = MonitorMatcher.Match(new[] { Saved(PenPath, "Pen", 0, 0) }, new[] { Connected(1, 1, "other", "Pen", 0, 0) });
        CollectionAssert.AreEqual(new[] { "Pen" }, match.Missing.ToList());
    }

    [TestMethod]
    public void TwoIdenticalModels_SamePorts_PairByDevicePath()
    {
        var saved = new[] { Saved("path-A", "Left", 5, 5), Saved("path-B", "Right", 5, 5) };
        var now = new[] { Connected(1, 2, "path-B", "Twin", 5, 5), Connected(1, 1, "path-A", "Twin", 5, 5) };

        var match = MonitorMatcher.Match(saved, now);

        Assert.IsEmpty(match.Missing);
        Assert.AreEqual("path-A", match.Matched[0].Monitor.DevicePath);
        Assert.AreEqual("path-B", match.Matched[1].Monitor.DevicePath);
    }

    [TestMethod]
    public void TwoIdenticalModels_OneMovedPort_ExactPathWinsAndMovedOneFollows()
    {
        // Bug before the fix: "Left" was matched first, by EDID, saw two candidates and was reported missing,
        // even though "Right" is still on its port and the only other identical monitor must be "Left".
        var saved = new[] { Saved("path-A", "Left", 5, 5), Saved("path-B", "Right", 5, 5) };
        var now = new[] { Connected(1, 1, "path-B", "Twin", 5, 5), Connected(1, 2, "path-C", "Twin", 5, 5) };

        var match = MonitorMatcher.Match(saved, now);

        Assert.IsEmpty(match.Missing);
        Assert.AreEqual("path-C", match.Matched[0].Monitor.DevicePath);
        Assert.AreEqual("path-B", match.Matched[1].Monitor.DevicePath);
    }

    [TestMethod]
    public void TwoIdenticalModels_OnlyOneConnected_DoesNotStealIt()
    {
        // Bug before the fix: "Left" (port gone) grabbed "Right"'s monitor by EDID, then "Right" was reported
        // missing, so the error named the wrong screen.
        var saved = new[] { Saved("path-A", "Left", 5, 5), Saved("path-B", "Right", 5, 5) };
        var now = new[] { Connected(1, 1, "path-B", "Twin", 5, 5) };

        var match = MonitorMatcher.Match(saved, now);

        CollectionAssert.AreEqual(new[] { "Left" }, match.Missing.ToList());
        Assert.AreEqual("Right", match.Matched.Single().Want.FriendlyName);
    }

    [TestMethod]
    public void TwoIdenticalModels_BothMovedPorts_AreReportedMissingNotGuessed()
    {
        var saved = new[] { Saved("path-A", "Left", 5, 5), Saved("path-B", "Right", 5, 5) };
        var now = new[] { Connected(1, 1, "path-C", "Twin", 5, 5), Connected(1, 2, "path-D", "Twin", 5, 5) };

        var match = MonitorMatcher.Match(saved, now);

        Assert.IsEmpty(match.Matched);
        CollectionAssert.AreEqual(new[] { "Left", "Right" }, match.Missing.ToList());
    }

    [TestMethod]
    public void TwoIdenticalModels_OnlyOneConnectedOnNewPort_IsNotGuessed()
    {
        // One twin is unplugged and the other moved port: it could be either saved display, so neither is picked.
        var saved = new[] { Saved("path-A", "Left", 5, 5), Saved("path-B", "Right", 5, 5) };
        var now = new[] { Connected(1, 1, "path-C", "Twin", 5, 5) };

        var match = MonitorMatcher.Match(saved, now);

        Assert.IsEmpty(match.Matched);
        CollectionAssert.AreEqual(new[] { "Left", "Right" }, match.Missing.ToList());
    }

    [TestMethod]
    public void OneSavedDisplay_TwoIdenticalMonitorsOnNewPorts_IsNotGuessed()
    {
        var saved = new[] { Saved("path-A", "Pen", 5, 5) };
        var now = new[] { Connected(1, 1, "path-C", "Twin", 5, 5), Connected(1, 2, "path-D", "Twin", 5, 5) };

        var match = MonitorMatcher.Match(saved, now);

        Assert.IsEmpty(match.Matched);
        CollectionAssert.AreEqual(new[] { "Pen" }, match.Missing.ToList());
    }

    [TestMethod]
    public void NoMonitorIsMatchedTwice()
    {
        var saved = new[] { Saved("p", "A", 5, 5), Saved("p", "B", 5, 5), Saved("q", "C", 5, 5) };
        var now = new[] { Connected(1, 1, "p", "Twin", 5, 5), Connected(1, 2, "r", "Twin", 5, 5) };

        var match = MonitorMatcher.Match(saved, now);

        var targets = match.Matched.Select(m => m.Monitor.Target).ToList();
        Assert.HasCount(targets.Count, targets.Distinct());
    }

    [TestMethod]
    public void UnavailableMonitor_IsNotMatched()
    {
        var match = MonitorMatcher.Match(new[] { Saved(PenPath, "Pen", 2, 2) }, new[] { Connected(1, 1, PenPath, "Pen", 2, 2, active: false, available: false) });
        CollectionAssert.AreEqual(new[] { "Pen" }, match.Missing.ToList());
    }

    [TestMethod]
    public void ProfileDisplayMissing_IsReported()
    {
        var saved = new[] { Saved(DellPath, "Dell", 1, 1), Saved(PenPath, "Kamvas", 2, 2) };
        var match = MonitorMatcher.Match(saved, new[] { Connected(1, 1, DellPath, "Dell", 1, 1) });
        CollectionAssert.AreEqual(new[] { "Kamvas" }, match.Missing.ToList());
    }

    [TestMethod]
    public void DisplaysTurnedOff_ExtraActiveMonitor_IsListed()
    {
        var profile = ProfileOf(Saved(DellPath, "Dell", 1, 1));
        var now = new[] { Connected(1, 1, DellPath, "Dell", 1, 1), Connected(1, 2, PenPath, "Kamvas", 2, 2, active: true) };
        CollectionAssert.AreEqual(new[] { "Kamvas" }, MonitorMatcher.DisplaysTurnedOff(profile, now));
    }

    [TestMethod]
    public void DisplaysTurnedOff_ExtraInactiveMonitor_IsNotListed()
    {
        var profile = ProfileOf(Saved(DellPath, "Dell", 1, 1));
        var now = new[] { Connected(1, 1, DellPath, "Dell", 1, 1), Connected(1, 2, PenPath, "Kamvas", 2, 2, active: false) };
        Assert.IsEmpty(MonitorMatcher.DisplaysTurnedOff(profile, now));
    }

    [TestMethod]
    public void DisplaysTurnedOff_InactiveMonitorInProfile_IsNotListed()
    {
        var profile = ProfileOf(Saved(DellPath, "Dell", 1, 1), Saved(PenPath, "Kamvas", 2, 2));
        var now = new[] { Connected(1, 1, DellPath, "Dell", 1, 1), Connected(1, 2, PenPath, "Kamvas", 2, 2, active: false) };
        Assert.IsEmpty(MonitorMatcher.DisplaysTurnedOff(profile, now));
    }

    [TestMethod]
    public void DisplaysTurnedOff_SavedDisplayMissing_IsEmpty()
    {
        var profile = ProfileOf(Saved(PenPath, "Kamvas", 2, 2));
        var now = new[] { Connected(1, 1, DellPath, "Dell", 1, 1) };
        Assert.IsEmpty(MonitorMatcher.DisplaysTurnedOff(profile, now));
    }

    [TestMethod]
    public void DisplaysTurnedOff_SameTargetTwice_ListedOnce()
    {
        var profile = ProfileOf(Saved(DellPath, "Dell", 1, 1));
        var now = new[] { Connected(1, 1, DellPath, "Dell", 1, 1), Connected(1, 2, PenPath, "Kamvas", 2, 2), Connected(1, 2, PenPath, "Kamvas", 2, 2) };
        CollectionAssert.AreEqual(new[] { "Kamvas" }, MonitorMatcher.DisplaysTurnedOff(profile, now));
    }

    // ---------- LayoutMatches ("Current" badge) ----------

    private static readonly DisplaySettings DellMain = Saved(DellPath, "Dell", 1, 1, 0, 0, 3840, 2160);
    private static readonly DisplaySettings PenRightPortrait = Saved(PenPath, "Pen", 2, 2, 3840, 0, 1080, 1920, DisplayRotation.Portrait);
    private static readonly DisplaySettings PenBelow = Saved(PenPath, "Pen", 2, 2, 0, 2160, 1920, 1080);

    [TestMethod]
    public void LayoutMatches_SameLayoutInAnyOrder()
    {
        Assert.IsTrue(MonitorMatcher.LayoutMatches(ProfileOf(DellMain, PenRightPortrait), new[] { PenRightPortrait, DellMain }));
    }

    [TestMethod]
    public void LayoutMatches_OtherLayout_IsFalse()
    {
        Assert.IsFalse(MonitorMatcher.LayoutMatches(ProfileOf(DellMain, PenRightPortrait), new[] { DellMain, PenBelow }));
    }

    [TestMethod]
    public void LayoutMatches_DifferentCount_IsFalse()
    {
        Assert.IsFalse(MonitorMatcher.LayoutMatches(ProfileOf(DellMain, PenRightPortrait), new[] { DellMain }));
    }

    [TestMethod]
    public void LayoutMatches_ExtraMonitorOn_IsFalse()
    {
        // Switching would turn the extra monitor off, so this isn't the saved layout.
        var extra = Saved("path-extra", "Extra", 3, 3, -1920, 0);
        Assert.IsFalse(MonitorMatcher.LayoutMatches(ProfileOf(DellMain, PenRightPortrait), new[] { DellMain, PenRightPortrait, extra }));
    }

    [TestMethod]
    [DataRow(1, 0, 0, 0)]  // moved right
    [DataRow(0, 1, 0, 0)]  // moved down
    [DataRow(0, 0, 1, 0)]  // other width (resolution)
    [DataRow(0, 0, 0, 1)]  // other height (resolution)
    public void LayoutMatches_OneValueDiffers_IsFalse(int dx, int dy, int dw, int dh)
    {
        var p = PenRightPortrait;
        var changed = Saved(PenPath, "Pen", 2, 2, p.X + dx, p.Y + dy, p.Width + dw, p.Height + dh, p.Rotation);
        Assert.IsFalse(MonitorMatcher.LayoutMatches(ProfileOf(DellMain, PenRightPortrait), new[] { DellMain, changed }));
    }

    [TestMethod]
    public void LayoutMatches_RotationDiffers_IsFalse()
    {
        var flipped = Saved(PenPath, "Pen", 2, 2, 3840, 0, 1080, 1920, DisplayRotation.PortraitFlipped);
        Assert.IsFalse(MonitorMatcher.LayoutMatches(ProfileOf(DellMain, PenRightPortrait), new[] { DellMain, flipped }));
    }

    [TestMethod]
    public void LayoutMatches_IdenticalModelsSwapped_IsFalse()
    {
        // Bug before the fix: matching by EDID let "Left" pair with the right-hand twin, so a swapped
        // layout showed the "Current" badge.
        var savedLeft = Saved("path-A", "Twin", 5, 5, 0, 0);
        var savedRight = Saved("path-B", "Twin", 5, 5, 1920, 0);
        var nowA = Saved("path-A", "Twin", 5, 5, 1920, 0);
        var nowB = Saved("path-B", "Twin", 5, 5, 0, 0);
        Assert.IsFalse(MonitorMatcher.LayoutMatches(ProfileOf(savedLeft, savedRight), new[] { nowA, nowB }));
        var sameA = Saved("path-A", "Twin", 5, 5, 0, 0);
        var sameB = Saved("path-B", "Twin", 5, 5, 1920, 0);
        Assert.IsTrue(MonitorMatcher.LayoutMatches(ProfileOf(savedLeft, savedRight), new[] { sameB, sameA }));
    }

    [TestMethod]
    public void LayoutMatches_MonitorOnNewPort_StillMatchesByEdid()
    {
        var moved = Saved("new-port", "Pen", 2, 2, 3840, 0, 1080, 1920, DisplayRotation.Portrait);
        Assert.IsTrue(MonitorMatcher.LayoutMatches(ProfileOf(DellMain, PenRightPortrait), new[] { DellMain, moved }));
    }
}
