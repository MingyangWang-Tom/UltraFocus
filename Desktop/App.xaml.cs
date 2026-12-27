global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.IO;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using UltraFocus.Core;

namespace UltraFocus;

public partial class App : Application
{
    Mutex? instance;
    Server? server;
    readonly CancellationTokenSource stop = new();
    Task? worker;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--render"))
        {
            Shell.RenderChecks();
            Shutdown();
            return;
        }
        instance = new Mutex(true, "Local\\UltraFocus.Tray", out bool first);
        if (!first)
        {
            if (EventWaitHandle.TryOpenExisting("Local\\UltraFocus.Show", out var signal)) signal.Set();
            Shutdown();
            return;
        }
        try
        {
            var owner = Path.Combine(AppContext.BaseDirectory, "owner.sid");
            if (!File.Exists(owner))
            {
                server = new Server(Pipe.User, Shell.Home);
                worker = Task.Run(() => server.Run(stop.Token));
            }
            else if (File.ReadAllText(owner).Trim() != Pipe.User)
                throw new InvalidOperationException("UltraFocus is configured for another Windows account.");
            var window = new Shell();
            MainWindow = window;
            if (!e.Args.Contains("--tray")) window.Show();
            window.Connect();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "UltraFocus"); Shutdown(); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        stop.Cancel();
        worker?.Wait(2000);
        server?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
