namespace NetLab.Engine;

public sealed record Szenario(
    string Id,
    string Titel,
    string Auftrag,
    string Hinweis,
    Func<Projekt> Anfang,
    Func<Projekt, string?> Pruefen,
    Func<string>? Erwartung = null);

public static class Szenarien
{
    public static IReadOnlyList<Szenario> Alle => alle ??= Grundaufgaben.Concat(Aufgabenkatalog.Alle).ToList();

    static IReadOnlyList<Szenario>? alle;

    /// <summary>Die zehn ersten Aufgaben (s1 bis s10), fest im Code.</summary>
    public static IReadOnlyList<Szenario> Grundaufgaben { get; } = new Szenario[]
    {
        new("s1", "Unterbrochene Leitung",
            "PC-01 soll PC-02 erreichen. Beide bleiben im Netz 192.168.1.0/24. Die Topologie darf abweichen, die Erreichbarkeit nicht. Eine bestandene Lösung antwortet mit 0 Prozent Verlust.",
            "Sieh dir den Zustand der Leitung an. Rot heißt: der Rahmen kommt dort nicht weiter.",
            ZweiPcsUnterbrochen,
            p =>
            {
                var a = Benannt(p, "PC-01");
                var b = Benannt(p, "PC-02");
                if (a == null || b == null) return "PC-01 und PC-02 müssen beide vorhanden sein.";
                if (!ImNetz(a, "192.168.1.10", 24) || !ImNetz(b, "192.168.1.20", 24))
                    return "Beide PCs müssen im Netz 192.168.1.0/24 konfiguriert sein.";
                return Ping(p, a, b);
            },
            () => PingText(LeitungenAktiv(ZweiPcsUnterbrochen()), "PC-01", "192.168.1.20")),
        new("s2", "Servernetz ohne Gateway",
            "PC-01 steht im Netz 192.168.10.0/24, SRV-01 im Netz 192.168.20.0/24. PC-01 soll SRV-01 anpingen. Die beiden Netze dürfen nicht zu einem Netz zusammengelegt werden.",
            "Ein Ziel außerhalb des eigenen Netzes braucht einen nächsten Hop. Der Router braucht auf beiden Seiten eine Adresse.",
            GatewayFehlt,
            ZweiNetze,
            () => PingText(MitGateway(GatewayFehlt(), "PC-01", "192.168.10.1"), "PC-01", "192.168.20.10")),
        new("s3", "Dieselbe Adresse zweimal",
            "Zwei PCs antworten auf 192.168.5.10. Danach soll PC-01 PC-02 erreichen, und keine IPv4-Adresse darf doppelt vorkommen.",
            "Eine ARP-Anfrage darf nur eine Antwort bekommen. Ändere eine der beiden Adressen, zum Beispiel PC-02 auf 192.168.5.20.",
            Konflikt,
            p =>
            {
                var a = Benannt(p, "PC-01");
                var b = Benannt(p, "PC-02");
                if (a == null || b == null) return "PC-01 und PC-02 müssen vorhanden sein.";
                if (Simulator.Konflikte(p).Count > 0) return Simulator.Konflikte(p)[0];
                return Ping(p, a, b);
            },
            () =>
            {
                var p = Konflikt();
                Benannt(p, "PC-02")!.Schnittstellen[0].Ipv4 = "192.168.5.20";
                return PingText(p, "PC-01", "192.168.5.20");
            }),
        new("s4", "Support-Ticket",
            "Ticket: PC-01 erreicht SRV-01 nicht. Die Netze 192.168.10.0/24 und 192.168.20.0/24 bleiben getrennt. Die Ursache steht absichtlich nicht im Auftrag.",
            "Lies das Ticket. Die technische Bewertung ist die Erreichbarkeit. Eine Beispielpriorität für einen stehenden Arbeitsplatz ist hoch.",
            GatewayFehlt,
            ZweiNetze,
            () => PingText(MitGateway(GatewayFehlt(), "PC-01", "192.168.10.1"), "PC-01", "192.168.20.10")),
        new("s5", "Zwei VLANs, ein Switch",
            "PC-01 und PC-02 stehen beide in 192.168.1.0/24, erreichen sich aber nicht. Die Access-Ports sollen am Ende im selben VLAN liegen, und der Ping von PC-01 nach 192.168.1.20 soll mit 0 Prozent Verlust antworten.",
            "Ein Access-Port legt den Rahmen in genau ein VLAN. Unterschiedliche Nummern trennen die beiden PCs, auch wenn die IP-Adressen ins selbe Netz passen.",
            VlanGetrennt,
            p =>
            {
                var a = Benannt(p, "PC-01");
                var b = Benannt(p, "PC-02");
                if (a == null || b == null) return "PC-01 und PC-02 müssen vorhanden sein.";
                if (!ImNetz(a, "192.168.1.10", 24) || !ImNetz(b, "192.168.1.20", 24))
                    return "Beide PCs müssen in 192.168.1.0/24 bleiben.";
                return Ping(p, a, b);
            },
            () =>
            {
                var p = VlanGetrennt();
                var sw = p.Geraete.Single(g => g.Art == GeraeteArt.Switch);
                sw.Port("Fa0/1")!.Vlan = 10;
                sw.Port("Fa0/2")!.Vlan = 10;
                return PingText(p, "PC-01", "192.168.1.20");
            }),
        new("s6", "DHCP vergibt keine Adresse",
            "PC-01 soll per DHCP eine Adresse aus 192.168.50.0/24 bekommen und SRV-01 (192.168.50.1) anpingen. Der Pool antwortet nur in VLAN 10. Führe danach auf PC-01 ipconfig /renew aus.",
            "Discover, Offer, Request und Ack müssen dasselbe VLAN sehen. Der Access-Port von PC-01 und der Pool müssen übereinstimmen.",
            DhcpAnfang,
            p =>
            {
                var pc = Benannt(p, "PC-01");
                var srv = Benannt(p, "SRV-01");
                if (pc == null || srv == null) return "PC-01 und SRV-01 müssen vorhanden sein.";
                if (!ImNetz(srv, "192.168.50.1", 24)) return "SRV-01 muss 192.168.50.1/24 behalten.";
                if (pc.Schnittstellen[0].Modus == AdressModus.Dhcp && !pc.Schnittstellen[0].HatIpv4)
                    return "PC-01 hat noch keine Adresse. Führe im Terminal von PC-01 den Befehl ipconfig /renew aus.";
                if (!ImNetz(pc, "192.168.50.10", 24)) return "PC-01 muss eine Adresse aus 192.168.50.0/24 tragen.";
                return Ping(p, pc, srv);
            },
            () =>
            {
                var p = DhcpAnfang();
                p.Geraete.Single(g => g.Art == GeraeteArt.Switch).Port("Fa0/1")!.Vlan = 10;
                var pc = Benannt(p, "PC-01")!;
                var zustand = new Laufzustand();
                var renew = Terminal.Ausfuehren(p, zustand, pc.Id, "ipconfig /renew").Text;
                var ping = Terminal.Ausfuehren(p, zustand, pc.Id, "ping 192.168.50.1").Text;
                return renew + "\n\n" + ping;
            }),
        new("s7", "Name ohne Eintrag",
            "PC-01 fragt den DNS-Server 192.168.1.20 nach www.labor. Der Name soll auf 192.168.1.20 zeigen. nslookup darf keine Adresse erfinden.",
            "Ohne Eintrag auf dem Server bleibt der Name unbekannt. Trage Name und Adresse am Server ein. Der DNS-Server auf PC-01 ist schon gesetzt.",
            DnsLeer,
            p =>
            {
                var pc = Benannt(p, "PC-01");
                var srv = Benannt(p, "SRV-01");
                if (pc == null || srv == null) return "PC-01 und SRV-01 müssen vorhanden sein.";
                if (pc.Schnittstellen[0].Dns != "192.168.1.20") return "PC-01 muss den DNS-Server 192.168.1.20 verwenden.";
                var antwort = Terminal.Ausfuehren(p, new Laufzustand(), pc.Id, "nslookup www.labor").Text;
                if (!antwort.Contains("www.labor", StringComparison.OrdinalIgnoreCase) || !antwort.Contains("192.168.1.20", StringComparison.Ordinal))
                    return antwort;
                if (antwort.Contains("erfunden", StringComparison.OrdinalIgnoreCase) || antwort.Contains("nicht bekannt", StringComparison.OrdinalIgnoreCase))
                    return antwort;
                return null;
            },
            () =>
            {
                var p = DnsLeer();
                Benannt(p, "SRV-01")!.DnsEintraege.Add(new DnsEintrag { Name = "www.labor", Adresse = "192.168.1.20" });
                return Terminal.Ausfuehren(p, new Laufzustand(), Benannt(p, "PC-01")!.Id, "nslookup www.labor").Text;
            }),
        new("s8", "Privates Netz ohne Rückweg",
            "PC-01 (192.168.1.10/24, Gateway 192.168.1.1) soll 203.0.113.10 erreichen. Die privaten und die öffentlichen Adressen bleiben unverändert. Die äußere Schnittstelle ist Gi0/1.",
            "Der äußere Rechner hat keine Route zurück ins private Netz. NAT auf der bereits markierten äußeren Schnittstelle übersetzt die Quelladresse.",
            NatAus,
            p =>
            {
                var innen = Benannt(p, "PC-01");
                var aussen = Benannt(p, "PC-02");
                if (innen == null || aussen == null) return "PC-01 und PC-02 müssen vorhanden sein.";
                if (!ImNetz(innen, "192.168.1.10", 24)) return "PC-01 muss 192.168.1.10/24 behalten.";
                if (aussen.Schnittstellen[0].Ipv4 != "203.0.113.10") return "PC-02 muss 203.0.113.10 behalten.";
                return Ping(p, innen, aussen);
            },
            () =>
            {
                var p = NatAus();
                p.Geraete.Single(g => g.Art == GeraeteArt.Router).NatAktiv = true;
                return PingText(p, "PC-01", "203.0.113.10");
            }),
        new("s9", "Maske legt das Ziel ins eigene Netz",
            "PC-01 trägt 192.168.10.10/8 und erreicht 192.168.20.10 nicht, obwohl der Router beide Netze verbindet. PC-01 soll /24 behalten, SRV-01 bleibt 192.168.20.10/24.",
            "Mit /8 liegt 192.168.20.10 im selben Netz wie der PC. Er sucht die MAC direkt und benutzt das Gateway nicht.",
            MaskeZuGross,
            p =>
            {
                var pc = Benannt(p, "PC-01");
                var srv = Benannt(p, "SRV-01");
                if (pc == null || srv == null) return "PC-01 und SRV-01 müssen vorhanden sein.";
                if (pc.Schnittstellen[0].Ipv4 != "192.168.10.10" || pc.Schnittstellen[0].Praefix != 24)
                    return "PC-01 muss 192.168.10.10/24 sein.";
                if (!ImNetz(srv, "192.168.20.10", 24)) return "SRV-01 muss in 192.168.20.0/24 bleiben.";
                return Ping(p, pc, srv);
            },
            () =>
            {
                var p = MaskeZuGross();
                Benannt(p, "PC-01")!.Schnittstellen[0].Praefix = 24;
                return PingText(p, "PC-01", "192.168.20.10");
            }),
        new("s10", "Route fehlt in beide Richtungen",
            "PC-01 (10.1.1.10/24) soll SRV-01 (10.2.2.10/24) erreichen. Die beiden Netze bleiben getrennt. Beide Router brauchen einen Weg zum Netz, das nicht an ihnen hängt. tracert soll am Ziel ankommen.",
            "Router-01 kennt 10.1.1.0/24 und 10.1.2.0/24, aber nicht 10.2.2.0/24. Router-02 kennt den Rückweg nach 10.1.1.0/24 nicht. Der nächste Hop muss direkt erreichbar sein.",
            RouteFehlt,
            p =>
            {
                var pc = Benannt(p, "PC-01");
                var srv = Benannt(p, "SRV-01");
                if (pc == null || srv == null) return "PC-01 und SRV-01 müssen vorhanden sein.";
                if (!ImNetz(pc, "10.1.1.10", 24)) return "PC-01 muss in 10.1.1.0/24 bleiben.";
                if (!ImNetz(srv, "10.2.2.10", 24)) return "SRV-01 muss in 10.2.2.0/24 bleiben.";
                var ziel = srv.Schnittstellen.First(s => s.HatIpv4).Ipv4;
                var weg = Simulator.Tracert(p, new Laufzustand(), pc.Id, ziel);
                return weg.Erfolgreich ? null : weg.Grund ?? "tracert erreicht das Ziel nicht.";
            },
            () =>
            {
                var p = RouteFehlt();
                Benannt(p, "Router-01")!.Routen.Add(new Route { Netz = "10.2.2.0", Praefix = 24, NaechsterHop = "10.1.2.2" });
                Benannt(p, "Router-02")!.Routen.Add(new Route { Netz = "10.1.1.0", Praefix = 24, NaechsterHop = "10.1.2.1" });
                return Terminal.Ausfuehren(p, new Laufzustand(), Benannt(p, "PC-01")!.Id, "tracert 10.2.2.10").Text;
            })
    };

