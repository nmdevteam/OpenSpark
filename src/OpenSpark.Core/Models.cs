using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace OpenSpark.Core;

public record ModelFile(string Name, long Size, string Sha256, string Url);
public record Progress(long Done, long Total, double BytesPerSecond);

public sealed class ModelManager(HttpClient http, string folder)
{
    public const string Repo = "Qwen/Qwen3-4B-GGUF";
    private string Selection => Path.Combine(folder, "selected.txt");

    private static bool IsSafeModelName(string name) =>
        !string.IsNullOrWhiteSpace(name)
        && name == Path.GetFileName(name)
        && !name.Contains("..")
        && !name.Contains('/')
        && !name.Contains('\\')
        && name.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase);

    private static bool IsValidSha256(string sha) =>
        sha.Length == 64 && sha.All(Uri.IsHexDigit);

    // File name, size and SHA-256 come from the repository itself, never hard-coded.
    public async Task<ModelFile> FindAsync(string quant = "Q4_K_M", CancellationToken ct = default)
    {
        var json = await http.GetStringAsync($"https://huggingface.co/api/models/{Repo}/tree/main", ct);
        using var doc = JsonDocument.Parse(json);
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            var path = e.GetProperty("path").GetString()!;
            if (IsSafeModelName(path) && path.Contains(quant, StringComparison.OrdinalIgnoreCase)
                && e.TryGetProperty("lfs", out var lfs))
            {
                var size = lfs.GetProperty("size").GetInt64();
                var oid = lfs.GetProperty("oid").GetString()!;
                if (size > 0 && IsValidSha256(oid))
                    return new(path, size, oid, $"https://huggingface.co/{Repo}/resolve/main/{path}");
            }
        }
        throw new InvalidOperationException($"No {quant} GGUF file found in {Repo}");
    }

    public async Task DownloadAsync(ModelFile m, IProgress<Progress>? progress, CancellationToken ct)
    {
        if (!IsSafeModelName(m.Name)) throw new InvalidDataException("Invalid model filename");
        if (!Uri.TryCreate(m.Url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("Model download URL must use HTTPS");
        if (m.Size <= 0) throw new InvalidDataException("Invalid model size");
        if (!IsValidSha256(m.Sha256)) throw new InvalidDataException("Invalid expected SHA-256 digest");

        Directory.CreateDirectory(folder);
        var final = Path.Combine(folder, m.Name);
        var part = final + ".part";
        var done = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (done > m.Size) { File.Delete(part); done = 0; }

        var root = Path.GetPathRoot(Path.GetFullPath(folder))!;
        if (new DriveInfo(root).AvailableFreeSpace < m.Size - done + 500_000_000)
            throw new IOException("Not enough disk space");

        if (done < m.Size)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, m.Url);
            if (done > 0) request.Headers.Range = new RangeHeaderValue(done, null);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();
            if (response.StatusCode != HttpStatusCode.PartialContent) done = 0;

            await using var input = await response.Content.ReadAsStreamAsync(ct);
            await using var output = new FileStream(part, done > 0 ? FileMode.Append : FileMode.Create);
            var buffer = new byte[1 << 16];
            var clock = Stopwatch.StartNew();
            long start = done, last = 0;
            int n;
            while ((n = await input.ReadAsync(buffer, ct)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, n), ct);
                done += n;
                if (done > m.Size) break;
                if (clock.ElapsedMilliseconds - last < 250) continue;
                last = clock.ElapsedMilliseconds;
                progress?.Report(new(done, m.Size, (done - start) / clock.Elapsed.TotalSeconds));
            }
        }

        // Short file: keep it so the next attempt resumes.
        if (new FileInfo(part).Length < m.Size) throw new IOException("Download incomplete; retry to resume");

        bool valid;
        await using (var f = File.OpenRead(part))
            valid = f.Length == m.Size && Convert.ToHexString(await SHA256.HashDataAsync(f, ct))
                .Equals(m.Sha256, StringComparison.OrdinalIgnoreCase);
        if (!valid) { File.Delete(part); throw new InvalidDataException("Checksum mismatch; file removed"); }
        File.Move(part, final, true);
        progress?.Report(new(m.Size, m.Size, 0));
    }

    public IReadOnlyList<string> Installed() => Directory.Exists(folder)
        ? Directory.GetFiles(folder, "*.gguf").Select(p => Path.GetFileName(p)).ToList() : [];

    public string? Selected =>
        File.Exists(Selection) && Installed().Contains(File.ReadAllText(Selection)) ? File.ReadAllText(Selection) : null;

    public void Select(string name)
    {
        if (!Installed().Contains(name)) throw new FileNotFoundException(name);
        File.WriteAllText(Selection, name);
    }

    public void Delete(string name)
    {
        if (!Installed().Contains(name)) throw new FileNotFoundException(name);
        File.Delete(Path.Combine(folder, name));
    }
}
