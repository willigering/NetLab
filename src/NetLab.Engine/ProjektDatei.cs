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
            Schnittstellen = g.Schnittstellen.Select(s => new PortDokument
            {
                Name = s.Name,
                Mac = s.Mac,
                Aktiv = s.Aktiv,
                Modus = s.Modus,
                Ipv4 = s.Ipv4,
                Praefix = s.Praefix,
                Gateway = s.Gateway
            }).ToList(),
            Routen = g.Routen.Select(r => new Route { Netz = r.Netz, Praefix = r.Praefix, NaechsterHop = r.NaechsterHop }).ToList()
        }).ToList(),
        Kabel = projekt.Kabel.Select(k => new KabelDokument
        {
            Id = k.Id,
            GeraetA = k.GeraetA,
            PortA = k.PortA,
            GeraetB = k.GeraetB,
            PortB = k.PortB,
            Zustand = k.Zustand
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
            Schnittstellen = g.Schnittstellen.Select(s => new Schnittstelle
            {
                Name = s.Name,
                Mac = s.Mac,
                Aktiv = s.Aktiv,
                Modus = s.Modus,
                Ipv4 = s.Ipv4,
                Praefix = s.Praefix,
                Gateway = s.Gateway
            }).ToList(),
            Routen = g.Routen.Select(r => new Route { Netz = r.Netz, Praefix = r.Praefix, NaechsterHop = r.NaechsterHop }).ToList()
        }).ToList(),
        Kabel = Kabel.Select(k => new Kabel
        {
            Id = k.Id,
            GeraetA = k.GeraetA,
            PortA = k.PortA,
            GeraetB = k.GeraetB,
            PortB = k.PortB,
            Zustand = k.Zustand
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
}

sealed class KabelDokument
{
    public string Id { get; set; } = "";
    public string GeraetA { get; set; } = "";
    public string PortA { get; set; } = "";
    public string GeraetB { get; set; } = "";
    public string PortB { get; set; } = "";
    public KabelZustand Zustand { get; set; }
}
