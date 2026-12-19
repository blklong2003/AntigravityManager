using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace AntigravityManager;

internal sealed class InstanceCatalog
{
    internal const string ExtraUser = "antigravityb";
    internal static string InstallIn(string localAppData) => Path.Combine(localAppData, "Programs", "antigravity");

    public List<AntigravityInstance> Load()
    {
        string primaryInstall = InstallIn(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        string extraInstall = InstallIn(FindExtraLocalAppData());

        return
        [
            new AntigravityInstance(
                "Antigravity", "主实例", Environment.UserName,
                primaryInstall, 17893, "Antigravity", null),
            new AntigravityInstance(
                "Antigravity_extra", "额外实例", ExtraUser,
                extraInstall, 17894, "Antigravity_extra", ExtraUser)
        ];
    }

    private static string FindExtraLocalAppData()
    {
        string? profile = null;
        try
        {
            NTAccount account = new(Environment.MachineName, ExtraUser);
            string sid = account.Translate(typeof(SecurityIdentifier)).Value;
            profile = Registry.GetValue(
                $@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\{sid}",
                "ProfileImagePath", null) as string;
        }
        catch (IdentityNotMappedException)
        {
        }
        profile ??= Path.Combine(
            Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!, ExtraUser);
        return Path.Combine(profile, "AppData", "Local");
    }

    public InstanceState Observe(AntigravityInstance instance)
    {
        List<Process> processes = FindProcesses(instance);
        try
        {
            bool running = processes.Count > 0;
            bool? installed = running || IsInstalledIn(instance.InstallPath)
                ? true : instance.RunAsUser is null ? false : null;
            string version = "—";
            try
            {
                version = FileVersionInfo.GetVersionInfo(Path.Combine(instance.InstallPath, "Antigravity.exe"))
                    .ProductVersion ?? version;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
            }
            return new InstanceState(running, processes.Count, version, installed);
        }
        finally
        {
            processes.ForEach(process => process.Dispose());
        }
    }

    internal static bool IsInstalledIn(string installPath) =>
        File.Exists(Path.Combine(installPath, "Antigravity.exe"));

    public static List<Process> FindProcesses(AntigravityInstance instance)
    {
        using Process current = Process.GetCurrentProcess();
        string[] executables = ["Antigravity", "language_server", "agy-desktop-helper", "agy-desktop-rtc"];
        List<Process> matches = [];
        foreach (string executable in executables)
        {
            string expectedPath = executable == "Antigravity"
                ? Path.Combine(instance.InstallPath, executable + ".exe")
                : Path.Combine(instance.InstallPath, "resources", "bin", executable + ".exe");
            foreach (Process process in Process.GetProcessesByName(executable))
            {
                bool match = false;
                try
                {
                    match = process.SessionId == current.SessionId &&
                        string.Equals(QueryProcessPath(process.Id), expectedPath, StringComparison.OrdinalIgnoreCase);
                    if (match) matches.Add(process);
                }
                catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                }
                finally
                {
                    if (!match) process.Dispose();
                }
            }
        }
        return matches;
    }

    private static string? QueryProcessPath(int processId)
    {
        IntPtr handle = NativeMethods.OpenProcess(0x1000, false, processId);
        if (handle == IntPtr.Zero)
        {
            return null;
        }
        try
        {
            uint size = 2048;
            StringBuilder buffer = new((int)size);
            return NativeMethods.QueryFullProcessImageName(handle, 0, buffer, ref size)
                ? buffer.ToString()
                : null;
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }
}

public sealed record AntigravityInstance(
    string Name,
    string Role,
    string User,
    string InstallPath,
    int ProxyPort,
    string ProxyGroup,
    string? RunAsUser);
