namespace NetLab.Engine;

/// <summary>IPv4-Adresse und Subnetzrechnung. /31 und /32 folgen RFC 3021.</summary>
public readonly record struct Ipv4 : IEquatable<Ipv4>
{
    public uint Wert { get; }

    public Ipv4(uint wert) => Wert = wert;

    public static bool Versuchen(string? text, out Ipv4 adresse)
    {
        adresse = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var teile = text.Trim().Split('.');
        if (teile.Length != 4) return false;
        uint wert = 0;
        foreach (var teil in teile)
        {
            if (teil.Length == 0 || teil.Length > 3 || !uint.TryParse(teil, out var oktett) || oktett > 255)
                return false;
            if (teil.Length > 1 && teil[0] == '0') return false;
            wert = (wert << 8) | oktett;
        }
        adresse = new Ipv4(wert);
        return true;
    }

    public static Ipv4 Parse(string text)
    {
        if (!Versuchen(text, out var adresse))
            throw new FormatException("Keine IPv4-Adresse: " + text);
        return adresse;
    }

    public string Text => $"{(Wert >> 24) & 255}.{(Wert >> 16) & 255}.{(Wert >> 8) & 255}.{Wert & 255}";

    public override string ToString() => Text;

    public static uint Maske(int praefix)
    {
        if (praefix < 0 || praefix > 32) throw new ArgumentOutOfRangeException(nameof(praefix));
        if (praefix == 0) return 0;
        return uint.MaxValue << (32 - praefix);
    }

    public static string MaskenText(int praefix) => new Ipv4(Maske(praefix)).Text;

    public static string WildcardText(int praefix) => new Ipv4(~Maske(praefix)).Text;

    public static Ipv4 Netz(Ipv4 adresse, int praefix) => new(adresse.Wert & Maske(praefix));

    public static bool IstGueltigesPraefix(int praefix) => praefix is >= 0 and <= 32;

    /// <summary>Broadcast gibt es bei /31 und /32 nicht.</summary>
    public static bool HatBroadcast(int praefix) => praefix <= 30;

    public static Ipv4? Broadcast(Ipv4 adresse, int praefix)
    {
        if (!HatBroadcast(praefix)) return null;
        return new Ipv4(Netz(adresse, praefix).Wert | ~Maske(praefix));
    }

    public static bool ImNetz(Ipv4 adresse, Ipv4 netzAdresse, int praefix)
        => Netz(adresse, praefix).Wert == Netz(netzAdresse, praefix).Wert;

    public static long Hostanzahl(int praefix) => praefix switch
    {
        32 => 1,
        31 => 2,
        _ => (1L << (32 - praefix)) - 2
    };

    public static Ipv4? ErsterHost(Ipv4 adresse, int praefix) => praefix switch
    {
        32 => adresse,
        31 => Netz(adresse, praefix),
        >= 0 and <= 30 => new Ipv4(Netz(adresse, praefix).Wert + 1),
        _ => null
    };

    public static Ipv4? LetzterHost(Ipv4 adresse, int praefix) => praefix switch
    {
        32 => adresse,
        31 => new Ipv4(Netz(adresse, praefix).Wert + 1),
        >= 0 and <= 30 => new Ipv4(Broadcast(adresse, praefix)!.Value.Wert - 1),
        _ => null
    };

    public static bool IstPrivat(Ipv4 adresse)
    {
        var a = (adresse.Wert >> 24) & 255;
        var b = (adresse.Wert >> 16) & 255;
        if (a == 10) return true;
        if (a == 172 && b is >= 16 and <= 31) return true;
        if (a == 192 && b == 168) return true;
        return false;
    }

    public static bool IstApipa(Ipv4 adresse)
    {
        var a = (adresse.Wert >> 24) & 255;
        var b = (adresse.Wert >> 16) & 255;
        return a == 169 && b == 254;
    }
}
