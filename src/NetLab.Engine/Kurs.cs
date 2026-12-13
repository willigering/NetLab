using System.Reflection;
using System.Text;

namespace NetLab.Engine;

/// <summary>Ein Arbeitsschritt in einem Beispiel: entweder eine Änderung am Netz oder ein Terminalbefehl.</summary>
public sealed record BeispielSchritt(string? Aenderung, string? Geraet, string? Befehl, string? Ausgabe, string? Erwartet);

/// <summary>Ein Textstück einer Lektion oder ein Beispiel mit Netz.</summary>
public sealed record Abschnitt(string? Text, string? Netz, IReadOnlyList<string> Zeilen);

public static class Kurs
{
    static IReadOnlyDictionary<string, IReadOnlyList<string>>? netze;

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Netze => netze ??= LadeNetze(Lies("netze.txt"));

    public static Projekt Netz(string name)
    {
        if (!Netze.TryGetValue(name, out var zeilen))
            throw new FormatException("Unbekanntes Beispielnetz " + name + ".");
        var projekt = new Projekt { Name = name };
        Netzsprache.Anwenden(projekt, zeilen);
        return projekt;
    }

    public static string Lies(string datei)
    {
        using var strom = Assembly.GetExecutingAssembly().GetManifestResourceStream("NetLab.Engine.Kurs." + datei)
            ?? throw new InvalidOperationException("Kursdatei fehlt: " + datei);
        using var leser = new StreamReader(strom, Encoding.UTF8);
        return leser.ReadToEnd().Replace("\r\n", "\n");
    }

