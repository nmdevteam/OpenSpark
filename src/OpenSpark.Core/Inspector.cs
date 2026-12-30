using System.Text.Json;

namespace OpenSpark.Core;

public record InstalledApp(string Name, string Version, string Publisher)
{
    public override string ToString() => $"{Name} {Version} ({Publisher})";
}
public record Kev(string Id, string Vendor, string Product);

public sealed class KevData(string cache)
{
    public const string Source = "https://www.cisa.gov/sites/default/files/feeds/known_exploited_vulnerabilities.json";
    public DateTime? Updated => File.Exists(cache) ? File.GetLastWriteTime(cache) : null;

    public async Task UpdateAsync(HttpClient http, CancellationToken ct = default)
    {
        const int maxBytes = 25 * 1024 * 1024;
        using var response = await http.GetAsync(Source, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > maxBytes)
            throw new InvalidDataException("Vulnerability feed exceeds safety size limit");
        var json = await response.Content.ReadAsStringAsync(ct);
        if (json.Length > maxBytes) throw new InvalidDataException("Vulnerability feed exceeds safety size limit");
        if (Parse(json).Count == 0) throw new InvalidDataException("Empty vulnerability data; cache kept");
        Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
        File.WriteAllText(cache + ".tmp", json);
        File.Move(cache + ".tmp", cache, true);
    }

    public List<Kev> Load() => File.Exists(cache) ? Parse(File.ReadAllText(cache)) : [];

    public static List<Kev> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("vulnerabilities").EnumerateArray()
            .Select(v => new Kev(v.GetProperty("cveID").GetString()!,
                v.GetProperty("vendorProject").GetString()!, v.GetProperty("product").GetString()!))
            .ToList();
    }

    // Name match only. Affected versions are NOT checked.
    public static List<string> Match(InstalledApp app, IEnumerable<Kev> data) => data
        .Where(k => k.Product.Length >= 4
            && app.Name.Contains(k.Product, StringComparison.OrdinalIgnoreCase)
            && $"{app.Publisher} {app.Name}".Contains(k.Vendor, StringComparison.OrdinalIgnoreCase))
        .Select(k => k.Id).Distinct().ToList();

    public string Report(InstalledApp app)
    {
        if (Updated is not { } date) return "No vulnerability data. Press Update data first.";
        var hits = Match(app, Load());
        var age = $"Data from {date:yyyy-MM-dd}.";
        return hits.Count == 0
            ? $"No name match in CISA's known-exploited list. This does not mean the app is safe. {age}"
            : $"Possible matches (versions not checked): {string.Join(", ", hits)}. {age}";
    }
}
