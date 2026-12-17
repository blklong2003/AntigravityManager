# Antigravity Manager

![应用图标](Assets/AppIcon-preview.png)

用于在同一台 Windows 电脑上管理两个 Google Antigravity 实例。主实例用当前 Windows 用户运行，额外实例用独立的本地 Windows 账户运行。两个实例各自登录 Google 账号，并可以通过 FlClash 选择不同的代理出口。

这是独立项目，与 Google 和 FlClash 无隶属关系。Antigravity 和 FlClash 需要自行安装。

## 构建和启动

使用 Windows 和 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)。从仓库根目录运行以下命令。

```powershell
dotnet build -c Release
.\bin\Release\net10.0-windows\AntigravityManager.exe
```

运行框架依赖版需要 [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)。如果需要在其他电脑上运行，复制整个输出目录。额外 Windows 账户需有权读取和运行目录中的文件，建议使用仅由主用户维护、额外账户可读取的共享安装目录。

## 配置两个实例

1. 创建名为 `antigravityb` 的标准本地 Windows 账户，设置 Windows 登录密码，并登录一次以初始化用户目录。
2. 在两个 Windows 账户下分别按用户安装 Antigravity。管理器按 `%LOCALAPPDATA%\Programs\antigravity\Antigravity.exe` 查找安装。
3. 以日常使用的 Windows 账户打开管理器，点击「设置额外实例凭据」，输入 `antigravityb` 的 Windows 密码。管理器把密码保存到当前用户的 Windows 凭据管理器。
4. 在管理器启动两个实例，在各自的 Antigravity 窗口中完成 Google 登录。授权时核对浏览器中的 Google 账号。

## 配置 FlClash

仓库提供 [FlClash 本地扩展示例](examples/flclash.js)，用于有具体 `proxies` 节点的订阅。已有扩展的用户可把示例中的常量和函数合并到现有脚本，在原有 `main(config)` 中节点准备完成后调用 `applyAntigravityPolicy(config)`，再返回配置。

1. 把示例复制到 FlClash 的本地脚本编辑器。在 `ANTIGRAVITY_EXTRA_INSTALL_DIR` 的反引号内填入额外实例的完整安装目录，例如 `C:\Users\antigravityb\AppData\Local\Programs\antigravity`。以额外 Windows 账户实际的 `%LOCALAPPDATA%` 为准。仅使用主实例时留空。
2. 将本地脚本绑定到当前订阅并重新应用配置。开启 FlClash 的 TUN 和进程识别，使用规则模式。额外实例的安装路径规则排在主实例的进程名规则前。若使用已有扩展，确认运行配置保留了此顺序。
3. 打开 FlClash 的「代理」页，为 `Antigravity` 和 `Antigravity_extra` 分别选择具体节点。可以用管理器的「测出口」验证入口，再到 FlClash 的「请求」页确认应用及辅助进程命中的规则和出口。

| 策略组 | 本地代理入口 |
| --- | --- |
| `Antigravity` | `127.0.0.1:17893` |
| `Antigravity_extra` | `127.0.0.1:17894` |
| `🌐 Chrome 日区`（有日本节点时出现） | `127.0.0.1:17892` |

`🌐 Chrome 日区` 只列出名称能识别为日本的具体节点。填好脚本后，也可以用独立的 Chrome 数据目录和 `--proxy-server=http://127.0.0.1:17892` 参数启动专用浏览器。Chrome 快捷方式、默认浏览器和 Google 授权回调由 Windows 与浏览器负责。

示例保留订阅原有规则和策略组，并追加上述入口。Chrome 日区端口上的请求统一交给该组。按需在自己的扩展中加入国内直连等规则。管理器从 FlClash 当前配置读取上次保存的选择，实时链路以 FlClash 的「请求」页为准。「测出口」通过对应本地端口访问 Cloudflare 的检测页。

## 日常使用和卸载

- 每张卡片可独立启动、关闭、重启实例。关闭会请求应用正常退出。若应用等待保存或确认，在对应窗口处理后重试。
- 关闭管理器窗口会收起到通知区域，双击托盘图标恢复，右键可退出。
- 点击 `Antigravity_extra` 卡片的「卸载」后，管理器会检查 FlClash 覆写脚本、关闭额外实例、运行官方卸载程序。完成卸载向导后，会备份覆写脚本、禁用额外入口并清除保存的额外实例凭据。重新应用 FlClash 当前配置后生效。额外 Windows 账户及其资料保留。

## 开源许可

本项目采用 [MIT 许可证](LICENSE)。
