using System.Globalization;

namespace NetLab.Engine;

/// <summary>
/// Kurze, lesbare Zeilen, mit denen Beispielnetze, Störungen und Musterlösungen beschrieben werden.
/// Lektionen, Aufgaben und Tests benutzen dieselben Zeilen gegen dieselbe Simulation.
/// </summary>
public static class Netzsprache
{
    public static void Anwenden(Projekt projekt, IEnumerable<string> zeilen)
    {
        foreach (var zeile in zeilen)
            Anwenden(projekt, zeile);
    }

    public static void Anwenden(Projekt projekt, string zeile)
    {
        var t = Teile(zeile);
        if (t.Length == 0) return;
        switch (t[0])
        {
            case "geraet":
            {
                var neu = projekt.Hinzufuegen(Art(t[1]), Zahl(t[3]), Zahl(t[4]));
                neu.Name = t[2];
                return;
            }
            case "kabel":
            {
                // kabel A [Port] B [Port]
                var i = 1;
                var a = Geraet(projekt, t[i++]);
                var portA = i < t.Length && a.Port(t[i]) != null ? t[i++] : FreierPort(projekt, a);
                var b = Geraet(projekt, t[i++]);
                var portB = i < t.Length && b.Port(t[i]) != null ? t[i++] : FreierPort(projekt, b);
                var fehler = projekt.Verbinden(a.Id, portA, b.Id, portB);
                if (fehler != null) throw new FormatException(zeile + ": " + fehler);
                return;
            }
            case "trennen":
            {
                var g = Geraet(projekt, t[1]);
                projekt.Kabel.RemoveAll(k => k.GeraetA == g.Id && (t.Length < 3 || k.PortA == t[2]) || k.GeraetB == g.Id && (t.Length < 3 || k.PortB == t[2]));
                return;
            }
            case "leitung":
            {
                // leitung Gerät [Port] aktiv|unterbrochen|deaktiviert
                var g = Geraet(projekt, t[1]);
                var port = t.Length > 3 ? t[2] : null;
                var kabel = projekt.Kabel.FirstOrDefault(k => k.GeraetA == g.Id && (port == null || k.PortA == port) || k.GeraetB == g.Id && (port == null || k.PortB == port))
                    ?? throw new FormatException(zeile + ": kein Kabel");
                kabel.Zustand = Enum.Parse<KabelZustand>(t[^1], ignoreCase: true);
                return;
            }
            case "port":
            {
                // port Gerät Anschluss an|aus
                Port(Geraet(projekt, t[1]), t[2]).Aktiv = t[3] == "an";
                return;
            }
            case "ip":
            {
                var (_, port, wert) = GeraetPortWert(projekt, t);
                if (wert == "keine") { port.Ipv4 = ""; return; }
                var teile = wert.Split('/');
                port.Modus = AdressModus.Statisch;
                port.Ipv4 = teile[0];
                port.Praefix = teile.Length > 1 ? (int)Zahl(teile[1]) : 24;
                return;
            }
            case "ip6":
            {
                var (_, port, wert) = GeraetPortWert(projekt, t);
                var teile = wert.Split('/');
                port.Ipv6 = teile[0];
                port.Ipv6Praefix = teile.Length > 1 ? (int)Zahl(teile[1]) : 64;
                return;
            }
            case "gateway":
            {
                var (_, port, wert) = GeraetPortWert(projekt, t);
                port.Gateway = wert == "keines" ? "" : wert;
                return;
            }
            case "gateway6":
            {
                var (_, port, wert) = GeraetPortWert(projekt, t);
                port.Gateway6 = wert == "keines" ? "" : wert;
                return;
            }
            case "dns":
            {
                var (_, port, wert) = GeraetPortWert(projekt, t);
                port.Dns = wert == "keiner" ? "" : wert;
                return;
            }
            case "dhcp-client":
            {
                var port = Geraet(projekt, t[1]).Schnittstellen[0];
                port.Modus = AdressModus.Dhcp;
                port.Ipv4 = "";
                port.Gateway = "";
                port.Dns = "";
                return;
            }
            case "dhcp-pool":
            {
                // dhcp-pool Server Start Ende Präfix Gateway DNS [VLAN]
                var g = Geraet(projekt, t[1]);
                if (t[2] == "aus") { g.Dhcp = null; return; }
                var praefix = (int)Zahl(t[4].TrimStart('/'));
                g.Dhcp = new DhcpPool
                {
                    Start = t[2], Ende = t[3], Praefix = praefix,
                    Netz = Ipv4.Netz(Ipv4.Parse(t[2]), praefix).Text,
                    Gateway = t.Length > 5 && t[5] != "-" ? t[5] : "",
                    Dns = t.Length > 6 && t[6] != "-" ? t[6] : "",
                    Vlan = t.Length > 7 ? (int)Zahl(t[7]) : 1
                };
                return;
            }
            case "dns-eintrag":
            {
                var g = Geraet(projekt, t[1]);
                g.DnsEintraege.RemoveAll(e => e.Name.Equals(t[2], StringComparison.OrdinalIgnoreCase));
                if (t[3] != "weg") g.DnsEintraege.Add(new DnsEintrag { Name = t[2], Adresse = t[3] });
                return;
            }
            case "dienst":
            {
                var g = Geraet(projekt, t[1]);
                var an = t[3] == "an";
                switch (t[2])
                {
                    case "http": g.Http = an; break;
                    case "https": g.Https = an; break;
                    case "ftp": g.Ftp = an; break;
                    default: throw new FormatException(zeile + ": unbekannter Dienst");
                }
                return;
            }
            case "vlan":
            {
                // vlan Switch Anschluss Nummer
                var port = Port(Geraet(projekt, t[1]), t[2]);
                port.VlanModus = PortModus.Access;
                port.Vlan = (int)Zahl(t[3]);
                return;
            }
            case "trunk":
            {
                // trunk Switch Anschluss [Liste]
                var port = Port(Geraet(projekt, t[1]), t[2]);
                port.VlanModus = PortModus.Trunk;
                port.ErlaubteVlans = t.Length > 3 && t[3] != "alle" ? t[3] : "";
                return;
            }
            case "route":
            {
                // route Router Netz/Präfix Hop   |   route Router weg Netz/Präfix
                var g = Geraet(projekt, t[1]);
                if (t[2] == "weg")
                {
                    var weg = t[3].Split('/');
                    g.Routen.RemoveAll(r => r.Netz == weg[0] && r.Praefix == (int)Zahl(weg[1]));
                    return;
                }
                var ziel = t[2].Split('/');
                var praefix = (int)Zahl(ziel[1]);
                g.Routen.RemoveAll(r => r.Netz == ziel[0] && r.Praefix == praefix);
                g.Routen.Add(new Route { Netz = ziel[0], Praefix = praefix, NaechsterHop = t[3] });
                return;
            }
            case "nat":
            {
                var g = Geraet(projekt, t[1]);
                g.NatAktiv = t[2] != "aus";
                g.NatAussen = t[2] == "aus" ? "" : t[2];
                return;
            }
            case "regel":
            {
                // regel Gerät erlauben|verbieten beliebig|icmp|tcp|udp Quelle Ziel [Zielport]
                var g = Geraet(projekt, t[1]);
                if (t[2] == "leeren") { g.Filter.Clear(); return; }
                var regel = new FilterRegel
                {
                    Aktion = Enum.Parse<FilterAktion>(t[2], ignoreCase: true),
                    Transport = Enum.Parse<TransportArt>(t[3], ignoreCase: true),
                    ZielPort = t.Length > 6 ? (int)Zahl(t[6]) : 0
                };
                (regel.QuellNetz, regel.QuellPraefix) = Netz(t[4]);
                (regel.ZielNetz, regel.ZielPraefix) = Netz(t[5]);
                g.Filter.Add(regel);
                return;
            }
            default:
                throw new FormatException("Unbekannte Netzzeile: " + zeile);
        }
    }

