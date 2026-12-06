namespace NetLab.Engine;

/// <summary>
/// Statische IPv6-Adressen. SLAAC und DHCPv6 sind nicht enthalten.
/// Die Schreibweise erlaubt eine einzelne ::-Kürzung und acht Hextets.
/// </summary>
public readonly record struct Ipv6
{
    public UInt128 Wert { get; }
    public string Text { get; }

    Ipv6(UInt128 wert, string text)
    {
        Wert = wert;
        Text = text;
    }

    public static bool Versuchen(string? text, out Ipv6 adresse)
    {
        adresse = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var roh = text.Trim().ToLowerInvariant();
        if (roh.Contains('%') || roh.Contains('.')) return false;
        var teile = roh.Split("::", StringSplitOptions.None);
        if (teile.Length > 2) return false;
        ushort[] links;
        ushort[] rechts;
        try
        {
            links = Hextets(teile[0]);
            rechts = teile.Length == 2 ? Hextets(teile[1]) : Array.Empty<ushort>();
        }
        catch (FormatException)
        {
            return false;
        }
        ushort[] alle;
        if (teile.Length == 1)
        {
            if (links.Length != 8) return false;
            alle = links;
        }
        else
        {
            var luecke = 8 - links.Length - rechts.Length;
            if (luecke < 1) return false;
            alle = new ushort[8];
            Array.Copy(links, 0, alle, 0, links.Length);
            Array.Copy(rechts, 0, alle, links.Length + luecke, rechts.Length);
        }
        UInt128 wert = 0;
        foreach (var teil in alle) wert = (wert << 16) | teil;
        adresse = new Ipv6(wert, Kanonisch(alle));
        return true;
    }

    public static Ipv6 Parse(string text)
        => Versuchen(text, out var adresse) ? adresse : throw new FormatException("Keine IPv6-Adresse.");

    public static bool ImNetz(Ipv6 adresse, Ipv6 netz, int praefix)
    {
        if (praefix < 0 || praefix > 128) return false;
        if (praefix == 0) return true;
        if (praefix == 128) return adresse.Wert == netz.Wert;
        var shift = 128 - praefix;
        return (adresse.Wert >> shift) == (netz.Wert >> shift);
    }

    static ushort[] Hextets(string text)
    {
        if (text.Length == 0) return Array.Empty<ushort>();
        var teile = text.Split(':');
        var ergebnis = new ushort[teile.Length];
        for (var i = 0; i < teile.Length; i++)
        {
            if (teile[i].Length is < 1 or > 4) throw new FormatException();
            if (!ushort.TryParse(teile[i], System.Globalization.NumberStyles.HexNumber, null, out ergebnis[i]))
                throw new FormatException();
        }
        return ergebnis;
    }

    static string Kanonisch(ushort[] alle)
        => string.Join(":", alle.Select(teil => teil.ToString("x")));
}
