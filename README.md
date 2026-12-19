# Antigravity Manager

[![Windows CI](https://github.com/blklong2003/AntigravityManager/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/blklong2003/AntigravityManager/actions/workflows/ci.yml)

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
- 状态定时刷新。在管理器之外安装或重装 Antigravity 后，点击「刷新状态」可重新检查额外实例的安装位置，无需重启管理器。
- 关闭管理器窗口会收起到通知区域，双击托盘图标恢复，右键可退出。
- 点击 `Antigravity_extra` 卡片的「卸载」后，管理器会检查 FlClash 覆写脚本、关闭额外实例并运行官方卸载程序。完成卸载向导后，会备份覆写脚本、禁用额外入口并清除保存的额外实例凭据。重新应用 FlClash 当前配置后生效。额外 Windows 账户及其资料保留。
- 如果应用已在外部卸载，或上次清理在修改脚本或清除凭据时被中断，卡片会显示「清理」。再次点击可继续清除凭据并处理尚未禁用的入口，无需重新安装应用。若 FlClash 未绑定覆写脚本，管理器只清理应用和凭据，不修改 FlClash 文件。覆写脚本路径与安装目录不一致或格式无法识别时，管理器会保留文件和凭据并报告错误，不会猜测修改。

## 检查

检查程序使用独立的 Windows 临时目录和 FlClash 测试数据，不修改正在使用的 FlClash 配置或 Windows 凭据。

```powershell
dotnet run --project .\tests\AntigravityManager.Checks\AntigravityManager.Checks.csproj
```

检查覆盖节点选择的读取和异常数据、覆写脚本的备份校验与幂等清理、额外实例安装状态，以及卸载后的清理按钮状态。官方卸载向导、真实双账号启动与 TUN 网络并未由这些离线检查代替。

## 持续集成

推送到 `main` 或更新以 `main` 为目标的 Pull Request 时，[Windows CI](https://github.com/blklong2003/AntigravityManager/actions/workflows/ci.yml) 会在 Windows 上用 .NET 10 构建 Release、运行回归检查、校验 FlClash 示例语法并打包应用，也可以在 Actions 页面手动运行。

主分支成功构建后，可在对应运行记录的 **Artifacts** 中下载 `AntigravityManager-Windows`。解压整个压缩包后运行 `AntigravityManager.exe`，电脑需安装 .NET 10 Desktop Runtime。Dependabot 每周检查工作流使用的 Actions，发现更新时通过 Pull Request 提交。

## 开源许可

本项目采用 [MIT 许可证](LICENSE)。
