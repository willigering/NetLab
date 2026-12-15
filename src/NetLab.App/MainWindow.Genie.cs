using System.Windows;
using System.Windows.Controls;
using NetLab.Engine;

namespace NetLab;

public partial class MainWindow
{
    /// <summary>Serie richtiger Auswertungen in Folge (pro Sitzung): Quiz, Subnetting, VLSM und Aufgaben.</summary>
    internal static readonly GenieSerie genie = new();

    /// <summary>Hervorgehobene Zeile in der Auswertung, wenn die Serie "Du bist ein Genie!" auslöst.</summary>
    Border GenieKasten() => new()
    {
        Tag = "genie",
        Background = (System.Windows.Media.Brush)FindResource("Flaeche"),
        BorderBrush = (System.Windows.Media.Brush)FindResource("Gold"),
        BorderThickness = new Thickness(3, 0, 0, 0),
        CornerRadius = new CornerRadius(2),
        Padding = new Thickness(12, 6, 12, 7),
        Margin = new Thickness(0, 6, 0, 6),
        HorizontalAlignment = HorizontalAlignment.Left,
        Child = new TextBlock
        {
            Text = "✨ " + GenieSerie.Spruch + " ✨",
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            Foreground = (System.Windows.Media.Brush)FindResource("Gold"),
            TextWrapping = TextWrapping.Wrap,
        },
    };
}
