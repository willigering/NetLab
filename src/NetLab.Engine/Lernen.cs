namespace NetLab.Engine;

public sealed record Quizfrage(string Frage, IReadOnlyList<string> Optionen, int Richtig, string Erklaerung);

public sealed record Lektion(string Id, int Stufe, string StufeName, string Titel, string Theorie, IReadOnlyList<Quizfrage> Quiz);

public static class Lernen
{
    public static IReadOnlyList<Lektion> Lektionen { get; } = new Lektion[]
    {
        L("l1", 1, "Grundlagen", "Was ein Netzwerk ist",
            "Ein Netzwerk verbindet Geräte, damit sie Daten austauschen. Ein LAN bleibt an einem Standort, oft über Kupfer, Glasfaser oder WLAN bis zum Access Point. Ein WAN verbindet Standorte über größere Entfernungen. Der Client fordert eine Leistung an, der Server erbringt sie. Peer-to-Peer bedeutet, dass ein Gerät beides gleichzeitig kann.",
            "Die Daten laufen als Pakete über Leitungen und Geräte. Jedes Gerät entscheidet nur über den Teil, den es versteht: ein Switch über die MAC-Adresse, ein Router über die IP-Adresse. In NetLab verlassen die Pakete das Programm nicht. Eine grüne Leitung heißt nur, dass das Kabel als aktiv gilt, nicht dass ein Ping schon gelungen ist.",
            "Man baut ein Netz, wenn mehrere Geräte dieselben Drucker, Server, Dateien oder das Internet nutzen sollen. Für einen einzelnen Rechner ohne Gegenstelle reicht kein Netz. In der Systemintegration ist das die erste Frage bei einem Ticket: Liegt das Ziel im selben Standortnetz oder dahinter?",
            "Ohne diese Unterscheidung sucht man einen Serverfehler, obwohl das Kabel oder das falsche Netz die Ursache ist. Mit ihr grenzt man ein, ob PC, Switch, Router oder ein Dienst weiter hinten zuständig ist.",
            "Benenne die Geräte, notiere Standort und Rolle und prüfe erst die Leitung, dann die Adresse, dann den Dienst. Im Beispielnetz heißen die Rechner PC-01 und PC-02, der Server SRV-01.",
            "Vorteil: eine gemeinsame Sprache für Tickets und Prüfungen. Nachteil: die Begriffe LAN und WAN sagen noch nichts über VLAN, Adresse oder Erlaubnis. Ein Name allein behebt keine Störung.",
            "Grünes Kabel mit erfolgreichem Ping zu verwechseln. WLAN für ein anderes Netz zu halten, obwohl es nur der kabellose Zugang zum selben LAN ist. Zu glauben, NetLab sende Pakete ins Zimmer.",
            "Man kann Geräte auch einzeln mit einem Kabel verbinden, ohne Switch. Das skaliert nicht. Ein reines Peer-to-Peer-Netz kommt ohne Server aus und wird unübersichtlich, sobald viele Geräte dieselben Daten anbieten.",
            "Im Firmennetz liegen PC-01 und PC-02 im LAN 192.168.10.0/24, SRV-01 im zweiten LAN 192.168.20.0/24. Der Router verbindet die beiden Standorteile. ipconfig auf PC-01 zeigt genau diese Aufteilung.",
            Lernausgaben.Ipconfig(),
            F("Was beschreibt ein LAN?", new[] { "Nur die Verbindung zweier Rechenzentren über Kontinente", "Das Netz an einem Standort", "Ausschließlich WLAN" }, 1, "LAN ist das lokale Netz eines Standorts. WLAN kann ein Teil davon sein."),
            F("Was tut ein Client?", new[] { "Er fordert eine Leistung an", "Er ersetzt immer den Router", "Er vergibt zwingend alle IP-Adressen" }, 0, "Der Client stellt die Anfrage. Wer die Leistung erbringt, ist der Server.")),
        L("l2", 1, "Grundlagen", "PC, Switch und Router",
            "Ein PC oder Server ist ein Endgerät. Es hat eine Adresse und startet zum Beispiel einen Ping. Ein Switch arbeitet hier auf Schicht 2 und merkt sich, hinter welchem Port eine MAC-Adresse liegt. Ein Router verbindet IP-Netze: Er wirft den alten Ethernet-Rahmen ab, wählt eine Route und baut einen neuen Rahmen.",
            "Der Switch leitet einen bekannten Unicast nur an den gelernten Port. Eine unbekannte Ziel-MAC und einen Broadcast schickt er an alle anderen aktiven Ports. Dieselbe Rahmenkennung leitet er nicht ein zweites Mal weiter, damit eine Kabelschleife die Simulation nicht endlos flutet. Spanning Tree ist damit nicht nachgebaut. Der Router braucht für den nächsten Hop dessen MAC-Adresse.",
            "Den Switch nimmst du, wenn mehrere Geräte im selben Netz an einer Stelle zusammenkommen. Den Router nimmst du, wenn zwei Netze getrennt bleiben und trotzdem miteinander sprechen sollen. Ein Server ist der Rechner, der DHCP, DNS oder einen Handshake anbietet.",
            "Ohne die Rollen steckt man ein fremdes Netz an einen Switch und wundert sich, dass daraus kein Routing wird. Oder man erwartet vom Router, dass er einen Broadcast ins andere Netz trägt. Das tut er nicht.",
            "Endgeräte an Access-Ports, Router an den Uplink. Im Firmennetz hängt Switch-01 an Gi0/0 des Routers, Switch-02 an Gi0/1. Die Symbole in der Werkstatt sind PC, Server, Switch, Router, Firewall und Access Point, keine leeren Kästen.",
            "Vorteil: jede Rolle hat eine prüfbare Aufgabe. Nachteil: ein Layer-3-Switch kann im echten Betrieb beides. NetLab trennt die Rollen, damit die Entscheidung sichtbar bleibt. Spanning Tree fehlt, eine Schleife wird nur an der Rahmenkennung verworfen.",
            "Einen Router als besseren Switch zu benutzen und nur ein Netz daran zu hängen. Vom Switch eine IP-Entscheidung zu erwarten. Die Statuslampe mit dem Ping-Ergebnis zu verwechseln.",
            "Eine Firewall kann ebenfalls Netze trennen und zusätzlich filtern. Ein Access Point ersetzt den Switch nur für den Funkabschnitt. Beides ist ein Zusatz, kein Ersatz für die Grundrollen.",
            "PC-01 spricht PC-02 über Switch-01 an, ohne den Router. SRV-01 liegt hinter Router-01. Die ersten Schritte der Paketspur zeigen Switch und danach den Router.",
            Lernausgaben.SpurUeberRouter(),
            F("Woran erkennt ein Switch in NetLab das Ziel?", new[] { "An der MAC-Adresse", "An der TCP-Portnummer", "Am Hostnamen" }, 0, "Die MAC-Tabelle ordnet eine MAC-Adresse einem Port zu."),
            F("Wozu dient ein Router?", new[] { "Er verbindet verschiedene IP-Netze", "Er ersetzt jede MAC-Adresse durch eine IP", "Er sendet jeden Rahmen an alle Ports" }, 0, "Der Router trifft die Entscheidung zwischen Netzen. Das Fluten unbekannter Rahmen ist die Aufgabe des Switches.")),
        L("l13", 1, "Grundlagen", "MAC-Adresse, Unicast und Broadcast",
            "Die MAC-Adresse benennt eine Ethernet-Schnittstelle, nicht den Menschen und nicht das IP-Netz. Ein Unicast geht an genau eine MAC. Ein Broadcast geht an FF-FF-FF-FF-FF-FF, also an alle Geräte in derselben Broadcast-Domäne. NetLab vergibt lokal verwaltete Adressen, die mit 02 beginnen.",
            "Jeder Rahmen trägt Quell-MAC und Ziel-MAC. Der Switch lernt die Quell-MAC am Eingangsport. Einen Unicast mit bekannter Ziel-MAC schickt er nur dorthin. Einen Broadcast und eine noch unbekannte Ziel-MAC flutet er. Die IP-Adresse steckt im Paket darin und interessiert den Switch nicht.",
            "Unicast ist der Normalfall, sobald die Ziel-MAC bekannt ist: ein Ping an einen bestimmten PC, eine ARP-Antwort, ein TCP-Segment. Broadcast brauchst du, wenn der Absender das Ziel noch nicht kennt, zum Beispiel bei ARP und DHCP Discover.",
            "Ohne diese Trennung hält man eine IP-Adresse für die Adresse auf dem Kabel. Dann versteht man nicht, warum ein Ping im eigenen Netz zuerst eine Rundfrage schickt und erst danach den Unicast.",
            "Lies die physische Adresse mit ipconfig /all. Nach einem Ping im eigenen Netz steht die gelernte Zuordnung in arp -a. Die Broadcast-MAC tippt man nicht als Ping-Ziel.",
            "Vorteil: das lokale Netz findet Geräte, ohne dass jeder schon jede MAC kennt. Nachteil: ein Broadcast beschäftigt alle Ports der Domäne. Viele Broadcasts sind ein Lastproblem, kein Funktionsbeweis. Eine falsche MAC-Tabelle schickt den Rahmen in die falsche Richtung, bis sie veraltet.",
            "Die MAC des entfernten Servers ins ARP eintragen zu wollen. Broadcast und Unicast zu verwechseln. Zu glauben, der Router reiche einen Ethernet-Broadcast ins nächste Netz weiter.",
            "IPv6 benutzt für die Nachbarschaft keine ARP-Broadcasts, sondern Neighbor Discovery. NetLab vereinfacht diese Anfrage auf dem Link zu einem Broadcast. Multicast im vollen Sinn ist nicht nachgebaut.",
            "Nach dem Ping von PC-01 an 192.168.10.11 steht die IPv4 des Nachbarn mit seiner MAC in der ARP-Tabelle. Das ist die gelernte Unicast-Zuordnung.",
            Lernausgaben.ArpNachPing(),
            F("Wohin geht ein Ethernet-Broadcast?", new[] { "An FF-FF-FF-FF-FF-FF im selben Broadcast-Bereich", "An genau eine IP im Internet", "Nur an den Router" }, 0, "Die Broadcast-MAC erreichen alle Geräte, die den Rahmen in dieser Domäne sehen."),
            F("Was steht in arp -a?", new[] { "Die Zuordnung von IPv4 zu MAC", "Die Subnetzmaske des Providers", "Die geöffneten TCP-Ports" }, 0, "Die ARP-Tabelle merkt sich, welche MAC zu einer IPv4 auf dem Link gehört.")),
        L("l3", 2, "Modelle", "OSI-Modell",
            "Das OSI-Modell ordnet Aufgaben in sieben Schichten: Anwendung, Darstellung, Sitzung, Transport, Vermittlung, Sicherung und Bitübertragung. Es ist ein Denkmodell, kein Protokoll, das man installiert. Jede Schicht nutzt die Leistung der Schicht darunter und bietet der Schicht darüber eine eigene Leistung.",
            "Für einen Ping gilt: ICMP liegt über IP. IP steckt in einem Ethernet-Rahmen, solange das Paket auf einer Leitung liegt. Der Switch bewertet den Rahmen und das VLAN. Der Router bewertet das IP-Paket. Darstellung und Sitzung bleiben bei einem Ping unbewegt, weil Ping sie nicht benutzt. Eine Bit-für-Bit-Animation gibt es nicht.",
            "Man benutzt das Modell, um eine Störung einer Schicht zuzuordnen. Liegt das Kabel, ist Schicht 1 zu prüfen. Kommt der Rahmen nicht an, Schicht 2. Fehlt die Route, Schicht 3. Antwortet ein Port nicht, eher Schicht 4. Der HTTP-Inhalt wäre Schicht 7. So springt man nicht planlos zwischen Kabel und Nameserver.",
            "Ohne die Schichten mischt man Ursachen. Ein rotes Kabel und ein unbekannter DNS-Name sehen im Ticket beide aus wie „geht nicht“. Die Schicht sagt, welches Werkzeug als Nächstes drankommt: Lampe, MAC-Tabelle, Route oder Dienst.",
            "Lies bei einer Paketspur das Protokoll des Schritts. ARP und Ethernet gehören zur Sicherung, IPv4 zur Vermittlung, ICMP zur Diagnose auf der Vermittlung, TCP zur Transportschicht. Wechsle die Schicht erst, wenn die untere steht.",
            "Vorteil: eine gemeinsame Landkarte für Unterricht und Fehlersuche. Nachteil: echte Protokolle halten sich nicht sauber an alle sieben Namen. TLS sitzt zwischen Anwendung und Transport, ICMP ist keine eigene OSI-Schicht. Das Modell erklärt, es transportiert nichts.",
            "Alle sieben Schichten bei jedem Ping abhaken zu wollen. Die IP-Adresse auf Schicht 2 zu suchen. Zu glauben, ein grüner Port beweise Schicht 3.",
            "Das TCP/IP-Modell fasst die oberen drei OSI-Schichten oft zur Anwendung zusammen und nennt vier Schichten. Für die tägliche Fehlersuche am Ping reicht oft schon die Trennung von Rahmen, Paket und Dienst. Die nächste Lektion stellt dieses zweite Modell daneben.",
            "Die Paketspur eines Pings über den Router zeigt nacheinander ARP, den Switch und IPv4 am Router. Das sind Sicherung und Vermittlung, nicht die Anwendung.",
            Lernausgaben.SpurUeberRouter(),
            F("Welche Schicht trägt in diesem Modell die IP-Adresse?", new[] { "Vermittlung", "Bitübertragung", "Sitzung" }, 0, "Die IP-Adresse gehört zur Vermittlungsschicht."),
            F("Was bewertet der Switch?", new[] { "Den Ethernet-Rahmen", "Den HTTP-Inhalt", "Das TLS-Zertifikat" }, 0, "Der Switch sieht MAC-Adressen und die VLAN-Zugehörigkeit, nicht den HTTP-Inhalt.")),
        L("l14", 2, "Modelle", "TCP/IP-Modell",
            "Das TCP/IP-Modell beschreibt den Stapel, der im Betrieb wirklich läuft. Üblich sind vier Schichten: Netzzugang, Internet, Transport und Anwendung. Der Netzzugang entspricht weitgehend OSI-Sicherung und Bitübertragung. Die Internetschicht trägt IP und ICMP. Die Transportschicht trägt TCP oder UDP. Die Anwendung trägt DNS, DHCP und HTTP.",
            "Ein Ping bleibt in Netzzugang und Internet: Ethernet, ARP oder Neighbor Discovery, dann IP und ICMP. nslookup legt UDP und DNS darüber. Ein Handshake legt TCP darüber. Der Router entscheidet auf der Internetschicht und baut den Netzzugang auf der nächsten Leitung neu. Er verändert die Anwendung nicht.",
            "Man nimmt dieses Modell, wenn man Protokolle zuordnet, die man im Terminal sieht. ping und tracert gehören zur Internetschicht. ipconfig zeigt Adressen dieser Schicht und die MAC des Netzzugangs. nslookup und der TCP-Handshake gehören höher. So weiß man, welches Ergebnis eine Schicht überhaupt liefern kann.",
            "Wer nur OSI auswendig lernt, findet ICMP, ARP und DNS in der Prüfung nicht wieder. Das TCP/IP-Modell hängt die Befehle an die Schicht, die sie prüfen.",
            "Ordne jeden Befehl zu, bevor du ihn absetzt. ipconfig prüft die eigene Konfiguration. ping prüft die Erreichbarkeit auf IP. tracert prüft die Routerkette. nslookup prüft einen Namen. netstat zeigt eine TCP-Sitzung, die wirklich zustande kam.",
            "Vorteil: die Befehle der Systemintegration passen in vier Fächer. Nachteil: die Grenzen sind in Lehrbüchern nicht überall gleich benannt, manche zählen fünf Schichten. Das ändert die Protokolle nicht. NetLab simuliert keinen TLS-Inhalt und keine FTP-Datei, auch wenn die Ports 443 und 21 einen Handshake können.",
            "DNS für eine IP-Prüfung zu halten. Einen erfolgreichen Ping als Beweis zu nehmen, dass der Webserver antwortet. TCP und UDP zu vertauschen: UDP ist ein Datagramm, TCP ein Handshake.",
            "OSI bleibt daneben nützlich, weil Prüfungen die sieben Namen verlangen. Für die Werkstatt entscheidet das TCP/IP-Modell, welcher Befehl die offene Frage schließt.",
            "tracert von PC-01 nach 192.168.20.10 zeigt den Router als Hop und danach das Ziel. Das ist die Internetschicht, Hop für Hop.",
            Lernausgaben.Tracert(),
            F("Wohin gehört ICMP im TCP/IP-Modell?", new[] { "Zur Internetschicht", "Zur Anwendungsschicht", "Zum Netzzugang als Ersatz für die MAC" }, 0, "ICMP nutzt IP. Es ist keine Anwendung wie DNS und kein Ethernet-Rahmen."),
            F("Welcher Befehl prüft einen Namen?", new[] { "nslookup", "ping ohne Ziel", "arp -a" }, 0, "nslookup fragt den DNS-Server. arp -a zeigt nur die MAC-Zuordnung auf dem Link.")),
        L("l4", 3, "Adressierung", "IPv4 und die Maske",
            "Eine IPv4-Adresse hat 32 Bits und wird als vier Dezimalzahlen von 0 bis 255 geschrieben. Die Subnetzmaske markiert, welche Bits das Netz und welche einen Host benennen. /24 entspricht 255.255.255.0: Die ersten 24 Bits sind das Netz. Zwei Adressen liegen im selben Netz, wenn Adresse UND Maske dieselbe Netzadresse ergibt.",
            "Der Rechner verknüpft die eigene Adresse bitweise mit der Maske. Was übrig bleibt, ist das Netz. Alles dahinter ist der Hostanteil. NetLab akzeptiert keine führenden Nullen wie 192.168.001.1. Private Bereiche nach RFC 1918 sind 10.0.0.0/8, 172.16.0.0/12 und 192.168.0.0/16. 169.254.0.0/16 ist APIPA. NetLab vergibt APIPA nicht von selbst.",
            "Man vergibt eine Adresse, sobald ein Gerät per IP erreichbar sein soll. Statisch, wenn der Rechner immer dieselbe Adresse braucht, zum Beispiel ein Router oder ein Server. Per DHCP, wenn viele Clients kommen und gehen. Die Maske ist keine Dekoration: Sie entscheidet, ob das Ziel als Nachbar oder als fremdes Netz gilt.",
            "Eine falsche Maske lässt einen erreichbaren Server wie einen Nachbarn aussehen oder sperrt den eigenen Router aus dem Netz. Dann sucht man am Kabel, obwohl die Rechnung schon scheitert.",
            "Lies Adresse, Maske und Gateway gemeinsam. Im Firmennetz ist PC-01 192.168.10.10/24, das Gateway 192.168.10.1. Die Maske 255.255.255.0 steht in ipconfig direkt neben der Adresse.",
            "Vorteil: 32 Bits reichen für eine klare Netzgrenze, und die Schreibweise ist weltweit gleich. Nachteil: das öffentliche IPv4 ist knapp, deshalb nutzt man privat RFC-1918-Adressen und später NAT. Eine zu große Maske verbindet Netze, die getrennt bleiben sollten.",
            "Maske und Gateway zu vertauschen. /16 und 255.255.255.0 durcheinanderzubringen. Führende Nullen zu tippen. 192.168.10.0 oder 192.168.10.255 als Hostadresse zu vergeben.",
            "IPv6 löst die Knappheit mit 128 Bits und steht in NetLab zusätzlich und statisch. DHCP ersetzt die statische Eingabe nur für Clients. Beides ändert die Bedeutung der Maske nicht.",
            "ipconfig /all auf PC-01 zeigt die Adresse 192.168.10.10, die Maske 255.255.255.0 und das Gateway 192.168.10.1. Das ist ein Host in 192.168.10.0/24.",
            Lernausgaben.Ipconfig(),
            F("Welche Maske gehört zu /24?", new[] { "255.255.255.0", "255.255.0.0", "255.0.0.0" }, 0, "/24 setzt die ersten drei Oktette auf 255."),
            F("Ist 192.168.5.20 eine private Adresse?", new[] { "Ja, sie liegt in 192.168.0.0/16", "Nein, sie ist öffentlich", "Nur an einem Freitag" }, 0, "192.168.0.0 bis 192.168.255.255 sind privat.")),
        L("l5", 3, "Adressierung", "Netz, Broadcast und Hosts",
            "Die Netzadresse ist Adresse UND Maske. Bei einer gewöhnlichen Maske bis /30 ist die Broadcast-Adresse Netz ODER invertierte Maske. Der erste nutzbare Host ist Netz plus 1, der letzte Broadcast minus 1. Die Anzahl der Hosts ist 2 hoch Hostbits, minus 2.",
            "/32 benennt genau eine Adresse. Einen Hostbereich daneben und einen Broadcast gibt es nicht. /31 stellt nach RFC 3021 zwei nutzbare Adressen bereit, typisch für eine Punkt-zu-Punkt-Verbindung. Netzwerk- und Broadcastadresse werden dabei nicht geopfert. NetLab rechnet beide Fälle so.",
            "Man rechnet das Netz, bevor man Adressen vergibt oder ein Ticket über „IP falsch“ schreibt. Die Broadcast-Adresse ist kein Ping-Ziel für einen einzelnen Host. /31 und /32 kommen an Router-Links und Loopbacks vor, nicht als normales Büro-LAN.",
            "Wer 192.168.10.0 an einen PC hängt oder 192.168.10.255 als Gateway einträgt, baut eine Adresse, die das Netz selbst oder alle Geräte meint. Die Rechnung zeigt das, bevor das Kabel gezogen ist.",
            "Nimm 192.168.10.10/24 und rechne die vier Werte: Netz, erster Host, letzter Host, Broadcast. Die Werkstatt hat dafür Subnetting und VLSM. VLSM verteilt ein Ausgangsnetz von groß nach klein. Die Ausgabe unten ist die Rechnung der Simulation, nicht eine gerundete Schätzung.",
            "Vorteil: aus einer Adresse folgen Netz, Broadcast und Hostzahl ohne Ausprobieren. Nachteil: bei /31 und /32 gelten die minus-2-Regeln nicht. Wer sie trotzdem abzieht, verschenkt die beiden Adressen eines Router-Links.",
            "Broadcast anpingen und den Fehlschlag für ein kaputtes Kabel halten. Hosts inklusive Netz und Broadcast zählen. /31 wie ein /30 behandeln und zwei Adressen sperren, die RFC 3021 erlaubt.",
            "VLSM schneidet unterschiedlich große Teile aus einem Netz, wenn Abteilungen verschieden viele Hosts brauchen. Feste gleich große Netze sind einfacher und verschwenden Adressen. Beides bleibt IPv4.",
            "Für 192.168.10.10/24 liefert die Simulation Netz 192.168.10.0, Broadcast 192.168.10.255, ersten Host 192.168.10.1, letzten Host 192.168.10.254 und 254 nutzbare Hosts.",
            Lernausgaben.Subnetz(),
            F("Erste nutzbare Adresse in 192.168.10.0/24?", new[] { "192.168.10.1", "192.168.10.0", "192.168.10.255" }, 0, "192.168.10.0 ist die Netzadresse, 192.168.10.255 der Broadcast."),
            F("Wie viele nutzbare Adressen hat ein /31?", new[] { "2", "0", "254" }, 0, "RFC 3021 nutzt beide Adressen des Paares.")),
        L("l15", 3, "Adressierung", "IPv6 und Neighbor Discovery",
            "IPv6-Adressen haben 128 Bits und werden hexadezimal geschrieben. In NetLab trägst du sie statisch ein, zusammen mit einem Präfix. Neighbor Discovery sucht auf dem Link die MAC zur IPv6-Adresse. SLAAC und DHCPv6 sind nicht simuliert. Eine fehlende IPv6-Adresse wird nicht erfunden.",
            "Liegt das Ziel im eigenen Präfix, fragt der Absender den Nachbarn auf dem Link. NetLab vereinfacht diese Anfrage zu einem Broadcast und merkt sich die Antwort. Liegt das Ziel außerhalb, braucht die Schnittstelle ein IPv6-Gateway, analog zum IPv4-Gateway. ping6 prüft genau diesen Weg. Der IPv4-Ping bleibt davon unberührt.",
            "Man konfiguriert IPv6, wenn ein Netz schon IPv6 spricht oder die Ausbildung beide Stapel verlangt. Für ein reines IPv4-Ticket lässt du die Felder leer. Ein leeres Feld ist ehrlicher als eine erfundene Adresse.",
            "Ohne die Trennung testet man IPv6 mit ping und wundert sich über Stille, oder man erwartet, dass Windows sich selbst eine globale Adresse gibt. Das tut diese Simulation nicht.",
            "Setze auf zwei PCs desselben Links fd00:10::10 und fd00:10::11 und prüfe mit ping6. Für ein zweites Netz setzt du auf dem Router je Schnittstelle eine Adresse und auf den PCs das passende Gateway6. Die Ausgabe unten ist der gelungene Ping auf demselben Link.",
            "Vorteil: der Adressraum ist groß, und Link und Router bleiben als Idee dieselben wie bei IPv4. Nachteil: die Schreibweise ist ungewohnt, und diese Version kann weder SLAAC noch DHCPv6. Wer das von einem Labor-PC erwartet, wartet auf eine Adresse, die nicht kommt.",
            "ping statt ping6 zu verwenden. Eine IPv4-Maske an eine IPv6-Adresse zu hängen. Zu glauben, Neighbor Discovery sei hier ein vollständiges Multicast-NDP mit Solicited-Node-Gruppen. Es ist die vereinfachte Suche auf dem Link.",
            "IPv4 mit ARP löst dieselbe Aufgabe für 32-Bit-Adressen. Beide Stapel können auf einer Schnittstelle gleichzeitig stehen. Einer ersetzt den anderen in diesem Programm nicht automatisch.",
            "PC-01 mit fd00:10::10 erreicht PC-02 mit fd00:10::11 per ping6. Die Antwort kommt von genau dieser Adresse.",
            Lernausgaben.Ping6(),
            F("Welcher Befehl prüft eine IPv6-Adresse in NetLab?", new[] { "ping6", "ping", "nslookup ohne Namen" }, 0, "ping bleibt bei IPv4. ping6 prüft die eingetragene IPv6-Adresse."),
            F("Was vergibt NetLab nicht von selbst?", new[] { "Eine IPv6-Adresse per SLAAC oder DHCPv6", "Eine statisch eingetragene Adresse", "Eine MAC, die mit 02 beginnt" }, 0, "IPv6 steht nur, wenn du sie einträgst. SLAAC und DHCPv6 sind nicht simuliert.")),
        L("l6", 4, "Schicht 2", "ARP und der nächste Hop",
            "IP allein bringt einen Rahmen nicht über Ethernet. Der Absender braucht die MAC-Adresse des nächsten Geräts. Liegt das Ziel im eigenen Netz, ist das die MAC des Ziels. Liegt es außerhalb, ist es die MAC des Standardgateways. ARP fragt danach: Wer hat diese IPv4?",
            "Fehlt der Eintrag, geht die Anfrage an die Broadcast-MAC. Jedes Gerät, das die Adresse trägt, antwortet mit seiner MAC. Der Switch flutet die Anfrage und lernt die Quell-MAC. Die Antwort ist ein Unicast. Antworten zwei Geräte auf dieselbe IPv4, meldet NetLab einen Adresskonflikt und wertet den Ping nicht als Erfolg. Die Tabelle bleibt, bis du den Zustand zurücksetzt, und steht nicht in der Projektdatei.",
            "ARP brauchst du bei jedem ersten Gespräch auf einem Ethernet-Link: zum Nachbarn und zum Gateway. Du prüfst es, wenn der Ping im eigenen Netz scheitert, obwohl Adresse und Maske stimmen, oder wenn zwei Geräte dieselbe Adresse beanspruchen.",
            "Ohne ARP sieht eine richtige IP-Konfiguration tot aus, weil der Rahmen kein Ziel auf dem Kabel hat. Mit der Tabelle siehst du, ob der nächste Hop überhaupt geantwortet hat.",
            "Ping einen Nachbarn und lies danach arp -a. Steht die Adresse dort, war die Auflösung erfolgreich. Steht sie nicht, ist die Störung noch auf Schicht 2. Für ein fremdes Netz muss in der Tabelle das Gateway stehen, nicht der entfernte Server.",
            "Vorteil: Geräte finden sich, ohne dass jemand MACs von Hand pflegt. Nachteil: ARP vertraut dem, der zuerst antwortet. Ein zweites Gerät mit derselben IP kapert die Antwort. Die Tabelle kann veralten, deshalb gibt es das Zurücksetzen.",
            "Die MAC des Zielservers hinter dem Router suchen. Einen Adresskonflikt durch noch eine dritte Kopie derselben Adresse „reparieren“. arp -a lesen, bevor überhaupt ein Ping gelaufen ist, und die leere Tabelle für einen Defekt halten.",
            "Neighbor Discovery macht für IPv6 auf dem Link dasselbe. Statische ARP-Einträge gibt es in dieser Version nicht. Zurücksetzen leert den Cache, es ändert keine IP.",
            "Nach dem Ping von PC-01 an PC-02 zeigt arp -a die Adresse 192.168.10.11 mit der gelernten MAC.",
            Lernausgaben.ArpNachPing(),
            F("Wohin geht eine ARP-Anfrage?", new[] { "An die Broadcast-MAC", "Immer nur an den Router", "An die Adresse 127.0.0.1" }, 0, "Die Anfrage muss jeder hören, weil der Absender die Ziel-MAC noch nicht kennt."),
            F("Welche MAC sucht ein PC für ein Ziel in einem anderen Netz?", new[] { "Die MAC des Gateways", "Die MAC des weit entfernten Servers", "Eine zufällige MAC" }, 0, "Der nächste Hop im eigenen Netz ist das Gateway.")),
        L("l16", 4, "Schicht 2", "Was der Switch mit einem Rahmen macht",
            "Ein Switch ist eine Verteilerstelle für Ethernet-Rahmen. Er hat eine MAC-Tabelle je VLAN: welche Adresse an welchem Port gesehen wurde. Er ist kein Router und vergibt keine IP-Adressen.",
            "Kommt ein Rahmen an, merkt sich der Switch die Quell-MAC am Eingangsport. Kennt er die Ziel-MAC in diesem VLAN, geht der Rahmen nur zu diesem Port. Kennt er sie nicht, oder ist das Ziel ein Broadcast, flutet er alle anderen aktiven Ports desselben VLAN. Dieselbe Rahmenkennung schickt er nicht erneut im Kreis herum. Leere Ports bei einem Flood zählt NetLab nicht als Paketverlust.",
            "Du setzt einen Switch ein, sobald mehr als zwei Geräte dasselbe Netz teilen. Du liest die Tabelle, wenn ein Rahmen im falschen Raum ankommt oder ein neuer PC nach dem Umstecken noch die alte Tür zu benutzen scheint.",
            "Ohne dieses Verhalten verkabelt man „irgendwie“ und kann nicht sagen, warum ein Broadcast alle Lampen bewegt, ein späterer Unicast aber nur eine. Das ist der Unterschied zwischen Lernen und Fluten.",
            "Stecke PC-01 und PC-02 an Switch-01. Der erste Ping flutet, weil die Ziel-MAC neu ist. Der Switch lernt dabei beide Quellen. Ein zweiter Unicast braucht das Fluten nicht mehr. Spanning Tree bleibt aus. Eine echte Kabelschleife wird hier nur an der Kennung gestoppt, nicht durch eine Blockierung eines Ports erklärt.",
            "Vorteil: Unicast belastet nicht alle Leitungen, Broadcast findet neue Geräte. Nachteil: die Tabelle ist ein Cache und kann falsch sein. Flooding bei vielen unbekannten Zielen sieht aus wie ein Hub. Ein Hub ist es nicht, sobald die Adresse gelernt ist.",
            "Den Switch neu starten zu wollen, obwohl nur die Tabelle leer ist. VLANs zu vergessen und zu glauben, jede MAC sei global am Gerät sichtbar. Eine Schleife für harmlos zu halten, weil keine endlose Animation läuft.",
            "Ein Router trennt die Broadcast-Domäne. Ein Access Point ist für den Funkabschnitt der Anschlusspunkt, kein Ersatz für die MAC-Tabelle des drahtgebundenen Switches.",
            "Der Ping von PC-01 nach 192.168.10.11 läuft über Switch-01 und endet mit Antworten und 0 Prozent Verlust.",
            Lernausgaben.PingImLan(),
            F("Wann flutet der Switch einen Rahmen?", new[] { "Bei unbekannter Ziel-MAC oder bei einem Broadcast", "Bei jeder bekannten Unicast-MAC", "Nur wenn der Router es befiehlt" }, 0, "Bekannte Unicast-Ziele gehen an genau einen Port."),
            F("Was ist in NetLab nicht simuliert?", new[] { "Spanning Tree", "Die MAC-Tabelle", "Das Fluten eines Broadcasts" }, 0, "Eine Schleife wird an der Rahmenkennung verworfen. Einen Block-Port nach Spanning Tree gibt es nicht.")),
        L("l9", 4, "Schicht 2", "VLAN",
            "Ein VLAN teilt einen Switch in mehrere Broadcast-Domänen. Ein Access-Port legt jeden Rahmen in genau ein VLAN. Ein Trunk trägt mehrere VLANs zwischen Switches. Die MAC-Tabelle gilt je VLAN, damit eine Adresse aus VLAN 10 nicht in VLAN 20 auftaucht.",
            "Ports ohne Eintrag bleiben bei VLAN 1, damit ein älteres Projekt sich weiter wie ein einziges Netz verhält. Ein leeres Feld erlaubter VLANs an einem Trunk bedeutet hier: alle VLANs. Zwei PCs am selben Switch erreichen sich nur, wenn ihre Access-Ports dasselbe VLAN haben. Die IP-Adresse ändert daran nichts.",
            "VLANs trennen Abteilungen, Gäste und Server, ohne für jede Gruppe einen eigenen Switch zu kaufen. Du prüfst sie, wenn zwei Geräte dieselbe Subnetznummer haben und sich trotzdem nicht sehen, oder wenn ein DHCP-Angebot ausbleibt, weil der Discover im falschen VLAN liegt.",
            "Das häufige Ticket „IP stimmt, Ping geht nicht“ ist oft ein VLAN und kein Kabel. Die Ausgabe unten zeigt genau diesen Fehlschlag: PC-01 in VLAN 10 erreicht PC-02 in VLAN 20 nicht.",
            "Lies an beiden Access-Ports die VLAN-Nummer. Sie müssen für ein gemeinsames Netz gleich sein. Den Trunk zwischen zwei Switches lässt du die benutzten VLANs tragen. Ein leeres Trunk-Feld ist die weite Voreinstellung, kein „Trunk aus“.",
            "Vorteil: Trennung auf dem vorhandenen Switch, weniger Broadcasts je Gruppe. Nachteil: eine vergessene Nummer wirkt wie ein Kabelbruch. Trunk und Access zu verwechseln schneidet VLANs ab oder lässt fremde mitlaufen.",
            "Zu glauben, gleiche IP-Netze überbrücken verschiedene Access-VLANs. Ein leeres Trunk-Feld als „kein VLAN“ zu lesen. Den Server in VLAN 10 zu stellen und den Client in VLAN 1 zu lassen und dann DHCP zu beschuldigen.",
            "Getrennte physische Switches leisten dieselbe Trennung und kosten Ports und Platz. Ein Router verbindet die VLANs wieder, wenn sie miteinander sprechen sollen. Das ist dann Routing, nicht ein größeres VLAN.",
            "Stehen die Access-Ports auf 10 und 20, endet der Ping von PC-01 nach 192.168.10.11 ohne Echo. Dieselbe Adresse im selben VLAN antwortet.",
            Lernausgaben.VlanGetrennt(),
            F("Wann erreicht PC A den PC B am selben Switch?", new[] { "Wenn beide Access-Ports im selben VLAN liegen", "Sobald beide ein Kabel haben, unabhängig vom VLAN", "Nur über NAT" }, 0, "Unterschiedliche Access-VLANs trennen die Broadcast-Domäne."),
            F("Was bedeutet ein leeres Feld erlaubter VLANs an einem Trunk in NetLab?", new[] { "Der Trunk trägt alle VLANs", "Der Trunk ist aus", "Nur VLAN 1" }, 0, "Die leere Liste ist die Voreinstellung und lässt jedes VLAN über den Trunk.")),
        L("l17", 5, "Vermittlung", "Standardgateway",
            "Das Standardgateway ist der Router im eigenen Netz, der Pakete für alle fremden Ziele annimmt. Es ist eine IP-Adresse, und diese Adresse muss in dem Netz liegen, das die eigene Maske beschreibt. Es ist nicht die Adresse des entfernten Servers.",
            "Der PC vergleicht das Ziel mit der eigenen Maske. Liegt es im eigenen Netz, sucht er die MAC des Ziels. Liegt es außerhalb, sucht er die MAC des Gateways und schickt das IP-Paket dorthin. Fehlt das Gateway, hat ein fremdes Ziel keinen nächsten Hop. Liegt das Gateway selbst außerhalb der Maske, ist es als Hop unbrauchbar.",
            "Jedes Endgerät, das mit einem anderen IP-Netz sprechen soll, braucht dieses Feld. Ein PC, der nur seinen Nachbarn im selben Netz anpingt, kommt ohne Gateway aus. Router untereinander benutzen oft eine konkrete Route statt nur das eine Standardziel.",
            "Der klassische Fehler „Internet geht nicht, der Kollege nebenan schon“ ist oft ein leeres oder falsches Gateway. Der Ping zum Nachbarn beweist dann nur das eigene Netz.",
            "Trage bei PC-01 192.168.10.1 ein, die Adresse von Router-01 auf der Seite von 192.168.10.0/24. Prüfe zuerst den Nachbarn 192.168.10.11, dann den Server 192.168.20.10. Nur der zweite Versuch braucht das Gateway.",
            "Vorteil: ein Eintrag genügt für alle fremden Ziele, solange der Router den Rest kennt. Nachteil: der PC merkt nicht, ob der Router die weitere Route hat. Ein erreichbares Gateway ist noch kein erreichbarer Server. Mehrere Gateways auf einer kleinen Schnittstelle verwirren mehr, als sie helfen.",
            "Die Serveradresse als Gateway einzutragen. Das Gateway aus dem anderen Netz zu nehmen, zum Beispiel 192.168.20.1 auf einem PC in 192.168.10.0/24. Ein erfolgreiches Gateway-Ping für den Beweis zu halten, dass jede Anwendung geht.",
            "Eine konkrete statische Route auf dem PC ist die Alternative, wenn nur ein bestimmtes Netz über einen bestimmten Hop laufen soll. Für einen normalen Arbeitsplatz ist das Standardgateway der richtige einfache Eintrag.",
            "Ohne Gateway auf PC-01 schlägt der Ping nach 192.168.20.10 fehl. Die Meldung nennt das fehlende Standardgateway. Der Nachbar im eigenen Netz wäre davon nicht betroffen.",
            Lernausgaben.PingOhneGateway(),
            F("Wo muss das Standardgateway liegen?", new[] { "Im eigenen Netz der Schnittstelle", "Immer im Netz des Zielservers", "Auf der Broadcast-Adresse" }, 0, "Der nächste Hop muss per ARP auf dem eigenen Link erreichbar sein."),
            F("Welcher Ping braucht kein Gateway?", new[] { "Der zum Nachbarn im selben Netz", "Jeder Ping über einen Router", "nslookup in ein fremdes Netz" }, 0, "Dasselbe Netz wird direkt auf dem Link aufgelöst.")),
        L("l7", 5, "Vermittlung", "Ping und der Rückweg",
            "Ein Ping sendet ICMP Echo Requests und erwartet Echo Replies. Erfolg heißt: die Antwort kommt an. Vier Wiederholungen sind der Normalfall. Die angezeigte Zeit ist eine Simulationszeit von einer Millisekunde je durchlaufenem Kabel, keine gemessene Laboruhr.",
            "NetLab prüft Schnittstelle, Adresse, Netzgrenze, nächsten Hop, ARP, Switch, Route und den Rückweg. Erreicht die Anfrage das Ziel und fehlt dort Gateway oder Route zurück, ist das kein Erfolg. TTL beginnt bei 64 und sinkt an jedem Router um 1. Bei 1 kann der Router ICMP Time Exceeded senden und leitet nicht weiter. Time Exceeded ist kein erfolgreicher Ping. tracert nutzt genau das.",
            "Ping ist die erste Erreichbarkeitsprobe, nachdem die eigene Adresse steht. Er beweist IP und ICMP, nicht einen Webserver, nicht DNS und nicht eine Dateifreigabe. Du benutzt ihn, um eine Störung auf „kommt an“ oder „kommt nicht an“ zu reduzieren.",
            "Ohne den Rückweg feierst man eine Anfrage, die das Ziel gesehen hat und deren Antwort unterwegs stirbt. Das Ticket bleibt rot, obwohl „das Kabel zum Server“ schon geprüft wurde.",
            "Prüfe zuerst einen Nachbarn, dann das Gateway, dann das Ziel. Lies Gesendet, Empfangen und Verlust. 0 Prozent und Antworten von der Zieladresse sind der Erfolg. Die Paketspur zeigt den ersten verworfenen Schritt, wenn es scheitert.",
            "Vorteil: ein Befehl, eine klare Zahl, ein Rückweg, der mitgeprüft wird. Nachteil: eine Firewall darf ICMP verbieten, während TCP erlaubt ist. Dann ist der Ping rot und die Anwendung trotzdem möglich, oder umgekehrt. Die Zeit in NetLab ist simuliert.",
            "Einen einzelnen gesendeten Rahmen schon als Erfolg zu werten. Den Ping zum Gateway zu überspringen. Time Exceeded als Verbindung zu lesen. Vier verlorene Pakete auf den Namen des Servers zu schieben, bevor die eigene Maske geprüft ist.",
            "tracert zeigt die Kette der Router, wenn der Ping als Ganzes scheitert und du den Hop suchst, an dem es abbricht. Ein TCP-Handshake auf Port 80 prüft einen Dienst, den ICMP nicht kennt.",
            "Mit Gateway erreicht PC-01 den Server 192.168.20.10. Vier Antworten, vier empfangen, 0 Prozent Verlust. Dieselbe Gegenstelle ohne Gateway auf PC-01 liefert keine dieser Antworten.",
            Lernausgaben.PingUeberRouter(),
            F("Wann ist ein Ping in NetLab erfolgreich?", new[] { "Wenn die Echo Reply ankommt", "Sobald das Kabel grün ist", "Wenn ARP einmal gesendet wurde" }, 0, "Grün ist nur der Verbindungszustand. Erfolg ist die Antwort."),
            F("Was passiert bei TTL 1 an einem Router, der weiterleiten müsste?", new[] { "Er verwirft und kann Time Exceeded senden", "Er setzt TTL wieder auf 64 und leitet weiter", "Er wandelt das Paket in DNS um" }, 0, "Der Router darf das Paket nicht mehr weiterreichen.")),
        L("l8", 5, "Vermittlung", "Statische Route und längstes Präfix",
            "Eine Route sagt, wohin ein Paket für ein bestimmtes Zielnetz geschickt wird. Eine verbundene Route entsteht von selbst aus der Adresse einer aktiven Schnittstelle. Eine statische Route trägst du ein: Zielnetz, Präfix, nächster Hop. Der nächste Hop muss direkt an einer Schnittstelle dieses Routers erreichbar sein.",
            "Bei mehreren passenden Routen gewinnt das längste Präfix. Eine verbundene Route gewinnt gegen eine statische Route derselben Länge. Die Standardroute ist 0.0.0.0/0. Ohne passende Route verwirft der Router das Paket. Eine Route, deren Hop selbst wieder geroutet werden müsste, wird nicht verwendet.",
            "Statische Routen brauchst du, wenn zwei Router mehr als die direkt angeschlossenen Netze kennen müssen. Im kleinen Labor ohne dynamisches Protokoll ist das der normale Weg. Die Standardroute nimmst du am Rand, dort wo „alles andere“ an einen nächsten Router geht.",
            "Ein Ping über einen Router scheitert oft nicht am Kabel, sondern an der einen fehlenden Zeile für das Zielnetz oder für den Rückweg. Die Tabelle macht diese Lücke sichtbar.",
            "Lies route print am Router. Jede angeschlossene Schnittstelle muss als verbundene Route erscheinen. Für ein Netz hinter dem nächsten Router ergänzt du eine Zeile, deren Hop im eigenen angeschlossenen Netz liegt. Danach prüfst du mit ping und mit tracert.",
            "Vorteil: jede Zeile ist erklärbar und bleibt stehen, bis jemand sie ändert. Nachteil: bei vielen Netzen wird die Liste lang und veraltet, wenn ein Hop umzieht. Dynamische Routingprotokolle sind hier nicht simuliert. Eine falsche längere Route überstimmt eine richtige kürzere.",
            "Den Hop in ein Netz zu legen, das der Router nur über eine andere Route kennt. 0.0.0.0/0 für spezifischer zu halten als 10.2.2.0/24. Nur eine Richtung einzutragen und den Rückweg zu vergessen.",
            "Nur verbundene Netze reichen, solange jedes Ziel direkt am Router hängt. Sobald ein zweiter Router dazwischen steht, braucht es die zusätzliche Zeile oder eine Standardroute.",
            "route print auf Router-01 im Firmennetz zeigt die beiden angeschlossenen Netze 192.168.10.0/24 und 192.168.20.0/24. Ein ferneres Netz stünde darunter als statische Zeile.",
            Lernausgaben.Route(),
            F("Welche Route gewinnt für 10.1.2.5: 10.1.0.0/16 oder 10.1.2.0/24?", new[] { "10.1.2.0/24", "10.1.0.0/16", "Beide gleichzeitig" }, 0, "Das längere Präfix ist der speziellere Eintrag."),
            F("Was ist 0.0.0.0/0?", new[] { "Die Standardroute", "Die Broadcast-Adresse eines /24", "Eine MAC-Adresse" }, 0, "Sie passt auf jedes Ziel und verliert gegen jedes längere Präfix.")),
        L("l10", 6, "Dienste", "DHCP",
            "DHCP vergibt einem Client eine IPv4-Adresse aus einem Pool. Die vier Schritte heißen Discover, Offer, Request und Ack. Der Client beginnt ohne Adresse. Der Server antwortet nur, wenn sein Pool zum VLAN und zum eigenen Netz passt.",
            "Discover ist ein Broadcast. Kommt kein Angebot, bleibt die Schnittstelle ohne Adresse. NetLab erfindet dann keine und setzt auch kein APIPA. Relay über Router gibt es nicht. Der Server muss im selben VLAN erreichbar sein. ipconfig /release löscht eine per DHCP gesetzte Adresse. ipconfig /renew fordert eine neue an. Statische Adressen lassen beide Schalter unverändert.",
            "DHCP nimmst du für Arbeitsplätze, die oft wechseln. Server, Router und Drucker, die immer unter derselben Adresse erreichbar sein müssen, trägst du statisch ein. Du prüfst DHCP, wenn ein PC nach dem Start keine Adresse hat.",
            "Ein leeres Adressfeld ist oft kein „Windows-Fehler“, sondern ein Discover, der das passende VLAN nicht findet, oder ein Pool, der woanders steht. Die Meldung sagt dann, dass keine Adresse erfunden wurde.",
            "Stelle die Schnittstelle auf DHCP, leere die Adresse und führe ipconfig /renew aus. Der Pool braucht Netz, Präfix, Anfang, Ende, Gateway, DNS und die VLAN-Nummer des Clients. Die vergebene Adresse muss danach in ipconfig stehen.",
            "Vorteil: viele Clients bekommen eindeutige Adressen, ohne dass jemand jede von Hand pflegt. Nachteil: ohne erreichbaren Server bleibt der Client stumm. Ein zu kleiner Pool geht leer. Eine falsche VLAN-Nummer am Pool antwortet der falschen Gruppe oder keiner.",
            "Eine statische Adresse im Client zu lassen und sich über /renew zu wundern. APIPA zu erwarten. Den DHCP-Server in ein anderes VLAN zu stellen und kein Relay zu haben. Den Pool auf einem Router zu suchen, der in diesem Labor keiner ist, solange du ihn nicht als Server mit Pool einrichtest.",
            "Statische Adressen sind die Alternative für wenige, feste Geräte. Sie überleben ohne DHCP-Server und kosten Pflege. Beides kann im selben Netz nebeneinander stehen, wenn sich die Bereiche nicht doppelt vergeben.",
            "Ein Client ohne Adresse holt sich im Beispiel 192.168.50.10/24, Gateway 192.168.50.1. Die Zeile nennt die vergebene Adresse. Kommt kein Server, bleibt das Feld leer.",
            Lernausgaben.Dhcp(),
            F("Was passiert ohne DHCP-Server?", new[] { "Die Schnittstelle bleibt ohne Adresse", "NetLab wählt 192.168.0.1", "Es wird immer APIPA gesetzt" }, 0, "Kein Angebot heißt keine erfundene Adresse."),
            F("Welches VLAN muss zum Discover passen?", new[] { "Das VLAN am Pool und am Access-Port des Clients", "Immer VLAN 99", "Keins, DHCP ignoriert Schicht 2" }, 0, "Der Pool antwortet nur im eingetragenen VLAN.")),
        L("l11", 6, "Dienste", "DNS",
            "DNS macht aus einem Namen eine Adresse. nslookup schickt die Frage an den eingetragenen DNS-Server, Port 53, UDP. Der Server antwortet nur mit einem Namen, der in seiner Tabelle steht. Ein unbekannter Name liefert keine Adresse. NetLab erfindet keinen Treffer.",
            "Der Client braucht dafür eine eigene IP, ein erreichbares Gateway, falls der Server nicht im eigenen Netz liegt, und das Feld DNS-Server. Der Server braucht den Namen und die Zieladresse als Eintrag. Groß- und Kleinschreibung spielt keine Rolle. Ein zweiter, falscher Eintrag gewinnt nicht durch Wunschdenken: Es gilt, was in der Tabelle steht.",
            "Menschen merken sich srv.labor leichter als 192.168.20.10. Programme auch. Du prüfst DNS, wenn die Adresse per Ping antwortet, der Name aber nicht, oder wenn ein Name auf die falsche Adresse zeigt.",
            "Ohne diese Trennung hält man einen Namensfehler für einen Netzwerkausfall. Der Ping auf die Adresse ist grün, der Klick auf den Namen rot. Das sind zwei verschiedene Schichten.",
            "Setze auf PC-01 den DNS-Server auf die Adresse von SRV-01. Trage am Server srv.labor mit 192.168.20.10 ein. nslookup srv.labor muss diese Adresse nennen. nslookup fehlt.labor muss sagen, dass nichts erfunden wurde.",
            "Vorteil: Namen bleiben stabil, wenn sich eine Adresse geplant ändert und der Eintrag mitzieht. Nachteil: ein veralteter Eintrag führt zuverlässig zur falschen Maschine. DNS beweist nicht, dass der Dienst auf der Adresse läuft. Dafür brauchst du danach ping oder einen Handshake.",
            "Den Namen anpingen und das Ergebnis für DNS halten, obwohl nur eine Adresse geprüft wurde. Einen Eintrag auf dem Client zu suchen, obwohl die Tabelle auf dem Server liegt. Eine erfundene Antwort zu erwarten, damit die Aufgabe „trotzdem grün“ wird.",
            "Eine lokale Hosts-Datei am PC ist die Alternative für einen einzelnen Rechner und existiert in dieser Simulation nicht. Hier ist die Tabelle am Server die einzige Namensquelle. Die IP direkt zu verwenden umgeht DNS und taugt als Gegenprobe.",
            "nslookup srv.labor liefert „Name srv.labor Adresse 192.168.20.10.“ Der unbekannte Name fehlt.labor endet ohne diese Adresse und mit dem Hinweis, dass nichts erfunden wurde.",
            Lernausgaben.Nslookup() + "\n\n" + Lernausgaben.NslookupUnbekannt(),
            F("Was liefert nslookup für einen Namen ohne Eintrag?", new[] { "Keine Adresse", "Immer die Adresse des DNS-Servers als Antwort", "Eine zufällige öffentliche Adresse" }, 0, "Unbekannte Namen bleiben unbekannt."),
            F("Wo steht der Eintrag?", new[] { "Auf dem DNS-Server", "Nur in der ARP-Tabelle des Clients", "In der Subnetzmaske" }, 0, "Die Tabelle des Servers entscheidet. Die ARP-Tabelle kennt keine Namen.")),
        L("l18", 6, "Dienste", "TCP und UDP",
            "TCP baut eine Sitzung mit einem Drei-Wege-Handshake auf. UDP schickt ein einzelnes Datagramm und merkt sich keine Sitzung. Beides sind Transportprotokolle über IP. Sie sind nicht dasselbe wie ein Ping.",
            "NetLab führt den Handshake nur aus, wenn das Ziel den Port wirklich abhört: HTTP 80, HTTPS 443, FTP 21 und DNS 53, sofern der Dienst an ist. HTTPS enthält kein Zertifikat, FTP keine Datei. Ein geschlossener Port erzeugt keine Sitzung, und es wird keine erfunden. UDP ist ein Datagramm an den genannten Port. netstat zeigt nur Handshakes, die zustande kamen.",
            "Du prüfst TCP, wenn eine Anwendung einen Port braucht und ICMP schon antwortet. Du prüfst UDP, wenn der Dienst so arbeitet, zum Beispiel DNS. Ein grüner Ping ersetzt diese Prüfung nicht, weil eine Firewall ICMP durchlassen und TCP verwerfen kann.",
            "Das Ticket „Server pingbar, Seite geht nicht“ ist oft ein geschlossener Port oder eine fehlende Regel und kein Adressfehler. netstat zeigt, ob die Sitzung ESTABLISHED ist oder nie entstand.",
            "Schalte am Server nur den Dienst ein, den die Aufgabe verlangt. Prüfe den Port, den die Anwendung wirklich nutzt. Lies danach netstat auf dem Client. Steht dort nichts, kam kein Handshake zustande.",
            "Vorteil: du siehst den Unterschied zwischen „IP lebt“ und „der Dienst hört“. Nachteil: der Inhalt fehlt. Ein erfolgreicher Handshake auf 443 ist kein Beweis für ein gültiges Zertifikat. Ein UDP-Datagramm ist kein Beweis, dass die Anwendung die Daten verstanden hat.",
            "Port 80 zu prüfen und von HTTPS zu sprechen. Eine Sitzung zu erwarten, nur weil der Port in einem Lehrbuch steht, der Schalter aber aus ist. netstat mit arp -a zu verwechseln.",
            "ICMP bleibt die grobe Erreichbarkeit. Der Handshake ist die feinere Probe für einen konkreten Dienst. Beides gehört in eine Fehlersuche, in dieser Reihenfolge.",
            "SRV-01 im Firmennetz hört HTTP nicht ab. Ein Handshake von PC-01 auf Port 80 endet deshalb ohne Sitzung. Die Meldung kommt aus der Simulation.",
            Lernausgaben.TcpGeschlossen(),
            F("Wann zeigt netstat eine Sitzung?", new[] { "Nach einem Handshake an einen geöffneten Port", "Nach jedem Ping", "Schon beim Tippen des Befehls" }, 0, "Ohne hörenden Dienst gibt es keinen Handshake."),
            F("Was enthält HTTPS in NetLab?", new[] { "Den Handshake, kein Zertifikat", "Die übertragene Webseite", "Den kompletten TLS-Inhalt" }, 0, "Der Port kann den Handshake führen. Zertifikat und Seiteninhalt werden nicht simuliert.")),
        L("l12", 7, "Rand und Filter", "NAT und Firewall",
            "NAT auf einem Router schreibt die private Quelladresse in die Adresse der äußeren Schnittstelle um, wenn das Paket dort hinausgeht. Die Antwort wird zurückübersetzt, bevor der Router sie als eigenes Paket ansieht. Eine Firewall verwirft, wenn keine Regel erlaubt. Ein Router ohne Regeln leitet weiter.",
            "Die äußere Schnittstelle muss benannt sein, zum Beispiel Gi0/1. Ohne Rückroute auf der Außenseite ist NAT der Grund, warum die Antwort überhaupt ankommt. Eine vorhandene Route zurück braucht kein NAT. Bei der Firewall gewinnt die erste passende Regel. Eine Regel nur für ICMP lässt Ping durch und erlaubt TCP nicht nebenbei.",
            "NAT nimmst du am Übergang von einem privaten Netz zu einer Seite, die das private Netz nicht zurückrouten kann. Die Firewall nimmst du, wenn nicht jeder Verkehr durch soll. Im internen Netz zwischen zwei gerouteten LANs ist NAT meist der falsche Hebel.",
            "Ein Ping von 192.168.1.10 nach 203.0.113.10 scheitert, obwohl alle Kabel stehen, wenn die Außenseite den Rückweg nicht kennt und NAT aus ist. Eine Firewall ohne Erlauben-Regel erzeugt dasselbe Symptom mit einer anderen Ursache.",
            "Prüfe zuerst, ob eine Route zurück existiert. Fehlt sie und ist die Außenseite markiert, schalte NAT an. Bei einer Firewall lies die Regeln von oben: Die erste passende entscheidet. Ergänze ICMP nur, wenn Ping erlaubt sein soll, und TCP mit Port, wenn der Dienst erlaubt sein soll.",
            "Vorteil: private Adressen können eine Außenstelle erreichen, ohne dass dort jede private Route gepflegt wird. Die Firewall macht aus „alles“ ein „nur das“. Nachteil: NAT verdeckt die wahre Quelladresse und ist keine vollständige Stateful Inspection. Eine zu frühe Verbieten-Regel schluckt Verkehr, den eine spätere Zeile erlaubt hätte.",
            "NAT im selben LAN einzuschalten und einen Erfolg zu erwarten, den es dort nicht braucht. Die Firewall mit dem Router zu verwechseln: ohne Regeln leitet der Router, die Firewall verwirft. Nur ICMP zu erlauben und sich über den toten Webserver zu wundern.",
            "Eine statische Route auf der Außenseite zurück ins private Netz macht NAT für diesen Ping unnötig. Das ist richtig, wenn das Gegenüber die privaten Netze kennen darf. Dürfen darf es das oft nicht.",
            "Dieselbe Gegenstelle einmal ohne und einmal mit NAT. Ohne Übersetzung findet die Antwort den Rückweg nicht. Mit NAT auf Gi0/1 kommen die Echo Replies an. Die privaten Adressen bleiben unverändert.",
            Lernausgaben.NatAus(),
            F("Wann übersetzt NAT in NetLab?", new[] { "Beim Verlassen der als außen markierten Schnittstelle", "Bei jedem Ping im lokalen Netz", "Nur für IPv6" }, 0, "Innen bleibt die private Adresse erhalten."),
            F("Was tut eine Firewall ohne Erlauben-Regel?", new[] { "Sie verwirft das Paket", "Sie leitet alles weiter", "Sie erlaubt nur Ping" }, 0, "Implizites Verwerfen gilt, wenn keine Regel erlaubt. Ein Router ohne Regeln leitet dagegen weiter.")),
        L("l19", 7, "Diagnose", "ping, ipconfig, tracert, nslookup",
            "Die vier Befehle beantworten vier verschiedene Fragen. ipconfig zeigt, was an dieser Schnittstelle konfiguriert ist. ping zeigt, ob eine IPv4 antwortet. tracert zeigt, welcher Router auf dem Weg Time Exceeded schickt oder wo die Kette abbricht. nslookup zeigt, welche Adresse ein Name beim eingetragenen DNS-Server hat.",
            "Die Reihenfolge spart Irrwege. Erst die eigene Konfiguration, dann der Nachbar, dann das Gateway, dann das Ziel per Adresse, dann der Name, dann der Port. Jeder Befehl darf nur die Frage entscheiden, die er wirklich stellt. Die Zeiten von ping und tracert sind hier Simulationszeiten, eine Millisekunde je Kabel.",
            "Du benutzt die Reihe bei jedem Ticket, bevor du Geräte tauscht. Sie trennt „bei mir falsch eingetragen“ von „unterwegs verloren“ und von „der Name zeigt woanders hin“.",
            "Wer mit nslookup anfängt, obwohl die eigene Adresse leer ist, jagt einen Namensfehler, den es noch nicht geben kann. Wer nur pingt, übersieht eine falsche Maske, die ipconfig sofort gezeigt hätte.",
            "Lies ipconfig /all vollständig: Adresse, Maske, Gateway, DNS, MAC, VLAN. Ping den Nachbarn, dann das Gateway, dann die Zieladresse. tracert benennt den letzten Hop, der noch geantwortet hat. nslookup erst, wenn die Adresse des DNS-Servers erreichbar ist.",
            "Vorteil: vier kurze Befehle, jeder mit einem engen Ergebnis. Nachteil: keiner zeigt die Anwendungsschicht vollständig. Ein guter Ping und ein guter Name beweisen noch keinen offenen Port 443. Die Ausgabe muss zum Befehl passen. Eine leere Zeile ist ein Ergebnis, keine kaputte Konsole.",
            "Alle vier auf einmal abzusetzen und die erste rote Zeile der falschen Ursache zuzuordnen. tracert und ping zu vertauschen. nslookup gegen eine Adresse laufen zu lassen, die kein DNS-Server ist, und die Fehlermeldung zu überlesen.",
            "Die Paketspur ist die Ergänzung, wenn der Befehl nur „geht nicht“ sagt. arp -a und route print vertiefen Schicht 2 und die Routingtabelle. Sie ersetzen ipconfig nicht.",
            "Dieselbe Gegenstelle, drei echte Ausgaben: die Konfiguration von PC-01, der Ping nach 192.168.20.10 und die Verfolgung dorthin. Adresse, Antwort und Hop müssen zusammenpassen.",
            Lernausgaben.Ipconfig() + "\n\n" + Lernausgaben.PingUeberRouter() + "\n\n" + Lernausgaben.Tracert(),
            F("Welcher Befehl zeigt Maske und Gateway?", new[] { "ipconfig", "nslookup", "netstat" }, 0, "ipconfig liest die Schnittstelle. nslookup fragt einen Namen, netstat zeigt Sitzungen."),
            F("Was zeigt tracert, das ein einzelner Ping nicht als Hop-Liste zeigt?", new[] { "Die Router, die Time Exceeded senden, bis zum Ziel oder zum Abbruch", "Die MAC-Tabelle des Switches", "Den HTML-Inhalt" }, 0, "tracert erhöht die TTL und sammelt die Antworten der Router.")),
        L("l20", 7, "Diagnose", "Eine Störung in der richtigen Reihenfolge",
            "Eine Störung ist ein Unterschied zwischen dem verlangten Zustand und dem gemessenen. Die Reihenfolge ist immer dieselbe: Wortlaut der Meldung, eigene Schnittstelle, Leitung und VLAN, Nachbar, Gateway, Route, Dienst, Name. Pro Schritt änderst du nur eine Ursache und misst erneut.",
            "Die Paketspur endet am ersten verworfenen Schritt. Alles davor ist noch intakt. Der lokale Hinweis wiederholt die Simulationsmeldung in fünf Stufen und sendet nichts aus dem Projekt. Grün, Rot und die Statuslampe beschreiben die Leitung, nicht den Ping. Ein Adresskonflikt, ein falsches VLAN, ein leeres Gateway und eine Firewall ohne Regel erzeugen alle einen roten Ping und sind verschiedene Ursachen.",
            "Du arbeitest so, weil zufälliges Ändern von Adressen, VLANs und Regeln neue Fehler neben den alten stellt. In der Prüfung und im Betrieb zählt, dass du die Ursache belegen kannst, nicht dass irgendwann etwas antwortet.",
            "Das offene Problem der meisten Anfänger ist nicht das fehlende Wissen über einen Befehl, sondern der Sprung zur dritten Schicht, während die zweite noch getrennt ist. Diese Lektion hält die Reihenfolge fest.",
            "Lies die Meldung wörtlich. Steht dort das Standardgateway, prüfe nur dieses Feld und miss den Ping erneut. Steht dort ein VLAN, ändere nur die Access-Ports. Steht dort ein Konflikt, ändere eine der doppelten Adressen. Die Aufgaben der Werkstatt sind genau diese Fälle, und die erwartete Ausgabe steht vor dem Auswerten.",
            "Vorteil: du kannst einen Fehlschlag wiederholen und einem anderen erklären. Nachteil: die Reihe kostet ein paar Befehle, die sich bei einem offensichtlichen herausgezogenen Kabel lang anfühlen. Trotzdem bleibt der erste Blick auf die Leitung billiger als ein neuer Router.",
            "Mehrere Dinge auf einmal ändern. Die Beispielpriorität eines Tickets mit der technischen Ursache verwechseln. Eine Simulation für das physische Netz im Raum halten. Eine amtliche IHK-Note aus der Übungsprüfung lesen. Die Note im Programm ist ein Übungsschlüssel.",
            "Ein Kollege kann dieselbe Reihe mit anderen Werkzeugen gehen: Lampen, switchport, Routing-Tabelle, Server-Log. Die Reihenfolge der Schichten bleibt. NetLab bildet den messbaren Teil davon nach und lässt TLS-Inhalt, Spanning Tree, SLAAC und DHCP-Relay bewusst weg.",
            "Ohne Standardgateway auf PC-01 endet der Ping nach 192.168.20.10 mit einer Meldung, die das Gateway nennt. Der nächste Schritt ist nur dieses Feld, danach derselbe Ping. Die Aufgaben starten bei genau solchen einzelnen Ursachen.",
            Lernausgaben.PingOhneGateway(),
            F("Was änderst du nach einer Meldung zum Standardgateway als Nächstes?", new[] { "Nur das Gateway, dann denselben Ping", "Adresse, VLAN, NAT und Firewall gleichzeitig", "Den DNS-Namen des Ziels" }, 0, "Eine Ursache pro Messung. Sonst weißt du nicht, welche Änderung geholfen hat."),
            F("Was beweist eine grüne Leitung?", new[] { "Dass das Kabel als aktiv gilt", "Dass der Ping erfolgreich war", "Dass DNS den Namen kennt" }, 0, "Die Farbe der Leitung ist der Verbindungszustand. Erfolg ist die Antwort des Ziels."))
    };

