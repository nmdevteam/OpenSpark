using System.Windows;
using System.Windows.Threading;

namespace OpenSpark.Desktop;

public partial class App : Application
{
    private bool _isDark = true;

    public App()
    {
        DispatcherUnhandledException += OnUnhandledException;
    }

    public bool IsDarkTheme => _isDark;

    public void ToggleTheme()
    {
        _isDark = !_isDark;
        var next = new ResourceDictionary
        {
            Source = new Uri(_isDark ? "Themes/DarkTheme.xaml" : "Themes/LightTheme.xaml", UriKind.Relative)
        };
        if (Resources.MergedDictionaries.Count > 0)
            Resources.MergedDictionaries[0] = next;
        else
            Resources.MergedDictionaries.Insert(0, next);
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"Unexpected error:\n{e.Exception.Message}", "Open Spark",
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