    /// <summary>Die Zeile als deutscher Arbeitsschritt, für Musterlösungen und Änderungen in Beispielen.</summary>
    public static string Beschreiben(Projekt projekt, string zeile)
    {
        var t = Teile(zeile);
        if (t.Length == 0) return "";
        string PortName(int ohne) => t.Length > ohne ? " an " + t[2] : "";
        return t[0] switch
        {
            "geraet" => "Lege ein Gerät der Art " + ArtName(Art(t[1])) + " mit dem Namen " + t[2] + " auf die Fläche.",
            "kabel" => "Verbinde " + string.Join(" ", t.Skip(1)) + " mit einem Kabel.",
            "trennen" => "Entferne das Kabel an " + t[1] + (t.Length > 2 ? " " + t[2] : "") + ".",
            "leitung" => "Setze die Leitung an " + t[1] + (t.Length > 3 ? " " + t[2] : "") + " auf den Zustand „" + t[^1] + "“.",
            "port" => (t[3] == "an" ? "Aktiviere" : "Deaktiviere") + " den Anschluss " + t[2] + " an " + t[1] + ".",
            "ip" => "Trage bei " + t[1] + PortName(3) + " die IPv4-Adresse " + t[^1] + " ein.",
            "ip6" => "Trage bei " + t[1] + PortName(3) + " die IPv6-Adresse " + t[^1] + " ein.",
            "gateway" => "Setze bei " + t[1] + PortName(3) + " das Standardgateway auf " + t[^1] + ".",
            "gateway6" => "Setze bei " + t[1] + PortName(3) + " das IPv6-Gateway auf " + t[^1] + ".",
            "dns" => "Trage bei " + t[1] + PortName(3) + " den DNS-Server " + t[^1] + " ein.",
            "dhcp-client" => "Stelle " + t[1] + " auf den Adressmodus DHCP.",
            "dhcp-pool" => t[2] == "aus"
                ? "Schalte den DHCP-Dienst an " + t[1] + " aus."
                : "Richte an " + t[1] + " den DHCP-Pool " + t[2] + " bis " + t[3] + " mit /" + t[4].TrimStart('/')
                    + (t.Length > 5 && t[5] != "-" ? ", Gateway " + t[5] : "")
                    + (t.Length > 6 && t[6] != "-" ? ", DNS " + t[6] : "")
                    + ", VLAN " + (t.Length > 7 ? t[7] : "1") + " ein.",
            "dns-eintrag" => t[3] == "weg"
                ? "Entferne an " + t[1] + " den DNS-Eintrag " + t[2] + "."
                : "Lege an " + t[1] + " den DNS-Eintrag " + t[2] + " mit der Adresse " + t[3] + " an.",
            "dienst" => "Schalte an " + t[1] + " den Dienst " + t[2].ToUpperInvariant() + (t[3] == "an" ? " ein." : " aus."),
            "vlan" => "Setze an " + t[1] + " den Anschluss " + t[2] + " als Access-Port in VLAN " + t[3] + ".",
            "trunk" => "Stelle an " + t[1] + " den Anschluss " + t[2] + " auf Trunk"
                + (t.Length > 3 && t[3] != "alle" ? " mit den VLANs " + t[3] : " mit allen VLANs") + ".",
            "route" => t[2] == "weg"
                ? "Entferne an " + t[1] + " die Route " + t[3] + "."
                : "Lege an " + t[1] + " die Route " + t[2] + " über den nächsten Hop " + t[3] + " an.",
            "nat" => t[2] == "aus" ? "Schalte NAT an " + t[1] + " aus." : "Schalte NAT an " + t[1] + " ein, Außenschnittstelle " + t[2] + ".",
            "regel" => t[2] == "leeren"
                ? "Entferne alle Filterregeln an " + t[1] + "."
                : "Füge an " + t[1] + " die Regel hinzu: " + t[2] + ", " + t[3].ToUpperInvariant() + ", Quelle " + t[4] + ", Ziel " + t[5]
                    + (t.Length > 6 ? ", Zielport " + t[6] : "") + ".",
            _ => zeile
        };
    }

