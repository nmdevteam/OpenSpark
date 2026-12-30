using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using OpenSpark.Core;

namespace OpenSpark.Desktop;

public partial class MainWindow
{
    private readonly KevData _kev = new(Path.Combine(Home, "kev.json"));

    private static List<InstalledApp> InstalledApps()
    {
        var apps = new List<InstalledApp>();
        foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var list = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            foreach (var name in list?.GetSubKeyNames() ?? [])
            {
                using var k = list!.OpenSubKey(name);
                if (k?.GetValue("DisplayName") is string n)
                    apps.Add(new(n, k.GetValue("DisplayVersion")?.ToString() ?? "?", k.GetValue("Publisher")?.ToString() ?? "unknown"));
            }
        }
        return apps.Distinct().OrderBy(a => a.Name).ToList();
    }

    private void ListApps(object sender, RoutedEventArgs e) => AppList.ItemsSource = InstalledApps();

    private void AppChosen(object sender, SelectionChangedEventArgs e)
    {
        if (AppList.SelectedItem is not InstalledApp app) return;
        try { Report.Text = $"{app}\n{_kev.Report(app)}"; }
        catch (Exception ex) { Report.Text = ex.Message; }
    }

    private async void UpdateData(object sender, RoutedEventArgs e)
    {
        SetBusy(true, "Updating KEV data...");
        try
        {
            using var http = new HttpClient();
            await _kev.UpdateAsync(http);
            Report.Text = "Vulnerability data updated.";
        }
        catch (Exception ex) { Report.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    // Works on installers too, before you run them. The file is never executed.
    private async void InspectFile(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog();
        if (d.ShowDialog() != true) return;
        try
        {
            if (!File.Exists(d.FileName)) throw new FileNotFoundException("File not found", d.FileName);
            if ((File.GetAttributes(d.FileName) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Refusing to inspect a symbolic link or reparse point.");
            SetBusy(true, "Inspecting file...");
            var info = FileVersionInfo.GetVersionInfo(d.FileName);
            var hash = await Task.Run(() => Scanner.Hash(d.FileName));
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-Command",
                "$s = Get-AuthenticodeSignature -LiteralPath $env:OS_FILE; \"$($s.Status); $($s.SignerCertificate.Subject)\"" })
                start.ArgumentList.Add(a);
            start.Environment["OS_FILE"] = d.FileName;
            start.Environment.Remove("PSModulePath");
            using var p = Process.Start(start)!;
            var signature = (await p.StandardOutput.ReadToEndAsync()).Trim();
            await p.WaitForExitAsync();
            var app = new InstalledApp(info.ProductName ?? Path.GetFileName(d.FileName), info.ProductVersion ?? "?", info.CompanyName ?? "unknown");
            Report.Text = $"{app}\nSHA-256: {hash}\nSignature: {(signature.Length > 0 ? signature : "check failed")}\n{_kev.Report(app)}";
        }
        catch (Exception ex) { Report.Text = ex.Message; }
        finally { SetBusy(false); }
    }
}
