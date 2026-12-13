using System.Text;

namespace NetLab.Engine;

/// <summary>
/// Datengetriebener Aufgabenkatalog (Kurs/aufgaben.txt). Jede Aufgabe nennt ein Ausgangsnetz mit Störung,
/// prüfbare Ziele als Terminalbefehle mit erwarteter Ausgabe, feste Bedingungen und eine Musterlösung.
/// Die Prüfung läuft gegen die vom Lernenden gebaute Topologie, nicht gegen eine feste Lösung.
/// </summary>
public static class Aufgabenkatalog
{
    sealed class Eintrag
    {
        public string Id = "", Titel = "", Auftrag = "", Hinweis = "", Netz = "", Begruendung = "";
        public int Stufe;
        public List<string> Stoerung = new(), Ziele = new(), Halten = new(), Muster = new();
    }

    static IReadOnlyList<Szenario>? alle;

    public static IReadOnlyList<Szenario> Alle => alle ??= Laden();

    /// <summary>Stufe 1 bis 3 je Aufgaben-ID (ältere Aufgaben s1 bis s10 eingeschlossen).</summary>
    public static int Stufe(string id) => stufen.TryGetValue(id, out var s) ? s : 0;

    static readonly Dictionary<string, int> stufen = new(StringComparer.Ordinal)
    {
        ["s1"] = 1, ["s2"] = 1, ["s3"] = 1, ["s4"] = 2, ["s5"] = 2, ["s6"] = 2, ["s7"] = 2, ["s8"] = 3, ["s9"] = 2, ["s10"] = 3
    };

    public static string ZielText(string zeile) => Ziel(zeile).Befehl;

    static IReadOnlyList<Szenario> Laden()
    {
        var eintraege = Lesen(Kurs.Lies("aufgaben.txt"));
        var liste = new List<Szenario>();
        foreach (var e in eintraege)
        {
            stufen[e.Id] = e.Stufe;
            var eintrag = e;
            liste.Add(new Szenario(e.Id, e.Titel, BauAuftrag(e), e.Hinweis, () => Anfang(eintrag), p => Pruefen(eintrag, p), () => Erwartung(eintrag)));
        }
        return liste;
    }

    static string BauAuftrag(Eintrag e)
    {
        var text = new StringBuilder(e.Auftrag);
        if (e.Halten.Count > 0)
        {
            text.Append("\n\nDas muss so bleiben:");
            foreach (var h in e.Halten) text.Append("\n- ").Append(HaltenText(h));
        }
        text.Append("\n\nDas wird geprüft:");
        foreach (var z in e.Ziele)
        {
            var (geraet, befehl, erwartet) = Ziel(z);
            text.Append("\n- Auf ").Append(geraet).Append(" ").Append(erwartet.StartsWith('!') ? "darf die Ausgabe von „" : "enthält die Ausgabe von „").Append(befehl).Append(erwartet.StartsWith('!') ? "“ nicht den Text „" : "“ den Text „").Append(erwartet.TrimStart('!').Trim()).Append(erwartet.StartsWith('!') ? "“ enthalten." : "“.");
        }
        return text.ToString();
    }

    static string HaltenText(string zeile)
    {
        var t = zeile.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return t[0] switch
        {
            "netz" => t[1] + " bleibt im Netz " + t[2] + ".",
            "getrennt" => t[1] + " und " + t[2] + " bleiben in getrennten Netzen.",
            "geraet" => "Das Gerät " + t[1] + " bleibt erhalten.",
            "kein-konflikt" => "Keine IPv4-Adresse kommt doppelt vor.",
            _ => zeile
        };
    }

    static Projekt Anfang(Eintrag e)
    {
        var p = Kurs.Netz(e.Netz);
        Netzsprache.Anwenden(p, e.Stoerung);
        return p;
    }

    static string Erwartung(Eintrag e)
    {
        var p = Anfang(e);
        Netzsprache.Anwenden(p, e.Muster);
        var z = new Laufzustand();
        var text = new StringBuilder();
        foreach (var ziel in e.Ziele)
        {
            var (geraet, befehl, _) = Ziel(ziel);
            var g = Netzsprache.Geraet(p, geraet);
            if (text.Length > 0) text.Append("\n\n");
            text.Append(geraet).Append("> ").Append(befehl).Append('\n').Append(Terminal.Ausfuehren(p, z, g.Id, befehl).Text);
        }
        return text.ToString();
    }

    /// <summary>Wendet die Musterlösung an. Für Tests und für „Musterlösung ansehen“.</summary>
    public static Projekt Geloest(string id)
    {
        var e = Lesen(Kurs.Lies("aufgaben.txt")).Single(x => x.Id == id);
        var p = Anfang(e);
        Netzsprache.Anwenden(p, e.Muster);
        return p;
    }

    public static IReadOnlyList<string> Loesungsschritte(string id)
    {
        var e = Lesen(Kurs.Lies("aufgaben.txt")).Single(x => x.Id == id);
        var p = Anfang(e);
        return e.Muster.Select(z => Netzsprache.Beschreiben(p, z)).ToList();
    }

    public static string Begruendung(string id)
        => Lesen(Kurs.Lies("aufgaben.txt")).Single(x => x.Id == id).Begruendung;