    public static string ErwarteterText(Szenario szenario) => szenario.Erwartung?.Invoke() ?? "";

    static string? ZweiNetze(Projekt p)
    {
        var pc = Benannt(p, "PC-01");
        var srv = Benannt(p, "SRV-01");
        if (pc == null || srv == null) return "PC-01 und SRV-01 müssen vorhanden sein.";
        if (!ImNetz(pc, "192.168.10.1", 24)) return "PC-01 muss in 192.168.10.0/24 bleiben.";
        if (!ImNetz(srv, "192.168.20.1", 24)) return "SRV-01 muss in 192.168.20.0/24 bleiben.";
        if (GleicherNetz(pc, srv)) return "Die beiden Geräte liegen im selben Netz. Die Aufgabe verlangt zwei Netze.";
        return Ping(p, pc, srv);
    }

    static string? Ping(Projekt p, Geraet von, Geraet nach)
    {
        var ziel = nach.Schnittstellen.FirstOrDefault(s => s.HatIpv4)?.Ipv4;
        if (ziel == null) return nach.Name + " hat keine IPv4-Adresse.";
        var ergebnis = Simulator.Ping(p, new Laufzustand(), von.Id, ziel, 1);
        return ergebnis.Erfolgreich ? null : ergebnis.Detail;
    }

