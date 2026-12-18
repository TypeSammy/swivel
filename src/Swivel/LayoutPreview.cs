using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Swivel;

/// <summary>Small schematic of a saved layout: one rounded box per display, primary display filled with the accent colour.</summary>
public sealed class LayoutPreview : FrameworkElement
{
    public static readonly DependencyProperty DisplaysProperty = DependencyProperty.Register(
        nameof(Displays), typeof(IList<DisplaySettings>), typeof(LayoutPreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IList<DisplaySettings>? Displays
    {
        get => (IList<DisplaySettings>?)GetValue(DisplaysProperty);
        set => SetValue(DisplaysProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var rects = PreviewGeometry.Layout(Displays?.ToList(), ActualWidth, ActualHeight);
        if (rects.Count == 0) return;

        var stroke = new Pen(Find("TextFillColorSecondaryBrush", Brushes.Gray), 1.25);
        var accent = Find("AccentFillColorDefaultBrush", SystemColors.HighlightBrush);
        var fill = Find("ControlFillColorDefaultBrush", new SolidColorBrush(Color.FromArgb(0x30, 0x80, 0x80, 0x80)));

        foreach (var r in rects)
            dc.DrawRoundedRectangle(r.Primary ? accent : fill, stroke, new Rect(r.X, r.Y, r.Width, r.Height), 3, 3);
    }

    private Brush Find(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;
}
