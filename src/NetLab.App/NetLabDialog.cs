using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NetLab;

internal static class NetLabDialog
{
    internal static MessageBoxResult Show(Window? owner, string message, string title,
        MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None,
        string? ja = null, string? nein = null)
    {
        Brush Pinsel(string key, Color ersatz) =>
            Application.Current?.TryFindResource(key) as Brush ?? new SolidColorBrush(ersatz);

        var dialog = new Window
        {
            Title = title,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            MaxHeight = SystemParameters.WorkArea.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            Background = Pinsel("Karte", Color.FromRgb(0x12, 0x19, 0x22)),
            Foreground = Pinsel("Text", Color.FromRgb(0xE6, 0xEE, 0xF4)),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            WindowStartupLocation = owner?.IsVisible == true ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen
        };
        if (owner?.IsVisible == true) dialog.Owner = owner;

        var akzent = image switch
        {
            MessageBoxImage.Error or MessageBoxImage.Stop or MessageBoxImage.Hand => Pinsel("Fehler", Color.FromRgb(0xEF, 0x44, 0x44)),
            MessageBoxImage.Warning or MessageBoxImage.Exclamation => Pinsel("Warn", Color.FromRgb(0xE8, 0xA8, 0x5E)),
            _ => Pinsel("Akzent", Color.FromRgb(0x00, 0xD9, 0xDF))
        };
        var zeichen = image switch
        {
            MessageBoxImage.Error or MessageBoxImage.Stop or MessageBoxImage.Hand => "!",
            MessageBoxImage.Warning or MessageBoxImage.Exclamation => "!",
            MessageBoxImage.Question => "?",
            _ => "i"
        };

        var kopf = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        kopf.Children.Add(new Border
        {
            Width = 22,
            Height = 22,
            Margin = new Thickness(0, 0, 10, 0),
            Background = Pinsel("Flaeche", Color.FromRgb(0x10, 0x18, 0x20)),
            BorderBrush = akzent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Child = new TextBlock
            {
                Text = zeichen,
                Foreground = akzent,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        });
        kopf.Children.Add(new TextBlock
        {
            Text = title,
            Foreground = akzent,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        });

        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(kopf);
        panel.Children.Add(new ScrollViewer
        {
            MaxHeight = 280,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new TextBlock
            {
                Text = message,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Pinsel("Text", Color.FromRgb(0xE6, 0xEE, 0xF4))
            }
        });

        var zeile = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0)
        };
        panel.Children.Add(zeile);
        dialog.Content = new Border
        {
            Background = Pinsel("Karte", Color.FromRgb(0x12, 0x19, 0x22)),
            BorderBrush = Pinsel("Linie", Color.FromRgb(0x2A, 0x3A, 0x4A)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Child = panel
        };

        var result = buttons == MessageBoxButton.YesNo ? MessageBoxResult.No : MessageBoxResult.OK;
        void Knopf(string label, MessageBoxResult value, bool cancel, bool primary)
        {
            var button = new Button
            {
                Content = label,
                MinWidth = 88,
                IsCancel = cancel,
                IsDefault = primary,
                Margin = new Thickness(8, 0, 0, 0),
                Style = Application.Current?.TryFindResource(primary ? "PrimaerKnopf" : "AktionsKnopf") as Style
            };
            button.Click += (_, _) => { result = value; dialog.Close(); };
            zeile.Children.Add(button);
        }

        if (buttons == MessageBoxButton.YesNo)
        {
            Knopf(nein ?? "Nein", MessageBoxResult.No, true, false);
            Knopf(ja ?? "Ja", MessageBoxResult.Yes, false, true);
        }
        else Knopf("OK", MessageBoxResult.OK, true, true);

        dialog.ShowDialog();
        return result;
    }
}
