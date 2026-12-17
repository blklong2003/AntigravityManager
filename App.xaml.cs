using System.Diagnostics;
using System.IO;
using System.Windows;

namespace AntigravityManager;

public partial class App : Application
{
    private Mutex? managerMutex;

    protected override async void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        if (args.Args.Length == 2 && args.Args[0] == "--extra-instance")
        {
            int result;
            try
            {
                result = await RunExtraActionAsync(args.Args[1]);
            }
            catch (Exception)
            {
                result = 3;
            }
            Shutdown(result);
            return;
        }

        managerMutex = new Mutex(true, @"Local\AntigravityManager", out bool first);
        if (!first)
        {
            NativeMethods.PostMessage(new IntPtr(0xffff), NativeMethods.ShowManagerMessage, IntPtr.Zero, IntPtr.Zero);
            Shutdown();
            return;
        }
        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs args)
    {
        managerMutex?.Dispose();
        base.OnExit(args);
    }

    private static async Task<int> RunExtraActionAsync(string action)
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        if (!string.Equals(identity.Name, $@"{Environment.MachineName}\{InstanceCatalog.ExtraUser}",
                StringComparison.OrdinalIgnoreCase))
            return 3;
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        AntigravityInstance instance = new("Antigravity_extra", "额外实例", InstanceCatalog.ExtraUser,
            InstanceCatalog.InstallIn(localAppData), 17894, "Antigravity_extra", null);
        if (action == "status") return File.Exists(Path.Combine(instance.InstallPath, "Antigravity.exe")) ? 0 : 1;
        if (action == "stop") return await InstanceLauncher.CloseInstanceAsync(instance) ? 0 : 1;
        if (action != "uninstall") return 3;
        string application = Path.Combine(instance.InstallPath, "Antigravity.exe");
        if (!File.Exists(application)) return 0;
        string uninstaller = Path.Combine(instance.InstallPath, "Uninstall Antigravity.exe");
        if (!File.Exists(uninstaller)) return 2;
        using Process process = InstanceLauncher.Start(instance, uninstaller, instance.InstallPath);
        await process.WaitForExitAsync();
        for (int attempt = 0; attempt < 12 && File.Exists(application); attempt++)
            await Task.Delay(500);
        return File.Exists(application) ? 1 : 0;
    }
}
