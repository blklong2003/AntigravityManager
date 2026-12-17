using System.Diagnostics;
using System.IO;

namespace AntigravityManager;

internal static class InstanceLauncher
{
    public static void Launch(AntigravityInstance instance)
    {
        using Process process = Start(instance, Path.Combine(instance.InstallPath, "Antigravity.exe"), instance.InstallPath);
    }

    internal static Process Start(AntigravityInstance instance, string executable, string directory,
        params string[] arguments)
    {
        ProcessStartInfo startInfo = new(executable)
        {
            WorkingDirectory = directory,
            UseShellExecute = false
        };
        foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);
        if (instance.RunAsUser is null)
            return Process.Start(startInfo) ?? throw new InvalidOperationException("Windows 未返回进程。");

        using var password = CredentialStore.Read(instance.RunAsUser)
            ?? throw new InvalidOperationException("尚未保存额外实例的 Windows 凭据。");
        startInfo.UserName = instance.RunAsUser;
        startInfo.Domain = Environment.MachineName;
        startInfo.Password = password;
        startInfo.LoadUserProfile = true;
        return Process.Start(startInfo) ?? throw new InvalidOperationException("Windows 未返回进程。");
    }

    public static async Task StopAsync(AntigravityInstance instance)
    {
        if (instance.RunAsUser is null)
        {
            if (await CloseInstanceAsync(instance)) return;
        }
        else if (await RunForExtraUserAsync(instance, "stop") == 0)
        {
            return;
        }
        throw new InvalidOperationException("实例仍在运行。请检查 Antigravity 窗口是否在等待保存或确认，再重试。");
    }

    public static async Task UninstallExtraAsync(AntigravityInstance instance)
    {
        if (instance.RunAsUser is null) throw new InvalidOperationException("请选择额外实例。");
        await StopAsync(instance);
        int result = await RunForExtraUserAsync(instance, "uninstall");
        if (result == 2)
            throw new InvalidOperationException("找不到额外实例的官方卸载程序。请在该 Windows 账号中检查安装。");
        if (result != 0)
            throw new InvalidOperationException("额外实例仍已安装。请确认已完成官方卸载向导，再重试。");
    }

    public static async Task<bool> IsExtraInstalledAsync(AntigravityInstance instance) =>
        await RunForExtraUserAsync(instance, "status") == 0;

    private static async Task<int> RunForExtraUserAsync(AntigravityInstance instance, string action)
    {
        string executable = Path.Combine(AppContext.BaseDirectory, "AntigravityManager.exe");
        using Process helper = Start(instance, executable, AppContext.BaseDirectory, "--extra-instance", action);
        try
        {
            using CancellationTokenSource timeout = new(action == "uninstall"
                ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(20));
            await helper.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("额外实例操作超时，请检查 Windows 用户配置和 Antigravity 窗口。");
        }
        if (helper.ExitCode is not (0 or 1 or 2))
            throw new InvalidOperationException($"额外实例操作未执行（退出码 {helper.ExitCode}）。请检查管理器目录和 Windows 凭据。");
        return helper.ExitCode;
    }

    internal static async Task<bool> CloseInstanceAsync(AntigravityInstance instance)
    {
        List<Process> running = InstanceCatalog.FindProcesses(instance);
        try
        {
            foreach (Process process in running)
            {
                try
                {
                    if (!process.HasExited) process.CloseMainWindow();
                }
                catch (InvalidOperationException)
                {
                }
            }
            for (int attempt = 0; attempt < 20; attempt++)
            {
                List<Process> remaining = InstanceCatalog.FindProcesses(instance);
                bool stopped = remaining.Count == 0;
                remaining.ForEach(process => process.Dispose());
                if (stopped) return true;
                await Task.Delay(500);
            }
            return false;
        }
        finally
        {
            running.ForEach(process => process.Dispose());
        }
    }
}
