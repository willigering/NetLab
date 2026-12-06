namespace NetLab.Engine;

/// <summary>Funktionsfähiges Beispielnetz aus der Konzeptansicht, ohne Internet-Wolke.</summary>
public static class Beispiel
{
    public static Projekt Firmennetz()
    {
        var p = new Projekt { Name = "Firmennetz" };
        var pc1 = Host(p, GeraeteArt.Pc, "PC-01", 80, 250, "192.168.10.10", "192.168.10.1");
        var pc2 = Host(p, GeraeteArt.Pc, "PC-02", 230, 250, "192.168.10.11", "192.168.10.1");
        var srv = Host(p, GeraeteArt.Server, "SRV-01", 520, 250, "192.168.20.10", "192.168.20.1");
        var pc3 = Host(p, GeraeteArt.Pc, "PC-03", 680, 250, "192.168.20.11", "192.168.20.1");
        var s1 = p.Hinzufuegen(GeraeteArt.Switch, 140, 120);
        s1.Name = "Switch-01";
        var s2 = p.Hinzufuegen(GeraeteArt.Switch, 560, 120);
        s2.Name = "Switch-02";
        var router = p.Hinzufuegen(GeraeteArt.Router, 360, 20);
        router.Name = "Router-01";
        router.Schnittstellen[0].Ipv4 = "192.168.10.1";
        router.Schnittstellen[0].Praefix = 24;
        router.Schnittstellen[1].Ipv4 = "192.168.20.1";
        router.Schnittstellen[1].Praefix = 24;
        p.Verbinden(pc1.Id, "Ethernet0", s1.Id, "Fa0/1");
        p.Verbinden(pc2.Id, "Ethernet0", s1.Id, "Fa0/2");
        p.Verbinden(s1.Id, "Fa0/8", router.Id, "Gi0/0");
        p.Verbinden(router.Id, "Gi0/1", s2.Id, "Fa0/8");
        p.Verbinden(srv.Id, "Ethernet0", s2.Id, "Fa0/1");
        p.Verbinden(pc3.Id, "Ethernet0", s2.Id, "Fa0/2");
        return p;
    }

    static Geraet Host(Projekt p, GeraeteArt art, string name, double x, double y, string ip, string gateway)
    {
        var g = p.Hinzufuegen(art, x, y);
        g.Name = name;
        g.Schnittstellen[0].Ipv4 = ip;
        g.Schnittstellen[0].Praefix = 24;
        g.Schnittstellen[0].Gateway = gateway;
        return g;
    }
}
