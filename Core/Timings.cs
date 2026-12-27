using System.Text.Json.Serialization;

namespace UltraFocus.Core;

public sealed record Timing(string Name, int Minutes, int Rounds=1, int BreakMinutes=0)
{
    [JsonIgnore] public int Total => new RoundPlan(Rounds,BreakMinutes).TotalMinutes(Minutes);

    public Timing Checked()
    {
        if (string.IsNullOrWhiteSpace(Name)) throw new ArgumentException("Choose a timing name.");
        // Single-round presets saved by older clients included an unused break.
        var value = Rounds==1 ? this with {BreakMinutes=0} : this;
        _ = value.Total;
        return value;
    }

    public bool Matches(Timing other) => Minutes==other.Minutes && Rounds==other.Rounds && BreakMinutes==other.BreakMinutes;
}

// User preferences live outside the policy/session database. Keep a snapshot even
// for unnamed timings so removing a preset never changes a planned duration.
public sealed record Timings(List<Timing> Saved, Dictionary<Guid,Timing> Choices)
{
    public static readonly Timing Standard = new("Standard focus",25);
    public static readonly IReadOnlyList<Timing> BuiltIns = [
        new("Quick focus",15), Standard, new("Deep work",50),
        new("Pomodoro",25,4,5), new("Deep work × 2",50,2,10)
    ];

    public Timing For(Guid id) => Choices.GetValueOrDefault(id,Standard);
    bool Taken(string name) => name.Equals("Custom",StringComparison.OrdinalIgnoreCase) ||
        BuiltIns.Concat(Saved).Any(t=>t.Name.Equals(name,StringComparison.OrdinalIgnoreCase));

    public Timings Select(Guid id, Timing timing) =>
        this with { Choices=new(Choices) { [id]=timing.Checked() } };

    public Timings Save(Guid id, Timing timing)
    {
        var value = (timing with { Name=timing.Name.Trim() }).Checked();
        if (Taken(value.Name)) throw new ArgumentException("Choose a unique timing name.");
        return Select(id,value) with { Saved=[..Saved,value] };
    }

    public Timings Remove(Timing value)
    {
        if (!Saved.Contains(value)) throw new ArgumentException("Select a saved timing.");
        return new(Saved.Where(t=>t!=value).ToList(),
            Choices.ToDictionary(p=>p.Key,p=>p.Value==value ? value with { Name="Custom" } : p.Value));
    }

    void Import(Timing value)
    {
        string name=value.Name;
        for (int n=2; Taken(name); n++) name=value.Name+" ("+n+")";
        Saved.Add(value with { Name=name });
    }

    public static Timings FromPresets(IEnumerable<Timing> legacy)
    {
        var result=new Timings([],[]);
        foreach(var preset in legacy) result.Import(preset.Checked());
        return result;
    }

    public Timings WithProfiles(IEnumerable<Profile> profiles)
    {
        var missing=profiles.Where(p=>!Choices.ContainsKey(p.Id)).ToArray();
        if (missing.Length==0) return this;
        var next=new Timings([..Saved],new(Choices));
        foreach(var p in missing)
        {
            // A profile ID is seeded only once, including after preset removal.
            var old=new Timing(p.Name+" timing",p.Minutes,p.Rounds,p.BreakMinutes).Checked();
            var match=BuiltIns.Concat(next.Saved).FirstOrDefault(old.Matches);
            if (match==null)
            {
                next.Import(old);
                match=next.Saved[^1];
            }
            next.Choices.Add(p.Id,match);
        }
        return next;
    }
}
