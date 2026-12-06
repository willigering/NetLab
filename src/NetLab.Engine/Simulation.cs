namespace NetLab.Engine;

/// <summary>
/// Ereignisbasierte Simulation. Es werden keine Sockets geöffnet und keine Pakete
/// in das physische Netzwerk gesendet.
/// </summary>
public static partial class Simulator
{
    public const int StandardTtl = 64;

    public static PingErgebnis Ping(Projekt projekt, Laufzustand zustand, string geraetId, string zielText, int wiederholungen = 4)
    {
        wiederholungen = Math.Clamp(wiederholungen, 1, 8);
        var zeilen = new List<string>();
        var schritte = new List<Schritt>();
        var empfangen = 0;
        var letzteMs = 0;
        string? fehler = null;
        for (var i = 0; i < wiederholungen; i++)
        {
            var lauf = new Lauf(projekt, zustand);
            var einzel = lauf.Echo(geraetId, zielText, StandardTtl, echoWollen: true);
            schritte.AddRange(einzel.Schritte);
            if (einzel.EchoAntwort)
            {
                empfangen++;
                letzteMs = einzel.LaufzeitMs;
                zeilen.Add("Antwort von " + einzel.AntwortIp + ": Zeit=" + einzel.LaufzeitMs + "ms");
            }
            else
            {
                fehler ??= einzel.Grund ?? "Zeitüberschreitung der Anforderung.";
                zeilen.Add(fehler);
                break;
            }
        }
        var gesendet = zeilen.Count;
        var ok = empfangen == wiederholungen;
        return new PingErgebnis
        {
            Erfolgreich = ok,
            Kurz = ok ? "Verbindung erfolgreich" : "Verbindung fehlgeschlagen",
            Detail = ok
                ? "Antwort von " + zielText.Trim() + "."
                : fehler ?? "Die Anfrage wurde nicht beantwortet.",
            Antworten = zeilen,
            Gesendet = gesendet,
            Empfangen = empfangen,
            LaufzeitMs = letzteMs,
            Schritte = schritte
        };
    }

    public static TracertErgebnis Tracert(Projekt projekt, Laufzustand zustand, string geraetId, string zielText)
    {
        var zeilen = new List<string>();
        var hops = new List<string>();
        var schritte = new List<Schritt>();
        for (var ttl = 1; ttl <= 8; ttl++)
        {
            var lauf = new Lauf(projekt, zustand);
            var einzel = lauf.Echo(geraetId, zielText, ttl, echoWollen: true);
            schritte.AddRange(einzel.Schritte);
            if (einzel.ZeitUeberschritten && !string.IsNullOrEmpty(einzel.AntwortIp))
            {
                hops.Add(einzel.AntwortIp);
                zeilen.Add(ttl + "  " + einzel.AntwortIp + "  " + einzel.LaufzeitMs + " ms");
                continue;
            }
            if (einzel.EchoAntwort)
            {
                hops.Add(einzel.AntwortIp ?? zielText.Trim());
                zeilen.Add(ttl + "  " + (einzel.AntwortIp ?? zielText.Trim()) + "  " + einzel.LaufzeitMs + " ms  Ziel");
                return new TracertErgebnis(true, zeilen, hops, schritte, null);
            }
            return new TracertErgebnis(false, zeilen, hops, schritte, einzel.Grund ?? "Die Route bricht ab.");
        }
        return new TracertErgebnis(false, zeilen, hops, schritte, "Hop-Limit der Verfolgung erreicht.");
    }

