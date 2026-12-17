namespace AntigravityManager;

public sealed record InstanceState(bool Running, int ProcessCount, string Version, bool? Installed)
{
    public string Status => Running
        ? $"运行中 · {ProcessCount} 个进程"
        : Installed switch
        {
            true => "已停止",
            false => "未安装",
            null => "未发现运行进程"
        };
}
