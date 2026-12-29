# 从源码构建清晏 0.15.2

`src/` 包含 WPF 主程序和原生托盘守护。`resources/` 包含构建需要的图片、图标、字体和授权文本。应用源码与 0.15.2 发布目录对应。早期标签仅保存二进制归档与版本摘要。

## 构建环境

- Windows x64、64 位 PowerShell 7、.NET Framework 4.8 系列运行环境，含 WPF 库。
- Visual Studio 或 Build Tools，包含 MSBuild、Roslyn C# 编译器、MSVC x86/x64 工具、C++20 与 Windows SDK。需要 `rc.exe`、C++/WinRT 头文件及 `Windows.winmd`。
- 本次在 Windows 上用 Visual Studio 18 及 Windows SDK 构建。脚本通过 `vswhere.exe` 查找工具链，也可用 `-VSRoot` 指定 Visual Studio 根目录，用 `-SdkVersion` 选择已安装的元数据版本。

## 操作

```powershell
git clone --branch v0.15.2 --depth 1 https://github.com/yunhuangxi/-.git Qingyan
Set-Location Qingyan
pwsh -NoProfile -File .\build.ps1
```

每次构建使用独立的 `artifacts/<构建编号>/` 目录。`obj/` 保存中间产物，`release/清晏/` 存放运行所需文件。脚本打包后解压到 `verify/清晏/`，逐一校验六个文件，并输出 ZIP 路径和摘要。构建脚本不会启动应用或修改登录启动设置。

工程直接使用预制字体和图标，普通构建不需要 Python。`tools/subset-font.py` 是可选的字体维护工具，需自行准备 FontTools 和上游可变字体 `resources/NotoSerifSC.ttf`。在仓库根目录执行会重新生成并覆盖 `QingyanSerif.ttf`。

## 如何复查

1. 在独立测试账户或虚拟机中启动 `verify/清晏/清晏.exe`，测试普通权限下的首页、主题与键盘导航。先检查计划设置，再开始操作。
2. 用临时建的目录和副本测试扫描、筛选、恢复区及恢复。请不要拿真实项目做永久删除测试。
3. 需要验证卸载或注册表写入时，使用隔离环境与可丢弃的测试程序。核对共享目录和相似名称的其他程序能否保留。

## 本次验证范围

- 七份原始 Windows 包均单独解压，核对组成、文件版本、主窗口启动与正常退出。历史版本未重新做全功能测试。
- 0.15.2 验证了启动与跳过、缩放和主题、键盘焦点、界面交互，以及进程和网络列表共 120 次刷新。窗口性能通过测试窗口和桌面合成反馈检查，实际体验取决于显卡、缩放与系统负载。
- 使用仓库中的源码和构建脚本重新生成 0.15.2。该环境重建的主程序与发布包内主程序 SHA-256 一致。守护程序在两处构建时间戳上存在差异，ZIP 也包含文件时间。不同编译器、SDK 或字体可能进一步改变输出。
- [SHA256SUMS](../SHA256SUMS) 对应已经发布的 ZIP 文件。自行编译的包应与自己的构建输出核对。
- 未覆盖 Windows 10 和 11 的全部版本、驱动、策略与第三方卸载器。应用未做代码签名。

[返回首页](../README.md) · [使用与隐私声明](../NOTICE.md)
