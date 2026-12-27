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

await UpdateChecks.Run(Check);
var oldPresets=Json.Read<List<Timing>>("""[{"name":"Quick focus","minutes":17,"rounds":1,"breakMinutes":5}]""");
var study=Profile.New("Study") with {Minutes=32,Rounds=3,BreakMinutes=7};
var work=Profile.New("Work") with {Rounds=4,BreakMinutes=5};
var twin=study.Duplicate("Reading");
var library=Timings.FromPresets(oldPresets).WithProfiles([study,work,twin]);
Check(library.Saved.Count==2 && library.Saved[0]==new Timing("Quick focus (2)",17),
    "import old presets without name collisions or phantom breaks");
Check(library.For(study.Id)==library.For(twin.Id) && library.For(study.Id).Total==110,
    "reuse identical legacy profile timings");
Check(library.For(work.Id).Name=="Pomodoro" && library.For(work.Id).Total==115,
    "match existing built-ins on migration");
var remembered=library.Select(work.Id,new("Custom",16,2,3)).Save(study.Id,new("Writing",42));
remembered=Json.Copy(remembered).WithProfiles([study,work,twin]);
Check(remembered.For(work.Id).Total==35 && remembered.For(study.Id).Minutes==42 &&
    remembered.For(twin.Id).Minutes==32,"remember independent choices and unnamed timings across reloads");
var removed=remembered.Remove(remembered.For(twin.Id)).WithProfiles([study,work,twin]);
Check(removed.For(twin.Id)==new Timing("Custom",32,3,7) && removed.Saved.Count==2,
    "deletion preserves the effective duration without reimporting a preset");
