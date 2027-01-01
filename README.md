# NetFix — Windows 网络故障诊断修复

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Release](https://img.shields.io/github/v/release/jsw841001/netfix)](https://github.com/jsw841001/netfix/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D4.svg)](#)

**⬇️ [下载最新版 NetFix-v1.0.0.exe](https://github.com/jsw841001/netfix/releases/latest)** · 98 KB 单文件、无遥测 · 如果好用，欢迎点个 ⭐ Star

一个简洁、轻量、无遥测的 Windows 桌面网络诊断小工具：启动后自动检查网卡、网关、DNS、互联网与系统代理；发现异常时，可以一键修复常见断网问题。单文件 exe，不需要安装 Python、.NET SDK 或 Visual Studio。

- **版本**：v1.0.0
- **平台**：Windows 10 / 11（AnyCPU，需要系统自带的 .NET Framework 4.8）
- **许可**：[MIT](LICENSE)

> 预编译的 `NetFix-v1.0.0.exe` 可从 [Releases](https://github.com/jsw841001/netfix/releases) 页面下载；也可以按下方“构建”章节自行编译。

![界面预览](docs/screenshot.png)

## 功能

- **启动即诊断**：打开后自动检测网络适配器、IPv4 / 掩码、DHCP、默认网关、DNS 服务器、网关连通性、域名解析和互联网访问。
- **代理识别**：读取当前用户的系统代理设置（代理服务器与自动配置脚本），区分“代理不可用但直连正常”的情况，避免误判成断网。
- **一键修复**：刷新 DNS 缓存、续租 DHCP、修复后自动复测；仍未恢复时重置 Winsock 与 TCP/IP。
- **自动提权**：程序本身以普通权限启动；点击“一键修复”时才请求管理员权限（UAC），完成后在提升权限的窗口中继续显示结果。
- **诊断报告**：详情区实时输出每一步检测结果，可一键复制到剪贴板，便于求助或留档。
- **打开网络设置**：快速跳转到 Windows 的“网络和 Internet”设置页面。
- **现代轻量界面**：自绘 WinForms 控件，无第三方依赖；保持响应，检测与修复在后台线程执行。
- **不修改系统配置于诊断阶段**：仅“一键修复”会执行 `ipconfig` / `netsh` 命令，且不会自动关闭代理或改写 DNS。

## 检测逻辑

| 检查项 | 做法 | 判定 |
| --- | --- | --- |
| 网卡 | 枚举已启用的非回环适配器，优先选择带默认网关的物理网卡；无网关时忽略 VMware / VPN 等虚拟网卡 | 无可用连接或未获取到有效 IPv4（含 169.254.x.x）即判为异常 |
| 网关 | 向默认网关发送 2 次 ICMP Ping（每次 1 秒） | 无响应先标记为提醒；若外网也不可达则升级为异常 |
| DNS | 并行解析 `www.baidu.com` 与 `www.qq.com`，总超时约 4 秒 | 任一域名解析成功即视为正常 |
| 互联网 | 通过系统代理访问 `msftconnecttest.com/connecttest.txt` 与 `connect.rom.miui.com/generate_204`，校验响应内容 | 代理方式失败时自动改用直连复测；直连成功则判定为“系统代理异常” |

说明：

- 部分路由器会禁用 ICMP Ping。只要 DNS 解析和互联网访问正常，网关“不可达”只会显示为提醒，不影响整体结论。
- 互联网测试会校验响应内容，而不是只看 HTTP 状态码，可减少公共 Wi-Fi 强制门户（Captive Portal）带来的误判。
- 公共 Wi-Fi 需要网页认证时，工具无法代替登录，会提示先在浏览器完成认证。
- 当前版本以 IPv4 为主；纯 IPv6 或需要手动配置静态 IP / 网关的环境不在自动修复范围内。

## 一键修复做了什么

1. 执行 `ipconfig /flushdns` 刷新 DNS 缓存。
2. 如果当前网卡启用 DHCP，执行 `ipconfig /renew "<主网卡名>"` 重新获取地址。
3. 自动复测：若网卡、DNS、互联网均恢复正常，立即结束，无需重启。
4. 仍未恢复时，依次执行：
   - `netsh winsock reset`
   - `netsh int ip reset`
5. 重置完成后提示用户**重启电脑**以使 Winsock / TCP/IP 重置生效。

注意：

- 步骤 4 只在刷新 DNS 与续租 IP 无效后才会执行。
- 修复功能需要管理员权限。程序通过 UAC 提权后会自动重新诊断并继续修复，无需手动再点一次。
- 如果诊断结论是“系统代理异常”，一键修复会提示手动关闭或修复代理软件，而不会擅自改动代理设置。
- 若电脑使用静态 IP，续租步骤会被跳过；重置协议栈后可能仍需要检查静态 IP / 网关配置。

## 使用

1. 从 [Releases](https://github.com/jsw841001/netfix/releases) 下载 `NetFix-v1.0.0.exe`，或自行构建得到 `dist\NetFix.exe`。
2. 双击运行，等待状态卡片显示检测结果。
3. 根据结论处理：
   - 显示“网络连接正常”：无需操作。
   - 显示异常或代理异常：点击“一键修复”，在 UAC 弹窗中点击“是”。
   - 若修复提示需要重启，保存工作后重启电脑，再重新诊断一次。
4. 点击“复制报告”可复制完整诊断日志；点击“打开网络设置”可进入 Windows 网络设置页面。

快捷键：`F5` 重新诊断。

## 下载

- 仓库：[github.com/jsw841001/netfix](https://github.com/jsw841001/netfix)
- 发布页：[github.com/jsw841001/netfix/releases](https://github.com/jsw841001/netfix/releases)
- 当前版本：[v1.0.0](https://github.com/jsw841001/netfix/releases/tag/v1.0.0)（资源：`NetFix-v1.0.0.exe`）

## 构建

环境要求：

- Windows 10 / 11
- .NET Framework 4.8（Windows 10/11 通常自带；其 `csc.exe` 位于 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）
- PowerShell 5.1 或 PowerShell 7

```powershell
pwsh -ExecutionPolicy Bypass -File .\build.ps1
# 或者
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会编译源码并输出：

```text
dist\NetFix.exe
```

同时打印文件大小与 SHA-256。构建过程不依赖 NuGet 包，也不产生额外配置文件。

图标生成源码位于 `tools\MakeIcon.cs`，预生成的 `src\app.ico` 已包含在仓库中，构建时无需重新生成。

## 项目结构

```text
netfix/
├─ src/
│  ├─ Program.cs        # 入口、主窗体、任务调度与提权
│  ├─ Core.cs           # 诊断引擎、代理探测、修复流程、命令执行
│  ├─ Theme.cs          # 配色、圆角卡片与字体工具
│  ├─ Controls.cs       # 自绘按钮、状态图标、检查条、进度条等
│  ├─ AssemblyInfo.cs   # 程序集信息与版本
│  ├─ app.manifest      # asInvoker、系统 DPI 感知、Win10/11 支持声明
│  └─ app.ico           # 应用图标（多尺寸 PNG 压缩 ICO）
├─ tools/
│  └─ MakeIcon.cs       # 图标生成工具源码
├─ docs/
│  └─ screenshot.png    # 界面截图
├─ build.ps1            # 本地构建脚本
├─ CHANGELOG.md
├─ LICENSE
└─ README.md
```

## 开发说明

- **语言 / 框架**：C# 5（`csc.exe` 4.8 可编译），WinForms，目标为 .NET Framework 4.8，链接时使用系统自带的 WinForms / Drawing 程序集。
- **线程模型**：诊断与修复运行在 `Task` 后台线程中；日志、检查条和状态卡片通过 `BeginInvoke` 回到 UI 线程更新，避免界面卡顿。
- **无第三方库**：网络信息来自 `System.Net.NetworkInformation`，HTTP 探测使用 `HttpWebRequest`，命令调用的 `ipconfig` / `netsh` 均来自 `%SystemRoot%\System32`。
- **进程调用**：隐藏窗口启动子进程，重定向 stdout / stderr，使用系统 OEM 代码页解码输出，并对每个命令设置超时；超时会终止子进程并记录失败。
- **提权**：清单声明 `asInvoker`，避免每次诊断都弹 UAC；“一键修复”通过 `ProcessStartInfo.Verb = "runas"` 启动带 `--repair` 参数的自身，自动完成诊断与修复。
- **单文件发布**：没有外部配置文件、图片或依赖 DLL；图标、清单与元数据均嵌入 exe。

## 隐私

- 没有遥测、统计上报、自动更新或后台常驻进程。
- 互联网检测只会向两个公开的连通性检测地址发起 HTTP GET：`www.msftconnecttest.com/connecttest.txt` 与 `connect.rom.miui.com/generate_204`。
- 代理信息仅在本机读取 `HKCU\Software\Microsoft\Windows\CurrentVersion\Internet Settings`。
- 诊断报告默认只保存在当前窗口的文本框中，只有点击“复制报告”时才会写入系统剪贴板；不会自动上传。

## 已知限制

- 以 IPv4 为主，不自动修复纯 IPv6、静态 IP 错误网关或网卡被禁用/驱动异常等问题。
- 系统代理异常、公共 Wi-Fi 强制门户需要手动处理。
- 重置 Winsock / TCP/IP 后需要重启电脑才能完全生效。
- 仅在 Windows 10 22H2（19045）上完成开发与实测；Windows 11 与其他 Windows 版本尚未逐一验证。
- 未签名 exe 在部分安全软件或 SmartScreen 环境下可能被提示，请自行编译或核对仓库源码与 Release 的 SHA-256。

## 许可

本项目基于 [MIT License](LICENSE) 开源。
