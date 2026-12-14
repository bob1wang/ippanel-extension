# IpPanel — PowerToys Command Palette IP 扩展

一个 [PowerToys Command Palette](https://aka.ms/powertoys)（CmdPal）的第三方扩展，在 Dock 常驻条与主命令面板里显示本机内网 IPv4、公网 IPv4、出口网卡名与默认网关。

## 功能

- **Dock 常驻条**：内网 IPv4 / 公网 IPv4 / 网卡名三项常驻显示。
- **主命令面板**：内网、公网、网卡与网关、手动 Refresh 四项；公网不可用时在副标题标注错误类型。
- **自动刷新**：
  - 网络地址变化（`NetworkChange.NetworkAddressChanged`）后 5 秒防抖，触发一次全量探测；
  - `PeriodicTimer` 每 5 分钟兜底轮询一次（代理节点切换不触发本机网络事件，靠这一轮跟上出口变化）；
  - 手动、网络变化、周期三路并发时防重入，只跑一轮。
- **Dock 条目复用**：刷新时三条常驻条目对象一次性建好、长期复用，只更新 Title/Subtitle 文本；后台线程不对内部列表做移除/插入，规避并发重排竞态。
- **取址方式**：
  - 内网：UDP 出口探测（`UdpClient.Connect("8.8.8.8", 53)`，不实际发包、不走 HTTP 代理）取首选出口 IPv4，再匹配对应网卡名与默认网关；
  - 公网：`HttpClient` 沿用系统代理访问 `https://api.ipify.org`（UA `IpPanel/0.1`，超时 8 秒）。公网结果依赖系统代理处于开启状态。

## 环境要求

- Windows 10.0.19041 及以上
- .NET 10 SDK
- Windows SDK 10.0.26100
- MSIX 打包工具链（Windows SDK BuildTools MSIX）

目标框架：`net10.0-windows10.0.26100.0`，支持 `win-x64` / `win-arm64`。

## 构建

```powershell
dotnet build IpPanel.sln -c Debug -p:Platform=x64
```

## 本地旁加载（loose-layout 免签名）

1. 开启开发者模式（`AllowDevelopmentWithoutDevLicense=1`）。
2. 将构建输出平铺到一个目录（布局目录含 `AppxManifest.xml`、`IpPanel.exe` 及依赖 dll、`Assets`、`Public`）。
3. 以管理员身份注册：

```powershell
Add-AppxPackage -Register "<布局目录>\AppxManifest.xml" -ForceApplicationShutdown
```

注册后在 CmdPal 中即可发现 `IP Panel` 命令与 Dock band。

## 目录结构

```
IpPanel.sln
Directory.Build.props
Directory.Packages.props
nuget.config
.vsconfig
IpPanel/
  IpPanel.csproj
  Program.cs                # COM Server 入口
  IpPanelExtension.cs       # IExtension 实现
  IpPanelProvider.cs        # CommandProvider（命令 + Dock band）
  IpPanelPage.cs            # 主命令页面
  IpPanelDockBand.cs        # Dock 常驻条
  RefreshCommand.cs         # 手动刷新命令
  Services/
    IpState.cs              # 共享状态 + 自动刷新调度
    AddressProbe.cs         # 内网 / 公网取址
    DiagLog.cs              # 诊断日志（追加到 %TEMP%\ippanel.log）
  Properties/
  Public/
  Assets/
```

## 包标识

- 包名：`Bob.IpPanel`
- CLSID：`2f2b630e-85f6-4965-94f7-43bc7398abc4`
- 主命令：`com.bob.ippanel.home`
- Dock band：`com.bob.ippanel.dockBand`
- 扩展入口：`com.bob.ippanel`

## 说明

- 未签名包仅用于本机旁加载；分发前需另配代码签名证书。
- 公网地址经系统代理获取，关闭代理时公网可能不可用（内网探测不受影响）。
