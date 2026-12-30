using OpenSpark.Core;
using Xunit;

public class ScanTests
{
    [Fact]
    public void ErrorsAreNeverClean()
    {
        Assert.Equal(Verdict.Incomplete, Scanner.Combine([]));
        Assert.Equal(Verdict.Incomplete, Scanner.Combine([Verdict.NoDetection, Verdict.Incomplete]));
        Assert.Equal(Verdict.Detected, Scanner.Combine([Verdict.Incomplete, Verdict.Detected]));
    }

    [Fact]
    public void QuarantineRestoresWithoutOverwriting()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        var file = Path.Combine(dir, "a.txt");
        File.WriteAllText(file, "harmless");
        var q = new Quarantine(Path.Combine(dir, "q"));
        var item = q.Add(new(file, Verdict.Detected, Scanner.Hash(file), "test"));
        Assert.False(File.Exists(file));
        File.WriteAllText(file, "newer");
        Assert.Throws<IOException>(() => q.Restore(item));
        File.Delete(file);
        q.Restore(item);
        Assert.Equal("harmless", File.ReadAllText(file));
        Assert.Empty(q.List());
    }
}
