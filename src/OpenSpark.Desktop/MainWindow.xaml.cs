using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using OpenSpark.Core;

namespace OpenSpark.Desktop;

public partial class MainWindow : Window
{
    private static readonly (string Title, string Subtitle)[] PageMeta =
    [
        ("Dashboard", "Real-time overview of Open Spark service, events, and protection modules"),
        ("Events", "Audit log recorded by the Open Spark background service"),
        ("Scan & Quarantine", "Multi-engine file scanning with safe SHA-256 verified quarantine"),
        ("Threat Monitor", "Process heuristics and Windows startup persistence review"),
        ("Network & Firewall", "Inspect firewall profiles, rules, active sockets, and DNS cache"),
        ("App Inspector", "Installed applications, Authenticode signatures, and CISA KEV lookup"),
        ("Models", "Manage offline GGUF models with resume and SHA-256 verification"),
        ("AI Assistant", "Private defensive security assistant running on localhost"),
        ("Security Reports", "Generate Markdown incident reports and optional local AI analysis")
    ];

    public MainWindow()
    {
        InitializeComponent();
        PrivilegeBadge.Text = Elevation.IsAdmin ? "Administrator mode" : "Standard user mode";
        Loaded += Refresh;
        ShowModels();
        ShowQuarantine();
    }

    private void NavigateTo(int index)
    {
        if (index < 0 || index >= PageMeta.Length) return;
        Pages.SelectedIndex = index;
        PageTitle.Text = PageMeta[index].Title;
        PageSubtitle.Text = PageMeta[index].Subtitle;

        RadioButton[] nav = [NavDashboard, NavEvents, NavScan, NavThreats, NavNetwork, NavApps, NavModels, NavAssistant, NavReport];
        nav[index].IsChecked = true;
    }

    private void NavClick(object sender, RoutedEventArgs e)
    {
        RadioButton[] nav = [NavDashboard, NavEvents, NavScan, NavThreats, NavNetwork, NavApps, NavModels, NavAssistant, NavReport];
        var idx = Array.IndexOf(nav, sender);
        if (idx >= 0) NavigateTo(idx);
    }

    private void QuickNav(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string s } && int.TryParse(s, out var idx))
            NavigateTo(idx);
    }

    private void ToggleThemeClick(object sender, RoutedEventArgs e)
    {
        if (Application.Current is App app)
        {
            app.ToggleTheme();
            ThemeButton.Content = app.IsDarkTheme ? "Switch to Light mode" : "Switch to Dark mode";
        }
    }

    private async void Refresh(object sender, RoutedEventArgs e)
    {
        try
        {
            var s = JsonSerializer.Deserialize<Status>(await Ask("status"))!;
            var events = JsonSerializer.Deserialize<List<SecurityEvent>>(await Ask("events")) ?? [];

            StatusText.Text = $"Machine: {s.Machine}  ·  Started: {s.StartedUtc.ToLocalTime():g}";
            HeroHeadline.Text = $"Service {s.State}";
            KpiState.Text = s.State;
            KpiMachine.Text = s.Machine;
            KpiEvents.Text = events.Count.ToString();
            KpiModel.Text = _models.Selected ?? "None";
            SidebarServiceState.Text = $"Service: {s.State}";
            SetStatusVisuals("StatusOk", "StatusOkSoft");

            Events.ItemsSource = events;
            RecentPreview.ItemsSource = events.Take(6).Select(ev => $"{ev.Utc.ToLocalTime():g}  [{ev.Level}]  {ev.Message}").ToList();
        }
        catch (Exception ex)
        {
            HeroHeadline.Text = "Service unavailable";
            StatusText.Text = ex.Message;
            KpiState.Text = "Offline";
            KpiEvents.Text = "—";
            SidebarServiceState.Text = "Service: Offline";
            SetStatusVisuals("StatusDanger", "StatusDangerSoft");
            Events.ItemsSource = null;
            RecentPreview.ItemsSource = new[] { "No service connection. Start OpenSpark.Service and press Refresh Service." };
        }
    }

    private void SetStatusVisuals(string colorKey, string softKey)
    {
        if (TryFindResource(colorKey) is Brush fg)
        {
            ServiceDot.Fill = fg;
            HeroIcon.Fill = fg;
            KpiState.Foreground = fg;
        }
        if (TryFindResource(softKey) is Brush bg)
            HeroIconBox.Background = bg;
    }

    private static async Task<string> Ask(string command)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        using var pipe = new NamedPipeClientStream(".", Protocol.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(timeout.Token);
        await pipe.WriteAsync(Encoding.UTF8.GetBytes(command), timeout.Token);
        using var reader = new StreamReader(pipe);
        return await reader.ReadToEndAsync(timeout.Token);
    }
}
