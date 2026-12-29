# 版本记录

优先下载 **[清晏 0.17.0](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.17.0/packages/Qingyan-0.17.0-Windows.zip)**。当前为公开预览版。

仓库保留本次更新和之前的 8 个代表版本。各条目概括相邻入选版本之间的变化，同一阶段的修复合并介绍。0.15.1 的启动动画性能问题由 0.15.2 接续处理，因此没有单独收录。

| 版本 | 里程碑 | 运行包 |
| --- | --- | --- |
| [v0.17.0](https://github.com/yunhuangxi/qingyan/tree/v0.17.0) | 独立查杀与本地隔离 | [下载 ZIP · 13.47 MiB](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.17.0/packages/Qingyan-0.17.0-Windows.zip) |
| [v0.16.0](https://github.com/yunhuangxi/qingyan/tree/v0.16.0) | 安全情报与占用文件处理 | [下载 ZIP · 3.47 MiB](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.16.0/packages/Qingyan-0.16.0-Windows.zip) |
| [v0.15.2](https://github.com/yunhuangxi/qingyan/tree/v0.15.2) | 湖光启动优化 | [下载 ZIP · 3.46 MiB](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.15.2/packages/Qingyan-0.15.2-Windows.zip) |
| [v0.15.0](https://github.com/yunhuangxi/qingyan/tree/v0.15.0) | 湖光界面 | [下载 ZIP · 3.10 MiB](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.15.0/packages/Qingyan-0.15.0-Windows.zip) |
| [v0.14.6](https://github.com/yunhuangxi/qingyan/tree/v0.14.6) | 大文件说明与批量卸载 | [下载 ZIP · 1.14 MiB](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.14.6/packages/Qingyan-0.14.6-Windows.zip) |
| [v0.13.0](https://github.com/yunhuangxi/qingyan/tree/v0.13.0) | 项目迭代与批量启动管理 | [下载 ZIP · 1.08 MiB](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.13.0/packages/Qingyan-0.13.0-Windows.zip) |
| [v0.12.0](https://github.com/yunhuangxi/qingyan/tree/v0.12.0) | 文件管理与残留复核 | [下载 ZIP · 1.07 MiB](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.12.0/packages/Qingyan-0.12.0-Windows.zip) |
| [v0.10.1](https://github.com/yunhuangxi/qingyan/tree/v0.10.1) | AI 专清与失效登记 | [下载 ZIP · 0.56 MiB](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.10.1/packages/Qingyan-0.10.1-Windows.zip) |
| [v0.9.0](https://github.com/yunhuangxi/qingyan/tree/v0.9.0) | 首个绿色预览 | [下载 ZIP · 0.51 MiB](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.9.0/packages/Qingyan-0.9.0-Windows.zip) |

各版本保留 Windows 原始压缩包，仅统一外部文件名。压缩包内启动入口为 `清晏.exe`。所有版本的 SHA-256 见 [校验清单](SHA256SUMS)。

## 各版本的主要变化

### 0.17.0　独立查杀与本地隔离

- Windows x64 包内置 YARA-X 1.25.0、1,320 条 YARA 规则和 6,162 条已知样本 SHA-256 指纹。
- 托盘定期更新规则。更新数据经过格式检查、编译和无害自检再替换。可选下载 ClamAV 1.5.5，通过 FreshClam 更新官方病毒库。
- 手动扫描、后台扫描和本地隔离分开查看。多引擎命中按文件合并，支持批量加密隔离、恢复和永久清除。
- 可独立使用本地引擎或联合 Defender。详见[验证结果和扫描边界](docs/ANTIVIRUS.md)。

### 0.16.0　安全情报与占用文件处理

- 快扫、全盘扫描、指定文件和目录扫描共用病毒库检查。过期时自动请求更新，显示前后版本。网络或策略阻止更新时，提示原因并尝试使用现有引擎。
- 新增病毒库详情与活动威胁处理。提交前复核清单，提交后重新读取 Defender 状态。
- 文件管理和深度清理支持强制删除。显示占用程序，提供正常关闭和强制结束两种选择。删除前检查文件和目录是否发生变化。
- 增加可关闭的退出确认。在下一次启动时提示上次未正常关闭的窗口，可返回原页面。没有加装内核驱动。

### 0.15.2　湖光启动优化

在 0.15.0 的基础上加入可跳过的山水片头。动画跟随 Windows 渲染节奏，复用水纹和光点画笔。纯软件绘制时使用轻量模式。此次同时公开应用源码和构建脚本。

### 0.15.0　湖光界面

统一 13 个主页面的布局和深浅主题，加入可收起的导航栏与 Ctrl + K 功能查找。保留这版供需要对照无启动动画界面的用户参考。

### 0.14.6　大文件说明与批量卸载

解释大文件的可能来源、用途和删除影响。筛选后可跨页勾选，一次确认发起彻底卸载，逐项复核专属目录、残留文件和登记。

### 0.13.0　项目迭代与批量启动管理

按项目归类旧构建和测试产物。启动项支持跨页勾选和批量调整，操作后保留搜索、来源筛选和当前页。

### 0.12.0　文件管理与残留复核

把文件浏览、预览、进程管理与分批清理放进同一套界面。软件管理分开显示实测目录占用和安装登记估算，减少同名文件夹造成的误判。

### 0.10.1　AI 专清与失效登记

加入面向 Codex、Antigravity 的专项扫描和清理计划，区分清理建议与手动复核项。软件管理可以单独查看失效记录。

### 0.9.0　首个绿色预览

从目录扫描、内容查重和 Defender 状态入手，提供托盘守护与恢复区。保留这版，便于了解清晏最初解决的磁盘清理问题。

## 回看历史版本

历史版本可能缺少后续的识别规则和误删防护。不同版本可能共用同一 Windows 账户下的设置、计划和恢复记录。请勿让多个版本的托盘同时运行。需要版本对比时，建议使用隔离的测试账户和临时样本。

[使用指南](docs/USAGE.md) · [风险和授权说明](NOTICE.md) · [返回首页](README.md)
