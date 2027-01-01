# 后续计划 / Roadmap

本文件随仓库同步，换机器 `git clone` 后即可看到。内部设计文档仍在本地 `docs/`（被 `.gitignore` 排除，不入库）。

约定：完成一项就删掉对应小节，并把行为变更写进 `CHANGELOG.md`。

> 4.0.4.1 已发布：在线刮削文案对齐 TheOtherDB（启用说明/API Key 名称与说明），默认数据源顺序调整为 IntroDb,Todb,Tidb，旧默认自动归一。
>
> 4.0.4.0 已发布：计划任务「神医助手更新」恢复自动下载校验替换，仅保留一份旧版备份，支持跨主版本（带最低 Emby 版本检查）。
>
> 4.0.3.0 已发布：在线刮削新增 TheOtherDB（TODB）第三数据源与可选 Todb API Key；在线刮削（IntroDB / TheIntroDB / TODB）统一走插件网络代理设置，默认刮削白名单覆盖三源。
>
> 4.0.2.0 已发布：精简设置与移除多项旧功能（最低支持 Emby 4.10）、4.11 设置页排版与片头关键词黑名单适配、卡片总集数/豆瓣徽章修复、品牌行恢复 💎。下方各版本段保留当时发布记录，不改写历史。

## ✅ 4.0.4.1 已发布（2027-01-01）

- 用户确认发版后打 tag `v4.0.4.1`（指向 `508da4b`），Build Plugin [`53091234563`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/53091234563) 与 Test [`53091225765`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/53091225765) 均成功；CI 校验 `v4.0.4.1 == v + csproj Version`。
- Release [`StrmAssistantPlus v4.0.4.1`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.4.1) 已发布，资产 `StrmAssistantPlus_v4.0.4.1.dll`（8,375,296 B，SHA-256 `011325d999ddc0ceac1f0a4c61f3d981e9cf18365be10699449f09b1d46e42d5`，与发布 digest 一致）。
- 本地候选 8,373,760 B / SHA-256 `98dfbe9806bc230bed4b72e7fc0d216afd8dcfa8cbe768941f4b956f576467d3`（CI 构建环境差异）。
- 变更：在线刮削文案对齐 TheOtherDB（启用说明改为从 TheOtherDB、IntroDB、TheIntroDB 补齐；密钥项更名 TheOtherDB API Key，说明与前两源统一）；默认数据源顺序改为 IntroDb,Todb,Tidb（国内建议 Todb,IntroDb,Tidb）；旧默认 IntroDb,Tidb 与 IntroDb,Tidb,Todb 自动归一，自定义顺序保留。
- 验证：975/975 测试通过，Release 0 警告 0 错误；4.10.3.0 实机设置页 4 条新文案全部生效、旧文案消失（4.11 留给 Lite 实机测试，未动）。
- 代码提交：`c84d35e`（文案与默认顺序）、`508da4b`（版本准备）、docs 发布记录提交。

## ✅ 4.0.4.0 已发布（2026-12-31）

- 用户确认发版后打 tag `v4.0.4.0`（指向 `53f4747`），Build Plugin [`52981883830`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/52981883830) 与 Test [`52981877127`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/52981877127) 均成功；CI 校验 `v4.0.4.0 == v + csproj Version`。
- Release [`StrmAssistantPlus v4.0.4.0`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.4.0) 已发布，资产 `StrmAssistantPlus_v4.0.4.0.dll`（8,375,296 B，SHA-256 `44503c842404d4ec7d6cc84cb9c30e08f11b05f3f83001eb7f7f9c5b3ecfa227`，与发布 digest 一致）。
- 本地候选 8,373,760 B / SHA-256 `606b5710ba48176fbd999c456358d1c4e70ba5b6ad5452535415989a13157902`（CI 构建环境差异）。
- 变更：计划任务「检查插件更新」更名「神医助手更新」并恢复自动更新（下载→大小/SHA-256/程序集名/版本校验→备份替换→提示重启，不自动重启）；备份只保留 1 份（含清理旧手工 .bak）；跨主版本同样更新，替换前读取新 DLL 的 `MinRequiredEmbyVersion`，当前 Emby 不满足或无法读取时只通知；磁盘已是新版时跳过防重复替换；GitHub API 限流回退页面无摘要时只通知手动更新。
- 验证：972/972 测试通过，Release 0 警告 0 错误；4.11 停用 Lite（改名 `StrmAssistantLite.dll.bak`），4.10.3.0 / 4.11.0.28 仅加载 Plus 且 Healthy 34 patches，任务列表仅一个「神医助手更新」；4.10 真实在线更新端到端（临时 4.0.2.0 测试版→下载官方 v4.0.3.0 资产 200→校验替换→备份 4.0.2.0→清理 5 份旧备份只留 1 份→重复触发走“磁盘已是新版等待重启”跳过），测完已恢复最终新构建。
- 代码提交：`6719f0f`（功能）、`53f4747`（版本准备）、docs 发布记录提交。

## ✅ 4.0.3.0 已发布（2026-12-31）

