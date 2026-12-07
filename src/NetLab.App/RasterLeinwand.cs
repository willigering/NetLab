using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NetLab;

public class RasterLeinwand : Canvas
{
    public bool RasterAktiv { get; set; } = true;
    public double Schrittweite { get; set; } = 24;

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (!RasterAktiv || ActualWidth < 1) return;
        var stift = new Pen(new SolidColorBrush(Color.FromArgb(28, 90, 120, 140)), 1);
        stift.Freeze();
        for (double x = 0; x <= ActualWidth; x += Schrittweite)
            dc.DrawLine(stift, new Point(x, 0), new Point(x, ActualHeight));
        for (double y = 0; y <= ActualHeight; y += Schrittweite)
            dc.DrawLine(stift, new Point(0, y), new Point(ActualWidth, y));
    }
}
