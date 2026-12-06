using NetLab.Engine;
using Xunit;

namespace NetLab.Tests;

public class AdressTests
{
    [Theory]
    [InlineData("192.168.10.10", 24, "192.168.10.0", "192.168.10.255", "192.168.10.1", "192.168.10.254", 254)]
    [InlineData("10.1.2.5", 16, "10.1.0.0", "10.1.255.255", "10.1.0.1", "10.1.255.254", 65534)]
    [InlineData("172.16.5.9", 20, "172.16.0.0", "172.16.15.255", "172.16.0.1", "172.16.15.254", 4094)]
    public void NormalesNetz(string ip, int praefix, string netz, string broadcast, string erster, string letzter, long hosts)
    {
        var rechnung = Subnetting.Berechnen(Ipv4.Parse(ip), praefix);
        Assert.Equal(netz, rechnung.Netz);
        Assert.Equal(broadcast, rechnung.Broadcast);
        Assert.Equal(erster, rechnung.ErsterHost);
        Assert.Equal(letzter, rechnung.LetzterHost);
        Assert.Equal(hosts, rechnung.Hosts);
        Assert.False(string.IsNullOrWhiteSpace(rechnung.Rechenweg));
    }

    [Fact]
    public void Praefix31Und32()
    {
        var punkt = Subnetting.Berechnen(Ipv4.Parse("10.0.0.0"), 31);
        Assert.Null(punkt.Broadcast);
        Assert.Equal(2, punkt.Hosts);
        Assert.Equal("10.0.0.0", punkt.ErsterHost);
        Assert.Equal("10.0.0.1", punkt.LetzterHost);

        var host = Subnetting.Berechnen(Ipv4.Parse("192.0.2.7"), 32);
        Assert.Null(host.Broadcast);
        Assert.Equal(1, host.Hosts);
        Assert.Equal("192.0.2.7", host.ErsterHost);
        Assert.Equal("255.255.255.255", host.Maske);
        Assert.Equal("0.0.0.0", host.Wildcard);
    }

    [Fact]
    public void PrivatUndApipa()
    {
        Assert.True(Ipv4.IstPrivat(Ipv4.Parse("10.1.1.1")));
        Assert.True(Ipv4.IstPrivat(Ipv4.Parse("172.16.0.1")));
        Assert.True(Ipv4.IstPrivat(Ipv4.Parse("172.31.255.255")));
        Assert.False(Ipv4.IstPrivat(Ipv4.Parse("172.32.0.1")));
        Assert.True(Ipv4.IstApipa(Ipv4.Parse("169.254.4.4")));
        Assert.False(Ipv4.Versuchen("192.168.001.1", out _));
    }

    [Fact]
    public void VlsmVergibtVonGrossNachKlein()
    {
        var ok = Subnetting.Vlsm(Ipv4.Parse("10.10.0.0"), 24, new long[] { 20, 50, 2 }, out var teile, out var fehler);
        Assert.True(ok, fehler);
        Assert.Equal(3, teile.Count);
        Assert.Equal(26, teile[0].Praefix);
        Assert.Equal("10.10.0.0", teile[0].Netz);
        Assert.Equal(27, teile[1].Praefix);
        Assert.DoesNotContain(teile, t => t.Netz == teile[0].Netz && t.Praefix == teile[0].Praefix && !ReferenceEquals(t, teile[0]));
    }
}

public class SimulationsTests
{
    [Fact]
    public void PingImSelbenNetz()
    {
        var p = Beispiel.Firmennetz();
        var pc1 = p.Geraete.Single(g => g.Name == "PC-01");
        var erg = Simulator.Ping(p, new Laufzustand(), pc1.Id, "192.168.10.11", 1);
        Assert.True(erg.Erfolgreich, erg.Detail);
        Assert.Contains(erg.Schritte, s => s.Protokoll == "ARP");
        Assert.Contains(erg.Schritte, s => s.Text.Contains("Switch-01"));
    }

