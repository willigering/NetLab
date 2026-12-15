using System.IO;
using System.Windows;

namespace NetLab;

public partial class App : Application
{
    public App()
    {
        Mausrad.Installieren();
        DispatcherUnhandledException += (_, e) =>
        {
            Schreibe(e.Exception);
            e.Handled = true;
            try { NetLabDialog.Show(null, e.Exception.Message, "NetLab", MessageBoxButton.OK, MessageBoxImage.Error); }
            catch { /* Der Fehler steht bereits in netlab-fehler.txt. */ }
            if (Environment.GetEnvironmentVariable("NETLAB_SELBSTTEST") == "1"
                || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("NETLAB_BILD")))
                Shutdown(1);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Schreibe(e.ExceptionObject as Exception);
    }

    static void Schreibe(Exception? fehler)
    {
        try
        {
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "netlab-fehler.txt"), fehler?.ToString() ?? "unbekannt");
        }
        catch
        {
            // Die ursprüngliche Ausnahme bleibt maßgeblich.
        }
    }

}
