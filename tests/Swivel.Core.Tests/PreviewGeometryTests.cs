using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Swivel.Tests;

[TestClass]
public sealed class PreviewGeometryTests
{
    // Same size as the card preview in MainWindow.xaml.
    private const double BoxW = 96, BoxH = 60, Eps = 1e-9;

    private static DisplaySettings D(int x, int y, int w, int h, bool primary = false,
        DisplayRotation rot = DisplayRotation.Landscape) =>
        new() { X = x, Y = y, Width = w, Height = h, Primary = primary, Rotation = rot };

    private static void AssertInsideBox(IEnumerable<PreviewRect> rects)
    {
        foreach (var r in rects)
        {
            Assert.IsGreaterThanOrEqualTo(-Eps, r.X);
            Assert.IsGreaterThanOrEqualTo(-Eps, r.Y);
            Assert.IsLessThanOrEqualTo(BoxW + Eps, r.X + r.Width);
            Assert.IsLessThanOrEqualTo(BoxH + Eps, r.Y + r.Height);
            Assert.IsGreaterThanOrEqualTo(0, r.Width);
            Assert.IsGreaterThanOrEqualTo(0, r.Height);
        }
    }

    [TestMethod]
    public void SidePortrait_PortraitRectIsTallerThanWide_AndToTheRight()
    {
        var rects = PreviewGeometry.Layout(new[]
        {
            D(0, 0, 2560, 1440, primary: true),
            D(2560, 0, 1080, 1920, rot: DisplayRotation.Portrait),
        }, BoxW, BoxH);

        Assert.HasCount(2, rects);
        Assert.IsTrue(rects[0].Primary);
        Assert.IsFalse(rects[1].Primary);
        Assert.IsGreaterThan(rects[1].Width, rects[1].Height);
        Assert.IsGreaterThan(rects[0].Height, rects[0].Width);
        Assert.IsGreaterThanOrEqualTo(rects[0].X + rects[0].Width, rects[1].X);
        AssertInsideBox(rects);
    }

    [TestMethod]
    public void SidePortrait_ReportedInUnrotatedShape_IsStillDrawnTall()
    {
        // Seen on a real PC: Windows gave the rotated pen display as 1920x1080 with rotation 90.
        var rects = PreviewGeometry.Layout(new[]
        {
            D(0, 0, 2560, 1440, primary: true),
            D(2560, 0, 1920, 1080, rot: DisplayRotation.Portrait),
        }, BoxW, BoxH);

        Assert.IsGreaterThan(rects[1].Width, rects[1].Height);
        Assert.IsGreaterThanOrEqualTo(rects[0].X + rects[0].Width, rects[1].X);
        AssertInsideBox(rects);
    }

    [TestMethod]
    public void Drawing_PenBelow_IsUnderTheMain()
    {
        var rects = PreviewGeometry.Layout(new[] { D(0, 0, 2560, 1440, true), D(320, 1440, 1920, 1080) }, BoxW, BoxH);
        Assert.IsGreaterThanOrEqualTo(rects[0].Y + rects[0].Height, rects[1].Y);
        AssertInsideBox(rects);
    }

    [TestMethod]
    public void NegativeCoordinates_AreShiftedIntoTheBox()
    {
        // Pen display left of and above the main screen.
        var rects = PreviewGeometry.Layout(new[] { D(0, 0, 1920, 1080, true), D(-1080, -500, 1080, 1920) }, BoxW, BoxH);
        AssertInsideBox(rects);
        Assert.IsLessThan(rects[0].X, rects[1].X);
        Assert.IsLessThan(rects[0].Y, rects[1].Y);
    }

    [TestMethod]
    public void SingleDisplay_IsCentredAndKeepsAspect()
    {
        var r = PreviewGeometry.Layout(new[] { D(0, 0, 1920, 1080, true) }, BoxW, BoxH)[0];
        AssertInsideBox(new[] { r });
        Assert.AreEqual(BoxW / 2, r.X + r.Width / 2, 1e-6);
        Assert.AreEqual(BoxH / 2, r.Y + r.Height / 2, 1e-6);
        // 16:9 within ~3px of the gap that's taken off each side.
        Assert.AreEqual(16.0 / 9, (r.Width + 3) / (r.Height + 3), 0.01);
    }

    [TestMethod]
    public void TouchingDisplays_DontOverlap()
    {
        var rects = PreviewGeometry.Layout(new[] { D(0, 0, 1920, 1080), D(1920, 0, 1920, 1080) }, BoxW, BoxH);
        Assert.IsLessThan(rects[1].X, rects[0].X + rects[0].Width);
    }

    [TestMethod]
    public void NothingToDraw_ReturnsEmpty()
    {
        Assert.IsEmpty(PreviewGeometry.Layout(null, BoxW, BoxH));
        Assert.IsEmpty(PreviewGeometry.Layout(new List<DisplaySettings>(), BoxW, BoxH));
        Assert.IsEmpty(PreviewGeometry.Layout(new[] { D(0, 0, 0, 0) }, BoxW, BoxH));
        Assert.IsEmpty(PreviewGeometry.Layout(new[] { D(0, 0, 1920, 1080) }, 0, 0));   // before layout
        Assert.IsEmpty(PreviewGeometry.Layout(new[] { D(0, 0, 1920, 1080) }, 3, 3));   // smaller than the padding
    }

    [TestMethod]
    public void NegativeSize_FromHandEditedFile_NeverGivesNegativeRect()
    {
        // WPF's Rect throws on a negative width or height, which would crash the window while drawing.
        var rects = PreviewGeometry.Layout(new[] { D(0, 0, 1920, 1080, true), D(1920, 0, -500, 1080) }, BoxW, BoxH);
        AssertInsideBox(rects);
        var tall = PreviewGeometry.Layout(new[] { D(0, 0, 1920, 1080, true), D(0, 1080, 1920, -500) }, BoxW, BoxH);
        AssertInsideBox(tall);
    }
}
