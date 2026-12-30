using System.IO;
using System.Net.Http;
using System.Windows;
using OpenSpark.Core;

namespace OpenSpark.Desktop;

public partial class MainWindow
{
    private readonly LocalAi _ai = new(new HttpClient(new HttpClientHandler { UseProxy = false })
        { Timeout = Timeout.InfiniteTimeSpan });

    private async void LoadModel(object sender, RoutedEventArgs e)
    {
        var name = _models.Selected;
        if (Elevation.IsAdmin) { AiStatus.Text = "Restart without administrator rights to use AI."; return; }
        if (name == null) { AiStatus.Text = "Select a model on the Models tab first."; return; }
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenSpark");
        await RunAi("Loading model...", async () =>
        {
            await _ai.LoadAsync(Path.Combine(root, "llama", "llama-server.exe"),
                Path.Combine(root, "models", name), 4096, CancellationToken.None);
            AiStatus.Text = $"Ready. Memory: {_ai.MemoryBytes / 1e9:F1} GB";
        });
    }

    private async void AskModel(object sender, RoutedEventArgs e)
    {
        await RunAi("Thinking...", async () =>
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            Answer.Text = await _ai.AskAsync(Question.Text, limit.Token);
            AiStatus.Text = $"Ready. Memory: {_ai.MemoryBytes / 1e9:F1} GB";
        });
    }

    private void UnloadModel(object sender, RoutedEventArgs e) { _ai.Unload(); AiStatus.Text = "Unloaded."; }

    // An AI failure only affects this tab.
    private async Task RunAi(string busy, Func<Task> work)
    {
        AiPanel.IsEnabled = false;
        AiStatus.Text = busy;
        SetBusy(true, busy);
        try { await work(); }
        catch (OperationCanceledException) { AiStatus.Text = "Timed out."; }
        catch (Exception ex) { AiStatus.Text = ex.Message; }
        finally { SetBusy(false); AiPanel.IsEnabled = true; }
    }

    protected override void OnClosed(EventArgs e) { _ai.Dispose(); base.OnClosed(e); }
}
