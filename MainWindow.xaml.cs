using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace AntigravityManager;

public partial class MainWindow : Window
{
    private readonly InstanceCatalog catalog = new();
    private readonly List<InstanceCard> cards = [];
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly Forms.NotifyIcon tray;
    private readonly System.Drawing.Icon trayIcon;
    private readonly SemaphoreSlim refreshGate = new(1, 1);
    private bool exiting;

    public MainWindow()
    {
        InitializeComponent();
        Icon = AppIcon.Presentation ?? Icon;
        Forms.ContextMenuStrip menu = new();
        menu.Items.Add("打开管理器", null, (_, _) => Dispatcher.Invoke(ShowManager));
        menu.Items.Add("退出管理器", null, (_, _) => Dispatcher.Invoke(ExitManager));
        trayIcon = AppIcon.CreateTrayIcon();
        tray = new Forms.NotifyIcon
        {
            Icon = trayIcon,
            Text = "Antigravity Manager",
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowManager);

        SourceInitialized += (_, _) => ((HwndSource)PresentationSource.FromVisual(this)).AddHook(WindowMessage);
        Loaded += MainWindow_Loaded;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) timer.Start();
            else timer.Stop();
        };
        timer.Tick += async (_, _) => await RefreshAsync(probeInstallation: false, wait: false);
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= MainWindow_Loaded;
        try
        {
            foreach (AntigravityInstance instance in catalog.Load())
            {
                InstanceCard card = new(instance);
                card.LaunchRequested += async (_, _) => await OperateAsync(card, "启动中",
                    () => StartAsync(card), "启动请求已提交");
                card.StopRequested += async (_, _) => await OperateAsync(card, "正在关闭",
                    () => InstanceLauncher.StopAsync(instance), "已关闭");
                card.RestartRequested += async (_, _) => await OperateAsync(card, "正在重启", async () =>
                {
                    await InstanceLauncher.StopAsync(instance);
                    await StartAsync(card);
                }, "重启请求已提交");
                card.DetectRequested += async (_, _) => await DetectAsync(card);
                card.UninstallRequested += async (_, _) => await ConfirmUninstallAsync(card);
                cards.Add(card);
                CardsPanel.Children.Add(card);
            }
            await RefreshAsync();
        }
        catch (Exception error)
        {
            FooterText.Text = "初始化失败 · " + ErrorText(error);
        }
    }

    private async Task RefreshAsync(bool probeInstallation = true, bool wait = true, bool probeBusy = false)
    {
        if (exiting) return;
        if (wait) await refreshGate.WaitAsync();
        else if (!refreshGate.Wait(0)) return;
        try
        {
            if (exiting) return;
            var instances = cards.Select(card => card.Instance).ToArray();
            var snapshot = await Task.Run(() => (
                States: instances.Select(catalog.Observe).ToArray(),
                Selections: FlClash.SavedSelections(),
                HasCredential: CredentialStore.Exists(InstanceCatalog.ExtraUser)));
            string? statusError = null;
            for (int index = 0; index < cards.Count; index++)
            {
                InstanceCard card = cards[index];
                InstanceState state = snapshot.States[index];
                if (probeInstallation && (probeBusy || !card.Busy) && !state.Running &&
                    card.Instance.RunAsUser is not null && snapshot.HasCredential)
                {
                    try
                    {
                        state = state with { Installed = await InstanceLauncher.IsExtraInstalledAsync(card.Instance) };
                    }
                    catch (Exception error)
                    {
                        statusError = ErrorText(error);
                    }
                }
                card.Update(state, snapshot.HasCredential,
                    snapshot.Selections.GetValueOrDefault(card.Instance.ProxyGroup));
            }
            SubtitleText.Text = $"运行中 {snapshot.States.Count(state => state.Running)} / {cards.Count}";
            CredentialText.Text = snapshot.HasCredential ? "额外实例凭据已保存" : "额外实例未保存 Windows 凭据";
            if (statusError is not null) FooterText.Text = "额外实例状态检查失败 · " + statusError;
        }
        catch (Exception error)
        {
            FooterText.Text = "刷新失败 · " + ErrorText(error);
        }
        finally
        {
            refreshGate.Release();
        }
    }

    private static Task StartAsync(InstanceCard card) => Task.Run(() => InstanceLauncher.Launch(card.Instance));

    private async Task OperateAsync(InstanceCard card, string status, Func<Task> action, string message) =>
        await OperateAsync(card, status, async () =>
        {
            await action();
            return message;
        });

    private async Task OperateAsync(InstanceCard card, string status, Func<Task<string>> action)
    {
        if (card.Busy) return;
        card.SetOperation(status);
        UpdateToolbar();
        FooterText.Text = $"{card.Instance.Name} · {status}";
        try
        {
            FooterText.Text = $"{card.Instance.Name} · {await action()}";
        }
        catch (Exception error)
        {
            FooterText.Text = $"{card.Instance.Name} · {ErrorText(error)}";
        }
        finally
        {
            await RefreshAsync(probeBusy: true);
            card.SetOperation(null);
            UpdateToolbar();
        }
    }

    private async Task ConfirmUninstallAsync(InstanceCard card)
    {
        if (card.Busy || card.Detecting || card.Instance.RunAsUser is not string user) return;
        if (MessageBox.Show(this,
                "如果 Antigravity_extra 仍已安装，将关闭它并运行官方卸载程序。随后清除管理器保存的额外实例凭据，并在当前覆写脚本包含额外代理规则时备份脚本并禁用规则。\n\n"
                + "管理器保留额外 Windows 账号及用户资料。若修改了覆写脚本，请在 FlClash 重新应用配置。\n\n继续卸载或清理？",
                "卸载或清理 Antigravity_extra", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                MessageBoxResult.No) != MessageBoxResult.Yes) return;

        bool waitingForReapply = card.Exit.Contains("等待重新应用", StringComparison.Ordinal);
        await OperateAsync(card, "正在卸载或清理", async () =>
        {
            string? script = await Task.Run(() => FlClash.FindOverrideScript(card.Instance.InstallPath));
            await InstanceLauncher.UninstallExtraAsync(card.Instance);
            await refreshGate.WaitAsync();
            try
            {
                card.Update(new InstanceState(false, 0, "—", false), true, null);
            }
            finally
            {
                refreshGate.Release();
            }
            try
            {
                bool changed = await Task.Run(() => FlClash.DisableExtra(script, card.Instance.InstallPath));
                if (changed)
                {
                    waitingForReapply = true;
                    card.Exit = "等待重新应用 FlClash 配置";
                }
                await Task.Run(() => CredentialStore.Delete(user));
                card.Exit = waitingForReapply ? "等待重新应用 FlClash 配置" : "未检测";
                return waitingForReapply ? "已完成。请在 FlClash 重新应用当前配置。" : "已完成卸载和凭据清理。";
            }
            catch (Exception error)
            {
                throw new InvalidOperationException("应用已卸载，清理尚未完成。可重试「清理」。" + ErrorText(error), error);
            }
        });
    }

    private async Task DetectAsync(InstanceCard card)
    {
        if (card.Detecting || card.Busy) return;
        card.SetDetecting(true);
        card.Exit = "检测中";
        UpdateToolbar();
        try
        {
            card.Exit = await FlClash.CheckExitAsync(card.Instance.ProxyPort);
        }
        catch (Exception error)
        {
            card.Exit = ErrorText(error);
        }
        finally
        {
            card.SetDetecting(false);
            UpdateToolbar();
        }
    }

    private void UpdateToolbar()
    {
        DetectAllButton.IsEnabled = cards.Any(card => !card.Detecting && !card.Busy);
        CredentialButton.IsEnabled = cards.All(card => card.Instance.RunAsUser is null || !card.Busy);
    }

    private async void DetectAll_Click(object sender, RoutedEventArgs e) => await Task.WhenAll(cards.Select(DetectAsync));
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async void Credential_Click(object sender, RoutedEventArgs e)
    {
        PasswordDialog dialog = new() { Owner = this };
        if (dialog.ShowDialog() == true) await RefreshAsync();
    }

    private void Shortcut_Click(object sender, RoutedEventArgs e)
    {
        object? shell = null;
        object? shortcut = null;
        try
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell", true)!;
            shell = Activator.CreateInstance(shellType)!;
            string target = Path.Combine(AppContext.BaseDirectory, "AntigravityManager.exe");
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "Antigravity Manager.lnk");
            dynamic link = ((dynamic)shell).CreateShortcut(path);
            shortcut = link;
            link.TargetPath = target;
            link.WorkingDirectory = AppContext.BaseDirectory;
            link.Description = "管理 Antigravity 与 Antigravity_extra";
            link.Save();
            FooterText.Text = "桌面快捷方式已创建";
        }
        catch (Exception error)
        {
            FooterText.Text = "创建快捷方式失败 · " + ErrorText(error);
        }
        finally
        {
            if (shortcut is not null) Marshal.FinalReleaseComObject(shortcut);
            if (shell is not null) Marshal.FinalReleaseComObject(shell);
        }
    }

    private void ShowManager()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitManager()
    {
        if (cards.Any(card => card.Busy))
        {
            ShowManager();
            FooterText.Text = "请等待当前实例操作完成";
            return;
        }
        exiting = true;
        Application.Current.Shutdown();
    }

    private IntPtr WindowMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != NativeMethods.ShowManagerMessage) return IntPtr.Zero;
        handled = true;
        ShowManager();
        return IntPtr.Zero;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (exiting) return;
        e.Cancel = true;
        Hide();
    }

    protected override void OnClosed(EventArgs e)
    {
        timer.Stop();
        tray.Visible = false;
        tray.ContextMenuStrip?.Dispose();
        tray.Dispose();
        trayIcon.Dispose();
        base.OnClosed(e);
    }

    internal static string ErrorText(Exception exception) => exception switch
    {
        Win32Exception { NativeErrorCode: 1326 } =>
            $"Windows 错误 1326 · 请检查本地账号 {InstanceCatalog.ExtraUser} 的密码，并重新保存凭据。",
        Win32Exception error => $"Windows 错误 {error.NativeErrorCode} · {error.Message}",
        _ => exception.Message
    };
}
