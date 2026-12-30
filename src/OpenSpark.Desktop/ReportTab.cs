using System.IO;
using System.Windows;
using Microsoft.Win32;
using OpenSpark.Core;

namespace OpenSpark.Desktop;

public partial class MainWindow
{
    private void BuildReport(object sender, RoutedEventArgs e) =>
        ReportText.Text = SecurityReport.Build(_history.Recent());

    private async void ExplainReport(object sender, RoutedEventArgs e)
    {
        var report = SecurityReport.Build(_history.Recent());
        try
        {
            ReportText.Text = report + "\n\nAsking the local model...";
            using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            var answer = await _ai.AskAsync(SecurityReport.Prompt(report), limit.Token);
            ReportText.Text = $"{report}\n\n## AI analysis (unverified)\n{answer}";
        }
        catch (Exception ex) { ReportText.Text = $"{report}\n\nAI unavailable: {ex.Message}"; }
    }

    private void SaveReport(object sender, RoutedEventArgs e)
    {
        var d = new SaveFileDialog { Filter = "Markdown|*.md", FileName = "openspark-report.md" };
        if (d.ShowDialog() != true) return;
        try { File.WriteAllText(d.FileName, ReportText.Text); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Open Spark"); }
    }
}
