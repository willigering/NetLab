namespace NetLab.Engine;

/// <summary>Reihenfolge der Aufgaben: Welche kommt nach einer bestandenen?</summary>
public static class Aufgabenfolge
{
    /// <summary>
    /// Die nächste noch offene Aufgabe nach <paramref name="aktuell"/>; am Ende der Liste geht es bei der ersten offenen von vorn weiter.
    /// Gibt es keine offene mehr, ist das Ergebnis leer.
    /// </summary>
    public static Szenario? NaechsteOffene(IReadOnlyList<Szenario> alle, string aktuell, Func<string, bool> geloest)
    {
        int i = 0;
        for (; i < alle.Count; i++)
            if (alle[i].Id == aktuell) break;
        for (int k = i + 1; k < alle.Count; k++)
            if (!geloest(alle[k].Id)) return alle[k];
        for (int k = 0; k < alle.Count && k < i; k++)
            if (!geloest(alle[k].Id)) return alle[k];
        return null;
    }
}
