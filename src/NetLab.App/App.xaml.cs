using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace NetLab;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            Schreibe(e.Exception);
            e.Handled = true;
            MessageBox.Show(e.Exception.Message, "NetLab");
            if (Environment.GetEnvironmentVariable("NETLAB_SELBSTTEST") == "1")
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
