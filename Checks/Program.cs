using UltraFocus.Core;

int checks = 0;
void Check(bool ok, string label)
{
    if (!ok) throw new Exception(label);
    Console.WriteLine($"PASS {++checks}  {label}");
}
void Reject(Action action, string name)
{
    try { action(); }
    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { Check(true, name); return; }
    throw new Exception("Expected rejection: " + name);
}

var clock = new TestClock();
var db = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
using (var store = new Store(db))
{
    var state = store.Load();
    var focus = new Focus(state, clock);
    var profile = state.Profiles[0];
    Reject(() => focus.Start(profile.Id, 1), "consent required");
    state.Mode = Enforcement.WindowGuard;
    focus.Save(profile with { Sites = [new("https://EXAMPLE.org/path?q=123")] });
    focus.Start(profile.Id, 5);
    var session = state.Active!;
    Check(session.Profile.Sites.Single().Host == "example.org", "only store hostnames");
    Reject(() => focus.Save(profile), "freeze settings");
    Reject(() => focus.End(session.Id, session.Passage[..20]), "partial message");
    Check(focus.Pass(session.Id, "docs.example.org", true) == 10, "early pass refused");
    clock.Advance(10);
    focus.Pass(session.Id, "docs.example.org", true);
    store.Save(state);
    Check(store.Load().Active!.Passes.Single() == "docs.example.org", "recover active session and pass");
    focus.End(session.Id, session.Passage);
    Check(state.Active == null, "end early");
    var monday = new Schedule(Guid.NewGuid(), profile.Id, new(2026, 1, 5), new(23, 50), 2, 30);
    var tuesday = monday with { Id = Guid.NewGuid(), Days = 4, Time = new(0, 19) };
    focus.Save(monday);
    Reject(() => focus.Save(tuesday), "overnight weekly overlap");
    Reject(() => focus.Save(tuesday with { Days = 0, Date = new(2026, 1, 6) }), "weekly vs one-off");
    Reject(() => focus.Start(profile.Id, 30), "manual conflict");
    focus.Save(tuesday with { Time = new(0, 20) });
    clock.Advance(1200);
    Check(focus.Tick() && state.Active!.End == DateTimeOffset.Parse("2026-01-06T00:20Z"), "resume partial slot");
    Check(state.Active!.Passes.Count == 0, "passes expire");
    focus.End(state.Active.Id, state.Active.Passage);
    Check(!focus.Tick(), "no restart after early exit");
    clock.Advance(1800);
    Check(focus.Tick(), "adjacent schedule");
    clock.Advance(3600);
    Check(focus.Tick() && state.Active == null, "finish after sleep");
    var mountain = TimeZoneInfo.FindSystemTimeZoneById("Mountain Standard Time");
    var skipped = monday with { Days=0,Date=new(2026,3,8),Time=new(2,30) };
    var repeated = monday with { Days=0,Date=new(2026,11,1),Time=new(1,30) };
    Check(skipped.Start(skipped.Date,mountain)==null, "skip spring DST gap");
    Check(repeated.Start(repeated.Date,mountain)==DateTimeOffset.Parse("2026-11-01T08:30Z"), "fall DST uses standard time");
    Check(Schedule.SpanMinutes(new(23,50),new(0,20)) == 30 && monday.EndTime == new TimeOnly(0,20), "overnight end time");
    Reject(()=>Schedule.SpanMinutes(new(9,0),new(9,0)), "identical times");
    Reject(()=>Schedule.SpanMinutes(new(9,0),new(8,0)), "over 12 hours");
    var crossing = skipped with { Time=new(1,30), Minutes=120 };
    var slot = crossing.Occurrence(crossing.Date,mountain)!;
    Check(slot.End - slot.Start == TimeSpan.FromHours(1), "finish at selected wall time through DST");
    Check((crossing with {Minutes=60}).Occurrence(crossing.Date,mountain)==null, "skip invalid local end");
    Reject(()=>focus.Save(skipped with {Date=new(2025,12,31)}), "past one-time schedule");
    Reject(()=>Site.Normalize("https://user:pass@domain.test/"), "ignore URLs with credentials");
    Check(Site.Normalize("https://bücher.de/test")=="xn--bcher-kva.de", "international domain");
}
File.Delete(db);

string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
Pipe.Prefix = $"UltraFocus.test.{Guid.NewGuid()}.";
using (var server = new Server(Pipe.User, directory))
using (var stop = new CancellationTokenSource())
{
    var worker = server.Run(stop.Token);
    Check((await Pipe.Send(new("configure", Mode: Enforcement.WindowsPolicy))).Error != null, "reject unverified policy");
    var result = await Pipe.Send(new("configure", Mode: Enforcement.WindowGuard));
    Check(result.Data?.Mode == Enforcement.WindowGuard, "named pipe setup");
    var active = await Pipe.Send(new("start", result.Data!.Profiles[0].Id, 1));
    var web = await Pipe.Send(new("web", Browser: "edge"));
    Check(web.Data == null && web.Web!.Id == active.Data!.Active!.Id, "browser receives only web state");
    Check((await Pipe.Send(new("status"))).Connected!.Length == 0, "unverified browser guarded");
    await Pipe.Send(new("web", Browser: "edge", Applied: web.Web!.Id));
    Check((await Pipe.Send(new("status"))).Connected!.Single() == "edge", "applied policy acknowledged");
    var done = await Pipe.Send(new("end", web.Web.Id!.Value, Text: active.Data!.Active!.Passage));
    Check(done.Data!.Active == null, "IPC challenge");
    Check((await Pipe.Send(new("allow",web.Web.Id.Value,Text:"test.org",Browser:"edge"))).Error != null, "stale site grant");
    stop.Cancel();
    await worker;
}
var policy = new SimulatedPolicy();
using (var server = new Server(Pipe.User, directory, policy))
using (var stop = new CancellationTokenSource())
{
    var worker = server.Run(stop.Token);
    var setup = await Pipe.Send(new("configure", Mode: Enforcement.WindowsPolicy));
    var profile = setup.Data!.Profiles[0];
    var session = (await Pipe.Send(new("start",profile.Id,1))).Data!.Active!;
    Check(policy.Installed == session.Id, "apply simulated launch rules");
    await Pipe.Send(new("end",session.Id,Text:session.Passage));
    Check(policy.Installed == null, "release rules on early exit");
    policy.Fail = true;
    var failed = await Pipe.Send(new("start",profile.Id,1));
    Check(failed.Data is { Active:null, Mode:Enforcement.Unconfigured, Warning:not null }, "refuse silent downgrade after launch policy failure");
    stop.Cancel();
    await worker;
}
File.Delete(Path.Combine(directory, "focus.db"));
Directory.Delete(directory);

class SimulatedPolicy : IPolicy
{
    public bool Available => true;
    public bool Fail;
    public Guid? Installed;
    public void Reconcile(Session? active)
    {
        if (active != null && Fail) throw new InvalidOperationException("Simulated failure");
        Installed = active?.Id;
    }
}

class TestClock : TimeProvider
{
    DateTimeOffset time = DateTimeOffset.Parse("2026-01-05T23:35Z");
    public override DateTimeOffset GetUtcNow() => time;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public void Advance(int seconds) => time = time.AddSeconds(seconds);
}
