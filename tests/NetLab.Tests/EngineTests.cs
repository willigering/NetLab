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
        Assert.Contains("Kein DNS-Server", dns.Text);
        Assert.Contains("erfunden", dns.Text);
        Assert.DoesNotContain("192.168", dns.Text);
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
        Assert.Equal(20, Lernen.Lektionen.Count);
        var pflicht = new[]
        {
            "Was ist das?", "Wie funktioniert es?", "Wann und warum?", "Welches Problem löst das?",
            "So wendest du es an", "Vorteile und Nachteile", "Typische Anfängerfehler", "Alternativen", "Praxis"
        };
        foreach (var lektion in Lernen.Lektionen)
        {
            foreach (var abschnitt in pflicht)
                Assert.Contains(abschnitt, lektion.Theorie);
            Assert.Contains(Lernausgaben.Anfang, lektion.Theorie);
            Assert.Contains(Lernausgaben.Ende, lektion.Theorie);
        }
        Assert.Equal(20, Lernen.Lektionen.Select(l => l.Id).Distinct().Count());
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
        Assert.Equal(10, Lernen.Pruefung(7).Count);
        Assert.Contains("keine amtliche", Lernen.Note(100, 100));
        Assert.Equal(5, LokalHinweis.Stufen("Gateway fehlt").Count);
        Assert.Contains("nichts aus dem Projekt", LokalHinweis.Stufen("Gateway fehlt")[4]);
    }

    [Fact]
    public void VlanTrenntUndVerbindet()
    {
        var p = Netz();
        var sw = p.Geraete.Single(g => g.Art == GeraeteArt.Switch);
        sw.Port("Fa0/1")!.Vlan = 10;
        sw.Port("Fa0/2")!.Vlan = 20;
        var a = p.Geraete.Single(g => g.Name == "PC-01");
        var getrennt = Simulator.Ping(p, new Laufzustand(), a.Id, "192.168.1.20", 1);
        Assert.False(getrennt.Erfolgreich);
        sw.Port("Fa0/2")!.Vlan = 10;
        var zusammen = Simulator.Ping(p, new Laufzustand(), a.Id, "192.168.1.20", 1);
        Assert.True(zusammen.Erfolgreich, zusammen.Detail);
        Assert.Contains(zusammen.Schritte, s => s.Paket?.Vlan == 10);
    }

    [Fact]
    public void DhcpVergibtNurMitServer()
    {
        var leer = new Projekt();
        var allein = leer.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        allein.Schnittstellen[0].Modus = AdressModus.Dhcp;
        allein.Schnittstellen[0].Ipv4 = "";
        var ohne = Terminal.Ausfuehren(leer, new Laufzustand(), allein.Id, "ipconfig /renew");
        Assert.Equal("", allein.Schnittstellen[0].Ipv4);
        Assert.Contains("keine Adresse", ohne.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("192.168", ohne.Text);

        var p = new Projekt();
        var pc = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        var srv = p.Hinzufuegen(GeraeteArt.Server, 200, 0);
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 100, 0);
        pc.Schnittstellen[0].Modus = AdressModus.Dhcp;
        pc.Schnittstellen[0].Ipv4 = "";
        srv.Schnittstellen[0].Ipv4 = "192.168.50.1";
        srv.Dhcp = new DhcpPool { Netz = "192.168.50.0", Praefix = 24, Start = "192.168.50.10", Ende = "192.168.50.20", Gateway = "192.168.50.1", Dns = "192.168.50.1", Vlan = 1 };
        Assert.Null(p.Verbinden(pc.Id, "Ethernet0", sw.Id, "Fa0/1"));
        Assert.Null(p.Verbinden(srv.Id, "Ethernet0", sw.Id, "Fa0/2"));
        var mit = Terminal.Ausfuehren(p, new Laufzustand(), pc.Id, "ipconfig /renew");
        Assert.Equal("192.168.50.10", pc.Schnittstellen[0].Ipv4);
        Assert.Equal("192.168.50.1", pc.Schnittstellen[0].Gateway);
        Assert.Contains("192.168.50.10", mit.Text);
        var ping = Simulator.Ping(p, new Laufzustand(), pc.Id, "192.168.50.1", 1);
        Assert.True(ping.Erfolgreich, ping.Detail);
    }

    [Fact]
    public void DnsErfindetKeinenNamen()
    {
        var p = Netz();
        var pc = p.Geraete.Single(g => g.Name == "PC-01");
        var srv = p.Geraete.Single(g => g.Name == "PC-02");
        srv.DnsEintraege.Add(new DnsEintrag { Name = "www.labor", Adresse = "192.168.1.20" });
        pc.Schnittstellen[0].Dns = "192.168.1.20";
        var treffer = Terminal.Ausfuehren(p, new Laufzustand(), pc.Id, "nslookup www.labor");
        Assert.Contains("192.168.1.20", treffer.Text);
        var fehl = Terminal.Ausfuehren(p, new Laufzustand(), pc.Id, "nslookup fehlt.labor");
        Assert.DoesNotContain("192.168.1.20", fehl.Text);
        Assert.Contains("erfunden", fehl.Text);
    }

    [Fact]
    public void TcpHandshakeNurBeiOffenemPort()
    {
        var p = Netz();
        var pc = p.Geraete.Single(g => g.Name == "PC-01");
        var srv = p.Geraete.Single(g => g.Name == "PC-02");
        var zu = Simulator.Tcp(p, new Laufzustand(), pc.Id, "192.168.1.20", 80);
        Assert.False(zu.Erfolgreich);
        Assert.Contains("nicht erfunden", zu.Text);
        srv.Http = true;
        var zustand = new Laufzustand();
        var auf = Simulator.Tcp(p, zustand, pc.Id, "192.168.1.20", 80);
        Assert.True(auf.Erfolgreich, auf.Text);
        var liste = Terminal.Ausfuehren(p, zustand, pc.Id, "netstat");
        Assert.Contains("ESTABLISHED", liste.Text);
        Assert.Contains("80", liste.Text);
        var udp = Simulator.Udp(p, new Laufzustand(), pc.Id, "192.168.1.20", 9);
        Assert.True(udp.Erfolgreich, udp.Text);
    }

    [Fact]
    public void FirewallLaesstIcmpUndSperrtTcp()
    {
        var p = new Projekt();
        var pc = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        var fw = p.Hinzufuegen(GeraeteArt.Firewall, 120, 0);
        var srv = p.Hinzufuegen(GeraeteArt.Server, 240, 0);
        pc.Name = "PC-01";
        srv.Name = "SRV-01";
        pc.Schnittstellen[0].Ipv4 = "10.0.0.10";
        pc.Schnittstellen[0].Gateway = "10.0.0.1";
        srv.Schnittstellen[0].Ipv4 = "10.0.1.10";
        srv.Schnittstellen[0].Gateway = "10.0.1.1";
        srv.Http = true;
        fw.Schnittstellen[0].Ipv4 = "10.0.0.1";
        fw.Schnittstellen[1].Ipv4 = "10.0.1.1";
        fw.Filter.Add(new FilterRegel { Aktion = FilterAktion.Erlauben, Transport = TransportArt.Icmp });
        Assert.Null(p.Verbinden(pc.Id, "Ethernet0", fw.Id, "Gi0/0"));
        Assert.Null(p.Verbinden(fw.Id, "Gi0/1", srv.Id, "Ethernet0"));
        var ping = Simulator.Ping(p, new Laufzustand(), pc.Id, "10.0.1.10", 1);
        Assert.True(ping.Erfolgreich, ping.Detail);
        var tcp = Simulator.Tcp(p, new Laufzustand(), pc.Id, "10.0.1.10", 80);
        Assert.False(tcp.Erfolgreich);
        fw.Filter.Add(new FilterRegel { Aktion = FilterAktion.Erlauben, Transport = TransportArt.Tcp, ZielPort = 80 });
        var offen = Simulator.Tcp(p, new Laufzustand(), pc.Id, "10.0.1.10", 80);
        Assert.True(offen.Erfolgreich, offen.Text);
    }

    [Fact]
    public void NatIstNoetigWennDerRueckwegFehlt()
    {
        var p = new Projekt();
        var innen = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        var router = p.Hinzufuegen(GeraeteArt.Router, 120, 0);
        var aussen = p.Hinzufuegen(GeraeteArt.Pc, 240, 0);
        innen.Schnittstellen[0].Ipv4 = "192.168.1.10";
        innen.Schnittstellen[0].Gateway = "192.168.1.1";
        router.Schnittstellen[0].Ipv4 = "192.168.1.1";
        router.Schnittstellen[1].Ipv4 = "203.0.113.1";
        router.NatAussen = "Gi0/1";
        aussen.Schnittstellen[0].Ipv4 = "203.0.113.10";
        Assert.Null(p.Verbinden(innen.Id, "Ethernet0", router.Id, "Gi0/0"));
        Assert.Null(p.Verbinden(router.Id, "Gi0/1", aussen.Id, "Ethernet0"));
        var ohne = Simulator.Ping(p, new Laufzustand(), innen.Id, "203.0.113.10", 1);
        Assert.False(ohne.Erfolgreich);
        router.NatAktiv = true;
        var mit = Simulator.Ping(p, new Laufzustand(), innen.Id, "203.0.113.10", 1);
        Assert.True(mit.Erfolgreich, mit.Detail);
        Assert.Contains(mit.Schritte, s => s.Text.Contains("NAT:", StringComparison.Ordinal));
    }

    [Fact]
    public void Ipv6AufDemLinkUndUeberDenRouter()
    {
        var lokal = Netz();
        lokal.Geraete.Single(g => g.Name == "PC-01").Schnittstellen[0].Ipv6 = "fd00::1";
        lokal.Geraete.Single(g => g.Name == "PC-02").Schnittstellen[0].Ipv6 = "fd00::2";
        var nah = Simulator.Ping6(lokal, new Laufzustand(), lokal.Geraete.Single(g => g.Name == "PC-01").Id, "fd00::2");
        Assert.True(nah.Erfolgreich, nah.Detail);
        lokal.Geraete.Single(g => g.Name == "PC-02").Schnittstellen[0].Ipv6 = "fd00:1::2";
        var fern = Simulator.Ping6(lokal, new Laufzustand(), lokal.Geraete.Single(g => g.Name == "PC-01").Id, "fd00:1::2");
        Assert.False(fern.Erfolgreich);

        var p = new Projekt();
        var a = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        var r = p.Hinzufuegen(GeraeteArt.Router, 120, 0);
        var b = p.Hinzufuegen(GeraeteArt.Pc, 240, 0);
        a.Schnittstellen[0].Ipv6 = "fd00::10";
        a.Schnittstellen[0].Gateway6 = "fd00::1";
        b.Schnittstellen[0].Ipv6 = "fd00:1::10";
        b.Schnittstellen[0].Gateway6 = "fd00:1::1";
        r.Schnittstellen[0].Ipv6 = "fd00::1";
        r.Schnittstellen[1].Ipv6 = "fd00:1::1";
        Assert.Null(p.Verbinden(a.Id, "Ethernet0", r.Id, "Gi0/0"));
        Assert.Null(p.Verbinden(r.Id, "Gi0/1", b.Id, "Ethernet0"));
        var weg = Simulator.Ping6(p, new Laufzustand(), a.Id, "fd00:1::10");
        Assert.True(weg.Erfolgreich, weg.Detail);
    }

    [Fact]
    public void WlanGehtUeberDenAccessPoint()
    {
        var p = new Projekt();
        var a = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        var b = p.Hinzufuegen(GeraeteArt.Pc, 200, 0);
        var ap = p.Hinzufuegen(GeraeteArt.AccessPoint, 100, 0);
        a.Schnittstellen[0].Ipv4 = "10.8.0.1";
        b.Schnittstellen[0].Ipv4 = "10.8.0.2";
        Assert.Contains("WLAN", p.Verbinden(a.Id, "Ethernet0", b.Id, "Ethernet0", KabelArt.Wlan));
        Assert.Null(p.Verbinden(a.Id, "Ethernet0", ap.Id, "Wlan1"));
        Assert.Null(p.Verbinden(b.Id, "Ethernet0", ap.Id, "Wlan2"));
        Assert.Equal(KabelArt.Wlan, p.Kabel[0].Art);
        var ping = Simulator.Ping(p, new Laufzustand(), a.Id, "10.8.0.2", 1);
        Assert.True(ping.Erfolgreich, ping.Detail);
    }

    [Fact]
    public void VlanBleibtBeimSpeichernEins()
    {
        var p = Beispiel.Firmennetz();
        p.Geraete.Single(g => g.Name == "Switch-01").Port("Fa0/1")!.Vlan = 30;
        var geladen = ProjektDatei.Laden(ProjektDatei.Speichern(p));
        Assert.Equal(30, geladen.Geraete.Single(g => g.Name == "Switch-01").Port("Fa0/1")!.Vlan);
        Assert.Equal(1, geladen.Geraete.Single(g => g.Name == "Switch-01").Port("Fa0/2")!.Vlan);
        var alt = """{"format":1,"name":"Alt","geraete":[{"id":"pc1","art":"pc","name":"PC-01","schnittstellen":[{"name":"Ethernet0","mac":"02-00-00-00-00-01","aktiv":true,"modus":"statisch","ipv4":"10.0.0.1","praefix":24}],"routen":[]},{"id":"pc2","art":"pc","name":"PC-02","schnittstellen":[{"name":"Ethernet0","mac":"02-00-00-00-00-02","aktiv":true,"modus":"statisch","ipv4":"10.0.0.2","praefix":24}],"routen":[]},{"id":"sw1","art":"switch","name":"SW","schnittstellen":[{"name":"Fa0/1","mac":"02-00-00-00-00-11","aktiv":true},{"name":"Fa0/2","mac":"02-00-00-00-00-12","aktiv":true}],"routen":[]}],"kabel":[{"id":"k1","geraetA":"pc1","portA":"Ethernet0","geraetB":"sw1","portB":"Fa0/1","zustand":"aktiv"},{"id":"k2","geraetA":"pc2","portA":"Ethernet0","geraetB":"sw1","portB":"Fa0/2","zustand":"aktiv"}]}""";
        var projekt = ProjektDatei.Laden(alt);
        Assert.Equal(1, projekt.Geraete.Single(g => g.Name == "SW").Port("Fa0/1")!.Vlan);
        var erg = Simulator.Ping(projekt, new Laufzustand(), projekt.Geraete.Single(g => g.Name == "PC-01").Id, "10.0.0.2", 1);
        Assert.True(erg.Erfolgreich, erg.Detail);
    }

    [Fact]
    public void AufgabenHabenEineReferenzUndEineLoesung()
    {
        Assert.Equal(10, Szenarien.Grundaufgaben.Count);
        Assert.True(Szenarien.Alle.Count >= 85);
        foreach (var szene in Szenarien.Alle)
        {
            Assert.False(string.IsNullOrWhiteSpace(szene.Pruefen(szene.Anfang())));
            var text = Szenarien.ErwarteterText(szene);
            Assert.False(string.IsNullOrWhiteSpace(text));
            Assert.DoesNotContain("Bestanden. Die geforderte", text);
            Assert.Equal(text, Szenarien.ErwarteterText(szene));
            var geloest = szene.Id.StartsWith('a') ? Aufgabenkatalog.Geloest(szene.Id) : szene.Anfang();
            switch (szene.Id)
            {
                case "s1":
                    foreach (var kabel in geloest.Kabel) kabel.Zustand = KabelZustand.Aktiv;
                    break;
                case "s2":
                case "s4":
                    geloest.Geraete.Single(g => g.Name == "PC-01").Schnittstellen[0].Gateway = "192.168.10.1";
                    break;
                case "s3":
                    geloest.Geraete.Single(g => g.Name == "PC-02").Schnittstellen[0].Ipv4 = "192.168.5.20";
                    break;
                case "s5":
                    geloest.Geraete.Single(g => g.Art == GeraeteArt.Switch).Port("Fa0/1")!.Vlan = 10;
                    geloest.Geraete.Single(g => g.Art == GeraeteArt.Switch).Port("Fa0/2")!.Vlan = 10;
                    break;
                case "s6":
                    geloest.Geraete.Single(g => g.Art == GeraeteArt.Switch).Port("Fa0/1")!.Vlan = 10;
                    Terminal.Ausfuehren(geloest, new Laufzustand(), geloest.Geraete.Single(g => g.Name == "PC-01").Id, "ipconfig /renew");
                    break;
                case "s7":
                    geloest.Geraete.Single(g => g.Name == "SRV-01").DnsEintraege.Add(new DnsEintrag { Name = "www.labor", Adresse = "192.168.1.20" });
                    break;
                case "s8":
                    geloest.Geraete.Single(g => g.Art == GeraeteArt.Router).NatAktiv = true;
                    break;
                case "s9":
                    geloest.Geraete.Single(g => g.Name == "PC-01").Schnittstellen[0].Praefix = 24;
                    break;
                case "s10":
                    geloest.Geraete.Single(g => g.Name == "Router-01").Routen.Add(new Route { Netz = "10.2.2.0", Praefix = 24, NaechsterHop = "10.1.2.2" });
                    geloest.Geraete.Single(g => g.Name == "Router-02").Routen.Add(new Route { Netz = "10.1.1.0", Praefix = 24, NaechsterHop = "10.1.2.1" });
                    break;
            }
            Assert.Null(szene.Pruefen(geloest));
        }
    }

    [Fact]
    public void AufgabenkatalogHatDreiStufenUndEinzigartigeTitel()
    {
        var neu = Aufgabenkatalog.Alle;
        Assert.True(neu.Count >= 75);
        Assert.Equal(neu.Count, neu.Select(a => a.Id).Distinct().Count());
        foreach (var stufe in new[] { 1, 2, 3 })
            Assert.True(neu.Count(a => Aufgabenkatalog.Stufe(a.Id) == stufe) >= 10, "Stufe " + stufe);
        Assert.True(neu.All(a => a.Auftrag.Contains("Das wird geprüft")));
        Assert.True(neu.All(a => !string.IsNullOrWhiteSpace(a.Hinweis)));
    }

    [Fact]
    public void NeueGeraeteUndBefehle()
    {
        var p = Kurs.Netz("buero");
        Assert.Contains(p.Geraete, g => g.Art == GeraeteArt.Drucker);
        var sw = p.Geraete.Single(g => g.Art == GeraeteArt.Switch);
        var pc = p.Geraete.First(g => g.Art == GeraeteArt.Pc);
        Terminal.Ausfuehren(p, new Laufzustand(), pc.Id, "ping 192.168.1.5");
        var z = new Laufzustand();
        Simulator.Ping(p, z, pc.Id, "192.168.1.5", 1);
        Assert.Contains("PC-01", Terminal.Ausfuehren(p, z, sw.Id, "mac -a").Text);
        Assert.Contains("TCP-Verbindung steht", Terminal.Ausfuehren(p, new Laufzustand(), pc.Id, "telnet 192.168.1.5 80").Text);
    }

    static Projekt Netz()
    {
        var p = new Projekt();
        var a = p.Hinzufuegen(GeraeteArt.Pc, 0, 0);
        var b = p.Hinzufuegen(GeraeteArt.Pc, 200, 0);
        var sw = p.Hinzufuegen(GeraeteArt.Switch, 100, 0);
        a.Name = "PC-01";
        b.Name = "PC-02";
        a.Schnittstellen[0].Ipv4 = "192.168.1.10";
        b.Schnittstellen[0].Ipv4 = "192.168.1.20";
        p.Verbinden(a.Id, "Ethernet0", sw.Id, "Fa0/1");
        p.Verbinden(b.Id, "Ethernet0", sw.Id, "Fa0/2");
        return p;
    }
}

