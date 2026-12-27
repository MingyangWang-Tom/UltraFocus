namespace UltraFocus.Core;

public enum CalendarChange { Move, Start, End }

public static class Calendar
{
    // Work in local wall-clock minutes, matching Schedule. The engine validates the
    // proposed rule for conflicts and DST when the user saves the editor.
    public static Schedule Propose(Schedule rule,DateOnly occurrence, CalendarChange change,
        int dayDelta,int minuteDelta)
    {
        var start=occurrence.ToDateTime(rule.Time);
        var end=start.AddMinutes(rule.Minutes);
        if (change==CalendarChange.Move)
        {
            start=start.AddDays(dayDelta).AddMinutes(minuteDelta);
            end=start.AddMinutes(rule.Minutes);
        }
        else
        {
            if (change==CalendarChange.Start) start=start.AddMinutes(minuteDelta);
            else end=end.AddMinutes(minuteDelta);
        }
        int length=(int)(end-start).TotalMinutes;
        if(length is <1 or >720) throw new ArgumentException("Keep the session between 1 minute and 12 hours.");
        int days=rule.Days;
        if(days!=0 && occurrence.DayOfWeek!=start.DayOfWeek)
        {
            int target=1<<(int)start.DayOfWeek;
            if((days & target)!=0) throw new ArgumentException("This series already includes that weekday.");
            days=(days & ~(1<<(int)occurrence.DayOfWeek)) | target;
        }
        return rule with {Time=TimeOnly.FromDateTime(start),Date=DateOnly.FromDateTime(start),Days=days,Minutes=length};
    }
}
