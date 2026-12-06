namespace NetLab.Engine;

public sealed record SubnetzRechnung(
    string Adresse,
    int Praefix,
    string Maske,
    string Wildcard,
    string Netz,
    string? Broadcast,
    string ErsterHost,
    string LetzterHost,
    long Hosts,
    string Rechenweg);

public static class Subnetting
{
    public static SubnetzRechnung Berechnen(Ipv4 adresse, int praefix)
    {
        if (!Ipv4.IstGueltigesPraefix(praefix))
            throw new ArgumentOutOfRangeException(nameof(praefix));
        var netz = Ipv4.Netz(adresse, praefix);
        var broadcast = Ipv4.Broadcast(adresse, praefix);
        var erster = Ipv4.ErsterHost(adresse, praefix)!.Value;
        var letzter = Ipv4.LetzterHost(adresse, praefix)!.Value;
        var weg = new System.Text.StringBuilder();
        weg.AppendLine("Adresse " + adresse.Text + ", Präfix /" + praefix + ".");
        weg.AppendLine("Maske: die ersten " + praefix + " Bits sind 1, also " + Ipv4.MaskenText(praefix) + ".");
        weg.AppendLine("Wildcard: die umgekehrte Maske, " + Ipv4.WildcardText(praefix) + ".");
        weg.AppendLine("Netzadresse: Adresse UND Maske = " + netz.Text + ".");
        if (praefix == 32)
            weg.AppendLine("/32 ist genau eine Adresse. Es gibt keinen Hostbereich und keinen Broadcast.");
        else if (praefix == 31)
            weg.AppendLine("/31 stellt nach RFC 3021 zwei nutzbare Adressen bereit, ohne Netzwerk- und Broadcastadresse zu opfern.");
        else
        {
            weg.AppendLine("Broadcast: Netzadresse ODER invertierte Maske = " + broadcast!.Value.Text + ".");
            weg.AppendLine("Erster Host ist Netz + 1, letzter Host ist Broadcast − 1.");
            weg.AppendLine("Nutzbare Hosts: 2^(32−" + praefix + ") − 2 = " + Ipv4.Hostanzahl(praefix) + ".");
        }
        return new SubnetzRechnung(
            adresse.Text, praefix, Ipv4.MaskenText(praefix), Ipv4.WildcardText(praefix),
            netz.Text, broadcast?.Text, erster.Text, letzter.Text, Ipv4.Hostanzahl(praefix), weg.ToString().TrimEnd());
    }

    public static bool Vlsm(Ipv4 netz, int praefix, IReadOnlyList<long> hostBedarf, out IReadOnlyList<SubnetzRechnung> teile, out string fehler)
    {
        teile = Array.Empty<SubnetzRechnung>();
        fehler = "";
        if (!Ipv4.IstGueltigesPraefix(praefix) || praefix > 30)
        {
            fehler = "VLSM braucht in dieser Version ein Ausgangsnetz bis /30.";
            return false;
        }
        var basis = Ipv4.Netz(netz, praefix).Wert;
        var ende = basis + (uint)(1 << (32 - praefix));
        var cursor = basis;
        var ergebnis = new List<SubnetzRechnung>();
        foreach (var bedarf in hostBedarf.OrderByDescending(n => n))
        {
            if (bedarf < 1)
            {
                fehler = "Ein Teilnetz braucht mindestens einen Host.";
                return false;
            }
            var noetig = bedarf <= 2 ? 2 : NaechsteZweierpotenz(bedarf + 2);
            var blockPraefix = 32 - Log2(noetig);
            var block = (uint)(1 << (32 - blockPraefix));
            if (cursor + block > ende)
            {
                fehler = "Der Bedarf passt nicht mehr in " + new Ipv4(basis).Text + "/" + praefix + ".";
                return false;
            }
            ergebnis.Add(Berechnen(new Ipv4(cursor), blockPraefix));
            cursor += block;
        }
        teile = ergebnis;
        return true;
    }

    static uint NaechsteZweierpotenz(long wert)
    {
        uint p = 1;
        while (p < wert) p <<= 1;
        return p;
    }

    static int Log2(uint wert)
    {
        var n = 0;
        while (wert > 1) { wert >>= 1; n++; }
        return n;
    }
}
