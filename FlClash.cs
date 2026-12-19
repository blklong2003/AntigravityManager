using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text.Json;

namespace AntigravityManager;

internal static partial class FlClash
{
    private static string DirectoryPath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "com.follow", "clash");

    internal static void UseDataDirectory(string directory)
    {
        DirectoryPath = directory;
    }

    public static async Task<string> CheckExitAsync(int port)
    {
        try
        {
            using HttpClient client = new(new HttpClientHandler
            {
                Proxy = new WebProxy($"http://127.0.0.1:{port}", false),
                UseProxy = true,
                AllowAutoRedirect = false
            }) { Timeout = TimeSpan.FromSeconds(8) };
            string body = await client.GetStringAsync("https://www.cloudflare.com/cdn-cgi/trace");
            string[] lines = body.Split('\n', StringSplitOptions.TrimEntries);
            string? ip = lines.FirstOrDefault(line => line.StartsWith("ip=", StringComparison.Ordinal))?[3..];
            string? country = lines.FirstOrDefault(line => line.StartsWith("loc=", StringComparison.Ordinal))?[4..];
            return IPAddress.TryParse(ip, out IPAddress? address)
                ? $"{address} · {country ?? "地区未知"} · {DateTime.Now:HH:mm}"
                : "检测页未返回有效 IP";
        }
        catch (TaskCanceledException)
        {
            return "检测超时";
        }
        catch (HttpRequestException)
        {
            return $"检测失败，请检查 FlClash 入口 {port}";
        }
    }

    public static Dictionary<string, string> SavedSelections()
    {
        if (!Directory.Exists(DirectoryPath)) return [];
        try
        {
            string? data = ReadProfileField("selected_map");
            return data is null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(data,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException
            or InvalidOperationException or KeyNotFoundException or System.Security.SecurityException)
        {
            return [];
        }
    }

    public static string? FindOverrideScript(string extraInstall)
    {
        if (!Directory.Exists(DirectoryPath)) return null;
        string? id = ReadProfileField("script_id");
        if (string.IsNullOrWhiteSpace(id)) return null;
        if (!long.TryParse(id, out long scriptId) || scriptId <= 0)
            throw new InvalidOperationException("FlClash 当前配置的覆写脚本编号无法识别。");
        try
        {
            string path = Path.Combine(DirectoryPath, "scripts", $"{scriptId}.js");
            string content = File.ReadAllText(path);
            if (ExtraPathSetting().Match(content).Groups["path"].Length == 0) return null;
            ValidateOverride(content, extraInstall);
            return path;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    public static bool DisableExtra(string? path, string extraInstall)
    {
        if (path is null) return false;
        string content = File.ReadAllText(path);
        Match setting = ValidateOverride(content, extraInstall);
        if (setting.Groups["path"].Length == 0) return false;

        string temporary = path + $".{Guid.NewGuid():N}.tmp";
        string backup = path + $".antigravity-extra-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bak";
        try
        {
            Group value = setting.Groups["path"];
            File.WriteAllText(temporary, content.Remove(value.Index, value.Length));
            File.Replace(temporary, path, backup);
            return true;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static Match ValidateOverride(string content, string extraInstall)
    {
        MatchCollection settings = ExtraPathSetting().Matches(content);
        if (settings.Count != 1 ||
            !content.Contains("function applyAntigravityPolicy(config)", StringComparison.Ordinal) ||
            !content.Contains("Antigravity_extra", StringComparison.Ordinal))
            throw new InvalidOperationException("FlClash 覆写脚本格式与管理器预期不符。");
        Match setting = settings[0];
        string configured = setting.Groups["path"].Value;
        if (configured.Length != 0 && !configured.Equals(extraInstall, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("FlClash 额外实例目录与管理器记录不一致。");
        return setting;
    }

    [GeneratedRegex(@"(?m)^[ \t]*const[ \t]+ANTIGRAVITY_EXTRA_INSTALL_DIR[ \t]*=[ \t]*String\.raw`(?<path>[^`\r\n]*)`")]
    private static partial Regex ExtraPathSetting();

    private static string? ReadProfileField(string field)
    {
        if (field is not ("selected_map" or "script_id"))
            throw new ArgumentException("不支持的配置字段。", nameof(field));
        using JsonDocument prefs = JsonDocument.Parse(File.ReadAllText(Path.Combine(DirectoryPath, "shared_preferences.json")));
        using JsonDocument config = JsonDocument.Parse(prefs.RootElement.GetProperty("flutter.config").GetString() ?? "{}");
        long profile = config.RootElement.GetProperty("currentProfileId").GetInt64();
        int status = sqlite3_open_v2(Path.Combine(DirectoryPath, "database.sqlite").Replace('\\', '/'), out IntPtr db, 1, IntPtr.Zero);
        if (status != 0)
        {
            sqlite3_close(db);
            throw new IOException("无法以只读模式打开 FlClash 数据库。");
        }
        try
        {
            sqlite3_busy_timeout(db, 300);
            string? value = null;
            int result = 0;
            SqliteResult onRow = (_, count, values, _) =>
            {
                if (count == 1 && Marshal.ReadIntPtr(values) != IntPtr.Zero)
                    value = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(values));
                return 0;
            };
            result = sqlite3_exec(db, FormattableString.Invariant($"SELECT {field} FROM profiles WHERE id={profile}"),
                onRow, IntPtr.Zero, IntPtr.Zero);
            if (result != 0)
                throw new IOException("无法读取 FlClash 当前配置。");
            return value;
        }
        finally
        {
            sqlite3_close(db);
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int SqliteResult(IntPtr state, int count, IntPtr values, IntPtr columns);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out IntPtr db, int flags, IntPtr vfs);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_busy_timeout(IntPtr db, int milliseconds);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_exec(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql,
        SqliteResult callback, IntPtr data, IntPtr error);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_close(IntPtr db);
}
