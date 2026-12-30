using OpenSpark.Core;
using Xunit;

public class DetectionTests
{
    [Fact]
    public void FlagsSimulatedOfficeChain()
    {
        var alerts = Detection.Analyze([new(1, 0, "WINWORD.EXE", null), new(2, 1, "powershell.exe", "powershell -enc AAAA")]);
        Assert.Equal(new[] { 3, 2 }, alerts.Select(a => a.Severity));
    }

    [Fact]
    public void IgnoresNormalProcess() =>
        Assert.Empty(Detection.Analyze([new(1, 0, "notepad.exe", "notepad a.txt")]));
}
