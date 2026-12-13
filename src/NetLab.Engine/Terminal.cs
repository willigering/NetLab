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
            "ipconfig" => Ipconfig(projekt, zustand, geraet, teile),
            "arp" => Arp(zustand, geraet, teile),
            "route" => Route(geraet, teile),
            "ip" => Ip(geraet, teile),
            "netstat" => Netstat(zustand, geraet),
            "nslookup" => Nslookup(projekt, zustand, geraet, teile),
            "ping6" => Ping6(projekt, zustand, geraet, teile),
            "mac" => Mac(projekt, zustand, geraet),
            "show" when teile.Length > 2 && teile[1].Equals("mac", StringComparison.OrdinalIgnoreCase) => Mac(projekt, zustand, geraet),
            "telnet" => Telnet(projekt, zustand, geraet, teile),
            _ => new TerminalAntwort("Unbekannter Befehl. „hilfe“ zeigt, was diese Version kann.", null, null)
        };
    }

    public static string Hilfe() =>
        """
        Befehle dieser Version, alle nur in der Simulation:
          ping <IPv4>        ping6 <IPv6>
          tracert <IPv4>     traceroute <IPv4>
          ipconfig           ipconfig /all
          ipconfig /release  ipconfig /renew
          arp -a
          route print
          ip addr            ip route
          netstat
          nslookup <name>
          telnet <IPv4> <Port>    prüft, ob ein TCP-Port antwortet
          mac -a                  MAC-Tabelle, nur an Switch und Access Point
        DHCP vergibt nur eine Adresse, wenn ein Server im selben VLAN antwortet.
        DNS antwortet nur mit einem eingetragenen Namen. SLAAC, DHCPv6, TLS-Inhalt und FTP-Dateien werden nicht simuliert.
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

    static TerminalAntwort Ipconfig(Projekt projekt, Laufzustand zustand, Geraet geraet, string[] teile)
    {
        var schalter = teile.Length > 1 ? teile[1].ToLowerInvariant() : "";
        if (schalter is "/release" or "/renew")
        {
            var dhcpPorts = geraet.Schnittstellen.Where(s => s.Modus == AdressModus.Dhcp).ToList();
            if (dhcpPorts.Count == 0)
                return new TerminalAntwort("Die Adressen sind statisch konfiguriert. /release und /renew ändern daran nichts.", null, null);
            if (schalter == "/release")
            {
                foreach (var s in dhcpPorts)
                {
                    s.Ipv4 = "";
                    s.Gateway = "";
                    s.Dns = "";
                }
                return new TerminalAntwort("DHCP-Lease freigegeben. Die IPv4-Adresse wurde entfernt.", null, null);
            }
            var antwort = Simulator.Dhcp(projekt, zustand, geraet.Id);
            return new TerminalAntwort(antwort.Text, null, null);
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
            zeilen.Add("  IPv6-Adresse: " + (s.HatIpv6 ? s.Ipv6 + "/" + s.Ipv6Praefix : "keine"));
            zeilen.Add("  DNS-Server: " + (string.IsNullOrWhiteSpace(s.Dns) ? "keiner" : s.Dns));
            if (s.Vlan > 0) zeilen.Add("  VLAN: " + s.Vlan + (s.VlanModus == PortModus.Trunk ? " Trunk" : " Access"));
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
        return new TerminalAntwort("Nur „ip addr“ und „ip route“ sind umgesetzt.", null, null);
    }

    static TerminalAntwort Netstat(Laufzustand zustand, Geraet geraet)
    {
        var liste = zustand.Sitzungen.Where(s => s.GeraetId == geraet.Id).ToList();
        if (liste.Count == 0)
            return new TerminalAntwort("Keine TCP-Sitzungen. Ein Handshake entsteht nur, wenn der Zielport wirklich abgehört wird.", null, null);
        var zeilen = liste.Select(s => s.Protokoll + "  " + s.LokalIp + ":" + s.LokalPort + "  " + s.FernIp + ":" + s.FernPort + "  " + s.Zustand);
        return new TerminalAntwort(string.Join("\n", zeilen), null, null);
    }

    static TerminalAntwort Nslookup(Projekt projekt, Laufzustand zustand, Geraet geraet, string[] teile)
    {
        if (teile.Length < 2) return new TerminalAntwort("Verwendung: nslookup <name>", null, null);
        var ergebnis = Simulator.Dns(projekt, zustand, geraet.Id, teile[1]);
        return new TerminalAntwort(ergebnis.Text, null, null);
    }

    static TerminalAntwort Ping6(Projekt projekt, Laufzustand zustand, Geraet geraet, string[] teile)
    {
        if (teile.Length < 2) return new TerminalAntwort("Verwendung: ping6 <IPv6>", null, null);
        var ergebnis = Simulator.Ping6(projekt, zustand, geraet.Id, teile[1]);
        var text = "Ping6 wird ausgeführt für " + teile[1] + ":\n" + string.Join("\n", ergebnis.Antworten);
        return new TerminalAntwort(text, ergebnis, null);
    }

    static TerminalAntwort Mac(Projekt projekt, Laufzustand zustand, Geraet geraet)
    {
        if (!geraet.IstSwitch)
            return new TerminalAntwort("Eine MAC-Tabelle führen nur Switch und Access Point.", null, null);
        if (!zustand.MacTabellen.TryGetValue(geraet.Id, out var tabelle) || tabelle.Count == 0)
            return new TerminalAntwort("Die MAC-Tabelle ist leer. Erst ein Rahmen, der hier ankommt, wird gelernt.", null, null);
        var zeilen = new List<string> { "VLAN  MAC-Adresse        Anschluss  Gerät dahinter" };
        foreach (var eintrag in tabelle.OrderBy(e => e.Key.Split('|')[0]).ThenBy(e => e.Value, StringComparer.OrdinalIgnoreCase).ThenBy(e => e.Key))
        {
            var teile = eintrag.Key.Split('|');
            var besitzer = projekt.Geraete.FirstOrDefault(g => g.Schnittstellen.Any(s => s.Mac.Equals(teile[1], StringComparison.OrdinalIgnoreCase)));
            zeilen.Add(teile[0].PadRight(6) + teile[1].PadRight(19) + eintrag.Value.PadRight(11) + (besitzer?.Name ?? "unbekannt"));
        }
        return new TerminalAntwort(string.Join("\n", zeilen), null, null);
    }

    static TerminalAntwort Telnet(Projekt projekt, Laufzustand zustand, Geraet geraet, string[] teile)
    {
        if (teile.Length < 3 || !int.TryParse(teile[2], out var port))
            return new TerminalAntwort("Verwendung: telnet <IPv4> <Port>", null, null);
        return new TerminalAntwort(Simulator.Tcp(projekt, zustand, geraet.Id, teile[1], port).Text, null, null);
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
