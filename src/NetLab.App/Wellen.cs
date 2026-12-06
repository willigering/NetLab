using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace NetLab;

public class Wellen : FrameworkElement
{
    readonly DispatcherTimer timer;
    double phase;
    public bool Aktiv { get; set; } = true;

    public Wellen()
    {
        IsHitTestVisible = false;
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        timer.Tick += (_, _) =>
        {
            if (!Aktiv || ActualWidth < 1) return;
            phase += 0.08;
            InvalidateVisual();
        };
        Loaded += (_, _) => { if (Aktiv) timer.Start(); };
        Unloaded += (_, _) => timer.Stop();
    }

    public void Anwenden()
    {
        if (Aktiv) timer.Start();
        else timer.Stop();
        InvalidateVisual();
    }

    public void Stopp() => timer.Stop();

    protected override void OnRender(DrawingContext dc)
    {
        if (!Aktiv || ActualWidth < 1 || ActualHeight < 1) return;
        Zeichne(dc, 0.18, 46, 0);
        Zeichne(dc, 0.10, 28, 1.4);
    }

    void Zeichne(DrawingContext dc, double staerke, double amplitude, double versatz)
    {
        var farbe = Color.FromArgb((byte)(255 * staerke), 0, 217, 223);
        var stift = new Pen(new SolidColorBrush(farbe), 1.2);
        stift.Freeze();
        var figur = new StreamGeometry();
        using (var g = figur.Open())
        {
            var y0 = ActualHeight * 0.72;
            g.BeginFigure(new Point(0, y0), false, false);
            for (double x = 0; x <= ActualWidth; x += 8)
            {
                var y = y0 + Math.Sin((x / 140) + phase + versatz) * amplitude;
                g.LineTo(new Point(x, y), true, false);
            }
        }
        figur.Freeze();
        dc.DrawGeometry(null, stift, figur);
    }
}
