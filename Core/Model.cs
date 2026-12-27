using System.Globalization;
using System.Text.Json;

namespace UltraFocus.Core;

public record AppRule(string Name, string Identity, bool Packaged = false);
public record Site(string Host, bool Subdomains = false)
{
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

public record Profile(Guid Id, string Name, int Minutes, List<AppRule> Apps, List<Site> Sites)
{
    public static Profile New(string name = "My focus") => new(Guid.NewGuid(), name, 25, [], []);
}

// Weekdays use bit 0 for Sunday. Zero denotes a one-time event.
public record Schedule(Guid Id, Guid ProfileId, DateOnly Date, TimeOnly Time, int Days, int Minutes)
{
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
}

public record Slot(Schedule Rule, DateTimeOffset Start)
{
    public DateTimeOffset End => Start.AddMinutes(Rule.Minutes);
    public string Key => $"{Rule.Id:N}-{Start.UtcTicks}";
}

public record Session(Guid Id, Profile Profile, DateTimeOffset Start, DateTimeOffset End,
    string Passage, List<string> Passes, string? Occurrence);
public record History(string Profile, DateTimeOffset Start, DateTimeOffset End, string Outcome);
public enum Enforcement { Unconfigured, WindowsPolicy, WindowGuard }

public class State
{
    public List<Profile> Profiles { get; set; } = [Profile.New("Study"), Profile.New("Coding") with { Minutes = 50 }, Profile.New("Work")];
    public List<Schedule> Schedules { get; set; } = [];
    public Session? Active { get; set; }
    public List<History> History { get; set; } = [];
    public Enforcement Mode { get; set; }
    public List<string> Occurrences { get; set; } = [];
    public string? Warning { get; set; }

    public IEnumerable<Slot> Upcoming(DateTimeOffset now, TimeZoneInfo zone)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        return (from day in Enumerable.Range(-1, 9)
                from s in Schedules
                let start = s.Start(today.AddDays(day), zone)
                where start.HasValue
                let slot = new Slot(s, start.Value)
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
