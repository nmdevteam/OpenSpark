using System.Text.Json;
using System.Text.RegularExpressions;

namespace OpenSpark.Core;

public record Proc(int ProcessId, int ParentProcessId, string? Name, string? CommandLine);
public record Alert(int Severity, string Title, string Evidence)
{
    public override string ToString() => $"{(Severity == 3 ? "HIGH" : "MEDIUM")}: {Title} | {Evidence}";
}

// Rules give indicators, not proof. Legitimate admin tools can trigger them.
public static partial class Detection
{
    [GeneratedRegex(@"\s[-/](e|ec|en|enc|encodedcommand)\s", RegexOptions.IgnoreCase)]
    private static partial Regex Encoded();

    [GeneratedRegex(@"(vssadmin\S*\s+delete\s+shadows|wmic\S*\s+shadowcopy\s+delete|bcdedit.+recoveryenabled\s+no)", RegexOptions.IgnoreCase)]
    private static partial Regex Recovery();

    private static bool Is(string? name, params string[] names) =>
        names.Contains(name, StringComparer.OrdinalIgnoreCase);

    public static List<Proc> Parse(string json) => JsonSerializer.Deserialize<List<Proc>>(json) ?? [];

    public static List<Alert> Analyze(IReadOnlyList<Proc> list)
    {
        var byId = list.GroupBy(p => p.ProcessId).ToDictionary(g => g.Key, g => g.First());
        var alerts = new List<Alert>();
        foreach (var p in list)
        {
            var parent = byId.GetValueOrDefault(p.ParentProcessId)?.Name;
            var cmd = p.CommandLine ?? "";
            var evidence = $"{parent ?? "?"} > {p.Name} [{p.ProcessId}] {(cmd.Length > 200 ? cmd[..200] : cmd)}";
            if (Recovery().IsMatch(cmd)) alerts.Add(new(3, "Recovery tampering (ransomware indicator)", evidence));
            if (Is(parent, "winword.exe", "excel.exe", "powerpnt.exe", "outlook.exe")
                && Is(p.Name, "powershell.exe", "pwsh.exe", "cmd.exe", "wscript.exe", "mshta.exe"))
                alerts.Add(new(3, "Office app started a script host", evidence));
            if (Is(p.Name, "powershell.exe", "pwsh.exe") && Encoded().IsMatch(cmd))
                alerts.Add(new(2, "Encoded PowerShell command", evidence));
        }
        return alerts.OrderByDescending(a => a.Severity).ToList();
    }
}
