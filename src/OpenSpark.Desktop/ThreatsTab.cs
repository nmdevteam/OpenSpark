using System.Windows;
using Microsoft.Win32;
using OpenSpark.Core;

namespace OpenSpark.Desktop;

public partial class MainWindow
{
    private readonly HashSet<string> _seen = [];

    private async void CheckProcesses(object sender, RoutedEventArgs e)
    {
        SetBusy(true, "Checking processes...");
        try
        {
            var json = await Ps("Get-CimInstance Win32_Process | Select-Object ProcessId,ParentProcessId,Name,CommandLine | ConvertTo-Json -Compress");
            var alerts = Detection.Analyze(Detection.Parse(json));
            foreach (var a in alerts.Where(a => _seen.Add(a.Evidence + a.Title)))
            {
                AlertList.Items.Insert(0, $"{DateTime.Now:T} {a}");
                _history.Add("Alert", a.ToString());
            }
            ThreatStatus.Text = $"Checked {DateTime.Now:T}: {alerts.Count} indicator(s) running.";
        }
        catch (Exception ex) { ThreatStatus.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private void StartupItems(object sender, RoutedEventArgs e)
    {
        AlertList.Items.Clear();
        _seen.Clear();
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run");
            foreach (var name in key?.GetValueNames() ?? [])
                AlertList.Items.Add($"Startup ({root.Name}): {name} = {key!.GetValue(name)}");
        }
        ThreatStatus.Text = "Startup entries are listed for review, not flagged.";
    }
}
