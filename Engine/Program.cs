using System.ServiceProcess;
using UltraFocus.Core;

ServiceBase.Run(new FocusService());

sealed class FocusService : ServiceBase
{
    readonly CancellationTokenSource stop = new();
    Task? worker;

    public FocusService()
    {
        ServiceName = "UltraFocus";
        CanShutdown = true;
    }

    protected override void OnStart(string[] args)
    {
        string sid = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "owner.sid")).Trim();
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "UltraFocus");
        var server = new Server(sid, directory, new Policy(directory));
        worker = Task.Run(async () =>
        {
            using (server) await server.Run(stop.Token);
        });
        _ = worker.ContinueWith(_ => Environment.Exit(1), TaskContinuationOptions.OnlyOnFaulted);
    }

    protected override void OnStop()
    {
        stop.Cancel();
        worker?.Wait(TimeSpan.FromSeconds(10));
    }
    protected override void OnShutdown() => OnStop();
}
