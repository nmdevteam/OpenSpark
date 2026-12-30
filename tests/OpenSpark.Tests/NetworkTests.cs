using OpenSpark.Core;
using Xunit;

public class NetworkTests
{
    [Fact]
    public void KnowsPrivateAddresses()
    {
        Assert.False(Network.IsPublic("192.168.1.5"));
        Assert.False(Network.IsPublic("::1"));
        Assert.True(Network.IsPublic("8.8.8.8"));
    }

    [Fact]
    public void FlagsUnusualPort() => Assert.StartsWith("Suspicious",
        Network.Parse("Established|10.0.0.2|5000|8.8.8.8|4444|7|C:\\a.exe\r\n")[0].Warning);
}
