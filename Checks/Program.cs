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
}
File.Delete(db);

class TestClock : TimeProvider
{
    DateTimeOffset time = DateTimeOffset.Parse("2026-01-05T23:35Z");
    public override DateTimeOffset GetUtcNow() => time;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public void Advance(int seconds) => time = time.AddSeconds(seconds);
}
