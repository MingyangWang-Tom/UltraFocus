namespace UltraFocus.Core;

public sealed class Focus(State state, TimeProvider clock)
{
    public State Data { get; } = state;
    public DateTimeOffset Now => clock.GetUtcNow();
    readonly Dictionary<string, DateTimeOffset> requests = new();
    static readonly string[] passages =
    [
        "I can begin again wherever I am. Each small decision to return to my work builds a little more trust in myself. I do not have to finish everything today to make real progress. I can take a breath, notice what I need, and choose the next useful step. My attention is valuable, and I get to decide where it goes. If I need to change my plan, I will do it with care and give myself a clear path back.",
        "A few minutes of steady effort can change the direction of my day. I am learning to notice distractions without judging myself for having them. Every time I pause and choose what matters, I practice a skill that will serve me for years. Rest has a place in that practice too. I can step away when I need to, return when I am ready, and keep moving toward the things I care about one patient step at a time.",
        "My worth does not depend on how much I accomplish in a single afternoon. I can be kind to myself and still keep a promise to make time for what matters. Before I leave this session, I will think about what I have already done and what I want to do next. I can write down one small action to make starting again easier. I am allowed to learn slowly, take breaks, and come back with a fresh perspective."
    ];

    public void Idle()
    {
        if (Data.Active != null) throw new InvalidOperationException("Finish this session before changing your setup.");
    }

