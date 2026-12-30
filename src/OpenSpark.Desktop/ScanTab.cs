using System.IO;
using System.Windows;
using Microsoft.Win32;
using OpenSpark.Core;

namespace OpenSpark.Desktop;

public partial class MainWindow
{
    private static readonly string Home = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenSpark");
    private readonly Quarantine _quarantine = new(Path.Combine(Home, "quarantine"));
    private readonly Database _history = new(Path.Combine(Home, "scans.db"));
    private readonly SemaphoreSlim _one = new(1);
    private CancellationTokenSource _scan = new();
    private FileSystemWatcher? _watcher;

    private static Engine[] Engines()
    {
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var rules = Path.Combine(Home, "yara", "rules.yar");
        var list = new List<Engine>
        {
            new("Defender", Path.Combine(pf, "Windows Defender", "MpCmdRun.exe"),
                p => ["-Scan", "-ScanType", "3", "-File", p, "-DisableRemediation"], Scanner.Defender),
            new("ClamAV", Path.Combine(pf, "ClamAV", "clamscan.exe"), p => ["--no-summary", p], Scanner.Clam)
        };
        if (File.Exists(rules) && !Elevation.IsAdmin)
            list.Add(new("YARA", Path.Combine(Home, "yara", "yara64.exe"), p => [rules, p], Scanner.Yara));
        return [.. list];
    }

    private async Task Scan(IEnumerable<string> files)
    {
        var token = _scan.Token;
        try
        {
            await _one.WaitAsync(token);
            SetBusy(true, "Scanning files...");
            try
            {
                foreach (var file in files)
                {
                    token.ThrowIfCancellationRequested();
                    ScanStatus.Text = $"Scanning {file}";
                    var r = await Task.Run(() => Scanner.ScanAsync(file, Engines(), token));
                    Results.Items.Insert(0, r);
                    _history.Add(r.Verdict.ToString(), $"{r.Path} {r.Sha256} {r.Detail}");
                    if (r.Verdict == Verdict.Detected) MessageBox.Show(r.ToString(), "Open Spark detection");
                }
                ScanStatus.Text = "Scan finished.";
            }
            finally { SetBusy(false); _one.Release(); }
        }
        catch (OperationCanceledException) { ScanStatus.Text = "Cancelled."; }
        catch (Exception ex) { ScanStatus.Text = ex.Message; }
    }

    private async void ScanFile(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog();
        if (d.ShowDialog() == true) await Scan([d.FileName]);
    }

    private async void ScanFolder(object sender, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog();
        if (d.ShowDialog() == true)
            await Scan(Directory.EnumerateFiles(d.FolderName, "*", new EnumerationOptions
            { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }));
    }

    private void CancelScan(object sender, RoutedEventArgs e) { _scan.Cancel(); _scan = new(); }

    private void WatchDownloads(object sender, RoutedEventArgs e)
    {
        _watcher?.Dispose();
        _watcher = null;
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (WatchBox.IsChecked != true || !Directory.Exists(folder)) return;
        var pending = new HashSet<string>();
        async void Changed(object s, FileSystemEventArgs a) => await Dispatcher.InvokeAsync(async () =>
        {
            if (!pending.Add(a.FullPath)) return;
            await Task.Delay(3000);
            pending.Remove(a.FullPath);
            if (File.Exists(a.FullPath)) await Scan([a.FullPath]);
        });
        _watcher = new(folder);
        _watcher.Created += Changed;
        _watcher.Changed += Changed;
        _watcher.Renamed += Changed;
        _watcher.EnableRaisingEvents = true;
    }

    private void QuarantineSelected(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is not ScanResult { Verdict: Verdict.Detected } r ||
            MessageBox.Show($"Quarantine {r.Path}?", "Open Spark", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try { _quarantine.Add(r); Results.Items.Remove(r); ShowQuarantine(); }
        catch (Exception ex) { ScanStatus.Text = ex.Message; }
    }

    private void RestoreSelected(object sender, RoutedEventArgs e)
    {
        if (QuarantineList.SelectedItem is not Quarantined q) return;
        if (Elevation.IsAdmin) { ScanStatus.Text = "Restart without administrator rights to restore."; return; }
        if (MessageBox.Show($"Restore {q.Original}?", "Open Spark", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try { _quarantine.Restore(q); ShowQuarantine(); }
        catch (Exception ex) { ScanStatus.Text = ex.Message; }
    }

    private void ShowQuarantine() => QuarantineList.ItemsSource = _quarantine.List();

    private void ShowHistory(object sender, RoutedEventArgs e)
    {
        Results.Items.Clear();
        foreach (var h in _history.Recent()) Results.Items.Add($"{h.Utc.ToLocalTime()} {h.Level}: {h.Message}");
    }
}
