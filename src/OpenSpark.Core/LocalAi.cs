using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenSpark.Core;

// Runs llama.cpp's llama-server on 127.0.0.1 with a random per-session key.
public sealed class LocalAi(HttpClient http) : IDisposable
{
    private Process? _server;
    private string _key = "", _url = "";

    public bool Running => _server is { HasExited: false };
    public long MemoryBytes { get { if (!Running) return 0; _server!.Refresh(); return _server.WorkingSet64; } }

    public async Task LoadAsync(string exe, string model, int context, CancellationToken ct)
    {
        if (context is < 512 or > 32768) throw new ArgumentOutOfRangeException(nameof(context));
        if (!File.Exists(exe)) throw new FileNotFoundException($"llama-server not found: {exe}");
        if (!File.Exists(model)) throw new FileNotFoundException("Model file not found");
        Unload();

        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        _key = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        _url = $"http://127.0.0.1:{port}";

        var info = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { "-m", model, "--host", "127.0.0.1", "--port", $"{port}", "-c", $"{context}" })
            info.ArgumentList.Add(a);
        info.Environment["LLAMA_API_KEY"] = _key;
        _server = Process.Start(info) ?? throw new InvalidOperationException("Could not start llama-server");

        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromMinutes(3));
            while (true)
            {
                if (!Running) throw new InvalidOperationException("llama-server exited while loading the model");
                try
                {
                    using var r = await http.GetAsync(_url + "/health", limit.Token);
                    if (r.IsSuccessStatusCode) return;
                }
                catch (HttpRequestException) { }
                await Task.Delay(500, limit.Token);
            }
        }
        catch { Unload(); throw; }
    }

    public async Task<string> AskAsync(string prompt, CancellationToken ct)
    {
        if (!Running) throw new InvalidOperationException("Load a model first");
        if (!_url.StartsWith("http://127.0.0.1:", StringComparison.Ordinal))
            throw new InvalidOperationException("Local AI endpoint must remain bound to loopback");
        if (string.IsNullOrWhiteSpace(prompt)) throw new ArgumentException("Prompt cannot be empty", nameof(prompt));
        if (prompt.Length > 16000) throw new ArgumentOutOfRangeException(nameof(prompt), "Prompt exceeds safe length limit");
        using var request = new HttpRequestMessage(HttpMethod.Post, _url + "/v1/chat/completions")
        {
            Content = JsonContent.Create(new
            {
                max_tokens = 512,
                messages = new[]
                {
                    new { role = "system", content = "You are a defensive security assistant. Say when you are unsure. /no_think" },
                    new { role = "user", content = prompt }
                }
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _key);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return Parse(await response.Content.ReadAsStringAsync(ct));
    }

    public static string Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var text = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
        return Regex.Replace(text, "<think>.*?</think>", "", RegexOptions.Singleline).Trim();
    }

    public void Unload()
    {
        if (Running) { _server!.Kill(true); _server.WaitForExit(5000); }
        _server?.Dispose();
        _server = null;
    }

    public void Dispose() => Unload();
}
