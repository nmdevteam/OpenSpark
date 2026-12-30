using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using OpenSpark.Core;

namespace OpenSpark.Desktop;

public partial class MainWindow : Window
{
    private int _busyCount;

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
        SecurityChipText.Text = Elevation.IsAdmin ? "Admin" : "Standard";
        if (Elevation.IsAdmin && TryFindResource("ChipWarn") is Style warnChip)
            SecurityChip.Style = warnChip;
        Loaded += Refresh;
        ShowModels();
        ShowQuarantine();
    }

    internal void SetBusy(bool busy, string message = "Working...")
    {
        if (busy)
        {
            _busyCount++;
            WorkingText.Text = message;
            WorkingChip.Visibility = Visibility.Visible;
        }
        else
        {
            _busyCount = Math.Max(0, _busyCount - 1);
            if (_busyCount == 0) WorkingChip.Visibility = Visibility.Collapsed;
        }
    }

    private void NavigateTo(int index)
    {
        if (index < 0 || index >= PageMeta.Length) return;
        Pages.SelectedIndex = index;
        PageTitle.Text = PageMeta[index].Title;
        PageSubtitle.Text = PageMeta[index].Subtitle;

        RadioButton[] nav = [NavDashboard, NavEvents, NavScan, NavThreats, NavNetwork, NavApps, NavModels, NavAssistant, NavReport];
        nav[index].IsChecked = true;
        PlayPageTransition();
    }

    private void PlayPageTransition()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease };
        var slide = new DoubleAnimation(10.0, 0.0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease };
        PageHost.BeginAnimation(OpacityProperty, fade);
        PageSlide.BeginAnimation(TranslateTransform.YProperty, slide);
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
            ThemeLabel.Text = app.IsDarkTheme ? "Light mode" : "Dark mode";
            if (TryFindResource(app.IsDarkTheme ? "BxSun" : "BxMoon") is Geometry geo)
                ThemeIcon.Data = geo;
        }
    }

    private async void Refresh(object sender, RoutedEventArgs e)
    {
        SetBusy(true, "Syncing service...");
        try
        {
            var s = JsonSerializer.Deserialize<Status>(await Ask("status"))!;
            var events = JsonSerializer.Deserialize<List<SecurityEvent>>(await Ask("events")) ?? [];

            StatusText.Text = $"Machine: {s.Machine}  ·  Started: {s.StartedUtc.ToLocalTime():g}";
            HeroHeadline.Text = $"Service {s.State}";
            HeroChipText.Text = "PROTECTED";
            ServiceChipText.Text = s.State;
            KpiState.Text = s.State;
            KpiMachine.Text = s.Machine;
            KpiEvents.Text = events.Count.ToString();
            KpiModel.Text = _models.Selected ?? "None";
            SidebarServiceState.Text = $"Service: {s.State}";
            SetStatusVisuals("StatusOk", "StatusOkSoft", "ChipOk");

            Events.ItemsSource = events;
            RecentPreview.ItemsSource = events.Take(6).Select(ev => $"{ev.Utc.ToLocalTime():g}  [{ev.Level}]  {ev.Message}").ToList();
        }
        catch (Exception ex)
        {
            HeroHeadline.Text = "Service unavailable";
            HeroChipText.Text = "OFFLINE";
            ServiceChipText.Text = "Offline";
            StatusText.Text = ex.Message;
            KpiState.Text = "Offline";
            KpiEvents.Text = "—";
            SidebarServiceState.Text = "Service: Offline";
            SetStatusVisuals("StatusDanger", "StatusDangerSoft", "ChipDanger");
            Events.ItemsSource = null;
            RecentPreview.ItemsSource = new[] { "No service connection. Start OpenSpark.Service and press Refresh." };
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetStatusVisuals(string colorKey, string softKey, string chipKey)
    {
        if (TryFindResource(colorKey) is Brush fg)
        {
            ServiceDot.Fill = fg;
            HeaderDot.Fill = fg;
            HeroPulse.Fill = fg;
            HeroIcon.Fill = fg;
            KpiState.Foreground = fg;
        }
        if (TryFindResource(softKey) is Brush bg)
            HeroIconBox.Background = bg;
        if (TryFindResource(chipKey) is Style chipStyle)
        {
            ServiceChip.Style = chipStyle;
            HeroChip.Style = chipStyle;
        }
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
