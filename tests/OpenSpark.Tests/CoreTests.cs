using OpenSpark.Core;
using Xunit;

public class CoreTests
{
    private static Database NewDb() =>
        new(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "t.db"));

    [Fact]
    public void StoresNewestFirst()
    {
        var db = NewDb();
        db.Add("Info", "one");
        db.Add("Warn", "two");
        Assert.Equal(new[] { "two", "one" }, db.Recent().Select(x => x.Message));
    }

    [Fact]
    public void RejectsUnknownCommand() =>
        Assert.Contains("error", Protocol.Handle("rm -rf", NewDb(), new("Running", DateTime.UtcNow, "pc")));
}
