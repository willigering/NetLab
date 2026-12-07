namespace NetLab.Engine;

/// <summary>Ausgaben, die die Lektionen zeigen. Jeder Text kommt aus der Simulation, nicht aus einer Schätzung.</summary>
public static class Lernausgaben
{
    public const string Anfang = "<<<AUSGABE>>>";
    public const string Ende = "<<</AUSGABE>>>";

    public static string Kasten(string text) => "\n\n" + Anfang + "\n" + text.Trim() + "\n" + Ende + "\n";

    public static string Subnetz()
        => Subnetting.Berechnen(Ipv4.Parse("192.168.10.10"), 24).Rechenweg;

    public static string Ipconfig()
    {
        var p = Beispiel.Firmennetz();
        return Befehl(p, "PC-01", "ipconfig /all");
    }

    public static string PingImLan()
    {
        var p = Beispiel.Firmennetz();
        return Befehl(p, "PC-01", "ping 192.168.10.11");
    }

    public static string ArpNachPing()
    {
        var p = Beispiel.Firmennetz();
        var pc = p.Geraete.Single(g => g.Name == "PC-01");
        var zustand = new Laufzustand();
        Terminal.Ausfuehren(p, zustand, pc.Id, "ping 192.168.10.11");
        return Terminal.Ausfuehren(p, zustand, pc.Id, "arp -a").Text;
    }

    public static string PingOhneGateway()
    {
        var p = Beispiel.Firmennetz();
        p.Geraete.Single(g => g.Name == "PC-01").Schnittstellen[0].Gateway = "";
        return Befehl(p, "PC-01", "ping 192.168.20.10");
    }

    public static string PingUeberRouter()
        => Befehl(Beispiel.Firmennetz(), "PC-01", "ping 192.168.20.10");

    public static string Tracert()
        => Befehl(Beispiel.Firmennetz(), "PC-01", "tracert 192.168.20.10");

    public static string Route()
    {
        var p = Beispiel.Firmennetz();
        return Befehl(p, "Router-01", "route print");
    }

    public static string Ping6()
    {
        var p = Beispiel.Firmennetz();
        p.Geraete.Single(g => g.Name == "PC-01").Schnittstellen[0].Ipv6 = "fd00:10::10";
        p.Geraete.Single(g => g.Name == "PC-02").Schnittstellen[0].Ipv6 = "fd00:10::11";
        return Befehl(p, "PC-01", "ping6 fd00:10::11");
    }

    public static string Dhcp()
    {
        var p = new Projekt { Name = "DHCP-Beispiel" };
        var pc = p.Hinzufuegen(GeraeteArt.Pc, 40, 160);
        pc.Name = "PC-01";
        pc.Schnittstellen[0].Modus = AdressModus.Dhcp;
        pc.Schnittstellen[0].Ipv4 = "";
        var srv = p.Hinzufuegen(GeraeteArt.Server, 360, 160);
        srv.Name = "SRV-01";
        srv.Schnittstellen[0].Ipv4 = "192.168.50.1";
        srv.Schnittstellen[0].Praefix = 24;
        srv.Dhcp = new DhcpPool
        {
            Netz = "192.168.50.0", Praefix = 24, Start = "192.168.50.10", Ende = "192.168.50.20",
            Gateway = "192.168.50.1", Dns = "192.168.50.1", Vlan = 1
        };
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 200, 40);
        p.Verbinden(pc.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(srv.Id, "Ethernet0", sw.Id, "Fa0/2");
        return Befehl(p, "PC-01", "ipconfig /renew");
    }

    public static string Nslookup()
    {
        var p = Beispiel.Firmennetz();
        var srv = p.Geraete.Single(g => g.Name == "SRV-01");
        srv.DnsEintraege.Add(new DnsEintrag { Name = "srv.labor", Adresse = "192.168.20.10" });
        var pc = p.Geraete.Single(g => g.Name == "PC-01");
        pc.Schnittstellen[0].Dns = "192.168.20.10";
        return Befehl(p, "PC-01", "nslookup srv.labor");
    }

    public static string NslookupUnbekannt()
    {
        var p = Beispiel.Firmennetz();
        var srv = p.Geraete.Single(g => g.Name == "SRV-01");
        srv.DnsEintraege.Add(new DnsEintrag { Name = "srv.labor", Adresse = "192.168.20.10" });
        p.Geraete.Single(g => g.Name == "PC-01").Schnittstellen[0].Dns = "192.168.20.10";
        return Befehl(p, "PC-01", "nslookup fehlt.labor");
    }

    public static string VlanGetrennt()
    {
        var p = Beispiel.Firmennetz();
        var sw = p.Geraete.Single(g => g.Name == "Switch-01");
        sw.Port("Fa0/1")!.Vlan = 10;
        sw.Port("Fa0/2")!.Vlan = 20;
        return Befehl(p, "PC-01", "ping 192.168.10.11");
    }

    public static string TcpGeschlossen()
    {
        var p = Beispiel.Firmennetz();
        var pc = p.Geraete.Single(g => g.Name == "PC-01");
        return Simulator.Tcp(p, new Laufzustand(), pc.Id, "192.168.20.10", 80).Text;
    }

    public static string NatAus()
    {
        var p = new Projekt { Name = "NAT-Beispiel" };
        var innen = p.Hinzufuegen(GeraeteArt.Pc, 0, 80);
        innen.Name = "PC-01";
        innen.Schnittstellen[0].Ipv4 = "192.168.1.10";
        innen.Schnittstellen[0].Praefix = 24;
        innen.Schnittstellen[0].Gateway = "192.168.1.1";
        var router = p.Hinzufuegen(GeraeteArt.Router, 160, 0);
        router.Name = "Router-01";
        router.Schnittstellen[0].Ipv4 = "192.168.1.1";
        router.Schnittstellen[0].Praefix = 24;
        router.Schnittstellen[1].Ipv4 = "203.0.113.1";
        router.Schnittstellen[1].Praefix = 24;
        router.NatAussen = "Gi0/1";
        var aussen = p.Hinzufuegen(GeraeteArt.Pc, 320, 80);
        aussen.Name = "PC-02";
        aussen.Schnittstellen[0].Ipv4 = "203.0.113.10";
        aussen.Schnittstellen[0].Praefix = 24;
        p.Verbinden(innen.Id, "Ethernet0", router.Id, "Gi0/0");
        p.Verbinden(router.Id, "Gi0/1", aussen.Id, "Ethernet0");
        var ohne = Befehl(p, "PC-01", "ping 203.0.113.10");
        router.NatAktiv = true;
        var mit = Befehl(p, "PC-01", "ping 203.0.113.10");
        return "Ohne NAT:\n" + ohne + "\n\nMit NAT:\n" + mit;
    }

    public static string SpurUeberRouter()
    {
        var p = Beispiel.Firmennetz();
        var pc = p.Geraete.Single(g => g.Name == "PC-01");
        var erg = Simulator.Ping(p, new Laufzustand(), pc.Id, "192.168.20.10", 1);
        return string.Join("\n", erg.Schritte.Take(12).Select(s => s.GeraetName + " · " + s.Protokoll + ": " + s.Text));
    }

    static string Befehl(Projekt projekt, string geraet, string zeile)
    {
        var g = projekt.Geraete.Single(x => x.Name == geraet);
        return Terminal.Ausfuehren(projekt, new Laufzustand(), g.Id, zeile).Text;
    }
}
