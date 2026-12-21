using System;
using System.Collections.Generic;
using System.Linq;

namespace Swivel;

/// <summary>One display's box in a layout preview, in the preview's own pixels.</summary>
public readonly record struct PreviewRect(double X, double Y, double Width, double Height, bool Primary);

/// <summary>The maths behind LayoutPreview: scales a saved layout into a small box, keeping its shape and centring it.</summary>
public static class PreviewGeometry
{
    /// <summary>
    /// Returns one rect per display, in order. Empty if there's nothing sensible to draw (no displays, zero-size
    /// layout, box too small). Displays left of or above the main one (negative positions) are shifted in.
    /// </summary>
    public static List<PreviewRect> Layout(IReadOnlyList<DisplaySettings>? displays, double boxWidth, double boxHeight, double pad = 2)
    {
        var result = new List<PreviewRect>();
        if (displays is null || displays.Count == 0) return result;

        double minX = displays.Min(d => d.X), minY = displays.Min(d => d.Y);
        double maxX = displays.Max(d => d.X + DrawSize(d).W), maxY = displays.Max(d => d.Y + DrawSize(d).H);
        double w = maxX - minX, h = maxY - minY;
        if (w <= 0 || h <= 0) return result;

        double scale = Math.Min((boxWidth - 2 * pad) / w, (boxHeight - 2 * pad) / h);
        if (scale <= 0 || double.IsNaN(scale)) return result;
        double offsetX = (boxWidth - w * scale) / 2, offsetY = (boxHeight - h * scale) / 2;

        foreach (var d in displays)
        {
            double x = offsetX + (d.X - minX) * scale, y = offsetY + (d.Y - minY) * scale;
            var (dw, dh) = DrawSize(d);
            double rw = Math.Max(0, dw * scale), rh = Math.Max(0, dh * scale);
            // Small gap so touching screens read as two.
            if (rw > 4 && rh > 4) { x += 1.5; y += 1.5; rw -= 3; rh -= 3; }
            result.Add(new PreviewRect(x, y, rw, rh, d.Primary));
        }
        return result;
    }

    /// <summary>
    /// The size to draw a display at. Windows can report a rotated screen's mode in its un-rotated (wide) shape,
    /// so a portrait display that comes back wider than tall is swapped to look portrait in the preview.
    /// </summary>
    private static (double W, double H) DrawSize(DisplaySettings d) =>
        d.IsPortrait && d.Width > d.Height ? (d.Height, d.Width) : (d.Width, d.Height);
}
