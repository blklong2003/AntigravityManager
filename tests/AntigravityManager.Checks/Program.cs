using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using AntigravityManager;

internal static class Program
{
    private const long ProfileId = 42;
    private const long ScriptId = 99;
    private const string ExtraInstall = @"C:\Users\antigravityb\AppData\Local\Programs\antigravity";

    [STAThread]
    private static int Main()
    {
        string root = Path.Combine(Path.GetTempPath(), $"AntigravityManager-Checks-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var checks = new (string Name, Action Run)[]
            {
                ("saved selections", () => SavedSelections(root)),
                ("missing FlClash data", () => MissingData(Path.Combine(root, "absent"))),
                ("invalid selections", () => InvalidSelections(root)),
                ("override cleanup", () => OverrideCleanup(root)),
                ("override validation", () => OverrideValidation(root)),
                ("missing override", () => MissingOverride(root)),
                ("installation detection", InstallationDetection),
                ("cleanup button states", CleanupButtonStates),
                ("icon handles", IconHandles)
            };
            foreach (var check in checks)
            {
                check.Run();
                Console.WriteLine($"PASS {check.Name}");
            }
            return 0;
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            FlClash.UseDataDirectory(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "com.follow", "clash"));
        }
    }

    private static string NewFixture(string root, string subfolder, long scriptId, string selectedMap)
    {
        string directory = Path.Combine(root, subfolder);
        Directory.CreateDirectory(Path.Combine(directory, "scripts"));
        string preferences = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["flutter.config"] = JsonSerializer.Serialize(new { currentProfileId = ProfileId })
        });
        File.WriteAllText(Path.Combine(directory, "shared_preferences.json"), preferences);
        Execute(Path.Combine(directory, "database.sqlite"),
            $"CREATE TABLE profiles (id INTEGER PRIMARY KEY, script_id INTEGER, selected_map TEXT);"
            + $" INSERT INTO profiles VALUES ({ProfileId}, {scriptId}, '{selectedMap}');"
            + $" INSERT INTO profiles VALUES ({ProfileId + 1}, NULL, '{{\"Antigravity\":\"Wrong profile\"}}');");
        FlClash.UseDataDirectory(directory);
        return directory;
    }

    private static string ScriptFixture(string? path = ExtraInstall)
    {
        string setting = path is null ? "" : path;
        return $$"""
            // 示例中文注释
            const ANTIGRAVITY_EXTRA_INSTALL_DIR = String.raw`{{setting}}`
            function applyAntigravityPolicy(config) {
              // Antigravity_extra
            }
            """;
    }

    private static void SavedSelections(string root)
    {
        NewFixture(root, "selections", 0, """{"Antigravity":"🇯🇵 日本家宽 01","antigravity_extra":"🇺🇸 美国家宽"}""");
        var selected = FlClash.SavedSelections();
        Require(selected["Antigravity"] == "🇯🇵 日本家宽 01", "Primary node was not read.");
        Require(selected["antigravity_extra"] == "🇺🇸 美国家宽", "Extra node lookup should ignore key case.");
        Require(selected.Count == 2, "Other profiles or fields leaked into selections.");
    }

    private static void MissingData(string absent)
    {
        FlClash.UseDataDirectory(absent);
        Require(FlClash.SavedSelections().Count == 0, "Missing data should yield no selections.");
        Require(FlClash.FindOverrideScript(ExtraInstall) is null, "Missing FlClash data should not block cleanup.");
        Require(!FlClash.DisableExtra(null, ExtraInstall), "A missing script reference should be a no-op.");
    }

    private static void InvalidSelections(string root)
    {
        string directory = NewFixture(root, "invalid", 0, "not-json");
        Require(FlClash.SavedSelections().Count == 0, "Malformed selections should not crash polling.");
        Execute(Path.Combine(directory, "database.sqlite"), "UPDATE profiles SET selected_map=NULL WHERE id=42;");
        Require(FlClash.SavedSelections().Count == 0, "A NULL value should not crash polling.");
    }

    private static void OverrideCleanup(string root)
    {
        string directory = NewFixture(root, "cleanup", ScriptId, "{}");
        string path = Path.Combine(directory, "scripts", $"{ScriptId}.js");
        string original = ScriptFixture();
        File.WriteAllText(path, original);

        Require(FlClash.FindOverrideScript(ExtraInstall) == path, "Bound override was not found.");
        Require(FlClash.DisableExtra(path, ExtraInstall), "First cleanup should remove the path.");
        string cleaned = File.ReadAllText(path);
        Require(!cleaned.Contains(ExtraInstall, StringComparison.Ordinal), "Cleaned script retained the install path.");
        Require(cleaned.Contains("function applyAntigravityPolicy(config)", StringComparison.Ordinal), "Cleanup changed code outside the binding.");
        Require(cleaned.Contains("// Antigravity_extra", StringComparison.Ordinal), "Cleanup changed unrelated text.");
        string backup = Directory.GetFiles(Path.Combine(directory, "scripts"), "*.bak").Single();
        Require(File.ReadAllText(backup) == original, "Backup did not preserve the original script.");
        Require(FlClash.FindOverrideScript(ExtraInstall) is null, "Disabled override should be a no-op.");
        Require(!FlClash.DisableExtra(path, ExtraInstall), "Second cleanup should be idempotent.");
        Require(File.ReadAllText(path) == cleaned, "Second cleanup changed the script.");
        Require(FlClash.DisableExtra(null, ExtraInstall) == false, "Null reference should be a no-op.");

        string noBinding = ScriptFixture(null);
        File.WriteAllText(path, noBinding);
        Require(FlClash.FindOverrideScript(ExtraInstall) is null, "Unbound script should not require validation.");
        Require(!FlClash.DisableExtra(path, ExtraInstall), "Unbound script should not be backed up or modified.");
        Require(File.ReadAllText(path) == noBinding, "Unbound script changed.");
        Require(Directory.GetFiles(Path.Combine(directory, "scripts"), "*.bak").Length == 1, "Unexpected backup was created.");
    }

    private static void OverrideValidation(string root)
    {
        string directory = NewFixture(root, "validation", ScriptId, "{}");
        string path = Path.Combine(directory, "scripts", $"{ScriptId}.js");
        string otherPath = ScriptFixture(@"C:\Users\other\AppData\Local\Programs\antigravity");
        File.WriteAllText(path, otherPath);
        RequireThrows<InvalidOperationException>(() => FlClash.FindOverrideScript(ExtraInstall), "Wrong installation path must be rejected.");
        RequireThrows<InvalidOperationException>(() => FlClash.DisableExtra(path, ExtraInstall), "Wrong installation path must not be modified.");
        Require(File.ReadAllText(path) == otherPath, "Validation failure changed the script.");

        string malformed = ScriptFixture().Replace("function applyAntigravityPolicy(config)", "function changed(config)");
        File.WriteAllText(path, malformed);
        RequireThrows<InvalidOperationException>(() => FlClash.FindOverrideScript(ExtraInstall), "Unsupported script shape must be rejected.");
        RequireThrows<InvalidOperationException>(() => FlClash.DisableExtra(path, ExtraInstall), "Unsupported script must not be modified.");
        Require(File.ReadAllText(path) == malformed, "Unsupported script changed.");
        Require(Directory.GetFiles(Path.Combine(directory, "scripts"), "*.bak").Length == 0, "Failed validation created a backup.");
    }

    private static void MissingOverride(string root)
    {
        string directory = NewFixture(root, "missing-script", ScriptId, "{}");
        Require(FlClash.FindOverrideScript(ExtraInstall) is null, "Deleted script should not block uninstall.");
        Require(!FlClash.DisableExtra(FlClash.FindOverrideScript(ExtraInstall), ExtraInstall), "Missing script cleanup should be a no-op.");
        Require(Directory.GetFileSystemEntries(directory, "*.bak", SearchOption.AllDirectories).Length == 0, "Missing script cleanup created files.");
    }

    private static void InstallationDetection()
    {
        string install = Path.Combine(Path.GetTempPath(), $"AntigravityManager-Checks-{Guid.NewGuid():N}");
        var catalog = new InstanceCatalog();
        var extra = new AntigravityInstance("Antigravity_extra", "额外实例", InstanceCatalog.ExtraUser,
            install, 17894, "Antigravity_extra", InstanceCatalog.ExtraUser);
        var primary = extra with { Name = "Antigravity", RunAsUser = null };
        try
        {
            Require(!InstanceCatalog.IsInstalledIn(install), "Missing executable reported installed.");
            Require(catalog.Observe(extra).Installed is null, "Unreadable extra installation should be unknown.");
            Require(catalog.Observe(primary).Installed is false, "Missing primary installation should be false.");
            Directory.CreateDirectory(install);
            File.WriteAllBytes(Path.Combine(install, "Antigravity.exe"), []);
            Require(catalog.Observe(extra).Installed is true, "Installed extra executable was not recognized.");
            File.Delete(Path.Combine(install, "Antigravity.exe"));
            Require(catalog.Observe(extra).Installed is null, "Deleted executable must not use a stale installed state.");
            Require(catalog.Observe(primary).Installed is false, "Deleted primary executable was still reported installed.");
        }
        finally
        {
            if (Directory.Exists(install)) Directory.Delete(install, recursive: true);
        }
    }

    private static void CleanupButtonStates()
    {
        var extra = new AntigravityInstance("Antigravity_extra", "额外实例", InstanceCatalog.ExtraUser,
            ExtraInstall, 17894, "Antigravity_extra", InstanceCatalog.ExtraUser);
        var primary = extra with { Name = "Antigravity", RunAsUser = null };
        var card = new InstanceCard(extra);
        Require(card.UninstallButton.Visibility == System.Windows.Visibility.Visible, "Extra card should expose cleanup.");
        Require(new InstanceCard(primary).UninstallButton.Visibility == System.Windows.Visibility.Collapsed, "Primary card should not expose uninstall.");
        card.Update(new InstanceState(false, 0, "—", false), credential: false, node: null);
        Require(!card.UninstallButton.IsEnabled, "Cleanup should be disabled without credentials.");
        Require((string)card.UninstallButton.Content == "清理", "Uninstalled instance should show cleanup.");
        card.Update(new InstanceState(false, 0, "—", false), credential: true, node: null);
        Require(card.UninstallButton.IsEnabled, "Saved credentials must remain cleanable after uninstall.");
        Require(!card.LaunchButton.IsEnabled, "An uninstalled instance must not be launched.");
        card.Update(new InstanceState(false, 0, "—", true), credential: true, node: null);
        Require((string)card.UninstallButton.Content == "卸载", "Installed instance should show uninstall.");
    }

    private static void IconHandles()
    {
        using var tray = AppIcon.CreateTrayIcon();
        using var trayBitmap = tray.ToBitmap();
        Require(trayBitmap.Width > 0 && trayBitmap.Height > 0, "Tray icon was invalid after its source handle was released.");
        using var application = AppIcon.WindowsForms.ToBitmap();
        Require(application.Width > 0 && application.Height > 0, "Application icon handle was invalid.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void RequireThrows<T>(Action action, string message) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        throw new InvalidOperationException(message);
    }

    private static void Execute(string databasePath, string sql)
    {
        int status = sqlite3_open_v2(databasePath, out IntPtr database, 6, IntPtr.Zero);
        if (status != 0) throw new IOException($"Could not create test database ({status}).");
        try
        {
            status = sqlite3_exec(database, sql, IntPtr.Zero, IntPtr.Zero, out IntPtr message);
            if (status != 0)
            {
                string detail = Marshal.PtrToStringUTF8(message) ?? status.ToString();
                sqlite3_free(message);
                throw new IOException(detail);
            }
        }
        finally
        {
            sqlite3_close(database);
        }
    }

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        out IntPtr database, int flags, IntPtr vfs);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_exec(IntPtr database, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql,
        IntPtr callback, IntPtr argument, out IntPtr message);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void sqlite3_free(IntPtr message);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_close(IntPtr database);
}
