using System.Windows;
using System.Windows.Media;

namespace AntigravityManager;

public partial class InstanceCard : UserControl
{
    internal InstanceCard(AntigravityInstance instance)
    {
        InitializeComponent();
        Instance = instance;
        TitleText.Text = instance.Name;
        PathText.Text = instance.InstallPath;
        ProxyText.Text = $"{instance.ProxyGroup}  ·  127.0.0.1:{instance.ProxyPort}";
        Exit = "未检测";
        UninstallButton.Visibility = instance.RunAsUser is null ? Visibility.Collapsed : Visibility.Visible;
    }

    internal AntigravityInstance Instance { get; }
    internal InstanceState? State { get; private set; }
    internal bool Busy { get; private set; }
    internal bool Detecting { get; private set; }
    private string? operation;
    private bool hasCredential;
    private string exit = "未检测";
    internal string Exit { get => exit; set => ExitText.Text = "入口公网出口  " + (exit = value); }

    internal event EventHandler? LaunchRequested;
    internal event EventHandler? StopRequested;
    internal event EventHandler? RestartRequested;
    internal event EventHandler? DetectRequested;
    internal event EventHandler? UninstallRequested;

    internal void Update(InstanceState state, bool credential, string? node)
    {
        State = state;
        hasCredential = credential;
        DetailsText.Text = $"{Instance.Role}  ·  Windows 用户 {Instance.User}  ·  版本 {state.Version}";
        NodeText.Text = "FlClash 已保存选择  " + (node ?? "未读到");
        Render();
    }

    internal void SetOperation(string? status)
    {
        operation = status;
        Busy = status is not null;
        Render();
    }

    internal void SetDetecting(bool detecting)
    {
        Detecting = detecting;
        Render();
    }

    private void Render()
    {
        bool running = State?.Running == true;
        bool ready = State is not null && (Instance.RunAsUser is null || hasCredential);
        StatusText.Text = operation ?? State?.Status ?? "查询中";
        StatusBadge.Background = running
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(221, 244, 230))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(237, 241, 247));
        LaunchButton.IsEnabled = ready && !Busy && !running && State?.Installed != false;
        StopButton.IsEnabled = ready && !Busy && running;
        RestartButton.IsEnabled = StopButton.IsEnabled;
        DetectButton.IsEnabled = !Busy && !Detecting;
        UninstallButton.Content = State?.Installed == false ? "清理" : "卸载";
        UninstallButton.IsEnabled = ready && !Busy && !Detecting;
    }

    private void Launch_Click(object sender, RoutedEventArgs e) => LaunchRequested?.Invoke(this, EventArgs.Empty);
    private void Stop_Click(object sender, RoutedEventArgs e) => StopRequested?.Invoke(this, EventArgs.Empty);
    private void Restart_Click(object sender, RoutedEventArgs e) => RestartRequested?.Invoke(this, EventArgs.Empty);
    private void Detect_Click(object sender, RoutedEventArgs e) => DetectRequested?.Invoke(this, EventArgs.Empty);
    private void Uninstall_Click(object sender, RoutedEventArgs e) => UninstallRequested?.Invoke(this, EventArgs.Empty);
}
