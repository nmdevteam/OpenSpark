using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace OpenSpark.Core;

public record SecurityEvent(DateTime Utc, string Level, string Message);
public record Status(string State, DateTime StartedUtc, string Machine);

public sealed class Database
{
    private readonly string _cs;

    public Database(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        _cs = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "PRAGMA busy_timeout = 5000; CREATE TABLE IF NOT EXISTS events(id INTEGER PRIMARY KEY, utc TEXT, level TEXT, message TEXT)";
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection Open() { var c = new SqliteConnection(_cs); c.Open(); return c; }

    public void Add(string level, string message)
    {
        var safeLevel = (level ?? "Info").Trim();
        if (safeLevel.Length > 32) safeLevel = safeLevel[..32];
        var safeMessage = (message ?? "").Replace('\0', ' ');
        if (safeMessage.Length > 4096) safeMessage = safeMessage[..4096];

        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO events(utc,level,message) VALUES($u,$l,$m)";
        cmd.Parameters.AddWithValue("$u", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$l", safeLevel);
        cmd.Parameters.AddWithValue("$m", safeMessage);
        cmd.ExecuteNonQuery();
    }

    public List<SecurityEvent> Recent(int count = 100)
    {
        var limit = Math.Clamp(count, 1, 500);
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT utc,level,message FROM events ORDER BY id DESC LIMIT $n";
        cmd.Parameters.AddWithValue("$n", limit);
        using var r = cmd.ExecuteReader();
        var list = new List<SecurityEvent>();
        while (r.Read())
            list.Add(new(DateTime.Parse(r.GetString(0), null, System.Globalization.DateTimeStyles.RoundtripKind), r.GetString(1), r.GetString(2)));
        return list;
    }
}

public static class Protocol
{
    public const string PipeName = "OpenSpark.v1";

    public static string Handle(string? request, Database db, Status status) => request switch
    {
        "status" => JsonSerializer.Serialize(status),
        "events" => JsonSerializer.Serialize(db.Recent()),
        _ => "{\"error\":\"unknown command\"}"
    };
}