    public static IReadOnlyList<string> Konflikte(Projekt projekt)
    {
        var meldungen = new List<string>();
        var gesehen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var geraet in projekt.Geraete.Where(g => !g.IstSwitch))
        {
            foreach (var port in geraet.Schnittstellen.Where(p => p.Aktiv && p.HatIpv4))
            {
                if (gesehen.TryGetValue(port.Ipv4, out var vorher))
                    meldungen.Add("IP-Adresskonflikt: " + port.Ipv4 + " auf " + vorher + " und " + geraet.Name + ".");
                else
                    gesehen[port.Ipv4] = geraet.Name + " " + port.Name;
            }
        }
        return meldungen;
    }

    sealed partial class Lauf
    {
        readonly Projekt projekt;
        readonly Laufzustand zustand;
        readonly List<Schritt> schritte = new();
        readonly HashSet<(string Switch, int Frame)> gesehen = new();
        int budget = 600;
        int frameNr;
        int laufzeit;
        bool echoAntwort;
        bool zeitUeber;
        string? antwortIp;
        string? grund;
        int erwarteteId = 1;
        string ursprungId = "";
        int arpTreffer;

        public Lauf(Projekt projekt, Laufzustand zustand)
        {
            this.projekt = projekt;
            this.zustand = zustand;
        }

        public EinzelEcho Echo(string geraetId, string zielText, int ttl, bool echoWollen)
        {
            schritte.Clear();
            echoAntwort = false;
            zeitUeber = false;
            antwortIp = null;
            grund = null;
            var von = projekt.Finde(geraetId);
            if (von == null)
                return Fertig("Das Gerät gibt es nicht.");
            if (!von.IstEndgeraet && !von.IstRouter)
                return Fertig("Ping startet an einem PC, Server oder Router.");
            var port = von.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.HatIpv4) ?? von.Schnittstellen.FirstOrDefault();
            if (port == null)
                return Fertig(von.Name + " hat keine Schnittstelle.");
            if (!port.Aktiv)
                return Fertig("Die Schnittstelle " + port.Name + " an " + von.Name + " ist deaktiviert.");
            if (port.Modus == AdressModus.Dhcp && !port.HatIpv4)
                return Fertig(von.Name + " hat keine IPv4-Adresse. ipconfig /renew fragt einen DHCP-Server im selben VLAN. Ohne Angebot bleibt die Schnittstelle leer.");
            if (!port.HatIpv4 || !Ipv4.Versuchen(port.Ipv4, out var eigene))
                return Fertig(von.Name + " hat keine gültige IPv4-Adresse.");
            if (!Ipv4.IstGueltigesPraefix(port.Praefix))
                return Fertig("Das Präfix an " + von.Name + " ist ungültig.");
            if (!Ipv4.Versuchen(zielText, out var ziel))
                return Fertig("Das Ziel ist keine gültige IPv4-Adresse.");
            if (ziel.Wert == eigene.Wert)
            {
                Notiz(von, "ICMP", "Ziel ist die eigene Adresse. Die Schnittstelle antwortet lokal.", false, null, null, null, Paket(von, port, eigene, eigene, "ICMP Echo Reply", 64));
                echoAntwort = true;
                antwortIp = eigene.Text;
                return Fertig(null);
            }
            var broadcast = Ipv4.Broadcast(eigene, port.Praefix);
            if (broadcast is { } bc && ziel.Wert == bc.Wert)
                return Fertig("Die Broadcast-Adresse ist kein einzelnes Ping-Ziel.");

            ursprungId = von.Id;
            string naechster;
            if (Ipv4.ImNetz(ziel, eigene, port.Praefix))
                naechster = ziel.Text;
            else if (Ipv4.Versuchen(port.Gateway, out var gw))
            {
                if (!Ipv4.ImNetz(gw, eigene, port.Praefix))
                    return Fertig("Das Standardgateway " + port.Gateway + " liegt nicht im Netz von " + von.Name + ".");
                naechster = gw.Text;
                Notiz(von, "IPv4", "Ziel " + ziel.Text + " liegt außerhalb des eigenen Netzes. Nächster Hop ist " + naechster + ".", false, null, null, null, null);
            }
            else
                return Fertig("Das Ziel liegt außerhalb des Netzes von " + von.Name + " und es ist kein Standardgateway konfiguriert.");

            var mac = Aufloesen(von, port, naechster);
            if (mac == null)
                return Fertig(grund ?? "Keine ARP-Antwort für " + naechster + ".");
            var rahmen = NeuerIpRahmen(port.Mac, mac, eigene.Text, ziel.Text, ttl, icmp: 8, id: erwarteteId);
            Senden(von.Id, port.Name, rahmen);
            if (!echoAntwort && grund == null)
                grund = "Keine ICMP-Antwort. Es gibt keinen funktionierenden Rückweg oder das Ziel verwirft das Paket.";
            _ = echoWollen;
            return Fertig(echoAntwort ? null : grund);
        }

        EinzelEcho Fertig(string? fehler)
        {
            if (fehler != null) grund = fehler;
            return new EinzelEcho(echoAntwort, zeitUeber, antwortIp, laufzeit == 0 ? 1 : laufzeit, grund, schritte.ToList());
        }

        string? Aufloesen(Geraet geraet, Schnittstelle port, string ip)
        {
            var cache = Cache(geraet.Id);
            if (cache.TryGetValue(ip, out var bekannt))
            {
                Notiz(geraet, "ARP", "MAC für " + ip + " steht im Cache: " + bekannt + ".", false, null, null, null, null);
                return bekannt;
            }
            arpTreffer = 0;
            var anfrage = new Rahmen
            {
                Id = ++frameNr,
                QuellMac = port.Mac,
                ZielMac = "FF-FF-FF-FF-FF-FF",
                Art = "ARP",
                QuellIp = port.Ipv4,
                ZielIp = ip,
                ArpAntwort = false,
                IcmpTyp = 0,
                Ttl = 0,
                Groesse = 42
            };
            Notiz(geraet, "ARP", "ARP-Anfrage: Wer hat " + ip + "?", false, null, null, null, Info(anfrage));
            Senden(geraet.Id, port.Name, anfrage);
            if (arpTreffer > 1)
            {
                grund = "IP-Adresskonflikt bei " + ip + ". Mehrere Geräte antworten auf dieselbe Adresse.";
                return null;
            }
            if (cache.TryGetValue(ip, out bekannt)) return bekannt;
            grund = "Keine ARP-Antwort für " + ip + ". Das Gerät ist nicht erreichbar oder die Adresse ist falsch.";
            return null;
        }

        void Senden(string geraetId, string portName, Rahmen rahmen, bool flutPort = false)
        {
            if (--budget < 0)
            {
                grund ??= "Die Simulation wurde begrenzt, damit eine Schleife nicht endlos weiterläuft.";
                return;
            }
            var von = projekt.Finde(geraetId);
            var port = von?.Port(portName);
            if (von == null || port == null) return;
            if (!port.Aktiv)
            {
                Notiz(von, rahmen.Art, port.Name + " ist deaktiviert. Der Rahmen wird verworfen.", true, "Anschluss deaktiviert", null, null, Info(rahmen));
                return;
            }
            var kabel = projekt.BelegterPort(geraetId, portName);
            if (kabel == null)
            {
                if (!flutPort)
                    Notiz(von, rahmen.Art, "An " + port.Name + " ist kein Kabel angeschlossen.", true, "Kein Kabel", null, null, Info(rahmen));
                return;
            }
            if (kabel.Zustand != KabelZustand.Aktiv)
            {
                var text = kabel.Zustand switch
                {
                    KabelZustand.Unterbrochen => "Die Verbindung ist unterbrochen.",
                    KabelZustand.Initialisiert => "Die Verbindung wird noch initialisiert.",
                    _ => "Die Verbindung ist deaktiviert."
                };
                Notiz(von, rahmen.Art, text, true, text, null, null, Info(rahmen));
                return;
            }
            var (anderesId, andererPort) = kabel.AndereSeite(geraetId);
            var anderes = projekt.Finde(anderesId);
            if (anderes == null) return;
            laufzeit += 1;
            Notiz(von, rahmen.Art, von.Name + " " + port.Name + " → " + anderes.Name + " " + andererPort, false, null, von.Id, anderes.Id, Info(rahmen));
            Empfangen(anderes, andererPort, rahmen.Kopie());
        }

        void Empfangen(Geraet geraet, string portName, Rahmen rahmen)
        {
            if (geraet.IstSwitch) AnSwitch(geraet, portName, rahmen);
            else AnKnoten(geraet, portName, rahmen);
        }

        void AnSwitch(Geraet sw, string portName, Rahmen rahmen)
        {
            var eingang = sw.Port(portName);
            if (eingang == null || !eingang.Aktiv) return;
            var vlan = rahmen.Vlan;
            if (eingang.VlanModus == PortModus.Access)
            {
                var soll = eingang.Vlan == 0 ? 1 : eingang.Vlan;
                if (vlan != 0 && vlan != soll)
                {
                    Notiz(sw, "VLAN", "Access-Port " + eingang.Name + " gehört zu VLAN " + soll + ", der Rahmen trägt VLAN " + vlan + ".", true, "VLAN", null, null, Info(rahmen));
                    return;
                }
                vlan = soll;
            }
            else
            {
                if (vlan == 0) vlan = eingang.NativeVlan == 0 ? 1 : eingang.NativeVlan;
                if (!TraegtVlan(eingang, vlan))
                {
                    Notiz(sw, "VLAN", "Trunk " + eingang.Name + " trägt VLAN " + vlan + " nicht.", true, "VLAN", null, null, Info(rahmen));
                    return;
                }
            }
            rahmen.Vlan = vlan;
            var tabelle = Tabelle(sw.Id);
            var schluessel = vlan + "|" + rahmen.QuellMac;
            if (!IstBroadcast(rahmen.QuellMac))
                tabelle[schluessel] = portName;
            if (!gesehen.Add((sw.Id, rahmen.Id)))
            {
                Notiz(sw, rahmen.Art, "Der Rahmen wurde hier schon weitergeleitet. So entsteht keine Schleife.", true, "Schleife verhindert", null, null, Info(rahmen));
                return;
            }
            var zielSchluessel = vlan + "|" + rahmen.ZielMac;
            if (IstBroadcast(rahmen.ZielMac) || !tabelle.TryGetValue(zielSchluessel, out var zielPort))
            {
                Notiz(sw, "Ethernet", IstBroadcast(rahmen.ZielMac)
                    ? "Broadcast in VLAN " + vlan + " wird an die anderen Ports dieses VLANs geflutet."
                    : "Unbekannte Ziel-MAC in VLAN " + vlan + ". Der Rahmen wird in diesem VLAN geflutet.", false, null, null, null, Info(rahmen));
                foreach (var port in sw.Schnittstellen.Where(p => p.Aktiv && !p.Name.Equals(portName, StringComparison.OrdinalIgnoreCase) && TraegtVlan(p, vlan)))
                    Senden(sw.Id, port.Name, rahmen, flutPort: true);
                return;
            }
            var ziel = sw.Port(zielPort);
            if (ziel == null || !TraegtVlan(ziel, vlan) || zielPort.Equals(portName, StringComparison.OrdinalIgnoreCase))
                return;
            Notiz(sw, "Ethernet", "MAC-Tabelle: " + rahmen.ZielMac + " liegt an " + zielPort + ", VLAN " + vlan + ".", false, null, null, null, Info(rahmen));
            Senden(sw.Id, zielPort, rahmen);
        }

        static bool TraegtVlan(Schnittstelle port, int vlan)
        {
            if (port.VlanModus == PortModus.Access)
                return (port.Vlan == 0 ? 1 : port.Vlan) == vlan;
            if ((port.NativeVlan == 0 ? 1 : port.NativeVlan) == vlan) return true;
            if (string.IsNullOrWhiteSpace(port.ErlaubteVlans)) return true;
            foreach (var teil in port.ErlaubteVlans.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (int.TryParse(teil, out var nummer) && nummer == vlan) return true;
            return false;
        }

        void AnKnoten(Geraet geraet, string portName, Rahmen rahmen)
        {
            var port = geraet.Port(portName);
            if (port == null || !port.Aktiv) return;
            if (rahmen.Art == "ARP")
            {
                if (!rahmen.ArpAntwort && port.HatIpv4 && string.Equals(port.Ipv4, rahmen.ZielIp, StringComparison.OrdinalIgnoreCase))
                {
                    arpTreffer++;
                    Notiz(geraet, "ARP", geraet.Name + " antwortet für " + port.Ipv4 + " mit " + port.Mac + ".", false, null, null, null, Info(rahmen));
                    var antwort = new Rahmen
                    {
                        Id = ++frameNr,
                        QuellMac = port.Mac,
                        ZielMac = rahmen.QuellMac,
                        Art = "ARP",
                        QuellIp = port.Ipv4,
                        ZielIp = rahmen.QuellIp,
                        ArpAntwort = true,
                        Groesse = 42
                    };
                    var zielGeraet = projekt.Geraete.FirstOrDefault(g => g.Schnittstellen.Any(s => s.Mac.Equals(rahmen.QuellMac, StringComparison.OrdinalIgnoreCase)));
                    if (zielGeraet != null)
                        Cache(zielGeraet.Id)[port.Ipv4] = port.Mac;
                    Senden(geraet.Id, port.Name, antwort);
                }
                else if (rahmen.ArpAntwort && port.Mac.Equals(rahmen.ZielMac, StringComparison.OrdinalIgnoreCase))
                {
                    Cache(geraet.Id)[rahmen.QuellIp ?? ""] = rahmen.QuellMac;
                    Notiz(geraet, "ARP", "ARP-Antwort gespeichert: " + rahmen.QuellIp + " ist " + rahmen.QuellMac + ".", false, null, null, null, Info(rahmen));
                }
                return;
            }

            if (!port.Mac.Equals(rahmen.ZielMac, StringComparison.OrdinalIgnoreCase) && !IstBroadcast(rahmen.ZielMac))
                return;
            if (rahmen.L4 == "DHCP" || rahmen.Art == "DHCP")
            {
                BearbeiteDhcp(geraet, port, rahmen);
                return;
            }
            if (rahmen.L4 == "ND" || rahmen.Art == "ND")
            {
                BearbeiteNd(geraet, port, rahmen);
                return;
            }
            if (rahmen.Art == "IPv6")
            {
                BearbeiteIpv6(geraet, port, rahmen);
                return;
            }
            if (geraet.NatAktiv && NatZurueck(geraet, rahmen))
            {
                Notiz(geraet, "NAT", "Antwort an " + rahmen.ZielIp + " wird vor der lokalen Annahme zurückübersetzt.", false, null, null, null, Info(rahmen));
                Weiterleiten(geraet, port, rahmen);
                return;
            }
            if (!port.HatIpv4 || !Ipv4.Versuchen(rahmen.ZielIp, out var zielIp) || !Ipv4.Versuchen(port.Ipv4, out var eigene))
                return;
            if (!Darf(geraet, rahmen))
            {
                Notiz(geraet, "Firewall", grund ?? "Die Regel verwirft das Paket.", true, "Gefiltert", null, null, Info(rahmen));
                return;
            }

            var fuerMich = zielIp.Wert == eigene.Wert
                || geraet.IstRouter && geraet.Schnittstellen.Any(s => s.HatIpv4 && s.Ipv4 == rahmen.ZielIp);
            if (fuerMich && rahmen.L4 == "TCP")
            {
                BearbeiteTcp(geraet, port, rahmen);
                return;
            }
            if (fuerMich && rahmen.L4 == "UDP")
            {
                BearbeiteUdp(geraet, port, rahmen);
                return;
            }
            if (fuerMich && rahmen.IcmpTyp == 8)
            {
                Notiz(geraet, "ICMP", "ICMP Echo Request für " + rahmen.ZielIp + " angenommen.", false, null, null, null, Info(rahmen));
                Antworten(geraet, port, rahmen, icmpTyp: 0, vonIp: FuerMichAdresse(geraet, rahmen.ZielIp) ?? port.Ipv4);
                return;
            }
            if (fuerMich && rahmen.IcmpTyp == 0 && geraet.Id == ursprungId && rahmen.Kennung == erwarteteId)
            {
                echoAntwort = true;
                antwortIp = rahmen.QuellIp;
                Notiz(geraet, "ICMP", "ICMP Echo Reply von " + rahmen.QuellIp + " ist angekommen.", false, null, null, null, Info(rahmen));
                return;
            }
            if (fuerMich && rahmen.IcmpTyp == 11 && geraet.Id == ursprungId)
            {
                zeitUeber = true;
                antwortIp = rahmen.QuellIp;
                Notiz(geraet, "ICMP", "Time Exceeded von " + rahmen.QuellIp + ".", false, null, null, null, Info(rahmen));
                return;
            }
            if (!geraet.IstRouter)
                return;
            Weiterleiten(geraet, port, rahmen);
        }

        void Weiterleiten(Geraet router, Schnittstelle eingang, Rahmen rahmen)
        {
            if (!Darf(router, rahmen))
            {
                Notiz(router, "Firewall", grund ?? "Die Regel verwirft das Paket.", true, "Gefiltert", null, null, Info(rahmen));
                return;
            }
            if (rahmen.Ttl <= 1)
            {
                Notiz(router, "ICMP", "TTL ist abgelaufen. Router sendet Time Exceeded.", true, "TTL abgelaufen", null, null, Info(rahmen));
                if (!string.IsNullOrEmpty(rahmen.QuellIp))
                    Antworten(router, eingang, rahmen, icmpTyp: 11, vonIp: eingang.Ipv4);
                return;
            }
            if (!Ipv4.Versuchen(rahmen.ZielIp, out var ziel))
                return;
            if (!RouteFinden(router, ziel, out var hop, out var ausgang, out var warum))
            {
                grund ??= warum;
                Notiz(router, "IPv4", warum ?? "Keine Route.", true, warum, null, null, Info(rahmen));
                return;
            }
            Notiz(router, "IPv4", "Route nach " + ziel.Text + " über " + hop + " an " + ausgang.Name + ". TTL " + rahmen.Ttl + " → " + (rahmen.Ttl - 1) + ".", false, null, null, null, Info(rahmen));
            var mac = Aufloesen(router, ausgang, hop);
            if (mac == null) return;
            var weiter = NeuerIpRahmen(ausgang.Mac, mac, rahmen.QuellIp ?? "", rahmen.ZielIp ?? "", rahmen.Ttl - 1, rahmen.IcmpTyp, rahmen.Kennung);
            UebernimmTransport(weiter, rahmen);
            NatAufEgress(router, ausgang, weiter);
            Senden(router.Id, ausgang.Name, weiter);
        }

        void Antworten(Geraet geraet, Schnittstelle port, Rahmen anfrage, int icmpTyp, string vonIp)
        {
            if (!Ipv4.Versuchen(anfrage.QuellIp, out var zurueck) || !Ipv4.Versuchen(vonIp, out var eigene))
                return;
            string hop;
            if (Ipv4.ImNetz(zurueck, eigene, port.Praefix)) hop = zurueck.Text;
            else if (geraet.IstRouter)
            {
                if (!RouteFinden(geraet, zurueck, out hop, out var ausgang, out var warum))
                {
                    grund ??= "Das Ziel hat die Anfrage erhalten, aber die Antwort findet keinen Rückweg. " + warum;
                    Notiz(geraet, "ICMP", grund, true, "Kein Rückweg", null, null, Info(anfrage));
                    return;
                }
                port = ausgang;
            }
            else if (Ipv4.Versuchen(port.Gateway, out _))
                hop = port.Gateway;
            else
            {
                grund = geraet.Name + " hat die Anfrage erhalten, findet für die Antwort aber keinen Rückweg. Es fehlt ein Gateway oder eine Route.";
                Notiz(geraet, "ICMP", grund, true, "Kein Rückweg", null, null, Info(anfrage));
                return;
            }
            var mac = Aufloesen(geraet, port, hop);
            if (mac == null)
            {
                grund ??= geraet.Name + " findet den nächsten Hop " + hop + " für den Rückweg nicht.";
                return;
            }
            var antwort = NeuerIpRahmen(port.Mac, mac, vonIp, anfrage.QuellIp ?? "", StandardTtl, icmpTyp, anfrage.Kennung);
            Senden(geraet.Id, port.Name, antwort);
        }

        static string? FuerMichAdresse(Geraet geraet, string? ziel)
            => geraet.Schnittstellen.FirstOrDefault(s => s.Ipv4 == ziel)?.Ipv4;

        bool RouteFinden(Geraet router, Ipv4 ziel, out string hop, out Schnittstelle ausgang, out string? warum)
        {
            hop = "";
            ausgang = router.Schnittstellen[0];
            warum = null;
            Schnittstelle? beste = null;
            var besteLaenge = -1;
            var verbunden = false;
            foreach (var s in router.Schnittstellen.Where(s => s.Aktiv && s.HatIpv4 && Ipv4.Versuchen(s.Ipv4, out _)))
            {
                if (!Ipv4.Versuchen(s.Ipv4, out var ip)) continue;
                if (Ipv4.ImNetz(ziel, ip, s.Praefix) && s.Praefix > besteLaenge)
                {
                    beste = s;
                    besteLaenge = s.Praefix;
                    hop = ziel.Text;
                    verbunden = true;
                }
            }
            foreach (var route in router.Routen)
            {
                if (!Ipv4.Versuchen(route.Netz, out var netz) || !Ipv4.IstGueltigesPraefix(route.Praefix)) continue;
                if (!Ipv4.ImNetz(ziel, netz, route.Praefix) || route.Praefix < besteLaenge) continue;
                if (route.Praefix == besteLaenge && verbunden) continue;
                var aus = AusgangFuerHop(router, route.NaechsterHop);
                if (aus == null) continue;
                beste = aus;
                besteLaenge = route.Praefix;
                hop = route.NaechsterHop;
                verbunden = false;
            }
            if (beste == null || string.IsNullOrEmpty(hop))
            {
                warum = router.Name + " hat keine Route zum Ziel " + ziel.Text + ".";
                ausgang = router.Schnittstellen[0];
                return false;
            }
            ausgang = beste;
            return true;
        }

        static Schnittstelle? AusgangFuerHop(Geraet router, string hop)
        {
            if (!Ipv4.Versuchen(hop, out var hopIp)) return null;
            return router.Schnittstellen.FirstOrDefault(s => s.Aktiv && s.HatIpv4 && Ipv4.Versuchen(s.Ipv4, out var ip) && Ipv4.ImNetz(hopIp, ip, s.Praefix));
        }

        Dictionary<string, string> Cache(string id)
        {
            if (!zustand.Arp.TryGetValue(id, out var cache))
                zustand.Arp[id] = cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return cache;
        }

        Dictionary<string, string> Tabelle(string id)
        {
            if (!zustand.MacTabellen.TryGetValue(id, out var tabelle))
                zustand.MacTabellen[id] = tabelle = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return tabelle;
        }

        Rahmen NeuerIpRahmen(string quellMac, string zielMac, string quellIp, string zielIp, int ttl, int icmp, int id)
            => new()
            {
                Id = ++frameNr,
                QuellMac = quellMac,
                ZielMac = zielMac,
                Art = "IPv4",
                QuellIp = quellIp,
                ZielIp = zielIp,
                Ttl = ttl,
                IcmpTyp = icmp,
                Kennung = id,
                Groesse = 62,
                L4 = "ICMP"
            };

        void Notiz(Geraet geraet, string protokoll, string text, bool verworfen, string? warum, string? von, string? nach, PaketInfo? paket)
        {
            schritte.Add(new Schritt(schritte.Count + 1, geraet.Id, geraet.Name, text, protokoll, verworfen, warum, von, nach, paket));
        }

        static bool IstBroadcast(string mac) => mac.Equals("FF-FF-FF-FF-FF-FF", StringComparison.OrdinalIgnoreCase);

        static PaketInfo Info(Rahmen r)
        {
            var name = r.L4 switch
            {
                "DHCP" => "DHCP " + r.DhcpOp,
                "TCP" => "TCP",
                "UDP" => r.ZielPort == 53 || r.QuellPort == 53 ? "DNS" : "UDP",
                "ND" => "ND",
                "ARP" => "ARP",
                _ when r.Art == "ARP" => "ARP",
                _ when r.Art == "IPv6" => r.IcmpTyp == 129 ? "ICMPv6 Echo Reply" : "ICMPv6 Echo Request",
                _ => r.IcmpTyp switch { 8 => "ICMP Echo Request", 0 => "ICMP Echo Reply", 11 => "ICMP Time Exceeded", _ => "IPv4" }
            };
            var header = r.L4 switch
            {
                "DHCP" => "Ethernet + IPv4 + UDP + DHCP",
                "TCP" => "Ethernet + IPv4 + TCP",
                "UDP" => r.ZielPort == 53 || r.QuellPort == 53 ? "Ethernet + IPv4 + UDP + DNS" : "Ethernet + IPv4 + UDP",
                "ND" => "Ethernet + IPv6 + ND",
                "ARP" => "Ethernet + ARP",
                _ when r.Art == "ARP" => "Ethernet + ARP",
                _ when r.Art == "IPv6" => "Ethernet + IPv6 + ICMPv6",
                _ => "Ethernet + IPv4 + ICMP"
            };
            return new PaketInfo(
                name, r.QuellIp, r.ZielIp, r.QuellMac, r.ZielMac,
                r.QuellPort > 0 ? r.QuellPort : null,
                r.ZielPort > 0 ? r.ZielPort : null,
                r.Art is "IPv4" or "IPv6" ? r.Ttl : null,
                r.Groesse,
                r.Vlan > 0 ? r.Vlan : null,
                header);
        }

        static PaketInfo Paket(Geraet g, Schnittstelle p, Ipv4 a, Ipv4 b, string name, int ttl)
            => new(name, a.Text, b.Text, p.Mac, p.Mac, null, null, ttl, 42, null, "lokal, ohne Ethernet-Rahmen");
    }

    sealed class Rahmen
    {
        public int Id;
        public string QuellMac = "";
        public string ZielMac = "";
        public string Art = "";
        public string? QuellIp;
        public string? ZielIp;
        public bool ArpAntwort;
        public int IcmpTyp;
        public int Ttl;
        public int Kennung;
        public int Groesse;
        public string L4 = "";
        public int Vlan;
        public int QuellPort;
        public int ZielPort;
        public int TcpFlags;
        public string DhcpOp = "";
        public string DhcpWunsch = "";
        public string DhcpGateway = "";
        public string DhcpDns = "";
        public int DhcpPraefix;
        public string DnsName = "";
        public string? DnsAdresse;
        public bool DnsNx;

        public Rahmen Kopie() => new()
        {
            Id = Id,
            QuellMac = QuellMac,
            ZielMac = ZielMac,
            Art = Art,
            QuellIp = QuellIp,
            ZielIp = ZielIp,
            ArpAntwort = ArpAntwort,
            IcmpTyp = IcmpTyp,
            Ttl = Ttl,
            Kennung = Kennung,
            Groesse = Groesse,
            L4 = L4,
            Vlan = Vlan,
            QuellPort = QuellPort,
            ZielPort = ZielPort,
            TcpFlags = TcpFlags,
            DhcpOp = DhcpOp,
            DhcpWunsch = DhcpWunsch,
            DhcpGateway = DhcpGateway,
            DhcpDns = DhcpDns,
            DhcpPraefix = DhcpPraefix,
            DnsName = DnsName,
            DnsAdresse = DnsAdresse,
            DnsNx = DnsNx
        };
    }

    readonly record struct EinzelEcho(bool EchoAntwort, bool ZeitUeberschritten, string? AntwortIp, int LaufzeitMs, string? Grund, IReadOnlyList<Schritt> Schritte);
}

