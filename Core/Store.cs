using Microsoft.Data.Sqlite;

namespace UltraFocus.Core;

// One atomic document per scope so profile, schedule and session changes commit together.
public sealed class Store : IDisposable
{
    static Store() => SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
    readonly SqliteConnection connection;
    public Store(string path)
    {
        connection = new(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "CREATE TABLE IF NOT EXISTS state (id INTEGER PRIMARY KEY, body TEXT NOT NULL)";
        cmd.ExecuteNonQuery();
    }

    public State Load()
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT body FROM state WHERE id=1";
        if (cmd.ExecuteScalar() is string value) return Json.Read<State>(value);
        var state = new State();
        Save(state);
        return state;
    }

    public void Save(State state)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "INSERT OR REPLACE INTO state VALUES(1,$body)";
        cmd.Parameters.AddWithValue("$body", Json.Write(state));
        cmd.ExecuteNonQuery();
    }

    public void Dispose() => connection.Dispose();
}
