using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;

namespace UltraFocus.Core;

public interface IPolicy
{
    bool Available { get; }
    void Reconcile(Protection? active);
}

public sealed class Server : IDisposable
{
    readonly string sid;
    readonly Store store;
    readonly IPolicy? policy;
    readonly TimeProvider clock;
    Focus focus;
    readonly object gate = new();
    readonly Dictionary<string, (Guid? Applied, DateTimeOffset Seen)> connections = [];
    public Server(string sid, string directory, IPolicy? policy = null, TimeProvider? provider = null)
    {
        this.sid = sid;
        this.policy = policy;
        clock = provider ?? TimeProvider.System;
        Directory.CreateDirectory(directory);
        store = new Store(Path.Combine(directory, "focus.db"));
        focus = new(store.Load(), clock);
        focus.Tick();
        Commit();
    }

    void Commit()
    {
        var state = focus.Data;
        try
        {
            policy?.Reconcile(state.Mode == Enforcement.WindowsPolicy ? state.Protection : null);
            if (state.Mode == Enforcement.WindowsPolicy && policy == null)
                throw new InvalidOperationException("The Windows service is required.");
        }
        catch (Exception ex)
        {
            if (state.Active != null) focus.Finish("Policy unavailable");
            state.Mode = Enforcement.Unconfigured;
            state.Warning = "Launch protection unavailable. " + ex.Message;
        }
        try { store.Save(state); }
        catch
        {
            focus = new(store.Load(), clock);
            policy?.Reconcile(focus.Data.Mode == Enforcement.WindowsPolicy ? focus.Data.Protection : null);
            throw;
        }
    }

    Reply Handle(Request r)
    {
        lock (gate)
        {
            if (r.Version != 1) return new(Error: "Please update UltraFocus.");
            if (focus.Tick()) Commit();
            var state = focus.Data;
            if (r.Action is "web" or "ask" or "allow")
            {
                if (r.Browser is not ("chrome" or "edge")) return new(Error: "Unknown browser.");
                connections[r.Browser] = (r.Applied, focus.Now);
                var active = state.Protection;
                int wait = 0;
                if (r.Action != "web")
                {
                    wait = focus.Pass(r.Id, r.Text!, r.Action == "allow");
                    if (r.Action == "allow" && wait == 0) Commit();
                }
                return new(Web: new(active?.Id, active?.End, active?.Profile.Sites ?? [], active?.Passes.ToList() ?? [], wait));
            }
            switch (r.Action)
            {
                case "status": break;
                case "configure":
                    focus.Idle();
                    if (r.Mode != Enforcement.WindowGuard &&
                        !(r.Mode == Enforcement.WindowsPolicy && policy?.Available == true))
                        return new(Error: "Launch prevention is unavailable on this installation.");
                    state.Mode = r.Mode;
                    state.Warning = null;
                    break;
                case "profile": focus.Save(r.Profile!); break;
                case "deleteProfile": focus.DeleteProfile(r.Id); break;
                case "schedule": focus.Save(r.Schedule!); break;
                case "deleteSchedule":
                    focus.Idle();
                    state.Schedules.RemoveAll(s => s.Id == r.Id);
                    break;
                case "start": focus.Start(r.Id, r.Minutes, r.Rounds, r.BreakMinutes, r.Intention); break;
                case "end": focus.End(r.Id, r.Text!); break;
                default: return new(Error: "Unknown request.");
            }
            if (r.Action != "status") Commit();
            var connected = connections.Where(x => x.Value.Seen > focus.Now.AddSeconds(-5) &&
                x.Value.Applied == state.Protection?.Id).Select(x => x.Key).ToArray();
            return new(Json.Copy(state), Connected: connected, PolicyAvailable: policy?.Available == true);
        }
    }

    NamedPipeServerStream Create()
    {
        var acl = new PipeSecurity();
        acl.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
            PipeAccessRights.FullControl, AccessControlType.Deny));
        acl.AddAccessRule(new(WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        acl.AddAccessRule(new(new SecurityIdentifier(sid), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(Pipe.Name(sid), PipeDirection.InOut, 16,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, acl);
    }

    async Task Serve(NamedPipeServerStream pipe, CancellationToken token)
    {
        using (pipe)
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            try
            {
                Reply result;
                try { result = Handle(Json.Read<Request>(await Pipe.Read(pipe, timeout.Token))); }
                catch (Exception ex) { result = new(Error: ex.Message); }
                await Pipe.Write(pipe, Json.Write(result), timeout.Token);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException) { }
        }
    }

    public async Task Run(CancellationToken token)
    {
        var tick = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
            while (await timer.WaitForNextTickAsync(token))
                lock (gate)
                {
                    if (focus.Tick()) Commit();
                    else if (policy != null && focus.Data.Mode == Enforcement.WindowsPolicy && focus.Data.Protection is { } active)
                    {
                        try { policy.Reconcile(active); }
                        catch { Commit(); }
                    }
                }
        }, token);
        var clients = new List<Task>();
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (clients.Count >= 15) await Task.WhenAny(clients);
                clients.RemoveAll(x => x.IsCompleted);
                var pipe = Create();
                try { await pipe.WaitForConnectionAsync(token); }
                catch { pipe.Dispose(); throw; }
                clients.Add(Serve(pipe, token));
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            await Task.WhenAll(clients);
            if (tick.IsFaulted) await tick;
        }
    }

    public void Dispose() { lock (gate) store.Dispose(); }
}
