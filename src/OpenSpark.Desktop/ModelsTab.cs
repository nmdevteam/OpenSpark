using System.IO;
using System.Net.Http;
using System.Windows;
using OpenSpark.Core;

namespace OpenSpark.Desktop;

public partial class MainWindow
{
    private readonly ModelManager _models = new(new HttpClient(), Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenSpark", "models"));
    private CancellationTokenSource? _download;

    private void ShowModels()
    {
        ModelList.ItemsSource = _models.Installed();
        ModelList.SelectedItem = _models.Selected;
        ActiveText.Text = $"Active model: {_models.Selected ?? "none"}";
        if (KpiModel != null) KpiModel.Text = _models.Selected ?? "None";
    }

    private async void Download(object sender, RoutedEventArgs e)
    {
        if (_download != null) return;
        _download = new();
        var token = _download.Token;
        try
        {
            ModelText.Text = "Checking repository...";
            var file = await _models.FindAsync(ct: token);
            var progress = new Progress<Progress>(p =>
            {
                Bar.Value = 100.0 * p.Done / p.Total;
                ModelText.Text = $"{file.Name}: {p.Done / 1e9:F2} of {p.Total / 1e9:F2} GB, {p.BytesPerSecond / 1e6:F1} MB/s";
            });
            await Task.Run(() => _models.DownloadAsync(file, progress, token));
            ModelText.Text = "Downloaded and verified.";
        }
        catch (OperationCanceledException) { ModelText.Text = "Stopped. Press Download to resume."; }
        catch (Exception ex) { ModelText.Text = ex.Message; }
        finally { _download.Dispose(); _download = null; ShowModels(); }
    }

    private void Cancel(object sender, RoutedEventArgs e) => _download?.Cancel();

    private void UseModel(object sender, RoutedEventArgs e)
    {
        if (ModelList.SelectedItem is string name) { _models.Select(name); ShowModels(); }
    }

    private void DeleteModel(object sender, RoutedEventArgs e)
    {
        if (ModelList.SelectedItem is not string name ||
            MessageBox.Show($"Delete {name}?", "Open Spark", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try { _models.Delete(name); } catch (IOException ex) { ModelText.Text = ex.Message; }
        ShowModels();
    }
}