- 用户确认发版后打 tag `v4.0.3.0`（指向 `746d67f`），Build Plugin [`52951898536`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/52951898536) 与 Test [`52951883848`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/52951883848) 均成功；CI 校验 `v4.0.3.0 == v + csproj Version`。
- Release [`StrmAssistantPlus v4.0.3.0`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.3.0) 已发布，资产 `StrmAssistantPlus_v4.0.3.0.dll`（8,353,280 B，SHA-256 `eac7491a7f5935e83b2a4b2a153208b0fd0ad251cd64d60598417f8d8c4f02bc`），FileVersion 与 ProductVersion 均为 4.0.3.0。
- 本地候选 8,351,744 B / SHA-256 `ac9da7ed70b95465478cb9d09f9ce9a6301f1b907e509818bb3803b6a93fc06f`（CI 构建环境差异，与 4.0.1.6–4.0.2.0 同现象）；两端版本元数据一致。
- 变更：在线刮削新增 TheOtherDB（TODB）第三源（TMDB 定位、按片长匹配播放版本、只映射 intro/credits、秒转毫秒）；新增可选 `TodbApiKey`；新增 `ScrapeProxy` 共享代理解析，IntroDbApi 自建 HttpClient 与 curl 子进程均遵循插件 Global/ScrapeOnly 白名单；默认刮削白名单追加 `introdb.app`、`theintrodb.org`、`theotherdb.org`（旧默认值自动升级）；TODB 请求优先系统 curl 规避 Cloudflare 对 .NET TLS 指纹的挑战。
- 验证：944/944 测试通过，Release 0 警告 0 错误；4.10.3.0 / 4.11.0.28 实机端到端均 `Requests: Todb=167, IntroDb=57, Tidb=53`、164 集写入标记、TODB 0 失败；本地测试代理实机抓包三源 `CONNECT` 均走插件代理。
- 代码提交：`a06d45c`（功能）、`746d67f`（版本准备）、docs 发布记录提交。
- 待用户配合：ARM64 NAS 实机 DLL 哈希与完整功能一致性核对，4.0.3.0 未做 ARM64 实机复验。

## ✅ 4.0.2.0 已发布（2026-12-31）

- 用户确认版本号 4.0.2.0 后打 tag `v4.0.2.0`（指向 `75fedcc`），Build Plugin [`52903126715`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/52903126715) 与 Test [`52903117381`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/52903117381) 均成功；CI 校验 `v4.0.2.0 == v + csproj Version`。
- Release [`StrmAssistantPlus v4.0.2.0`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.2.0) 已发布，资产 `StrmAssistantPlus_v4.0.2.0.dll`（8,329,216 B，SHA-256 `6380e079da0deca17796e3fa56a11e961a4d6806608187e6acf81e38e3a6ffc`），FileVersion 与 ProductVersion 均为 4.0.2.0。
- 本地候选 8,327,680 B / SHA-256 `7cacd972810ae60d22c354b85627ba17b1eb711c44d378139e4ba6b22e6d943c`（CI 构建环境差异，与 4.0.1.6–4.0.1.11 同现象）；两端版本元数据一致。
- 变更：移除 Emby 4.9 兼容（最低 Emby 4.10.0.0，4.9 启动拒绝加载）；移除演练模式、配置导出/导入、插件更新自动下载与 GitHub 配置、豆瓣开放平台 Access Token、首页常用任务与片源体检快捷按钮、调试任务「删除所有人物」；片头关键词黑名单适配 4.11；4.11 设置页排版/分组切块/空标签下拉修复；卡片总集数选择器与豆瓣徽章兜底修复；品牌行恢复 💎。
- 验证：903/903 测试通过，Release 0 警告 0 错误；4.11.0.28 实测（Health `Supported 46 / Running 37 / Healthy 37 / Failed 0`、6 个设置页 200、搜索正常、下发脚本含新锚点与 `.countIndicator`）；4.10.3.0 回归通过（`Supported 47 / Running 37 / Healthy 37 / Failed 0`、页面与搜索正常）。
- 代码提交：`0ad0904`（移除 4.9）、`1fc5c79`（首页精简）、`589d64b`（配置/更新精简）、`d3e0746`（移除演练）、`fdc6da0`（豆瓣 token）、`b6e704e`（调试任务）、`f865a4b`（4.11 关键词黑名单）、`fd3852f`/`04f5d26`/`c0a31c1`（4.11 设置页排版与脚本）、`0742922`（💎）、`4262120`（豆瓣兜底）、`75fedcc`（版本准备）。
- 待用户配合：ARM64 NAS 实机 DLL 哈希与完整功能一致性核对，4.0.2.0 未做 ARM64 实机复验。

## ✅ 4.0.1.11 已发布（2026-12-29）

- 用户确认版本号 4.0.1.11 后打 tag `v4.0.1.11`（指向 `88e22fd`），Build Plugin [`52445167326`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/52445167326) 与 Test [`52444864464`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/52444864464) 均成功；CI 校验 `v4.0.1.11 == v + csproj Version`。
- Release [`StrmAssistantPlus v4.0.1.11`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.11) 已发布，资产 `StrmAssistantPlus_v4.0.1.11.dll`（8,414,720 B，SHA-256 `119dec2626f63ce36c0c7ffab8328fa8901a93ff0b06d3d7af0a84d01fb268cb`），FileVersion 与 ProductVersion 均为 4.0.1.11。
- 本地候选 8,414,208 B / SHA-256 `0ed3554d75be5ec5ab7d29ae5a9c5fd8e24eec1207846271ed0b8a0a02a70ebc`（CI 构建环境差异，与 4.0.1.6–4.0.1.10 同现象）；两端版本元数据一致。
- 变更：移除 `DirectLinkOptions.EnableMultichannelAudioCompatibility` 开关（多声道守卫内置，HLS 仍交 Emby 转码、保持源声道数）；片源体检 Fake4K 阈值 `longEdge < 2560`、任务只写 JSON 报告、Markdown 首页按需导出（Top 300）；适配基线声明同步为 Emby 4.11.0.28。
- 验证：945/945 测试通过，Release 0 警告 0 错误；本地 4.10.3.0 / 4.11.0.28 实测通过（4.11.0.28：Health `47/37 Healthy Failed=0`，中文/拼音/繁体/TMDb ID/IMDb ID 搜索均 200，音乐与视频直链 302、HLS 守卫、片源体检任务正常）。
- 代码提交：`83fdd50`（移除多声道开关）、`a2d956f`（体检降噪）、`eaaa45e`（版本准备）、`88e22fd`（适配基线 4.11.0.28）。
- 待用户配合：ARM64 NAS 实机 DLL 哈希与完整功能一致性核对，4.0.1.11 未做 ARM64 实机复验。