    [Fact]
    public void PingUeberRouter()
    {
        var p = Beispiel.Firmennetz();
        var pc1 = p.Geraete.Single(g => g.Name == "PC-01");
        var erg = Simulator.Ping(p, new Laufzustand(), pc1.Id, "192.168.20.10", 4);
        Assert.True(erg.Erfolgreich, erg.Detail + "\n" + string.Join("\n", erg.Schritte.Select(s => s.GeraetName + ": " + s.Text)));
        Assert.Equal(4, erg.Empfangen);
        Assert.Equal(0, erg.VerlustProzent);
        Assert.Contains(erg.Schritte, s => s.GeraetName == "Router-01" && s.Protokoll == "IPv4");
    }

    [Fact]
    public void FehlendesGateway()
    {
        var p = Beispiel.Firmennetz();
        var pc1 = p.Geraete.Single(g => g.Name == "PC-01");
        pc1.Schnittstellen[0].Gateway = "";
        var erg = Simulator.Ping(p, new Laufzustand(), pc1.Id, "192.168.20.10", 1);
        Assert.False(erg.Erfolgreich);
        Assert.Contains("Standardgateway", erg.Detail);
    }

    [Fact]
    public void GatewayAusserhalbDesNetzes()
    {
        var p = Beispiel.Firmennetz();
        var pc1 = p.Geraete.Single(g => g.Name == "PC-01");
        pc1.Schnittstellen[0].Gateway = "10.0.0.1";
        var erg = Simulator.Ping(p, new Laufzustand(), pc1.Id, "192.168.20.10", 1);
        Assert.False(erg.Erfolgreich);
        Assert.Contains("nicht im Netz", erg.Detail);
    }

    [Fact]
    public void SchnittstelleAus()
    {
        var p = Beispiel.Firmennetz();
        var pc1 = p.Geraete.Single(g => g.Name == "PC-01");
        pc1.Schnittstellen[0].Aktiv = false;
        var erg = Simulator.Ping(p, new Laufzustand(), pc1.Id, "192.168.10.11", 1);
        Assert.False(erg.Erfolgreich);
        Assert.Contains("deaktiviert", erg.Detail);
    }

    [Fact]
    public void KabelUnterbrochen()
    {
        var p = Beispiel.Firmennetz();
        p.Kabel[0].Zustand = KabelZustand.Unterbrochen;
        var pc1 = p.Geraete.Single(g => g.Name == "PC-01");
        var erg = Simulator.Ping(p, new Laufzustand(), pc1.Id, "192.168.10.11", 1);
        Assert.False(erg.Erfolgreich);
        Assert.Contains(erg.Schritte, s => s.Verworfen);
    }

    [Fact]
    public void KeineRouteAmRouter()
    {
        var p = Beispiel.Firmennetz();
        var router = p.Geraete.Single(g => g.Name == "Router-01");
        router.Schnittstellen[1].Ipv4 = "";
        var pc1 = p.Geraete.Single(g => g.Name == "PC-01");
        var erg = Simulator.Ping(p, new Laufzustand(), pc1.Id, "192.168.20.10", 1);
        Assert.False(erg.Erfolgreich);
        Assert.Contains("keine Route", erg.Detail);
    }

    [Fact]
    public void RueckwegFehlt()
    {
        var p = Beispiel.Firmennetz();
        var srv = p.Geraete.Single(g => g.Name == "SRV-01");
        srv.Schnittstellen[0].Gateway = "";
        var pc1 = p.Geraete.Single(g => g.Name == "PC-01");
        var erg = Simulator.Ping(p, new Laufzustand(), pc1.Id, "192.168.20.10", 1);
        Assert.False(erg.Erfolgreich);
        Assert.Contains("Rückweg", erg.Detail);
    }

