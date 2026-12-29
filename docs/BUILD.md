# 从源码构建清晏 0.17.0

`src/` 包含 WPF 主程序和原生托盘守护。`resources/` 包含构建需要的图片、图标、字体和授权文本。应用源码与 0.17.0 发布目录对应。0.15.2 之前的标签仅保存二进制归档与版本摘要。

## 构建环境

- Windows x64、64 位 PowerShell 7、.NET Framework 4.8 系列运行环境，含 WPF 库。
- Visual Studio 或 Build Tools，包含 MSBuild、Roslyn C# 编译器、MSVC x86/x64 工具、C++20 与 Windows SDK。需要 `rc.exe`、C++/WinRT 头文件及 `Windows.winmd`。
- 本次在 Windows 上用 Visual Studio 18 及 Windows SDK 构建。脚本通过 `vswhere.exe` 查找工具链，也可用 `-VSRoot` 指定 Visual Studio 根目录，用 `-SdkVersion` 选择已安装的元数据版本。

## 操作

```powershell
git clone --branch v0.17.0 --depth 1 https://github.com/yunhuangxi/qingyan.git Qingyan
Set-Location Qingyan
pwsh -NoProfile -File .\build.ps1
```

每次构建使用独立的 `artifacts/<构建编号>/` 目录。`obj/` 保存中间产物，`release/清晏/` 存放运行所需文件。脚本打包后解压到 `verify/清晏/`，逐一校验八个文件，并输出 ZIP 路径和摘要。构建脚本不会启动应用或修改登录启动设置。

工程直接使用预制字体和图标，普通构建不需要 Python。`tools/subset-font.py` 是可选的字体维护工具，需自行准备 FontTools 和上游可变字体 `resources/NotoSerifSC.ttf`。在仓库根目录执行会重新生成并覆盖 `QingyanSerif.ttf`。

## 如何复查

1. 在独立测试账户或虚拟机中启动 `verify/清晏/清晏.exe`，测试普通权限下的首页、主题与键盘导航。先检查计划设置，再开始操作。
2. 用临时建的目录和副本测试扫描、筛选、恢复区及恢复。请不要拿真实项目做永久删除测试。
3. 需要验证卸载或注册表写入时，使用隔离环境与可丢弃的测试程序。核对共享目录和相似名称的其他程序能否保留。

构建脚本从 VirusTotal 的发布页下载固定版 YARA-X，先检查 ZIP 摘要，再提取 yr.exe。已缓存官方压缩包时会使用 `artifacts/engines17/yara-x-v1.25.0-x86_64-pc-windows-msvc.zip`。初始规则来自 `resources/offline.qdb`。维护者可用 [prepare-rules.py](../tools/prepare-rules.py) 按固定提交重新准备规则和声明，普通构建无需这一步。

## 本次验证范围

0.17.0 从解压副本验证窗口启停、44 项核心检查、41 项扩展检查、界面回归和 29 项防护与文件操作检查。另加入 12 项离线检测与处置检查。复现下面两组专项检查时，请替换构建编号。脚本只对自身创建的无害文件执行处置。

```powershell
./tools/Test-Offline.ps1 -Folder '.\artifacts\构建编号\verify\清晏'
./tools/Test-Protection.ps1 -Folder '.\artifacts\构建编号\verify\清晏'
```

[扫描实测、自动更新验证和限制](ANTIVIRUS.md)

### 0.16.0 验证

0.16.0 在 Windows 11 上完成构建、压缩包六个文件逐一核验、解压版窗口启动和退出测试。核心检查 44 项、扩展检查 41 项通过，另跑了界面回归与深浅主题布局检查。

新增 [24 项专项检查](../tools/ProtectionCheck.cs)。将下方路径替换为解压后含主程序的目录，在仓库根目录用 PowerShell 7 运行。测试程序在构建目录生成临时文件和自己的占用进程。它会测试应用正常关闭、强制结束、占用者变化、取消、文件变化、目录边界、退出确认、异常会话恢复、更新间隔和模拟威胁清单检查。它不请求清除本机威胁。

```powershell
./tools/Test-Protection.ps1 -Folder '.\artifacts\构建编号\verify\清晏'
```

开发期间另用 0.16.0 的候选包在本机请求 Defender 更新，病毒库从 `1.469.7.0` 变为 `1.469.15.0`，并完成无害目录扫描。最终包复测了状态读取与指定扫描。真实感染环境处置、第三方杀毒接管、原生托盘退出确认及全部 Windows 版本未实测。未运行真实恶意样本，未以此计算检出率。

### 历史版本验证

- 七份原始 Windows 包均单独解压，核对组成、文件版本、主窗口启动与正常退出。历史版本未重新做全功能测试。
- 0.15.2 验证了启动与跳过、缩放和主题、键盘焦点、界面交互，以及进程和网络列表共 120 次刷新。窗口性能通过测试窗口和桌面合成反馈检查，实际体验取决于显卡、缩放与系统负载。
- 使用仓库中的源码和构建脚本重新生成 0.15.2。该环境重建的主程序与发布包内主程序 SHA-256 一致。守护程序在两处构建时间戳上存在差异，ZIP 也包含文件时间。不同编译器、SDK 或字体可能进一步改变输出。
- [SHA256SUMS](../SHA256SUMS) 对应已经发布的 ZIP 文件。自行编译的包应与自己的构建输出核对。
- 未覆盖 Windows 10 和 11 的全部版本、驱动、策略与第三方卸载器。应用未做代码签名。

[返回首页](../README.md) · [使用与隐私声明](../NOTICE.md)