    static IReadOnlyDictionary<string, IReadOnlyList<string>> LadeNetze(string text)
    {
        var ergebnis = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        List<string>? aktuell = null;
        foreach (var roh in text.Split('\n'))
        {
            var zeile = roh.Trim();
            if (zeile.Length == 0 || zeile.StartsWith('#')) continue;
            if (zeile.StartsWith("=== ", StringComparison.Ordinal))
            {
                var kopf = zeile[4..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                aktuell = new List<string>();
                // „=== name aus basis“ übernimmt zuerst alle Zeilen eines früheren Netzes.
                if (kopf.Length > 2 && kopf[1] == "aus") aktuell.AddRange(ergebnis[kopf[2]]);
                ergebnis[kopf[0]] = aktuell;
            }
            else aktuell?.Add(zeile);
        }
        return ergebnis;
    }

    /// <summary>Teilt eine Lektion in Textstücke und Beispiele (```netz name … ```).</summary>
    public static IReadOnlyList<Abschnitt> Abschnitte(string markdown)
    {
        var liste = new List<Abschnitt>();
        var text = new StringBuilder();
        var zeilen = markdown.Split('\n');
        for (var i = 0; i < zeilen.Length; i++)
        {
            if (!zeilen[i].StartsWith("```netz ", StringComparison.Ordinal))
            {
                text.Append(zeilen[i]).Append('\n');
                continue;
            }
            if (text.ToString().Trim().Length > 0) liste.Add(new Abschnitt(text.ToString().Trim('\n'), null, Array.Empty<string>()));
            text.Clear();
            var name = zeilen[i][8..].Trim();
            var block = new List<string>();
            for (i++; i < zeilen.Length && !zeilen[i].StartsWith("```", StringComparison.Ordinal); i++)
                if (zeilen[i].Trim().Length > 0) block.Add(zeilen[i].Trim());
            liste.Add(new Abschnitt(null, name, block));
        }
        if (text.ToString().Trim().Length > 0) liste.Add(new Abschnitt(text.ToString().Trim('\n'), null, Array.Empty<string>()));
        return liste;
    }

    /// <summary>Führt ein Beispiel wirklich in der Simulation aus. Die Ausgaben stammen nie aus dem Lektionstext.</summary>
    public static IReadOnlyList<BeispielSchritt> Ausfuehren(string netz, IReadOnlyList<string> zeilen)
    {
        var projekt = Netz(netz);
        var zustand = new Laufzustand();
        var schritte = new List<BeispielSchritt>();
        foreach (var zeile in zeilen)
        {
            if (zeile.StartsWith("! ", StringComparison.Ordinal))
            {
                var aenderung = zeile[2..].Trim();
                if (aenderung == "leeren")
                {
                    zustand.Leeren();
                    schritte.Add(new BeispielSchritt("ARP-Cache und MAC-Tabellen werden geleert.", null, null, null, null));
                    continue;
                }
                schritte.Add(new BeispielSchritt(Netzsprache.Beschreiben(projekt, aenderung), null, null, null, null));
                Netzsprache.Anwenden(projekt, aenderung);
                zustand.Leeren();
                continue;
            }
            var pfeil = zeile.IndexOf("=>", StringComparison.Ordinal);
            var erwartet = pfeil >= 0 ? zeile[(pfeil + 2)..].Trim() : null;
            var rest = pfeil >= 0 ? zeile[..pfeil].Trim() : zeile;
            var teil = rest.IndexOf('>');
            var geraet = Netzsprache.Geraet(projekt, rest[..teil].Trim());
            var befehl = rest[(teil + 1)..].Trim();
            var antwort = Terminal.Ausfuehren(projekt, zustand, geraet.Id, befehl);
            schritte.Add(new BeispielSchritt(null, geraet.Name, befehl, antwort.Text, erwartet));
        }
        return schritte;
    }

    /// <summary>Anschluss- und Adresstabelle eines Netzes als Markdown.</summary>
    public static string Steckbrief(Projekt projekt)
    {
        var text = new StringBuilder("| Gerät | Anschluss | Verbunden mit | Konfiguration |\n|---|---|---|---|\n");
        foreach (var g in projekt.Geraete.Where(g => !g.IstSwitch))
        {
            foreach (var s in g.Schnittstellen)
            {
                var kabel = projekt.BelegterPort(g.Id, s.Name);
                var teile = new List<string>();
                if (s.Modus == AdressModus.Dhcp) teile.Add("DHCP");
                if (s.HatIpv4) teile.Add(s.Ipv4 + "/" + s.Praefix);
                if (!string.IsNullOrWhiteSpace(s.Gateway)) teile.Add("Gateway " + s.Gateway);
                if (!string.IsNullOrWhiteSpace(s.Dns)) teile.Add("DNS " + s.Dns);
                if (s.HatIpv6) teile.Add(s.Ipv6 + "/" + s.Ipv6Praefix);
                if (!s.Aktiv) teile.Add("deaktiviert");
                if (kabel == null && teile.Count == 0) continue;
                text.Append("| ").Append(g.Name).Append(" | ").Append(s.Name).Append(" | ")
                    .Append(Gegenstelle(projekt, g, kabel)).Append(" | ").Append(teile.Count == 0 ? "keine Adresse" : string.Join(", ", teile)).Append(" |\n");
            }
            if (g.Dhcp != null) Zusatz(text, g, "DHCP-Pool " + g.Dhcp.Start + " bis " + g.Dhcp.Ende + ", VLAN " + g.Dhcp.Vlan);
            foreach (var e in g.DnsEintraege) Zusatz(text, g, "DNS-Eintrag " + e.Name + " → " + e.Adresse);
            foreach (var r in g.Routen) Zusatz(text, g, "Route " + r.Netz + "/" + r.Praefix + " über " + r.NaechsterHop);
            if (g.NatAktiv) Zusatz(text, g, "NAT, außen " + g.NatAussen);
            var dienste = new[] { g.Http ? "HTTP" : null, g.Https ? "HTTPS" : null, g.Ftp ? "FTP" : null }.Where(d => d != null).ToList();
            if (dienste.Count > 0) Zusatz(text, g, "Dienste: " + string.Join(", ", dienste));
            foreach (var f in g.Filter)
                Zusatz(text, g, "Regel: " + f.Aktion.ToString().ToLowerInvariant() + " " + f.Transport + " von " + (f.QuellNetz == "" ? "alle" : f.QuellNetz + "/" + f.QuellPraefix)
                    + " nach " + (f.ZielNetz == "" ? "alle" : f.ZielNetz + "/" + f.ZielPraefix) + (f.ZielPort > 0 ? " Port " + f.ZielPort : ""));
        }
        foreach (var sw in projekt.Geraete.Where(g => g.IstSwitch))
            foreach (var s in sw.Schnittstellen)
            {
                var kabel = projekt.BelegterPort(sw.Id, s.Name);
                if (kabel == null) continue;
                var modus = s.VlanModus == PortModus.Trunk
                    ? "Trunk, VLANs " + (s.ErlaubteVlans == "" ? "alle" : s.ErlaubteVlans)
                    : "Access, VLAN " + s.Vlan;
                if (!s.Aktiv) modus += ", deaktiviert";
                text.Append("| ").Append(sw.Name).Append(" | ").Append(s.Name).Append(" | ").Append(Gegenstelle(projekt, sw, kabel)).Append(" | ").Append(modus).Append(" |\n");
            }
        return text.ToString().TrimEnd('\n');
    }

    static void Zusatz(StringBuilder text, Geraet g, string wert) => text.Append("| ").Append(g.Name).Append(" |  |  | ").Append(wert).Append(" |\n");

    static string Gegenstelle(Projekt p, Geraet g, Kabel? kabel)
    {
        if (kabel == null) return "nichts";
        var (id, port) = kabel.AndereSeite(g.Id);
        var zustand = kabel.Zustand == KabelZustand.Aktiv ? "" : " (" + kabel.Zustand.ToString().ToLowerInvariant() + ")";
        return (p.Finde(id)?.Name ?? "?") + " " + port + zustand;
    }
}
