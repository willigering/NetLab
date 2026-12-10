using System.Windows.Controls;
using GeringDigital.Chiquita;
using NetLab.Engine;

namespace NetLab;

/// <summary>Cheatcode „chiquita“ im Terminal: verbindet den Code-Chat mit Terminalausgabe und Netzplan.</summary>
public partial class MainWindow
{
    void ChiquitaEinrichten() => ChiquitaChat.Anbinden(TerminalKarte, ChiquitaLesen);

    ChiquitaKontext ChiquitaLesen()
    {
        string geraet = TerminalGeraet.SelectedItem is ComboBoxItem g ? g.Content?.ToString() : "keins";
        return new ChiquitaKontext("NetLab", "", TerminalAusgabe.Text,
            "Netzwerk-Simulator. Gewähltes Gerät: " + geraet + "\nProjekt (JSON):\n" + ProjektDatei.Speichern(projekt));
    }
}
