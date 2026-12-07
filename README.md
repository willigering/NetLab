# NetLab

Interaktive Netzwerkwerkstatt von Gering Digital.

**Entwickler:** Willi Gering  
**Version:** 0.3.0  
**Plattform:** Windows 11, .NET 10, WPF

NetLab simuliert Netzwerke nur im Programm. Es öffnet keine Sockets und verändert kein physisches Netz.

## Diese Version

Enthalten und in der Engine geprüft:

- Arbeitsfläche mit PC, Server, Switch, Router, Firewall und Access Point
- Ethernet, Glasfaser und WAN (letztere leiten wie Ethernet), WLAN als Leitung zu einem Access-Point-Port
- VLAN: Access und Trunk, Voreinstellung VLAN 1
- IPv4 inklusive /31 und /32, IPv6 statisch mit Nachbarermittlung
- ARP, ICMP-Ping, tracert über TTL
- DHCP (Discover, Offer, Request, Ack) nur bei einem Server im selben VLAN
- DNS nur mit einem eingetragenen Namen
- TCP-Handshake auf HTTP 80, HTTPS 443, FTP 21 und DNS 53, UDP als einzelnes Datagramm
- NAT auf der markierten äußeren Schnittstelle, Firewall mit erster passender Regel
- Terminal gegen den simulierten Zustand
- Speichern und Öffnen als `.netlab`, Format 1
- Zwanzig Lektionen, zehn Fehlersuchen, Übungsprüfung, Subnetting und VLSM
- OSI-Markierung am gewählten Paketschritt, lokaler Hinweis in fünf Stufen
- Installer pro Benutzer unter `installer\NetLab.nsi`
- Updateprüfung gegen das GitHub-Release. Der Installer startet erst nach Bestätigung und nur mit passender SHA-256-Prüfsumme

Nicht simuliert und deshalb nicht als Funktion behauptet: Spanning Tree, SLAAC, DHCPv6, DHCP-Relay, TLS-Inhalt, FTP-Dateien, Funkverschlüsselung, rekursives Routing.

Die Oberfläche verwendet kleine Ecken, klare Flächen und Türkis als Akzent. Ein abstraktes Netz liegt im Titel, in der Gerätebibliothek und auf den Lernseiten. Es lässt sich in den Einstellungen abschalten. Die Arbeitsfläche bleibt ohne dieses Netz.

Veröffentlichte Dateien von Version 0.3.0: `NetLab-Setup.exe` und `NetLab-Windows.zip` unter https://github.com/willigering/NetLab/releases/latest . Die Produktseite ist https://geringdigital.de/netlab/ . Auf der Startseite von geringdigital.de gibt es keine eigene NetLab-Kachel.

## Bauen

```powershell
dotnet test tests\NetLab.Tests\NetLab.Tests.csproj -c Release
dotnet build src\NetLab.App\NetLab.App.csproj -c Release
```

Lernstand und automatische Sicherung liegen unter `%AppData%\NetLab`. Eine Deinstallation darf diesen Ordner nicht löschen.

## Vereinfachungen

Eine Simulationsmillisekunde je Kabel. Der nächste Hop muss direkt erreichbar sein. Schleifen stoppt die Rahmenkennung, nicht Spanning Tree. Ein leerer Switch-Port beim Fluten ist kein Paketverlust. ND ist ein Broadcast auf dem Link, kein Solicited-Node-Multicast. Die Firewall merkt sich eine erlaubte Anfrage für die Antwort. Glasfaser und WAN haben keine eigene Dämpfung.
