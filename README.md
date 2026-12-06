# NetLab

Interaktive Netzwerkwerkstatt von Gering Digital.

**Entwickler:** Willi Gering  
**Version:** 0.1.0  
**Plattform:** Windows 11, .NET 10, WPF

NetLab simuliert Netzwerke nur im Programm. Es öffnet keine Sockets und verändert kein physisches Netz.

## Diese Version

0.1.0 ist die erste lauffähige Fassung, keine vollständige Lernplattform.

Enthalten:

- Arbeitsfläche mit PC, Server, Switch und Router
- Ethernet von Anschluss zu Anschluss
- IPv4 inklusive /31 und /32
- ARP, ICMP-Ping, tracert über TTL
- Statische Routen, längstes Präfix, Rückweg
- Terminal gegen den simulierten Zustand
- Speichern und Öffnen als `.netlab`
- Acht Lektionen mit Quiz, drei Fehlersuchen, Subnetting und VLSM
- Nachschlagewerk und Erfolge aus echten Ereignissen

Nicht enthalten und deshalb nicht als Funktion angeboten: VLAN, DHCP-Server, DNS, TCP, UDP, NAT, Firewall, IPv6, WLAN, Spanning Tree, OSI-Animation, Prüfungssimulation, KI-Hilfe, Installer und Produktseite.

## Bauen

```powershell
dotnet test tests\NetLab.Tests\NetLab.Tests.csproj -c Release
dotnet build src\NetLab.App\NetLab.App.csproj -c Release
```

Lernstand und automatische Sicherung liegen unter `%AppData%\NetLab`. Eine Deinstallation darf diesen Ordner nicht löschen.

## Protokolle in 0.1.0

Ethernet-Rahmen, MAC-Adressen, ARP, IPv4, ICMP Echo und ICMP Time Exceeded, verbundene und statische Routen.

Didaktische Vereinfachungen: eine Simulationsmillisekunde je Kabel, kein rekursives Routing, keine echte Zeit, Schleifen werden an der Rahmenkennung gestoppt statt mit Spanning Tree. Ein leerer Switch-Port beim Fluten ist kein Paketverlust.
