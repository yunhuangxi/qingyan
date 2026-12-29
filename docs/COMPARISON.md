# 清晏、火绒和 360 怎么选

[项目首页](../README.md) · [16 张功能图解](FEATURES.md) · [使用与隐私声明](../NOTICE.md)

**主要想给 C 盘腾空间**，先看能否识别自己机器上的大文件、项目旧版和卸载残留。**主要想拦截病毒**，先看 Windows 安全中心里由谁提供实时防护。清晏 0.15.2 把文件管理和清理放在一起，查杀依赖本机 Microsoft Defender。

这里核对了 2026 年 12 月 29 日能取得的 Windows 下载文件、厂商功能说明和一组独立实验室数据。三类数据分开列出，方便按自己的需求选择。

## 下载文件大小

| 产品和包型 | 文件标识 | 字节数 | 换算大小 |
| --- | --- | ---: | ---: |
| [清晏](../README.md#下载与核对) · 绿色 ZIP | 0.15.2 | 3,630,256 | **3.46 MiB** |
| [火绒安全个人版](https://www.huorong.cn/person) · x64 完整包 | 6.0.13.5，2026-12-28 | 72,326,008 | **68.98 MiB** |
| [360 安全卫士](https://bbs.360.cn/thread-15701809-1-1.html) · 离线安装包 | setup.exe，服务器标记 2026-12-24 | 111,736,200 | **106.56 MiB** |
| [360 杀毒](https://www.360.cn/download/) · x64 标准包 | 7.0.0.1060I | 58,526,344 | **55.82 MiB** |

清晏的 ZIP 不包含 Defender 引擎和病毒库。各家安装包包含的组件也不同。例如 [360 杀毒的版本说明](https://baoku.360.cn/News/10010116201.html)另列了带本地病毒库的增强包。上表只回答下载一次要传输多少数据，不能据此推算安装占用、后台内存、扫描速度或查杀效果。

<details>
<summary>如何核对字节数和版本</summary>

清晏使用[仓库里的发布包](../packages/Qingyan-0.15.2-Windows.zip)，文件摘要可查 [SHA256SUMS](../SHA256SUMS)。其他三项仅读取厂商 HTTPS 下载链接最终响应的 `Content-Length`。每项均用字节数除以 1,048,576，保留两位小数。没有运行第三方安装程序。

| 产品 | 复核时使用的地址或文件名 |
| --- | --- |
| 清晏 | `Qingyan-0.15.2-Windows.zip` |
| 火绒安全个人版 | `https://www.huorong.cn/product/downloadHr60.php?pro=hr60&plat=x64UrlAll` 当日指向 `sysdiag-all-x64-6.0.13.5-2026.12.28.1.exe` |
| 360 安全卫士 | `https://dl.360safe.com/setup.exe` 与 `https://down.360safe.com/setup.exe` 返回的字节数一致，未从文件名推断版本号 |
| 360 杀毒 | `https://dl.360scdn.com/360sd/360sd_x64_std_7.0.0.1060I.exe` |

以下命令可在 Windows PowerShell 中复核。第一条在仓库根目录执行。第二条仅请求响应头，把示例地址换成表中其他地址即可复查对应项目。

```powershell
(Get-Item -LiteralPath '.\packages\Qingyan-0.15.2-Windows.zip').Length
curl.exe --silent --show-error --location --head 'https://dl.360safe.com/setup.exe'
```

厂商会替换同名文件，核对时请同时查看最后一段响应中的日期、文件名和大小。本表保留当日样本，不宣称列出了各产品的最新版本。

</details>

## 日常功能对比

| 产品 | 病毒防护由谁负责 | 清理和系统管理能做什么 |
| --- | --- | --- |
| 清晏 0.15.2 | 调用本机 Defender，提供快扫、全盘、目录和文件 4 种入口。隔离与放行在 Windows 安全中心操作。 | [大文件](FEATURES.md#深度清理)显示归属、用途和删除影响。[AI 专清](FEATURES.md#测试与迭代)按项目列出旧构建、交付包和安卓测试环境，另有批量卸载、启动管理与文件恢复区。 |
| [火绒安全个人版 6.0](https://www.huorong.cn/person) | 火绒提供病毒查杀、防护中心和访问控制，支持离线查杀。 | [6.0.13.0 用户手册第 61–62 页](https://cdn-www.huorong.cn/Public/Uploads/uploadfile/files/20261029/%E7%81%AB%E7%BB%92%E5%AE%89%E5%85%A8%E8%BD%AF%E4%BB%B6%206.0%20%E7%94%A8%E6%88%B7%E6%93%8D%E4%BD%9C%E6%89%8B%E5%86%8C%EF%BC%886.0.13.0%E7%89%88%E6%9C%AC%EF%BC%89.pdf#page=62)列出 14 项工具，包括垃圾清理、启动项管理、弹窗拦截、文件粉碎和流量监控。 |
| [360 安全卫士](https://weishi.360.cn/) | 提供木马查杀、实时安全防护和反诈功能。 | [360 清理 Pro 的功能说明](https://www.360.cn/n/12666.html)列出大文件排序与全选、重复文件筛选和软件卸载等操作。具体入口随版本和组件变化。 |
| [360 杀毒](https://sd.360.cn/) | 独立杀毒产品，官网介绍了 5 种防杀引擎与多层防御。 | [产品说明](https://baoku.360.cn/aqsd/100101162.html)列出广告和弹窗拦截、系统优化与断网急救等功能。 |

表中仅列已核实的功能。未列出某个入口不代表其他产品不支持。引擎和工具数量也不能换算成检测率。

**已经安装第三方杀毒软件时**，Windows 可能自动停用 Defender 或改变其运行模式。清晏的查杀入口也会受影响。请先在 Windows 安全中心确认当前提供程序，详见 [Microsoft 关于防病毒兼容性的说明](https://learn.microsoft.com/zh-cn/defender-endpoint/microsoft-defender-antivirus-compatibility)。

## 独立实验室数据

[AV-TEST 的 2026 年 9–10 月 Windows 11 家用产品测试](https://www.av-test.org/en/antivirus/home-windows/windows-11/october-2026/)涵盖 16 款产品。本期未列出清晏、火绒、360 安全卫士或 360 杀毒。名单中的 Norton 360 属于 Norton，和奇虎 360 是不同产品。

下表选取同一轮测试中的 Defender 与卡巴斯基，便于理解系统防护引擎的表现。**Defender 的成绩仅属于受测的 Defender，清晏没有参加此次测试。**

| 参测产品 | 零日攻击防护率（9 月 / 10 月） | 常见恶意软件检出率（9 月 / 10 月） | 启动常用软件耗时增加 | 安装常用软件耗时增加 |
| --- | ---: | ---: | ---: | ---: |
| [Microsoft Defender Antivirus 4.18](https://www.av-test.org/en/antivirus/home-windows/windows-11/october-2026/microsoft-defender-antivirus-consumer-4.18-261516/) | 100% / 100% | 100% / 100% | 8% | 26% |
| [Kaspersky Premium 21.26](https://www.av-test.org/en/antivirus/home-windows/windows-11/october-2026/kaspersky-lab-premium-21.26-261512/) | 100% / 100% | 100% / 100% | 8% | 10% |

两份报告使用 Windows 11 专业版 64 位，零日攻击测试涉及 343 个样本，常见恶意软件测试涉及 12,062 个样本。最后两列选取标准电脑组，分别覆盖 60 个启动测试用例和 24 个应用安装场景。耗时增幅越小，对相应操作的影响越小。检出率只适用于该轮样本。

## 怎样比较实际清理量

比较清理效果时，最有用的三个数是**实际增加的可用空间、误删的保留文件数、未处理的目标文件数**。这次没有在相同的 Windows 镜像和文件集上运行四款产品，暂不提供清理量、误删率、峰值内存和耗时排名。

例如[图解中的星海项目](FEATURES.md#测试环境)，15 GB 数据盘和 4 GB 快照已经计入 19 GB 的测试环境。把这三行相加会把占用算两次。送入恢复区的文件也可能仍占用空间。复核时应从同一份备份开始，先列出要保留的文件，再比较操作前后的可用空间和实际留下的文件。

[回到项目首页](../README.md) · [看清晏的实际界面](FEATURES.md)
