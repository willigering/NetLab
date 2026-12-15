using System.Diagnostics;
using System.IO;
using System.Net.Http;
using IoPath = System.IO.Path;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using NetLab.Engine;

namespace NetLab;

public partial class MainWindow
{
    Szenario? aktiveAufgabe;
    Button? aufgabeAuswertenKnopf;   // „Aufgabe auswerten“ der aktiven Aufgabe, für Strg+Enter
    DispatcherTimer? pruefungsTimer;
    string? offeneLektion = "l1";
    string? aufgabeIp;
    int aufgabePraefix;
    SubnetzRechnung? letzteRechnung;
    string vlsmNetz = "";
    int vlsmPraefix = 24;
    long[] vlsmBedarf = [];

    void SchalteErfolg(string id, string titel)
    {
        if (!freigeschalteteErfolge.Add(id)) return;
        Hinweis("Erfolg: " + titel);
        Status("Erfolg: " + titel);
        SpeichereFortschritt();
    }

    void BaueLernpfad()
    {
        LernpfadHost.Children.Clear();
        var fortschrittText = Info("");
        var fortschritt = new ProgressBar { Height = 8, Margin = new Thickness(0, 8, 0, 14) };
        void AktualisiereFortschritt()
        {
            var gesamt = Lernen.Lektionen.Count;
            var erledigt = Lernen.Lektionen.Count(l => geloesteLektionen.Contains(l.Id));
            fortschrittText.Text = $"{erledigt} von {gesamt} Lektionen erledigt. Eine Lektion zählt, wenn beide Fragen stimmen.";
            fortschritt.Maximum = gesamt;
            fortschritt.Value = erledigt;
        }

        LernpfadHost.Children.Add(Ueberschrift("Lernpfad"));
        LernpfadHost.Children.Add(fortschrittText);
        LernpfadHost.Children.Add(fortschritt);
        AktualisiereFortschritt();
        int? stufe = null;
        foreach (var lektion in Lernen.Lektionen.OrderBy(l => l.Stufe))
        {
            if (stufe != lektion.Stufe)
            {
                stufe = lektion.Stufe;
                LernpfadHost.Children.Add(Beschriftung("Stufe " + lektion.Stufe + " · " + lektion.StufeName));
            }
            var offen = lektion.Id == offeneLektion;
            var knopf = new Button
            {
                Content = LektionsTitel(lektion),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Style = (Style)FindResource("AktionsKnopf"),
                Margin = new Thickness(0, 4, 0, 0),
                MinHeight = 36
            };
            var id = lektion.Id;
            knopf.Click += (_, _) => { offeneLektion = offeneLektion == id ? null : id; BaueLernpfad(); };
            LernpfadHost.Children.Add(knopf);
            if (!offen) continue;
            var karte = Karte(LernpfadHost);
            TheorieEinfuegen(karte, lektion.Theorie);
            var gruppen = new List<List<RadioButton>>();
            for (var i = 0; i < lektion.Quiz.Count; i++)
            {
                var frage = lektion.Quiz[i];
                var frageKarte = Karte(karte);
                frageKarte.Children.Add(Beschriftung("Frage " + (i + 1)));
                frageKarte.Children.Add(Fliesstext(frage.Frage));
                var gruppe = new List<RadioButton>();
                for (var o = 0; o < frage.Optionen.Count; o++)
                {
                    var wahl = new RadioButton { Content = Fliesstext(frage.Optionen[o]), GroupName = lektion.Id + "-" + i };
                    gruppe.Add(wahl);
                    frageKarte.Children.Add(wahl);
                }
                gruppen.Add(gruppe);
            }
            var auswertung = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            var pruefen = new Button { Content = "Auswerten", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left };
            var diese = lektion;
            pruefen.Margin = new Thickness(0, 12, 0, 0);
            pruefen.Click += (_, _) =>
            {
                WerteLektion(diese, gruppen, auswertung);
                knopf.Content = LektionsTitel(diese);
                AktualisiereFortschritt();
            };
            karte.Children.Add(pruefen);
            karte.Children.Add(auswertung);
        }
    }

    string LektionsTitel(Lektion lektion) =>
        (geloesteLektionen.Contains(lektion.Id) ? "Erledigt · " : "Offen · ") + lektion.Titel;

    void WerteLektion(Lektion lektion, List<List<RadioButton>> gruppen, StackPanel auswertung)
    {
        auswertung.Children.Clear();
        var treffer = 0;
        for (var i = 0; i < lektion.Quiz.Count; i++)
        {
            var gewaehlt = gruppen[i].FindIndex(r => r.IsChecked == true);
            var richtig = Lernen.AntwortRichtig(lektion.Quiz[i], gewaehlt);
            if (richtig) treffer++;
            auswertung.Children.Add(Fliesstext((richtig ? "Richtig. " : "Noch nicht. ") + lektion.Quiz[i].Erklaerung));
        }
        var genieJetzt = genie.Melde(treffer == lektion.Quiz.Count);
        if (treffer == lektion.Quiz.Count)
        {
            geloesteLektionen.Add(lektion.Id);
            SchalteErfolg("erste-lektion", "Erste Lektion");
            if (new[] { "l1", "l2", "l3" }.All(geloesteLektionen.Contains))
                SchalteErfolg("grundlagen", "Grundlagen abgeschlossen");
            SpeichereFortschritt();
            auswertung.Children.Add(Fliesstext("Die Lektion ist erledigt."));
            if (genieJetzt) auswertung.Children.Add(GenieKasten());
        }
        else auswertung.Children.Add(Fliesstext(treffer + " von " + lektion.Quiz.Count + " richtig."));
    }

    void BaueAufgaben()
    {
        AufgabenHost.Children.Add(Ueberschrift("Aufgaben"));
        AufgabenHost.Children.Add(Info("Die Prüfung akzeptiert jede fachlich passende Topologie. Eine feste Geräteanordnung ist nicht verlangt."));
        var namen = new Dictionary<int, string> { [1] = "Stufe 1 · Einstieg: Kabel, Port, Adresse", [2] = "Stufe 2 · Aufbau: Gateway, VLAN, DHCP, DNS, Dienste", [3] = "Stufe 3 · Diagnose: Routing, Firewall, NAT, mehrere Fehler" };
        foreach (var gruppe in Szenarien.Alle.GroupBy(x => Math.Max(1, Aufgabenkatalog.Stufe(x.Id))).OrderBy(g => g.Key))
        {
            var geloest = gruppe.Count(x => freigeschalteteErfolge.Contains("aufgabe-" + x.Id));
            var inhalt = new StackPanel();
            var rahmen = new Expander
            {
                Header = namen.GetValueOrDefault(gruppe.Key, "Stufe " + gruppe.Key) + "  ·  " + geloest + " von " + gruppe.Count() + " gelöst",
                IsExpanded = gruppe.Key == 1,
                Content = inhalt,
                Foreground = (Brush)FindResource("Text"),
                Margin = new Thickness(0, 8, 0, 0)
            };
            System.Windows.Automation.AutomationProperties.SetName(rahmen, namen.GetValueOrDefault(gruppe.Key, "Stufe " + gruppe.Key));
            AufgabenHost.Children.Add(rahmen);
            foreach (var szenario in gruppe) BaueAufgabenKarte(inhalt, szenario);
        }
        BauePruefung(AufgabenHost);
        var subnetting = new StackPanel();
        AufgabenHost.Children.Add(subnetting);
        BaueSubnetting(subnetting);
    }

