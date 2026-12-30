using System.Diagnostics;
using System.Security.Cryptography;

namespace OpenSpark.Core;

public enum Verdict { NoDetection, Detected, Incomplete }
public record ScanResult(string Path, Verdict Verdict, string Sha256, string Detail)
{
    public override string ToString() => $"{Verdict}: {Path} ({Detail})";
}
public record Engine(string Name, string Exe, Func<string, string[]> Args, Func<int, string, Verdict> Read);

public static class Scanner
{
    public static Verdict Defender(int code, string output) =>
        code == 0 ? Verdict.NoDetection :
        code == 2 && output.Contains("Threat ", StringComparison.OrdinalIgnoreCase) ? Verdict.Detected : Verdict.Incomplete;
    public static Verdict Clam(int code, string _) =>
        code switch { 0 => Verdict.NoDetection, 1 => Verdict.Detected, _ => Verdict.Incomplete };
    public static Verdict Yara(int code, string output) =>
        code != 0 ? Verdict.Incomplete : output.Trim().Length > 0 ? Verdict.Detected : Verdict.NoDetection;

    // A detection wins; an error or no engine is never reported as clean.
    public static Verdict Combine(IReadOnlyCollection<Verdict> v) =>
        v.Contains(Verdict.Detected) ? Verdict.Detected :
        v.Count == 0 || v.Contains(Verdict.Incomplete) ? Verdict.Incomplete : Verdict.NoDetection;

    public static string Hash(string path)
    {
        using var f = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(f));
    }

    public static async Task<ScanResult> ScanAsync(string path, IEnumerable<Engine> engines, CancellationToken ct)
    {
        string hash;
        try { hash = Hash(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { return new(path, Verdict.Incomplete, "", ex.Message); }

        var verdicts = new List<Verdict>();
        var detail = new List<string>();
        foreach (var e in engines.Where(e => File.Exists(e.Exe)))
        {
            var info = new ProcessStartInfo(e.Exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            foreach (var a in e.Args(path)) info.ArgumentList.Add(a);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromMinutes(5));
            Process? p = null;
            var v = Verdict.Incomplete;
            try
            {
                p = Process.Start(info)!;
                var output = await p.StandardOutput.ReadToEndAsync(limit.Token);
                await p.WaitForExitAsync(limit.Token);
                v = e.Read(p.ExitCode, output);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested) { }
            finally { if (p is { HasExited: false }) p.Kill(true); p?.Dispose(); }
            verdicts.Add(v);
            detail.Add($"{e.Name}={v}");
        }
        return new(path, Combine(verdicts), hash, detail.Count > 0 ? string.Join(", ", detail) : "no scan engine found");
    }
}

public record Quarantined(string Id, string Original, string Sha256)
{
    public override string ToString() => Original;
}

public sealed class Quarantine(string folder)
{
    private string Data(string id) => Path.Combine(folder, id + ".quar");
    private string Meta(string id) => Path.Combine(folder, id + ".json");

    // Copy, verify, and only then remove the original.
    public Quarantined Add(ScanResult r)
    {
        var fullSource = Path.GetFullPath(r.Path);
        if ((File.GetAttributes(fullSource) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Refusing to quarantine a symbolic link or reparse point");

        Directory.CreateDirectory(folder);
        var item = new Quarantined(Guid.NewGuid().ToString("N"), fullSource, r.Sha256);
        File.Copy(item.Original, Data(item.Id));
        if (Scanner.Hash(Data(item.Id)) != r.Sha256)
        {
            File.Delete(Data(item.Id));
            throw new IOException("File changed since the scan; scan it again");
        }
        File.WriteAllText(Meta(item.Id), System.Text.Json.JsonSerializer.Serialize(item));
        try { File.Delete(item.Original); }
        catch
        {
            // The original stays in place, so do not list it as quarantined.
            File.Delete(Data(item.Id));
            File.Delete(Meta(item.Id));
            throw;
        }
        return item;
    }

    public List<Quarantined> List() => Directory.Exists(folder)
        ? Directory.GetFiles(folder, "*.json")
            .Select(f => System.Text.Json.JsonSerializer.Deserialize<Quarantined>(File.ReadAllText(f))!).ToList()
        : [];

    public void Restore(Quarantined q)
    {
        if (!Guid.TryParseExact(q.Id, "N", out _)) throw new InvalidDataException("Invalid quarantine entry");
        if (string.IsNullOrWhiteSpace(q.Original) || !Path.IsPathRooted(q.Original))
            throw new InvalidDataException("Invalid restore destination path");
        var dataPath = Data(q.Id);
        if ((File.GetAttributes(dataPath) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Refusing to restore from a symbolic link");
        if (Scanner.Hash(dataPath) != q.Sha256) throw new InvalidDataException("Quarantined copy is damaged");
        File.Copy(dataPath, q.Original, false);
        File.Delete(dataPath);
        File.Delete(Meta(q.Id));
    }
}