public class ReleasePruefungTests
{
    const string HashA = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    const string HashB = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    [Fact]
    public void ReleaseJsonLiefertInstallerUndHash()
    {
        var json = """
        {
          "tag_name": "v0.3.0",
          "draft": false,
          "prerelease": false,
          "body": "NetLab-Setup.exe SHA-256 0000000000000000000000000000000000000000000000000000000000000000",
          "assets": [
            {"name":"NetLab-Setup.exe","browser_download_url":"https://example.test/NetLab-Setup.exe","digest":"sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"},
            {"name":"NetLab-Windows.zip","browser_download_url":"https://example.test/NetLab-Windows.zip","digest":"sha256:fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210"}
          ]
        }
        """;
        var stand = ReleasePruefung.AusJson(json);
        Assert.NotNull(stand);
        Assert.Equal(new Version(0, 3, 0), stand.Version);
        Assert.Equal("https://example.test/NetLab-Setup.exe", stand.SetupUrl);
        Assert.Equal("https://example.test/NetLab-Windows.zip", stand.ZipUrl);
        Assert.Equal(HashA, stand.SetupSha256);
        Assert.Equal(HashB, stand.ZipSha256);
        Assert.True(ReleasePruefung.IstNeuer(stand.Version, ReleasePruefung.VersionAusTag("0.2.0")));
        Assert.False(ReleasePruefung.IstNeuer(stand.Version, new Version(0, 3, 0)));
        Assert.Equal("0.3.0", ReleasePruefung.Anzeige(stand.Version));
    }