    void BaueAufgabenKarte(StackPanel ziel, Szenario szenario)
    {
        var karte = Karte(ziel);
        var gelöst = freigeschalteteErfolge.Contains("aufgabe-" + szenario.Id);
        karte.Children.Add(new TextBlock { Text = (gelöst ? "✓ " : "") + szenario.Titel, FontWeight = FontWeights.SemiBold });
        karte.Children.Add(Fliesstext(szenario.Auftrag));
        var hinweis = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("Gedimmt"), Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
        var zeile = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var laden = Aktion("In die Werkstatt", (_, _) =>
        {
            if (aktiveAufgabe != szenario)
            {
                if (!DarfErsetzen()) return;
                SetzeProjekt(szenario.Anfang(), null, true);
                ZeigeAktiveAufgabe(szenario);
                Status(szenario.Titel + " geladen.");
            }
            ZeigeBereich("werkstatt");
        });
        var tipp = Aktion("Hinweis", (_, _) =>
        {
            hinweis.Text = szenario.Hinweis;
            hinweis.Visibility = hinweis.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        });
        zeile.Children.Add(laden);
        zeile.Children.Add(tipp);
        if (szenario.Id.StartsWith('a'))
        {
            var lösung = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = (Brush)FindResource("Gedimmt"), Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
            var zeigen = Aktion("Musterlösung und Begründung", (_, _) =>
            {
                lösung.Text = "Musterlösung:\n- " + string.Join("\n- ", Aufgabenkatalog.Loesungsschritte(szenario.Id)) + "\n\nWarum: " + Aufgabenkatalog.Begruendung(szenario.Id)
                    + "\n\nAndere richtige Wege sind erlaubt, solange die geprüften Ausgaben stimmen.";
                lösung.Visibility = lösung.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            });
            zeile.Children.Add(zeigen);
            karte.Children.Add(zeile);
            karte.Children.Add(hinweis);
            karte.Children.Add(lösung);
            return;
        }
        karte.Children.Add(zeile);
        karte.Children.Add(hinweis);
    }

    void WerteSzenario(Szenario dieses, TextBlock ergebnis)
    {
                var mangel = dieses.Pruefen(projekt);
                foreach (var altesGenie in AktiveAufgabeInhalt.Children.OfType<Border>().Where(b => b.Tag as string == "genie").ToList())
                    AktiveAufgabeInhalt.Children.Remove(altesGenie);
                var genieJetzt = genie.Melde(mangel == null);
                if (mangel == null)
                {
                    ergebnis.Text = "Bestanden. Die geforderte Erreichbarkeit stimmt.";
                    ergebnis.FontWeight = FontWeights.SemiBold;
                    ergebnis.Foreground = (Brush)FindResource("Ok");
                    if (genieJetzt)
                    {
                        var pos = AktiveAufgabeInhalt.Children.IndexOf(ergebnis);
                        if (pos >= 0) AktiveAufgabeInhalt.Children.Insert(pos + 1, GenieKasten());
                    }
                    ZeigeWeiterKnopf(dieses, ergebnis);
                    if (freigeschalteteErfolge.Add("aufgabe-" + dieses.Id))
                    {
                        aufgabenErfolge++;
                        SchalteErfolg("erste-aufgabe", "Erste behobene Aufgabe");
                        if (new[] { "s1", "s2", "s3" }.All(id => freigeschalteteErfolge.Contains("aufgabe-" + id)))
                            SchalteErfolg("drei-aufgaben", "Drei Aufgaben gelöst");
                        SpeichereFortschritt();
                    }
                }
                else
                {
                    ergebnis.Text = mangel;
                    ergebnis.FontWeight = FontWeights.SemiBold;
                    ergebnis.Foreground = (Brush)FindResource("Warn");
                }
    }