## ✅ 4.0.1.10 已发布（2026-12-21）

- 用户确认版本号后打 tag `v4.0.1.10`，Build Plugin [`50735348347`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/50735348347) 与 Test [`50734327809`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/50734327809) 均成功；CI 校验 `v4.0.1.10 == v + csproj Version`。
- Release [`StrmAssistantPlus v4.0.1.10`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.10) 已发布，资产 `StrmAssistantPlus_v4.0.1.10.dll`（8,417,280 B，SHA-256 `14e998dabb89aece784d2882c786ae3e86e552c1b412b1194cb13ddbdd91639f`），FileVersion 与 ProductVersion 均为 4.0.1.10。
- 本地候选 8,416,768 B / SHA-256 `f4f186f0109adc41929046ab108816a50a6dd7a3502c16565b7564f5699571d9`（CI 构建环境差异，与 4.0.1.6–4.0.1.9 同现象）；两端版本元数据一致。
- 适配基线 Emby 4.11.0.27：4.11.0.27 把 `GetJoinCommandText` 从 5 参改成 7 参，补齐 7 参签名变体并让 4.11 路径统一使用位置参数 postfix（5/7 参均适用），修复所有搜索 HTTP 500；4.10.3.0 回归正常。
- 诊断语义：4.11 上由原生 `MarkerDetector` 接管的 `FingerprintApi` 归入 `Skipped`（不适用），不再计入 `Unsupported`；4.11 Health 为 `Supported 46 / Unsupported 0 / Skipped 10`。
- 全量 **942/942** 测试通过，Release 构建 0 警告 0 错误；4.11.0.27 冒烟 Health `Total 47 / Healthy 37 / Failed 0`，搜索与 9 个关闭模块冒烟正常；4.11.0.26 回退回归正常。
- 代码提交：`4fa1c09`（4.11.0.27 中文搜索适配）、`b29239a`（4.11 诊断语义）、`f96ef5c`（版本准备）。
- 待用户配合：ARM64 NAS 实机 DLL 哈希与完整功能一致性核对，4.0.1.10 未做 ARM64 实机复验。

## ✅ 4.0.1.9 已发布（2026-12-18）

- 用户确认版本号后打 tag `v4.0.1.9`，Build Plugin [`50225483669`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/50225483669) 与 Test [`50225436466`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/50225436466) 均成功；CI 校验 `v4.0.1.9 == v + csproj Version`。
- Release [`StrmAssistantPlus v4.0.1.9`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.9) 已发布，资产 `StrmAssistantPlus_v4.0.1.9.dll`（8,416,256 B，SHA-256 `17c2eae727e67f9feba27937d440356fe6b281dda450c4a86b869d491664042e`），FileVersion 与 ProductVersion 均为 4.0.1.9。
- 本地候选同为 8,416,256 B / SHA-256 `e090027f3e7ab28bded1a4d0091a51f493b93d5ae4de59e47026b53093d703c1`（CI 构建环境差异，与 4.0.1.6 / 4.0.1.7 / 4.0.1.8 情况一致）；两端版本元数据一致。
- 适配基线 Emby 4.11.0.26：4.11 的 `MediaInfoApi` 改用启动时缓存的强类型委托，`ReversePatch Failed = 0`，性能路径恢复 optimal；4.10 及更早版本保留原 ReversePatch 路径。
- 演练模式收窄：社区评分统一始终写回，演练只拦截破坏性操作；「同步评分数据」任务名与 Task Key 不变，只补描述与设置页说明。
- 全量 **940/940** 测试通过，Release 构建 0 警告 0 错误；主实例 4.11.0.26 冒烟 Health `Total 47 / Healthy 37 / Failed 0`，中文/拼音/TMDb 精确搜索、标记保护与 MultiVersion 正常。
- 代码提交：`4786cca`（发布记录对齐）、`a4254d7`（MediaInfoApi 委托）、`ebce852`（基线与文案）、`daf793e`（演练收窄）、`b40796f`（版本准备）。
- 待用户配合：ARM64 NAS 实机 DLL 哈希与完整功能一致性核对，4.0.1.9 未做 ARM64 实机复验。

## ✅ 4.0.1.8 已发布（2026-12-10）

