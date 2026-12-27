namespace UltraFocus.Core;

// The session ID survives breaks. Each protected round has its own browser grants and policy deadline.
public record Protection(Guid Id, Profile Profile, DateTimeOffset End, List<string> Passes);
public record Phase(int Index, DateTimeOffset Start, DateTimeOffset End)
{
    public int Round => Index / 2 + 1;
    public bool IsBreak => Index % 2 == 1;
}

public readonly record struct RoundPlan(int Rounds, int BreakMinutes)
{
    public int TotalMinutes(int perRound)
    {
        if (perRound is < 1 or > 720) throw new ArgumentException("Enter 1 to 720 minutes per focus round.");
        Validate();
        int total = Rounds * perRound + (Rounds - 1) * BreakMinutes;
        if (total > 720) throw new ArgumentException("Keep the full session within 12 hours, including breaks.");
        return total;
    }

    void Validate()
    {
        if (Rounds is < 1 or > 99) throw new ArgumentException("Choose 1 to 99 focus rounds.");
        if (BreakMinutes < 0 || BreakMinutes > 720 || Rounds > 1 && BreakMinutes == 0)
            throw new ArgumentException("Choose at least one minute between rounds.");
    }

    public int FocusSeconds(int totalMinutes)
    {
        Validate();
        int focus = totalMinutes - (Rounds - 1) * BreakMinutes;
        if (focus < Rounds) throw new ArgumentException("Leave at least one focus minute per round after breaks.");
        return focus * 60;
    }

    public Phase At(DateTimeOffset start, DateTimeOffset end, int index)
    {
        int seconds = FocusSeconds((int)(end - start).TotalMinutes);
        var (rounds, pause) = this;
        // Cumulative division distributes leftover seconds without moving the final deadline.
        DateTimeOffset Boundary(int i) => start.AddSeconds(seconds * ((i + 1) / 2) / rounds)
            .AddMinutes(i / 2 * pause);
        return new(index, Boundary(index), Boundary(index + 1));
    }
}
