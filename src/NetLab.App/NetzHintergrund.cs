using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace NetLab;

/// <summary>
/// Dekoratives Netz für Titel, Menüs und freie Flächen.
/// Liegt nicht auf der Arbeitsfläche und ist keine Simulationsleitung.
/// </summary>
public class NetzHintergrund : FrameworkElement
{
    public static readonly DependencyProperty AktivProperty =
        DependencyProperty.Register(nameof(Aktiv), typeof(bool), typeof(NetzHintergrund),
            new PropertyMetadata(true, (d, _) => ((NetzHintergrund)d).NachAktiv()));

    static readonly List<WeakReference<NetzHintergrund>> Felder = new();
    static readonly (byte R, byte G, byte B)[] Farben =
    {
        (0, 217, 223),
        (21, 151, 212),
        (61, 196, 120)
    };
    static DispatcherTimer? takt;
    static Pen[] linien = [];
    static SolidColorBrush[] knotenPinsel = [];
    static Pen[] impuls = [];
    static double phase;
    static bool laufErlaubt = true;
    static bool stifteBereit;

    readonly List<Punkt> punkte = new();
    readonly List<Kante> kanten = new();
    int gebautBreite = -1;
    int gebautHoehe = -1;

    public NetzHintergrund()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        Loaded += (_, _) => { StelleStifte(); Anmelden(); NachAktiv(); };
        Unloaded += (_, _) => InvalidateVisual();
        IsVisibleChanged += (_, _) => NachAktiv();
    }

    static void StelleStifte()
    {
        if (stifteBereit) return;
        linien = new Pen[Farben.Length];
        knotenPinsel = new SolidColorBrush[Farben.Length];
        impuls = new Pen[Farben.Length];
        for (var i = 0; i < Farben.Length; i++)
        {
            var (r, g, b) = Farben[i];
            linien[i] = Stift(Color.FromArgb(42, r, g, b), 1);
            knotenPinsel[i] = new SolidColorBrush(Color.FromRgb(r, g, b));
            knotenPinsel[i].Freeze();
            impuls[i] = Stift(Color.FromRgb(r, g, b), 1.6);
        }
        takt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(66) };
        takt.Tick += (_, _) => Tick();
        stifteBereit = true;
    }

    public bool Aktiv
    {
        get => (bool)GetValue(AktivProperty);
        set => SetValue(AktivProperty, value);
    }

    public static void SetzeLauf(bool an)
    {
        laufErlaubt = an;
        StelleStifte();
        if (!an) takt?.Stop();
        else TaktPruefen();
    }

    static Pen Stift(Color farbe, double staerke)
    {
        var stift = new Pen(new SolidColorBrush(farbe), staerke)
        {
            StartLineCap = PenLineCap.Flat,
            EndLineCap = PenLineCap.Flat
        };
        stift.Freeze();
        return stift;
    }

    void NachAktiv()
    {
        Anmelden();
        InvalidateVisual();
        TaktPruefen();
    }

    void Anmelden()
    {
        foreach (var eintrag in Felder)
        {
            if (eintrag.TryGetTarget(out var feld) && ReferenceEquals(feld, this)) return;
        }
        Felder.Add(new WeakReference<NetzHintergrund>(this));
    }

    static void TaktPruefen()
    {
        if (!laufErlaubt || takt == null) return;
        foreach (var eintrag in Felder)
        {
            if (eintrag.TryGetTarget(out var feld) && feld.SollTicken())
            {
                if (!takt.IsEnabled) takt.Start();
                return;
            }
        }
        takt.Stop();
    }

    bool SollTicken() => Aktiv && IsVisible && ActualWidth > 8 && ActualHeight > 8;

    static void Tick()
    {
        phase += 0.018;
        var irgendwer = false;
        for (var i = Felder.Count - 1; i >= 0; i--)
        {
            if (!Felder[i].TryGetTarget(out var feld))
            {
                Felder.RemoveAt(i);
                continue;
            }
            if (!feld.SollTicken()) continue;
            irgendwer = true;
            feld.InvalidateVisual();
        }
        if (!irgendwer || !laufErlaubt) takt?.Stop();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!Aktiv || ActualWidth < 8 || ActualHeight < 8) return;
        StelleStifte();
        Sicherstellen();
        var breite = ActualWidth;
        var hoehe = ActualHeight;
        foreach (var kante in kanten)
        {
            var a = Ort(punkte[kante.A], breite, hoehe);
            var b = Ort(punkte[kante.B], breite, hoehe);
            dc.DrawLine(linien[kante.Farbe], a, b);
            if (!kante.Impuls) continue;
            var strecke = (phase * kante.Tempo + kante.Versatz) % 1;
            if (strecke < 0) strecke += 1;
            var sicht = Math.Sin(Math.PI * strecke);
            if (sicht < 0.08) continue;
            var x = a.X + (b.X - a.X) * strecke;
            var y = a.Y + (b.Y - a.Y) * strecke;
            var laenge = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            if (laenge < 1) continue;
            var ux = (b.X - a.X) / laenge * 6;
            var uy = (b.Y - a.Y) / laenge * 6;
            dc.PushOpacity(sicht);
            dc.DrawLine(impuls[kante.Farbe], new Point(x - ux, y - uy), new Point(x + ux, y + uy));
            dc.Pop();
        }

        foreach (var punkt in punkte)
        {
            var ort = Ort(punkt, breite, hoehe);
            var atmen = 0.28 + 0.72 * (0.5 + 0.5 * Math.Sin(phase * punkt.Tempo + punkt.Versatz));
            if (atmen < 0.08) continue;
            var aufblitz = Math.Sin(phase * 0.55 + punkt.Versatz * 2.1) > 0.9;
            var groesse = aufblitz ? 4.5 : 2.4;
            dc.PushOpacity(aufblitz ? Math.Min(1, atmen + 0.35) : atmen);
            dc.DrawRectangle(knotenPinsel[punkt.Farbe], null, new Rect(ort.X - groesse / 2, ort.Y - groesse / 2, groesse, groesse));
            dc.Pop();
        }
    }

    void Sicherstellen()
    {
        var breite = Math.Max(1, (int)(ActualWidth / 40));
        var hoehe = Math.Max(1, (int)(ActualHeight / 40));
        if (breite == gebautBreite && hoehe == gebautHoehe && punkte.Count > 0) return;
        gebautBreite = breite;
        gebautHoehe = hoehe;
        punkte.Clear();
        kanten.Clear();

        var spalten = Math.Clamp((int)(ActualWidth / 120), ActualHeight < 70 ? 4 : 3, 8);
        var zeilen = ActualHeight < 56 ? 1 : Math.Clamp((int)(ActualHeight / 96), 2, 6);
        if (spalten * zeilen > 32) zeilen = Math.Max(1, 32 / spalten);
        var zufall = new Random(breite * 73856093 ^ hoehe * 19349663 ^ 17);
        for (var y = 0; y < zeilen; y++)
        {
            for (var x = 0; x < spalten; x++)
            {
                var nx = (x + 0.5) / spalten + (zufall.NextDouble() - 0.5) * 0.12;
                var ny = zeilen == 1 ? 0.5 + (zufall.NextDouble() - 0.5) * 0.2 : (y + 0.5) / zeilen + (zufall.NextDouble() - 0.5) * 0.1;
                punkte.Add(new Punkt(
                    Math.Clamp(nx, 0.04, 0.96),
                    Math.Clamp(ny, 0.08, 0.92),
                    0.35 + zufall.NextDouble() * 1.15,
                    zufall.NextDouble() * Math.PI * 2,
                    zufall.Next(Farben.Length)));
            }
        }

        for (var i = 0; i < punkte.Count; i++)
        {
            var grad = 0;
            for (var j = i + 1; j < punkte.Count && grad < 2; j++)
            {
                var dx = (punkte[i].X - punkte[j].X) * ActualWidth;
                var dy = (punkte[i].Y - punkte[j].Y) * ActualHeight;
                var abstand = Math.Sqrt(dx * dx + dy * dy);
                if (abstand < 42 || abstand > 168) continue;
                var fremd = kanten.Count(k => k.A == j || k.B == j);
                if (fremd >= 3) continue;
                kanten.Add(new Kante(i, j, 0.12 + zufall.NextDouble() * 0.55, zufall.NextDouble(), punkte[i].Farbe, kanten.Count % 3 == 0));
                grad++;
            }
        }
    }

    static Point Ort(Punkt punkt, double breite, double hoehe) => new(punkt.X * breite, punkt.Y * hoehe);

    readonly record struct Punkt(double X, double Y, double Tempo, double Versatz, int Farbe);
    readonly record struct Kante(int A, int B, double Tempo, double Versatz, int Farbe, bool Impuls);
}
