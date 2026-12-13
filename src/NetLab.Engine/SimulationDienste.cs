namespace NetLab.Engine;

public readonly record struct AblaufErgebnis(bool Erfolgreich, string Text, IReadOnlyList<Schritt> Schritte);

public static partial class Simulator
{
    public static AblaufErgebnis Dhcp(Projekt projekt, Laufzustand zustand, string geraetId)
    {
        var lauf = new Lauf(projekt, zustand);
        var text = lauf.DhcpAblauf(geraetId);
        return new AblaufErgebnis(text.StartsWith("DHCP-Adresse", StringComparison.Ordinal), text, lauf.Export());
    }

    public static AblaufErgebnis Dns(Projekt projekt, Laufzustand zustand, string geraetId, string name)
    {
        var lauf = new Lauf(projekt, zustand);
        var text = lauf.DnsAblauf(geraetId, name);
        var erfunden = text.Contains("erfunden", StringComparison.OrdinalIgnoreCase);
        var ok = text.StartsWith("Name ", StringComparison.Ordinal) && text.Contains("Adresse ", StringComparison.Ordinal) && !erfunden;
        return new AblaufErgebnis(ok, text, lauf.Export());
    }

    public static AblaufErgebnis Tcp(Projekt projekt, Laufzustand zustand, string geraetId, string ziel, int port)
    {
        var lauf = new Lauf(projekt, zustand);
        var text = lauf.TcpAblauf(geraetId, ziel, port);
        return new AblaufErgebnis(text.StartsWith("TCP-Verbindung steht", StringComparison.Ordinal), text, lauf.Export());
    }

    public static AblaufErgebnis Udp(Projekt projekt, Laufzustand zustand, string geraetId, string ziel, int port)
    {
        var lauf = new Lauf(projekt, zustand);
        var text = lauf.UdpAblauf(geraetId, ziel, port);
        return new AblaufErgebnis(text.StartsWith("UDP-Datagramm angekommen", StringComparison.Ordinal), text, lauf.Export());
    }

    public static PingErgebnis Ping6(Projekt projekt, Laufzustand zustand, string geraetId, string zielText)
    {
        var lauf = new Lauf(projekt, zustand);
        var einzel = lauf.Echo6(geraetId, zielText);
        var ok = einzel.EchoAntwort;
        return new PingErgebnis
        {
            Erfolgreich = ok,
            Kurz = ok ? "Verbindung erfolgreich" : "Verbindung fehlgeschlagen",
            Detail = ok ? "Antwort von " + zielText.Trim() + "." : einzel.Grund ?? "Keine IPv6-Antwort.",
            Antworten = new[] { ok ? "Antwort von " + einzel.AntwortIp + ": Zeit=" + einzel.LaufzeitMs + "ms" : einzel.Grund ?? "Zeitüberschreitung." },
            Gesendet = 1,
            Empfangen = ok ? 1 : 0,
            LaufzeitMs = einzel.LaufzeitMs,
            Schritte = einzel.Schritte
        };
    }

    sealed partial class Lauf
    {
        const int Syn = 1;
        const int Ack = 2;

        readonly List<NatZeile> nat = new();
        readonly List<Fluss> fluesse = new();
        int patPort = 40000;
        string dhcpClientId = "";
        string dhcpClientMac = "";
        bool dhcpFertig;
        string dnsClientId = "";
        bool dnsFertig;
        bool dnsNx;
        string? dnsErgebnisIp;
        bool udpZielErreicht;
        string tcpClientId = "";
        int tcpClientPort;
        bool tcpBestaetigt;
        bool tcpOffen;
        int ndTreffer;

        public List<Schritt> Export() => schritte.ToList();

        public string DhcpAblauf(string geraetId)
        {
            var von = projekt.Finde(geraetId);
            if (von == null) return "Das Gerät gibt es nicht.";
            var port = von.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.Modus == AdressModus.Dhcp);
            if (port == null) return "Keine aktive Schnittstelle im Modus DHCP.";
            dhcpClientId = von.Id;
            dhcpClientMac = port.Mac;
            var discover = Basis("DHCP", "DHCP");
            discover.Id = ++frameNr;
            discover.QuellMac = port.Mac;
            discover.ZielMac = "FF-FF-FF-FF-FF-FF";
            discover.QuellIp = "0.0.0.0";
            discover.ZielIp = "255.255.255.255";
            discover.QuellPort = 68;
            discover.ZielPort = 67;
            discover.DhcpOp = "Discover";
            discover.Groesse = 300;
            Notiz(von, "DHCP", "DHCP Discover von " + port.Mac + ".", false, null, null, null, Info(discover));
            Senden(von.Id, port.Name, discover);
            if (!dhcpFertig || !port.HatIpv4)
                return "Kein DHCP-Angebot. Es wurde keine Adresse erfunden.";
            return "DHCP-Adresse " + port.Ipv4 + "/" + port.Praefix + ", Gateway " + (string.IsNullOrWhiteSpace(port.Gateway) ? "keines" : port.Gateway) + ".";
        }

