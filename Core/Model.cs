using System.Text.Json.Serialization;
using System.Text.Json;

namespace UltraFocus.Core;

public record AppRule(string Name, string Identity, bool Packaged = false, string? AppId = null);
public record Site(string Host, bool Subdomains = false)
{
    public static List<Site> ParseList(string text, bool subdomains)
    {
        var hosts = text.Split([',',';',' ','\n','\r','\t'], StringSplitOptions.RemoveEmptyEntries);
        if (hosts.Length==0) throw new ArgumentException("Enter at least one website.");
        return hosts.Select(Normalize).Distinct().Select(h=>new Site(h,subdomains)).ToList();
    }

    public static string Normalize(string input)
    {
        string value = input.Trim();
        if (!value.Contains("://")) value = "https://" + value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("https" or "http") || uri.UserInfo.Length > 0 ||
            uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4))
            throw new ArgumentException("Enter a valid website domain.");
        return uri.IdnHost.TrimEnd('.').ToLowerInvariant();
    }
}

// Keep legacy timing fields for existing databases and migration to local Timings.
public record Profile(Guid Id, string Name, int Minutes, List<AppRule> Apps, List<Site> Sites,
    int Accent = -1, int Symbol = -1, int Rounds = 1, int BreakMinutes = 0)
{
    public static Profile New(string name = "My focus") => new(Guid.NewGuid(), name, 25, [], []);
    public Profile Duplicate(string name) => this with { Id=Guid.NewGuid(), Name=name, Apps=[..Apps], Sites=[..Sites] };
}

// Weekdays use bit 0 for Sunday. Zero denotes a one-time event.
public record Schedule(Guid Id, Guid ProfileId, DateOnly Date, TimeOnly Time, int Days, int Minutes,
    int Rounds = 1, int BreakMinutes = 0, string? Intention = null)
{
    // Retain the saved wall-clock span so existing schedules need no migration.
    [JsonIgnore] public TimeOnly EndTime => Time.AddMinutes(Minutes);

    public static int SpanMinutes(TimeOnly start, TimeOnly end)
    {
        int minutes = (int)(end - start).TotalMinutes; // TimeOnly wraps at midnight.
        if (minutes is < 1 or > 720)
            throw new ArgumentException("Choose an end time 1 minute to 12 hours after the start.");
        return minutes;
    }

    public bool On(DateOnly date) => Days == 0 ? Date == date : (Days & (1 << (int)date.DayOfWeek)) != 0;

    public DateTimeOffset? Start(DateOnly date, TimeZoneInfo zone)
    {
        if (!On(date)) return null;
        var local = date.ToDateTime(Time);
        if (zone.IsInvalidTime(local)) return null;
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone));
    }

    public bool Conflicts(Schedule other)
    {
        // Check a whole week for recurring pairs, centered on the one-off date otherwise.
        var anchor = Days == 0 ? Date : other.Days == 0 ? other.Date : new DateOnly(2026, 1, 4);
        for (int day = -1; day <= 7; day++)
        {
            var date = anchor.AddDays(day);
            if (!On(date)) continue;
            var start = date.ToDateTime(Time);
            for (int offset = -1; offset <= 1; offset++)
            {
                var adjacent = date.AddDays(offset);
                var b = adjacent.ToDateTime(other.Time);
                if (other.On(adjacent) && b < start.AddMinutes(Minutes) && start < b.AddMinutes(other.Minutes))
                    return true;
            }
        }
        return false;
    }

    public Slot? Occurrence(DateOnly date, TimeZoneInfo zone)
    {
        if (Start(date, zone) is not { } start) return null;
        var localEnd = date.ToDateTime(Time).AddMinutes(Minutes);
        if (zone.IsInvalidTime(localEnd)) return null;
        var end = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localEnd, zone));
        // A spring-forward gap can leave too little real time for the planned breaks.
        if ((end - start).TotalMinutes < Rounds + (Rounds - 1) * BreakMinutes) return null;
        return new Slot(this, start, end);
    }
}

public record Slot(Schedule Rule, DateTimeOffset Start, DateTimeOffset End)
{
    public string Key => $"{Rule.Id:N}-{Start.UtcTicks}";
}

public record Session(Guid Id, Profile Profile, DateTimeOffset Start, DateTimeOffset End,
    string Passage, List<string> Passes, string? Occurrence, int Rounds = 1, int BreakMinutes = 0,
    int PhaseIndex = 0, Guid? RoundId = null, string? Intention = null, DateTimeOffset? Joined = null)
{
    [JsonIgnore] public Phase Phase => new RoundPlan(Rounds, BreakMinutes).At(Start, End, PhaseIndex);
}
public record History(string Profile, DateTimeOffset Start, DateTimeOffset End, string Outcome,
    DateTimeOffset? PlannedEnd = null, int Rounds = 1, int BreakMinutes = 0, DateTimeOffset? Joined = null)
{
    [JsonIgnore] public int CompletedRounds
    {
        get
        {
            if (PlannedEnd == null) return Outcome=="Completed" ? 1 : 0;
            var plan = new RoundPlan(Rounds,BreakMinutes);
            int count = 0;
            for (int i = 0; i < Rounds; i++)
            {
                var round = plan.At(Start,PlannedEnd.Value,i*2);
                if (round.End > (Joined ?? Start) && round.End <= End) count++;
            }
            return count;
        }
    }

    public TimeSpan FocusBetween(DateTimeOffset from, DateTimeOffset until)
    {
        var since = Joined > from ? Joined.Value : from;
        var stop = End < until ? End : until;
        if (stop <= since || stop <= Start) return TimeSpan.Zero;
        // Older history only recorded elapsed time, without any round boundaries.
        if (PlannedEnd == null) return stop - (Start > since ? Start : since);
        var plan = new RoundPlan(Rounds,BreakMinutes);
        var total = TimeSpan.Zero;
        for (int i = 0; i < Rounds; i++)
        {
            var phase = plan.At(Start,PlannedEnd.Value,i*2);
            var left = phase.Start > since ? phase.Start : since;
            var right = phase.End < stop ? phase.End : stop;
            if (right > left) total += right - left;
        }
        return total;
    }
}
public enum Enforcement { Unconfigured, WindowsPolicy, WindowGuard }

public class State
{
    public List<Profile> Profiles { get; set; } = [Profile.New("Study"), Profile.New("Coding"), Profile.New("Work")];
    public List<Schedule> Schedules { get; set; } = [];
    public Session? Active { get; set; }
    [JsonIgnore] public Protection? Protection => Active is { Phase.IsBreak: false } s
        ? new(s.RoundId ?? s.Id, s.Profile, s.Phase.End, s.Passes) : null;
    public List<History> History { get; set; } = [];
    public Enforcement Mode { get; set; }
    public List<string> Occurrences { get; set; } = [];
    public string? Warning { get; set; }

    public IEnumerable<Slot> Upcoming(DateTimeOffset now, TimeZoneInfo zone)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        return (from s in Schedules
                from date in s.Days == 0 ? new[]{s.Date} : Enumerable.Range(-1,9).Select(today.AddDays)
                let slot = s.Occurrence(date, zone)
                where slot != null
                where slot.End > now && !Occurrences.Contains(slot.Key)
                orderby slot.Start
                select slot);
    }
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public static string Write<T>(T obj) => JsonSerializer.Serialize(obj, Options);
    public static T Read<T>(string str) => JsonSerializer.Deserialize<T>(str, Options) ?? throw new InvalidDataException();
    public static T Copy<T>(T obj) => Read<T>(Write(obj));
}