    static Lektion L(string id, int stufe, string stufeName, string titel,
        string was, string wie, string wann, string problem, string anwenden,
        string vorNach, string fehler, string alternativ, string praxis, string ausgabe,
        params Quizfrage[] quiz)
    {
        var text = string.Join("\n\n", new[]
        {
            "Was ist das?\n" + was,
            "Wie funktioniert es?\n" + wie,
            "Wann und warum?\n" + wann,
            "Welches Problem löst das?\n" + problem,
            "So wendest du es an\n" + anwenden,
            "Vorteile und Nachteile\n" + vorNach,
            "Typische Anfängerfehler\n" + fehler,
            "Alternativen\n" + alternativ,
            "Praxis\n" + praxis
        }) + Lernausgaben.Kasten(ausgabe);
        return new Lektion(id, stufe, stufeName, titel, text, quiz);
    }

    static Quizfrage F(string frage, string[] optionen, int richtig, string erklaerung)
        => new(frage, optionen, richtig, erklaerung);

    public static bool AntwortRichtig(Quizfrage frage, int index) => index == frage.Richtig;

    public static IReadOnlyList<Quizfrage> Pruefung(int seed)
    {
        var alle = Lektionen.SelectMany(l => l.Quiz).ToList();
        var rng = new Random(seed);
        for (var i = alle.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (alle[i], alle[j]) = (alle[j], alle[i]);
        }
        return alle.Take(10).ToList();
    }

