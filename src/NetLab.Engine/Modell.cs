namespace NetLab.Engine;

public enum GeraeteArt
{
    Pc,
    Server,
    Switch,
    Router
}

public enum KabelZustand
{
    Aktiv,
    Unterbrochen,
    Initialisiert,
    Deaktiviert
}

public enum AdressModus
{
    Statisch,
    Dhcp
}

public sealed class Schnittstelle
{
    public string Name { get; set; } = "";
    public string Mac { get; set; } = "";
    public bool Aktiv { get; set; } = true;
    public AdressModus Modus { get; set; } = AdressModus.Statisch;
    public string Ipv4 { get; set; } = "";
    public int Praefix { get; set; } = 24;
    public string Gateway { get; set; } = "";

    public bool HatIpv4 => NetLab.Engine.Ipv4.Versuchen(Ipv4, out _);

    public bool IstEndgeraet => true;
}

public sealed class Route
{
    public string Netz { get; set; } = "";
    public int Praefix { get; set; }
    public string NaechsterHop { get; set; } = "";
}

public sealed class Geraet
{
    public string Id { get; set; } = "";
    public GeraeteArt Art { get; set; }
    public string Name { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public List<Schnittstelle> Schnittstellen { get; set; } = new();
    public List<Route> Routen { get; set; } = new();

    public bool IstEndgeraet => Art is GeraeteArt.Pc or GeraeteArt.Server;
    public bool IstSwitch => Art == GeraeteArt.Switch;
    public bool IstRouter => Art == GeraeteArt.Router;

    public Schnittstelle? Port(string name)
        => Schnittstellen.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}

public sealed class Kabel
{
    public string Id { get; set; } = "";
    public string GeraetA { get; set; } = "";
    public string PortA { get; set; } = "";
    public string GeraetB { get; set; } = "";
    public string PortB { get; set; } = "";
    public KabelZustand Zustand { get; set; } = KabelZustand.Aktiv;

    public bool Verbindet(string geraet, string port)
        => (GeraetA == geraet && PortA.Equals(port, StringComparison.OrdinalIgnoreCase))
        || (GeraetB == geraet && PortB.Equals(port, StringComparison.OrdinalIgnoreCase));

    public (string Geraet, string Port) AndereSeite(string geraet)
        => GeraetA == geraet ? (GeraetB, PortB) : (GeraetA, PortA);
}

public sealed class Projekt
{
    public string Name { get; set; } = "Neues Netzwerk";
    public List<Geraet> Geraete { get; set; } = new();
    public List<Kabel> Kabel { get; set; } = new();
    int naechste;

    public Geraet? Finde(string id) => Geraete.FirstOrDefault(g => g.Id == id);

    public Geraet Hinzufuegen(GeraeteArt art, double x, double y)
    {
        naechste++;
        var id = art switch
        {
            GeraeteArt.Pc => "pc" + naechste,
            GeraeteArt.Server => "srv" + naechste,
            GeraeteArt.Switch => "sw" + naechste,
            _ => "r" + naechste
        };
        var name = art switch
        {
            GeraeteArt.Pc => "PC-" + naechste.ToString("00"),
            GeraeteArt.Server => "SRV-" + naechste.ToString("00"),
            GeraeteArt.Switch => "Switch-" + naechste.ToString("00"),
            _ => "Router-" + naechste.ToString("00")
        };
        var geraet = new Geraet { Id = id, Art = art, Name = name, X = x, Y = y };
        if (art == GeraeteArt.Switch)
        {
            for (var i = 1; i <= 8; i++)
                geraet.Schnittstellen.Add(Neu(id, i, "Fa0/" + i, false));
        }
        else if (art == GeraeteArt.Router)
        {
            for (var i = 0; i < 3; i++)
                geraet.Schnittstellen.Add(Neu(id, i + 1, "Gi0/" + i, false));
        }
        else
        {
            geraet.Schnittstellen.Add(Neu(id, 1, "Ethernet0", true));
        }
        Geraete.Add(geraet);
        return geraet;
    }

