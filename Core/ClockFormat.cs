using System.Globalization;

namespace UltraFocus.Core;

// Formatting is a user preference. Stored schedules remain local TimeOnly values.
public readonly record struct ClockFormat(bool UseAmPm)
{
    public string Format(TimeOnly time) =>
        time.ToString(UseAmPm ? "h:mm tt" : "H:mm", CultureInfo.InvariantCulture);

    public string Local(DateTimeOffset instant) => Format(TimeOnly.FromDateTime(instant.LocalDateTime));

    public string Range(Schedule entry) => $"{Format(entry.Time)} – {Format(entry.EndTime)}";

    public bool TryParse(string text, out TimeOnly time)
    {
        string[] patterns = UseAmPm ? ["h:mm tt", "h:mmtt"] : ["H:mm"];
        return TimeOnly.TryParseExact(text.Trim(), patterns, CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces, out time);
    }

    public TimeOnly Parse(string text)
    {
        if (TryParse(text,out var time)) return time;
        throw new ArgumentException(UseAmPm
            ? "Include AM or PM, for example 8:00 AM and 12:00 PM."
            : "Use 24-hour times, for example 8:00 and 14:30.");
    }
}