public sealed record PaketInfo(
    string Protokoll,
    string? QuellIp,
    string? ZielIp,
    string QuellMac,
    string ZielMac,
    int? QuellPort,
    int? ZielPort,
    int? Ttl,
    int Groesse,
    int? Vlan,
    string Header);

public sealed record Schritt(
    int Reihenfolge,
    string GeraetId,
    string GeraetName,
    string Text,
    string Protokoll,
    bool Verworfen,
    string? Grund,
    string? VonGeraetId,
    string? NachGeraetId,
    PaketInfo? Paket);

public sealed class PingErgebnis
{
    public bool Erfolgreich { get; init; }
    public string Kurz { get; init; } = "";
    public string Detail { get; init; } = "";
    public IReadOnlyList<string> Antworten { get; init; } = Array.Empty<string>();
    public int Gesendet { get; init; }
    public int Empfangen { get; init; }
    public int LaufzeitMs { get; init; }
    public IReadOnlyList<Schritt> Schritte { get; init; } = Array.Empty<Schritt>();
    public int VerlustProzent => Gesendet == 0 ? 0 : (Gesendet - Empfangen) * 100 / Gesendet;
}

public sealed record TracertErgebnis(
    bool Erfolgreich,
    IReadOnlyList<string> Zeilen,
    IReadOnlyList<string> Hops,
    IReadOnlyList<Schritt> Schritte,
    string? Grund);
