using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using OpenSpark.Core;

namespace OpenSpark.Desktop;

public partial class MainWindow
{
    private static async Task<string> Run(string exe, params string[] args)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) info.ArgumentList.Add(a);
        info.Environment.Remove("PSModulePath");
        using var p = Process.Start(info)!;
        var output = p.StandardOutput.ReadToEndAsync();
        var error = p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(2));
        if (p.ExitCode != 0) throw new IOException($"Command failed: {await error} {await output}");
        return await output;
    }

    // Only fixed scripts are passed here, never user or AI text.
    private static Task<string> Ps(string script) =>
        Run(@"WindowsPowerShell\v1.0\powershell.exe", "-NoProfile", "-NonInteractive", "-Command", script);

    private async Task Show(Func<Task<string>> work)
    {
        SetBusy(true, "Querying network...");
        try { NetOutput.Text = "Working..."; NetOutput.Text = await work(); }
        catch (Exception ex) { NetOutput.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async void Firewall(object s, RoutedEventArgs e) => await Show(() =>
        Ps("Get-NetFirewallProfile | Format-Table Name,Enabled,DefaultInboundAction | Out-String"));

    private async void Rules(object s, RoutedEventArgs e) => await Show(() =>
        Ps("Get-NetFirewallRule -Enabled True -Direction Inbound -Action Allow | Sort-Object DisplayName | Format-Table DisplayName,Profile -Wrap | Out-String -Width 100"));

    private async void Dns(object s, RoutedEventArgs e) => await Show(() =>
        Ps("Get-DnsClientCache | Select-Object -ExpandProperty Entry -Unique | Sort-Object"));

    private async void Connections(object s, RoutedEventArgs e) => await Show(async () =>
    {
        var list = Network.Parse(await Ps("Get-NetTCPConnection -State Established,Listen | ForEach-Object { $p = (Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).Path; \"$($_.State)|$($_.LocalAddress)|$($_.LocalPort)|$($_.RemoteAddress)|$($_.RemotePort)|$($_.OwningProcess)|$p\" }"));
        return string.Join("\n", list.OrderByDescending(c => c.Warning).Select(c =>
            $"{c.Warning} {c.State} :{c.LocalPort} -> {c.Remote}:{c.RemotePort} [{c.Pid}] {c.Program}"));
    });

    private static string NewBackup()
    {
        Directory.CreateDirectory(Path.Combine(Home, "firewall"));
        return Path.Combine(Home, "firewall", $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.wfw");
    }

    private async void Backup(object s, RoutedEventArgs e) => await Show(async () =>
    {
        var file = NewBackup();
        await Run("netsh.exe", "advfirewall", "export", file);
        return $"Saved {file}";
    });

    private async void Restore(object s, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "Firewall backup|*.wfw", InitialDirectory = Path.Combine(Home, "firewall") };
        if (d.ShowDialog() != true || MessageBox.Show("Replace ALL current firewall settings with this backup?",
                "Open Spark", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await Show(async () =>
        {
            await Run("netsh.exe", "advfirewall", "export", NewBackup());
            await Run("netsh.exe", "advfirewall", "import", d.FileName);
            return "Restored. The previous settings were backed up first.";
        });
    }
}
