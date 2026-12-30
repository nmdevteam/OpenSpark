using System.Net;
using System.Security.Cryptography;
using OpenSpark.Core;
using Xunit;

public class ModelTests
{
    private static readonly byte[] Data = "GGUF-test-content"u8.ToArray();
    private static readonly ModelFile Model =
        new("m.gguf", Data.Length, Convert.ToHexString(SHA256.HashData(Data)), "https://test/m.gguf");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    private sealed class Fake(byte[] body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            var from = (int)(r.Headers.Range?.Ranges.First().From ?? 0);
            return Task.FromResult(new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK)
            { Content = new ByteArrayContent(body[from..]) });
        }
    }

    private ModelManager Manager(byte[] body) => new(new HttpClient(new Fake(body)), _dir);

    [Fact]
    public async Task ResumesThenSelectsAndDeletes()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllBytes(Path.Combine(_dir, "m.gguf.part"), Data[..5]);
        var m = Manager(Data);
        await m.DownloadAsync(Model, null, default);
        Assert.Equal(Data, File.ReadAllBytes(Path.Combine(_dir, "m.gguf")));
        m.Select("m.gguf");
        Assert.Equal("m.gguf", m.Selected);
        m.Delete("m.gguf");
        Assert.Empty(m.Installed());
    }

    [Fact]
    public async Task RejectsCorruptFile()
    {
        var m = Manager(new byte[Data.Length]);
        await Assert.ThrowsAsync<InvalidDataException>(() => m.DownloadAsync(Model, null, default));
        Assert.Empty(m.Installed());
    }
}