    [Fact]
    public void Adresskonflikt()
    {
        var p = new Projekt();
        var a = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        a.Schnittstellen[0].Ipv4 = "192.168.10.10";
        var b = p.Hinzufuegen(GeraeteArt.Pc, 40, 0);
        b.Schnittstellen[0].Ipv4 = "192.168.10.10";
        var c = p.Hinzufuegen(GeraeteArt.Pc, 80, 0);
        c.Schnittstellen[0].Ipv4 = "192.168.10.11";
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 40, 40);
        p.Verbinden(a.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(b.Id, "Ethernet0", sw.Id, "Fa0/2");
        p.Verbinden(c.Id, "Ethernet0", sw.Id, "Fa0/3");
        var erg = Simulator.Ping(p, new Laufzustand(), c.Id, "192.168.10.10", 1);
        Assert.False(erg.Erfolgreich, erg.Detail);
        Assert.Contains("Adresskonflikt", erg.Detail);
        Assert.NotEmpty(Simulator.Konflikte(p));
    }

    [Fact]
    public void FalscheMaskeAntwortetNichtZurueck()
    {
        var p = new Projekt();
        var a = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        a.Schnittstellen[0].Ipv4 = "192.168.1.10";
        a.Schnittstellen[0].Praefix = 16;
        var b = p.Hinzufuegen(GeraeteArt.Pc, 40, 0);
        b.Schnittstellen[0].Ipv4 = "192.168.2.10";
        b.Schnittstellen[0].Praefix = 24;
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 20, 0);
        p.Verbinden(a.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(b.Id, "Ethernet0", sw.Id, "Fa0/2");
        var erg = Simulator.Ping(p, new Laufzustand(), a.Id, "192.168.2.10", 1);
        Assert.False(erg.Erfolgreich);
        Assert.Contains("Rückweg", erg.Detail);
    }

    [Fact]
    public void StatischeRouteUndLaengstesPraefix()
    {
        var p = new Projekt();
        var pc = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        pc.Schnittstellen[0].Ipv4 = "10.0.0.10";
        pc.Schnittstellen[0].Gateway = "10.0.0.1";
        var ziel = p.Hinzufuegen(GeraeteArt.Server, 80, 0);
        ziel.Schnittstellen[0].Ipv4 = "10.1.2.5";
        ziel.Schnittstellen[0].Praefix = 24;
        ziel.Schnittstellen[0].Gateway = "10.1.2.1";
        var r = p.Hinzufuegen(GeraeteArt.Router, 40, 0);
        r.Schnittstellen[0].Ipv4 = "10.0.0.1";
        r.Schnittstellen[0].Praefix = 24;
        r.Schnittstellen[1].Ipv4 = "10.1.2.1";
        r.Schnittstellen[1].Praefix = 24;
        r.Routen.Add(new Route { Netz = "10.1.0.0", Praefix = 16, NaechsterHop = "10.0.0.10" });
        p.Verbinden(pc.Id, "Ethernet0", r.Id, "Gi0/0");
        p.Verbinden(ziel.Id, "Ethernet0", r.Id, "Gi0/1");
        var erg = Simulator.Ping(p, new Laufzustand(), pc.Id, "10.1.2.5", 1);
        Assert.True(erg.Erfolgreich, erg.Detail);
    }

    [Fact]
    public void TracertNenntDenRouter()
    {
        var p = Beispiel.Firmennetz();
        var pc1 = p.Geraete.Single(g => g.Name == "PC-01");
        var erg = Simulator.Tracert(p, new Laufzustand(), pc1.Id, "192.168.20.10");
        Assert.True(erg.Erfolgreich, erg.Grund + "\n" + string.Join("\n", erg.Zeilen));
        Assert.Contains(erg.Hops, h => h == "192.168.10.1");
        Assert.Contains(erg.Hops, h => h == "192.168.20.10");
    }

    [Fact]
    public void EigeneAdresseOhneKabel()
    {
        var p = new Projekt();
        var pc = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        pc.Schnittstellen[0].Ipv4 = "192.168.0.5";
        var erg = Simulator.Ping(p, new Laufzustand(), pc.Id, "192.168.0.5", 1);
        Assert.True(erg.Erfolgreich, erg.Detail);
    }