    /// <summary>
    /// Nach bestandener Aufgabe: Knopf „Nächste Aufgabe“ unter dem Ergebnis, mit Fokus – Enter springt weiter.
    /// Wer ins Terminal oder ein Eigenschaftenfeld klickt, schreibt dort ganz normal.
    /// </summary>
    void ZeigeWeiterKnopf(Szenario dieses, TextBlock ergebnis)
    {
        if (aktiveAufgabe != dieses || !AktiveAufgabeInhalt.Children.Contains(ergebnis)) return;
        foreach (var alt in AktiveAufgabeInhalt.Children.OfType<Button>().Where(b => b.Tag as string == "weiter").ToList())
            AktiveAufgabeInhalt.Children.Remove(alt);
        var naechste = Aufgabenfolge.NaechsteOffene(Szenarien.Alle, dieses.Id, id => freigeschalteteErfolge.Contains("aufgabe-" + id));
        if (naechste == null) return;
        var knopf = new Button
        {
            Content = "Nächste Aufgabe", Tag = "weiter", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 8, 0, 0), ToolTip = "Nächste Aufgabe: " + naechste.Titel + " (Enter)",
        };
        knopf.Click += (_, _) =>
        {
            if (!DarfErsetzen()) return;
            SetzeProjekt(naechste.Anfang(), null, true);
            ZeigeAktiveAufgabe(naechste);
            Status(naechste.Titel + " geladen.");
        };
        AktiveAufgabeInhalt.Children.Add(knopf);
        Dispatcher.BeginInvoke(() =>
        {
            if (System.Windows.Input.Keyboard.FocusedElement is TextBox) return;
            if (knopf.IsVisible && knopf.IsEnabled) { knopf.Focus(); knopf.BringIntoView(); }
        }, DispatcherPriority.ApplicationIdle);
    }

    void ZeigeAktiveAufgabe(Szenario dieses)
    {
        aktiveAufgabe = dieses;
        AktiveAufgabeTitel.Text = "Aufgabe · " + dieses.Titel;
        AktiveAufgabePanel.Visibility = Visibility.Visible;
        AktiveAufgabePanel.IsExpanded = true;
        AktiveAufgabeInhalt.Children.Clear();
        var zeile = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var ergebnis = Fliesstext("");
        var auftrag = Aktion("Auftrag lesen", (_, _) => OeffneDialog(dieses.Titel, Fliesstext(dieses.Auftrag)));
        var tipp = Aktion("Hinweis", (_, _) => OeffneDialog("Hinweis · " + dieses.Titel, Fliesstext(dieses.Hinweis)));
        var pruefen = new Button { Content = "Aufgabe auswerten", Style = (Style)FindResource("AktionsKnopf"), ToolTip = "Aufgabe auswerten (Strg+Enter)" };
        aufgabeAuswertenKnopf = pruefen;
        var reset = new Button { Content = "Neu starten", Style = (Style)FindResource("AktionsKnopf") };
        pruefen.Click += (_, _) => WerteSzenario(dieses, ergebnis);
        reset.Click += (_, _) =>
        {
            if (!DarfErsetzen()) return;
            SetzeProjekt(dieses.Anfang(), null, true);
            ZeigeAktiveAufgabe(dieses);
        };
        if (dieses.Id == "s4")
        {
            var prioritaet = new ComboBox { Margin = new Thickness(0, 4, 0, 6), ItemsSource = new[] { "niedrig", "mittel", "hoch", "kritisch" }, SelectedIndex = 1 };
            AktiveAufgabeInhalt.Children.Add(Beschriftung("Deine Priorität"));
            AktiveAufgabeInhalt.Children.Add(prioritaet);
            pruefen.Click += (_, _) => ergebnis.Text += Environment.NewLine + (prioritaet.SelectedIndex == 2 ? "Die Beispielpriorität ist ebenfalls hoch." : "Die Beispielpriorität für einen stehenden Arbeitsplatz ist hoch. Deine Wahl ändert die technische Bewertung nicht.");
        }
        zeile.Children.Add(auftrag);
        zeile.Children.Add(tipp);
        zeile.Children.Add(reset);
        zeile.Children.Add(pruefen);
        AktiveAufgabeInhalt.Children.Add(zeile);
        AktiveAufgabeInhalt.Children.Add(ergebnis);
    }

    void BauePruefung(StackPanel ziel)
    {
        var karte = Karte(ziel);
        karte.Children.Add(new TextBlock { Text = "Übungsprüfung", FontWeight = FontWeights.SemiBold });
        karte.Children.Add(Fliesstext("Zehn Fragen aus dem Lernpfad, 90 Minuten, ohne Hinweis. Die Note folgt einem IHK-ähnlichen Schlüssel und ist keine amtliche Prüfung."));
        var start = new Button { Content = "Prüfung beginnen", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left };
        var inhalt = new StackPanel();
        start.Click += (_, _) =>
        {
            start.IsEnabled = false;
            inhalt.Children.Clear();
            var fragen = Lernen.Pruefung(Environment.TickCount);
            var wahl = new int[fragen.Count];
            Array.Fill(wahl, -1);
            var ende = DateTime.Now.AddMinutes(90);
            var uhr = Fliesstext("Restzeit 90:00");
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            pruefungsTimer = timer;
            var antworten = new StackPanel();
            var abgeben = new Button { Content = "Abgeben", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
            var bewertet = false;
            void Werte()
            {
                if (bewertet) return;
                bewertet = true;
                timer.Stop();
                pruefungsTimer = null;
                antworten.IsEnabled = false;
                abgeben.IsEnabled = false;
                start.Content = "Neue Prüfung beginnen";
                start.IsEnabled = true;
                var punkte = 0;
                for (var i = 0; i < fragen.Count; i++)
                    if (Lernen.AntwortRichtig(fragen[i], wahl[i])) punkte += 10;
                inhalt.Children.Add(Fliesstext(Lernen.Note(punkte, fragen.Count * 10)));
            }
            timer.Tick += (_, _) =>
            {
                var rest = ende - DateTime.Now;
                if (rest <= TimeSpan.Zero) { uhr.Text = "Zeit abgelaufen."; Werte(); return; }
                uhr.Text = "Restzeit " + (int)rest.TotalMinutes + ":" + rest.Seconds.ToString("00");
            };
            timer.Start();
            inhalt.Children.Add(uhr);
            inhalt.Children.Add(antworten);
            for (var i = 0; i < fragen.Count; i++)
            {
                var frage = fragen[i];
                var index = i;
                var frageKarte = Karte(antworten);
                frageKarte.Children.Add(Fliesstext((i + 1) + ". " + frage.Frage));
                for (var option = 0; option < frage.Optionen.Count; option++)
                {
                    var nummer = option;
                    var radio = new RadioButton { Content = Fliesstext(frage.Optionen[option]), GroupName = "pruefung" + index };
                    radio.Checked += (_, _) => wahl[index] = nummer;
                    frageKarte.Children.Add(radio);
                }
            }
            abgeben.Click += (_, _) => Werte();
            inhalt.Children.Add(abgeben);
        };
        karte.Children.Add(start);
        karte.Children.Add(inhalt);
    }

    void BaueSubnetting(StackPanel ziel)
    {
        ziel.Children.Clear();
        ziel.Children.Add(Ueberschrift("Subnetting"));
        ziel.Children.Add(Info("Trag Maske, Wildcard, Netz, Broadcast, ersten und letzten Host und die Hostanzahl selbst ein. Bei /31 und /32 bleibt der Broadcast leer."));
        if (aufgabeIp == null) NeueSubnetzaufgabe();
        var karte = Karte(ziel);
        karte.Children.Add(Fliesstext("Berechne " + aufgabeIp + "/" + aufgabePraefix + "."));
        var maske = Feld("");
        var wildcard = Feld("");
        var netz = Feld("");
        var broadcast = Feld("");
        var erster = Feld("");
        var letzter = Feld("");
        var hosts = Feld("");
        karte.Children.Add(Beschriftung("Subnetzmaske"));
        karte.Children.Add(maske);
        karte.Children.Add(Beschriftung("Wildcard"));
        karte.Children.Add(wildcard);
        karte.Children.Add(Beschriftung("Netzadresse"));
        karte.Children.Add(netz);
        karte.Children.Add(Beschriftung("Broadcast, leer bei /31 und /32"));
        karte.Children.Add(broadcast);
        karte.Children.Add(Beschriftung("Erster nutzbarer Host"));
        karte.Children.Add(erster);
        karte.Children.Add(Beschriftung("Letzter nutzbarer Host"));
        karte.Children.Add(letzter);
        karte.Children.Add(Beschriftung("Anzahl nutzbarer Hosts"));
        karte.Children.Add(hosts);
        var auswertung = new StackPanel();
        var bits = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var zeile = new StackPanel { Orientation = Orientation.Horizontal };
        var pruefen = new Button { Content = "Auswerten", Style = (Style)FindResource("AktionsKnopf") };
        var neu = new Button { Content = "Neue Aufgabe", Style = (Style)FindResource("AktionsKnopf") };
        var werkstatt = new Button { Content = "In die Werkstatt", Style = (Style)FindResource("AktionsKnopf"), IsEnabled = false };
        pruefen.Click += (_, _) =>
        {
            auswertung.Children.Clear();
            bits.Children.Clear();
            if (!Ipv4.Versuchen(aufgabeIp, out var adresse)) return;
            var rechnung = Subnetting.Berechnen(adresse, aufgabePraefix);
            letzteRechnung = rechnung;
            var vergleich = new (string Name, string Erwartet, string Eingabe)[]
            {
                ("Maske", rechnung.Maske, maske.Text.Trim()),
                ("Wildcard", rechnung.Wildcard, wildcard.Text.Trim()),
                ("Netz", rechnung.Netz, netz.Text.Trim()),
                ("Broadcast", rechnung.Broadcast ?? "", broadcast.Text.Trim()),
                ("Erster Host", rechnung.ErsterHost, erster.Text.Trim()),
                ("Letzter Host", rechnung.LetzterHost, letzter.Text.Trim()),
                ("Hosts", rechnung.Hosts.ToString(), hosts.Text.Trim())
            };
            var falsch = vergleich.Where(v => !v.Eingabe.Equals(v.Erwartet, StringComparison.OrdinalIgnoreCase)).ToList();
            if (vergleich.All(v => v.Eingabe.Length == 0))
            {
                auswertung.Children.Add(Fliesstext("Trag zuerst deine Ergebnisse ein."));
                werkstatt.IsEnabled = false;
                return;
            }
            var genieJetzt = genie.Melde(falsch.Count == 0);
            if (falsch.Count == 0)
            {
                auswertung.Children.Add(Fliesstext("Richtig."));
                if (genieJetzt) auswertung.Children.Add(GenieKasten());
                if (!aufgabeGezaehlt)
                {
                    aufgabeGezaehlt = true;
                    subnetzErfolge++;
                    SchalteErfolg("erstes-subnetz", "Erstes Subnetz");
                    if (subnetzErfolge >= 5) SchalteErfolg("subnetting", "Subnetting-Übung");
                    SpeichereFortschritt();
                }
                werkstatt.IsEnabled = true;
            }
            else
            {
                auswertung.Children.Add(Fliesstext("Abweichend: " + string.Join(", ", falsch.Select(f => f.Name)) + "."));
                werkstatt.IsEnabled = false;
            }
            auswertung.Children.Add(Fliesstext(rechnung.Rechenweg));
            Bitzeile(bits, aufgabePraefix);
        };
        neu.Click += (_, _) => { letzteRechnung = null; NeueSubnetzaufgabe(); BaueSubnetting(ziel); };
        werkstatt.Click += (_, _) => { if (letzteRechnung != null) NetzInWerkstatt(letzteRechnung); };
        zeile.Children.Add(pruefen);
        zeile.Children.Add(neu);
        zeile.Children.Add(werkstatt);
        karte.Children.Add(zeile);
        karte.Children.Add(auswertung);
        karte.Children.Add(bits);

        ziel.Children.Add(Ueberschrift("VLSM"));
        ziel.Children.Add(Info("Drei Teilnetze, Reihenfolge egal. Jedes muss im Ausgangsnetz liegen, die richtige Netzadresse tragen und genug Hosts bieten. Überlappung gilt nicht."));
        if (vlsmBedarf.Length == 0) NeueVlsmAufgabe();
        var vlsmKarte = Karte(ziel);
        vlsmKarte.Children.Add(Fliesstext("Ausgang " + vlsmNetz + "/" + vlsmPraefix + ". Bedarf: " + string.Join(", ", vlsmBedarf) + " Hosts."));
        var eingaben = new List<TextBox>();
        for (var i = 0; i < vlsmBedarf.Length; i++)
        {
            vlsmKarte.Children.Add(Beschriftung("Teilnetz " + (i + 1) + ", Schreibweise 10.0.0.0/26"));
            var feld = Feld("");
            eingaben.Add(feld);
            vlsmKarte.Children.Add(feld);
        }
        var vlsmText = new StackPanel();
        var vlsmPruefen = new Button { Content = "Auswerten", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left };
        var vlsmNeu = new Button { Content = "Neue VLSM-Aufgabe", Style = (Style)FindResource("AktionsKnopf"), HorizontalAlignment = HorizontalAlignment.Left };
        vlsmPruefen.Click += (_, _) => WerteVlsm(eingaben, vlsmText);
        vlsmNeu.Click += (_, _) => { NeueVlsmAufgabe(); BaueSubnetting(ziel); };
        vlsmKarte.Children.Add(vlsmPruefen);
        vlsmKarte.Children.Add(vlsmNeu);
        vlsmKarte.Children.Add(vlsmText);
    }

    void NeueSubnetzaufgabe()
    {
        aufgabeGezaehlt = false;
        var rng = Random.Shared;
        (aufgabeIp, aufgabePraefix) = rng.Next(6) switch
        {
            0 => ($"10.{rng.Next(256)}.{rng.Next(256)}.{rng.Next(256)}", rng.Next(8, 31)),
            1 => ($"172.{rng.Next(16, 32)}.{rng.Next(256)}.{rng.Next(256)}", rng.Next(12, 31)),
            2 => ($"192.168.{rng.Next(256)}.{rng.Next(256)}", rng.Next(16, 31)),
            3 => ($"10.0.0.{rng.Next(2)}", 31),
            4 => ($"192.168.{rng.Next(256)}.{rng.Next(1, 255)}", 32),
            _ => ($"172.16.{rng.Next(256)}.{rng.Next(256)}", rng.Next(16, 28))
        };
    }

    void NeueVlsmAufgabe()
    {
        var rng = Random.Shared;
        long[] pool = [2, 6, 10, 14, 20, 30, 50];
        for (var versuch = 0; versuch < 20; versuch++)
        {
            var basis = $"10.{rng.Next(1, 255)}.{rng.Next(256)}.0";
            var bedarf = Enumerable.Range(0, 3).Select(_ => pool[rng.Next(pool.Length)]).ToArray();
            if (!Ipv4.Versuchen(basis, out var netz) || !Subnetting.Vlsm(netz, 24, bedarf, out _, out _)) continue;
            vlsmNetz = Ipv4.Netz(netz, 24).Text;
            vlsmPraefix = 24;
            vlsmBedarf = bedarf;
            return;
        }
        vlsmNetz = "10.10.0.0";
        vlsmPraefix = 24;
        vlsmBedarf = [50, 20, 10];
    }

    void WerteVlsm(List<TextBox> felder, StackPanel ziel)
    {
        var richtig = WerteVlsmPruefen(felder, ziel);
        if (richtig is { } ergebnis && genie.Melde(ergebnis))
            ziel.Children.Insert(Math.Min(1, ziel.Children.Count), GenieKasten());   // direkt unter „Richtig.“
    }

    /// <summary>true: richtig, false: falsch, null: noch nichts zu bewerten (leere Felder).</summary>
    bool? WerteVlsmPruefen(List<TextBox> felder, StackPanel ziel)
    {
        ziel.Children.Clear();
        if (felder.Any(f => f.Text.Trim().Length == 0))
        {
            ziel.Children.Add(Fliesstext("Trag für jedes Teilnetz Adresse und Präfix ein."));
            return null;
        }
        if (!Ipv4.Versuchen(vlsmNetz, out var basis)) return null;
        var teile = new List<(uint Start, uint Ende, int Praefix, long Hosts)>();
        foreach (var feld in felder)
        {
            var text = feld.Text.Trim();
            var schnitt = text.Split('/');
            if (schnitt.Length != 2 || !Ipv4.Versuchen(schnitt[0], out var adresse) || !int.TryParse(schnitt[1], out var praefix) || !Ipv4.IstGueltigesPraefix(praefix) || praefix > 32)
            {
                ziel.Children.Add(Fliesstext(text + " ist keine Schreibweise aus Adresse und Präfix."));
                return false;
            }
            var netzadresse = Ipv4.Netz(adresse, praefix);
            if (netzadresse.Wert != adresse.Wert)
            {
                ziel.Children.Add(Fliesstext(text + " ist nicht die Netzadresse. Sie wäre " + netzadresse.Text + "/" + praefix + "."));
                return false;
            }
            if (praefix < vlsmPraefix)
            {
                ziel.Children.Add(Fliesstext(text + " ist größer als das Ausgangsnetz."));
                return false;
            }
            var startBasis = Ipv4.Netz(basis, vlsmPraefix).Wert;
            var blockEnde = (long)adresse.Wert + (1L << (32 - praefix));
            var endeBasis = (long)startBasis + (1L << (32 - vlsmPraefix));
            if (adresse.Wert < startBasis || blockEnde > endeBasis)
            {
                ziel.Children.Add(Fliesstext(text + " liegt nicht vollständig in " + vlsmNetz + "/" + vlsmPraefix + "."));
                return false;
            }
            teile.Add((adresse.Wert, (uint)blockEnde, praefix, Ipv4.Hostanzahl(praefix)));
        }
        for (var i = 0; i < teile.Count; i++)
            for (var j = i + 1; j < teile.Count; j++)
                if (teile[i].Start < teile[j].Ende && teile[j].Start < teile[i].Ende)
                {
                    ziel.Children.Add(Fliesstext("Zwei Teilnetze überlappen."));
                    return false;
                }
        var benutzt = new bool[teile.Count];
        foreach (var bedarf in vlsmBedarf.OrderByDescending(n => n))
        {
            var passend = -1;
            for (var i = 0; i < teile.Count; i++)
                if (!benutzt[i] && teile[i].Hosts >= bedarf) { passend = i; break; }
            if (passend < 0)
            {
                ziel.Children.Add(Fliesstext("Für " + bedarf + " Hosts reicht keines der übrigen Teilnetze."));
                ZeigeVlsmWeg(ziel);
                return false;
            }
            benutzt[passend] = true;
        }
        ziel.Children.Add(Fliesstext("Richtig. Die Teilnetze erfüllen den Bedarf, auch wenn der Zuschnitt von der größten-zuerst-Lösung abweicht."));
        ZeigeVlsmWeg(ziel);
        return true;
    }

    void ZeigeVlsmWeg(StackPanel ziel)
    {
        if (!Ipv4.Versuchen(vlsmNetz, out var netz))
        {
            ziel.Children.Add(Fliesstext("Das Ausgangsnetz ist ungültig."));
            return;
        }
        if (!Subnetting.Vlsm(netz, vlsmPraefix, vlsmBedarf, out var teile, out var fehler))
        {
            ziel.Children.Add(Fliesstext(fehler));
            return;
        }
        ziel.Children.Add(Fliesstext("Ein möglicher Zuschnitt, größte Netze zuerst:"));
        foreach (var teil in teile)
            ziel.Children.Add(Fliesstext(teil.Netz + "/" + teil.Praefix + " für " + teil.Hosts + " Hosts."));
    }

    void Bitzeile(WrapPanel ziel, int praefix)
    {
        for (var i = 0; i < 32; i++)
        {
            var netzBit = i < praefix;
            var kasten = new Border
            {
                Width = 18,
                Height = 18,
                Margin = new Thickness(1),
                Background = netzBit ? (Brush)FindResource("Akzent") : (Brush)FindResource("Blau"),
                ToolTip = netzBit ? "Netzbit" : "Hostbit"
            };
            ziel.Children.Add(kasten);
            if (i % 8 == 7) ziel.Children.Add(new Border { Width = 8 });
        }
        ziel.Children.Add(new TextBlock
        {
            Text = "Türkise Bits sind der Netzanteil, blaue der Hostanteil. Die Darstellung folgt dem Präfix der Aufgabe.",
            Foreground = (Brush)FindResource("Gedimmt"),
            TextWrapping = TextWrapping.Wrap,
            Width = 640,
            Margin = new Thickness(0, 6, 0, 0)
        });
    }

    void NetzInWerkstatt(SubnetzRechnung rechnung)
    {
        if (!DarfErsetzen()) return;
        var neu = new Projekt { Name = "Subnetz " + rechnung.Netz + "-" + rechnung.Praefix };
        var sw = neu.Hinzufuegen(GeraeteArt.Switch, 200, 48);
        var pc1 = neu.Hinzufuegen(GeraeteArt.Pc, 40, 200);
        pc1.Schnittstellen[0].Ipv4 = rechnung.ErsterHost;
        pc1.Schnittstellen[0].Praefix = rechnung.Praefix;
        neu.Verbinden(pc1.Id, "Ethernet0", sw.Id, "Fa0/1");
        if (rechnung.Hosts >= 2 && rechnung.ErsterHost != rechnung.LetzterHost)
        {
            var pc2 = neu.Hinzufuegen(GeraeteArt.Pc, 360, 200);
            pc2.Schnittstellen[0].Ipv4 = rechnung.LetzterHost;
            pc2.Schnittstellen[0].Praefix = rechnung.Praefix;
            neu.Verbinden(pc2.Id, "Ethernet0", sw.Id, "Fa0/2");
        }
        SetzeProjekt(neu, null, true);
        ZielBox.Text = rechnung.Hosts >= 2 ? rechnung.LetzterHost : rechnung.ErsterHost;
        ZeigeBereich("werkstatt");
        Status("Das berechnete Netz liegt in der Werkstatt. Ein Gateway ist nicht gesetzt, weil die Hosts dasselbe Netz verwenden.");
    }

    void BaueProjekte()
    {
        ProjekteHost.Children.Clear();
        ProjekteHost.Children.Add(Ueberschrift("Projekt"));
        ProjekteHost.Children.Add(Info(projekt.Geraete.Count + " Geräte, " + projekt.Kabel.Count + " Verbindungen. Format .netlab, Version " + ProjektDatei.Format + "."));
        var name = Feld(projekt.Name);
        name.LostFocus += (_, _) =>
        {
            var text = name.Text.Trim();
            if (text.Length == 0 || text == projekt.Name) return;
            projekt.Name = text;
            ProjektTitel.Text = text;
            Merken();
        };
        ProjekteHost.Children.Add(Beschriftung("Name"));
        ProjekteHost.Children.Add(name);
        var zeile = new WrapPanel();
        zeile.Children.Add(Aktion("Neu", (_, _) => NeuesProjekt()));
        zeile.Children.Add(Aktion("Firmennetz", (_, _) => BeispielLaden()));
        zeile.Children.Add(Aktion("Öffnen", (_, _) => OeffnenDialog()));
        zeile.Children.Add(Aktion("Speichern", (_, _) => SpeichernDialog(false)));
        zeile.Children.Add(Aktion("Speichern unter", (_, _) => SpeichernDialog(true)));
        zeile.Children.Add(Aktion("Duplizieren", (_, _) => Duplizieren()));
        zeile.Children.Add(Aktion("PNG", (_, _) => ExportPng()));
        zeile.Children.Add(Aktion("SVG", (_, _) => ExportSvg()));
        ProjekteHost.Children.Add(zeile);
        ProjekteHost.Children.Add(Beschriftung("Zuletzt geöffnet"));
        if (letzteDateien.Count == 0) ProjekteHost.Children.Add(Info("Noch keine Datei."));
        foreach (var pfad in letzteDateien)
        {
            var knopf = Aktion(pfad, (_, _) => OeffneDatei(pfad));
            knopf.HorizontalContentAlignment = HorizontalAlignment.Left;
            ProjekteHost.Children.Add(knopf);
        }
        ProjekteHost.Children.Add(Beschriftung("Versionen dieser Installation"));
        var ordner = System.IO.Path.Combine(DatenOrdner(), "versionen");
        if (!System.IO.Directory.Exists(ordner) || System.IO.Directory.GetFiles(ordner, "*.netlab").Length == 0)
            ProjekteHost.Children.Add(Info("Eine Version entsteht bei jedem Speichern. Die automatische Sicherung zählt nicht mit."));
        else
            foreach (var datei in System.IO.Directory.GetFiles(ordner, "*.netlab").OrderByDescending(d => d))
            {
                var pfad = datei;
                ProjekteHost.Children.Add(Aktion(System.IO.Path.GetFileName(datei), (_, _) => OeffneDatei(pfad)));
            }
        ProjekteHost.Children.Add(Info("Automatische Projektsicherungen liegen unter %AppData%\\NetLab."));
        if (lernstandOrt is { } ort)
        {
            ProjekteHost.Children.Add(Info(ort.Global
                ? "Lernstand wird aus der DEV Suite übernommen. Änderungen gelten beim nächsten Start."
                : "Lernstand wird lokal gespeichert."));
            ProjekteHost.Children.Add(Info(ort.Datei));
        }
    }

    void BaueWissen()
    {
        WissenHost.Children.Clear();
        WissenHost.Children.Add(Ueberschrift("Wissen"));
        var suche = Feld("");
        var liste = new StackPanel();
        void Filtern()
        {
            liste.Children.Clear();
            var text = suche.Text.Trim();
            foreach (var eintrag in WissenDaten.Alle)
            {
                if (text.Length > 0 && !eintrag.Begriff.Contains(text, StringComparison.OrdinalIgnoreCase) && !eintrag.Text.Contains(text, StringComparison.OrdinalIgnoreCase))
                    continue;
                var karte = Karte(liste);
                karte.Children.Add(new TextBlock { Text = eintrag.Begriff, FontWeight = FontWeights.SemiBold });
                karte.Children.Add(Fliesstext(eintrag.Text));
                if (eintrag.Begriff == "OSI-Modell") karte.Children.Add(OsiStapel());
                if (eintrag.LektionId != null)
                {
                    var id = eintrag.LektionId;
                    karte.Children.Add(Aktion("Zur Lektion", (_, _) => { offeneLektion = id; ZeigeBereich("lernpfad"); }));
                }
            }
        }
        suche.TextChanged += (_, _) => Filtern();
        WissenHost.Children.Add(Beschriftung("Suche"));
        WissenHost.Children.Add(suche);
        WissenHost.Children.Add(liste);
        Filtern();
    }

    static StackPanel OsiStapel()
    {
        var stapel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        string[] schichten = ["7 Anwendung", "6 Darstellung", "5 Sitzung", "4 Transport", "3 Vermittlung", "2 Sicherung", "1 Bitübertragung"];
        foreach (var schicht in schichten)
        {
            stapel.Children.Add(new Border
            {
                Background = (Brush)Application.Current.FindResource("Bg2"),
                BorderBrush = (Brush)Application.Current.FindResource("Linie"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 2, 0, 2),
                Child = new TextBlock { Text = schicht }
            });
        }
        stapel.Children.Add(new TextBlock
        {
            Text = "Nachschlagegrafik. In der Paketverfolgung markiert der gewählte Schritt die Schichten, die dieses Paket wirklich nutzt.",
            Foreground = (Brush)Application.Current.FindResource("Gedimmt"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        });
        return stapel;
    }

    void BaueErfolge()
    {
        ErfolgeHost.Children.Clear();
        ErfolgeHost.Children.Add(Ueberschrift("Erfolge"));
        ErfolgeHost.Children.Add(Info("Nur Ereignisse aus dieser Installation. Nichts davon ändert die Bewertung einer Aufgabe."));
        (string Id, string Titel, string Text)[] katalog =
        [
            ("erster-ping", "Erster erfolgreicher Ping", "Ein Echo Reply ist angekommen."),
            ("ping-router", "Erster Ping über einen Router", "Der Weg hat einen Router durchlaufen."),
            ("erste-lektion", "Erste Lektion", "Beide Fragen einer Lektion waren richtig."),
            ("grundlagen", "Grundlagen abgeschlossen", "Die drei Grundlagenlektionen sind erledigt."),
            ("erste-aufgabe", "Erste behobene Aufgabe", "Eine Fehlersuche ist bestanden."),
            ("drei-aufgaben", "Drei Aufgaben gelöst", "Alle drei Aufgaben dieser Version sind bestanden."),
            ("erstes-subnetz", "Erstes Subnetz", "Eine Subnetzrechnung war vollständig richtig."),
            ("subnetting", "Subnetting-Übung", "Fünf Subnetzaufgaben sind richtig gerechnet.")
        ];
        foreach (var eintrag in katalog)
        {
            var da = freigeschalteteErfolge.Contains(eintrag.Id);
            var karte = Karte(ErfolgeHost);
            karte.Children.Add(new TextBlock
            {
                Text = (da ? "Erreicht  " : "Offen  ") + eintrag.Titel,
                FontWeight = FontWeights.SemiBold,
                Foreground = da ? (Brush)FindResource("Ok") : (Brush)FindResource("Text")
            });
            karte.Children.Add(Fliesstext(eintrag.Text));
        }
    }

    void Hinweis_Click(object sender, RoutedEventArgs e)
    {
        var stapel = new StackPanel();
        if (hinweise.Count == 0) stapel.Children.Add(Fliesstext("Keine Hinweise."));
        foreach (var zeile in hinweise) stapel.Children.Add(Fliesstext(zeile));
        OeffneDialog("Hinweise", stapel);
    }

    void Datei_Click(object sender, RoutedEventArgs e)
    {
        var stapel = new StackPanel();
        stapel.Children.Add(Aktion("Neues Projekt", (_, _) => { DialogZu(); NeuesProjekt(); }));
        stapel.Children.Add(Aktion("Firmennetz", (_, _) => { DialogZu(); BeispielLaden(); }));
        stapel.Children.Add(Aktion("Öffnen", (_, _) => { DialogZu(); OeffnenDialog(); }));
        stapel.Children.Add(Aktion("Speichern", (_, _) => { DialogZu(); SpeichernDialog(false); }));
        stapel.Children.Add(Aktion("Speichern unter", (_, _) => { DialogZu(); SpeichernDialog(true); }));
        OeffneDialog("Projekt", stapel);
    }

    void Einstellungen_Click(object sender, RoutedEventArgs e)
    {
        var stapel = new StackPanel();
        var wellen = new CheckBox { Content = "Netzwerkhintergrund", IsChecked = wellenAn, ToolTip = "Abstraktes Netz im Titel, in der Gerätebibliothek und auf den Lernseiten. Die Arbeitsfläche bleibt ruhig." };
        var raster = new CheckBox { Content = "Raster und Einrasten", IsChecked = rasterAn };
        var animation = new CheckBox { Content = "Paketanzeige entlang der Leitung", IsChecked = animationAn };
        wellen.Checked += (_, _) => SetzeWellen(true);
        wellen.Unchecked += (_, _) => SetzeWellen(false);
        raster.Checked += (_, _) => { rasterAn = true; RasterKasten.IsChecked = true; };
        raster.Unchecked += (_, _) => { rasterAn = false; RasterKasten.IsChecked = false; };
        animation.Checked += (_, _) => { animationAn = true; AnimationKasten.IsChecked = true; };
        animation.Unchecked += (_, _) => { animationAn = false; AnimationKasten.IsChecked = false; };
        var updates = new CheckBox { Content = "Beim Start nach Updates suchen", IsChecked = lage.UpdateBeimStart };
        updates.Checked += (_, _) => lage.UpdateBeimStart = true;
        updates.Unchecked += (_, _) => lage.UpdateBeimStart = false;
        stapel.Children.Add(wellen);
        stapel.Children.Add(raster);
        stapel.Children.Add(animation);
        stapel.Children.Add(updates);
        stapel.Children.Add(Aktion("Nach Updates suchen", (_, _) => _ = PruefeUpdate(automatisch: false)));
        stapel.Children.Add(Fliesstext(Produkt.Name + " " + Produkt.Version + "\nEntwickler: " + Produkt.Entwickler + "\n" + Produkt.Hersteller
            + "\n\nDie Simulation öffnet keine Sockets und verändert kein physisches Netz. Die Updateprüfung fragt bei GitHub nach der neuesten Version. Offline passiert nichts. Der Installer startet erst nach Bestätigung und nur mit passender SHA-256-Prüfsumme. Der lokale Hinweis sendet nichts. Produktseite: https://geringdigital.de/netlab/"));
        OeffneDialog("Einstellungen", stapel);
    }

    bool updateLaeuft;

    async Task PruefeUpdate(bool automatisch)
    {
        if (updateLaeuft) return;
        updateLaeuft = true;
        try
        {
            ReleaseStand? stand = null;
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("NetLab/" + Produkt.Version);
                http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
                using var antwort = await http.GetAsync(ReleasePruefung.ApiUrl);
                if (antwort.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    if (!automatisch)
                        Hinweis("Es ist noch kein Release veröffentlicht. Installiert ist " + Produkt.Version + ". Es wird nichts heruntergeladen.");
                    return;
                }
                if (!antwort.IsSuccessStatusCode)
                {
                    if (!automatisch)
                        Hinweis("Die Updateprüfung hat keinen Stand gemeldet (" + (int)antwort.StatusCode + ").");
                    return;
                }
                stand = ReleasePruefung.AusJson(await antwort.Content.ReadAsStringAsync());
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                if (!automatisch)
                    Hinweis("Updateprüfung nicht möglich: " + ex.Message + " Lernen und Simulation bleiben offline.");
                return;
            }

            var lokal = ReleasePruefung.VersionAusTag(Produkt.Version);
            if (stand == null || !ReleasePruefung.IstNeuer(stand.Version, lokal))
            {
                if (!automatisch)
                    Hinweis("NetLab " + Produkt.Version + " ist die veröffentlichte Version.");
                return;
            }
            ZeigeUpdateAngebot(stand);
        }
        finally
        {
            updateLaeuft = false;
        }
    }

    void ZeigeUpdateAngebot(ReleaseStand stand)
    {
        var stapel = new StackPanel();
        var text = "Version " + ReleasePruefung.Anzeige(stand.Version) + " ist veröffentlicht. Installiert ist " + Produkt.Version + ".";
        if (!string.IsNullOrWhiteSpace(stand.Notizen)) text += "\n\n" + stand.Notizen;
        text += "\n\nDer Installer wird erst jetzt geladen und nur gestartet, wenn die SHA-256-Prüfsumme zum Release passt. Projekte und Lernstand bleiben erhalten.";
        stapel.Children.Add(Fliesstext(text));
        stapel.Children.Add(Aktion("Herunterladen und installieren", (_, _) => _ = InstallerStarten(stand)));
        stapel.Children.Add(Aktion("Später", (_, _) => DialogZu()));
        OeffneDialog("Update", stapel);
    }

    async Task InstallerStarten(ReleaseStand stand)
    {
        if (string.IsNullOrWhiteSpace(stand.SetupUrl) || string.IsNullOrWhiteSpace(stand.SetupSha256))
        {
            Hinweis("Für Version " + ReleasePruefung.Anzeige(stand.Version) + " fehlt der Installer oder die SHA-256-Prüfsumme. Es wird nichts gestartet.");
            Status(hinweise.Count == 0 ? "" : hinweise[0]);
            return;
        }
        var ziel = IoPath.Combine(IoPath.GetTempPath(), "NetLab-Setup-" + SichererName(stand.Tag) + ".exe");
        try
        {
            Hinweis("Der Installer wird geladen.");
            Status(hinweise[0]);
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("NetLab/" + Produkt.Version);
            using var antwort = await http.GetAsync(stand.SetupUrl);
            antwort.EnsureSuccessStatusCode();
            await using (var datei = File.Create(ziel))
                await antwort.Content.CopyToAsync(datei);
            string hash;
            await using (var lese = File.OpenRead(ziel))
                hash = Convert.ToHexString(SHA256.HashData(lese)).ToLowerInvariant();
            if (!hash.Equals(stand.SetupSha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(ziel);
                Hinweis("Die Prüfsumme stimmt nicht. Der Installer wurde gelöscht und nicht gestartet.");
                Status(hinweise[0]);
                return;
            }
            Process.Start(new ProcessStartInfo(ziel) { UseShellExecute = true });
            Hinweis("Der Installer ist geprüft und gestartet. Projekte unter %AppData%\\NetLab bleiben erhalten.");
            Status(hinweise[0]);
            DialogZu();
        }
        catch (Exception ex)
        {
            Hinweis("Der Installer konnte nicht geladen werden: " + ex.Message);
            Status(hinweise.Count == 0 ? "" : hinweise[0]);
        }
    }

    static string SichererName(string tag)
    {
        var rein = new string(tag.Where(char.IsLetterOrDigit).ToArray());
        return string.IsNullOrEmpty(rein) ? "release" : rein;
    }

    void SetzeWellen(bool an)
    {
        wellenAn = an;
        SyncNetz();
    }

    void Hilfe_Click(object sender, RoutedEventArgs e)
    {
        OeffneDialog("Hilfe", Fliesstext(
            $"""
            Geräte aus der linken Liste auf die Fläche ziehen. Verbinden koppelt zwei konkrete Anschlüsse, zum Beispiel Ethernet0 mit Fa0/1. Ein belegter Anschluss oder eine Verbindung eines Anschlusses mit sich selbst wird abgelehnt und begründet.

            Start sendet einen Ping von der gewählten Quelle an die Ziel-IPv4. Die Berechnung ist sofort fertig. Die Paketanzeige spielt danach die echten Schritte ab. Stopp ist nur während dieser Wiedergabe aktiv. Zurücksetzen leert ARP-Cache und MAC-Tabellen, nicht die Konfiguration.

            Das Terminal führt ping, tracert, ipconfig, arp -a, route print, ip addr, ip route, netstat und nslookup nur gegen den simulierten Zustand aus. Es startet kein Windows-Programm.

            Strg+S speichert, Strg+O öffnet, Strg+Z und Strg+Y gehen durch die Stände, Entf löscht, Strg+C kopiert Geräte ohne ihre Kabel, Strg+Mausrad zoomt.

            Version {Produkt.Version} simuliert Ethernet, VLAN, WLAN über einen Access Point, IPv4, IPv6, ARP, ND, ICMP, DHCP, DNS, TCP-Handshake, UDP, NAT und Firewall-Regeln. Nicht simuliert: Spanning Tree, SLAAC, DHCPv6, TLS-Inhalt, FTP-Dateien, Funkverschlüsselung. Glasfaser und WAN leiten wie Ethernet. Der Netzwerkhintergrund lässt sich in den Einstellungen abschalten. Beim Start kann NetLab bei GitHub nach einer neueren Version fragen. Der Installer startet erst nach Bestätigung.
            """));
    }

    void OeffneDialog(string titel, UIElement inhalt)
    {
        DialogTitel.Text = titel;
        DialogInhalt.Children.Clear();
        DialogInhalt.Children.Add(inhalt);
        DialogSchleier.Visibility = Visibility.Visible;
    }

    void DialogZu() => DialogSchleier.Visibility = Visibility.Collapsed;

    void DialogSchliessen_Click(object sender, RoutedEventArgs e) => DialogZu();

    void Schleier_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.OriginalSource == DialogSchleier) DialogZu();
    }

    StackPanel Karte(Panel ziel)
    {
        var stapel = new StackPanel();
        ziel.Children.Add(new Border
        {
            Style = (Style)FindResource("KarteRahmen"),
            Margin = new Thickness(0, 8, 0, 0),
            Child = stapel
        });
        return stapel;
    }

    Button Aktion(string text, RoutedEventHandler click)
    {
        var knopf = new Button { Content = text, Style = (Style)FindResource("AktionsKnopf"), Margin = new Thickness(0, 4, 8, 4) };
        knopf.Click += click;
        return knopf;
    }

    static TextBlock Ueberschrift(string text) => new() { Text = text, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 6) };

    static TextBlock Fliesstext(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) };

    void TheorieEinfuegen(Panel ziel, string theorie)
    {
        var rest = theorie ?? "";
        while (rest.Length > 0)
        {
            var start = rest.IndexOf(Lernausgaben.Anfang, StringComparison.Ordinal);
            if (start < 0)
            {
                ziel.Children.Add(Fliesstext(rest.Trim()));
                return;
            }
            if (start > 0) ziel.Children.Add(Fliesstext(rest[..start].Trim()));
            var von = start + Lernausgaben.Anfang.Length;
            var ende = rest.IndexOf(Lernausgaben.Ende, von, StringComparison.Ordinal);
            var inhalt = ende < 0 ? rest[von..] : rest[von..ende];
            AusgabeKasten(ziel, inhalt.Trim());
            rest = ende < 0 ? "" : rest[(ende + Lernausgaben.Ende.Length)..];
        }
    }

    void AusgabeKasten(Panel ziel, string text)
    {
        ziel.Children.Add(Beschriftung("Deine Ausgabe sollte wie folgt aussehen:"));
        ziel.Children.Add(new Border
        {
            BorderBrush = (Brush)FindResource("Linie"),
            BorderThickness = new Thickness(1),
            Background = (Brush)FindResource("Eingabe"),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 4, 0, 8),
            Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(text) ? "(keine Ausgabe)" : text,
                TextWrapping = TextWrapping.Wrap,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 12
            }
        });
    }
}

public sealed class Lage
{
    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; } = 1440;
    public double Height { get; set; } = 900;
    public bool Maximiert { get; set; }
    public bool Raster { get; set; } = true;
    public bool Animation { get; set; } = true;
    public bool Wellen { get; set; } = true;
    public double Links { get; set; } = 200;
    public double Rechts { get; set; } = 300;
    public double Unten { get; set; } = 340;
    public string Bereich { get; set; } = "werkstatt";
    public bool UpdateBeimStart { get; set; } = true;
    public List<string> Letzte { get; set; } = new();
}

public sealed class Stand
{
    public List<string> Lektionen { get; set; } = new();
    public List<string> Erfolge { get; set; } = new();
    public int PingErfolge { get; set; }
    public int Aufgaben { get; set; }
    public int Subnetze { get; set; }
}