    static string PingText(Projekt p, string von, string ziel)
        => Terminal.Ausfuehren(p, new Laufzustand(), Benannt(p, von)!.Id, "ping " + ziel).Text;

    static Projekt MitGateway(Projekt p, string name, string gateway)
    {
        Benannt(p, name)!.Schnittstellen[0].Gateway = gateway;
        return p;
    }

    static Projekt LeitungenAktiv(Projekt p)
    {
        foreach (var kabel in p.Kabel) kabel.Zustand = KabelZustand.Aktiv;
        return p;
    }

    static Geraet? Benannt(Projekt p, string name)
        => p.Geraete.FirstOrDefault(g => g.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    static bool ImNetz(Geraet g, string beispiel, int praefix)
    {
        var ip = g.Schnittstellen.FirstOrDefault(s => s.HatIpv4);
        return ip != null && Ipv4.Versuchen(ip.Ipv4, out var adresse) && Ipv4.Versuchen(beispiel, out var muster)
            && Ipv4.ImNetz(adresse, muster, praefix) && ip.Praefix == praefix;
    }

    static bool GleicherNetz(Geraet a, Geraet b)
    {
        var sa = a.Schnittstellen.FirstOrDefault(s => s.HatIpv4);
        var sb = b.Schnittstellen.FirstOrDefault(s => s.HatIpv4);
        if (sa == null || sb == null) return false;
        if (!Ipv4.Versuchen(sa.Ipv4, out var ia) || !Ipv4.Versuchen(sb.Ipv4, out var ib)) return false;
        return Ipv4.ImNetz(ia, ib, Math.Min(sa.Praefix, sb.Praefix));
    }

    static Geraet Host(Projekt p, GeraeteArt art, string name, double x, double y, string ip, string gateway, int praefix = 24)
    {
        var g = p.Hinzufuegen(art, x, y);
        g.Name = name;
        g.Schnittstellen[0].Ipv4 = ip;
        g.Schnittstellen[0].Praefix = praefix;
        g.Schnittstellen[0].Gateway = gateway;
        return g;
    }

    static Projekt ZweiPcsUnterbrochen()
    {
        var p = new Projekt { Name = "Unterbrochene Leitung" };
        var a = Host(p, GeraeteArt.Pc, "PC-01", 80, 160, "192.168.1.10", "");
        var b = Host(p, GeraeteArt.Pc, "PC-02", 360, 160, "192.168.1.20", "");
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 220, 40);
        sw.Name = "Switch-01";
        p.Verbinden(a.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(b.Id, "Ethernet0", sw.Id, "Fa0/2");
        p.Kabel[1].Zustand = KabelZustand.Unterbrochen;
        return p;
    }

    static Projekt GatewayFehlt()
    {
        var p = new Projekt { Name = "Gateway fehlt" };
        var pc = Host(p, GeraeteArt.Pc, "PC-01", 60, 200, "192.168.10.10", "");
        var srv = Host(p, GeraeteArt.Server, "SRV-01", 520, 200, "192.168.20.10", "192.168.20.1");
        var s1 = p.Hinzufuegen(GeraeteArt.Switch, 80, 60);
        s1.Name = "Switch-01";
        var s2 = p.Hinzufuegen(GeraeteArt.Switch, 480, 60);
        s2.Name = "Switch-02";
        var r = p.Hinzufuegen(GeraeteArt.Router, 280, 20);
        r.Name = "Router-01";
        r.Schnittstellen[0].Ipv4 = "192.168.10.1";
        r.Schnittstellen[0].Praefix = 24;
        r.Schnittstellen[1].Ipv4 = "192.168.20.1";
        r.Schnittstellen[1].Praefix = 24;
        p.Verbinden(pc.Id, "Ethernet0", s1.Id, "Fa0/1");
        p.Verbinden(s1.Id, "Fa0/8", r.Id, "Gi0/0");
        p.Verbinden(r.Id, "Gi0/1", s2.Id, "Fa0/8");
        p.Verbinden(srv.Id, "Ethernet0", s2.Id, "Fa0/1");
        return p;
    }

    static Projekt Konflikt()
    {
        var p = new Projekt { Name = "Adresskonflikt" };
        var a = Host(p, GeraeteArt.Pc, "PC-01", 80, 160, "192.168.5.10", "");
        var b = Host(p, GeraeteArt.Pc, "PC-02", 360, 160, "192.168.5.10", "");
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 220, 40);
        sw.Name = "Switch-01";
        p.Verbinden(a.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(b.Id, "Ethernet0", sw.Id, "Fa0/2");
        return p;
    }

    static Projekt VlanGetrennt()
    {
        var p = new Projekt { Name = "VLAN" };
        var a = Host(p, GeraeteArt.Pc, "PC-01", 80, 180, "192.168.1.10", "");
        var b = Host(p, GeraeteArt.Pc, "PC-02", 360, 180, "192.168.1.20", "");
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 220, 40);
        sw.Name = "Switch-01";
        p.Verbinden(a.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(b.Id, "Ethernet0", sw.Id, "Fa0/2");
        sw.Port("Fa0/1")!.Vlan = 10;
        sw.Port("Fa0/2")!.Vlan = 20;
        return p;
    }

    static Projekt DhcpAnfang()
    {
        var p = new Projekt { Name = "DHCP" };
        var pc = p.Hinzufuegen(GeraeteArt.Pc, 80, 200);
        pc.Name = "PC-01";
        pc.Schnittstellen[0].Modus = AdressModus.Dhcp;
        pc.Schnittstellen[0].Ipv4 = "";
        var srv = p.Hinzufuegen(GeraeteArt.Server, 420, 200);
        srv.Name = "SRV-01";
        srv.Schnittstellen[0].Ipv4 = "192.168.50.1";
        srv.Schnittstellen[0].Praefix = 24;
        srv.Schnittstellen[0].Vlan = 10;
        srv.Dhcp = new DhcpPool
        {
            Netz = "192.168.50.0", Praefix = 24, Start = "192.168.50.10", Ende = "192.168.50.20",
            Gateway = "192.168.50.1", Dns = "192.168.50.1", Vlan = 10
        };
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 250, 40);
        sw.Name = "Switch-01";
        p.Verbinden(pc.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(srv.Id, "Ethernet0", sw.Id, "Fa0/2");
        sw.Port("Fa0/1")!.Vlan = 1;
        sw.Port("Fa0/2")!.Vlan = 10;
        return p;
    }

    static Projekt DnsLeer()
    {
        var p = new Projekt { Name = "DNS" };
        var pc = Host(p, GeraeteArt.Pc, "PC-01", 80, 160, "192.168.1.10", "");
        pc.Schnittstellen[0].Dns = "192.168.1.20";
        var srv = Host(p, GeraeteArt.Server, "SRV-01", 360, 160, "192.168.1.20", "");
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 220, 40);
        sw.Name = "Switch-01";
        p.Verbinden(pc.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(srv.Id, "Ethernet0", sw.Id, "Fa0/2");
        return p;
    }

    static Projekt NatAus()
    {
        var p = new Projekt { Name = "NAT" };
        var innen = Host(p, GeraeteArt.Pc, "PC-01", 40, 180, "192.168.1.10", "192.168.1.1");
        var router = p.Hinzufuegen(GeraeteArt.Router, 260, 40);
        router.Name = "Router-01";
        router.Schnittstellen[0].Ipv4 = "192.168.1.1";
        router.Schnittstellen[0].Praefix = 24;
        router.Schnittstellen[1].Ipv4 = "203.0.113.1";
        router.Schnittstellen[1].Praefix = 24;
        router.NatAussen = "Gi0/1";
        var aussen = Host(p, GeraeteArt.Pc, "PC-02", 480, 180, "203.0.113.10", "");
        p.Verbinden(innen.Id, "Ethernet0", router.Id, "Gi0/0");
        p.Verbinden(router.Id, "Gi0/1", aussen.Id, "Ethernet0");
        return p;
    }

    static Projekt MaskeZuGross()
    {
        var p = new Projekt { Name = "Maske" };
        var pc = Host(p, GeraeteArt.Pc, "PC-01", 40, 200, "192.168.10.10", "192.168.10.1", 8);
        var srv = Host(p, GeraeteArt.Server, "SRV-01", 520, 200, "192.168.20.10", "192.168.20.1");
        var s1 = p.Hinzufuegen(GeraeteArt.Switch, 80, 60);
        var s2 = p.Hinzufuegen(GeraeteArt.Switch, 480, 60);
        var r = p.Hinzufuegen(GeraeteArt.Router, 280, 20);
        r.Name = "Router-01";
        r.Schnittstellen[0].Ipv4 = "192.168.10.1";
        r.Schnittstellen[0].Praefix = 24;
        r.Schnittstellen[1].Ipv4 = "192.168.20.1";
        r.Schnittstellen[1].Praefix = 24;
        p.Verbinden(pc.Id, "Ethernet0", s1.Id, "Fa0/1");
        p.Verbinden(s1.Id, "Fa0/8", r.Id, "Gi0/0");
        p.Verbinden(r.Id, "Gi0/1", s2.Id, "Fa0/8");
        p.Verbinden(srv.Id, "Ethernet0", s2.Id, "Fa0/1");
        return p;
    }

    static Projekt RouteFehlt()
    {
        var p = new Projekt { Name = "Route" };
        var pc = Host(p, GeraeteArt.Pc, "PC-01", 40, 220, "10.1.1.10", "10.1.1.1");
        var r1 = p.Hinzufuegen(GeraeteArt.Router, 200, 40);
        r1.Name = "Router-01";
        r1.Schnittstellen[0].Ipv4 = "10.1.1.1";
        r1.Schnittstellen[0].Praefix = 24;
        r1.Schnittstellen[1].Ipv4 = "10.1.2.1";
        r1.Schnittstellen[1].Praefix = 24;
        var r2 = p.Hinzufuegen(GeraeteArt.Router, 420, 40);
        r2.Name = "Router-02";
        r2.Schnittstellen[0].Ipv4 = "10.1.2.2";
        r2.Schnittstellen[0].Praefix = 24;
        r2.Schnittstellen[1].Ipv4 = "10.2.2.1";
        r2.Schnittstellen[1].Praefix = 24;
        var srv = Host(p, GeraeteArt.Server, "SRV-01", 620, 220, "10.2.2.10", "10.2.2.1");
        p.Verbinden(pc.Id, "Ethernet0", r1.Id, "Gi0/0");
        p.Verbinden(r1.Id, "Gi0/1", r2.Id, "Gi0/0");
        p.Verbinden(r2.Id, "Gi0/1", srv.Id, "Ethernet0");
        return p;
    }
}
