using System.Windows;
using System.Windows.Media;
using SonicZip.Models;

namespace SonicZip.Views;

/// <summary>
/// Lightweight custom control that draws an audio waveform from per-bucket min/max peaks.
/// Renders one vertical line per pixel column via <see cref="DrawingContext"/> — efficient
/// even for long files (we only ever draw ~ControlWidth lines).
/// </summary>
public sealed class WaveformControl : FrameworkElement
{
    public static readonly DependencyProperty PeaksProperty =
        DependencyProperty.Register(
            nameof(Peaks), typeof(WaveformData), typeof(WaveformControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public WaveformData? Peaks
    {
        get => (WaveformData?)GetValue(PeaksProperty);
        set => SetValue(PeaksProperty, value);
    }

    private static readonly Brush WaveBrush = Frozen(Color.FromRgb(0x25, 0x63, 0xEB));
    private static readonly Pen WavePen = FrozenPen(WaveBrush, 1);
    private static readonly Pen AxisPen = FrozenPen(Frozen(Color.FromRgb(0xCB, 0xD5, 0xE1)), 1);

    public WaveformControl()
    {
        // Re-draw when resized so the waveform always fills the control.
        SizeChanged += (_, _) => InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        // Transparent fill so the whole area is hit-testable / painted.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));

        double mid = h / 2.0;
        dc.DrawLine(AxisPen, new Point(0, mid), new Point(w, mid)); // zero-amplitude line

        var peaks = Peaks;
        if (peaks is null || peaks.Max.Length == 0 || peaks.Min.Length != peaks.Max.Length) return;

        int n = peaks.Max.Length;
        int width = (int)w;

        for (int x = 0; x < width; x++)
        {
            // Aggregate all buckets that fall under this pixel column.
            int b0 = (int)((double)x / width * n);
            int b1 = (int)((double)(x + 1) / width * n);
            if (b1 <= b0) b1 = b0 + 1;
            if (b1 > n) b1 = n;

            float mn = float.MaxValue, mx = float.MinValue;
            for (int b = b0; b < b1; b++)
            {
                if (peaks.Min[b] < mn) mn = peaks.Min[b];
                if (peaks.Max[b] > mx) mx = peaks.Max[b];
            }
            if (mn > mx) continue;

            double yTop = mid - mx * mid;
            double yBot = mid - mn * mid;
            if (yBot - yTop < 1) yBot = yTop + 1; // keep near-silent columns visible
            dc.DrawLine(WavePen, new Point(x + 0.5, yTop), new Point(x + 0.5, yBot));
        }
    }

    private static SolidColorBrush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Pen FrozenPen(Brush brush, double thickness)
    {
        var p = new Pen(brush, thickness);
        p.Freeze();
        return p;
    }
}