- 打 tag `v4.0.1.8`，Build Plugin [`48494146387`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/48494146387) 与 Test [`48494022776`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/48494022776) 均成功。
- Release [`StrmAssistantPlus v4.0.1.8`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.8) 已发布，资产 `StrmAssistantPlus_v4.0.1.8.dll`（8,413,696 B，SHA-256 `406135d1627b34933ca944a7cdfcce6484ef75cc51d0df5a13e0d1066fbb1ab7`），FileVersion 与 ProductVersion 均为 4.0.1.8。
- 本地候选 `8,413,184 B` / `c36590f4…`（CI 构建环境差异，与 4.0.1.6、4.0.1.7 情况一致）；两端版本元数据均为 4.0.1.8。
- 对外声明 Emby 4.11.0.24。4.11 实机 `Total 47 / Supported 46 / Running 37 / Failed 0`，唯一 unsupported 为 `FingerprintApi`（4.11 用原生 `MarkerDetector` 取代 `AudioFingerprintManager`，且该选项关闭）；4.10.3.0 为 `47 / 47 / 37`，运行数两版持平。
- 修复 4.11.0.24 深度删除：该版本 `LibraryManager` 私有成员名被混淆成不可见 Unicode 控制符，MonoMod 按名字解析成员引用返回 null，整个类无法 Harmony 补丁；改为钩未混淆的 `BaseItem.GetDeletePaths`（BaseItem / MusicAlbum / MusicArtist 三处）+ `ILibraryManager.ItemRemoved` 决定时机，删除通知一并迁移。
- 代码提交：`8115f4a`（测试实例目录、部署路径、适配基线）、`23e0a45`（深删改钩 + 队列与测试）、`260053a`（版本与文案）。
- 全量 **931/931** 测试通过，Release 构建 0 警告 0 错误；4.11 实机深删端到端验证通过（符号链接条目删除后目标文件连带删除）。
- 待用户配合：ARM64 NAS 实机 DLL 哈希核对。

## ✅ 4.0.1.7 已发布（2026-12-01）

- 用户确认后打 tag `v4.0.1.7`，Build Plugin [`46576446436`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/46576446436) 成功（Test [`46573500026`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/46573500026) 亦成功）。
- Release [`StrmAssistantPlus v4.0.1.7`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.7) 已发布，资产 `StrmAssistantPlus_v4.0.1.7.dll`（8,381,952 B，SHA-256 `774d848e4515421e3f7ccc24ab67c54004c4024bf74d250c78dd3b0e8e315c37`），FileVersion 与 ProductVersion 均为 4.0.1.7。
- 本地候选 DLL 同尺寸但哈希 `47b72f91…2bc`（CI 构建环境差异，与 4.0.1.6 情况一致）；两端版本元数据均为 4.0.1.7。
- 对外声明 Emby 4.11.0.21；4.11.0.21 实机 34 patches / Healthy / `Failed=0` / 搜索与标记保护通过。
- 代码提交：`ffc5659`（按标记类型保存章节 + 4.11 指纹队列短路）、`8915d0a`（音乐专辑封面物化）、`5d7539b`（远程 ISO 弱网采样预算自适应）；版本 `3ece5da`、文档 `a7806d1`。
- 全量 **902/902** 测试通过，Release 构建 0 警告 0 错误。
- 待用户配合：ARM64 NAS 实机 DLL 哈希核对、真实 NAS 源片尾复验。

详细论证（反编译行号、冒烟表、回滚步骤）在本地 `docs/architecture/emby-4.11.0.21-and-backlog-plan.md`。

## ✅ 4.0.1.6 已发布（2026-11-30）

- 发布提交 `81d7196`，tag `v4.0.1.6`；Build Plugin [`46378641125`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/46378641125) 与 Test [`46361914362`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/46361914362) 均成功。
- Release [`StrmAssistantPlus v4.0.1.6`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.6) 已发布，资产 `StrmAssistantPlus_v4.0.1.6.dll`（8,376,832 B，SHA-256 `61dc2f9a1a54b193a85c1b73d4c804e24b428702ee7b033631af84fee2e8e86f`），FileVersion 与 ProductVersion 均为 4.0.1.6。
- 音乐右键菜单支持 `Audio`、`MusicAlbum`、`MusicArtist`、`MusicGenre` 批量提取/删除媒体信息。
- JSON 新增歌曲元数据快照，覆盖歌曲名、专辑、艺术家、流派、音轨号、碟号、年份、Provider ID 与主图恢复。
- 新增默认关闭的“音乐元数据快照”开关；开启后缺失快照的音频进入提取/补漏候选，关闭时保持原影视逻辑。
- 4.10/4.11 隔离音乐库验收通过：批量展开、JSON 生成、数据库清空后的字段/封面恢复、缺失快照补建均正常。
- 4.11 原生未提供专辑封面 DTO 回退；为避免批量 DTO hook 卡死，本批不实现封面回退。
- 多声道音频兼容转码默认开启，可关闭 HLS/AAC 双声道限制；4.11 Universal Audio 目标按签名回退定位。
- 全量 **892/892** 测试通过，Release 构建 0 警告 0 错误；本地候选 DLL `8,376,320 B`，SHA-256 `c817de2e9d8b80b82cb1213921a0a04a47cb9c4d194446db5d31ea198ac2068f`，与 CI 产物哈希不同但版本元数据均为 4.0.1.6；4.10/4.11 启动均 `Healthy`。
- 隔离库、媒体样本与临时配置已清理，原始配置哈希全部恢复；ARM64 完整功能一致性未验证。

## ✅ 4.0.1.5 已发布（2026-11-29）

- 发布提交 `f224200`，tag `v4.0.1.5`；Build Plugin [`46254987416`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/46254987416) 与 Test [`46254894531`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/46254894531) 均成功。
- Release [`StrmAssistantPlus v4.0.1.5`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.5) 已发布，资产 `StrmAssistantPlus_v4.0.1.5.dll`（8,364,544 B，SHA-256 `78f1d2cd923ce7fb2ccdec099fa33a9331d3fbac2a7f671a04524bb51c461d53`）。
- 完善 4.11 独占提取门禁、播放边界放行与可选严格探测拦截，修复外挂字幕同路径修改检测；恢复 Provider ID 精确搜索并新增独立剧集汇总通知。
- 全量 **871/871** 测试通过，Release 构建 0 警告 0 错误；4.10/4.11 真机验收与最终候选启动 `Healthy` 通过。
- 本地候选 DLL `8,364,032 B`，SHA-256 `bc367e98ebf15d7b395dde0d1735347c6696a7eabc363ff89b6a1892c2d403be`，与 CI 产物哈希不同但版本元数据均为 4.0.1.5；ARM64 完整功能一致性未验证。

