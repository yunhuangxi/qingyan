# 版本记录

优先下载 **[清晏 0.15.2](https://raw.githubusercontent.com/yunhuangxi/-/v0.15.2/packages/Qingyan-0.15.2-Windows.zip)**。这是本轮迭代的最终交付版，仍按公开预览版提供。

从 17 个本地版本中保留 7 个代表版本。各条目概括相邻入选版本之间的变化，同一阶段的修复合并介绍。0.15.1 的启动动画性能问题由 0.15.2 接续处理，因此没有单独收录。

| 版本 | 里程碑 | 运行包 |
| --- | --- | --- |
| [v0.15.2](https://github.com/yunhuangxi/-/tree/v0.15.2) | 湖光启动优化 | [下载 ZIP · 3.46 MiB](https://raw.githubusercontent.com/yunhuangxi/-/v0.15.2/packages/Qingyan-0.15.2-Windows.zip) |
| [v0.15.0](https://github.com/yunhuangxi/-/tree/v0.15.0) | 湖光界面 | [下载 ZIP · 3.10 MiB](https://raw.githubusercontent.com/yunhuangxi/-/v0.15.0/packages/Qingyan-0.15.0-Windows.zip) |
| [v0.14.6](https://github.com/yunhuangxi/-/tree/v0.14.6) | 大文件说明与批量卸载 | [下载 ZIP · 1.14 MiB](https://raw.githubusercontent.com/yunhuangxi/-/v0.14.6/packages/Qingyan-0.14.6-Windows.zip) |
| [v0.13.0](https://github.com/yunhuangxi/-/tree/v0.13.0) | 项目迭代与批量启动管理 | [下载 ZIP · 1.08 MiB](https://raw.githubusercontent.com/yunhuangxi/-/v0.13.0/packages/Qingyan-0.13.0-Windows.zip) |
| [v0.12.0](https://github.com/yunhuangxi/-/tree/v0.12.0) | 文件管理与残留复核 | [下载 ZIP · 1.07 MiB](https://raw.githubusercontent.com/yunhuangxi/-/v0.12.0/packages/Qingyan-0.12.0-Windows.zip) |
| [v0.10.1](https://github.com/yunhuangxi/-/tree/v0.10.1) | AI 专清与失效登记 | [下载 ZIP · 0.56 MiB](https://raw.githubusercontent.com/yunhuangxi/-/v0.10.1/packages/Qingyan-0.10.1-Windows.zip) |
| [v0.9.0](https://github.com/yunhuangxi/-/tree/v0.9.0) | 首个绿色预览 | [下载 ZIP · 0.51 MiB](https://raw.githubusercontent.com/yunhuangxi/-/v0.9.0/packages/Qingyan-0.9.0-Windows.zip) |

各版本保留 Windows 原始压缩包，仅统一外部文件名。压缩包内启动入口为 `清晏.exe`。所有版本的 SHA-256 见 [校验清单](SHA256SUMS)。

## 各版本的主要变化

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
