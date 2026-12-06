namespace NetLab.Engine;

public sealed record Quizfrage(string Frage, IReadOnlyList<string> Optionen, int Richtig, string Erklaerung);

public sealed record Lektion(string Id, int Stufe, string StufeName, string Titel, string Theorie, IReadOnlyList<Quizfrage> Quiz);

public static class Lernen
{
    public static IReadOnlyList<Lektion> Lektionen { get; } = new Lektion[]
    {
        new("l1", 1, "Grundlagen", "Was ein Netzwerk ist",
            """
            Ein Netzwerk verbindet Geräte, damit sie Daten austauschen. Im lokalen Netz (LAN) stehen die Geräte eines Standorts, oft über Kupfer oder Glasfaser. WLAN ist ein LAN ohne Kabel bis zum Access Point. Ein WAN verbindet Standorte über größere Entfernungen.

            Im Client-Server-Prinzip fordert ein Client eine Leistung an, der Server erbringt sie. Peer-to-Peer bedeutet, dass Geräte gleichzeitig anbieten und nutzen. Beides kann im selben Netz vorkommen.

            NetLab bildet solche Netze nach. Die Pakete verlassen das Programm nicht und erreichen keine echten Geräte in deinem Zimmer oder in der Firma.
            """,
            new[]
            {
                new Quizfrage("Was beschreibt ein LAN?", new[] { "Nur die Verbindung zweier Rechenzentren über Kontinente", "Das Netz an einem Standort", "Ausschließlich WLAN" }, 1, "LAN ist das lokale Netz eines Standorts. WLAN kann ein Teil davon sein."),
                new Quizfrage("Was tut ein Client?", new[] { "Er fordert eine Leistung an", "Er ersetzt immer den Router", "Er vergibt zwingend alle IP-Adressen" }, 0, "Der Client stellt die Anfrage. Wer die Leistung erbringt, ist der Server.")
            }),
        new("l2", 1, "Grundlagen", "PC, Switch und Router",
            """
            Ein PC oder Server ist ein Endgerät. Es besitzt eine IP-Adresse und erzeugt zum Beispiel einen Ping.

            Ein Switch arbeitet in dieser Version auf Schicht 2. Er merkt sich, hinter welchem Port eine MAC-Adresse liegt, und leitet Ethernet-Rahmen dorthin. Eine unbekannte Ziel-MAC oder einen Broadcast schickt er an alle anderen aktiven Ports. Dieselbe Rahmenkennung leitet er an einem Switch nicht ein zweites Mal weiter, damit eine Kabelschleife die Simulation nicht endlos flutet. Spanning Tree ist damit nicht simuliert.

            Ein Router verbindet IP-Netze. Er entfernt den eingehenden Ethernet-Rahmen, entscheidet anhand der Routingtabelle und baut für die ausgehende Schnittstelle einen neuen Rahmen. Dafür braucht er die MAC-Adresse des nächsten Hops.
            """,
            new[]
            {
                new Quizfrage("Woran erkennt ein Switch in NetLab das Ziel?", new[] { "An der MAC-Adresse", "An der TCP-Portnummer", "Am Hostnamen" }, 0, "Die MAC-Tabelle ordnet eine MAC-Adresse einem Port zu."),
                new Quizfrage("Wozu dient ein Router?", new[] { "Er verbindet verschiedene IP-Netze", "Er ersetzt jede MAC-Adresse durch eine IP", "Er sendet jeden Rahmen an alle Ports" }, 0, "Der Router trifft die Entscheidung zwischen Netzen. Das Fluten unbekannter Rahmen ist die Aufgabe des Switches.")
            }),
        new("l3", 1, "Grundlagen", "Schichten, knapp und ohne Mythos",
            """
            Das OSI-Modell ordnet Aufgaben in sieben Schichten: Anwendung, Darstellung, Sitzung, Transport, Vermittlung, Sicherung, Bitübertragung. TCP/IP in der Praxis bündelt die oberen drei oft zur Anwendungsschicht und nennt dann vier Schichten: Netzzugang, Internet, Transport, Anwendung.

            Für den Ping in NetLab 0.1.0 gilt: ICMP nutzt IP. IP steckt in einem Ethernet-Rahmen, solange das Paket auf einer Ethernet-Verbindung liegt. Der Switch bewertet den Ethernet-Rahmen. Der Router bewertet das IP-Paket. Eine eigene OSI-Animation gibt es in dieser Version noch nicht. Die Schichten werden deshalb im Protokolltext benannt und nicht als bewegte Grafik behauptet.
            """,
            new[]
            {
                new Quizfrage("Welche Schicht trägt in diesem Modell die IP-Adresse?", new[] { "Vermittlung", "Bitübertragung", "Sitzung" }, 0, "Die IP-Adresse gehört zur Vermittlungsschicht, im TCP/IP-Modell zur Internetschicht."),
                new Quizfrage("Was bewertet der Switch in Version 0.1.0?", new[] { "Den Ethernet-Rahmen", "Den HTTP-Inhalt", "Das TLS-Zertifikat" }, 0, "HTTP und TLS werden hier nicht simuliert. Der Switch sieht MAC-Adressen.")
            }),
        new("l4", 2, "IP-Adressierung", "IPv4 und die Maske",
            """
            Eine IPv4-Adresse hat 32 Bits, geschrieben als vier Dezimalzahlen von 0 bis 255. Die Subnetzmaske markiert, welche Bits das Netz und welche einen Host benennen. /24 entspricht 255.255.255.0: die ersten 24 Bits sind das Netz.

            Zwei Adressen liegen im selben Netz, wenn Adresse UND Maske dieselbe Netzadresse ergibt. Private Bereiche nach RFC 1918 sind 10.0.0.0/8, 172.16.0.0/12 und 192.168.0.0/16. 169.254.0.0/16 ist APIPA, eine automatisch gewählte Adresse ohne DHCP. APIPA vergibt NetLab nicht von selbst.

            Version 0.1.0 konfiguriert IPv4 statisch. DHCP, IPv6, SLAAC und DNS sind noch nicht in der Simulation.
            """,
            new[]
            {
                new Quizfrage("Welche Maske gehört zu /24?", new[] { "255.255.255.0", "255.255.0.0", "255.0.0.0" }, 0, "/24 setzt die ersten drei Oktette auf 255."),
                new Quizfrage("Ist 192.168.5.20 eine private Adresse?", new[] { "Ja, sie liegt in 192.168.0.0/16", "Nein, sie ist öffentlich", "Nur an einem Freitag" }, 0, "192.168.0.0 bis 192.168.255.255 sind privat.")
            }),
        new("l5", 2, "IP-Adressierung", "Netz, Broadcast und die Sonderfälle",
            """
            Die Netzadresse ist Adresse UND Maske. Bei einer gewöhnlichen Maske bis /30 ist die Broadcast-Adresse Netz ODER invertierte Maske. Der erste nutzbare Host ist Netz + 1, der letzte Broadcast − 1. Die Anzahl der Hosts ist 2 hoch Hostbits, minus 2.

            /32 benennt genau eine Adresse. Einen Hostbereich daneben und einen Broadcast gibt es nicht. /31 stellt nach RFC 3021 zwei nutzbare Adressen bereit, typisch für eine Punkt-zu-Punkt-Verbindung. Netzwerk- und Broadcastadresse werden dabei nicht geopfert. NetLab rechnet beide Fälle so und behandelt sie im Ping nicht wie ein normales /24.
            """,
            new[]
            {
                new Quizfrage("Erste nutzbare Adresse in 192.168.10.0/24?", new[] { "192.168.10.1", "192.168.10.0", "192.168.10.255" }, 0, "192.168.10.0 ist die Netzadresse, 192.168.10.255 der Broadcast."),
                new Quizfrage("Wie viele nutzbare Adressen hat ein /31?", new[] { "2", "0", "254" }, 0, "RFC 3021 nutzt beide Adressen des Paares.")
            }),
        new("l6", 4, "Switching", "ARP",
            """
            IP allein bringt einen Rahmen nicht über Ethernet. Der Absender braucht die MAC-Adresse des nächsten Geräts. Liegt das Ziel im eigenen Netz, ist das die MAC des Ziels. Liegt es außerhalb, ist es die MAC des Standardgateways.

            Fehlt der Eintrag, sendet das Gerät eine ARP-Anfrage an die Broadcast-MAC FF-FF-FF-FF-FF-FF: Wer hat diese IP? Jedes Gerät, das die Adresse trägt, antwortet mit seiner MAC. Der Switch flutet die Anfrage und lernt dabei die Quell-MAC. Die Antwort ist ein Unicast.

            Antworten zwei Geräte auf dieselbe IP, meldet NetLab einen Adresskonflikt und wertet den Ping nicht als Erfolg. Die ARP-Tabelle bleibt im laufenden Projekt, bis du den Zustand zurücksetzt. Sie steht nicht in der Projektdatei.
            """,
            new[]
            {
                new Quizfrage("Wohin geht eine ARP-Anfrage?", new[] { "An die Broadcast-MAC", "Immer nur an den Router", "An die Adresse 127.0.0.1" }, 0, "Die Anfrage muss jeder hören, weil der Absender die Ziel-MAC noch nicht kennt."),
                new Quizfrage("Welche MAC sucht ein PC für ein Ziel in einem anderen Netz?", new[] { "Die MAC des Gateways", "Die MAC des weit entfernten Servers", "Eine zufällige MAC" }, 0, "Der nächste Hop im eigenen Netz ist das Gateway. Der Server liegt hinter dem Router.")
            }),
        new("l7", 5, "Routing", "Ping und der Rückweg",
            """
            Ein Ping sendet ICMP Echo Requests und erwartet Echo Replies. NetLab prüft dabei Schnittstelle, Adresse, Netzgrenze, nächsten Hop, ARP, Switch-Weiterleitung, Route und den Rückweg. Vier Wiederholungen sind der Normalfall. Die angezeigte Zeit ist eine Simulationszeit von einer Millisekunde je durchlaufenem Kabel, keine gemessene Laborzeit.

            Erreicht die Anfrage das Ziel, fehlt dem Ziel aber Gateway oder Route zurück, ist das kein Erfolg. Die Meldung sagt dann, dass die Antwort den Rückweg nicht findet. Eine fehlende Route am Router nennt den Router und das Zielnetz.

            TTL beginnt bei 64 und sinkt an jedem Router um 1. Bei 1 sendet der Router ICMP Time Exceeded und leitet nicht weiter. tracert nutzt genau das. Time Exceeded ist kein erfolgreicher Ping.
            """,
            new[]
            {
                new Quizfrage("Wann ist ein Ping in NetLab erfolgreich?", new[] { "Wenn die Echo Reply ankommt", "Sobald das Kabel grün ist", "Wenn ARP einmal gesendet wurde" }, 0, "Grün ist nur der Verbindungszustand. Erfolg ist die Antwort."),
                new Quizfrage("Was passiert bei TTL 1 an einem Router, der weiterleiten müsste?", new[] { "Er verwirft und kann Time Exceeded senden", "Er setzt TTL wieder auf 64 und leitet weiter", "Er wandelt das Paket in DNS um" }, 0, "Der Router darf das Paket nicht mehr weiterreichen.")
            }),
        new("l8", 5, "Routing", "Statische Route und längstes Präfix",
            """
            Eine verbundene Route entsteht aus der Adresse einer aktiven Schnittstelle. Zusätzlich kann ein Router eine statische Route tragen: Zielnetz, Präfix, nächster Hop. Der nächste Hop muss in Version 0.1.0 direkt an einer Router-Schnittstelle erreichbar sein. Eine Route, deren Hop selbst wieder geroutet werden müsste, wird nicht verwendet.

            Bei mehreren passenden Routen gewinnt das längste Präfix. Eine verbundene Route gewinnt gegen eine statische Route derselben Länge. Die Standardroute ist 0.0.0.0/0. Ohne passende Route verwirft der Router das Paket und der Ping nennt diese Lücke.

            NAT, PAT und Access-Listen sind in dieser Version nicht implementiert. Ein Feld dafür gibt es bewusst nicht.
            """,
            new[]
            {
                new Quizfrage("Welche Route gewinnt für 10.1.2.5: 10.1.0.0/16 oder 10.1.2.0/24?", new[] { "10.1.2.0/24", "10.1.0.0/16", "Beide gleichzeitig" }, 0, "Das längere Präfix ist der speziellere Eintrag."),
                new Quizfrage("Was ist 0.0.0.0/0?", new[] { "Die Standardroute", "Die Broadcast-Adresse eines /24", "Eine MAC-Adresse" }, 0, "Sie passt auf jedes Ziel, verliert aber gegen jedes längere Präfix.")
            })
    };

    public static bool AntwortRichtig(Quizfrage frage, int index) => index == frage.Richtig;
}
