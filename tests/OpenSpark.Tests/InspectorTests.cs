using OpenSpark.Core;
using Xunit;

public class InspectorTests
{
    private static readonly List<Kev> Data = KevData.Parse(
        """{"vulnerabilities":[{"cveID":"CVE-0000-0001","vendorProject":"Contoso","product":"Reader"}]}""");

    [Fact]
    public void MatchesVendorAndProduct() =>
        Assert.Single(KevData.Match(new("Contoso Reader", "1", "Contoso Ltd"), Data));

    [Fact]
    public void IgnoresOtherVendor() =>
        Assert.Empty(KevData.Match(new("Other Reader", "1", "Other"), Data));
}
