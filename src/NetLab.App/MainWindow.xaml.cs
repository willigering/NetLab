using System.IO;
using DevSuite.Speicherung;
using IoPath = System.IO.Path;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using NetLab.Engine;

namespace NetLab;

public partial class MainWindow : Window
{
    const double KartenBreite = 172;
    const double KartenHoehe = 68;
    DoubleCollection? strichWlan;
    DoubleCollection? strichFaser;
    DoubleCollection? strichWan;
    const double RasterSchritt = 24;

    readonly bool selbsttest = Environment.GetEnvironmentVariable("NETLAB_SELBSTTEST") == "1";
    readonly bool bildlauf = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("NETLAB_BILD"));
    Projekt projekt = new();
    Laufzustand zustand = new();
    string? dateiPfad;
    bool geaendert;
    readonly List<string> historie = new();
    int historiePos = -1;
    bool historieSperre;

    bool verbindenAktiv;
    (string Id, string Port)? verbindenVon;
    readonly HashSet<string> auswahl = new();
    string? kabelAuswahl;

    readonly Dictionary<string, FrameworkElement> karten = new();
    readonly List<(Kabel Kabel, Line Linie)> leitungen = new();

    string? zieheId;
    Point zieheStart;
    Dictionary<string, Point> zieheUrsprung = new();

    Rectangle? band;
    Point bandStart;
    bool bandAn;
    bool paletteZieht;
    bool aufgabeGezaehlt;

    bool rasterAn = true;
    bool animationAn = true;
    bool wellenAn = true;
    double zoom = 1;

    PingErgebnis? letzterPing;
    IReadOnlyList<Schritt> letzteSchritte = Array.Empty<Schritt>();
    int spielIndex;
    bool spielt;
    bool pause;
    readonly DispatcherTimer spielTimer;
    Border? paketMarke;
    bool warMinimiert;
    readonly Dictionary<string, SolidColorBrush> protokollPinsel = new();

    readonly List<string> befehlVerlauf = new();
    int verlaufZeiger = -1;
    readonly List<string> hinweise = new();
    readonly List<string> letzteDateien = new();

    readonly HashSet<string> geloesteLektionen = new();
    readonly HashSet<string> freigeschalteteErfolge = new();
    int pingErfolge;
    int aufgabenErfolge;
    int subnetzErfolge;
    GlobalerLernstand.Startort? lernstandOrt;
    bool lernstandSpeicherfehlerGemeldet;

    Lage lage = new();
    string bereich = "werkstatt";

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public MainWindow()
    {
        InitializeComponent();
        var breiteBeobachter = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(ColumnDefinition.WidthProperty, typeof(ColumnDefinition));
        breiteBeobachter.AddValueChanged(SpalteLinks, (_, _) => KlappKnoepfeAktualisieren());
        breiteBeobachter.AddValueChanged(SpalteRechts, (_, _) => KlappKnoepfeAktualisieren());
        KlappKnoepfeAktualisieren();
        spielTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        spielTimer.Tick += (_, _) => SpielTick();
        if (!selbsttest && !bildlauf) LadeEinstellungen();
        if (!selbsttest && !bildlauf) LadeFortschritt();
        if (selbsttest || bildlauf || !LadeAutosave())
            SetzeProjekt(Beispiel.Firmennetz(), null, false);
        BauePalette();
        TerminalAusgabe.Text = "Befehle wirken nur in der Simulation. „hilfe“ listet Version " + Produkt.Version + ".\n";
        StateChanged += (_, _) => FensterZustand();
        Closing += (_, _) => BeimSchliessen();
        ChiquitaEinrichten();
        Closed += (_, _) => { NetzHintergrund.SetzeLauf(false); spielTimer.Stop(); pruefungsTimer?.Stop(); };
        PreviewKeyDown += VorschauTaste;
        Loaded += async (_, _) =>
        {
            AktualisiereSimulation();
            if (lernstandOrt?.Hinweis is { } hinweis) Hinweis(hinweis);
            if (!selbsttest && !bildlauf && lage.UpdateBeimStart)
                await PruefeUpdate(automatisch: true);
        };
        ContentRendered += (_, _) => NachErstemBild();
        AktualisiereSimulation();
        MarkiereWerkzeug();
        ZeigeBereich(bereich);
    }

    void NachErstemBild()
    {
        if (bildlauf)
        {
            try { SpeichereAnsichten(); Application.Current.Shutdown(0); }
            catch (Exception ex)
            {
                File.WriteAllText(IoPath.Combine(Environment.GetEnvironmentVariable("NETLAB_BILD")!, "fehler.txt"), ex.ToString());
                Application.Current.Shutdown(1);
            }
            return;
        }
        if (!selbsttest) return;
        var text = Selbsttest();
        var bild = IoPath.Combine(IoPath.GetTempPath(), "netlab-selbsttest.png");
        var bericht = IoPath.Combine(IoPath.GetTempPath(), "netlab-selbsttest.txt");
        try { SpeichereBild(bild); } catch (Exception ex) { text += "\nBild: " + ex.Message; }
        File.WriteAllText(bericht, text);
        Application.Current.Shutdown(text.StartsWith("ok", StringComparison.Ordinal) ? 0 : 1);
    }

    string Selbsttest()
    {
        if (StoppKnopf.IsEnabled) return "Stopp ist aktiv, obwohl nichts läuft.";
        if (!StartKnopf.IsEnabled) return "Start ist deaktiviert, obwohl Quelle und Ziel stehen.";
        StarteBerechnung(abspielen: false);
        if (letzterPing == null || !letzterPing.Erfolgreich)
            return "Ping im Beispielnetz fehlgeschlagen: " + (letzterPing?.Detail ?? "kein Ergebnis");
        if (StoppKnopf.IsEnabled) return "Stopp blieb nach der sofortigen Berechnung aktiv.";
        if (SpurListe.Items.Count == 0) return "Die Paketspur ist leer.";
        var pfad = IoPath.Combine(IoPath.GetTempPath(), "netlab-rundreise.netlab");
        File.WriteAllText(pfad, ProjektDatei.Speichern(projekt));
        var geladen = ProjektDatei.Laden(File.ReadAllText(pfad));
        var pruef = Simulator.Ping(geladen, new Laufzustand(), geladen.Geraete.First(g => g.Name == "PC-01").Id, "192.168.20.10", 1);
        if (!pruef.Erfolgreich) return "Gespeichertes Projekt antwortet nicht: " + pruef.Detail;
        if (Lernen.Lektionen.Count != 20) return "Lektionen: " + Lernen.Lektionen.Count;
        if (Aufgabenkatalog.Alle.Count < 75) return "Aufgaben: " + Aufgabenkatalog.Alle.Count;
        return PruefeLernansichten();
    }

    string PruefeLernansichten()
    {
        static IEnumerable<T> Elemente<T>(DependencyObject wurzel) where T : DependencyObject
        {
            foreach (var kind in LogicalTreeHelper.GetChildren(wurzel).OfType<DependencyObject>())
            {
                if (kind is T element) yield return element;
                foreach (var tiefer in Elemente<T>(kind)) yield return tiefer;
            }
        }

        static void Klicke(Button knopf) => knopf.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        ZeigeBereich("lernpfad");
        var lektion = Lernen.Lektionen.Single(l => l.Id == offeneLektion);
        var antworten = Elemente<RadioButton>(LernpfadHost).ToList();
        for (var i = 0; i < lektion.Quiz.Count; i++)
        {
            var gruppe = antworten.Where(r => r.GroupName == lektion.Id + "-" + i).ToList();
            gruppe[lektion.Quiz[i].Richtig].IsChecked = true;
        }
        Klicke(Elemente<Button>(LernpfadHost).Single(b => Equals(b.Content, "Auswerten")));
        if (!antworten.Any(r => r.IsChecked == true && Elemente<RadioButton>(LernpfadHost).Contains(r)) ||
            !Elemente<TextBlock>(LernpfadHost).Any(t => t.Text == "Die Lektion ist erledigt."))
            return "Die Lernansicht hat die Antworten oder die Rückmeldung verworfen.";

        ZeigeBereich("aufgaben");
        Klicke(Elemente<Button>(AufgabenHost).Single(b => Equals(b.Content, "Prüfung beginnen")));
        var antwort = Elemente<RadioButton>(AufgabenHost).First();
        antwort.IsChecked = true;
        ZeigeBereich("werkstatt");
        ZeigeBereich("aufgaben");
        if (pruefungsTimer?.IsEnabled != true || antwort.IsChecked != true || !Elemente<RadioButton>(AufgabenHost).Contains(antwort))
            return "Die Übungsprüfung wurde beim Tabwechsel verworfen.";
        Klicke(Elemente<Button>(AufgabenHost).Single(b => Equals(b.Content, "Abgeben")));
        if (pruefungsTimer != null || antwort.IsEnabled)
            return "Die abgegebene Übungsprüfung blieb aktiv.";

        if (Elemente<Button>(AufgabenHost).Any(b => Equals(b.Content, "Prüfen")))
            return "Eine Aufgabe lässt sich außerhalb der Werkstatt prüfen.";
        Klicke(Elemente<Button>(AufgabenHost).First(b => Equals(b.Content, "In die Werkstatt")));
        if (aktiveAufgabe != Szenarien.Alle[0] || AktiveAufgabePanel.Visibility != Visibility.Visible)
            return "Die geladene Aufgabe ist in der Werkstatt nicht erreichbar.";
        return "ok";
    }

    void SpeichereBild(string pfad)
    {
        UpdateLayout();
        var breite = Math.Max(1, (int)ActualWidth);
        var hoehe = Math.Max(1, (int)ActualHeight);
        var bild = new RenderTargetBitmap(breite, hoehe, 96, 96, PixelFormats.Pbgra32);
        bild.Render(this);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bild));
        using var stream = File.Create(pfad);
        encoder.Save(stream);
    }

    void SpeichereAnsichten()
    {
        var ordner = Environment.GetEnvironmentVariable("NETLAB_BILD")!;
        Directory.CreateDirectory(ordner);
        WindowState = WindowState.Normal;
        Left = 20;
        Top = 20;
        Width = 1100;
        Height = 720;
        UpdateLayout();
        SpeichereBild(IoPath.Combine(ordner, "schmal.png"));
        Width = 1920;
        Height = 1080;
        UpdateLayout();
        StarteBerechnung(abspielen: false);
        UpdateLayout();
        SpeichereBild(IoPath.Combine(ordner, "werkstatt.png"));
        ZeigeAktiveAufgabe(Szenarien.Alle[0]);
        UpdateLayout();
        SpeichereBild(IoPath.Combine(ordner, "aufgabe.png"));
        Einstellungen_Click(this, new RoutedEventArgs());
        UpdateLayout();
        SpeichereBild(IoPath.Combine(ordner, "einstellungen.png"));
        DialogZu();
        SetzeProjekt(Szenarien.Alle[0].Anfang(), null, false);
        ZeigeAktiveAufgabe(Szenarien.Alle[0]);
        ZeigeBereich("werkstatt");
        UpdateLayout();
        SpeichereBild(IoPath.Combine(ordner, "stoerung.png"));
        ZeigeBereich("lernpfad");
        UpdateLayout();
        SpeichereBild(IoPath.Combine(ordner, "lernpfad.png"));
    }

    static string DatenOrdner()
    {
        var ordner = IoPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NetLab");
        Directory.CreateDirectory(ordner);
        return ordner;
    }

    void LadeEinstellungen()
    {
        var pfad = IoPath.Combine(DatenOrdner(), "einstellungen.json");
        if (!File.Exists(pfad)) return;
        try
        {
            lage = JsonSerializer.Deserialize<Lage>(File.ReadAllText(pfad), Json) ?? new Lage();
            if (lage.Width >= MinWidth && lage.Height >= MinHeight)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = lage.Left;
                Top = lage.Top;
                Width = lage.Width;
                Height = lage.Height;
            }
            if (lage.Maximiert) WindowState = WindowState.Maximized;
            rasterAn = lage.Raster;
            animationAn = lage.Animation;
            wellenAn = lage.Wellen;
            RasterKasten.IsChecked = rasterAn;
            AnimationKasten.IsChecked = animationAn;
            Welt.RasterAktiv = rasterAn;
            if (lage.Links >= 0) SpalteLinks.Width = new GridLength(lage.Links is 240 or 232 ? 200 : lage.Links);
            if (lage.Rechts >= 0) SpalteRechts.Width = new GridLength(lage.Rechts == 320 ? 300 : lage.Rechts);
            if (lage.Unten >= 160) ZeileUnten.Height = new GridLength(lage.Unten == 260 ? 340 : lage.Unten);
            bereich = string.IsNullOrWhiteSpace(lage.Bereich) ? "werkstatt" : lage.Bereich;
            letzteDateien.Clear();
            letzteDateien.AddRange(lage.Letzte.Where(File.Exists).Take(8));
        }
        catch
        {
            lage = new Lage();
        }
    }

    void SpeichereEinstellungen()
    {
        if (WindowState == WindowState.Normal)
        {
            lage.Left = Left;
            lage.Top = Top;
            lage.Width = Width;
            lage.Height = Height;
            lage.Maximiert = false;
        }
        else lage.Maximiert = WindowState == WindowState.Maximized;
        lage.Raster = rasterAn;
        lage.Animation = animationAn;
        lage.Wellen = wellenAn;
        lage.Links = SpalteLinks.Width.Value;
        lage.Rechts = SpalteRechts.Width.Value;
        lage.Unten = ZeileUnten.Height.Value;
        lage.Bereich = bereich;
        lage.Letzte = letzteDateien.Take(8).ToList();
        File.WriteAllText(IoPath.Combine(DatenOrdner(), "einstellungen.json"), JsonSerializer.Serialize(lage, Json));
    }

    void LadeFortschritt()
    {
        var lokal = IoPath.Combine(DatenOrdner(), "fortschritt.json");
        lernstandOrt = GlobalerLernstand.Ermitteln("NetLab", lokal, lokal);
        var pfad = lernstandOrt.Datei;
        if (!File.Exists(pfad)) return;
        try
        {
            var stand = JsonSerializer.Deserialize<Stand>(File.ReadAllText(pfad), Json);
            if (stand == null) return;
            foreach (var id in stand.Lektionen) geloesteLektionen.Add(id);
            foreach (var id in stand.Erfolge) freigeschalteteErfolge.Add(id);
            pingErfolge = stand.PingErfolge;
            aufgabenErfolge = stand.Aufgaben;
            subnetzErfolge = stand.Subnetze;
        }
        catch
        {
            // Ein beschädigter Lernstand wird nicht überschrieben, bis etwas Neues dazukommt.
        }
    }

    void SpeichereFortschritt()
    {
        if (selbsttest || bildlauf) return;
        var stand = new Stand
        {
            Lektionen = geloesteLektionen.ToList(),
            Erfolge = freigeschalteteErfolge.ToList(),
            PingErfolge = pingErfolge,
            Aufgaben = aufgabenErfolge,
            Subnetze = subnetzErfolge
        };
        try
        {
            GlobalerLernstand.AtomarSchreiben(lernstandOrt!.Datei, JsonSerializer.Serialize(stand, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (lernstandSpeicherfehlerGemeldet) return;
            lernstandSpeicherfehlerGemeldet = true;
            Hinweis("Der Lernstand konnte nicht gespeichert werden. Prüfe, ob der gewählte Ordner erreichbar ist.");
        }
    }

    bool LadeAutosave()
    {
        var pfad = IoPath.Combine(DatenOrdner(), "autosave.netlab");
        if (!File.Exists(pfad)) return false;
        try
        {
            SetzeProjekt(ProjektDatei.Laden(File.ReadAllText(pfad)), null, false);
            Status("Automatische Sicherung geladen. Sie liegt nur auf diesem PC.");
            return true;
        }
        catch
        {
            return false;
        }
    }

    void SchreibeAutosave()
    {
        if (selbsttest || bildlauf) return;
        File.WriteAllText(IoPath.Combine(DatenOrdner(), "autosave.netlab"), ProjektDatei.Speichern(projekt));
    }

    void BeimSchliessen()
    {
        if (selbsttest || bildlauf) return;
        try
        {
            SpeichereEinstellungen();
            SpeichereFortschritt();
            SchreibeAutosave();
        }
        catch (Exception ex)
        {
            NetLabDialog.Show(this, "Die Sicherung konnte nicht geschrieben werden: " + ex.Message, "Sicherung", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    void SetzeProjekt(Projekt neu, string? pfad, bool sichern)
    {
        aktiveAufgabe = null;
        AktiveAufgabePanel.Visibility = Visibility.Collapsed;
        AktiveAufgabeInhalt.Children.Clear();
        historieSperre = true;
        projekt = neu;
        dateiPfad = pfad;
        zustand = new Laufzustand();
        historie.Clear();
        historiePos = -1;
        auswahl.Clear();
        kabelAuswahl = null;
        verbindenVon = null;
        historieSperre = false;
        StoppeWiedergabe(leer: true);
        Merken(false);
        geaendert = false;
        ProjektTitel.Text = projekt.Name;
        ZeichneAlles();
        AktualisiereGeraeteWahl();
        if (sichern) SchreibeAutosave();
    }

    void Merken(bool alsAenderung = true)
    {
        if (historieSperre) return;
        var json = ProjektDatei.Speichern(projekt);
        if (historiePos >= 0 && historie[historiePos] == json) return;
        if (historiePos >= 0 && historiePos < historie.Count - 1)
            historie.RemoveRange(historiePos + 1, historie.Count - historiePos - 1);
        historie.Add(json);
        if (historie.Count > 80)
        {
            historie.RemoveAt(0);
            historiePos = historie.Count - 1;
        }
        else historiePos = historie.Count - 1;
        if (alsAenderung)
        {
            geaendert = true;
            if (!selbsttest && !bildlauf) SchreibeAutosave();
        }
    }

    void Rueckgaengig()
    {
        if (historiePos <= 0) return;
        historiePos--;
        LadeHistorie();
    }

    void Wiederholen()
    {
        if (historiePos >= historie.Count - 1) return;
        historiePos++;
        LadeHistorie();
    }

    void LadeHistorie()
    {
        historieSperre = true;
        projekt = ProjektDatei.Laden(historie[historiePos]);
        zustand.Leeren();
        historieSperre = false;
        StoppeWiedergabe(leer: true);
        ZeichneAlles();
        AktualisiereGeraeteWahl();
        ZeigeEigenschaften();
        Status("Stand wiederhergestellt. ARP-Cache und MAC-Tabellen wurden geleert.");
    }

    void BauePalette()
    {
        Palette.Children.Clear();
        GruppenTitel("Endgeräte");
        PaletteZeile(GeraeteArt.Pc, "PC");
        PaletteZeile(GeraeteArt.Laptop, "Laptop");
        PaletteZeile(GeraeteArt.Server, "Server");
        PaletteZeile(GeraeteArt.Drucker, "Drucker");
        GruppenTitel("Netzwerkgeräte");
        PaletteZeile(GeraeteArt.Switch, "Switch");
        PaletteZeile(GeraeteArt.Router, "Router");
        PaletteZeile(GeraeteArt.Firewall, "Firewall");
        PaletteZeile(GeraeteArt.AccessPoint, "Access Point");
        GruppenTitel("Außenwelt");
        PaletteZeile(GeraeteArt.Internet, "Internet / WAN");
    }

    void GruppenTitel(string text)
    {
        Palette.Children.Add(new TextBlock
        {
            Text = text,
            Foreground = (Brush)FindResource("Gedimmt"),
            FontSize = 11,
            Margin = new Thickness(2, 6, 0, 4)
        });
    }

    void PaletteZeile(GeraeteArt art, string name)
    {
        var zeile = new Border
        {
            Background = (Brush)FindResource("Flaeche"),
            BorderBrush = (Brush)FindResource("Linie"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(0, 0, 0, 4),
            Cursor = Cursors.Hand,
            Tag = art
        };
        var raster = new Grid();
        raster.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
        raster.ColumnDefinitions.Add(new ColumnDefinition());
        var icon = GeraeteIcon(art);
        icon.VerticalAlignment = VerticalAlignment.Center;
        var beschriftung = new TextBlock
        {
            Text = name,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            FontSize = 13
        };
        Grid.SetColumn(beschriftung, 1);
        raster.Children.Add(icon);
        raster.Children.Add(beschriftung);
        zeile.Child = raster;
        zeile.MouseEnter += (_, _) => zeile.Background = (Brush)FindResource("Hover");
        zeile.MouseLeave += (_, _) => zeile.Background = (Brush)FindResource("Flaeche");
        zeile.MouseMove += Palette_MouseMove;
        Palette.Children.Add(zeile);
    }

    void Palette_MouseMove(object sender, MouseEventArgs e)
    {
        if (paletteZieht || e.LeftButton != MouseButtonState.Pressed) return;
        var art = (GeraeteArt)((FrameworkElement)sender).Tag;
        paletteZieht = true;
        try { DragDrop.DoDragDrop((DependencyObject)sender, art.ToString(), DragDropEffects.Copy); }
        finally { paletteZieht = false; }
    }

    void Welt_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.StringFormat) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    void Welt_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.StringFormat) is not string text || !Enum.TryParse<GeraeteArt>(text, out var art)) return;
        var punkt = e.GetPosition(Welt);
        var geraet = projekt.Hinzufuegen(art, Raste(punkt.X), Raste(punkt.Y));
        Merken();
        auswahl.Clear();
        auswahl.Add(geraet.Id);
        ZeichneAlles();
        ZeigeEigenschaften();
        Status(geraet.Name + " liegt auf der Fläche.");
    }

    double Raste(double wert) => rasterAn ? Math.Round(wert / RasterSchritt) * RasterSchritt : wert;

    void ZeichneAlles()
    {
        paketMarke = null;
        Welt.Children.Clear();
        karten.Clear();
        leitungen.Clear();
        foreach (var kabel in projekt.Kabel)
        {
            var linie = new Line { Tag = kabel.Id, IsHitTestVisible = false };
            SetzeLeitung(linie, kabel);
            Welt.Children.Add(linie);
            leitungen.Add((kabel, linie));
        }
        foreach (var geraet in projekt.Geraete)
            Welt.Children.Add(BaueKarte(geraet));
        AktualisiereLeitungen();
        Welt.RasterAktiv = rasterAn;
        Welt.InvalidateVisual();
    }

    FrameworkElement BaueKarte(Geraet geraet)
    {
        var gewaehlt = auswahl.Contains(geraet.Id);
        var symbol = new Canvas
        {
            Width = KartenBreite,
            Height = KartenHoehe,
            Background = Brushes.Transparent,
            Cursor = Cursors.SizeAll,
            ToolTip = geraet.Name + " · " + LampeText(GeraetLampe(geraet))
        };
        var icon = GeraeteIcon(geraet.Art, geraetFarbe: gewaehlt ? (Brush)FindResource("Akzent") : null, faktor: 1.5);
        var mitte = KartenBreite / 2;
        if (gewaehlt || verbindenVon?.Id == geraet.Id)
        {
            var markierung = new Ellipse
            {
                Width = 52,
                Height = 48,
                Stroke = (Brush)FindResource("Akzent"),
                Fill = (Brush)FindResource("Auswahl"),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(markierung, mitte - markierung.Width / 2);
            Canvas.SetTop(markierung, KartenHoehe / 2 - markierung.Height / 2);
            symbol.Children.Add(markierung);
        }
        Canvas.SetLeft(icon, mitte - icon.Width / 2);
        Canvas.SetTop(icon, KartenHoehe / 2 - icon.Height / 2);
        symbol.Children.Add(icon);

        var status = new Ellipse { Width = 7, Height = 7, Fill = LampePinsel(GeraetLampe(geraet)), IsHitTestVisible = false };
        Canvas.SetLeft(status, mitte + 21);
        Canvas.SetTop(status, 15);
        symbol.Children.Add(status);

        var name = new TextBlock
        {
            Text = geraet.Name,
            Width = KartenBreite,
            Foreground = gewaehlt ? (Brush)FindResource("Akzent") : (Brush)FindResource("Text"),
            FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            IsHitTestVisible = false
        };
        Canvas.SetTop(name, 51);
        symbol.Children.Add(name);

        var details = new StackPanel { IsHitTestVisible = false, Margin = new Thickness(0, 0, 0, 2) };
        details.Children.Add(new TextBlock
        {
            Text = Untertitel(geraet),
            Foreground = (Brush)FindResource("Gedimmt"),
            FontSize = 11,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        var leds = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var port in geraet.Schnittstellen)
        {
            leds.Children.Add(new Rectangle
            {
                Width = 6,
                Height = 3,
                Margin = new Thickness(1, 3, 1, 0),
                Fill = LampePinsel(PortLampe(geraet, port))
            });
        }
        details.Children.Add(leds);
        symbol.MouseLeftButtonDown += (_, e) => KarteDown(geraet, e);

        var box = new StackPanel { Width = KartenBreite };
        box.Children.Add(symbol);
        box.Children.Add(details);
        if (gewaehlt || verbindenAktiv)
        {
            var ports = new WrapPanel { Width = KartenBreite, Margin = new Thickness(0, 4, 0, 0) };
            foreach (var port in geraet.Schnittstellen)
            {
                var belegt = projekt.BelegterPort(geraet.Id, port.Name) != null;
                var knopf = new Button
                {
                    Content = port.Name,
                    FontSize = 10,
                    MinHeight = 18,
                    Margin = new Thickness(0, 0, 4, 4),
                    Padding = new Thickness(4, 1, 4, 1),
                    Background = belegt ? (Brush)FindResource("Auswahl") : (Brush)FindResource("Flaeche"),
                    Foreground = (Brush)FindResource("Text"),
                    BorderBrush = (Brush)FindResource("Linie"),
                    Cursor = Cursors.Hand,
                    ToolTip = belegt ? "Belegt" : "Frei"
                };
                var portName = port.Name;
                knopf.PreviewMouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    PortGewaehlt(geraet.Id, portName);
                };
                ports.Children.Add(knopf);
            }
            box.Children.Add(ports);
        }
        Canvas.SetLeft(box, geraet.X);
        Canvas.SetTop(box, geraet.Y);
        karten[geraet.Id] = box;
        return box;
    }

    static string Untertitel(Geraet geraet)
    {
        if (geraet.IstSwitch) return "Layer-2, " + geraet.Schnittstellen.Count + " Ports";
        var adressen = geraet.Schnittstellen.Where(s => s.HatIpv4).Select(s => s.Ipv4).ToList();
        if (adressen.Count == 0) return geraet.IstRouter ? "ohne IPv4" : "keine IPv4";
        if (geraet.IstRouter && adressen.Count > 1) return adressen[0] + " +" + (adressen.Count - 1);
        return adressen[0];
    }

    static (string Kontur, string Linien) SymbolPfade(GeraeteArt art) => art switch
    {
        GeraeteArt.Pc => ("M 2 3 H 26 V 17 H 2 Z", "M 14 17 V 22 M 8 22 H 20"),
        GeraeteArt.Server => ("M 5 1 H 23 V 23 H 5 Z", "M 5 8 H 23 M 5 16 H 23 M 8 5 H 10 M 8 12 H 10 M 8 20 H 10"),
        GeraeteArt.Switch => ("M 1 5 H 27 V 19 H 1 Z", "M 5 10 H 8 V 14 H 5 Z M 11 10 H 14 V 14 H 11 Z M 17 10 H 20 V 14 H 17 Z M 23 10 H 25 V 14 H 23 Z"),
        GeraeteArt.Router => ("M 14 1 A 13 11 0 1 1 14 23 A 13 11 0 1 1 14 1 Z", "M 6 9 H 21 M 17 5 L 21 9 L 17 13 M 22 15 H 7 M 11 11 L 7 15 L 11 19"),
        GeraeteArt.Firewall => ("M 14 1 L 25 5 V 12 C 25 17 20 21 14 23 C 8 21 3 17 3 12 V 5 Z", "M 8 8 H 20 M 8 12 H 20 M 10 16 H 18 M 12 8 V 12 M 16 12 V 16"),
        GeraeteArt.Laptop => ("M 5 3 H 23 V 16 H 5 Z", "M 2 16 H 26 L 24 21 H 4 Z"),
        GeraeteArt.Drucker => ("M 3 8 H 25 V 18 H 3 Z", "M 8 8 V 2 H 20 V 8 M 8 14 H 20 V 22 H 8 Z M 21 11 H 23"),
        GeraeteArt.Internet => ("M 7 21 C 2 21 1 13 7 13 C 7 6 16 5 18 11 C 24 9 27 19 21 21 Z", "M 14 7 V 21 M 7 15 H 22"),
        _ => ("M 8 16 H 20 V 22 H 8 Z", "M 3 7 Q 14 -2 25 7 M 7 10 Q 14 5 21 10 M 11 13 Q 14 11 17 13")
    };

    static FrameworkElement GeraeteIcon(GeraeteArt art, Brush? geraetFarbe = null, double faktor = 1)
    {
        var strich = geraetFarbe ?? Hex("#8FE7EA");
        var (kontur, linien) = SymbolPfade(art);
        var symbol = new Canvas { Width = 28, Height = 24 };
        symbol.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(kontur), Stroke = strich, StrokeThickness = 1.3, Fill = Hex("#101820")
        });
        symbol.Children.Add(new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(linien), Stroke = strich, StrokeThickness = 1.15,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        });
        return new Viewbox { Width = 28 * faktor, Height = 24 * faktor, Child = symbol, IsHitTestVisible = false };
    }

    void KarteDown(Geraet geraet, MouseButtonEventArgs e)
    {
        if (verbindenAktiv) return;
        kabelAuswahl = null;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (!auswahl.Add(geraet.Id)) auswahl.Remove(geraet.Id);
        }
        else if (!auswahl.Contains(geraet.Id))
        {
            auswahl.Clear();
            auswahl.Add(geraet.Id);
        }
        zieheId = geraet.Id;
        zieheStart = e.GetPosition(Welt);
        zieheUrsprung = projekt.Geraete.Where(g => auswahl.Contains(g.Id)).ToDictionary(g => g.Id, g => new Point(g.X, g.Y));
        ZeichneAlles();
        ZeigeEigenschaften();
        Welt.CaptureMouse();
        if (geraet.IstEndgeraet || geraet.IstRouter) WaehleQuelle(geraet.Id);
        e.Handled = true;
    }

    void Bewege(Point punkt)
    {
        var dx = punkt.X - zieheStart.X;
        var dy = punkt.Y - zieheStart.Y;
        foreach (var id in auswahl)
        {
            var geraet = projekt.Finde(id);
            if (geraet == null || !zieheUrsprung.TryGetValue(id, out var ursprung)) continue;
            geraet.X = Math.Max(0, Raste(ursprung.X + dx));
            geraet.Y = Math.Max(0, Raste(ursprung.Y + dy));
            if (karten.TryGetValue(id, out var element))
            {
                Canvas.SetLeft(element, geraet.X);
                Canvas.SetTop(element, geraet.Y);
            }
        }
        AktualisiereLeitungen();
    }

    void BeendeZug()
    {
        if (zieheId == null) return;
        var bewegt = false;
        foreach (var id in auswahl)
        {
            var geraet = projekt.Finde(id);
            if (geraet == null || !zieheUrsprung.TryGetValue(id, out var ursprung)) continue;
            if (Math.Abs(geraet.X - ursprung.X) > 0.5 || Math.Abs(geraet.Y - ursprung.Y) > 0.5) bewegt = true;
        }
        zieheId = null;
        if (bewegt) Merken();
    }

    void AktualisiereLeitungen()
    {
        foreach (var (kabel, linie) in leitungen)
        {
            var a = projekt.Finde(kabel.GeraetA);
            var b = projekt.Finde(kabel.GeraetB);
            if (a == null || b == null) continue;
            linie.X1 = a.X + KartenBreite / 2;
            linie.Y1 = a.Y + KartenHoehe / 2;
            linie.X2 = b.X + KartenBreite / 2;
            linie.Y2 = b.Y + KartenHoehe / 2;
            SetzeLeitung(linie, kabel);
        }
    }

    void SetzeLeitung(Line linie, Kabel kabel)
    {
        var gedimmt = kabel.Zustand is KabelZustand.Deaktiviert || (kabel.Zustand == KabelZustand.Aktiv && !EndpunkteAktiv(kabel));
        linie.Stroke = kabel.Zustand switch
        {
            KabelZustand.Unterbrochen => (Brush)FindResource("Fehler"),
            KabelZustand.Initialisiert => (Brush)FindResource("Warn"),
            KabelZustand.Aktiv when !gedimmt => (Brush)FindResource("Ok"),
            _ => (Brush)FindResource("Gedimmt")
        };
        linie.StrokeThickness = kabel.Id == kabelAuswahl ? 3 : 1.6;
        linie.StrokeStartLineCap = PenLineCap.Flat;
        linie.StrokeEndLineCap = PenLineCap.Flat;
        linie.StrokeDashArray = kabel.Art switch
        {
            KabelArt.Wlan => Muster(ref strichWlan, 1, 1.6),
            KabelArt.Glasfaser => Muster(ref strichFaser, 5, 2),
            KabelArt.Wan => Muster(ref strichWan, 8, 3),
            _ => null
        };
        linie.Opacity = gedimmt || kabel.Zustand == KabelZustand.Deaktiviert ? 0.45 : 1;
    }

    bool EndpunkteAktiv(Kabel kabel)
    {
        var a = projekt.Finde(kabel.GeraetA)?.Port(kabel.PortA);
        var b = projekt.Finde(kabel.GeraetB)?.Port(kabel.PortB);
        return a is { Aktiv: true } && b is { Aktiv: true };
    }

    enum Lampe { Ruhend, Aktiv, Stoerung, Aufbau }

    Lampe PortLampe(Geraet geraet, Schnittstelle port)
    {
        if (!port.Aktiv) return Lampe.Ruhend;
        var kabel = projekt.BelegterPort(geraet.Id, port.Name);
        if (kabel == null) return Lampe.Ruhend;
        return kabel.Zustand switch
        {
            KabelZustand.Aktiv => Lampe.Aktiv,
            KabelZustand.Unterbrochen => Lampe.Stoerung,
            KabelZustand.Initialisiert => Lampe.Aufbau,
            _ => Lampe.Ruhend
        };
    }

    Lampe GeraetLampe(Geraet geraet)
    {
        var lampen = geraet.Schnittstellen.Select(port => PortLampe(geraet, port)).ToList();
        if (lampen.Contains(Lampe.Stoerung)) return Lampe.Stoerung;
        if (lampen.Contains(Lampe.Aktiv)) return Lampe.Aktiv;
        if (lampen.Contains(Lampe.Aufbau)) return Lampe.Aufbau;
        return Lampe.Ruhend;
    }

    Brush LampePinsel(Lampe lampe) => lampe switch
    {
        Lampe.Aktiv => (Brush)FindResource("Ok"),
        Lampe.Stoerung => (Brush)FindResource("Fehler"),
        Lampe.Aufbau => (Brush)FindResource("Warn"),
        _ => (Brush)FindResource("Leise")
    };

    static string LampeText(Lampe lampe) => lampe switch
    {
        Lampe.Aktiv => "Aktive Verbindung",
        Lampe.Stoerung => "Gestörte Verbindung",
        Lampe.Aufbau => "Verbindung wird initialisiert",
        _ => "Keine aktive Verbindung"
    };

    static DoubleCollection Muster(ref DoubleCollection? ziel, double an, double aus)
    {
        if (ziel != null) return ziel;
        ziel = new DoubleCollection { an, aus };
        ziel.Freeze();
        return ziel;
    }

    void Welt_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource != Welt) return;
        kabelAuswahl = null;
        if (verbindenAktiv)
        {
            Status("Verbindungen beginnen an einem Anschluss, nicht auf der freien Fläche.");
            return;
        }
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) auswahl.Clear();
        bandStart = e.GetPosition(Welt);
        band = new Rectangle
        {
            Stroke = (Brush)FindResource("Akzent"),
            StrokeThickness = 1,
            Fill = new SolidColorBrush(Color.FromArgb(30, 0, 217, 223)),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(band, bandStart.X);
        Canvas.SetTop(band, bandStart.Y);
        Welt.Children.Add(band);
        bandAn = true;
        Welt.CaptureMouse();
        ZeigeEigenschaften();
    }

    void Welt_MouseMove(object sender, MouseEventArgs e)
    {
        if (zieheId != null && e.LeftButton == MouseButtonState.Pressed)
        {
            Bewege(e.GetPosition(Welt));
            return;
        }
        if (!bandAn || band == null) return;
        var punkt = e.GetPosition(Welt);
        var x = Math.Min(punkt.X, bandStart.X);
        var y = Math.Min(punkt.Y, bandStart.Y);
        Canvas.SetLeft(band, x);
        Canvas.SetTop(band, y);
        band.Width = Math.Abs(punkt.X - bandStart.X);
        band.Height = Math.Abs(punkt.Y - bandStart.Y);
    }

    void Welt_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (zieheId != null)
        {
            BeendeZug();
            Welt.ReleaseMouseCapture();
            e.Handled = true;
            return;
        }
        if (!bandAn || band == null) return;
        var flaeche = new Rect(Canvas.GetLeft(band), Canvas.GetTop(band), band.Width, band.Height);
        Welt.Children.Remove(band);
        band = null;
        bandAn = false;
        Welt.ReleaseMouseCapture();
        foreach (var geraet in projekt.Geraete)
        {
            var kartenRect = new Rect(geraet.X, geraet.Y, KartenBreite, KartenHoehe);
            if (flaeche.Width < 4 && flaeche.Height < 4) continue;
            if (kartenRect.IntersectsWith(flaeche)) auswahl.Add(geraet.Id);
        }
        var nah = NaechstesKabel(e.GetPosition(Welt));
        if (nah != null && flaeche.Width < 4)
        {
            kabelAuswahl = nah.Id;
            auswahl.Clear();
        }
        ZeichneAlles();
        ZeigeEigenschaften();
    }

    Kabel? NaechstesKabel(Point punkt)
    {
        Kabel? treffer = null;
        var beste = 10.0;
        foreach (var (kabel, linie) in leitungen)
        {
            var abstand = Abstand(punkt, new Point(linie.X1, linie.Y1), new Point(linie.X2, linie.Y2));
            if (abstand < beste)
            {
                beste = abstand;
                treffer = kabel;
            }
        }
        return treffer;
    }

    static double Abstand(Point p, Point a, Point b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var laenge = dx * dx + dy * dy;
        if (laenge < 1) return (p - a).Length;
        var t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / laenge, 0, 1);
        var projektion = new Point(a.X + t * dx, a.Y + t * dy);
        return (p - projektion).Length;
    }

    void Welt_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        zoom = Math.Clamp(zoom + (e.Delta > 0 ? 0.1 : -0.1), 0.5, 1.8);
        Welt.LayoutTransform = new ScaleTransform(zoom, zoom);
        Status("Zoom " + Math.Round(zoom * 100) + " %");
        e.Handled = true;
    }

    void PortGewaehlt(string geraetId, string port)
    {
        verbindenAktiv = true;
        MarkiereWerkzeug();
        if (verbindenVon == null)
        {
            verbindenVon = (geraetId, port);
            var geraet = projekt.Finde(geraetId);
            Status("Erster Anschluss: " + geraet?.Name + " " + port + ". Wähle jetzt den zweiten.");
            return;
        }
        if (verbindenVon.Value.Id == geraetId && verbindenVon.Value.Port.Equals(port, StringComparison.OrdinalIgnoreCase))
        {
            verbindenVon = null;
            Status("Auswahl des Anschlusses aufgehoben.");
            return;
        }
        var fehler = projekt.Verbinden(verbindenVon.Value.Id, verbindenVon.Value.Port, geraetId, port);
        var von = projekt.Finde(verbindenVon.Value.Id);
        var nach = projekt.Finde(geraetId);
        verbindenVon = null;
        if (fehler != null)
        {
            Status(fehler);
            Hinweis(fehler);
            return;
        }
        Merken();
        ZeichneAlles();
        Status(von?.Name + " " + port + " ist verbunden mit " + nach?.Name + ".");
        SimulationVeraltet("Die Verbindung ist neu. Der letzte Ping gilt nicht mehr.");
    }

    void ZeigeEigenschaften()
    {
        EigenschaftHost.Children.Clear();
        if (kabelAuswahl != null)
        {
            var kabel = projekt.Kabel.FirstOrDefault(k => k.Id == kabelAuswahl);
            if (kabel == null) return;
            EigenschaftTitel.Text = "Verbindung";
            var a = projekt.Finde(kabel.GeraetA);
            var b = projekt.Finde(kabel.GeraetB);
            EigenschaftHost.Children.Add(Info(a?.Name + " " + kabel.PortA));
            EigenschaftHost.Children.Add(Info("→ " + b?.Name + " " + kabel.PortB));
            EigenschaftHost.Children.Add(Beschriftung("Zustand"));
            var wahl = new ComboBox { Margin = new Thickness(0, 2, 0, 8) };
            ComboBoxItem? gewaehlt = null;
            foreach (var zustandKabel in new[] { KabelZustand.Aktiv, KabelZustand.Initialisiert, KabelZustand.Unterbrochen, KabelZustand.Deaktiviert })
            {
                var eintrag = new ComboBoxItem { Content = ZustandText(zustandKabel), Tag = zustandKabel };
                wahl.Items.Add(eintrag);
                if (zustandKabel == kabel.Zustand) gewaehlt = eintrag;
            }
            wahl.SelectedItem = gewaehlt;
            wahl.SelectionChanged += (_, _) =>
            {
                if (wahl.SelectedItem is ComboBoxItem item && item.Tag is KabelZustand neu && neu != kabel.Zustand)
                {
                    kabel.Zustand = neu;
                    Merken();
                    AktualisiereLeitungen();
                    SimulationVeraltet("Der Verbindungszustand hat sich geändert.");
                }
            };
            EigenschaftHost.Children.Add(wahl);
            EigenschaftHost.Children.Add(Beschriftung("Leitung"));
            var artWahl = new ComboBox { Margin = new Thickness(0, 2, 0, 8) };
            ComboBoxItem? artGewaehlt = null;
            foreach (var art in new[] { KabelArt.Ethernet, KabelArt.Glasfaser, KabelArt.Wan, KabelArt.Wlan })
            {
                var eintrag = new ComboBoxItem { Content = art.ToString(), Tag = art };
                artWahl.Items.Add(eintrag);
                if (art == kabel.Art) artGewaehlt = eintrag;
            }
            artWahl.SelectedItem = artGewaehlt;
            artWahl.SelectionChanged += (_, _) =>
            {
                if (artWahl.SelectedItem is not ComboBoxItem item || item.Tag is not KabelArt neu || neu == kabel.Art) return;
                var pa = projekt.Finde(kabel.GeraetA)?.Port(kabel.PortA);
                var pb = projekt.Finde(kabel.GeraetB)?.Port(kabel.PortB);
                var funk = (pa?.IstFunk ?? false) || (pb?.IstFunk ?? false);
                if (neu == KabelArt.Wlan && !funk)
                {
                    Status("Ein WLAN-Kabel braucht einen WLAN-Anschluss am Access Point.");
                    artWahl.SelectedItem = artGewaehlt;
                    return;
                }
                if (neu != KabelArt.Wlan && funk)
                {
                    Status("Ein Funkanschluss bleibt ein WLAN-Kabel.");
                    artWahl.SelectedItem = artGewaehlt;
                    return;
                }
                kabel.Art = neu;
                Merken();
                Status(neu is KabelArt.Glasfaser or KabelArt.Wan
                    ? "Glasfaser und WAN werden wie Ethernet weitergeleitet. Dämpfung und Provider werden nicht simuliert."
                    : "Leitungsart geändert.");
            };
            EigenschaftHost.Children.Add(artWahl);
            EigenschaftHost.Children.Add(Info("Grün aktiv, Gelb initialisiert, Rot unterbrochen, Grau deaktiviert."));
            return;
        }
        if (auswahl.Count != 1)
        {
            EigenschaftTitel.Text = auswahl.Count == 0 ? "Gerätekonfiguration" : auswahl.Count + " Geräte";
            EigenschaftHost.Children.Add(Info(auswahl.Count == 0
                ? "Wähle ein Gerät oder eine Verbindung."
                : "Mehrfachauswahl. Entf löscht die markierten Geräte. Die Eigenschaften gelten je Gerät."));
            return;
        }
        var geraet = projekt.Finde(auswahl.First());
        if (geraet == null) return;
        EigenschaftTitel.Text = geraet.Name;
        EigenschaftHost.Children.Add(Beschriftung("Name"));
        var name = new TextBox { Text = geraet.Name, Margin = new Thickness(0, 2, 0, 8) };
        name.LostFocus += (_, _) =>
        {
            var text = name.Text.Trim();
            if (text.Length == 0 || text == geraet.Name) return;
            geraet.Name = text;
            Merken();
            ZeichneAlles();
            AktualisiereGeraeteWahl();
            EigenschaftTitel.Text = geraet.Name;
        };
        EigenschaftHost.Children.Add(name);
        if (geraet.IstEndgeraet) HostFelder(geraet);
        else if (geraet.IstSwitch) SwitchFelder(geraet);
        else RouterFelder(geraet);
    }

    void HostFelder(Geraet geraet)
    {
        var port = geraet.Schnittstellen[0];
        EigenschaftHost.Children.Add(Info("MAC " + port.Mac));
        var aktiv = new CheckBox { Content = port.Name + " aktiv", IsChecked = port.Aktiv };
        aktiv.Checked += (_, _) => SchnittstelleAktiv(port, true);
        aktiv.Unchecked += (_, _) => SchnittstelleAktiv(port, false);
        EigenschaftHost.Children.Add(aktiv);
        EigenschaftHost.Children.Add(Beschriftung("Adressmodus"));
        var modus = new ComboBox { Margin = new Thickness(0, 2, 0, 4) };
        modus.Items.Add(new ComboBoxItem { Content = "Statisch", Tag = AdressModus.Statisch });
        modus.Items.Add(new ComboBoxItem { Content = "DHCP", Tag = AdressModus.Dhcp });
        modus.SelectedIndex = port.Modus == AdressModus.Dhcp ? 1 : 0;
        modus.SelectionChanged += (_, _) =>
        {
            if (modus.SelectedItem is not ComboBoxItem item || item.Tag is not AdressModus neu || neu == port.Modus) return;
            port.Modus = neu;
            if (neu == AdressModus.Dhcp) port.Ipv4 = "";
            Merken();
            zustand.Leeren();
            SimulationVeraltet("Der Adressmodus hat sich geändert.");
            ZeigeEigenschaften();
        };
        EigenschaftHost.Children.Add(modus);
        EigenschaftHost.Children.Add(Info(port.Modus == AdressModus.Dhcp
            ? "ipconfig /renew oder die Schaltfläche fragt einen DHCP-Server im selben VLAN. Ohne Angebot bleibt das Feld leer."
            : "Die Adresse gilt, sobald das Feld verlassen wird."));
        if (port.Modus == AdressModus.Dhcp)
        {
            var anfragen = new Button { Content = "Adresse anfragen", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8) };
            anfragen.Click += (_, _) =>
            {
                var antwort = Terminal.Ausfuehren(projekt, zustand, geraet.Id, "ipconfig /renew");
                Merken();
                ZeichneAlles();
                Status(antwort.Text.Replace('\n', ' '));
                ZeigeEigenschaften();
            };
            EigenschaftHost.Children.Add(anfragen);
            if (port.HatIpv4) EigenschaftHost.Children.Add(Info("Aktuelle Adresse " + port.Ipv4 + "/" + port.Praefix));
        }
        if (port.Modus == AdressModus.Statisch)
        {
            Adressfelder(port, mitGateway: true);
            if (port.HatIpv4 && Ipv4.Versuchen(port.Ipv4, out var ip))
            {
                var netz = Ipv4.Netz(ip, port.Praefix).Text;
                var broadcast = Ipv4.Broadcast(ip, port.Praefix);
                EigenschaftHost.Children.Add(Info("Berechnetes Netz " + netz + "/" + port.Praefix
                    + (broadcast == null ? ". Kein Broadcast bei /" + port.Praefix + "." : ". Broadcast " + broadcast.Value.Text + ".")));
            }
        }
        Ipv6Felder(port);
        if (geraet.Art is GeraeteArt.Server or GeraeteArt.Drucker or GeraeteArt.Internet) ServerDienste(geraet);
    }

    void Ipv6Felder(Schnittstelle port)
    {
        EigenschaftHost.Children.Add(Beschriftung("IPv6, statisch"));
        var ip = Feld(port.Ipv6);
        ip.LostFocus += (_, _) =>
        {
            var text = ip.Text.Trim();
            if (text.Length == 0)
            {
                if (port.Ipv6.Length == 0) return;
                port.Ipv6 = "";
                AdresseNeu();
                return;
            }
            if (!Ipv6.Versuchen(text, out var adresse))
            {
                Status("Keine gültige IPv6-Adresse. SLAAC und DHCPv6 vergeben hier keine.");
                ip.Text = port.Ipv6;
                return;
            }
            if (port.Ipv6 == adresse.Text) return;
            port.Ipv6 = adresse.Text;
            AdresseNeu();
        };
        EigenschaftHost.Children.Add(ip);
        var gateway = Feld(port.Gateway6);
        gateway.LostFocus += (_, _) =>
        {
            var text = gateway.Text.Trim();
            if (text.Length == 0) { port.Gateway6 = ""; AdresseNeu(); return; }
            if (!Ipv6.Versuchen(text, out var adresse)) { Status("Gateway6 ist keine IPv6-Adresse."); gateway.Text = port.Gateway6; return; }
            port.Gateway6 = adresse.Text;
            AdresseNeu();
        };
        EigenschaftHost.Children.Add(Beschriftung("Gateway6"));
        EigenschaftHost.Children.Add(gateway);
        EigenschaftHost.Children.Add(Info("Präfix " + port.Ipv6Praefix + ". SLAAC und DHCPv6 sind nicht simuliert. ping6 nutzt die Adresse."));
    }

    void ServerDienste(Geraet geraet)
    {
        EigenschaftHost.Children.Add(Beschriftung("Dienste"));
        DienstSchalter("HTTP 80, nur Handshake", geraet.Http, wert => geraet.Http = wert);
        DienstSchalter("HTTPS 443, ohne TLS-Inhalt", geraet.Https, wert => geraet.Https = wert);
        DienstSchalter("FTP 21, ohne Datei", geraet.Ftp, wert => geraet.Ftp = wert);
        EigenschaftHost.Children.Add(Beschriftung("DNS-Einträge"));
        if (geraet.DnsEintraege.Count == 0) EigenschaftHost.Children.Add(Info("Kein Name. nslookup erfindet keinen."));
        foreach (var eintrag in geraet.DnsEintraege.ToList())
        {
            var zeile = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            zeile.Children.Add(new TextBlock { Text = eintrag.Name + " → " + eintrag.Adresse, VerticalAlignment = VerticalAlignment.Center });
            var weg = new Button { Content = "Entfernen", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(weg, Dock.Right);
            var fest = eintrag;
            weg.Click += (_, _) => { geraet.DnsEintraege.Remove(fest); Merken(); ZeigeEigenschaften(); };
            zeile.Children.Add(weg);
            EigenschaftHost.Children.Add(zeile);
        }
        var name = Feld("");
        var adresse = Feld("");
        var hinzu = new Button { Content = "DNS-Eintrag", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left };
        hinzu.Click += (_, _) =>
        {
            if (name.Text.Trim().Length == 0 || !Ipv4.Versuchen(adresse.Text, out var ip))
            {
                Status("Der Eintrag braucht einen Namen und eine IPv4-Adresse.");
                return;
            }
            geraet.DnsEintraege.Add(new DnsEintrag { Name = name.Text.Trim(), Adresse = ip.Text });
            Merken();
            ZeigeEigenschaften();
        };
        EigenschaftHost.Children.Add(name);
        EigenschaftHost.Children.Add(adresse);
        EigenschaftHost.Children.Add(hinzu);
        EigenschaftHost.Children.Add(Beschriftung("DHCP-Pool"));
        var start = Feld(geraet.Dhcp?.Start ?? "");
        var ende = Feld(geraet.Dhcp?.Ende ?? "");
        var gw = Feld(geraet.Dhcp?.Gateway ?? "");
        var dns = Feld(geraet.Dhcp?.Dns ?? "");
        var vlan = Feld((geraet.Dhcp?.Vlan ?? 1).ToString());
        var pool = new Button { Content = "Pool übernehmen", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left };
        pool.Click += (_, _) =>
        {
            if (!Ipv4.Versuchen(start.Text, out var von) || !Ipv4.Versuchen(ende.Text, out var bis) || !int.TryParse(vlan.Text.Trim(), out var id) || id < 1 || id > 4094)
            {
                Status("Der Pool braucht Start, Ende und eine VLAN-ID von 1 bis 4094.");
                return;
            }
            geraet.Dhcp = new DhcpPool
            {
                Netz = Ipv4.Netz(von, 24).Text,
                Praefix = 24,
                Start = von.Text,
                Ende = bis.Text,
                Gateway = Ipv4.Versuchen(gw.Text, out var gateway) ? gateway.Text : "",
                Dns = Ipv4.Versuchen(dns.Text, out var server) ? server.Text : "",
                Vlan = id
            };
            Merken();
            Status("DHCP-Pool " + von.Text + " bis " + bis.Text + " in VLAN " + id + ".");
        };
        EigenschaftHost.Children.Add(start);
        EigenschaftHost.Children.Add(ende);
        EigenschaftHost.Children.Add(gw);
        EigenschaftHost.Children.Add(dns);
        EigenschaftHost.Children.Add(vlan);
        EigenschaftHost.Children.Add(pool);
        EigenschaftHost.Children.Add(Info("Der Server antwortet nur im VLAN des Pools und nur im eigenen IPv4-Netz. Ein Relay gibt es nicht."));
    }

    void DienstSchalter(string text, bool an, Action<bool> setzen)
    {
        var kasten = new CheckBox { Content = text, IsChecked = an, Margin = new Thickness(0, 2, 0, 0) };
        kasten.Checked += (_, _) => { setzen(true); Merken(); };
        kasten.Unchecked += (_, _) => { setzen(false); Merken(); };
        EigenschaftHost.Children.Add(kasten);
    }

    void SwitchFelder(Geraet geraet)
    {
        EigenschaftHost.Children.Add(Info(geraet.Art == GeraeteArt.AccessPoint
            ? "Der Access Point schaltet auf Schicht 2. Ein WLAN-Port verbindet genau ein Gerät. Verschlüsselung und das Funkfeld werden nicht simuliert."
            : "Der Switch bewertet Ethernet-Rahmen und das VLAN. IP-Adressen an seinen Ports hätten keine Wirkung und fehlen deshalb. Spanning Tree ist nicht simuliert."));
        foreach (var port in geraet.Schnittstellen)
        {
            var kabel = projekt.BelegterPort(geraet.Id, port.Name);
            var gegen = kabel == null ? "frei" : Gegenstelle(kabel, geraet.Id);
            var aktiv = new CheckBox { Content = port.Name + " · " + (port.Aktiv ? "aktiv" : "aus") + " · " + gegen, IsChecked = port.Aktiv, Margin = new Thickness(0, 2, 0, 0) };
            var ziel = port;
            aktiv.Checked += (_, _) => SchnittstelleAktiv(ziel, true);
            aktiv.Unchecked += (_, _) => SchnittstelleAktiv(ziel, false);
            EigenschaftHost.Children.Add(aktiv);
            if (!port.IstFunk) VlanZeile(ziel);
        }
        EigenschaftHost.Children.Add(Beschriftung("MAC-Tabelle"));
        if (!zustand.MacTabellen.TryGetValue(geraet.Id, out var tabelle) || tabelle.Count == 0)
            EigenschaftHost.Children.Add(Info("Noch leer. Sie entsteht, wenn ein Rahmen den Switch durchläuft, und steht nicht in der Projektdatei."));
        else
            foreach (var eintrag in tabelle.OrderBy(e => e.Value))
            {
                var teile = eintrag.Key.Split('|');
                var text = teile.Length == 2 ? "VLAN " + teile[0] + "  " + teile[1] + " an " + eintrag.Value : eintrag.Key + " an " + eintrag.Value;
                EigenschaftHost.Children.Add(Info(text));
            }
    }

    void RouterFelder(Geraet geraet)
    {
        EigenschaftHost.Children.Add(Info("Verbundene Routen entstehen aus den Interface-Adressen."));
        foreach (var port in geraet.Schnittstellen.Where(s => s.Aktiv && s.HatIpv4 && Ipv4.Versuchen(s.Ipv4, out _)))
        {
            var ip = Ipv4.Parse(port.Ipv4);
            EigenschaftHost.Children.Add(Info(Ipv4.Netz(ip, port.Praefix).Text + "/" + port.Praefix + " direkt über " + port.Name));
        }
        foreach (var port in geraet.Schnittstellen)
        {
            EigenschaftHost.Children.Add(Beschriftung(port.Name + " · MAC " + port.Mac));
            var aktiv = new CheckBox { Content = "Aktiv", IsChecked = port.Aktiv };
            var ziel = port;
            aktiv.Checked += (_, _) => SchnittstelleAktiv(ziel, true);
            aktiv.Unchecked += (_, _) => SchnittstelleAktiv(ziel, false);
            EigenschaftHost.Children.Add(aktiv);
            Adressfelder(port, mitGateway: false);
            Ipv6Felder(port);
        }
        EigenschaftHost.Children.Add(Beschriftung("Statische Routen"));
        if (geraet.Routen.Count == 0)
            EigenschaftHost.Children.Add(Info("Keine statische Route. Die Standardroute wäre 0.0.0.0/0."));
        foreach (var route in geraet.Routen.ToList())
        {
            var zeile = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            zeile.Children.Add(new TextBlock { Text = route.Netz + "/" + route.Praefix + " → " + route.NaechsterHop, VerticalAlignment = VerticalAlignment.Center });
            var weg = new Button { Content = "Entfernen", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(weg, Dock.Right);
            var routeFest = route;
            weg.Click += (_, _) =>
            {
                geraet.Routen.Remove(routeFest);
                Merken();
                SimulationVeraltet("Eine Route wurde entfernt.");
                ZeigeEigenschaften();
            };
            zeile.Children.Add(weg);
            EigenschaftHost.Children.Add(zeile);
        }
        var netz = Feld("");
        var praefix = Feld("24");
        var hop = Feld("");
        EigenschaftHost.Children.Add(Beschriftung("Neue Route: Netz, Präfix, nächster Hop"));
        EigenschaftHost.Children.Add(netz);
        EigenschaftHost.Children.Add(praefix);
        EigenschaftHost.Children.Add(hop);
        var hinzu = new Button { Content = "Route hinzufügen", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left };
        hinzu.Click += (_, _) =>
        {
            if (!Ipv4.Versuchen(netz.Text, out var netzIp) || !int.TryParse(praefix.Text.Trim(), out var p) || !Ipv4.IstGueltigesPraefix(p) || !Ipv4.Versuchen(hop.Text, out _))
            {
                Status("Die Route braucht eine IPv4-Adresse, ein Präfix von 0 bis 32 und einen nächsten Hop.");
                return;
            }
            geraet.Routen.Add(new Route { Netz = Ipv4.Netz(netzIp, p).Text, Praefix = p, NaechsterHop = hop.Text.Trim() });
            Merken();
            SimulationVeraltet("Eine statische Route wurde ergänzt.");
            ZeigeEigenschaften();
        };
        EigenschaftHost.Children.Add(hinzu);
        EigenschaftHost.Children.Add(Info(geraet.Art == GeraeteArt.Firewall
            ? "Ohne passende Erlauben-Regel wird verworfen. Eine erlaubte Anfrage darf die Antwort zurück. Das ist keine vollständige Stateful Inspection."
            : "Ohne Regeln leitet der Router weiter. Der nächste Hop muss direkt an einem Interface erreichbar sein."));
        var nat = new CheckBox { Content = "NAT auf der äußeren Schnittstelle", IsChecked = geraet.NatAktiv, Margin = new Thickness(0, 8, 0, 0) };
        nat.Checked += (_, _) => { geraet.NatAktiv = true; Merken(); };
        nat.Unchecked += (_, _) => { geraet.NatAktiv = false; Merken(); };
        EigenschaftHost.Children.Add(nat);
        var aussen = Feld(geraet.NatAussen);
        aussen.LostFocus += (_, _) => { geraet.NatAussen = aussen.Text.Trim(); Merken(); };
        EigenschaftHost.Children.Add(Beschriftung("Äußere Schnittstelle, zum Beispiel Gi0/1"));
        EigenschaftHost.Children.Add(aussen);
        EigenschaftHost.Children.Add(Beschriftung("Regeln, erste passende gewinnt"));
        if (geraet.Filter.Count == 0) EigenschaftHost.Children.Add(Info(geraet.Art == GeraeteArt.Firewall ? "Noch keine Regel. Alles wird verworfen." : "Noch keine Regel. Alles wird geleitet."));
        foreach (var regel in geraet.Filter.ToList())
        {
            var zeile = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            zeile.Children.Add(new TextBlock
            {
                Text = regel.Aktion + " " + regel.Transport + (regel.ZielPort == 0 ? "" : " Zielport " + regel.ZielPort),
                VerticalAlignment = VerticalAlignment.Center
            });
            var weg = new Button { Content = "Entfernen", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(weg, Dock.Right);
            var fest = regel;
            weg.Click += (_, _) => { geraet.Filter.Remove(fest); Merken(); ZeigeEigenschaften(); };
            zeile.Children.Add(weg);
            EigenschaftHost.Children.Add(zeile);
        }
        var aktion = new ComboBox { Margin = new Thickness(0, 2, 0, 4) };
        aktion.Items.Add(new ComboBoxItem { Content = "Erlauben", Tag = FilterAktion.Erlauben });
        aktion.Items.Add(new ComboBoxItem { Content = "Verbieten", Tag = FilterAktion.Verbieten });
        aktion.SelectedIndex = 0;
        var transport = new ComboBox { Margin = new Thickness(0, 2, 0, 4) };
        transport.Items.Add(new ComboBoxItem { Content = "ICMP", Tag = TransportArt.Icmp });
        transport.Items.Add(new ComboBoxItem { Content = "TCP", Tag = TransportArt.Tcp });
        transport.Items.Add(new ComboBoxItem { Content = "UDP", Tag = TransportArt.Udp });
        transport.Items.Add(new ComboBoxItem { Content = "Beliebig", Tag = TransportArt.Beliebig });
        transport.SelectedIndex = 0;
        var zielPort = Feld("0");
        var regelHinzu = new Button { Content = "Regel hinzufügen", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left };
        regelHinzu.Click += (_, _) =>
        {
            if (aktion.SelectedItem is not ComboBoxItem aktionItem || aktionItem.Tag is not FilterAktion tun) return;
            if (transport.SelectedItem is not ComboBoxItem transportItem || transportItem.Tag is not TransportArt art) return;
            if (!int.TryParse(zielPort.Text.Trim(), out var portNummer) || portNummer < 0 || portNummer > 65535)
            {
                Status("Der Zielport ist 0 für jeden Port oder eine Zahl bis 65535.");
                return;
            }
            geraet.Filter.Add(new FilterRegel { Aktion = tun, Transport = art, ZielPort = portNummer });
            Merken();
            ZeigeEigenschaften();
        };
        EigenschaftHost.Children.Add(aktion);
        EigenschaftHost.Children.Add(transport);
        EigenschaftHost.Children.Add(Beschriftung("Zielport, 0 bedeutet jeder Port"));
        EigenschaftHost.Children.Add(zielPort);
        EigenschaftHost.Children.Add(regelHinzu);
    }

    void VlanZeile(Schnittstelle port)
    {
        var zeile = new DockPanel { Margin = new Thickness(12, 0, 0, 4) };
        var modus = new ComboBox { Width = 90, Margin = new Thickness(0, 0, 6, 0) };
        modus.Items.Add(new ComboBoxItem { Content = "Access", Tag = PortModus.Access });
        modus.Items.Add(new ComboBoxItem { Content = "Trunk", Tag = PortModus.Trunk });
        modus.SelectedIndex = port.VlanModus == PortModus.Trunk ? 1 : 0;
        var nummer = new TextBox { Text = port.Vlan.ToString(), Width = 48 };
        modus.SelectionChanged += (_, _) =>
        {
            if (modus.SelectedItem is ComboBoxItem item && item.Tag is PortModus neu && neu != port.VlanModus)
            {
                port.VlanModus = neu;
                Merken();
                zustand.Leeren();
            }
        };
        nummer.LostFocus += (_, _) =>
        {
            if (!int.TryParse(nummer.Text.Trim(), out var id) || id < 1 || id > 4094)
            {
                Status("Die VLAN-ID liegt zwischen 1 und 4094.");
                nummer.Text = port.Vlan.ToString();
                return;
            }
            if (id == port.Vlan) return;
            port.Vlan = id;
            Merken();
            zustand.Leeren();
        };
        zeile.Children.Add(modus);
        zeile.Children.Add(nummer);
        EigenschaftHost.Children.Add(zeile);
    }

    void Adressfelder(Schnittstelle port, bool mitGateway)
    {
        EigenschaftHost.Children.Add(Beschriftung("IPv4"));
        var ip = Feld(port.Ipv4);
        ip.LostFocus += (_, _) =>
        {
            var text = ip.Text.Trim();
            if (text.Length == 0)
            {
                if (port.Ipv4.Length == 0) return;
                port.Ipv4 = "";
                AdresseNeu();
                return;
            }
            if (!Ipv4.Versuchen(text, out var adresse))
            {
                Status("Keine gültige IPv4-Adresse. Führende Nullen sind ungültig.");
                ip.Text = port.Ipv4;
                return;
            }
            if (port.Ipv4 == adresse.Text) return;
            port.Ipv4 = adresse.Text;
            AdresseNeu();
        };
        EigenschaftHost.Children.Add(ip);
        EigenschaftHost.Children.Add(Beschriftung("Subnetzmaske"));
        var maske = Feld(Ipv4.MaskenText(port.Praefix));
        EigenschaftHost.Children.Add(Beschriftung("Präfix"));
        var praefix = Feld(port.Praefix.ToString());
        maske.LostFocus += (_, _) =>
        {
            if (!PraefixAusMaske(maske.Text.Trim(), out var p))
            {
                Status("Die Maske muss aus geschlossenen Eins-Bits bestehen.");
                maske.Text = Ipv4.MaskenText(port.Praefix);
                return;
            }
            if (p == port.Praefix) return;
            port.Praefix = p;
            praefix.Text = p.ToString();
            AdresseNeu();
        };
        praefix.LostFocus += (_, _) =>
        {
            if (!int.TryParse(praefix.Text.Trim(), out var p) || !Ipv4.IstGueltigesPraefix(p))
            {
                Status("Das Präfix liegt zwischen 0 und 32.");
                praefix.Text = port.Praefix.ToString();
                return;
            }
            if (p == port.Praefix) return;
            port.Praefix = p;
            maske.Text = Ipv4.MaskenText(p);
            AdresseNeu();
        };
        EigenschaftHost.Children.Add(maske);
        EigenschaftHost.Children.Add(praefix);
        if (!mitGateway) return;
        EigenschaftHost.Children.Add(Beschriftung("Standardgateway"));
        var gateway = Feld(port.Gateway);
        gateway.LostFocus += (_, _) =>
        {
            var text = gateway.Text.Trim();
            if (text.Length == 0)
            {
                if (port.Gateway.Length == 0) return;
                port.Gateway = "";
                AdresseNeu();
                return;
            }
            if (!Ipv4.Versuchen(text, out var ziel))
            {
                Status("Das Gateway ist keine gültige IPv4-Adresse.");
                gateway.Text = port.Gateway;
                return;
            }
            if (port.Gateway == ziel.Text) return;
            port.Gateway = ziel.Text;
            AdresseNeu();
        };
        EigenschaftHost.Children.Add(gateway);
    }

    void AdresseNeu()
    {
        Merken();
        zustand.Leeren();
        ZeichneAlles();
        SimulationVeraltet("Die Adressierung hat sich geändert. Der ARP-Cache ist leer.");
        Dispatcher.BeginInvoke(ZeigeEigenschaften);
    }

    void SchnittstelleAktiv(Schnittstelle port, bool aktiv)
    {
        if (port.Aktiv == aktiv) return;
        port.Aktiv = aktiv;
        Merken();
        zustand.Leeren();
        SimulationVeraltet(port.Name + (aktiv ? " ist wieder aktiv." : " ist deaktiviert."));
        ZeigeEigenschaften();
    }

    string Gegenstelle(Kabel kabel, string geraetId)
    {
        var (anderes, port) = kabel.AndereSeite(geraetId);
        return (projekt.Finde(anderes)?.Name ?? anderes) + " " + port;
    }

    static string ZustandText(KabelZustand wert) => wert switch
    {
        KabelZustand.Aktiv => "Aktiv",
        KabelZustand.Initialisiert => "Wird initialisiert",
        KabelZustand.Unterbrochen => "Unterbrochen",
        _ => "Deaktiviert"
    };

    static bool PraefixAusMaske(string text, out int praefix)
    {
        praefix = 0;
        if (!Ipv4.Versuchen(text, out var maske)) return false;
        var nullen = false;
        var anzahl = 0;
        for (var i = 31; i >= 0; i--)
        {
            var bit = (maske.Wert >> i) & 1;
            if (bit == 1)
            {
                if (nullen) return false;
                anzahl++;
            }
            else nullen = true;
        }
        praefix = anzahl;
        return true;
    }

    void AktualisiereGeraeteWahl()
    {
        var terminal = (TerminalGeraet.SelectedItem as ComboBoxItem)?.Tag as string;
        var ping = (PingQuelle.SelectedItem as ComboBoxItem)?.Tag as string;
        TerminalGeraet.Items.Clear();
        PingQuelle.Items.Clear();
        foreach (var geraet in projekt.Geraete)
        {
            TerminalGeraet.Items.Add(new ComboBoxItem { Content = geraet.Name, Tag = geraet.Id });
            if (geraet.IstEndgeraet || geraet.IstRouter)
                PingQuelle.Items.Add(new ComboBoxItem { Content = geraet.Name, Tag = geraet.Id });
        }
        Waehle(TerminalGeraet, terminal);
        Waehle(PingQuelle, ping);
        if (PingQuelle.SelectedIndex < 0 && PingQuelle.Items.Count > 0) PingQuelle.SelectedIndex = 0;
        if (TerminalGeraet.SelectedIndex < 0 && TerminalGeraet.Items.Count > 0) TerminalGeraet.SelectedIndex = 0;
        AktualisiereSimulation();
    }

    static void Waehle(ComboBox box, string? id)
    {
        if (id == null) return;
        foreach (ComboBoxItem eintrag in box.Items)
        {
            if ((string)eintrag.Tag == id)
            {
                box.SelectedItem = eintrag;
                return;
            }
        }
    }

    void WaehleQuelle(string id)
    {
        Waehle(PingQuelle, id);
        Waehle(TerminalGeraet, id);
    }

    void Start_Click(object sender, RoutedEventArgs e)
    {
        if (pause && letzteSchritte.Count > 0)
        {
            spielt = true;
            pause = false;
            spielTimer.Interval = SpielIntervall();
            spielTimer.Start();
            SimZustand.Text = "Wiedergabe";
            AktualisiereSimulation();
            return;
        }
        StarteBerechnung(animationAn);
    }

    void StarteBerechnung(bool abspielen)
    {
        if (!BerechnePing()) return;
        if (!abspielen || letzteSchritte.Count == 0)
        {
            ZeigeAlleSchritte();
            return;
        }
        spielIndex = 0;
        spielt = true;
        pause = false;
        spielTimer.Interval = SpielIntervall();
        spielTimer.Start();
        SimZustand.Text = "Wiedergabe";
        AktualisiereSimulation();
    }

    bool BerechnePing()
    {
        if (PingQuelle.SelectedItem is not ComboBoxItem quelle) return false;
        var ziel = ZielBox.Text.Trim();
        if (!Ipv4.Versuchen(ziel, out _))
        {
            Status("Das Ziel ist keine gültige IPv4-Adresse.");
            return false;
        }
        letzterPing = Simulator.Ping(projekt, zustand, (string)quelle.Tag, ziel);
        letzteSchritte = letzterPing.Schritte;
        FuellenSpur(letzteSchritte);
        ZeigePingErgebnis(letzterPing);
        if (letzterPing.Erfolgreich)
        {
            pingErfolge++;
            SchalteErfolg("erster-ping", "Erster erfolgreicher Ping");
            if (letzterPing.Schritte.Any(s => projekt.Finde(s.GeraetId)?.IstRouter == true))
                SchalteErfolg("ping-router", "Erster Ping über einen Router");
            SpeichereFortschritt();
        }
        ZeigeEigenschaften();
        return true;
    }

    void ZeigeAlleSchritte()
    {
        spielt = false;
        pause = false;
        spielTimer.Stop();
        var index = -1;
        for (var i = SpurListe.Items.Count - 1; i >= 0; i--)
        {
            if (SpurListe.Items[i] is ListBoxItem eintrag && eintrag.Tag is Schritt schritt && !schritt.Verworfen)
            {
                index = i;
                break;
            }
        }
        if (index < 0 && SpurListe.Items.Count > 0) index = SpurListe.Items.Count - 1;
        if (index >= 0) SpurListe.SelectedIndex = index;
        SimZustand.Text = "Bereit";
        AktualisiereSimulation();
    }

    void SpielTick()
    {
        if (!spielt) return;
        if (spielIndex >= letzteSchritte.Count)
        {
            StoppeWiedergabe(leer: false);
            ZeigeAlleSchritte();
            return;
        }
        ZeigeLaufendenSchritt(letzteSchritte[spielIndex]);
        spielIndex++;
    }

    void ZeigeLaufendenSchritt(Schritt schritt)
    {
        var index = schritt.Reihenfolge - 1;
        if (index >= 0 && index < SpurListe.Items.Count)
        {
            SpurListe.SelectedIndex = index;
            SpurListe.ScrollIntoView(SpurListe.SelectedItem);
        }
        ZeigeSchrittDetail(schritt);
        if (animationAn) AnimierPunkt(schritt);
        if (schritt.Verworfen && !string.IsNullOrEmpty(schritt.Grund))
            Status("Verworfen an " + schritt.GeraetName + ": " + schritt.Grund);
    }

    void AnimierPunkt(Schritt schritt)
    {
        if (schritt.VonGeraetId == null || schritt.NachGeraetId == null)
        {
            if (paketMarke != null) paketMarke.Visibility = Visibility.Collapsed;
            return;
        }
        var von = projekt.Finde(schritt.VonGeraetId);
        var nach = projekt.Finde(schritt.NachGeraetId);
        if (von == null || nach == null) return;
        if (paketMarke == null)
        {
            paketMarke = new Border
            {
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(4, 1, 4, 1),
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
                Child = new TextBlock { FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Tinte") }
            };
            Welt.Children.Add(paketMarke);
        }
        var kuerzel = ProtokollKuerzel(ProtokollName(schritt));
        ((TextBlock)paketMarke.Child).Text = kuerzel;
        var farbe = ProtokollPinsel(kuerzel);
        paketMarke.Background = farbe;
        paketMarke.BorderBrush = farbe;
        paketMarke.Visibility = Visibility.Visible;
        var x1 = von.X + KartenBreite / 2 - 16;
        var y1 = von.Y + KartenHoehe / 2 - 8;
        var x2 = nach.X + KartenBreite / 2 - 16;
        var y2 = nach.Y + KartenHoehe / 2 - 8;
        var dauer = TimeSpan.FromMilliseconds(Math.Max(80, SpielIntervall().TotalMilliseconds - 40));
        paketMarke.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(x1, x2, dauer));
        paketMarke.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(y1, y2, dauer));
    }

    static string ProtokollName(Schritt schritt)
    {
        var paket = schritt.Paket?.Protokoll;
        return string.IsNullOrWhiteSpace(paket) ? schritt.Protokoll : paket;
    }

    static string ProtokollKuerzel(string name)
    {
        if (name.Contains("ARP", StringComparison.OrdinalIgnoreCase)) return "ARP";
        if (name.Contains("DHCP", StringComparison.OrdinalIgnoreCase)) return "DHCP";
        if (name.Contains("DNS", StringComparison.OrdinalIgnoreCase)) return "DNS";
        if (name.Contains("ICMPv6", StringComparison.OrdinalIgnoreCase) || name.Contains("ND", StringComparison.OrdinalIgnoreCase)) return "ND";
        if (name.Contains("ICMP", StringComparison.OrdinalIgnoreCase)) return "ICMP";
        if (name.Contains("TCP", StringComparison.OrdinalIgnoreCase)) return "TCP";
        if (name.Contains("UDP", StringComparison.OrdinalIgnoreCase)) return "UDP";
        if (name.Contains("VLAN", StringComparison.OrdinalIgnoreCase)) return "VLAN";
        if (name.Contains("NAT", StringComparison.OrdinalIgnoreCase)) return "NAT";
        if (name.Contains("Firewall", StringComparison.OrdinalIgnoreCase)) return "FW";
        if (name.Contains("IPv6", StringComparison.OrdinalIgnoreCase)) return "IPv6";
        if (name.Contains("Ethernet", StringComparison.OrdinalIgnoreCase)) return "ETH";
        if (name.Contains("IPv4", StringComparison.OrdinalIgnoreCase)) return "IPv4";
        var rein = name.Split(' ')[0];
        return rein.Length <= 5 ? rein : rein[..5];
    }

    Brush ProtokollPinsel(string kuerzel)
    {
        if (protokollPinsel.TryGetValue(kuerzel, out var vorhanden)) return vorhanden;
        var farbe = kuerzel switch
        {
            "ARP" => Color.FromRgb(0xE8, 0xA8, 0x5E),
            "ICMP" => Color.FromRgb(0x22, 0xC5, 0x5E),
            "DNS" => Color.FromRgb(0x3A, 0xA0, 0xFF),
            "DHCP" => Color.FromRgb(0xC9, 0xA2, 0x27),
            "TCP" => Color.FromRgb(0x00, 0xD9, 0xDF),
            "UDP" => Color.FromRgb(0x7A, 0xA2, 0xFF),
            "ND" => Color.FromRgb(0x5E, 0xE0, 0xC5),
            "VLAN" => Color.FromRgb(0xC4, 0xB5, 0xFD),
            "NAT" => Color.FromRgb(0xE0, 0xB1, 0x5C),
            "FW" => Color.FromRgb(0xF0, 0xA0, 0xA0),
            "ETH" => Color.FromRgb(0x9B, 0xB0, 0xC2),
            "IPv6" => Color.FromRgb(0x7D, 0xD3, 0xFC),
            _ => Color.FromRgb(0x00, 0xD9, 0xDF)
        };
        var pinsel = new SolidColorBrush(farbe);
        pinsel.Freeze();
        protokollPinsel[kuerzel] = pinsel;
        return pinsel;
    }

    TimeSpan SpielIntervall() => TimeSpan.FromMilliseconds(1100 / Math.Max(1, Tempo.Value));

    void Pause_Click(object sender, RoutedEventArgs e)
    {
        if (!spielt) return;
        spielt = false;
        pause = true;
        spielTimer.Stop();
        SimZustand.Text = "Pause";
        AktualisiereSimulation();
    }

    void Stopp_Click(object sender, RoutedEventArgs e) => StoppeWiedergabe(leer: false);

    void StoppeWiedergabe(bool leer)
    {
        spielt = false;
        pause = false;
        spielTimer.Stop();
        if (paketMarke != null) paketMarke.Visibility = Visibility.Collapsed;
        if (leer)
        {
            letzterPing = null;
            letzteSchritte = Array.Empty<Schritt>();
            SpurListe.Items.Clear();
            ErgebnisText.Text = "Noch kein Ping.";
            PaketText.Text = "";
        }
        SimZustand.Text = "Bereit";
        AktualisiereSimulation();
    }

    void Schritt_Click(object sender, RoutedEventArgs e)
    {
        if (letzteSchritte.Count == 0 && !BerechnePing()) return;
        spielt = false;
        pause = true;
        spielTimer.Stop();
        if (spielIndex >= letzteSchritte.Count) return;
        ZeigeLaufendenSchritt(letzteSchritte[spielIndex]);
        spielIndex++;
        if (spielIndex >= letzteSchritte.Count) pause = false;
        SimZustand.Text = pause ? "Pause" : "Bereit";
        AktualisiereSimulation();
    }

    void Reset_Click(object sender, RoutedEventArgs e)
    {
        zustand.Leeren();
        StoppeWiedergabe(leer: true);
        ZeigeEigenschaften();
        Status("ARP-Cache und MAC-Tabellen sind leer. Die Konfiguration bleibt.");
    }

    void Ziel_TextChanged(object sender, TextChangedEventArgs e) => AktualisiereSimulation();

    void Tempo_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (spielTimer == null) return;
        spielTimer.Interval = SpielIntervall();
    }

    void AktualisiereSimulation()
    {
        if (!IsLoaded) return;
        var zielOk = Ipv4.Versuchen(ZielBox.Text, out _);
        StartKnopf.IsEnabled = zielOk && PingQuelle.SelectedItem != null && !spielt;
        StoppKnopf.IsEnabled = spielt || pause;
        PauseKnopf.IsEnabled = spielt;
        SchrittKnopf.IsEnabled = !spielt && (pause || letzteSchritte.Count == 0 && zielOk && PingQuelle.SelectedItem != null);
        ResetKnopf.IsEnabled = zustand.Arp.Count > 0 || zustand.MacTabellen.Count > 0 || letzteSchritte.Count > 0;
        StoppKnopf.ToolTip = StoppKnopf.IsEnabled
            ? "Beendet die Wiedergabe."
            : "Es läuft keine Wiedergabe. Der Ping wird sofort berechnet.";
    }

    void SimulationVeraltet(string text)
    {
        if (letzteSchritte.Count == 0 && letzterPing == null) return;
        StoppeWiedergabe(leer: true);
        Status(text);
    }

    void FuellenSpur(IReadOnlyList<Schritt> schritte)
    {
        SpurListe.Items.Clear();
        foreach (var schritt in schritte)
        {
            var kuerzel = ProtokollKuerzel(ProtokollName(schritt));
            var zeile = new Grid();
            zeile.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            zeile.ColumnDefinitions.Add(new ColumnDefinition());
            var marke = new Border
            {
                Background = ProtokollPinsel(kuerzel),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(2, 1, 2, 1),
                Margin = new Thickness(0, 1, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = kuerzel,
                    FontSize = 9,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("Tinte"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextAlignment = TextAlignment.Center
                }
            };
            var beschriftung = new TextBlock
            {
                Text = schritt.Reihenfolge + "  " + schritt.GeraetName + ": " + schritt.Text,
                TextWrapping = TextWrapping.Wrap,
                Foreground = schritt.Verworfen ? (Brush)FindResource("Fehler") : (Brush)FindResource("Text")
            };
            Grid.SetColumn(beschriftung, 1);
            zeile.Children.Add(marke);
            zeile.Children.Add(beschriftung);
            SpurListe.Items.Add(new ListBoxItem { Content = zeile, Tag = schritt });
        }
    }

    void Spur_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SpurListe.SelectedItem is ListBoxItem eintrag && eintrag.Tag is Schritt schritt)
            ZeigeSchrittDetail(schritt);
    }

    void ZeigeSchrittDetail(Schritt schritt)
    {
        var zeilen = new List<string> { schritt.GeraetName, schritt.Text };
        if (schritt.Verworfen) zeilen.Add("Verworfen: " + (schritt.Grund ?? schritt.Text));
        var paket = schritt.Paket;
        if (paket == null)
        {
            PaketText.Text = string.Join(Environment.NewLine, zeilen);
            return;
        }
        zeilen.Add("Protokoll: " + paket.Protokoll);
        if (!string.IsNullOrEmpty(paket.QuellIp)) zeilen.Add("Quelladresse: " + paket.QuellIp);
        if (!string.IsNullOrEmpty(paket.ZielIp)) zeilen.Add("Zieladresse: " + paket.ZielIp);
        if (!string.IsNullOrEmpty(paket.QuellMac)) zeilen.Add("Quell-MAC: " + paket.QuellMac);
        if (!string.IsNullOrEmpty(paket.ZielMac)) zeilen.Add("Ziel-MAC: " + paket.ZielMac);
        if (paket.QuellPort != null) zeilen.Add("Quellport: " + paket.QuellPort);
        if (paket.ZielPort != null) zeilen.Add("Zielport: " + paket.ZielPort);
        if (paket.Ttl != null) zeilen.Add("TTL: " + paket.Ttl);
        zeilen.Add("Größe: " + paket.Groesse + " Byte, didaktisch angesetzt");
        if (paket.Vlan != null) zeilen.Add("VLAN-ID: " + paket.Vlan);
        zeilen.Add("Header: " + paket.Header);
        var schichten = OsiBezug.AktiveSchichten(schritt);
        string[] namen = ["", "Bitübertragung", "Sicherung", "Vermittlung", "Transport", "Sitzung", "Darstellung", "Anwendung"];
        zeilen.Add("OSI dieses Schritts: " + (schichten.Count == 0 ? "keine" : string.Join(", ", schichten.Select(n => n + " " + namen[n]))));
        zeilen.Add("Nur Schichten, die dieses Paket wirklich nutzt. Darstellung und Sitzung bleiben leer. Keine Bit-Animation.");
        PaketText.Text = string.Join(Environment.NewLine, zeilen);
    }

    void ZeigePingErgebnis(PingErgebnis ergebnis)
    {
        var geraete = string.Join(", ", ergebnis.Schritte.Select(s => s.GeraetName).Distinct());
        ErgebnisText.FontWeight = FontWeights.SemiBold;
        ErgebnisText.Foreground = (Brush)FindResource(ergebnis.Erfolgreich ? "Ok" : "Fehler");
        ErgebnisText.Text = (ergebnis.Erfolgreich ? "Verbindung erfolgreich" : "Verbindung fehlgeschlagen")
            + Environment.NewLine + "Gesendet " + ergebnis.Gesendet + ", empfangen " + ergebnis.Empfangen
            + ", Verlust " + ergebnis.VerlustProzent + " %, Simulationszeit " + ergebnis.LaufzeitMs + " ms."
            + (geraete.Length == 0 ? "" : Environment.NewLine + "Durchlaufen: " + geraete)
            + (string.IsNullOrEmpty(ergebnis.Detail) ? "" : Environment.NewLine + ergebnis.Detail);
        var konflikte = Simulator.Konflikte(projekt);
        if (konflikte.Count > 0)
            ErgebnisText.Text += Environment.NewLine + string.Join(Environment.NewLine, konflikte);
        ErgebnisText.Foreground = ergebnis.Erfolgreich ? (Brush)FindResource("Ok") : (Brush)FindResource("Fehler");
    }

    void TerminalSenden_Click(object sender, RoutedEventArgs e) => TerminalAusfuehren();

    void TerminalEingabe_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            TerminalAusfuehren();
            e.Handled = true;
        }
        else if (e.Key == Key.Tab)
        {
            Vervollstaendigen();
            e.Handled = true;
        }
        else if (e.Key == Key.Up && befehlVerlauf.Count > 0)
        {
            if (verlaufZeiger < 0) verlaufZeiger = befehlVerlauf.Count;
            verlaufZeiger = Math.Max(0, verlaufZeiger - 1);
            TerminalEingabe.Text = befehlVerlauf[verlaufZeiger];
            TerminalEingabe.CaretIndex = TerminalEingabe.Text.Length;
            e.Handled = true;
        }
    }

    void Vervollstaendigen()
    {
        var wort = TerminalEingabe.Text.Trim();
        string[] befehle = ["ping", "tracert", "traceroute", "ipconfig", "arp -a", "route print", "ip addr", "ip route", "netstat", "nslookup", "hilfe"];
        var treffer = befehle.Where(b => b.StartsWith(wort, StringComparison.OrdinalIgnoreCase)).ToList();
        if (treffer.Count == 1) TerminalEingabe.Text = treffer[0] + " ";
        else if (treffer.Count > 1) TerminalAusgabe.AppendText(string.Join("   ", treffer) + Environment.NewLine);
        TerminalEingabe.CaretIndex = TerminalEingabe.Text.Length;
    }

    void TerminalAusfuehren()
    {
        if (TerminalGeraet.SelectedItem is not ComboBoxItem geraet)
        {
            Status("Wähle das Gerät, dessen Terminal du benutzt.");
            return;
        }
        var zeile = TerminalEingabe.Text.Trim();
        if (zeile.Length == 0) return;
        befehlVerlauf.Add(zeile);
        verlaufZeiger = -1;
        TerminalEingabe.Clear();
        var antwort = Terminal.Ausfuehren(projekt, zustand, (string)geraet.Tag, zeile);
        TerminalAusgabe.AppendText(((ComboBoxItem)TerminalGeraet.SelectedItem).Content + "> " + zeile + Environment.NewLine + antwort.Text + Environment.NewLine);
        TerminalAusgabe.ScrollToEnd();
        if (antwort.Ping != null)
        {
            letzterPing = antwort.Ping;
            letzteSchritte = antwort.Ping.Schritte;
            FuellenSpur(letzteSchritte);
            ZeigePingErgebnis(antwort.Ping);
            ZeigeAlleSchritte();
            if (antwort.Ping.Erfolgreich) SchalteErfolg("erster-ping", "Erster erfolgreicher Ping");
        }
        else if (antwort.Tracert != null)
        {
            letzteSchritte = antwort.Tracert.Schritte;
            FuellenSpur(letzteSchritte);
            ErgebnisText.Text = string.Join(Environment.NewLine, antwort.Tracert.Zeilen);
            ErgebnisText.Foreground = (Brush)FindResource("Text");
            ZeigeAlleSchritte();
        }
        ZeichneAlles();
        ZeigeEigenschaften();
    }

    void LoeschenAuswahl()
    {
        if (kabelAuswahl != null)
        {
            projekt.Kabel.RemoveAll(k => k.Id == kabelAuswahl);
            kabelAuswahl = null;
            Merken();
            ZeichneAlles();
            ZeigeEigenschaften();
            SimulationVeraltet("Eine Verbindung wurde gelöscht.");
            return;
        }
        if (auswahl.Count == 0) return;
        foreach (var id in auswahl.ToList()) projekt.Entfernen(id);
        auswahl.Clear();
        Merken();
        ZeichneAlles();
        AktualisiereGeraeteWahl();
        ZeigeEigenschaften();
        SimulationVeraltet("Geräte wurden entfernt.");
    }

    void Kopieren()
    {
        if (auswahl.Count == 0) return;
        foreach (var id in auswahl.ToList())
        {
            var quelle = projekt.Finde(id);
            if (quelle != null) projekt.Klonen(quelle);
        }
        Merken();
        ZeichneAlles();
        Status("Kopie angelegt. Verbindungen werden nicht mitkopiert, die Adressen schon. Prüfe Adresskonflikte.");
    }

    void Anordnen()
    {
        var index = 0;
        foreach (var geraet in projekt.Geraete)
        {
            geraet.X = 48 + (index % 5) * 220;
            geraet.Y = 48 + (index / 5) * 170;
            index++;
        }
        Merken();
        ZeichneAlles();
    }

    void NeuesProjekt()
    {
        if (!DarfErsetzen()) return;
        SetzeProjekt(new Projekt { Name = "Neues Netzwerk" }, null, true);
        Status("Leeres Projekt.");
    }

    void BeispielLaden()
    {
        if (!DarfErsetzen()) return;
        SetzeProjekt(Beispiel.Firmennetz(), null, true);
        ZielBox.Text = "192.168.20.10";
        Status("Firmennetz geladen: 192.168.10.0/24 und 192.168.20.0/24.");
    }

    bool DarfErsetzen()
    {
        if (selbsttest || bildlauf || !geaendert) return true;
        return NetLabDialog.Show(this, "Das aktuelle Projekt wird ersetzt. Die automatische Sicherung bleibt erhalten.", "Projekt ersetzen", MessageBoxButton.YesNo, MessageBoxImage.Question, "Projekt ersetzen", "Abbrechen") == MessageBoxResult.Yes;
    }

    void SpeichernDialog(bool immerFragen)
    {
        var pfad = dateiPfad;
        if (immerFragen || string.IsNullOrEmpty(pfad))
        {
            var dialog = new SaveFileDialog { Filter = "NetLab-Projekt (*.netlab)|*.netlab", FileName = projekt.Name + ".netlab", DefaultExt = ".netlab" };
            if (dialog.ShowDialog(this) != true) return;
            pfad = dialog.FileName;
        }
        var json = ProjektDatei.Speichern(projekt);
        File.WriteAllText(pfad, json);
        dateiPfad = pfad;
        geaendert = false;
        MerkeDatei(pfad);
        SichereVersion(json);
        Status("Gespeichert: " + pfad);
    }

    void OeffnenDialog()
    {
        var dialog = new OpenFileDialog { Filter = "NetLab-Projekt (*.netlab)|*.netlab" };
        if (dialog.ShowDialog(this) != true) return;
        OeffneDatei(dialog.FileName);
    }

    void OeffneDatei(string pfad)
    {
        try
        {
            if (!DarfErsetzen()) return;
            var geladen = ProjektDatei.Laden(File.ReadAllText(pfad));
            SetzeProjekt(geladen, pfad, true);
            MerkeDatei(pfad);
            Status("Geöffnet: " + pfad);
        }
        catch (Exception ex)
        {
            NetLabDialog.Show(this, ex.Message, "Projekt", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    void MerkeDatei(string pfad)
    {
        letzteDateien.RemoveAll(d => d.Equals(pfad, StringComparison.OrdinalIgnoreCase));
        letzteDateien.Insert(0, pfad);
    }

    void SichereVersion(string json)
    {
        var ordner = IoPath.Combine(DatenOrdner(), "versionen");
        Directory.CreateDirectory(ordner);
        File.WriteAllText(IoPath.Combine(ordner, DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".netlab"), json);
        foreach (var alt in new DirectoryInfo(ordner).GetFiles("*.netlab").OrderByDescending(d => d.Name).Skip(12))
            alt.Delete();
    }

    void Duplizieren()
    {
        var kopie = ProjektDatei.Laden(ProjektDatei.Speichern(projekt));
        kopie.Name = projekt.Name + " Kopie";
        SetzeProjekt(kopie, null, true);
        Status("Kopie im Arbeitsspeicher. Speichern legt eine neue Datei an.");
    }

    void ExportPng()
    {
        var dialog = new SaveFileDialog { Filter = "PNG (*.png)|*.png", FileName = projekt.Name + ".png" };
        if (dialog.ShowDialog(this) != true) return;
        Welt.UpdateLayout();
        var breite = Math.Max(1, (int)Welt.Width);
        var hoehe = Math.Max(1, (int)Welt.Height);
        var bild = new RenderTargetBitmap(breite, hoehe, 96, 96, PixelFormats.Pbgra32);
        bild.Render(Welt);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bild));
        using var stream = File.Create(dialog.FileName);
        encoder.Save(stream);
        Status("PNG geschrieben.");
    }

    void ExportSvg()
    {
        var dialog = new SaveFileDialog { Filter = "SVG (*.svg)|*.svg", FileName = projekt.Name + ".svg" };
        if (dialog.ShowDialog(this) != true) return;
        File.WriteAllText(dialog.FileName, Svg());
        Status("SVG geschrieben.");
    }

    string Svg()
    {
        var text = new System.Text.StringBuilder();
        text.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
        text.AppendLine("""<svg xmlns="http://www.w3.org/2000/svg" width="2400" height="1600" viewBox="0 0 2400 1600">""");
        text.AppendLine("""<rect width="2400" height="1600" fill="#0B1620"/>""");
        foreach (var kabel in projekt.Kabel)
        {
            var a = projekt.Finde(kabel.GeraetA);
            var b = projekt.Finde(kabel.GeraetB);
            if (a == null || b == null) continue;
            var farbe = kabel.Zustand switch
            {
                KabelZustand.Aktiv => "#22C55E",
                KabelZustand.Unterbrochen => "#EF4444",
                KabelZustand.Initialisiert => "#F59E0B",
                _ => "#8A9DAF"
            };
            text.AppendLine(FormattableString.Invariant($"""<line x1="{a.X + KartenBreite / 2}" y1="{a.Y + KartenHoehe / 2}" x2="{b.X + KartenBreite / 2}" y2="{b.Y + KartenHoehe / 2}" stroke="{farbe}" stroke-width="2"/>"""));
        }
        foreach (var geraet in projekt.Geraete)
        {
            var (kontur, linien) = SymbolPfade(geraet.Art);
            var x = geraet.X + KartenBreite / 2;
            var y = geraet.Y + KartenHoehe / 2;
            text.AppendLine(FormattableString.Invariant($"""<g transform="translate({x - 21} {y - 18}) scale(1.5)" stroke="#8FE7EA"><path d="{kontur}" fill="#101820" stroke-width="1.3"/><path d="{linien}" fill="none" stroke-width="1.15" stroke-linecap="round"/></g>"""));
            text.AppendLine(FormattableString.Invariant($"""<text x="{x}" y="{geraet.Y + 64}" text-anchor="middle" fill="#E8F1F7" font-family="Segoe UI" font-size="13">{Xml(geraet.Name)}</text>"""));
            text.AppendLine(FormattableString.Invariant($"""<text x="{x}" y="{geraet.Y + 80}" text-anchor="middle" fill="#8A9DAF" font-family="Segoe UI" font-size="11">{Xml(Untertitel(geraet))}</text>"""));
        }
        text.AppendLine("</svg>");
        return text.ToString();
    }

    static string Xml(string wert) => wert.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    void VorschauTaste(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
        {
            SpeichernDialog(false);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control)
        {
            OeffnenDialog();
            e.Handled = true;
            return;
        }
        if (Keyboard.FocusedElement is TextBox) return;
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && aufgabeAuswertenKnopf is { IsVisible: true, IsEnabled: true } auswerten)
        {
            auswerten.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control) { Rueckgaengig(); e.Handled = true; }
        else if (e.Key == Key.Y && Keyboard.Modifiers == ModifierKeys.Control) { Wiederholen(); e.Handled = true; }
        else if (e.Key == Key.Delete) { LoeschenAuswahl(); e.Handled = true; }
        else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control) { Kopieren(); e.Handled = true; }
        else if (e.Key == Key.Escape) { verbindenAktiv = false; verbindenVon = null; MarkiereWerkzeug(); Status("Verbinden beendet."); e.Handled = true; }
        else if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control)
        {
            auswahl.Clear();
            foreach (var geraet in projekt.Geraete) auswahl.Add(geraet.Id);
            ZeichneAlles();
            e.Handled = true;
        }
    }

    void Titel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) Max_Click(sender, e);
        else if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    void Max_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    void Schliessen_Click(object sender, RoutedEventArgs e) => Close();

    void Nav_Click(object sender, RoutedEventArgs e) => ZeigeBereich((string)((Button)sender).Tag);

    void ZeigeBereich(string name)
    {
        bereich = name;
        BereichWerkstatt.Visibility = name == "werkstatt" ? Visibility.Visible : Visibility.Collapsed;
        BereichLernpfad.Visibility = name == "lernpfad" ? Visibility.Visible : Visibility.Collapsed;
        BereichAufgaben.Visibility = name == "aufgaben" ? Visibility.Visible : Visibility.Collapsed;
        BereichProjekte.Visibility = name == "projekte" ? Visibility.Visible : Visibility.Collapsed;
        BereichWissen.Visibility = name == "wissen" ? Visibility.Visible : Visibility.Collapsed;
        BereichErfolge.Visibility = name == "erfolge" ? Visibility.Visible : Visibility.Collapsed;
        foreach (var knopf in new[] { NavLernpfad, NavWerkstatt, NavAufgaben, NavProjekte, NavWissen, NavErfolge })
        {
            var aktiv = (string)knopf.Tag == name;
            knopf.Foreground = (Brush)FindResource(aktiv ? "Akzent" : "Gedimmt");
            knopf.Background = aktiv ? new SolidColorBrush(Color.FromArgb(36, 0, 217, 223)) : Brushes.Transparent;
        }
        if (name == "lernpfad" && LernpfadHost.Children.Count == 0) BaueLernpfad();
        if (name == "aufgaben" && AufgabenHost.Children.Count == 0) BaueAufgaben();
        if (name == "projekte") BaueProjekte();
        if (name == "wissen") BaueWissen();
        if (name == "erfolge") BaueErfolge();
        SyncNetz();
    }

    void FensterZustand()
    {
        var mini = WindowState == WindowState.Minimized;
        if (mini && !warMinimiert && spielt) spielTimer.Stop();
        else if (!mini && warMinimiert && spielt) spielTimer.Start();
        warMinimiert = mini;
        SyncNetz();
    }

    void SyncNetz()
    {
        var lauf = wellenAn && WindowState != WindowState.Minimized && !selbsttest;
        NetzTitel.Aktiv = lauf;
        NetzLinks.Aktiv = lauf && bereich == "werkstatt";
        NetzRechts.Aktiv = lauf && bereich == "werkstatt";
        NetzSeiten.Aktiv = lauf && bereich != "werkstatt";
        NetzHintergrund.SetzeLauf(lauf);
    }

    void Fokus_Click(object sender, RoutedEventArgs e)
    {
        SpalteLinks.Width = new GridLength(0);
        SpalteRechts.Width = new GridLength(0);
        if (ZeileUnten.Height.Value < 280) ZeileUnten.Height = new GridLength(380);
        SpeichereEinstellungen();
        Status("Fokus: Geräte und Eigenschaften sind ausgeblendet.");
    }

    void StandardFenster_Click(object sender, RoutedEventArgs e)
    {
        SpalteLinks.Width = new GridLength(200);
        SpalteRechts.Width = new GridLength(300);
        ZeileUnten.Height = new GridLength(340);
        SpalteTerminal.Width = new GridLength(2.4, GridUnitType.Star);
        SpalteSpur.Width = new GridLength(1, GridUnitType.Star);
        SpalteErgebnis.Width = new GridLength(1, GridUnitType.Star);
        SpeichereEinstellungen();
        Status("Fenster zurückgesetzt: alle Bereiche sichtbar, Standardbreiten.");
    }

    // Geräte und Eigenschaften lassen sich über die Knöpfe in der Leiste über der Zeichenfläche ein- und ausblenden.
    void GeraeteUmschalten_Click(object sender, RoutedEventArgs e)
    {
        SpalteLinks.Width = new GridLength(SpalteLinks.Width.Value < 40 ? 200 : 0);
        SpeichereEinstellungen();
    }

    void EigenschaftenUmschalten_Click(object sender, RoutedEventArgs e)
    {
        SpalteRechts.Width = new GridLength(SpalteRechts.Width.Value < 40 ? 300 : 0);
        SpeichereEinstellungen();
    }

    /// <summary>Knopf gedimmt, solange der Bereich eingeklappt ist (auch nach Ziehen am Trenner, Fokus oder Standard).</summary>
    void KlappKnoepfeAktualisieren()
    {
        GeraeteKnopf.Opacity = SpalteLinks.Width.Value < 40 ? 0.55 : 1;
        EigenschaftenKnopf.Opacity = SpalteRechts.Width.Value < 40 ? 0.55 : 1;
    }

    void Auswahl_Click(object sender, RoutedEventArgs e)
    {
        verbindenAktiv = false;
        verbindenVon = null;
        MarkiereWerkzeug();
        ZeichneAlles();
    }

    void Verbinden_Click(object sender, RoutedEventArgs e)
    {
        verbindenAktiv = !verbindenAktiv;
        verbindenVon = null;
        MarkiereWerkzeug();
        ZeichneAlles();
        Status(verbindenAktiv ? "Verbinden: klicke den ersten Anschluss, dann den zweiten." : "Auswahl.");
    }

    void MarkiereWerkzeug()
    {
        AuswahlKnopf.Background = verbindenAktiv ? new SolidColorBrush(Color.FromRgb(0x17, 0x32, 0x46)) : (Brush)FindResource("Akzent");
        AuswahlKnopf.Foreground = verbindenAktiv ? (Brush)FindResource("Text") : new SolidColorBrush(Color.FromRgb(0x08, 0x0F, 0x17));
        VerbindenKnopf.Background = verbindenAktiv ? (Brush)FindResource("Akzent") : new SolidColorBrush(Color.FromRgb(0x17, 0x32, 0x46));
        VerbindenKnopf.Foreground = verbindenAktiv ? new SolidColorBrush(Color.FromRgb(0x08, 0x0F, 0x17)) : (Brush)FindResource("Text");
    }

    void Rueck_Click(object sender, RoutedEventArgs e) => Rueckgaengig();
    void Vor_Click(object sender, RoutedEventArgs e) => Wiederholen();
    void Loeschen_Click(object sender, RoutedEventArgs e) => LoeschenAuswahl();
    void Anordnen_Click(object sender, RoutedEventArgs e) => Anordnen();

    void Raster_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        rasterAn = RasterKasten.IsChecked == true;
        Welt.RasterAktiv = rasterAn;
        Welt.InvalidateVisual();
    }

    void Animation_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        animationAn = AnimationKasten.IsChecked == true;
        if (!animationAn && spielt) ZeigeAlleSchritte();
    }

    void Status(string text) => StatusText.Text = text;

    int hinweisStufe;

    void HinweisStufe_Click(object sender, RoutedEventArgs e)
    {
        var grund = letzterPing == null
            ? "Es liegt noch kein Ping vor."
            : letzterPing.Erfolgreich ? "Der letzte Ping war erfolgreich." : letzterPing.Detail;
        var stufen = LokalHinweis.Stufen(grund);
        hinweisStufe = hinweisStufe % stufen.Count;
        var text = stufen[hinweisStufe];
        hinweisStufe++;
        Hinweis(text);
        Status(text);
    }

    void Hinweis(string text)
    {
        hinweise.Insert(0, DateTime.Now.ToString("HH:mm") + "  " + text);
        if (hinweise.Count > 30) hinweise.RemoveAt(hinweise.Count - 1);
    }

    static TextBlock Beschriftung(string text) => new() { Text = text, Foreground = (Brush)Application.Current.FindResource("Gedimmt"), FontSize = 12, Margin = new Thickness(0, 8, 0, 0) };

    static TextBlock Info(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };

    static TextBox Feld(string text) => new() { Text = text, Margin = new Thickness(0, 2, 0, 4) };

    static SolidColorBrush Hex(string farbe)
    {
        var pinsel = (SolidColorBrush)new BrushConverter().ConvertFromString(farbe)!;
        pinsel.Freeze();
        return pinsel;
    }
}
