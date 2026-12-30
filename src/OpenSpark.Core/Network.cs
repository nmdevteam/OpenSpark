using System.Net;
using System.Net.Sockets;

namespace OpenSpark.Core;

public record Connection(string State, string Local, int LocalPort, string Remote, int RemotePort, int Pid, string Program, string Warning = "");

public static class Network
{
    public static bool IsPublic(string address)
    {
        if (!IPAddress.TryParse(address, out var ip)) return false;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) return false;
        var b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetworkV6) return !ip.IsIPv6LinkLocal && (b[0] & 0xFE) != 0xFC;
        return !(b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31)
            || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254));
    }

    // Indicators only, not proof of anything malicious.
    public static string Check(Connection c)
    {
        if (c.State != "Established" || !IsPublic(c.Remote)) return "";
        if (c.Program.Contains(@"\AppData\Local\Temp\", StringComparison.OrdinalIgnoreCase)) return "Suspicious: program in Temp";
        if (c.RemotePort is 4444 or 1337 or 31337) return "Suspicious: unusual remote port";
        return "";
    }

    public static List<Connection> Parse(string output) => output
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(line => line.Split('|'))
        .Where(p => p.Length == 7)
        .Select(p => new Connection(p[0], p[1], int.Parse(p[2]), p[3], int.Parse(p[4]), int.Parse(p[5]), p[6]))
        .Select(c => c with { Warning = Check(c) })
        .ToList();
}