## ✅ 4.0.1.4 已发布（2026-11-29）

- 发布提交 `b683223`，tag `v4.0.1.4`；CI run [`46225661219`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/46225661219) 成功。
- Release [`StrmAssistantPlus v4.0.1.4`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.4) 已发布，资产 `StrmAssistantPlus_v4.0.1.4.dll`（8,351,232 B，SHA-256 `d4af4720f5f327aba2485d2db4537e332f3290070d281015568acbf0cf9800e5`）。
- 三语设置与提示完成精炼，恢复完整免责声明，移除选项搜索面板；修复 4.11 指纹任务隐藏接口、TMDb 空 `MetadataLanguage` 异常、版本删除原因提示与空体检报告状态。
- 全量 **850/850** 测试通过，Release 构建 0 警告 0 错误；本地候选 SHA-256 `01d8d895745b4dd932f3712647b0f7c1efcdcfc756ad8b3c08a6328fbc20b319`，与 CI 产物哈希不同但版本元数据均为 4.0.1.4。
- 4.11 运行时验收基于同代码的 4.0.1.3 热修复构建：43 模块初始化、Healthy、Edge 设置页与计划任务检查通过，TMDb 空引用未复现。
- 4.0.1.4 尚未部署到 NAS 或 4.10 实例；ARM64 完整功能一致性未验证。

## ✅ 4.0.1.3 已发布（2026-11-28）