    public static string ArtName(GeraeteArt art) => art switch
    {
        GeraeteArt.Pc => "PC",
        GeraeteArt.AccessPoint => "Access Point",
        GeraeteArt.Internet => "Internet/WAN",
        _ => art.ToString()
    };

    public static Geraet Geraet(Projekt projekt, string name)
        => projekt.Geraete.FirstOrDefault(g => g.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
           ?? throw new FormatException("Kein Gerät mit dem Namen " + name + ".");

    static string[] Teile(string zeile) => (zeile ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    static double Zahl(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    static GeraeteArt Art(string text) => Enum.Parse<GeraeteArt>(text, ignoreCase: true);

    static (string, int) Netz(string text)
    {
        if (text == "alle") return ("", 0);
        var teile = text.Split('/');
        return (teile[0], teile.Length > 1 ? (int)Zahl(teile[1]) : 32);
    }

    static Schnittstelle Port(Geraet g, string name)
        => g.Port(name) ?? throw new FormatException(g.Name + " hat keinen Anschluss " + name + ".");

    static (Geraet, Schnittstelle, string) GeraetPortWert(Projekt projekt, string[] t)
    {
        var g = Geraet(projekt, t[1]);
        return t.Length > 3 ? (g, Port(g, t[2]), t[3]) : (g, g.Schnittstellen[0], t[2]);
    }

    static string FreierPort(Projekt projekt, Geraet g)
        => g.Schnittstellen.FirstOrDefault(s => projekt.BelegterPort(g.Id, s.Name) == null)?.Name
           ?? throw new FormatException(g.Name + " hat keinen freien Anschluss.");
}
