namespace NetLab.Engine;

/// <summary>Befehle nur gegen den simulierten Zustand. Nichts davon startet ein Programm des Windows-PCs.</summary>
public static class Terminal
{
    public static TerminalAntwort Ausfuehren(Projekt projekt, Laufzustand zustand, string geraetId, string zeile)
    {
        var teile = (zeile ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (teile.Length == 0) return new TerminalAntwort("", null, null);
        var befehl = teile[0].ToLowerInvariant();
        var geraet = projekt.Finde(geraetId);
        if (geraet == null) return new TerminalAntwort("Dieses Gerät gibt es nicht.", null, null);
        return befehl switch
        {
            "hilfe" or "help" or "?" => new TerminalAntwort(Hilfe(), null, null),
            "ping" => Ping(projekt, zustand, geraet, teile),
            "tracert" or "traceroute" => Tracert(projekt, zustand, geraet, teile),
            "ipconfig" => Ipconfig(geraet, teile),
            "arp" => Arp(zustand, geraet, teile),
            "route" => Route(geraet, teile),
            "ip" => Ip(geraet, teile),
            "netstat" => new TerminalAntwort("Keine Verbindungen.\nTCP-Sitzungen werden in Version 0.1.0 nicht simuliert. Die Ausgabe ist deshalb leer und nicht erfunden.", null, null),
            "nslookup" => new TerminalAntwort("DNS wird in Version 0.1.0 nicht simuliert. Ein Hostname kann hier nicht aufgelöst werden.", null, null),
            _ => new TerminalAntwort("Unbekannter Befehl. „hilfe“ zeigt, was diese Version kann.", null, null)
        };
    }

    public static string Hilfe() =>
        """
        Befehle in Version 0.1.0, alle nur in der Simulation:
          ping <IPv4>
          tracert <IPv4>     traceroute <IPv4>
          ipconfig           ipconfig /all
          ipconfig /release  ipconfig /renew
          arp -a
          route print
          ip addr            ip route
          netstat            nslookup
        DHCP, DNS, TCP-Sitzungen, VLAN, NAT und Firewall sind in dieser Version nicht simuliert.
        """;

    static TerminalAntwort Ping(Projekt projekt, Laufzustand zustand, Geraet geraet, string[] teile)
    {
        if (teile.Length < 2) return new TerminalAntwort("Verwendung: ping <IPv4>", null, null);
        var ergebnis = Simulator.Ping(projekt, zustand, geraet.Id, teile[1]);
        var text = "Ping wird ausgeführt für " + teile[1] + ":\n" + string.Join("\n", ergebnis.Antworten)
            + "\nPakete: Gesendet = " + ergebnis.Gesendet + ", Empfangen = " + ergebnis.Empfangen
            + ", Verlust = " + ergebnis.VerlustProzent + "%";
        return new TerminalAntwort(text, ergebnis, null);
    }

    static TerminalAntwort Tracert(Projekt projekt, Laufzustand zustand, Geraet geraet, string[] teile)
    {
        if (teile.Length < 2) return new TerminalAntwort("Verwendung: tracert <IPv4>", null, null);
        var ergebnis = Simulator.Tracert(projekt, zustand, geraet.Id, teile[1]);
        var text = "Verfolgung zu " + teile[1] + ":\n" + (ergebnis.Zeilen.Count == 0 ? ergebnis.Grund : string.Join("\n", ergebnis.Zeilen));
        if (!ergebnis.Erfolgreich && ergebnis.Zeilen.Count > 0 && ergebnis.Grund != null)
            text += "\n" + ergebnis.Grund;
        return new TerminalAntwort(text, null, ergebnis);
    }

    static TerminalAntwort Ipconfig(Geraet geraet, string[] teile)
    {
        var schalter = teile.Length > 1 ? teile[1].ToLowerInvariant() : "";
        if (schalter is "/release" or "/renew")
        {
            var dhcpPorts = geraet.Schnittstellen.Where(s => s.Modus == AdressModus.Dhcp).ToList();
            if (dhcpPorts.Count == 0)
                return new TerminalAntwort("Die Adressen sind statisch konfiguriert. /release und /renew ändern daran nichts.", null, null);
            if (schalter == "/release")
            {
                foreach (var s in dhcpPorts) s.Ipv4 = "";
                return new TerminalAntwort("DHCP-Lease freigegeben. Die IPv4-Adresse wurde entfernt. Ein DHCP-Server wird in Version 0.1.0 nicht simuliert, deshalb kommt keine neue Adresse.", null, null);
            }
            return new TerminalAntwort("DHCP-Erneuerung nicht möglich. Ein DHCP-Server wird in Version 0.1.0 nicht simuliert. Die statische Adresse, falls noch vorhanden, bleibt unverändert.", null, null);
        }
        var zeilen = new List<string> { "Windows-IP-Konfiguration (Simulation)", "", "Gerät: " + geraet.Name };
        foreach (var s in geraet.Schnittstellen)
        {
            zeilen.Add("");
            zeilen.Add(s.Name);
            if (schalter == "/all") zeilen.Add("  Physische Adresse: " + s.Mac);
            zeilen.Add("  Status: " + (s.Aktiv ? "Aktiv" : "Deaktiviert"));
            zeilen.Add("  Modus: " + (s.Modus == AdressModus.Dhcp ? "DHCP" : "Statisch"));
            zeilen.Add("  IPv4-Adresse: " + (s.HatIpv4 ? s.Ipv4 : "keine"));
            if (s.HatIpv4) zeilen.Add("  Subnetzmaske: " + Ipv4.MaskenText(s.Praefix) + "  /" + s.Praefix);
            zeilen.Add("  Standardgateway: " + (string.IsNullOrWhiteSpace(s.Gateway) ? "keines" : s.Gateway));
        }
        return new TerminalAntwort(string.Join("\n", zeilen), null, null);
    }

    static TerminalAntwort Arp(Laufzustand zustand, Geraet geraet, string[] teile)
    {
        if (teile.Length < 2 || teile[1] != "-a")
            return new TerminalAntwort("Verwendung: arp -a", null, null);
        if (!zustand.Arp.TryGetValue(geraet.Id, out var cache) || cache.Count == 0)
            return new TerminalAntwort("Keine ARP-Einträge. Ein Ping ins Netz füllt die Tabelle.", null, null);
        var zeilen = cache.OrderBy(e => e.Key).Select(e => e.Key + "    " + e.Value + "    dynamisch");
        return new TerminalAntwort(string.Join("\n", zeilen), null, null);
    }

    static TerminalAntwort Route(Geraet geraet, string[] teile)
    {
        if (teile.Length < 2 || teile[1].ToLowerInvariant() != "print")
            return new TerminalAntwort("Verwendung: route print", null, null);
        return new TerminalAntwort(Routentext(geraet), null, null);
    }

    static TerminalAntwort Ip(Geraet geraet, string[] teile)
    {
        if (teile.Length < 2) return new TerminalAntwort("Verwendung: ip addr  oder  ip route", null, null);
        if (teile[1] is "addr" or "address")
            return new TerminalAntwort(string.Join("\n", geraet.Schnittstellen.Select(s =>
                s.Name + ": " + (s.HatIpv4 ? s.Ipv4 + "/" + s.Praefix : "keine Adresse") + "  " + s.Mac + (s.Aktiv ? "" : "  down"))), null, null);
        if (teile[1] == "route")
            return new TerminalAntwort(Routentext(geraet), null, null);
        return new TerminalAntwort("Nur „ip addr“ und „ip route“ sind in dieser Version umgesetzt.", null, null);
    }

    static string Routentext(Geraet geraet)
    {
        var zeilen = new List<string> { "Netzwerkziel        Präfix  Schnittstelle / Hop" };
        foreach (var s in geraet.Schnittstellen.Where(s => s.HatIpv4 && Ipv4.Versuchen(s.Ipv4, out _)))
        {
            var ip = Ipv4.Parse(s.Ipv4);
            zeilen.Add(Ipv4.Netz(ip, s.Praefix).Text.PadRight(20) + ("/" + s.Praefix).PadRight(8) + s.Name + "  verbunden");
        }
        foreach (var route in geraet.Routen)
            zeilen.Add((route.Netz + "").PadRight(20) + ("/" + route.Praefix).PadRight(8) + route.NaechsterHop);
        if (!string.IsNullOrWhiteSpace(geraet.Schnittstellen.FirstOrDefault()?.Gateway))
            zeilen.Add("0.0.0.0".PadRight(20) + "/0".PadRight(8) + geraet.Schnittstellen[0].Gateway);
        return string.Join("\n", zeilen);
    }
}

public sealed record TerminalAntwort(string Text, PingErgebnis? Ping, TracertErgebnis? Tracert);
