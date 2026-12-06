using System.Text.Json;
using System.Text.Json.Serialization;

namespace NetLab.Engine;

public static class ProjektDatei
{
    public const int Format = 1;

    static readonly JsonSerializerOptions Optionen = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static string Speichern(Projekt projekt)
        => JsonSerializer.Serialize(Dokument.Aus(projekt), Optionen);

    public static Projekt Laden(string json)
    {
        var dokument = JsonSerializer.Deserialize<Dokument>(json, Optionen)
            ?? throw new FormatException("Die Projektdatei ist leer.");
        if (dokument.Format != Format)
            throw new FormatException("Unbekanntes NetLab-Format " + dokument.Format + ".");
        var projekt = dokument.ZuProjekt();
        projekt.UebernimmZaehler();
        return projekt;
    }
}

sealed class Dokument
{
    public int Format { get; set; } = ProjektDatei.Format;
    public string Name { get; set; } = "";
    public List<GeraetDokument> Geraete { get; set; } = new();
    public List<KabelDokument> Kabel { get; set; } = new();

    public static Dokument Aus(Projekt projekt) => new()
    {
        Name = projekt.Name,
        Geraete = projekt.Geraete.Select(g => new GeraetDokument
        {
            Id = g.Id,
            Art = g.Art,
            Name = g.Name,
            X = g.X,
            Y = g.Y,
            Schnittstellen = g.Schnittstellen.Select(PortDokument.Aus).ToList(),
            Routen = g.Routen.Select(r => new Route { Netz = r.Netz, Praefix = r.Praefix, NaechsterHop = r.NaechsterHop }).ToList(),
            Dhcp = g.Dhcp,
            DnsEintraege = g.DnsEintraege.Select(e => new DnsEintrag { Name = e.Name, Adresse = e.Adresse }).ToList(),
            Filter = g.Filter.Select(f => new FilterRegel
            {
                Aktion = f.Aktion, Transport = f.Transport, QuellNetz = f.QuellNetz, QuellPraefix = f.QuellPraefix,
                ZielNetz = f.ZielNetz, ZielPraefix = f.ZielPraefix, QuellPort = f.QuellPort, ZielPort = f.ZielPort
            }).ToList(),
            NatAktiv = g.NatAktiv,
            NatAussen = g.NatAussen,
            Http = g.Http,
            Https = g.Https,
            Ftp = g.Ftp
        }).ToList(),
        Kabel = projekt.Kabel.Select(k => new KabelDokument
        {
            Id = k.Id,
            GeraetA = k.GeraetA,
            PortA = k.PortA,
            GeraetB = k.GeraetB,
            PortB = k.PortB,
            Zustand = k.Zustand,
            Art = k.Art
        }).ToList()
    };

    public Projekt ZuProjekt() => new()
    {
        Name = Name,
        Geraete = Geraete.Select(g => new Geraet
        {
            Id = g.Id,
            Art = g.Art,
            Name = g.Name,
            X = g.X,
            Y = g.Y,
            Schnittstellen = g.Schnittstellen.Select(s => s.ZuPort()).ToList(),
            Routen = g.Routen.Select(r => new Route { Netz = r.Netz, Praefix = r.Praefix, NaechsterHop = r.NaechsterHop }).ToList(),
            Dhcp = g.Dhcp,
            DnsEintraege = g.DnsEintraege,
            Filter = g.Filter,
            NatAktiv = g.NatAktiv,
            NatAussen = g.NatAussen,
            Http = g.Http,
            Https = g.Https,
            Ftp = g.Ftp
        }).ToList(),
        Kabel = Kabel.Select(k => new Kabel
        {
            Id = k.Id,
            GeraetA = k.GeraetA,
            PortA = k.PortA,
            GeraetB = k.GeraetB,
            PortB = k.PortB,
            Zustand = k.Zustand,
            Art = k.Art
        }).ToList()
    };
}

sealed class GeraetDokument
{
    public string Id { get; set; } = "";
    public GeraeteArt Art { get; set; }
    public string Name { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public List<PortDokument> Schnittstellen { get; set; } = new();
    public List<Route> Routen { get; set; } = new();
    public DhcpPool? Dhcp { get; set; }
    public List<DnsEintrag> DnsEintraege { get; set; } = new();
    public List<FilterRegel> Filter { get; set; } = new();
    public bool NatAktiv { get; set; }
    public string NatAussen { get; set; } = "";
    public bool Http { get; set; }
    public bool Https { get; set; }
    public bool Ftp { get; set; }
}

sealed class PortDokument
{
    public string Name { get; set; } = "";
    public string Mac { get; set; } = "";
    public bool Aktiv { get; set; }
    public AdressModus Modus { get; set; }
    public string Ipv4 { get; set; } = "";
    public int Praefix { get; set; }
    public string Gateway { get; set; } = "";
    public PortModus VlanModus { get; set; } = PortModus.Access;
    public int Vlan { get; set; } = 1;
    public int NativeVlan { get; set; } = 1;
    public string ErlaubteVlans { get; set; } = "";
    public string Ipv6 { get; set; } = "";
    public int Ipv6Praefix { get; set; } = 64;
    public string Gateway6 { get; set; } = "";
    public string Dns { get; set; } = "";

    public static PortDokument Aus(Schnittstelle s) => new()
    {
        Name = s.Name,
        Mac = s.Mac,
        Aktiv = s.Aktiv,
        Modus = s.Modus,
        Ipv4 = s.Ipv4,
        Praefix = s.Praefix,
        Gateway = s.Gateway,
        VlanModus = s.VlanModus,
        Vlan = s.Vlan == 0 ? 1 : s.Vlan,
        NativeVlan = s.NativeVlan == 0 ? 1 : s.NativeVlan,
        ErlaubteVlans = s.ErlaubteVlans,
        Ipv6 = s.Ipv6,
        Ipv6Praefix = s.Ipv6Praefix,
        Gateway6 = s.Gateway6,
        Dns = s.Dns
    };

    public Schnittstelle ZuPort() => new()
    {
        Name = Name,
        Mac = Mac,
        Aktiv = Aktiv,
        Modus = Modus,
        Ipv4 = Ipv4,
        Praefix = Praefix,
        Gateway = Gateway,
        VlanModus = VlanModus,
        Vlan = Vlan == 0 ? 1 : Vlan,
        NativeVlan = NativeVlan == 0 ? 1 : NativeVlan,
        ErlaubteVlans = ErlaubteVlans,
        Ipv6 = Ipv6,
        Ipv6Praefix = Ipv6Praefix == 0 ? 64 : Ipv6Praefix,
        Gateway6 = Gateway6,
        Dns = Dns
    };
}

sealed class KabelDokument
{
    public string Id { get; set; } = "";
    public string GeraetA { get; set; } = "";
    public string PortA { get; set; } = "";
    public string GeraetB { get; set; } = "";
    public string PortB { get; set; } = "";
    public KabelZustand Zustand { get; set; }
    public KabelArt Art { get; set; }
}
