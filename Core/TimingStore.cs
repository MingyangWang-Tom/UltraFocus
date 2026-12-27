namespace UltraFocus.Core;

public sealed class TimingStore(string directory)
{
    string FileName => Path.Combine(directory,"timings.json");

    public Timings Load()
    {
        if (!File.Exists(FileName))
        {
            string legacy=Path.Combine(directory,"presets.json");
            var old=File.Exists(legacy) ? Json.Read<List<Timing>>(File.ReadAllText(legacy)) : [];
            if (old.Any(t=>t==null)) throw new InvalidDataException();
            return Timings.FromPresets(old);
        }
        var result=Json.Read<Timings>(File.ReadAllText(FileName));
        if (result.Saved==null || result.Choices==null) throw new InvalidDataException();
        foreach(var t in result.Saved.Concat(result.Choices.Values))
            if (t==null || t!=t.Checked()) throw new InvalidDataException();
        return result;
    }

    public void Write(Timings value)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(FileName+".tmp",Json.Write(value));
        File.Move(FileName+".tmp",FileName,true);
    }
}