    [Fact]
    public void HashKommtAusDemTextWennKeinDigestDabeiIst()
    {
        var json = "{\"tag_name\":\"0.2.1\",\"body\":\"NetLab-Windows.zip  " + HashB + "\\n\",\"assets\":["
            + "{\"name\":\"NetLab-Windows.zip\",\"browser_download_url\":\"https://example.test/NetLab-Windows.zip\"}]}";
        var stand = ReleasePruefung.AusJson(json);
        Assert.NotNull(stand);
        Assert.Equal(HashB, stand.ZipSha256);
        Assert.Null(stand.SetupUrl);
        Assert.Null(stand.SetupSha256);
    }

    [Fact]
    public void EntwurfUndUngueltigesJsonSindKeinRelease()
    {
        Assert.Null(ReleasePruefung.AusJson("{\"tag_name\":\"v1.0.0\",\"draft\":true,\"assets\":[]}"));
        Assert.Null(ReleasePruefung.AusJson("{\"tag_name\":\"v1.0.0\",\"prerelease\":true}"));
        Assert.Null(ReleasePruefung.AusJson("kein json"));
        Assert.Null(ReleasePruefung.AusJson(null));
        Assert.Null(ReleasePruefung.VersionAusTag("beta"));
        Assert.False(ReleasePruefung.IstNeuer(null, new Version(0, 2, 0)));
        Assert.True(ReleasePruefung.IstNeuer(new Version(0, 2, 0), null));
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", ReleasePruefung.Sha256("abc"u8.ToArray()));
    }
}
