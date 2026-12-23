# AYai Codex 急救箱（AYai Codex Rescue）

[![License: MIT](https://img.shields.io/badge/License-MIT-2f6f4e.svg)](./LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0078d4.svg)](https://github.com/yunrongy424-oss/ayai-codex-rescue/releases/tag/v0.2.0)
[![Release](https://img.shields.io/badge/Release-v0.2.0%20Public%20Beta-10b981.svg)](https://github.com/yunrongy424-oss/ayai-codex-rescue/releases/tag/v0.2.0)

免费开源的 Windows x64 本地桌面工具（v0.2.0 公开内测版）：一键检测 Codex 桌面端常见故障，把安装位置、桌面登录服务、网络出口、模型额度和平台容量分开判断，智能匹配本机代理端口，辅助修复配置与网络问题。**不重置聊天，不代登录，不上传配置文件或聊天记录，不会提交测试对话。** 独立开源项目，与 OpenAI、Microsoft 无隶属关系。

> **下载与使用说明**
> - **国内高速直链（阿杨ai源头官网本站下载）**：[AYai-Codex-Rescue-v0.2.0-win-x64.zip（60.8 MB）](https://aiytw.com/downloads/AYai-Codex-Rescue-v0.2.0-win-x64.zip) · [官网常见问题入口](https://aiytw.com/faq) · [完整图文排查指南](https://aiytw.com/guide/ayai-codex-rescue-yijian-paicha-gongju)
> - **GitHub Releases 下载**：[v0.2.0 发布页](https://github.com/yunrongy424-oss/ayai-codex-rescue/releases/tag/v0.2.0) · **在线项目主页**：[yunrongy424-oss.github.io/ayai-codex-rescue](https://yunrongy424-oss.github.io/ayai-codex-rescue/)
> - **SHA-256（`AYai-Codex-Rescue-v0.2.0-win-x64.zip`）**：`2f4155b26fee659c47203cea97662479d7a53fc4213ae79cd87614d5260bfbba`
> - **2026-12-23 适配说明**：兼容 2026 年 12 月下旬最新版 ChatGPT Windows 桌面端（含 OpenAI Skydive 实时控屏与 GPT-6.3 Astra Codex 吞吐 +30% 更新）；延伸参考：[OpenAI Skydive 双端上手指南](https://aiytw.com/guide/openai-skydive-mac-windows-shangshou-yu-zhifubao-dingyue-zhinan) · [ChatGPT 四区（含原生美区）实时对比](https://aiytw.com/guide/chatgpt-meiqu-daichong-yu-feiqu-aiqu-zhili-duibi)
> - **说明**：当前为公开内测版，EXE 尚未进行代码数字签名，请先核验来源及 SHA-256，无需关闭系统安全防护；不宣传百分百修复，所有修改均在确认后执行并支持回滚。

![主界面](docs/preview.png)

![智能修复方案演示](docs/demo-proxy.png)

## 使用

1. 下载发布版，双击 **AYai-Codex-Rescue.exe**，无需安装开发工具。普通权限运行，不要提前以管理员身份启动。
2. 保持已有 VPN 连接，在“VPN 建议”选择实际情况（如“只有网页能用，Codex 重连”）。点 **一键智能修复**，先检查、后预览；只想查看结果就点 **深度检测**。可取消“检查登录和模型”。
3. 核对代理端口、Codex 文件与配置、VPN 建议。只在信任候选来源时点“确认应用”。返回即取消，不改设置。迁移或编辑配置前先保存工作、从系统托盘退出 Codex。手动迁盘等高级操作在“手动选项”。
4. 重新打开 Codex，必要时在官方界面登录，实际发送一条测试消息。检测正常、收到模型列表都不等于真实对话成功。
5. 撤销：点“恢复原始设置”进入恢复中心，或先退出本工具再双击 Rollback.cmd。最近的修改先还原。同一用户、原始磁盘和原软件包版本可用时才尝试逆向迁移。工具不自动卸载软件。

## 一次确认，按需修复

- **端口**：从 Windows 当前手动代理、HTTPS_PROXY / HTTP_PROXY / ALL_PROXY 读取本机 HTTP 设置。对当前会话内能识别的客户端，读取 [Windows 本机监听记录](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getextendedtcptable)，按进程和候选端口交叉检查。支持部分 Clash / Mihomo、v2rayN / Xray、sing-box、SingLink 进程名，并非通用 VPN 控制接口。仅对 Clash / Mihomo 读取常见配置位置的顶层 port / mixed-port 声明，不保留配置原文。
- **验证**：只测已发现的本机候选，去重后最多 6 个。通过本机 HTTP 代理访问官方聊天、登录页，两项匿名 HTTPS 均返回 2xx / 3xx 才可入选。多个可用候选或已有匹配隧道时不默认切换。改动前再核对来源、端口和双站结果。用户级 Windows 代理会影响其他程序；它不会覆盖所有应用的独立配置。没有已知端口时不猜测、不创建 .env。
- **文件**：分别核对包状态、主程序和内置服务文件是否存在且非空；不宣称验证所有程序字节。应用本体问题引导使用 [Windows 应用修复](https://support.microsoft.com/zh-cn/windows/apps/repair-apps-and-programs-in-windows)（如可用）或商店更新。不会覆盖 WindowsApps，也不将缺少可选的 config.toml 判为故障。
- **配置**：只支持部分顶层 model、model_provider、model_reasoning_effort、openai_base_url 的空赋值、未闭合引号、不合法裸值或完全相同的重复行。最多隔离 3 行；过滤复杂文件；要求修复后整份 TOML 可解析且预演恢复与原始字节完全一致。手动修复自定义模型入口需要另外选中。

## 全局代理、虚拟网卡（TUN）要不要开？

工具只给建议，不替你切换 VPN、安装驱动或重写路由。首页点“查看建议”可见依据。

| 实际情况 | 全局代理 | 虚拟网卡（TUN） |
|---|---|---|
| Codex 能正常收发 | 保持原模式 | 保持现状，无需额外开启 |
| 网页能用，只有 Codex 一直重连 | 先核对分流，必要时在原 VPN 中临时试全局 | 先不动 |
| 试过全局仍只有网页能用 | 先恢复原模式 | 先确认是否已开；支持、设备允许且未开启时可单独试，有隧道路由时先检查原有隧道 |
| 网页和 Codex 都不通 | 先检查原 VPN 连接 | 暂不切换 |

一次只改一个选项，每次在官方 Codex 中验证能否收到回复，无改善就还原。全局指 VPN 客户端的分流模式，和 Windows 的手动代理并非同一开关。它和 TUN 都可能影响其他程序。若有明确的满载、用量、登录、代理认证或服务故障提示，先处理该提示。返回“选择实际使用情况”可清除此前的报错选择。

普通检查沿用 [.NET 默认代理](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpclient.defaultproxy?view=net-10.0)，不额外强制直连。用 Windows 的 [GetBestInterfaceEx](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getbestinterfaceex) 查询本机到聊天域名解析地址的路由。网卡类型、名称和路由仅供参考，无法识别所有 VPN，也不证明某条消息实际经过某个接口。报告不含端口、网卡名称或 IP 地址，不访问第三方查 IP 服务。

匿名首页单项未响应、匿名 WebSocket 未确认、环境代理与手动代理设置不同，不再单独触发“异常”。反馈收发正常时会保留端口、探测错误等证据并标为“仅参考”，不会把探测失败涂成正常。更改 Windows 手动代理的预检仍要求两个 HTTPS 端点都通过。

## 容易混淆的报错

| 提示 | 建议 |
|---|---|
| 账户身份验证不可用 / app-server | 点击“账户身份验证不可用”，检查服务，可确认重启并复检。服务有响应但无登录态时使用官方登录；主界面异常而独立探针正常时检查桌面端及工作区。 |
| Selected model is at capacity | 临时满载与额度耗尽不同。保留原任务，稍后重试或在官方菜单选择另一个当前可用模型。工具不能增加远端容量，也不会偷偷换模型、重发或重置账号。 |
| 正在重新连接 | 如果同时出现明确容量提示，优先按容量处理。单纯超时则核对系统代理、原有客户端监听的本机 HTTP 端口、登录与聊天端点及官方公告。 |
| 更新卡住 | 核对已注册版本和实际运行版本。用商店更新、系统设置中的“修复”（如有）。更新、卸载、重装及“重置”不由工具自动执行。 |

## 修改边界

- **迁回 C 盘**：只处理官方 Windows 包族 OpenAI.Codex_2p2nqsd0c76g0。C 盘必须是系统卷，源盘和目标盘都已挂载为 Appx 卷；目标盘至少预留 2 GB，仍需满足 Windows 的实际空间要求。通过系统包管理器移动应用及它管理的数据，需要 UAC。不会搬动项目目录、修改全局默认安装盘或接管 WindowsApps 权限。装在 D 盘本身不等于故障。
- **网络**：检测会测试候选，但仅在确认后才更改当前用户手动代理。支持 127.0.0.1 上的既有 HTTP / 混合代理，仅在本机手动端口失效、无匿名响应、未选 VPN 使用场景且未识别隧道时提供停用选项，仍需明确确认。先验证聊天、登录首页的 HTTPS 状态，再写入、回读并复测；不会联网扫描任意端口范围。自动配置脚本、非本机或复杂分协议代理、已检测到的管理策略仅提示。确认更改会影响使用该系统设置的其他应用并暂时停用自动检测。保留代理例外列表，不改 VPN、DNS、证书或环境中的 HTTP_PROXY。环境变量和单应用路由仍可能优先。
- **自定义入口**：只注释可安全解析的顶层 model_provider、openai_base_url 与关联 model，保留配置档案、MCP、项目信任等。用户级 OPENAI_BASE_URL 在明确选择时才移除，仅支持不带凭据、查询参数的简单根地址。包含复杂定义或符号链接时可能跳过。已有终端可能需要重新登录 Windows 才能刷新环境。不删除 auth.json、API Key 或聊天。
- **恢复**：首次写入前，用 Windows 当前用户 DPAPI 加密保存更改元数据。目录为 %LOCALAPPDATA%\AYai\CodexRescue\Restore。配置文件按原始字节哈希及标记行可逆处理，不复制整份配置、密钥或聊天。外部更改、丢失源盘、取消 UAC 或软件包升级可能使恢复中止；记录保留以供核查。系统迁移不是文件备份，重要项目仍请事先自行备份。

## 数据与判断

- 工具没有自建后端、跟踪代码或自动上传。匿名检测会访问 chatgpt.com、auth.openai.com、status.openai.com；证书由系统验证，不携带浏览器 Cookie。厂商端点可能要求认证或触发验证，匿名 WebSocket 没握手只列为待确认，不证明对话故障。官方状态是汇总指标，不代表单个模型余量。
- 检查账户时，使用注册包内的 codex.exe 启动独立 stdio app-server，调用 account/read（不强制刷新）、model/list 和适用的 account/rateLimits/read。官方服务可按自身机制使用现有登录态、网络和日志；工具不读取凭据文件，不记录 RPC 原文。与前台会话可能不同；若独立检查超时或未返回状态，仅标记“未验证”，不等于登录失效。模型名称采用保守过滤；额度仅参考兼容窗口，不同工作区及产品另计。自定义入口或配置不明时跳过探针。
- 报错文字在本地分类，报告仅含筛选后的状态，不含剪贴板原文、邮箱、密钥、完整路径或代理地址。分享前请先自己检查。本工具的帮助页含明确标识的外部教程，只有主动点击才访问。

## 构建和验证

Windows x64，.NET 10 SDK（见 global.json）。源码使用 MIT 许可，Tomlyn 与 .NET 许可见 NOTICES.txt，亦内嵌在帮助页中。未做代码签名，发布给其他用户前应完成跨卷与代理真机验证、签名和 SHA-256 校验。

~~~powershell
.\build.ps1 -Test -Publish
.\tests\smoke-published.ps1
.\out\win-x64\Rollback.cmd --verify
~~~

首个命令执行单元测试、WPF 渲染、隔离恢复测试并生成 out\win-x64 下的自包含程序。第二个命令仅启动、核对并关闭本工具的主窗口和恢复窗口。第三个命令只对临时的自定义入口与错误语法 TOML 做写入及还原，不更改系统设置。测试中的 D→C、系统代理写入均为模拟。真机验收表见 docs/field-test.md。

~~~powershell
# 只检测并导出新文件；目标不能已存在。可选 --without-account 跳过官方探针。
# 将 --report 换为 --smart-report 可增加本地候选代理匹配，仍不应用更改。
Start-Process .\out\win-x64\AYai-Codex-Rescue.exe -ArgumentList '--report example.txt --without-account' -Wait
~~~

[OpenAI 登录与模型协议](https://learn.chatgpt.com/docs/app-server) · [满载说明](https://help.openai.com/en/articles/10258669-troubleshooting-model-feature-access) · [网络要求](https://help.openai.com/en/articles/9247338-network-recommendations-for-chatgpt-errors-on-web-and-apps) · [Windows 应用迁移](https://learn.microsoft.com/en-us/powershell/module/appx/move-appxpackage) · [AYai 教程中心](https://aiytw.com/guide)
