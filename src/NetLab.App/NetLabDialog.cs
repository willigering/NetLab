using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NetLab;

internal static class NetLabDialog
{
    internal static MessageBoxResult Show(Window? owner, string message, string title,
        MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None)
    {
        var dialog = new Window
        {
            Title = title, Width = 480, SizeToContent = SizeToContent.Height,
            MaxHeight = SystemParameters.WorkArea.Height, ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.None, ShowInTaskbar = false,
            WindowStartupLocation = owner?.IsVisible == true ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen
        };
        if (owner?.IsVisible == true) dialog.Owner = owner;
        var panel = new StackPanel { Margin = new Thickness(22) };
        dialog.Content = new Border
        {
            Background = (Brush)Application.Current.FindResource("Karte"),
            BorderBrush = (Brush)Application.Current.FindResource("Linie"),
            BorderThickness = new Thickness(1), Child = panel
        };
        panel.Children.Add(new TextBlock
        {
            Text = buttons == MessageBoxButton.YesNo ? "Aktuelles Projekt ersetzen?" : title,
            Foreground = (Brush)Application.Current.FindResource("Akzent"),
            FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,0,0,12)
        });
        panel.Children.Add(new ScrollViewer { MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)Application.Current.FindResource("Text") } });
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,20,0,0) };
        panel.Children.Add(row);
        var result = buttons == MessageBoxButton.YesNo ? MessageBoxResult.No : MessageBoxResult.OK;
        void Add(string label, MessageBoxResult value, bool cancel, bool primary)
        {
            var button = new Button { Content = label, Style = (Style)Application.Current.FindResource("AktionsKnopf"), IsCancel = cancel, IsDefault = cancel || buttons == MessageBoxButton.OK };
            if (primary) { button.Background = (Brush)Application.Current.FindResource("Akzent"); button.Foreground = (Brush)Application.Current.FindResource("Bg"); }
            button.Click += (_, _) => { result = value; dialog.Close(); };
            row.Children.Add(button);
        }
        if (buttons == MessageBoxButton.YesNo)
        {
            Add("Abbrechen", MessageBoxResult.No, true, false);
            Add("Projekt ersetzen", MessageBoxResult.Yes, false, true);
        }
        else Add("OK", MessageBoxResult.OK, false, true);
        dialog.ShowDialog();
        return result;
    }
}