    static string? Pruefen(Eintrag e, Projekt p)
    {
        foreach (var h in e.Halten)
        {
            var t = h.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            switch (t[0])
            {
                case "geraet":
                    if (p.Geraete.All(g => !g.Name.Equals(t[1], StringComparison.OrdinalIgnoreCase))) return "Das Gerät " + t[1] + " fehlt. Es darf nicht gelöscht oder umbenannt werden.";
                    break;
                case "netz":
                {
                    var g = p.Geraete.FirstOrDefault(x => x.Name.Equals(t[1], StringComparison.OrdinalIgnoreCase));
                    if (g == null) return "Das Gerät " + t[1] + " fehlt.";
                    var teile = t[2].Split('/');
                    var port = g.Schnittstellen.FirstOrDefault(s => s.HatIpv4 && Ipv4.Versuchen(teile[0], out var netz) && Ipv4.ImNetz(Ipv4.Parse(s.Ipv4), netz, int.Parse(teile[1])) && s.Praefix == int.Parse(teile[1]));
                    // Ein Gerät mit DHCP bekommt die Adresse erst durch ipconfig /renew. Bis dahin zählt der Modus.
                    if (port == null && g.Schnittstellen.Any(s => s.Modus == AdressModus.Dhcp)) break;
                    if (port == null) return g.Name + " muss im Netz " + t[2] + " bleiben. Die Aufgabe verlangt getrennte Netze und keine Zusammenlegung.";
                    break;
                }
                case "getrennt":
                {
                    var a = p.Geraete.FirstOrDefault(x => x.Name.Equals(t[1], StringComparison.OrdinalIgnoreCase))?.Schnittstellen.FirstOrDefault(s => s.HatIpv4);
                    var b = p.Geraete.FirstOrDefault(x => x.Name.Equals(t[2], StringComparison.OrdinalIgnoreCase))?.Schnittstellen.FirstOrDefault(s => s.HatIpv4);
                    if (a != null && b != null && Ipv4.ImNetz(Ipv4.Parse(a.Ipv4), Ipv4.Parse(b.Ipv4), Math.Min(a.Praefix, b.Praefix)))
                        return t[1] + " und " + t[2] + " liegen im selben Netz. Die Aufgabe verlangt zwei getrennte Netze.";
                    break;
                }
                case "kein-konflikt":
                    if (Simulator.Konflikte(p).Count > 0) return Simulator.Konflikte(p)[0];
                    break;
            }
        }
        var z = new Laufzustand();
        foreach (var ziel in e.Ziele)
        {
            var (geraet, befehl, erwartet) = Ziel(ziel);
            var g = p.Geraete.FirstOrDefault(x => x.Name.Equals(geraet, StringComparison.OrdinalIgnoreCase));
            if (g == null) return "Das Gerät " + geraet + " fehlt. Es darf nicht gelöscht oder umbenannt werden.";
            var antwort = Terminal.Ausfuehren(p, z, g.Id, befehl).Text;
            var verboten = erwartet.StartsWith('!');
            var gesucht = erwartet.TrimStart('!').Trim();
            var treffer = antwort.Contains(gesucht, StringComparison.OrdinalIgnoreCase);
            if (treffer == verboten)
            {
                var kurz = string.Join('\n', antwort.Split('\n').Take(4));
                return "Auf " + geraet + " liefert „" + befehl + "“ " + (verboten ? "etwas, das nicht vorkommen soll („" + gesucht + "“). Tatsächlich: " : "nicht das Erwartete („" + gesucht + "“). Tatsächlich: ") + "\n" + kurz;
            }
        }
        return null;
    }

    static (string Geraet, string Befehl, string Erwartet) Ziel(string zeile)
    {
        var pfeil = zeile.IndexOf("=>", StringComparison.Ordinal);
        var links = zeile[..pfeil].Trim();
        var teil = links.IndexOf('>');
        return (links[..teil].Trim(), links[(teil + 1)..].Trim(), zeile[(pfeil + 2)..].Trim());
    }

    static List<Eintrag> Lesen(string text)
    {
        var liste = new List<Eintrag>();
        Eintrag? e = null;
        List<string>? ziel = null;
        foreach (var roh in text.Split('\n'))
        {
            var zeile = roh.Trim();
            if (zeile.Length == 0 || zeile.StartsWith('#')) continue;
            if (zeile.StartsWith("=== ", StringComparison.Ordinal))
            {
                var kopf = zeile[4..].Split('|', StringSplitOptions.TrimEntries);
                e = new Eintrag { Id = kopf[0], Stufe = int.Parse(kopf[1]), Titel = kopf[2] };
                liste.Add(e);
                ziel = null;
                continue;
            }
            if (e == null) continue;
            var sep = zeile.IndexOf(':');
            var schluessel = sep > 0 && !zeile.Contains('>') && !zeile.StartsWith("! ") ? zeile[..sep] : "";
            switch (schluessel)
            {
                case "auftrag": e.Auftrag = zeile[(sep + 1)..].Trim(); ziel = null; break;
                case "hinweis": e.Hinweis = zeile[(sep + 1)..].Trim(); ziel = null; break;
                case "grund": e.Begruendung = zeile[(sep + 1)..].Trim(); ziel = null; break;
                case "netz": e.Netz = zeile[(sep + 1)..].Trim(); ziel = null; break;
                case "stoerung": ziel = e.Stoerung; break;
                case "ziele": ziel = e.Ziele; break;
                case "halten": ziel = e.Halten; break;
                case "muster": ziel = e.Muster; break;
                default: ziel?.Add(zeile.StartsWith("! ") ? zeile[2..].Trim() : zeile); break;
            }
        }
        return liste;
    }
}