    public void UebernimmZaehler()
    {
        foreach (var g in Geraete)
        {
            var ziffern = new string(g.Id.Where(char.IsDigit).ToArray());
            if (int.TryParse(ziffern, out var n) && n > naechste) naechste = n;
        }
    }

    static Schnittstelle Neu(string geraetId, int index, string name, bool mitGatewayFeld)
    {
        _ = mitGatewayFeld;
        return new Schnittstelle
        {
            Name = name,
            Mac = MacFuer(geraetId, index),
            Aktiv = true,
            Praefix = 24
        };
    }

    public static string MacFuer(string geraetId, int index)
    {
        var hash = 17;
        foreach (var c in geraetId) hash = hash * 31 + c;
        hash = (hash * 31 + index) & 0x7FFFFF;
        return string.Format("02-{0:X2}-{1:X2}-{2:X2}-{3:X2}-{4:X2}",
            (hash >> 16) & 255, (hash >> 8) & 255, hash & 255, index & 255, (geraetId.Length * 13 + index) & 255);
    }

    public string? Verbinden(string geraetA, string portA, string geraetB, string portB)
    {
        var a = Finde(geraetA);
        var b = Finde(geraetB);
        if (a == null || b == null) return "Ein Gerät der Verbindung fehlt.";
        if (a.Port(portA) == null || b.Port(portB) == null) return "Ein Anschluss existiert nicht.";
        if (geraetA == geraetB && portA.Equals(portB, StringComparison.OrdinalIgnoreCase))
            return "Ein Anschluss kann nicht mit sich selbst verbunden werden.";
        if (BelegterPort(geraetA, portA) != null) return a.Name + " " + portA + " ist bereits belegt.";
        if (BelegterPort(geraetB, portB) != null) return b.Name + " " + portB + " ist bereits belegt.";
        Kabel.Add(new Kabel
        {
            Id = "k" + (Kabel.Count + 1),
            GeraetA = geraetA,
            PortA = portA,
            GeraetB = geraetB,
            PortB = portB,
            Zustand = KabelZustand.Aktiv
        });
        return null;
    }

    public Kabel? BelegterPort(string geraet, string port)
        => Kabel.FirstOrDefault(k => k.Verbindet(geraet, port));

    public void Entfernen(string geraetId)
    {
        Geraete.RemoveAll(g => g.Id == geraetId);
        Kabel.RemoveAll(k => k.GeraetA == geraetId || k.GeraetB == geraetId);
    }

    public Geraet Klonen(Geraet quelle)
    {
        var neu = Hinzufuegen(quelle.Art, quelle.X + 28, quelle.Y + 28);
        neu.Name = quelle.Name + "-Kopie";
        for (var i = 0; i < neu.Schnittstellen.Count && i < quelle.Schnittstellen.Count; i++)
        {
            var ziel = neu.Schnittstellen[i];
            var von = quelle.Schnittstellen[i];
            ziel.Aktiv = von.Aktiv;
            ziel.Modus = von.Modus;
            ziel.Ipv4 = von.Ipv4;
            ziel.Praefix = von.Praefix;
            ziel.Gateway = von.Gateway;
        }
        neu.Routen = quelle.Routen.Select(r => new Route { Netz = r.Netz, Praefix = r.Praefix, NaechsterHop = r.NaechsterHop }).ToList();
        return neu;
    }
}

/// <summary>Flüchtig: ARP-Cache und MAC-Tabellen. Steht nicht in der Projektdatei.</summary>
public sealed class Laufzustand
{
    public Dictionary<string, Dictionary<string, string>> Arp { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, Dictionary<string, string>> MacTabellen { get; } = new(StringComparer.Ordinal);

    public void Leeren()
    {
        Arp.Clear();
        MacTabellen.Clear();
    }
}
