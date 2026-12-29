# 清晏 0.17.0 本地查杀

[下载 Windows x64 版](https://raw.githubusercontent.com/yunhuangxi/qingyan/v0.17.0/packages/Qingyan-0.17.0-Windows.zip) · [操作指南](USAGE.md#病毒库与活动威胁) · [验证脚本](../tools/Test-Offline.ps1) · [返回首页](../README.md)

清晏可以独立扫描、隔离、恢复和清除本地文件。内置检测按需运行，没有常驻的全盘读写拦截驱动。请保留可信的实时防护。

## 哪些内容可以离线使用

| 检测方式 | 包含的内容 | 适用范围 |
| --- | --- | --- |
| [YARA-X 1.25.0](https://github.com/VirusTotal/yara-x/releases/tag/v1.25.0) | 随包提供 x64 命令行程序和 1,320 条规则 | 根据文件内容识别符合规则的恶意软件特征。规则也可能匹配正常文件。 |
| 本地 SHA-256 匹配 | 清晏实现的精确比对，附 6,162 个已知恶意样本指纹 | 只有完整内容相同才会匹配。文件变化后可能无法识别。 |
| [ClamAV 1.5.5](https://github.com/Cisco-Talos/clamav/releases/tag/clamav-1.5.5) | 可选的独立杀毒引擎，单独下载官方运行组件与病毒库 | 增加对压缩包等格式的检查。具体格式、嵌套深度与大小受[引擎限制](https://docs.clamav.net/manual/Usage/Scanning.html)。 |
| [Microsoft Defender](https://learn.microsoft.com/en-us/defender-endpoint/command-line-arguments-microsoft-defender-antivirus) | 调用系统引擎，默认联合，可在偏好设置取消 | 按系统配置追加扫描和处置。结果在「Defender 记录」和 Windows 保护历史中查看。 |

**首次离线使用**可在「病毒查杀 → 引擎与计划」取消联合 Defender 和自动更新，保存后返回扫描。无需停用系统防护。若希望继续自动更新本地库，只取消联合 Defender 即可。

**可选增强**在「病毒查杀 → 添加 ClamAV」选择在线下载，或导入[指定版本官方 ZIP](https://github.com/Cisco-Talos/clamav/releases/download/clamav-1.5.5/clamav-1.5.5.win.x64.zip)。程序按固定 SHA-256 检查完整包与[组件](../resources/clamav-1.5.5.sha256)。下载包约 215 MiB，首次加载本地库需要联网。官方组件和库使用约 180 MiB 的本地数据空间，后续随更新变化。停用后文件仍保留。

## 数据来源和更新

基础版的 378 份规则文件来自 [ReversingLabs](https://github.com/reversinglabs/reversinglabs-yara-rules/tree/e0a0be54aa1e11ccfd6854e4f19e9476f328fd84) 和 [Bart](https://github.com/bartblaze/Yara-rules/tree/f7ef33949d1dba0c35bbf52ca45aa9ce3ddb6f72)，排除了后者的通用和工具类目录。指纹来自 [ESET 公布的威胁情报](https://github.com/ESET/malware-ioc/tree/b32ec0c4fba9c45421d72749fe09ae8b703d318f)，只取 samples.sha256 中的文本指纹。基础版本由[构建工具](../tools/prepare-rules.py)按固定提交准备。见[许可与署名](../resources/Engine-Notices.txt)。

托盘定期检查更新，手动和计划扫描开始前也会检查。上次成功更新满 24 小时后，清晏通过 HTTPS 访问这三个公开仓库的上游分支。自动重试间隔为一小时。「更新病毒库」可手动触发。程序只接收规则文本和指纹，限制解压大小、来源和格式，拒绝外部包含指令，核对条目数量，再实际编译并运行无害自检。通过后才替换旧库。下载中断、规则编译失败时保留原库。无法读取缓存时回退到随包库。

这些检查无法排除上游误报或供应链风险。自动更新数据来自上游 HTTPS，并未逐条人工复核。YARA-X 和 ClamAV 程序版本随清晏版本固定，数据更新不会静默替换程序。ClamAV 另由 [FreshClam](https://docs.clamav.net/manual/Usage/SignatureManagement.html) 维护官方库，扫描时限定官方签名。Defender 继续使用系统认可的来源。

## 报告与隔离

- 快扫检查桌面、用户目录下的 Downloads、临时目录和启动目录。全盘检查本地固定盘。两者对单个文件采用 256 MiB 上限。指定文件或目录可取消这项上限。Defender 的扫描范围由系统决定。
- 清晏会跳过无法读取的文件、重解析点、脱机项以及自身运行和数据目录。报告显示跳过和异常数量，最多列出前 80 条说明及 1,000 个命中目标。请结合报告判断实际覆盖情况。
- 本地各引擎顺序执行，按路径合并相同文件的结果。界面保留最近一次手动和后台报告。命中只是线索，未知来源的文件不要直接运行。文件名、路径和识别依据会在本机留存。
- 只有确认后才会隔离或删除本地命中。清晏会复核文件身份、内容和保护范围。处理失败的文件仍可能在原位置，也不会自动终止正在运行的进程。Defender 自身的实时处置遵循系统策略。
- 本地隔离使用 [Windows 当前用户数据保护](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.dataprotectionscope?view=netframework-4.8.1)，加密副本经读取校验后才移除原件。恢复前核对完整性，原位置有同名文件时停止。更换账户或重装系统可能无法恢复。

## 验证记录

2026 年 12 月 29 日在 Windows 11 x64 上验证，CPU 为 AMD Ryzen AI 9 H 365，内存约 31 GiB。通过 Windows PowerShell 加载正式 ZIP 解压后的清晏程序集，串行调用指定目录扫描。关闭清晏的 Defender 联合调用、自动更新和 ClamAV。**没有停用 Windows 或其他安全软件**，系统缓存、其他程序和现有防护均可能影响耗时。

使用同一目录的 4,096 个无害文件，每个 64 KiB，总计 256 MiB。目录之前已读过，未清空系统缓存。耗时包含清晏枚举、读取、YARA-X 启动及结果汇总。

| 轮次 | 总耗时 | 本地已读 | 命中 | 跳过 / 异常 |
| --- | ---: | ---: | ---: | ---: |
| 1 | 3.877 秒 | 4,096 | 0 | 0 / 0 |
| 2 | 5.518 秒 | 4,096 | 0 | 0 / 0 |
| 3 | 5.692 秒 | 4,096 | 0 | 0 / 0 |

中位数 **5.518 秒**。每隔约 80 毫秒读取扫描子进程的峰值工作集，三轮 YARA-X 约 152 MiB。这个值只计该进程。另在开发版开启 ClamAV 进行同目录测试，观察到 ClamAV 进程峰值约 974 MiB，因此默认按需启用。各引擎结束后进程退出。

实测通过自动更新入口取得并编译本地数据，核对重复请求节流、后台报告回读和可选的 Defender 联合扫描。应用内的 ClamAV 在线下载、官方 ZIP 导入分别测试通过。首次下载完整库时使用官方 FreshClam 单独运行，应用内测试则使用该库的副本执行更新和扫描。FreshClam 已下载并校验 main、daily 和 bytecode 三套数据，测试时 ClamAV 报告加载 3,628,216 条签名。签名条数会变化，与可检出的病毒种类数量不能直接换算。

[离线测试](../tools/Test-Offline.ps1)使用专用无害标记验证指纹和规则双命中、去重、隔离、恢复、文件变更保护、受损数据回退和取消。它可以检验工作流程，无法测量真实威胁检出率。未使用真实恶意样本，没有做独立实验室认证、物理卸载 Defender、长期驻留或所有 Windows 版本的兼容测试。