- 发布提交 `cfb5085`，tag `v4.0.1.3`；CI run [`46131759145`](https://github.com/wabisabi926/StrmAssistantPlus/actions/runs/46131759145) 成功。
- Release [`StrmAssistantPlus v4.0.1.3`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.3) 已发布，资产 `StrmAssistantPlus_v4.0.1.3.dll`（8,344,576 B，SHA-256 `058caf890ba184e6db04016f71503dc6755782fd6d9fc3ded396f9dd3baf6eb6`）。
- 本地最终构建 SHA-256 `ce9245d5a0659b36f723a9171af29f0c212067697510599b1d5db8912fd6ad0e`；跨机器 CI 产物哈希不同，但 Assembly/File/Product Version 均为 4.0.1.3。
- 全量 **848/848** 测试通过，Release 构建 0 警告 0 错误；4.11 Edge 设置页与计划任务运行时验收通过。
- ARM64 NAS 基础部署通过：43 个模块初始化、Healthy、ffprobe 自检成功、后台任务 Idle；用户确认基本测试暂未发现问题。因未提供 NAS DLL 哈希，4.0.1.3 的 ARM64 完整功能一致性仍未承诺。
- ARM64 环境观察：豆瓣连续反爬后按设计熔断 6 小时，建议配置有效 Cookie 或暂停豆瓣刮削；TMDB 域名超时属于 NAS 代理/DNS/外网路由问题；IntroDB 连续 50 集无数据后跳过为预期行为，启动 503、FFmpeg 空错误输出与 NVENC 检测失败可忽略。

## ✅ Emby 4.11 适配主线已完成（2026-11-26）

- 4.11.0.19 真机：34 enabled patches、Healthy、`Failed=0 / WithErrors=0`；MovieDb、DTO、章节、ISO、截图、中文搜索恢复。
- 4.10.2.0 同构建：原配置 33 enabled patches、Healthy、`Failed=0 / WithErrors=0`；开启中文搜索为 34，同时开启通知为 35，均 Healthy。
- 单测 848/848 通过；Release 构建 0 警告 0 错误。
- 单标题 ISO、DTO 无图人物过滤、ImageCapture 主图/背景图、章节标记恢复均完成内容级验收。
- 新增修复：补丁错误不再假报 Healthy；多版本合并/拆分逐库查询与重复判定；4.11 UDP 自定义发现响应序列化；STRM 片头检测范围与 MarkerDetector 放行；空元数据语言下的 TVDB 与单集 DTO 空引用防护；4.11 外挂字幕扫描与合集自动建库拦截恢复。
- 发布前安全收尾：深删路径边界与目录保护、多版本 ID 冲突保护、截图原子替换、核心 API 健康生命周期、操作反馈与 DryRun 通知。
- 关闭功能 smoke：MergeMultiVersion、ServerSideVersionLabel、CustomLocalDiscovery（4.10/4.11）、深度删除自定义通知通过。
- 4.11 通知保留原生分组与插件自定义通知；剧集摘要注入确认为不可靠，已跳过相关钩子。4.10 完整通知补丁可用。
- 明确限制：4.11 不挂批量 DTO、不 patch `SaveChapters`；ExclusiveExtract 保持受限模式并关闭；插件指纹使用原生检测。
- `UnlockIntroSkip` STRM 修复通过：真实片头样本两集均被原生任务选中；合成片尾样本的普通 MP4、本地 STRM 与本机 Range STRM 均写入 `CreditsStart` 标记。
- 真实片尾内容验收通过：隔离 4.11 层级库使用《隐秘而伟大》S01E08/E15 真实 1080p H264 STRM，原生 `Detect Credits` 2 分 20 秒完成，分别写入 `CreditsStart=43:07.648` 与 `43:01.056`，均距片尾约 2 分 24 秒；条目 API 返回 `MarkerType=CreditsStart`，FullRefresh 后标记保留。Edge 播放器视觉验收通过，在 `CreditsStart` 处显示“继续观看 / 下一集”覆盖层。
- 测试 Webhook、临时库、smoke 媒体、STRM 片尾隔离实例、空语言小库、最终字幕/合集验收小库与 Range 服务均已清理；4.10 无效 `simple.dll`、历史 DLL 备份与临时回滚副本已删除。仅余数个被 Windows 句柄锁住的空缓存目录，无数据库、配置或媒体残留。
- 4.11 适配、STRM 片尾、空引用防护、外挂字幕恢复、合集自动建库拦截，以及本轮安全修复、普通刷新标记保护、真实片尾验收和 TheIntroDB mapping 均已推送到 `main`。未升版本、未打 tag、未发版。
- 最终候选 DLL SHA-256 `d5ef26482215981e2154c139de0db6decf607a2620d8e06b961cf8292ead22a7` 已部署到两套测试实例；4.10/4.11 最终回归均 Healthy、Failed/WithErrors 为 0，搜索、DTO、章节刷新保护与合集拦截通过。
- 本地详细交接：`docs/handoff.md`；实测方案：`docs/architecture/emby-4.11-adaptation-plan-verified.md`（`docs/` 不入库）。

## ✅ TheIntroDB v4 mapping 集序转换已完成（2026-11-27）

- 仅在 `tvdb_id` 路径传递 `mapping`；`Aired → official`、`Dvd → dvd`、`Absolute → absolute`。
- 4.11 优先读取 `Series.SeriesOrder`（`fileorder` ProviderId，如 `Tvdb-2_dvd`），旧版本回退 `Series.DisplayOrder`。
- 已有 `tvdb_episode_id` 精确锁定的单集不传 mapping；TMDB/IMDb 路径保持原行为。
- 服务端返回 400 时去掉 mapping 重试一次，仍失败则按原失败分类处理。
- 新增 29 项 mapping 测试，全量 **848/848** 通过；最终候选 DLL SHA-256 `d5ef26482215981e2154c139de0db6decf607a2620d8e06b961cf8292ead22a7`。
- 隔离 4.11 库内容级对照通过：《三国演义》absolute 与 official 均写入 03:00；《笑傲江湖》DVD 返回 400 并回退 official，均写入 01:30。mapping 轮 6 次请求、无 mapping 基线 4 次请求，两轮 8 条 `#DB` 标记摘要完全一致。
- 4.10 候选启动 `Healthy`，验证旧 `DisplayOrder` 回退路径；最终候选已部署到两套实例并恢复原刮削范围。
- 本地 248 部 TVDB 剧中 51 部有提交，但无一部同时具备可用 DVD/absolute 集序；改用 TheIntroDB 覆盖率与 TVDB 集序代理反向筛选，找到真实样本 **The Office US（TVDB 73244）S04E09**。自建虚拟库端到端验收：DVD 只写 `CreditsStart=21:39.817`；official 写 `IntroStart=02:35.004`、`IntroEnd=03:04.004`、`CreditsStart=21:30.864`，证明 mapping 会改变实际落库内容。
- 播放器视觉：Edge 播放《隐秘而伟大》S01E08 真实 1080p H264 STRM，在临时 `CreditsStart=43:07.648` 处显示“继续观看 / 下一集”片尾覆盖层；临时标记已删除。

## ✅ 安全、稳定性与设置页修复已完成（2026-11-27）

- P0：版本删除统一逐目标鉴权与只读预览；文件、元数据和本地深删目标暂存后提交数据库，失败可回滚；符号链接目标必须位于授权媒体库范围内。
- P1：集中式插件关闭、禁用态副作用隔离、FTS Restore 保留、队列许可与字幕取消传播、配置原子保存与损坏文件保护均已实现。
- P1：批量扫描合并候选查询，强制重提取标记批量原子写入；ISO 元数据增加 128 个 playlist / 4 MiB 上限；STRM 直链 302 改异步并复用连接。
- P2：IntroDB 缓存限制 512 条并回收过期项；补丁健康状态同步功能开关；章节序列化纳入后台任务跟踪；代理状态重开页面保留；HDR 子开关随总开关启用。
- 设置页搜索兼容 `genericui` 路由，使用可迭代的 `Map` 保存并恢复原始 `style.display`，限定插件配置页；补充三语页面失效提示、搜索文案、演练文本和繁体用词修正。
- 实机验收：P0 删除鉴权、回滚与库外 STRM 目标边界通过；禁用态启动与 FTS Restore 通过；损坏 schema 保留且 Healthy；两个隔离条目批量重提取、产物落盘与标记清理通过；STRM 直链 302、30 秒缓存和失败回退通过。Edge 设置页验证搜索清空后完整恢复、代理状态重开保留、HDR 子开关条件禁用和保存回显。300 条目字幕扫描在处理第 3 个条目时取消，日志出现 `ExternalSubtitle - Item cancelled`，后续条目未写入新字幕，取消传播通过。
- 最终 **848/848** 测试通过，Release 构建 0 警告 0 错误；候选 DLL SHA-256 `d5ef26482215981e2154c139de0db6decf607a2620d8e06b961cf8292ead22a7` 已部署两套实例并 `Healthy`、`issues=0`。ARM64 NAS 基础部署随后通过，4.0.1.3 候选哈希仍待确认。

### 2026-11-28 设置页精简

- 基础设置按“启用与追更 → 任务并发 → 中文搜索 → 内存管理 → 常用任务 → 诊断与维护”排列；内存清理与超限重启合并为一项分组，维护、配置转移、更新与关于合组，重启按钮置于组尾。
- 媒体信息设置拆为“提取范围 → 提取策略 → 信息持久化 → 图像捕获 → ISO 与 HDR → 高级 · 提取控制与性能”；高级功能页的按库播放进度开关并回播放分组。
- 三语新增“高级”“诊断与维护”；LiveTV 直链仍留在网络直链组，选项字段 ID、配置路径与默认值不变。
- 全量 **848/848** 测试通过，Release 构建 0 警告 0 错误；候选 DLL SHA-256 `e8b495a9e5c4f3f20701b97fad69a79915f2cc2468b431cb9a8e32352b8e72e6` 已部署两套实例，4.10/4.11 启动均 `Healthy`，34 个启用补丁初始化成功，配置文件哈希未变化。
- Edge 六页视觉验收通过：4.11 分组顺序正确且自定义剧集通知摘要隐藏，4.10 通知选项保留；搜索清空后完整恢复，保存重开回显正常，LiveTV 直链仍在网络直链组。代码已提交并推送，发版准备中。

### 2026-11-28 设置显隐收敛

- “各媒体库内记录播放进度”并回“播放、清理与安全”，取消单开关高级分组；提取超时保持独立显示。
- 社区评分最低票数仅在 TMDB 来源下显示；无评分时清空与统一按钮仅在来源非“不干预”时显示，MdbList API Key 保持共享可见。
- 4.11“通知与日志”动态改为“日志”；片头指纹组动态改为“片头与片尾检测”，总开关与说明同步更新，隐藏仅旧指纹任务可用的“并行声纹计算”，并在计划任务中隐藏已不支持的旧“检测片头指纹”任务。4.10 保持原显示与原任务。
- 六页描述统一移除，相关三语资源与文案测试同步清理；拆分电影、清除片头、黑名单剧集三个动态结果列表改为有内容才显示，空闲时不渲染空框与间距；基础设置按钮统一为“刷新单集元数据”；全量 **848/848** 测试通过，Release 构建 0 警告 0 错误；候选 DLL SHA-256 `248abe236680fda63b8e10cde94ccc880951f9f7a1abb7db04408ab7ba99ff67` 已更新到 `artifacts/`。
- 4.11 已完成 Edge 运行时验收：顶部空框消失、内存分组合并、页面描述清空，设置按钮与计划任务均显示“刷新单集元数据”；旧指纹任务隐藏随最终 DLL 重启后生效。4.10 本轮未重复验收；代码已提交并推送，发版准备中。

### 2026-11-28 服务端审计修复

- 删除：附属文件改为已知语言/元数据标记白名单；主文件与深删目标均解析目录联接真实目标；接口返回 `Deleted / DryRun / Denied / RolledBack`，前端不再把无操作当成功。
- 识别：DV 几何标注仅用于恰好两条视频流的 MPEG-TS，保留已有 DOVI 标签；MPLS 全部无效时拒绝任意流回退；电影刮削应用媒体库范围。
- 持久化与任务：JSON 同条目原子写并按 `SourceItemId` 恢复多个源；全局清除覆盖所有标记来源，非法 `#DB` 不再复活；批量任务取消后排空 worker，强制重提取标记仅成功后清除。
- HTTP 与配置：Range 校验 `Content-Range`、`Content-Length` 和完整正文；视频/LiveTV 必需请求头回退中转；签名 URL 保留原始 query；配置成功落盘后再应用运行时副作用。
- 小项：单集刷新按所选元数据/图片范围分别替换；forced/SDH 可独立修正；元数据内存缓存按 6 小时过期。
- 实机证据：隔离库 DryRun 返回 `DryRun` 且文件不变；实际删除只移除本版本 MKV/NFO/SRT，其他版本附属文件保留；双源 JSON 恢复到两个条目；签名 302 保留 `+` 与 `%2B`；两套实例 Health/HookSelfTest 均无启用模块错误。
- 外部播放器与硬件方案（CoreELEC、魔改 VLC、CineFuze、CB1 FEL、晶晨注入）不纳入本仓修复范围；ARM64 NAS 基础部署已通过，4.0.1.3 候选完整功能一致性未承诺。

## ✅ 4.0.1.2 片头片尾清除与电影补缺已发布（2026-11-20）

- 功能提交 `b02092f` → `Test` run `44690493786`（Windows + Linux 双 job）全绿；
  发版提交 `0a715c0` → `Test` run `44691032908` 全绿 → tag `v4.0.1.2` →
  `Build Plugin` run `44691071173` 成功 → Release
  [`StrmAssistantPlus v4.0.1.2`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.2)
  已创建，资产 `StrmAssistantPlus_v4.0.1.2.dll`（8,215,040 B，sha256 `5b230600…`，FileVersion 4.0.1.2）。
- 本机 Windows 实测：播放探测关闭时清除按钮可见；电影/单集菜单清除流程到达服务端；
  任务候选 `8 series, 442 movies` 与按新规则计算一致，启动后立即取消、无写库；567 项单测通过。
- **不要移动或重打该 tag**。

## ✅ 4.0.1.1 片头片尾刮削 404 分类已发布（2026-11-17）

- 提交 `82bff1f` → `Test` run `44035367020`（Windows + Linux 双 job）全绿 → tag `v4.0.1.1` →
  `Build Plugin` run `44035376015` 成功 → Release
  [`StrmAssistantPlus v4.0.1.1`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.1)
  已创建，资产 `StrmAssistantPlus_v4.0.1.1.dll`（8,213,504 B，sha256 `c6dd8831…`）。
- 验证：Windows 本机真实 404 三类 code 汇总（`media_not_found=80, no_submissions=72`）；
  NAS 上新传输可用（IntroDb 225 请求成功、写入 116 条标记），TheIntroDB 从 NAS 不可达
  （30 秒超时 → 5 次后熔断），属出网环境限制，非本次改动回归。
- **不要移动或重打该 tag**。

## ✅ 4.0.1.0 ISO 码率 / 语言 / 配置收尾已完成（2026-11-17，Win + NAS 双平台）

同一张真实 4K 原盘的远程 strm（`死侍与金刚狼 (2024) UHD原盘`，7675.4s、2V+6A+10S、
容器 60.9 Mbps）在 Windows 与 NAS 的 Emby 4.10.2.0 上各自 `DeleteMediaInfo` → `ExtractMediaInfo`：

| 平台 | 条目 | 修复前（Emby 等分） | 最终落库 |
|---|---|---|---|
| Win | 28049 | 各 30,428,576 bps | **47,283,051 / 3,584,448 bps** |
| NAS | 287304 | 各 30,428,576 bps | **47,283,051 / 3,584,448 bps** |

用户 BDInfo 真值：4K 基础层 45.20 Mbps、1080p 增强层 3.98 Mbps、视频合计 49.18 Mbps；
当前结果与真值同量级。两端日志一致：`PID count source: uniform-stats`、
`per-stream bitrate from TS byte accounting: 47.28 / 3.58 Mbps`、
`TS video PID bytes: 0x1011=6478656,0x1015=491136 (videoShare=0.8359)`、
`filled 6 audio / 10 subtitle field(s)`、`wrote 1 audio profile label(s)`，无 `probe stream mismatch`。

音频侧同轮补齐：TrueHD 与其 AC-3 核心按顺序对齐并继承语言，6 条音轨 / 10 条字幕全部拿到语言；
按轨道标题与原始文件名写出「配置」文案，TrueHD 为 `Dolby TrueHD + Dolby Atmos`。
注意分母是**全部 PID**（用户明确要求），视频拿 `视频 PID 字节 / 全部 PID 字节` 的份额。

**发版状态**：**已发布**。提交 `80013d6` → `Test` run `44023582529`（Windows + Linux 双 job）
全绿 → tag `v4.0.1.0` → `Build Plugin` run `44024073093` 成功 → Release
[`StrmAssistantPlus v4.0.1.0`](https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.1.0)
已创建，资产 `StrmAssistantPlus_v4.0.1.0.dll`（8,210,432 B）。
CHANGELOG / README 已按最终行为更新；**不要移动或重打该 tag**。详见本地 `docs/handoff.md`。

## 待办

### 1. ISO 采样精度与弱网（P1）

- 远程采样预算自适应（弱网降到 32MB/128 段）未实现；当前策略已在真机弱网验证：2MB/s 约 60 秒完成，512KB/s 超过 180 秒 Range 预算后安全回退，无损坏数据写入。

### 2. STRM 原生片头/片尾内容验收（余项）

- 本机 4.11 / 合成样本 / 隔离库的 STRM 链路已验收通过（片头指纹、`CreditsStart` 写入与播放器覆盖层）。
- 真实 NAS 源片尾内容仍待家庭局域网恢复后复验。

### 3. ARM64 NAS 回归

4.9 不再作为适配目标，仅保留历史兼容路径。ARM64 NAS 基础部署已通过：43 模块初始化、Healthy、ffprobe 自检成功、后台任务 Idle；ARM64 实机 DLL 哈希未核对。中文搜索、ISO、截图、章节、多版本和通知的完整 ARM64 功能一致性仍未承诺。

## 观察项（4.0.0.9 上线后）

任务日志收尾三行用于判断是否需要下一个版本：

1. `Mixed-source merges`：长期为 0 说明“完整源优先”足够；若频繁出现，说明两源都经常不完整，需要评估补全策略
2. `Request failures: status 400`：出现即说明 ID 组合还有边界情况（例如某类媒体不接受当前参数组合）
3. `disabled for the rest of this run`：说明某源在该网络下连续失败被熔断，需要评估超时与降级阈值

## 已知限制

- `no_intro` / `no_outro` 标记未参与决策：实测存在反例（TheIntroDB 有片头而 IntroDb 标记无片头），信任它会漏标
- 混源拼接（两源各缺一半时）无法避免，已记录 `mixed` 计数与同字段差值，超过 30s 打 Warn

### Emby 4.11 能力边界（2026-12-01 按 4.11.0.20 反编译复核）

- **批量 DTO**：原生 `GetBaseItemDtos` 与单条 `GetBaseItemDto` 共用同一个私有构建方法，
  批量不经过公开单条入口。插件改用 `BaseItemDto.People` / `Name` / `Path` 的 setter 覆盖，
  单条与批量同时生效；不再 patch 批量入口（会卡死 Items/首页）。
- **`SaveChapters`**：4.11 实现是「`delete from Chapters3 where ItemId=?` + 整表重写 + 事务」，
  章节行与 `MarkerType[]` 参数无关，后者只决定清理哪张检测 extradata 表。因此不 patch，
  改为按标记类型选择 4 参重载（`ChapterSaveCompat`，4.0.1.7 起）。
- **通知**：4.11 私有 Webhook 负载注入不可靠，已改用公共 `INotificationManager.SendNotification`
  发送独立剧集汇总（4.0.1.5 起），效果等价。
- **插件指纹**：`Emby.Providers.Markers.AudioFingerprintManager` 在 4.11 已不存在，
  由原生 `MarkerDetector` / `CreditsScheduledTask` 承担；插件指纹明确禁用。
- **`-skip_frame`**：4.11 抽取器没有 4.10 的 `GetExtraInputArguments` 注入槽位，
  且唯一场景（本地 BDMV 挂载）已移出适配范围，不再实现。