    [Fact]
    public void KabelschleifeEndet()
    {
        var p = new Projekt();
        var a = p.Hinzufuegen(GeraeteArt.Switch, 0, 0);
        var b = p.Hinzufuegen(GeraeteArt.Switch, 40, 0);
        p.Verbinden(a.Id, "Fa0/1", b.Id, "Fa0/1");
        p.Verbinden(a.Id, "Fa0/2", b.Id, "Fa0/2");
        var pc = p.Hinzufuegen(GeraeteArt.Pc, 0, 40);
        pc.Schnittstellen[0].Ipv4 = "192.168.0.10";
        p.Verbinden(pc.Id, "Ethernet0", a.Id, "Fa0/3");
        var erg = Simulator.Ping(p, new Laufzustand(), pc.Id, "192.168.0.20", 1);
        Assert.False(erg.Erfolgreich);
        Assert.Contains(erg.Schritte, s => s.Grund != null && s.Grund.Contains("Schleife"));
    }

    [Fact]
    public void PortBelegtUndProjektRundreise()
    {
        var p = Beispiel.Firmennetz();
        var fehler = p.Verbinden(p.Geraete[0].Id, "Ethernet0", p.Geraete[1].Id, "Ethernet0");
        Assert.Contains("belegt", fehler);
        var json = ProjektDatei.Speichern(p);
        var geladen = ProjektDatei.Laden(json);
        Assert.Equal(p.Geraete.Count, geladen.Geraete.Count);
        Assert.Equal(p.Kabel.Count, geladen.Kabel.Count);
        var pc1 = geladen.Geraete.Single(g => g.Name == "PC-01");
        var erg = Simulator.Ping(geladen, new Laufzustand(), pc1.Id, "192.168.20.10", 1);
        Assert.True(erg.Erfolgreich, erg.Detail);
    }

    [Fact]
    public void TerminalErfindetKeineAdresse()
    {
        var p = Beispiel.Firmennetz();
        var pc = p.Geraete.Single(g => g.Name == "PC-01");
        var zustand = new Laufzustand();
        var vor = Terminal.Ausfuehren(p, zustand, pc.Id, "arp -a");
        Assert.Contains("Keine ARP-Einträge", vor.Text);
        var ping = Terminal.Ausfuehren(p, zustand, pc.Id, "ping 192.168.10.11");
        Assert.NotNull(ping.Ping);
        Assert.True(ping.Ping!.Erfolgreich);
        var nach = Terminal.Ausfuehren(p, zustand, pc.Id, "arp -a");
        Assert.Contains("192.168.10.11", nach.Text);
        var dns = Terminal.Ausfuehren(p, zustand, pc.Id, "nslookup srv.lokal");
        Assert.Contains("nicht simuliert", dns.Text);
        pc.Schnittstellen[0].Modus = AdressModus.Dhcp;
        Terminal.Ausfuehren(p, zustand, pc.Id, "ipconfig /release");
        Assert.Equal("", pc.Schnittstellen[0].Ipv4);
    }

    [Fact]
    public void SzenarioWirdErstNachDerUrsacheGruen()
    {
        var szene = Szenarien.Alle.Single(s => s.Id == "s2");
        var anfang = szene.Anfang();
        Assert.NotNull(szene.Pruefen(anfang));
        anfang.Geraete.Single(g => g.Name == "PC-01").Schnittstellen[0].Gateway = "192.168.10.1";
        Assert.Null(szene.Pruefen(anfang));
    }

    [Fact]
    public void LektionenHabenEineGueltigeLoesung()
    {
        Assert.Equal(8, Lernen.Lektionen.Count);
        foreach (var lektion in Lernen.Lektionen)
        {
            Assert.False(string.IsNullOrWhiteSpace(lektion.Theorie));
            Assert.NotEmpty(lektion.Quiz);
            foreach (var frage in lektion.Quiz)
            {
                Assert.InRange(frage.Richtig, 0, frage.Optionen.Count - 1);
                Assert.True(Lernen.AntwortRichtig(frage, frage.Richtig));
                Assert.False(Lernen.AntwortRichtig(frage, (frage.Richtig + 1) % frage.Optionen.Count));
            }
        }
    }
}