Check(removed.For(Guid.NewGuid())==Timings.Standard,"new profile uses standard focus");
Reject(()=>library.Save(work.Id,new("pomodoro",5)),"reserve built-in names");
Reject(()=>library.Select(work.Id,new("Custom",150,5,2)),"reject oversized timing");
Reject(()=>library.Save(work.Id,new("   ",17)),"reject empty saved timing names");
var settings=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
Directory.CreateDirectory(settings);
try
{
    var source=Path.Combine(settings,"presets.json");
    var timingStore=new TimingStore(settings);
    var original=Json.Write(oldPresets);
    File.WriteAllText(source,original);
    timingStore.Write(timingStore.Load().WithProfiles([study,work,twin]));
    timingStore.Write(timingStore.Load().Select(work.Id,Timings.Standard));
    var loaded=timingStore.Load().WithProfiles([study,work,twin]);
    Check(loaded.For(work.Id)==Timings.Standard && loaded.Saved.Count==2 &&
        File.ReadAllText(source)==original,"upgrade once, atomically replace preferences and preserve legacy data");
}
finally
{
    File.Delete(Path.Combine(settings,"presets.json"));
    File.Delete(Path.Combine(settings,"timings.json"));
    File.Delete(Path.Combine(settings,"timings.json.tmp"));
    Directory.Delete(settings);
}
var clock = new TestClock();
var military = new ClockFormat(false);
var amPm = new ClockFormat(true);
var morning = new Schedule(Guid.NewGuid(),Guid.NewGuid(),new(2026,1,5),new(8,0),2,240);
var moved=Calendar.Propose(morning,morning.Date,CalendarChange.Move,2,45);
Check(moved.Id==morning.Id && moved.Minutes==240 && moved.Time==new TimeOnly(8,45) && moved.Days==8,"move weekly session with stable identity");
var series=morning with {Days=10};
Reject(()=>Calendar.Propose(series,series.Date,CalendarChange.Move,2,0),"avoid collapsing two weekdays into one");
var shorter=Calendar.Propose(morning,morning.Date,CalendarChange.Start,0,30);
Check(shorter.Minutes==210 && shorter.EndTime==morning.EndTime,"resize start edge");
var overnightChange=Calendar.Propose(morning with {Time=new(21,0),Minutes=120},morning.Date,CalendarChange.End,0,90);
Check(overnightChange.EndTime==new TimeOnly(0,30),"resize across midnight");
Reject(()=>Calendar.Propose(morning,morning.Date,CalendarChange.End,0,-240),"reject zero-length drag");
var once=Calendar.Propose(morning with {Days=0},morning.Date,CalendarChange.Move,1,-60);
Check(once.Date==morning.Date.AddDays(1) && once.Days==0 && once.Time==new TimeOnly(7,0),"move one-time event");
Check(military.Range(morning)=="8:00 – 12:00","weekly range on one line");
Check(amPm.Range(morning)=="8:00 AM – 12:00 PM","weekly range across noon");
Check(amPm.Range(morning with {Time=new(23,30), Minutes=30})=="11:30 PM – 12:00 AM","midnight range");
Check(amPm.Parse("12:00 am")==TimeOnly.MinValue && amPm.Parse("12:00PM")==new TimeOnly(12,0),"AM/PM input");
Reject(()=>amPm.Parse("8:00"),"require meridiem in 12-hour mode");
Reject(()=>military.Parse("25:00"),"invalid 24-hour input");
Check(Enumerable.Range(0,1440).All(i=>{
    var value = TimeOnly.MinValue.AddMinutes(i);
    return military.Parse(military.Format(value))==value && amPm.Parse(amPm.Format(value))==value;
}), "preserve every minute when switching clock format");
var db = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
using (var store = new Store(db))
{
    var state = store.Load();
    var focus = new Focus(state, clock);
    var profile = state.Profiles[0];
    var sites = Site.ParseList("example.org,  https://docs.test/a\nEXAMPLE.ORG",true);
    Check(sites.Count==2 && sites.All(x=>x.Subdomains),"bulk website parsing, deduplication and subdomains");
    Reject(()=>Site.ParseList("docs.test, ftp://test.org",false),"reject malformed batches");
    var styled=profile with { Rounds=4,BreakMinutes=5,Symbol=3,Accent=1,Sites=sites };
    var copy=styled.Duplicate("Second study profile");
    copy.Sites.Clear();
    Check(copy.Id!=styled.Id && styled.Sites.Count==2 && copy.Rounds==4,"profile copies keep settings and isolate allowlists");
    focus.Save(copy);
    Check(Json.Copy(state).Profiles.Single(p=>p.Id==copy.Id) is {Accent:1,Symbol:3,Rounds:4,BreakMinutes:5},"profile style and preferred timing round trip");
    Reject(()=>focus.Save(copy with {Rounds=5,Minutes=150}),"profile defaults respect session limit");
    focus.DeleteProfile(copy.Id);
    Reject(() => focus.Start(profile.Id, 1), "consent required");
    state.Mode = Enforcement.WindowGuard;
    focus.Save(profile with { Sites = [new("https://EXAMPLE.org/path?q=123")] });
    focus.Start(profile.Id, 5, intention:"  Write the outline  ");
    var session = state.Active!;
    Check(session.Profile.Sites.Single().Host == "example.org", "only store hostnames");
    Reject(() => focus.Save(profile), "freeze settings");
    Reject(() => focus.End(session.Id, session.Passage[..20]), "partial message");
    Check(focus.Pass(session.Id, "docs.example.org", true) == 10, "early pass refused");
    clock.Advance(10);
    focus.Pass(session.Id, "docs.example.org", true);
    store.Save(state);
    Check(store.Load().Active!.Intention=="Write the outline","intention survives restart");
    Check(store.Load().Active!.Passes.Single() == "docs.example.org", "recover active session and pass");
    focus.End(session.Id, session.Passage);
    Check(state.Active == null, "end early");
    Check(state.History.Single().CompletedRounds==0,"no completed round on early exit");
    Check(state.History.Single().FocusBetween(session.Start,session.End)==TimeSpan.FromSeconds(10),
        "only credit elapsed focus on early exit");
    Reject(()=>focus.Start(profile.Id,5,intention:new string('x',121)), "reject oversized intention");
    var monday = new Schedule(Guid.NewGuid(), profile.Id, new(2026, 1, 5), new(23, 50), 2, 30);
    var tuesday = monday with { Id = Guid.NewGuid(), Days = 4, Time = new(0, 19) };
    focus.Save(monday);
    Reject(() => focus.Save(tuesday), "overnight weekly overlap");
    Reject(() => focus.Save(tuesday with { Days = 0, Date = new(2026, 1, 6) }), "weekly vs one-off");
    Reject(() => focus.Start(profile.Id, 30), "manual conflict");
    focus.Save(tuesday with { Time = new(0, 20) });
    var edited = tuesday with { Time = new(0, 20), Rounds=2, BreakMinutes=4 };
    focus.Save(edited);
    Check(state.Schedules.Count==2 && state.Schedules.Single(s=>s.Id==edited.Id)==edited,"edit schedule in place");
    Reject(()=>focus.Save(tuesday), "edited schedule cannot overlap another session");
    Check(state.Schedules.Contains(edited),"failed edit keeps original schedule");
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
    Check(new RoundPlan(4,5).TotalMinutes(25)==115, "no break after last round");
    Reject(()=>new RoundPlan(2,0).TotalMinutes(25), "require breaks for repeats");
    Reject(()=>new RoundPlan(99,10).TotalMinutes(20), "limit entire sequence");
    Reject(()=>new RoundPlan(4,5).FocusSeconds(18), "reserve at least one minute for each focus round");
    var uneven = new RoundPlan(7,1);
    var finish = focus.Now.AddMinutes(60);
    Check(uneven.At(focus.Now,finish,12).End==finish, "uneven split preserves deadline");
    var planned = new Schedule(Guid.NewGuid(),profile.Id,new(2026,1,6),new(9,0),0,115,4,5,"Read two chapters");
    focus.Save(planned);
    clock.Advance((int)(DateTimeOffset.Parse("2026-01-06T08:50Z") - focus.Now).TotalSeconds);
    Reject(()=>focus.Start(profile.Id,5,2,1), "full manual block including breaks checked against schedules");
    clock.Advance(60*36);
    Check(focus.Tick() && state.Active!.Phase is { IsBreak:true, Round:1 } && state.Protection==null, "late start in a scheduled break");
    Check(state.Active!.Intention==planned.Intention,"scheduled intention reaches timer");
    store.Save(state);
    var recovered = new Focus(store.Load(),clock);
    clock.Advance(60*65);
    Check(recovered.Tick() && recovered.Data.Active!.Phase is { IsBreak:false, Round:4 }, "recover original round after sleep");
    Check(recovered.Data.Protection!.End == DateTimeOffset.Parse("2026-01-06T10:55Z"), "all rounds end at requested time");
    clock.Advance(60*24);
    Check(recovered.Tick() && recovered.Data.Active==null, "scheduled block finishes once");
    var latest = recovered.Data.History.Last();
    Check(latest.CompletedRounds==3,"exclude rounds missed before joining");
    Check((latest with {Joined=latest.Start,End=latest.Start.AddMinutes(25)}).CompletedRounds==1,
        "credit a round at its exact end");
    Check((latest with {Joined=latest.Start}).CompletedRounds==4,"count all completed focus rounds");
    Check(latest.FocusBetween(latest.Start,latest.End)==TimeSpan.FromMinutes(75),"exclude missed time and breaks from daily progress");
    Check(latest.FocusBetween(latest.End.AddMinutes(-12),latest.End)==TimeSpan.FromMinutes(12),"split daily progress at midnight");
    var future = new State {Schedules=[planned with {Date=new(2026,2,1)}]};
    Check(future.Upcoming(clock.GetUtcNow(),TimeZoneInfo.Utc).Count()==1,"show upcoming one-time sessions beyond this week");
    string legacy = Json.Write(monday).Replace(",\"rounds\":1,\"breakMinutes\":0","");
    Check(Json.Read<Schedule>(legacy).Rounds==1, "legacy schedules default to one round");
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
    var active = await Pipe.Send(new("start", result.Data!.Profiles[0].Id, 1, Intention:"Desk task"));
    var web = await Pipe.Send(new("web", Browser: "edge"));
    Check(active.Data!.Active!.Intention=="Desk task" && !Json.Write(web).Contains("Desk task"),
        "keep manual intention out of browser responses");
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
using (var server = new Server(Pipe.User, directory, policy, clock))
using (var stop = new CancellationTokenSource())
{
    var worker = server.Run(stop.Token);
    var setup = await Pipe.Send(new("configure", Mode: Enforcement.WindowsPolicy));
    var profile = setup.Data!.Profiles[0];
    var session = (await Pipe.Send(new("start",profile.Id,1))).Data!.Active!;
    Check(policy.Installed == session.Id, "apply simulated launch rules");
    await Pipe.Send(new("end",session.Id,Text:session.Passage));
    Check(policy.Installed == null, "release rules on early exit");
    var block = (await Pipe.Send(new("start",profile.Id,2,Rounds:3,BreakMinutes:1))).Data!.Active!;
    var first = (await Pipe.Send(new("web",Browser:"chrome"))).Web!;
    Check(first.Id==policy.Installed && first.End==block.Start.AddMinutes(2), "browser receives first round deadline");
    await Pipe.Send(new("ask",block.Id,Browser:"chrome",Text:"example.org"));
    clock.Advance(10);
    Check((await Pipe.Send(new("allow",block.Id,Browser:"chrome",Text:"example.org"))).Web!.Passes.Count==1, "pass in first round");
    clock.Advance(110);
    Check((await Pipe.Send(new("web",Browser:"chrome"))).Web!.Id==null && policy.Installed==null, "release browser and app policies on break");
    Check((await Pipe.Send(new("end",block.Id,Text:""))).Error!=null, "typing challenge applies during breaks");
    clock.Advance(60);
    var second = (await Pipe.Send(new("web",Browser:"chrome"))).Web!;
    Check(second.Id!=null && second.Id!=first.Id && second.Id==policy.Installed && second.Passes.Count==0, "reapply app and web rules without stale grants");
    Check((await Pipe.Send(new("allow",block.Id,Browser:"chrome",Text:"example.org"))).Error!=null, "reject previous round approval");
    clock.Advance(120);
    await Pipe.Send(new("end",block.Id,Text:block.Passage));
    clock.Advance(60);
    Check((await Pipe.Send(new("status"))).Data!.Active==null && policy.Installed==null, "ending in break cancels remaining rounds");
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
    public void Reconcile(Protection? active)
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