    public static string Note(int punkte, int maximum)
    {
        var prozent = maximum == 0 ? 0 : punkte * 100 / maximum;
        var name = prozent switch
        {
            >= 92 => "sehr gut",
            >= 81 => "gut",
            >= 67 => "befriedigend",
            >= 50 => "ausreichend",
            >= 30 => "mangelhaft",
            _ => "ungenügend"
        };
        return name + " (" + punkte + " von " + maximum + " Punkten, " + prozent + " %). Übungsnote nach einem IHK-ähnlichen Schlüssel, keine amtliche Prüfung.";
    }
}

public static class LokalHinweis
{
    public static IReadOnlyList<string> Stufen(string? grund)
    {
        var text = string.IsNullOrWhiteSpace(grund) ? "Es liegt kein Fehlertext vor." : grund.Trim();
        if (text.Length > 180) text = text[..180];
        return new[]
        {
            "Stufe 1. Lies die letzte Meldung wörtlich: " + text,
            "Stufe 2. Prüfe Adresse, Maske und ob das Ziel im eigenen Netz liegt. Außerhalb brauchst du ein Gateway im eigenen Netz.",
            "Stufe 3. Folge der Paketspur bis zum ersten verworfenen Schritt. Davor ist der Weg noch intakt.",
            "Stufe 4. Die konkrete Ursache aus der Simulation lautet: " + text,
            "Stufe 5. Ändere nur diese Ursache und prüfe erneut. Der Hinweis steht im Programm. Es wird nichts aus dem Projekt gesendet."
        };
    }
}

public static class OsiBezug
{
    public static IReadOnlyList<int> AktiveSchichten(Schritt? schritt)
    {
        var header = schritt?.Paket?.Header ?? "";
        var liste = new List<int>();
        if (header.Contains("Ethernet", StringComparison.Ordinal) || header.Contains("lokal", StringComparison.Ordinal))
        {
            liste.Add(1);
            liste.Add(2);
        }
        if (header.Contains("IPv4", StringComparison.Ordinal) || header.Contains("IPv6", StringComparison.Ordinal) || header.Contains("ARP", StringComparison.Ordinal) || header.Contains("ICMP", StringComparison.Ordinal) || header.Contains("ND", StringComparison.Ordinal))
            liste.Add(3);
        if (header.Contains("TCP", StringComparison.Ordinal) || header.Contains("UDP", StringComparison.Ordinal))
            liste.Add(4);
        if (header.Contains("DHCP", StringComparison.Ordinal) || header.Contains("DNS", StringComparison.Ordinal))
            liste.Add(7);
        return liste;
    }
}
