namespace NetLab;

public sealed record WissenEintrag(string Begriff, string Text, string? LektionId);

public static class WissenDaten
{
    public static readonly WissenEintrag[] Alle =
    [
        new("LAN", "Local Area Network: das Netz an einem Standort. Kabel und WLAN gehören dazu, solange sie denselben Standort verbinden.", "l1"),
        new("WAN", "Wide Area Network: eine Verbindung über den Standort hinaus, zum Beispiel zwischen zwei Firmenstandorten.", "l1"),
        new("WLAN", "Ein lokales Netz ohne Kabel bis zum Access Point. In NetLab verbindet jeder WLAN-Port genau ein Gerät. Verschlüsselung und das Funkfeld werden nicht simuliert.", "l1"),
        new("Client", "Ein Gerät, das eine Leistung anfordert. Im Ping ist der startende Rechner der Client dieser Anfrage.", "l1"),
        new("Server", "Ein Gerät, das eine Leistung erbringt. HTTP, HTTPS und FTP hören nur den Handshake ab, wenn der Schalter an ist. DNS und DHCP nutzen die eingetragenen Tabellen.", "l2"),
        new("Switch", "Leitet Ethernet-Rahmen anhand der MAC-Adresse weiter. Unbekannte Ziele und Broadcasts flutet er an die anderen aktiven Ports. Spanning Tree ist nicht simuliert.", "l2"),
        new("Router", "Verbindet IP-Netze. Er entfernt den eingehenden Ethernet-Rahmen, wählt eine Route und kapselt das Paket für die ausgehende Schnittstelle neu.", "l2"),
        new("OSI-Modell", "Sieben Schichten: Anwendung, Darstellung, Sitzung, Transport, Vermittlung, Sicherung, Bitübertragung. Die Paketverfolgung markiert die Schichten des gewählten Schritts. Eine Bit-Animation gibt es nicht.", "l3"),
        new("TCP/IP-Modell", "Vier Schichten in der Praxis: Netzzugang, Internet, Transport, Anwendung. ICMP und IP liegen in der Internetschicht.", "l14"),
        new("IPv4", "Adresse aus 32 Bits, geschrieben als vier Zahlen von 0 bis 255. NetLab akzeptiert keine führenden Nullen.", "l4"),
        new("Subnetzmaske", "Markiert den Netzanteil. /24 entspricht 255.255.255.0. Die Maske muss aus geschlossenen Eins-Bits bestehen.", "l4"),
        new("CIDR", "Schreibweise der Präfixlänge, zum Beispiel 192.168.10.0/24. Sie ersetzt die ausgeschriebene Maske.", "l4"),
        new("Netzadresse", "Adresse UND Maske. In 192.168.10.10/24 ist die Netzadresse 192.168.10.0.", "l5"),
        new("Broadcast", "Bei Masken bis /30: Netzadresse ODER invertierte Maske. 192.168.10.255 ist der Broadcast von 192.168.10.0/24 und kein Ping-Ziel.", "l5"),
        new("/31", "Nach RFC 3021 zwei nutzbare Adressen ohne reservierte Netz- und Broadcastadresse. Typisch für eine Punkt-zu-Punkt-Verbindung.", "l5"),
        new("/32", "Genau eine Adresse. Es gibt keinen weiteren Host und keinen Broadcast.", "l5"),
        new("Private Adresse", "RFC 1918: 10.0.0.0/8, 172.16.0.0/12 und 192.168.0.0/16.", "l4"),
        new("APIPA", "169.254.0.0/16. Eine automatisch gewählte Adresse, wenn kein DHCP-Angebot kommt. NetLab vergibt APIPA nicht von selbst.", "l4"),
        new("MAC-Adresse", "Adresse der Ethernet-Schnittstelle. NetLab vergibt lokal verwaltete Adressen, die mit 02 beginnen.", "l13"),
        new("ARP", "Address Resolution Protocol. Die Anfrage geht an FF-FF-FF-FF-FF-FF. Die Antwort trägt die MAC zur gesuchten IPv4. Zwei Antworten sind ein Adresskonflikt.", "l6"),
        new("Standardgateway", "Der nächste Hop für Ziele außerhalb des eigenen Netzes. Er muss im eigenen Netz liegen.", "l17"),
        new("Route", "Eintrag aus Zielnetz, Präfix und nächstem Hop. Das längste passende Präfix gewinnt. Eine verbundene Route gewinnt gegen eine statische Route derselben Länge.", "l8"),
        new("Standardroute", "0.0.0.0/0. Sie passt auf jedes Ziel und verliert gegen jedes längere Präfix.", "l8"),
        new("TTL", "Time to live. Beginnt in NetLab bei 64 und sinkt an jedem Router um 1. Bei Ablauf entsteht ICMP Time Exceeded.", "l7"),
        new("ICMP", "Internet Control Message Protocol. Ping nutzt Echo Request und Echo Reply. tracert nutzt Time Exceeded. Das ist kein TCP.", "l7"),
        new("Ethernet-Rahmen", "Hülle auf der Leitung: Quell-MAC, Ziel-MAC und das darin liegende Paket. Ein Switch bewertet diese Hülle.", "l2"),
        new("DHCP", "Vergibt IPv4-Adressen per Discover, Offer, Request und Ack. Ohne Server im passenden VLAN bleibt die Schnittstelle leer. APIPA und Relay sind nicht simuliert.", "l10"),
        new("DNS", "Löst Namen über UDP-Port 53 auf. nslookup liefert nur eine Adresse, die der Server eingetragen hat.", "l11"),
        new("TCP", "Der Drei-Wege-Handshake läuft auf Ports, die das Ziel abhört. netstat zeigt diese Sitzungen. Nutzdaten, TLS und FTP-Dateien fehlen.", "l18"),
        new("UDP", "Ein einzelnes Datagramm. Eine Antwort entsteht nur, wenn an diesem Port ein Dienst konfiguriert ist.", "l18"),
        new("VLAN", "Access-Ports tragen ein VLAN, Trunks mehrere. Die Voreinstellung ist VLAN 1, damit ältere Projekte verbunden bleiben.", "l9"),
        new("NAT", "Schreibt die private Quelladresse auf die äußere Schnittstelle um und übersetzt die Antwort zurück, bevor der Router sie als eigenes Paket ansieht.", "l12"),
        new("Firewall", "Die erste passende Regel gewinnt. Ohne Erlauben-Regel wird verworfen. Eine erlaubte Anfrage darf die Antwort zurück.", "l12"),
        new("IPv6", "128-Bit-Adressen, statisch. Nachbarermittlung ist als Link-Broadcast vereinfacht. SLAAC und DHCPv6 sind nicht simuliert.", "l15")
    ];
}
