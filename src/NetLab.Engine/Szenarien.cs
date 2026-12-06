namespace NetLab.Engine;

public sealed record Szenario(string Id, string Titel, string Auftrag, string Hinweis, Func<Projekt> Anfang, Func<Projekt, string?> Pruefen);

public static class Szenarien
{
    public static IReadOnlyList<Szenario> Alle { get; } = new Szenario[]
    {
        new("s1", "Unterbrochene Leitung",
            "PC-01 soll PC-02 erreichen. Beide sollen im Netz 192.168.1.0/24 bleiben. Die Topologie darf abweichen, die Erreichbarkeit nicht.",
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
            }),
        new("s2", "Servernetz ohne Gateway",
            "PC-01 steht im Netz 192.168.10.0/24, SRV-01 im Netz 192.168.20.0/24. PC-01 soll SRV-01 anpingen. Die beiden Netze dürfen nicht zu einem Netz zusammengelegt werden.",
            "Ein Ziel außerhalb des eigenen Netzes braucht einen nächsten Hop. Der Router braucht auf beiden Seiten eine Adresse.",
            GatewayFehlt,
            p =>
            {
                var pc = Benannt(p, "PC-01");
                var srv = Benannt(p, "SRV-01");
                if (pc == null || srv == null) return "PC-01 und SRV-01 müssen vorhanden sein.";
                if (!ImNetz(pc, "192.168.10.1", 24)) return "PC-01 muss in 192.168.10.0/24 bleiben.";
                if (!ImNetz(srv, "192.168.20.1", 24)) return "SRV-01 muss in 192.168.20.0/24 bleiben.";
                if (GleicherNetz(pc, srv)) return "Die beiden Geräte liegen im selben Netz. Die Aufgabe verlangt zwei Netze.";
                return Ping(p, pc, srv);
            }),
        new("s3", "Dieselbe Adresse zweimal",
            "Zwei PCs antworten auf 192.168.5.10. PC-01 soll danach PC-02 erreichen, und keine IPv4-Adresse darf doppelt vorkommen.",
            "Eine ARP-Anfrage darf nur eine Antwort bekommen.",
            Konflikt,
            p =>
            {
                var a = Benannt(p, "PC-01");
                var b = Benannt(p, "PC-02");
                if (a == null || b == null) return "PC-01 und PC-02 müssen vorhanden sein.";
                if (Simulator.Konflikte(p).Count > 0) return Simulator.Konflikte(p)[0];
                return Ping(p, a, b);
            }),
        new("s4", "Support-Ticket",
            "Ticket: PC-01 erreicht SRV-01 nicht. Die Netze 192.168.10.0/24 und 192.168.20.0/24 bleiben getrennt. Die Ursache steht absichtlich nicht im Auftrag. Die Priorität ist eine eigene Einschätzung und nicht die Note.",
            "Lies das Ticket. Die technische Bewertung ist die Erreichbarkeit. Eine Beispielpriorität für einen stehenden Arbeitsplatz ist hoch.",
            GatewayFehlt,
            p =>
            {
                var pc = Benannt(p, "PC-01");
                var srv = Benannt(p, "SRV-01");
                if (pc == null || srv == null) return "PC-01 und SRV-01 müssen vorhanden sein.";
                if (!ImNetz(pc, "192.168.10.1", 24)) return "PC-01 muss in 192.168.10.0/24 bleiben.";
                if (!ImNetz(srv, "192.168.20.1", 24)) return "SRV-01 muss in 192.168.20.0/24 bleiben.";
                if (GleicherNetz(pc, srv)) return "Die beiden Geräte liegen im selben Netz. Die Aufgabe verlangt zwei Netze.";
                return Ping(p, pc, srv);
            })
    };

    static string? Ping(Projekt p, Geraet von, Geraet nach)
    {
        var ziel = nach.Schnittstellen.FirstOrDefault(s => s.HatIpv4)?.Ipv4;
        if (ziel == null) return nach.Name + " hat keine IPv4-Adresse.";
        var ergebnis = Simulator.Ping(p, new Laufzustand(), von.Id, ziel, 1);
        return ergebnis.Erfolgreich ? null : ergebnis.Detail;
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

    static Projekt ZweiPcsUnterbrochen()
    {
        var p = new Projekt { Name = "Unterbrochene Leitung" };
        var a = p.Hinzufuegen(GeraeteArt.Pc, 80, 160);
        a.Name = "PC-01";
        a.Schnittstellen[0].Ipv4 = "192.168.1.10";
        var b = p.Hinzufuegen(GeraeteArt.Pc, 360, 160);
        b.Name = "PC-02";
        b.Schnittstellen[0].Ipv4 = "192.168.1.20";
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 220, 40);
        p.Verbinden(a.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(b.Id, "Ethernet0", sw.Id, "Fa0/2");
        p.Kabel[1].Zustand = KabelZustand.Unterbrochen;
        return p;
    }

    static Projekt GatewayFehlt()
    {
        var p = new Projekt { Name = "Gateway fehlt" };
        var pc = p.Hinzufuegen(GeraeteArt.Pc, 60, 200);
        pc.Name = "PC-01";
        pc.Schnittstellen[0].Ipv4 = "192.168.10.10";
        var srv = p.Hinzufuegen(GeraeteArt.Server, 520, 200);
        srv.Name = "SRV-01";
        srv.Schnittstellen[0].Ipv4 = "192.168.20.10";
        srv.Schnittstellen[0].Gateway = "192.168.20.1";
        var s1 = p.Hinzufuegen(GeraeteArt.Switch, 80, 60);
        var s2 = p.Hinzufuegen(GeraeteArt.Switch, 480, 60);
        var r = p.Hinzufuegen(GeraeteArt.Router, 280, 20);
        r.Schnittstellen[0].Ipv4 = "192.168.10.1";
        r.Schnittstellen[1].Ipv4 = "192.168.20.1";
        p.Verbinden(pc.Id, "Ethernet0", s1.Id, "Fa0/1");
        p.Verbinden(s1.Id, "Fa0/8", r.Id, "Gi0/0");
        p.Verbinden(r.Id, "Gi0/1", s2.Id, "Fa0/8");
        p.Verbinden(srv.Id, "Ethernet0", s2.Id, "Fa0/1");
        return p;
    }

    static Projekt Konflikt()
    {
        var p = new Projekt { Name = "Adresskonflikt" };
        var a = p.Hinzufuegen(GeraeteArt.Pc, 80, 160);
        a.Name = "PC-01";
        a.Schnittstellen[0].Ipv4 = "192.168.5.10";
        var b = p.Hinzufuegen(GeraeteArt.Pc, 360, 160);
        b.Name = "PC-02";
        b.Schnittstellen[0].Ipv4 = "192.168.5.10";
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 220, 40);
        p.Verbinden(a.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(b.Id, "Ethernet0", sw.Id, "Fa0/2");
        return p;
    }
}
