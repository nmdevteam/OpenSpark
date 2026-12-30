using OpenSpark.Core;
using Xunit;

public class AiTests
{
    [Fact]
    public void RemovesThinkingBlock() => Assert.Equal("ok",
        LocalAi.Parse("""{"choices":[{"message":{"content":"<think>\n</think>\nok"}}]}"""));

    [Fact]
    public async Task MissingRuntimeFailsCleanly()
    {
        using var ai = new LocalAi(new HttpClient());
        await Assert.ThrowsAsync<FileNotFoundException>(() => ai.LoadAsync("none.exe", "none.gguf", 4096, default));
        Assert.False(ai.Running);
    }
}