    public void Save(Profile p)
    {
        Idle();
        Duration(p.Minutes);
        new RoundPlan(p.Rounds,p.BreakMinutes).TotalMinutes(p.Minutes);
        if (p.Accent is < -1 or > 5 || p.Symbol is < -1 or > 7)
            throw new ArgumentException("Choose a profile color and icon.");
        if (p.Id == Guid.Empty || string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 60 ||
            Data.Profiles.Any(x => x.Id != p.Id && string.Equals(x.Name, p.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Choose a unique profile name of 1–60 characters.");
        foreach (var a in p.Apps)
        {
            if (a.AppId!=null && (!a.Packaged || !a.AppId.StartsWith(a.Identity+"!",StringComparison.OrdinalIgnoreCase)
                || a.AppId.IndexOfAny(['\\','/',':'])>=0)) throw new ArgumentException("Choose an installed app.");
            if (a.Packaged ? !System.Text.RegularExpressions.Regex.IsMatch(a.Identity, @"^[a-zA-Z0-9.-]+_[a-zA-Z0-9]+$")
                : !Path.IsPathFullyQualified(a.Identity) || !a.Identity.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                  || a.Identity.IndexOfAny(['*', '?', '%', '\0']) >= 0)
                throw new ArgumentException("Choose an executable or an installed package.");
        }
        var sites = p.Sites.Select(x => new Site(Site.Normalize(x.Host), x.Subdomains)).Distinct().ToList();
        var index = Data.Profiles.FindIndex(x => x.Id == p.Id);
        var saved = p with { Name = p.Name.Trim(), Sites = sites };
        if (index < 0) Data.Profiles.Add(saved); else Data.Profiles[index] = saved;
    }

    public void DeleteProfile(Guid id)
    {
        Idle();
        if (Data.Profiles.Count <= 1 || Data.Schedules.Any(s => s.ProfileId == id))
            throw new InvalidOperationException("Keep at least one profile and remove linked schedules first.");
        Data.Profiles.RemoveAll(p => p.Id == id);
    }

    static void Duration(int minutes)
    {
        if (minutes is < 1 or > 720) throw new ArgumentException("Choose between 1 and 720 minutes.");
    }

    public void Save(Schedule s)
    {
        Idle();
        s = s with { Intention=CleanIntention(s.Intention) };
        Duration(s.Minutes);
        new RoundPlan(s.Rounds,s.BreakMinutes).FocusSeconds(s.Minutes);
        if (Data.Mode == Enforcement.Unconfigured) throw new InvalidOperationException("Set up app blocking first.");
        if (s.Days is < 0 or > 127 || s.Date.Year is < 1900 or > 9900 ||
            !Data.Profiles.Any(p => p.Id == s.ProfileId) ||
            (s.Days == 0 && !(s.Occurrence(s.Date, clock.LocalTimeZone)?.Start > Now)))
            throw new ArgumentException("Choose a future date and valid local time.");
        if (Data.Schedules.Any(x => x.Id != s.Id && s.Conflicts(x)))
            throw new InvalidOperationException("This overlaps another scheduled session.");
        Data.Schedules.RemoveAll(x => x.Id == s.Id);
        Data.Schedules.Add(s);
    }

    static string? CleanIntention(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (text.Length>120) throw new ArgumentException("Keep your intention within 120 characters.");
        return text.Trim();
    }

    public void Start(Guid id, int minutes, int rounds = 1, int breakMinutes = 0, string? intention = null)
    {
        Idle();
        int total = new RoundPlan(rounds,breakMinutes).TotalMinutes(minutes);
        var now = Now;
        if (Data.Upcoming(now, clock.LocalTimeZone).Any(s => s.Start < now.AddMinutes(total)))
            throw new InvalidOperationException("Your session would overlap a schedule. Choose a shorter duration.");
        Begin(id, now, now.AddMinutes(total), null, rounds, breakMinutes, CleanIntention(intention));
    }

    void Begin(Guid id, DateTimeOffset start, DateTimeOffset end, string? key, int rounds, int breakMinutes, string? intention)
    {
        if (Data.Mode == Enforcement.Unconfigured) throw new InvalidOperationException("Set up app blocking in Settings first.");
        var profile = Data.Profiles.Single(p => p.Id == id);
        Data.Warning = null;
        Data.Active = new(Guid.NewGuid(), Json.Copy(profile), start, end,
            passages[Random.Shared.Next(passages.Length)], [], key, rounds, breakMinutes, Intention:intention,
            Joined:key==null ? start : Now);
        if (key != null) Data.Occurrences = Data.Occurrences.TakeLast(255).Append(key).ToList();
        requests.Clear();
    }

    public bool Tick()
    {
        bool changed = false;
        if (Data.Active is { } active && active.End <= Now)
        {
            Finish("Completed");
            changed = true;
        }
        if (Data.Active == null && Data.Mode != Enforcement.Unconfigured &&
            Data.Upcoming(Now, clock.LocalTimeZone).FirstOrDefault() is { } slot && slot.Start <= Now)
        {
            Begin(slot.Rule.ProfileId, slot.Start, slot.End, slot.Key, slot.Rule.Rounds, slot.Rule.BreakMinutes, slot.Rule.Intention);
            changed = true;
        }
        // Catch up after sleep or a restart without applying intermediate restrictions.
        if (Data.Active is { } current && current.Phase.End <= Now)
        {
            var now = Now;
            while (current.PhaseIndex < 2 * current.Rounds - 2 && current.Phase.End <= now)
                current = current with { PhaseIndex = current.PhaseIndex + 1 };
            Data.Active = current with { RoundId = Guid.NewGuid(), Passes = [] };
            requests.Clear();
            changed = true;
        }
        return changed;
    }

    public void End(Guid id, string input)
    {
        if (Data.Active is not { } session || session.Id != id || session.Passage != input)
            throw new InvalidOperationException("Type the entire message exactly as shown.");
        Finish("Ended early");
    }

    public void Finish(string result)
    {
        var active = Data.Active!;
        Data.History = Data.History.TakeLast(99).Append(new History(active.Profile.Name, active.Start,
            Now < active.End ? Now : active.End, result, active.End, active.Rounds, active.BreakMinutes, active.Joined)).ToList();
        Data.Active = null;
        requests.Clear();
    }

    public int Pass(Guid id, string host, bool confirm)
    {
        if (Data.Protection is not { } active || active.Id != id || Now >= active.End)
            throw new InvalidOperationException("Session has changed.");
        host = Site.Normalize(host);
        if (active.Passes.Contains(host)) return 0;
        if (!requests.TryGetValue(host, out var ready)) requests[host] = ready = Now.AddSeconds(10);
        var remaining = Math.Max(0, (int)Math.Ceiling((ready - Now).TotalSeconds));
        if (confirm && remaining == 0) active.Passes.Add(host);
        return remaining;
    }
}