        public string DnsAblauf(string geraetId, string name)
        {
            var von = projekt.Finde(geraetId);
            if (von == null) return "Das Gerät gibt es nicht.";
            var port = von.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.HatIpv4);
            if (port == null) return "Keine IPv4-Adresse für die DNS-Anfrage.";
            if (string.IsNullOrWhiteSpace(port.Dns) || !Ipv4.Versuchen(port.Dns, out _))
                return "Kein DNS-Server konfiguriert. Es wurde keine Adresse erfunden.";
            if (string.IsNullOrWhiteSpace(name)) return "Verwendung: nslookup <name>";
            dnsClientId = von.Id;
            var rahmen = Basis("IPv4", "UDP");
            rahmen.QuellPort = 53000;
            rahmen.ZielPort = 53;
            rahmen.DnsName = name.Trim();
            rahmen.Ttl = StandardTtl;
            Notiz(von, "DNS", "DNS-Anfrage für " + rahmen.DnsName + " an " + port.Dns + ".", false, null, null, null, Info(rahmen));
            if (!Absenden(von, port, port.Dns, rahmen, port.Ipv4))
                return grund ?? "Die DNS-Anfrage konnte nicht gesendet werden. Es wurde keine Adresse erfunden.";
            if (dnsFertig && !dnsNx && !string.IsNullOrEmpty(dnsErgebnisIp))
                return "Name " + name.Trim() + " Adresse " + dnsErgebnisIp + ".";
            if (dnsFertig && dnsNx)
                return "Name " + name.Trim() + " ist nicht bekannt. Es wurde keine Adresse erfunden.";
            if (udpZielErreicht)
                return "Das Ziel hat keinen DNS-Eintrag für " + name.Trim() + " beantwortet. Es wurde keine Adresse erfunden.";
            return "Der DNS-Server hat nicht geantwortet. Es wurde keine Adresse erfunden.";
        }

        public string TcpAblauf(string geraetId, string ziel, int portNummer)
        {
            var von = projekt.Finde(geraetId);
            if (von == null) return "Das Gerät gibt es nicht.";
            var port = von.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.HatIpv4);
            if (port == null) return von.Name + " hat keine IPv4-Adresse.";
            if (!Ipv4.Versuchen(ziel, out _)) return "Das Ziel ist keine gültige IPv4-Adresse.";
            if (portNummer is < 1 or > 65535) return "Der TCP-Port ist ungültig.";
            tcpClientId = von.Id;
            tcpClientPort = 41000;
            var syn = Basis("IPv4", "TCP");
            syn.TcpFlags = Syn;
            syn.QuellPort = tcpClientPort;
            syn.ZielPort = portNummer;
            syn.Ttl = StandardTtl;
            syn.Kennung = 1;
            Notiz(von, "TCP", "TCP SYN an " + ziel.Trim() + ":" + portNummer + ". Es wird nur der Handshake simuliert, kein Inhalt.", false, null, null, null, Info(syn));
            if (!Absenden(von, port, ziel.Trim(), syn, port.Ipv4))
                return grund ?? "Das TCP-SYN konnte nicht gesendet werden.";
            if (!tcpOffen && grund != null)
                return "Keine TCP-Verbindung. " + grund;
            if (!tcpOffen)
                return "Kein Dienst hat den Handshake auf Port " + portNummer + " abgeschlossen. Eine Sitzung wurde nicht erfunden.";
            var extra = portNummer switch
            {
                443 => " TLS-Inhalt wird nicht simuliert.",
                21 => " FTP überträgt hier keine Datei.",
                _ => ""
            };
            return "TCP-Verbindung steht. " + port.Ipv4 + ":" + tcpClientPort + " — " + ziel.Trim() + ":" + portNummer + "." + extra;
        }

        public string UdpAblauf(string geraetId, string ziel, int portNummer)
        {
            var von = projekt.Finde(geraetId);
            if (von == null) return "Das Gerät gibt es nicht.";
            var port = von.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.HatIpv4);
            if (port == null) return von.Name + " hat keine IPv4-Adresse.";
            if (!Ipv4.Versuchen(ziel, out _)) return "Das Ziel ist keine gültige IPv4-Adresse.";
            var rahmen = Basis("IPv4", "UDP");
            rahmen.QuellPort = 42000;
            rahmen.ZielPort = portNummer;
            rahmen.Ttl = StandardTtl;
            Notiz(von, "UDP", "Ein UDP-Datagramm an " + ziel.Trim() + ":" + portNummer + ".", false, null, null, null, Info(rahmen));
            if (!Absenden(von, port, ziel.Trim(), rahmen, port.Ipv4))
                return grund ?? "Das UDP-Datagramm konnte nicht gesendet werden.";
            return udpZielErreicht
                ? "UDP-Datagramm angekommen an Port " + portNummer + ". Eine Antwort wird nur erzeugt, wenn dort ein Dienst konfiguriert ist."
                : "Das UDP-Datagramm hat das Ziel nicht erreicht.";
        }

        public EinzelEcho Echo6(string geraetId, string zielText)
        {
            schritte.Clear();
            echoAntwort = false;
            zeitUeber = false;
            antwortIp = null;
            grund = null;
            var von = projekt.Finde(geraetId);
            if (von == null) return Fertig("Das Gerät gibt es nicht.");
            if (!von.IstEndgeraet && !von.IstRouter) return Fertig("Ping6 startet an einem PC, Server oder Router.");
            var port = von.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.HatIpv6);
            if (port == null) return Fertig(von.Name + " hat keine IPv6-Adresse. SLAAC und DHCPv6 vergeben hier keine.");
            if (!Ipv6.Versuchen(port.Ipv6, out var eigene)) return Fertig("Die IPv6-Adresse ist ungültig.");
            if (!Ipv6.Versuchen(zielText, out var ziel)) return Fertig("Das Ziel ist keine gültige IPv6-Adresse.");
            if (ziel.Wert == eigene.Wert)
            {
                echoAntwort = true;
                antwortIp = eigene.Text;
                Notiz(von, "ICMPv6", "Ziel ist die eigene IPv6-Adresse. Die Schnittstelle antwortet lokal.", false, null, null, null, null);
                return Fertig(null);
            }
            string hop;
            if (Ipv6.ImNetz(ziel, eigene, port.Ipv6Praefix)) hop = ziel.Text;
            else if (Ipv6.Versuchen(port.Gateway6, out var gw) && Ipv6.ImNetz(gw, eigene, port.Ipv6Praefix)) hop = gw.Text;
            else return Fertig("Das IPv6-Ziel liegt außerhalb des eigenen Netzes und es ist kein Gateway6 konfiguriert.");
            ursprungId = von.Id;
            erwarteteId = 1;
            var mac = Aufloesen6(von, port, hop);
            if (mac == null) return Fertig(grund ?? "Keine ND-Antwort für " + hop + ".");
            var rahmen = Basis("IPv6", "ICMP");
            rahmen.Id = ++frameNr;
            rahmen.QuellMac = port.Mac;
            rahmen.ZielMac = mac;
            rahmen.QuellIp = eigene.Text;
            rahmen.ZielIp = ziel.Text;
            rahmen.IcmpTyp = 128;
            rahmen.Ttl = StandardTtl;
            rahmen.Kennung = erwarteteId;
            rahmen.Groesse = 78;
            Senden(von.Id, port.Name, rahmen);
            if (!echoAntwort && grund == null)
                grund = "Keine ICMPv6-Antwort.";
            return Fertig(echoAntwort ? null : grund);
        }

        void BearbeiteDhcp(Geraet geraet, Schnittstelle port, Rahmen rahmen)
        {
            if ((rahmen.DhcpOp is "Offer" or "Ack") && geraet.Id == dhcpClientId && port.Mac.Equals(rahmen.ZielMac, StringComparison.OrdinalIgnoreCase))
            {
                if (rahmen.DhcpOp == "Offer")
                {
                    Notiz(geraet, "DHCP", "DHCP Offer für " + rahmen.DhcpWunsch + ".", false, null, null, null, Info(rahmen));
                    var anfrage = Basis("DHCP", "DHCP");
                    anfrage.Id = ++frameNr;
                    anfrage.QuellMac = port.Mac;
                    anfrage.ZielMac = "FF-FF-FF-FF-FF-FF";
                    anfrage.QuellIp = "0.0.0.0";
                    anfrage.ZielIp = "255.255.255.255";
                    anfrage.QuellPort = 68;
                    anfrage.ZielPort = 67;
                    anfrage.DhcpOp = "Request";
                    anfrage.DhcpWunsch = rahmen.DhcpWunsch;
                    anfrage.Groesse = 300;
                    Notiz(geraet, "DHCP", "DHCP Request für " + rahmen.DhcpWunsch + ".", false, null, null, null, Info(anfrage));
                    Senden(geraet.Id, port.Name, anfrage);
                    return;
                }
                if (!Ipv4.Versuchen(rahmen.DhcpWunsch, out var zugeteilt)) return;
                port.Ipv4 = zugeteilt.Text;
                port.Praefix = rahmen.DhcpPraefix is > 0 and <= 32 ? rahmen.DhcpPraefix : 24;
                if (Ipv4.Versuchen(rahmen.DhcpGateway, out var gw)) port.Gateway = gw.Text;
                if (Ipv4.Versuchen(rahmen.DhcpDns, out var dns)) port.Dns = dns.Text;
                dhcpFertig = true;
                Notiz(geraet, "DHCP", "DHCP Ack. Adresse " + port.Ipv4 + "/" + port.Praefix + " ist jetzt konfiguriert.", false, null, null, null, Info(rahmen));
                return;
            }
            if (rahmen.DhcpOp is not ("Discover" or "Request") || geraet.Dhcp == null) return;
            var pool = geraet.Dhcp;
            var praefix = pool.Praefix == 0 ? 24 : pool.Praefix;
            if (!Ipv4.Versuchen(pool.Start, out var start)) return;
            var serverPort = geraet.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.HatIpv4 && Ipv4.Versuchen(s.Ipv4, out var ip) && Ipv4.ImNetz(start, ip, praefix));
            if (serverPort == null) return;
            var vlan = rahmen.Vlan == 0 ? 1 : rahmen.Vlan;
            if (pool.Vlan != 0 && pool.Vlan != vlan) return;
            if (serverPort.VlanModus == PortModus.Access && (serverPort.Vlan == 0 ? 1 : serverPort.Vlan) != vlan) return;
            string? wahl = null;
            if (rahmen.DhcpOp == "Request" && Ipv4.Versuchen(rahmen.DhcpWunsch, out var wunsch) && IpFrei(wunsch.Text, rahmen.QuellMac))
                wahl = wunsch.Text;
            wahl ??= NaechsteFreie(pool, rahmen.QuellMac);
            if (wahl == null)
            {
                Notiz(geraet, "DHCP", "Der DHCP-Pool hat keine freie Adresse. Es wird keine Adresse erfunden.", true, "Pool leer", null, null, Info(rahmen));
                return;
            }
            zustand.DhcpVergeben[wahl] = rahmen.QuellMac;
            var op = rahmen.DhcpOp == "Discover" ? "Offer" : "Ack";
            var antwort = Basis("DHCP", "DHCP");
            antwort.Id = ++frameNr;
            antwort.QuellMac = serverPort.Mac;
            antwort.ZielMac = rahmen.QuellMac;
            antwort.QuellIp = serverPort.Ipv4;
            antwort.ZielIp = wahl;
            antwort.QuellPort = 67;
            antwort.ZielPort = 68;
            antwort.DhcpOp = op;
            antwort.DhcpWunsch = wahl;
            antwort.DhcpGateway = string.IsNullOrWhiteSpace(pool.Gateway) ? serverPort.Ipv4 : pool.Gateway;
            antwort.DhcpDns = pool.Dns;
            antwort.DhcpPraefix = praefix;
            antwort.Vlan = vlan;
            antwort.Groesse = 300;
            Notiz(geraet, "DHCP", "DHCP " + op + " " + wahl + " an " + rahmen.QuellMac + ", VLAN " + vlan + ".", false, null, null, null, Info(antwort));
            Senden(geraet.Id, serverPort.Name, antwort);
        }

        void BearbeiteTcp(Geraet geraet, Schnittstelle port, Rahmen rahmen)
        {
            if (rahmen.TcpFlags == Syn && Hoert(geraet, rahmen.ZielPort))
            {
                var hinweis = rahmen.ZielPort switch
                {
                    443 => " HTTPS nimmt den Handshake an. Ein Zertifikat und der TLS-Inhalt werden nicht simuliert.",
                    21 => " FTP nimmt den Handshake an. Eine Datei wird nicht übertragen.",
                    _ => ""
                };
                Notiz(geraet, "TCP", "SYN an Port " + rahmen.ZielPort + " angenommen." + hinweis, false, null, null, null, Info(rahmen));
                MerkeSitzung(geraet, port.Ipv4, rahmen.ZielPort, rahmen.QuellIp ?? "", rahmen.QuellPort, "SYN_EMPFANGEN");
                var antwort = rahmen.Kopie();
                antwort.L4 = "TCP";
                antwort.Art = "IPv4";
                antwort.TcpFlags = Syn | Ack;
                antwort.IcmpTyp = -1;
                antwort.QuellPort = rahmen.ZielPort;
                antwort.ZielPort = rahmen.QuellPort;
                antwort.Ttl = 0;
                Absenden(geraet, port, rahmen.QuellIp ?? "", antwort, port.Ipv4);
                return;
            }
            if (rahmen.TcpFlags == Syn)
            {
                Notiz(geraet, "TCP", "Port " + rahmen.ZielPort + " ist geschlossen. Es wird keine Sitzung erfunden.", true, "Port geschlossen", null, null, Info(rahmen));
                return;
            }
            if (rahmen.TcpFlags == (Syn | Ack) && geraet.Id == tcpClientId && rahmen.ZielPort == tcpClientPort)
            {
                Notiz(geraet, "TCP", "SYN-ACK von " + rahmen.QuellIp + ":" + rahmen.QuellPort + ".", false, null, null, null, Info(rahmen));
                var bestaetigung = rahmen.Kopie();
                bestaetigung.L4 = "TCP";
                bestaetigung.Art = "IPv4";
                bestaetigung.TcpFlags = Ack;
                bestaetigung.IcmpTyp = -1;
                bestaetigung.QuellPort = tcpClientPort;
                bestaetigung.ZielPort = rahmen.QuellPort;
                bestaetigung.Ttl = 0;
                Absenden(geraet, port, rahmen.QuellIp ?? "", bestaetigung, port.Ipv4);
                if (tcpBestaetigt)
                {
                    tcpOffen = true;
                    MerkeSitzung(geraet, port.Ipv4, tcpClientPort, rahmen.QuellIp ?? "", rahmen.QuellPort, "ESTABLISHED");
                }
                return;
            }
            if (rahmen.TcpFlags == Ack && Hoert(geraet, rahmen.ZielPort))
            {
                tcpBestaetigt = true;
                MerkeSitzung(geraet, port.Ipv4, rahmen.ZielPort, rahmen.QuellIp ?? "", rahmen.QuellPort, "ESTABLISHED");
                Notiz(geraet, "TCP", "ACK angekommen. Der Handshake ist fertig. Nutzdaten werden nicht simuliert.", false, null, null, null, Info(rahmen));
            }
        }

        void BearbeiteUdp(Geraet geraet, Schnittstelle port, Rahmen rahmen)
        {
            udpZielErreicht = true;
            if (geraet.Id == dnsClientId && rahmen.QuellPort == 53)
            {
                dnsFertig = true;
                dnsNx = rahmen.DnsNx || string.IsNullOrWhiteSpace(rahmen.DnsAdresse);
                dnsErgebnisIp = dnsNx ? null : rahmen.DnsAdresse;
                Notiz(geraet, "DNS", dnsNx
                    ? "DNS-Antwort: Name nicht bekannt."
                    : "DNS-Antwort: " + rahmen.DnsName + " ist " + rahmen.DnsAdresse + ".", false, null, null, null, Info(rahmen));
                return;
            }
            if (rahmen.ZielPort == 53 && !string.IsNullOrWhiteSpace(rahmen.DnsName))
            {
                if (geraet.DnsEintraege.Count == 0)
                {
                    Notiz(geraet, "DNS", "Hier ist kein DNS-Dienst konfiguriert. Es wird kein Name erfunden.", true, "Kein DNS", null, null, Info(rahmen));
                    return;
                }
                var eintrag = geraet.DnsEintraege.FirstOrDefault(e => e.Name.Equals(rahmen.DnsName, StringComparison.OrdinalIgnoreCase));
                var bekannt = eintrag != null && Ipv4.Versuchen(eintrag.Adresse, out _);
                var antwort = rahmen.Kopie();
                antwort.L4 = "UDP";
                antwort.Art = "IPv4";
                antwort.IcmpTyp = -1;
                antwort.QuellPort = 53;
                antwort.ZielPort = rahmen.QuellPort;
                antwort.DnsName = rahmen.DnsName;
                antwort.DnsAdresse = bekannt ? eintrag!.Adresse : null;
                antwort.DnsNx = !bekannt;
                antwort.Ttl = 0;
                Notiz(geraet, "DNS", bekannt
                    ? "DNS-Eintrag " + rahmen.DnsName + " → " + eintrag!.Adresse + "."
                    : "Kein Eintrag für " + rahmen.DnsName + ". Es wird keine Adresse erfunden.", false, null, null, null, Info(rahmen));
                Absenden(geraet, port, rahmen.QuellIp ?? "", antwort, port.Ipv4);
                return;
            }
            Notiz(geraet, "UDP", "UDP-Datagramm an Port " + rahmen.ZielPort + " angekommen. Dort antwortet kein konfigurierter Dienst.", false, null, null, null, Info(rahmen));
        }

        void BearbeiteNd(Geraet geraet, Schnittstelle port, Rahmen rahmen)
        {
            var eigene = Ipv6.Versuchen(port.Ipv6, out var eigeneAdresse) ? eigeneAdresse : default;
            var gesucht = Ipv6.Versuchen(rahmen.ZielIp, out var zielAdresse) ? zielAdresse : default;
            if (!rahmen.ArpAntwort && port.HatIpv6 && eigene.Wert == gesucht.Wert && gesucht.Wert != 0)
            {
                ndTreffer++;
                var antwort = Basis("ND", "ND");
                antwort.Id = ++frameNr;
                antwort.QuellMac = port.Mac;
                antwort.ZielMac = rahmen.QuellMac;
                antwort.QuellIp = eigene.Text;
                antwort.ZielIp = Ipv6Text(rahmen.QuellIp);
                antwort.ArpAntwort = true;
                antwort.Groesse = 32;
                var zielGeraet = projekt.Geraete.FirstOrDefault(g => g.Schnittstellen.Any(s => s.Mac.Equals(rahmen.QuellMac, StringComparison.OrdinalIgnoreCase)));
                if (zielGeraet != null) NachbarCache(zielGeraet.Id)[eigene.Text] = port.Mac;
                Notiz(geraet, "ND", geraet.Name + " nennt für " + eigene.Text + " die MAC " + port.Mac + ". Solicited-Node-Multicast ist hier als Broadcast vereinfacht.", false, null, null, null, Info(antwort));
                Senden(geraet.Id, port.Name, antwort);
            }
            else if (rahmen.ArpAntwort && port.Mac.Equals(rahmen.ZielMac, StringComparison.OrdinalIgnoreCase))
            {
                NachbarCache(geraet.Id)[Ipv6Text(rahmen.QuellIp)] = rahmen.QuellMac;
                Notiz(geraet, "ND", "Nachbar " + rahmen.QuellIp + " ist " + rahmen.QuellMac + ".", false, null, null, null, Info(rahmen));
            }
        }

        void BearbeiteIpv6(Geraet geraet, Schnittstelle port, Rahmen rahmen)
        {
            if (!Darf(geraet, rahmen))
            {
                Notiz(geraet, "Firewall", grund ?? "Die Regel verwirft das Paket.", true, "Gefiltert", null, null, Info(rahmen));
                return;
            }
            if (!Ipv6.Versuchen(rahmen.ZielIp, out var ziel)) return;
            var eigene = geraet.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.HatIpv6 && Ipv6.Versuchen(s.Ipv6, out var ip) && ip.Wert == ziel.Wert);
            if (eigene != null && rahmen.IcmpTyp == 128)
            {
                Notiz(geraet, "ICMPv6", "Echo Request für " + rahmen.ZielIp + " angenommen.", false, null, null, null, Info(rahmen));
                var antwort = Basis("IPv6", "ICMP");
                antwort.IcmpTyp = 129;
                antwort.Kennung = rahmen.Kennung;
                antwort.Groesse = 78;
                antwort.Ttl = StandardTtl;
                Absenden6(geraet, eigene, rahmen.QuellIp ?? "", antwort, false);
                return;
            }
            if (eigene != null && rahmen.IcmpTyp == 129 && geraet.Id == ursprungId)
            {
                echoAntwort = true;
                antwortIp = rahmen.QuellIp;
                Notiz(geraet, "ICMPv6", "Echo Reply von " + rahmen.QuellIp + " ist angekommen.", false, null, null, null, Info(rahmen));
                return;
            }
            if (eigene != null || !geraet.IstRouter) return;
            if (rahmen.Ttl <= 1)
            {
                grund ??= "TTL der IPv6-Weiterleitung ist abgelaufen.";
                Notiz(geraet, "ICMPv6", grund, true, "TTL abgelaufen", null, null, Info(rahmen));
                return;
            }
            var weiter = rahmen.Kopie();
            weiter.Ttl = rahmen.Ttl - 1;
            Notiz(geraet, "IPv6", "IPv6-Weiterleitung nach " + rahmen.ZielIp + ", TTL " + rahmen.Ttl + " → " + weiter.Ttl + ".", false, null, null, null, Info(rahmen));
            Absenden6(geraet, port, rahmen.ZielIp ?? "", weiter, true);
        }

        bool Absenden(Geraet von, Schnittstelle start, string zielText, Rahmen rahmen, string vonIp)
        {
            if (!Ipv4.Versuchen(zielText, out var ziel))
            {
                grund ??= "Zieladresse ungültig.";
                return false;
            }
            Schnittstelle port;
            string hop;
            if (von.IstRouter)
            {
                if (!RouteFinden(von, ziel, out hop, out port, out var warum))
                {
                    grund ??= warum;
                    Notiz(von, rahmen.L4, warum ?? "Keine Route.", true, warum, null, null, Info(rahmen));
                    return false;
                }
            }
            else
            {
                port = von.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.Ipv4 == vonIp) ?? start;
                if (!port.HatIpv4 || !Ipv4.Versuchen(port.Ipv4, out var eigene)) return false;
                if (Ipv4.ImNetz(ziel, eigene, port.Praefix)) hop = ziel.Text;
                else if (Ipv4.Versuchen(port.Gateway, out var gw) && Ipv4.ImNetz(gw, eigene, port.Praefix)) hop = gw.Text;
                else
                {
                    grund ??= von.Name + " findet für das Paket keinen nächsten Hop.";
                    Notiz(von, rahmen.L4, grund, true, "Kein Rückweg", null, null, Info(rahmen));
                    return false;
                }
            }
            var mac = Aufloesen(von, port, hop);
            if (mac == null) return false;
            rahmen.Id = ++frameNr;
            rahmen.QuellMac = port.Mac;
            rahmen.ZielMac = mac;
            rahmen.QuellIp = port.Ipv4;
            rahmen.ZielIp = ziel.Text;
            rahmen.Art = "IPv4";
            if (rahmen.Ttl <= 0) rahmen.Ttl = StandardTtl;
            Senden(von.Id, port.Name, rahmen);
            return true;
        }

        bool Absenden6(Geraet von, Schnittstelle start, string zielText, Rahmen rahmen, bool quelleBehalten)
        {
            if (!Ipv6.Versuchen(zielText, out var ziel)) return false;
            Schnittstelle? port;
            string hop;
            if (von.IstRouter)
            {
                port = von.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.HatIpv6 && Ipv6.Versuchen(s.Ipv6, out var ip) && Ipv6.ImNetz(ziel, ip, s.Ipv6Praefix));
                if (port == null)
                {
                    grund ??= von.Name + " hat keine IPv6-Route zum Ziel " + ziel.Text + ".";
                    Notiz(von, "IPv6", grund, true, "Keine Route", null, null, Info(rahmen));
                    return false;
                }
                hop = ziel.Text;
            }
            else
            {
                port = start;
                if (!Ipv6.Versuchen(port.Ipv6, out var eigene)) return false;
                if (Ipv6.ImNetz(ziel, eigene, port.Ipv6Praefix)) hop = ziel.Text;
                else if (Ipv6.Versuchen(port.Gateway6, out var gw) && Ipv6.ImNetz(gw, eigene, port.Ipv6Praefix)) hop = gw.Text;
                else
                {
                    grund ??= "Kein IPv6-Gateway für den Rückweg.";
                    return false;
                }
            }
            var mac = Aufloesen6(von, port, hop);
            if (mac == null) return false;
            rahmen.Id = ++frameNr;
            rahmen.QuellMac = port.Mac;
            rahmen.ZielMac = mac;
            if (!quelleBehalten) rahmen.QuellIp = port.Ipv6;
            rahmen.ZielIp = ziel.Text;
            rahmen.Art = "IPv6";
            if (rahmen.Ttl <= 0) rahmen.Ttl = StandardTtl;
            Senden(von.Id, port.Name, rahmen);
            return true;
        }

        string? Aufloesen6(Geraet geraet, Schnittstelle port, string ip)
        {
            var cache = NachbarCache(geraet.Id);
            var schluessel = Ipv6Text(ip);
            if (cache.TryGetValue(schluessel, out var bekannt)) return bekannt;
            ndTreffer = 0;
            var anfrage = Basis("ND", "ND");
            anfrage.Id = ++frameNr;
            anfrage.QuellMac = port.Mac;
            anfrage.ZielMac = "FF-FF-FF-FF-FF-FF";
            anfrage.QuellIp = Ipv6Text(port.Ipv6);
            anfrage.ZielIp = schluessel;
            anfrage.Groesse = 32;
            Notiz(geraet, "ND", "Nachbaranfrage: Wer hat " + ip + "? Das ist ein Broadcast, kein Solicited-Node-Multicast.", false, null, null, null, Info(anfrage));
            Senden(geraet.Id, port.Name, anfrage);
            if (ndTreffer > 1)
            {
                grund = "Mehrere Geräte antworten auf " + ip + ".";
                return null;
            }
            if (cache.TryGetValue(schluessel, out bekannt)) return bekannt;
            grund = "Keine ND-Antwort für " + ip + ".";
            return null;
        }

        bool Darf(Geraet geraet, Rahmen rahmen)
        {
            if (PasstFluss(rahmen)) return true;
            foreach (var regel in geraet.Filter)
            {
                if (!RegelPasst(regel, rahmen)) continue;
                if (regel.Aktion == FilterAktion.Verbieten)
                    grund ??= geraet.Name + " verbietet " + TransportName(rahmen) + ".";
                else MerkFluss(rahmen);
                return regel.Aktion == FilterAktion.Erlauben;
            }
            if (geraet.Art == GeraeteArt.Firewall || geraet.Filter.Count > 0)
            {
                grund ??= geraet.Name + " verwirft das Paket. Es passt auf keine Erlauben-Regel.";
                return false;
            }
            return true;
        }

        void NatAufEgress(Geraet router, Schnittstelle ausgang, Rahmen weiter)
        {
            if (!router.NatAktiv || string.IsNullOrWhiteSpace(router.NatAussen)) return;
            if (!ausgang.Name.Equals(router.NatAussen, StringComparison.OrdinalIgnoreCase)) return;
            if (router.Schnittstellen.Any(s => s.HatIpv4 && s.Ipv4 == weiter.QuellIp)) return;
            var l4 = string.IsNullOrEmpty(weiter.L4) ? "ICMP" : weiter.L4;
            var zeile = new NatZeile
            {
                InnenIp = weiter.QuellIp ?? "",
                AussenIp = ausgang.Ipv4,
                FernIp = weiter.ZielIp ?? "",
                L4 = l4,
                Kennung = weiter.Kennung,
                InnenPort = weiter.QuellPort,
                FernPort = weiter.ZielPort,
                AussenPort = l4 is "TCP" or "UDP" ? ++patPort : weiter.Kennung
            };
            nat.Add(zeile);
            var vorher = weiter.QuellIp;
            weiter.QuellIp = ausgang.Ipv4;
            if (l4 is "TCP" or "UDP") weiter.QuellPort = zeile.AussenPort;
            Notiz(router, "NAT", "NAT: " + vorher + " wird zu " + ausgang.Ipv4 + " auf " + ausgang.Name + ".", false, null, null, null, Info(weiter));
        }

        bool NatZurueck(Geraet router, Rahmen rahmen)
        {
            if (!router.NatAktiv || string.IsNullOrWhiteSpace(router.NatAussen)) return false;
            var l4 = string.IsNullOrEmpty(rahmen.L4) ? "ICMP" : rahmen.L4;
            var zeile = nat.LastOrDefault(z =>
                z.AussenIp == rahmen.ZielIp && z.FernIp == rahmen.QuellIp && z.L4 == l4
                && (l4 is "TCP" or "UDP"
                    ? z.AussenPort == rahmen.ZielPort && z.FernPort == rahmen.QuellPort
                    : z.Kennung == rahmen.Kennung));
            if (zeile == null) return false;
            rahmen.ZielIp = zeile.InnenIp;
            if (l4 is "TCP" or "UDP") rahmen.ZielPort = zeile.InnenPort;
            return true;
        }

        static void UebernimmTransport(Rahmen ziel, Rahmen quelle)
        {
            if (!string.IsNullOrEmpty(quelle.L4)) ziel.L4 = quelle.L4;
            ziel.QuellPort = quelle.QuellPort;
            ziel.ZielPort = quelle.ZielPort;
            ziel.TcpFlags = quelle.TcpFlags;
            ziel.DnsName = quelle.DnsName;
            ziel.DnsAdresse = quelle.DnsAdresse;
            ziel.DnsNx = quelle.DnsNx;
            ziel.DhcpOp = quelle.DhcpOp;
        }

        void MerkeSitzung(Geraet geraet, string lokalIp, int lokalPort, string fernIp, int fernPort, string zustandName)
        {
            var vorhanden = zustand.Sitzungen.FirstOrDefault(s => s.GeraetId == geraet.Id && s.LokalPort == lokalPort && s.FernIp == fernIp && s.FernPort == fernPort);
            if (vorhanden == null)
            {
                zustand.Sitzungen.Add(new Sitzung
                {
                    GeraetId = geraet.Id,
                    Protokoll = "TCP",
                    LokalIp = lokalIp,
                    LokalPort = lokalPort,
                    FernIp = fernIp,
                    FernPort = fernPort,
                    Zustand = zustandName
                });
            }
            else vorhanden.Zustand = zustandName;
        }

        string? NaechsteFreie(DhcpPool pool, string mac)
        {
            if (!Ipv4.Versuchen(pool.Start, out var start)) return null;
            if (!Ipv4.Versuchen(pool.Ende, out var ende)) ende = start;
            if (ende.Wert < start.Wert || ende.Wert - start.Wert > 1024) return null;
            for (var wert = start.Wert; wert <= ende.Wert; wert++)
            {
                var text = new Ipv4(wert).Text;
                if (IpFrei(text, mac)) return text;
            }
            return null;
        }

        bool IpFrei(string ip, string mac)
        {
            if (zustand.DhcpVergeben.TryGetValue(ip, out var belegt) && !belegt.Equals(mac, StringComparison.OrdinalIgnoreCase))
                return false;
            foreach (var geraet in projekt.Geraete)
                foreach (var schnitt in geraet.Schnittstellen)
                    if (schnitt.HatIpv4 && schnitt.Ipv4.Equals(ip, StringComparison.OrdinalIgnoreCase) && !schnitt.Mac.Equals(mac, StringComparison.OrdinalIgnoreCase))
                        return false;
            return true;
        }

        Dictionary<string, string> NachbarCache(string id)
        {
            if (!zustand.Nachbar.TryGetValue(id, out var cache))
                zustand.Nachbar[id] = cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return cache;
        }

        static string Ipv6Text(string? text) => Ipv6.Versuchen(text, out var adresse) ? adresse.Text : text ?? "";

        static Rahmen Basis(string art, string l4) => new() { Art = art, L4 = l4, IcmpTyp = -1 };

        static bool Hoert(Geraet geraet, int port) => port switch
        {
            80 => geraet.Http,
            443 => geraet.Https,
            21 => geraet.Ftp,
            53 => geraet.DnsEintraege.Count > 0,
            _ => false
        };

        void MerkFluss(Rahmen rahmen)
        {
            fluesse.Add(new Fluss
            {
                L4 = string.IsNullOrEmpty(rahmen.L4) ? "ICMP" : rahmen.L4,
                A = rahmen.QuellIp ?? "",
                B = rahmen.ZielIp ?? "",
                Ap = rahmen.QuellPort,
                Bp = rahmen.ZielPort,
                Kennung = rahmen.Kennung
            });
        }

        bool PasstFluss(Rahmen rahmen)
        {
            var l4 = string.IsNullOrEmpty(rahmen.L4) ? "ICMP" : rahmen.L4;
            return fluesse.Any(f => f.L4 == l4 && f.A == (rahmen.ZielIp ?? "") && f.B == (rahmen.QuellIp ?? "")
                && (l4 is "TCP" or "UDP" ? f.Ap == rahmen.ZielPort && f.Bp == rahmen.QuellPort : f.Kennung == rahmen.Kennung));
        }

        static bool RegelPasst(FilterRegel regel, Rahmen rahmen)
        {
            var art = TransportVon(rahmen);
            if (regel.Transport != TransportArt.Beliebig && regel.Transport != art) return false;
            if (regel.QuellPort != 0 && regel.QuellPort != rahmen.QuellPort) return false;
            if (regel.ZielPort != 0 && regel.ZielPort != rahmen.ZielPort) return false;
            if (!NetzPasst(regel.QuellNetz, regel.QuellPraefix, rahmen.QuellIp)) return false;
            if (!NetzPasst(regel.ZielNetz, regel.ZielPraefix, rahmen.ZielIp)) return false;
            return true;
        }

        static TransportArt TransportVon(Rahmen rahmen) => rahmen.L4 switch
        {
            "TCP" => TransportArt.Tcp,
            "UDP" or "DHCP" => TransportArt.Udp,
            "ICMP" => TransportArt.Icmp,
            _ when rahmen.Art is "IPv6" or "IPv4" => TransportArt.Icmp,
            _ => TransportArt.Beliebig
        };

        static string TransportName(Rahmen rahmen) => TransportVon(rahmen).ToString().ToUpperInvariant();

        static bool NetzPasst(string netz, int praefix, string? ip)
        {
            if (string.IsNullOrWhiteSpace(netz)) return true;
            if (!Ipv4.Versuchen(ip, out var adresse) || !Ipv4.Versuchen(netz, out var basis)) return false;
            return Ipv4.ImNetz(adresse, basis, praefix == 0 ? 32 : praefix);
        }

        sealed class Fluss
        {
            public string L4 = "";
            public string A = "";
            public string B = "";
            public int Ap;
            public int Bp;
            public int Kennung;
        }

        sealed class NatZeile
        {
            public string InnenIp = "";
            public string AussenIp = "";
            public string FernIp = "";
            public string L4 = "";
            public int Kennung;
            public int InnenPort;
            public int AussenPort;
            public int FernPort;
        }
    }
}
