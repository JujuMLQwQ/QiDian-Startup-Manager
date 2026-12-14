# 增量 PRD · v1.25.4 —— 启点 · 启动管理器 / QiDian Startup Manager

> **文档性质**：增量 PRD，只描述相对 v1.25.3 的变更部分，不重写既有产品定义。
> **基线**：v1.25.3（提交 `45bc51c`，CI 绿，工作区干净），`src/Program.cs:20` / `src/Setup/Installer.cs:18` 版本号 `1.25.3`。
> **核查方式**：实读 `MEMORY.md`、`CHANGELOG.md`（头部 v1.17.0~v1.25.3）、`src/Program.cs`、`src/UI/Shell.cs`、`src/UI/MainWindow.xaml`、`src/Core/{AutoUpdater,UpdateChecker,Settings,AppPaths,I18n}.cs`、`src/Setup/Installer.cs`、`_probe/{PageProbe.cs,release.json,pack.ps1}`、`dist/`。下文所有「现状」均带文件:行号，可复核。
> **用户原话**：「托盘还可以增加2到3个按钮，之后就是按钮可以加宽一点放状态，比如点击检查更新后似乎啥反应也没有，这个时候状态栏应该显示检查状态啥的。说到这个软件启动的时候也自动检查一次更新吧。对了由于重构了安装器，自动更新啥的你检查一下看有没有问题之类的。做完后整个软件都详细检查和测试一遍看看」

---

## 0. 核查结论速览（一手证据）

| # | 事实 | 依据 |
| --- | --- | --- |
| F1 | 托盘 9 项 + 4 分隔线；`Item()` 为「文字列 `*` 左对齐 + 状态列 Auto 右对齐」两列 Grid，文字起点 18px（实测 X=19），`✓` 在行尾、未勾选 Hidden；菜单宽度由最长译文自适应（德语 261px） | `Program.cs:1162-1174,1239-1275`；`MainWindow.xaml:380-403`；`_probe/PageProbe.cs:503-582`；`CHANGELOG.md:13-15` |
| F2 | 菜单 `StaysOpen=true`，`Item.Click` 第一件事就是 `CloseMenu()`；`PlaceMenu()` 按 `GetCursorPos` + DPI 换算 + 工作区收边动态定位，`MeasureMenu()` 量设备像素 | `Program.cs:1141-1192,1204-1235,832-850,1269-1273` |
| F3 | `TrayHost` 构造 9 个 `Action`；`PageProbe.cs` 两处 `new TrayHost` 均传 9 个空委托 | `Program.cs:288-289,938-943`；`_probe/PageProbe.cs:788,1029` |
| F4 | 「检查更新」链路：`ShowUpdateCheck()` → `ShowWindow()` → `Shell.CheckUpdateFromTray()` → `CheckUpdateAsync(false)` → `Task.Run(UpdateChecker.Check(8000))`；8 秒内 `_updBusy` 只驱动设置页大卡 / 关于页小卡 / 标题栏胶囊 `BtnUpdateBadge`，`SetStatus()` 仅在**结果返回且 `!silent`** 时写 `StatusText` | `Program.cs:406-427,505-510`；`Shell.cs:3759-3794,3633-3756,3841-3852`；`MainWindow.xaml:602,1545` |
| F5 | `StatusText` 是底部状态栏 11px 灰字；`StatusRight` 已被「权限 · 系统版本」占用 | `MainWindow.xaml:1542-1549`；`Shell.cs:1301` |
| F6 | **启动时自动检查已存在**：`Shell.Init()` 里 `if (CheckUpdate && Due(LastUpdateCheck, UpdateHours)) CheckUpdateAsync(true)`；`ResetUpdateTimer()` 按 `UpdateHours` 起 `DispatcherTimer` 长驻复查；`silent=true` 完全不写状态栏 | `Shell.cs:330-333,3613-3630,3790-3791` |
| F7 | `CheckUpdateAsync` 结果持久化 `LastUpdateCheck/UpdOk/UpdLatest/UpdNewer/UpdError` 并 `ResetUpdateTimer()`；`RestoreUpdateResult()` 下次启动回填胶囊；`AutoUpdate && !_updCancelled && LastUpdated != Latest` 时自动 `StartAutoUpdate()` → Apply 成功后 3 秒 `App.Quit()` 重启 | `Shell.cs:3493-3506,3561-3611,3773-3789`；`Settings.cs:32-41` |
| F8 | 默认 `CheckUpdate=true`、`AutoUpdate=true`、`UpdateHours=6`；`Due()` 没查过/时间戳坏/过去 ≥ hours 才为 true | `Settings.cs:32-36`；`UpdateChecker.cs:153-160` |
| F9 | `AutoUpdater.Pick` 硬编码 `QiDian-<ver>-portable.zip`；`dist/` 与 `docs/使用说明*.txt` 均为 `QiDian-<ver>-portable.zip` + `QiDian-<ver>-setup.exe` 两类资产 | `AutoUpdater.cs:29-37`；`dist/`；`docs/使用说明.txt:149-150` |
| F10 | 自升级链路：`Download`（30s 超时、大小校验、`QiDianData/updates/QiDian-update.zip`）→ `Extract`（自读 central directory、只认含「启点启动管理器.exe」、method 0/8、usize 校验）→ `LooksValid`（MZ + ≥200000 B）→ `Apply`（`apply.bat`：`copy /Y` 覆盖 `AppPaths.ExePath`，最多 30 次 ≈60s，`start` 重启，`del /F /Q` 清新 exe）→ `Cancel()` 清半成品 | `AutoUpdater.cs:39-200`；`Shell.cs:3561-3611,3544-3559` |
| F11 | 安装器重构后：`Setup.Install` 用 `File.WriteAllBytes(.new) + File.Replace(tmp, exe, .bak)` 原子替换，并写 `DisplayVersion`/`EstimatedSize`/`DisplayIcon`/`InstallLocation`/卸载.exe/快捷方式/`install-prefs.txt`/`RunValue`/提权代理任务；`Setup.Compare` 防降级与「同版本重装」依赖 `DisplayVersion` | `Installer.cs:280-388,200-217,1438-1454`；`CHANGELOG.md:120,64` |
| F12 | 形态由 exe 同目录 `QiDian.portable` 决定；数据目录统一 `ExeDir\QiDianData`；清单 `highestAvailable`；`apply.bat` 位于 `QiDianData/updates` | `AppPaths.cs:30-46`；`src/app.manifest`；`_probe/pack.ps1:21`；`AutoUpdater.cs:24-26,160-193` |
| F13 | 七语 `A(zh,en,ja,ko,ru)` 自动繁化 + `_de` 真译表，中文原文作 key；v1.25.3 审计 `A()` 1008 / key 926 / `_de` 932 / 覆盖 926/926=100%；安装器 `SI18n` 109 条 | `I18n.cs:29-34,2193-2210,2342`；`MEMORY.md:8,33-35` |
| F14 | 探针：`--selftest-assets`（检查→下载→解压→校验全链路干跑，不替换自身）、`--selftest-update=<zip>`；`PageProbe` 的 `traymenu` 专项中/德各 10/10 PASS | `Program.cs:131-165`；`_probe/PageProbe.cs:111-127,503-582`；`CHANGELOG.md:174-176` |

---

## 1. 产品目标与范围

### 1.1 产品目标（3 个正交目标）

| 目标 | 说明 | 可度量结果 |
| --- | --- | --- |
| G1 **托盘可自治** | 托盘从「一组跳转按钮」升级为「能就地看状态、能直达高频排障位置」的轻量控制台 | 新增 2~3 项只读/新增类入口；状态列可实时显示更新检查全生命周期状态 |
| G2 **更新反馈可见** | 任何一次更新检查（手动 / 启动自动 / 定时）都能在用户视线内留下即时与终态反馈，且不打扰 | 点击后 ≤200ms 出现「检查中…」，≤8s 出终态；静默路径只写状态与胶囊，不弹窗 |
| G3 **升级链路可信** | 复核安装器重构后的自动更新全链路，给出带证据的结论与缺陷修复 | 12 项复核清单逐项 PASS/FAIL/限制说明，`--selftest-assets`/`--selftest-update` 真跑留日志与退出码 |

### 1.2 范围

- **In**：`TrayHost` 菜单结构与 `Item()` 状态列、托盘状态数据源与状态机、`Shell` 更新状态渲染/`SetStatus`、启动检查口径、AutoUpdater 复核与缺陷修复、七语词条与 `_de` 真译、`PageProbe` 探针扩展、文档与 CHANGELOG **追加**。
- **Out（不改历史行为）**：
  - 不改 v1.25.3 已有 9 项的文案、顺序与动作语义（含 `ShowWindow()` 的置前逻辑、`ToggleSelfStart`、`Quit`）。
  - 不改 `Settings.CheckUpdate`/`AutoUpdate`/`UpdateHours`/`Due()` 的默认值与节流语义，不新增第二套检查定时器。
  - 不改安装器向导、`Setup.Install`、`SI18n` 109 条词条、卸载键结构、真机安装 `D:\Stftware\QiDian`。
  - **不改 `CHANGELOG.md` 已有任何历史条目**，只在头部追加 v1.25.4 段。
  - 不做删除类操作：不删任何文件、不删菜单项、不删设置项、不扩大任何既有删除/清理范围。

### 1.3 原始需求拆解（4 点）

| 用户诉求 | 本 PRD 归属 |
| --- | --- |
| ① 托盘增加 2~3 个按钮 | §3.1 / P0-1、P0-2、P1-1 |
| ② 按钮加宽一点放状态；点「检查更新」似乎没反应，状态栏应显示检查状态 | §3.2 / §3.3 / P0-3~P0-5 |
| ③ 软件启动时自动检查一次更新 | §3.4 / P0-6、P1-2（**已有能力，缺可见状态与口径收口**） |
| ④ 重构安装器后复核自动更新；做完后整个软件详细检查和测试 | §3.5 / §4 验收证据 / P0-7、P1-3 |

---

## 2. 用户故事

| # | 用户故事 | 对应诉求 |
| --- | --- | --- |
| US1 | 作为**只在托盘操作、不打开主窗口**的用户，我想在托盘菜单里直接打开「数据目录」和「系统启动项设置」，以便排障/核对启动项时不必先亮出整个窗口再翻设置页 | ① |
| US2 | 作为**常驻托盘**的用户，我想右键菜单更宽、每行右侧有一列状态文字，以便一眼看到「检查中…」「已是最新 v1.25.4」「检查失败」而不用猜 | ② |
| US3 | 作为**点了「检查更新」**的用户，我想点击瞬间就在菜单里看到「检查中…」、结束后看到结论（和原因），并且主窗口状态栏同步显示，以便确认软件确实在干活、不是卡死 | ② |
| US4 | 作为**每次开机都启动启点**的用户，我想软件启动时悄悄查一次更新（不弹窗、不抢焦点、不重复查），并且下次打开托盘菜单能看到这次检查的结论与时间 | ③ |
| US5 | 作为**用安装版且经历过安装器重构**的用户，我想自动升级后「程序版本 / 控制面板版本 / 卸载与快捷方式」仍然一致，失败时旧版本完好且有明确记录，以便不会被静默的半升级状态困住 | ④ |
| US6 | 作为**项目所有者 JujuMLQwQ**，我想拿到全量真实运行证据（截图、退出码、日志、探针计数），并且如实标注未验证链路，以便判断这轮「详细检查和测试」是否可信 | ④ |

---

## 3. 需求池（P0 必须有 / P1 应该有 / P2 锦上添花）

**索引**

| ID | 优先级 | 一句话 |
| --- | --- | --- |
| P0-1 | P0 | 新增托盘「打开数据目录」 |
| P0-2 | P0 | 新增托盘「打开系统设置」（固定启动应用页） |
| P0-3 | P0 | 菜单项加宽 + 状态列承载实时状态文字（含量化验收） |
| P0-4 | P0 | 统一更新状态机，托盘状态列 / 状态栏 / 胶囊 / 大卡 / 小卡同源 |
| P0-5 | P0 | 手动「检查更新」的即时反馈链路（修「似乎啥反应也没有」） |
| P0-6 | P0 | 启动时自动检查的口径收口：只查一次、静默但留可见状态、失败不弹窗 |
| P0-7 | P0 | AutoUpdater 12 项复核 + 复核发现的 P0 级缺陷修复，留真实运行证据 |
| P1-1 | P1 | 新增托盘「使用说明」（第 3 个按钮，可裁剪） |
| P1-2 | P1 | 启动静默检查的可见回执与失败重试保护 |
| P1-3 | P1 | 安装版自升级后 `DisplayVersion` 等元数据一致性修复（需评估后确认） |
| P2-1 | P2 | 状态列 ToolTip 显示完整原因与上次检查时刻 |
| P2-2 | P2 | 状态列颜色随状态（Accent / Success / RiskMed），与 `RenderUpdate()` 一致 |

### 3.1 新增 2~3 个托盘按钮：选型与依据

**选型原则**：① 不与现有 9 项（打开启点 / 重新扫描 / 开机自动启动 / 检查更新 / 创建桌面快捷方式 / 设置… / 操作日志 / 关于 / 退出启点）语义重复；② 复用已验证的只读或「只新增」入口，不新造系统级动作；③ 不含删除、启停服务、改注册表、提权、runas、覆盖文件等危险动作；④ 契合专业启动管理器的高频场景（排障、核对系统启动项、查说明）；⑤ 复用已有 `I18n` 词条以降低七语真译与审计成本；⑥ 全部经 `Program` 静态入口接线，`PageProbe` 空委托可测。

| 按钮 | 优先级 | 依据与复用入口 | 动作边界 | 词条 |
| --- | --- | --- | --- | --- |
| **打开数据目录** | P0 | 设置页已有 `BtnDataDir` → `Shell.OpenPath(AppPaths.DataDir)`（`Shell.cs:2405,2717-2725`）；日志、备份、快照、`settings.json`、`install-prefs.txt` 全在此目录，是排障第一落点；现有 9 项无任何目录入口 | 只 `explorer.exe` 打开目录；目录不存在时 `Directory.CreateDirectory`（新增目录，非删除）；不写注册表、不碰服务 | 新增「打开数据目录」七语（`_de` 真译）；复用已存在「数据目录」（`Shell.cs:2793`） |
| **打开系统设置** | P0 | 复用 `Shell.SystemEntryTarget(0)/SystemEntryArgs(0)` 纯函数（`Shell.cs:1519-1549`，已有 `sysentry` 12/12 专项）：Win7→`msconfig.exe`、Win8/早期 Win10→`taskmgr.exe /0 /startup`、Win10 1607+→`ms-settings:startup-apps`；设置页 `BtnSysEntry` 按 `_kindFilter` 变 4 态，托盘**固定 kind=0**，不带筛选状态、不重复设置页按钮语义 | `UseShellExecute=true`、不强制 `runas`（沿用 `OpenSystemEntry` 口径）；只打开系统界面，不改注册表/服务 | 复用「打开系统设置」（`Shell.cs:1570,1584`） |
| **使用说明** | P1（可裁剪） | 关于页「使用说明」子页签由 `TabFaq` → `ShowAboutTab(1)` 驱动（`Shell.cs:337-340`），内置七语 `Manual*.txt` 已全量真译；托盘现有「关于」只到关于页，未直达说明 | `ShowWindow()` + `ShowPage(2)` + `ShowAboutTab(1)`，纯页面导航、只读 | 复用「使用说明」（`Shell.cs:2926` 附近 / 已有关于页词条） |

**不采纳的候选及理由**：「查看日志」（与已有「操作日志」重复）、「立即扫描」（与「重新扫描」重复）、「创建快照」（写数据、语义偏重且与设置页重复）、「打开服务管理/任务计划」（与设置页 `BtnSysEntry` 4 态重复且托盘无来源上下文）、「暂停/恢复托管守护」「清空日志」「卸载/删除」类（危险或删除语义，触碰用户硬约束）。

**结构与可测性约束**（每条新增项都要满足）：
- `TrayHost` 构造由 9 个 `Action` 增至 11（P0 两项）或 12（含 P1-1）个，`Program.cs:288-289` 同步接线；`_probe/PageProbe.cs:788,1029` 两处 `new TrayHost` **必须同步补空委托**，探针绝不触发真实动作（不打开真实目录/系统设置、不碰用户桌面）。
- 菜单项数由 9 → 11/12，分隔线由 4 → 5；`traymenu` 专项的 `itemCount == 9` 断言（`PageProbe.cs:566`）同步升级，并逐项断言新入口文案。
- 菜单高度估算：11 项 ×30 + 5 ×11 + 12 ≈ 397px、12 项 ≈ 427px（`MenuItemStyle` 行高 30、`MenuSeparatorStyle` 11、Border Padding 6）；`PlaceMenu()` 已按工作区夹紧，需在 1024×768 级工作区复核不越界。

#### P0-1 / P0-2（合并表述）

- **现状**：托盘 9 项，无任何数据目录 / 系统启动项设置直达入口；设置页与关于页已有等价能力但需先开窗口。
- **期望行为**：菜单在「检查更新 / 创建桌面快捷方式」组之后（或独立分隔线组）新增上述两项，点击后 `CloseMenu()` 再执行对应只读动作，回执写入状态栏；不新增任何删除/提权/注册表写入。
- **验收标准**：七语下菜单项数 = 目标值、无重复文案；两项点击后退出码/日志显示目标路径或目标程序正确（`sysentry` 分支与 `SystemEntryTarget(0)` 一致）；`traymenu` 专项逐项 PASS；`PageProbe` 两处构造参数数量与 `TrayHost` 构造一致；`geom`/`tray`/`traystrict` 不受影响。

### 3.2 「加宽一点放状态」的具体语义与量化验收（P0-3）

**现状**（F1/F2/F5）：菜单宽度完全由最长译文自适应（v1.25.3 德语 261px）；状态列是 `GridLength.Auto` + `Margin=12,0,0,0`，只放一个 `✓`（`FontSize=11`，未勾选 `Hidden`），没有文字；`StatusText` 是窗口底部 11px 灰字且只在检查结果到达时更新。

**期望行为**：
1. **菜单项更宽**：给菜单设 `MinWidth`（推荐 **260 DIP**）且取 `max(自适应宽度, MinWidth)`，不改 `MeasureMenu()`/`PlaceMenu()` 的动态测量与工作区收边逻辑；状态列设 `MinWidth`（推荐 **92 DIP**）保证状态文字有稳定落位。
2. **状态列承载实时状态文字**：把「✓ / Hidden」升级为「状态文字 + 可选 ✓」，右对齐、与文字列间距 ≥12px；文字列仍 `*` 左对齐、起点维持 18px（`MenuItemStyle` Padding 12 + 菜单 Border 6），**不得回退到旧版 35px 勾选列**。
3. **状态数据源单一**：新增一处「更新状态机」状态（可由 `Shell` 现有 `_updBusy/_updPhase/_updPct/_updErr/_upd` + `Settings.Upd*` 派生），`Item()` 每次 `ShowMenu()` 重建时读取当前状态；状态变化时不重建菜单也要能刷新已打开的菜单（菜单保持打开期间由 UI 线程更新状态列 TextBlock，见 P0-5）。
4. **主窗口状态栏配合**：`SetStatus()` 继续写 `StatusText`（不占用已被系统信息使用的 `StatusRight`），检查开始即写「正在检查…」、结束写结论；`BtnUpdateBadge` 胶囊 / 设置页大卡 / 关于页小卡仍由 `RenderUpdate()` 驱动，与状态列同源同文案。

**状态列文案表**（短文案，≤12 汉字 / ≤18 拉丁字符，避免七语长译撑爆菜单）：

| 状态 | 状态列短文案 | 状态栏 / 胶囊文案 | 颜色（P2-2） |
| --- | --- | --- | --- |
| 空闲·未查过 | 空（或「尚未检查」） | 「检查更新」/「尚未检查」 | Muted |
| 检查中 | 「检查中…」 | 「正在检查…」/「正在向 GitHub 查询最新版本」 | Accent |
| 已是最新 | 「已是最新 v1.25.4」 | 「已是最新版本」+ 版本 | Success |
| 发现新版 | 「新版 v1.25.5」 | 「发现新版本 vX」 | Accent |
| 下载中 | 「下载 45%」 | 「正在下载更新 45%」 | Accent |
| 待重启 | 「即将重启」 | 「更新已就绪，即将重启」 | Accent |
| 检查失败 | 「检查失败」 | 「检查失败 · <原因>」 | RiskMed |
| 自动更新失败 | 「更新失败」 | 「自动更新失败 · <原因>」 | RiskMed |

> 全部文案走 `I18n.A()` 七语 + `_de` 真译表；中文原文作 key，改文案必须同步改 key；繁中由字表自动转换。完整原因（如「网络超时，稍后再试」）放 ToolTip 与状态栏（P2-1），不塞进状态列。

**量化验收标准**：
- `traymenu` 专项（中/德双语，建议扩到七语）：所有文字列相对菜单的 X 一致、落在 **18~22**（v1.25.3 实测 19），状态列 X > 文字 X + 20，`tickCols == itemCount`，`clipped=0` / `CLIPSUM` 无裁切，菜单 `ActualWidth ≥ 260` 且 ≤ 工作区宽 - 16，`PlaceMenu()` 后菜单矩形完整落在工作区内（含 1024×768 小屏）。
- 七语最长状态文案（德/俄）实测不与文字列重叠、不被 `TextTrimming` 截断；若超宽，只允许状态列用 `TextTrimming` + ToolTip 全文，文字列绝不裁切。
- `CLIPSUM clipped=0` / `ALIGNSUM off=0`、无 `EX` / `CLIPFAIL` / `GRABFAIL`、末尾 `ALLDONE`（沿用 v1.25.3 口径）。
- `ShowMenu()` 每次重建后状态列与当前 `RenderUpdate()` 文案一致（同源断言）；静置/切语言/切主题后状态列不留旧文案。

### 3.3 「点击检查更新后没反应」：根因与期望反馈链路（P0-4 / P0-5）

**根因（基于 F2/F4/F5，非推测）**：
1. `Item.Click` 首先 `CloseMenu()`（`Program.cs:1271`），用户视线所在的托盘菜单在点下的瞬间消失；
2. `CheckUpdateAsync(false)` 是 `Task.Run` + 8 秒超时（`Shell.cs:3766`），检查期间只把 `_updBusy` 画进设置页/关于页/标题栏胶囊，托盘侧零反馈；
3. `SetStatus()` **只在结果返回且 `!silent` 时**调用（`Shell.cs:3790-3791`），且落在主窗口底部 11px 灰字 `StatusText`；`ShowWindow()` 虽 `Activate` + `SW_RESTORE` + `SetForegroundWindow` + `Topmost` 抖动置前，但在托盘操作/多显示器/前台锁场景下窗口未必被注意到，状态栏也不是用户视线的焦点；
4. 结论本身常是「已是最新版本」——没有弹窗、没有颜色变化、没有声音，与「没反应」在感知上等价。

**期望反馈链路（点击 → 终态）**：

| 时序 | 反馈点 | 要求 |
| --- | --- | --- |
| T+0（≤200ms） | 托盘菜单**状态列**就地显示「检查中…」；菜单不立刻关闭，保持到结论（≤8s 超时）或至少 1.5s | 不改 `StaysOpen=true`、钩子收起语义（点菜单外/ESC 仍即时收起）；超时按既有钩子收起 |
| T+0 | `SetStatus("正在检查…")` 写主窗口 `StatusText`；`RenderUpdate()` 同步胶囊/大卡/小卡 | 与状态列同源，文案一致 |
| T+结果（≤300ms） | 状态列 → 终态（已是最新 / 新版 vX / 检查失败）；状态栏 → 完整结论（含失败原因）；胶囊/大卡/小卡同步 | `RenderUpdate()` 现有逻辑不变，只补「开始」时的一次状态写入与状态列读取 |
| 可选 | `TrayHost.Toast()` 一次性结论通知（仅手动检查） | 受 `Settings.Notify` 总开关约束（`Program.cs:1307-1322`）；启动静默路径不 Toast |
| 失败 | 状态列「检查失败」+ 状态栏原因 + 日志（`AppPaths.Log`） | **不弹阻塞对话框**、不打断用户 |

**验收标准**：从点击到「检查中…」可见 ≤200ms（探针可注入时间戳断言）；模拟成功/失败/超时三种结果，状态列、状态栏、胶囊三者文案一致且 ≤300ms 刷新；`_updBusy` 期间重复点击不发起第二次请求（`CheckUpdateAsync` 已有 `if (_updBusy) return`）；不新增弹窗、不新增网络请求次数；`tray`/`traystrict` 专项点空白/ESC 收起仍全绿；真实运行证据含状态列「检查中…」与终态两张截图。

### 3.4 启动时自动检查一次更新的口径（P0-6 / P1-2）

**现状（F6/F7/F8）**：能力**已经存在**，用户诉求不是「从无到有」，而是「口径收口 + 可见」。`Shell.Init():330-333` 在 `CheckUpdate && Due(LastUpdateCheck, UpdateHours)` 时调 `CheckUpdateAsync(true)`；`ResetUpdateTimer()` 起 `DispatcherTimer` 按 `UpdateHours`（6/12/24）长驻复查；结果持久化并回填胶囊；`silent=true` 分支**完全不写状态栏**。

**期望行为与共存口径**：

| 维度 | 口径 |
| --- | --- |
| 是否已有 | 是，不新增第二条启动检查链路、不新增定时器，复用 `CheckUpdateAsync(bool silent)` |
| 只查一次 | 每次进程启动最多一次，且受 `Due()` 节流：6 小时内重启不重复查；结果写入 `LastUpdateCheck` 后 `ResetUpdateTimer()` 重置定时器，启动瞬间不得与定时器叠加连查两次（需探针断言单次启动网络请求计数 = 1 或 0） |
| 静默但可见 | `silent=true` 结果仍写 `Settings.Upd*` 与 `RenderUpdate()`（已有），**新增**：写一次状态栏轻量回执（如「已自动检查更新 · 已是最新」），并把结论供给托盘状态列（下次右键即可见「已是最新 v1.25.4」+ 上次检查时刻由 P2-1 ToolTip 承载） |
| 不打扰 | 不抢焦点、不弹窗、不改 `ShowWindow()`、不 Toast（Toast 仅手动检查可选）；`Settings.CheckUpdate=false` 时启动与定时器都不发任何网络请求（沿用现有门控，需验证） |
| 失败 | 不弹窗、不 Toast；胶囊与状态列标「检查失败」、状态栏写明原因、日志留痕；`LastUpdateCheck` 仍按现有逻辑写入（`Shell.cs:3775`），避免失败后立即反复重试 |
| 现有开关共存 | `SetCheckUpdate` 开关（`Shell.cs:2314`）、`SetAutoUpdate`（2315）、`SetUpdateHours`（3465-3487）语义与默认值全部不变；`UpdateHours` 仍只取 6/12/24 |
| 发现新版后的动作 | **保持现有行为不改（不改历史行为）**：`AutoUpdate=true` 时经 `StartAutoUpdate()` 自动下载/替换/重启；本版只补「可见状态 + 失败保护」。是否收紧为「启动只提示、由用户点升级」列入待确认 Q5 |

**验收标准**：单次冷启动日志中更新检查请求 ≤1 次；`LastUpdateCheck` 在 6 小时内连续重启 2 次不被刷新为第 2 次检查；`CheckUpdate=false` 时网络请求 0；`silent` 路径无 `Toast`/弹窗但状态栏有一次结论、`BtnUpdateBadge` 文案正确；失败注入（断网/超时）后不弹窗、胶囊与状态列标失败、日志有原因，且下个 `Due()` 周期可恢复；七语下状态文案均为真译。

### 3.5 AutoUpdater 复核范围清单（P0-7 / P1-3）

**复核原则**：只做检查 + 修复被实证的缺陷，不改 `Pick`/`Download`/`Extract`/`Apply` 的整体架构；不新增第三方依赖；不碰真机安装 `D:\Stftware\QiDian`；所有删除类动作（含 `Cancel()`、bat 的 `del /F /Q`、`apply.bat` 覆盖）只做**复核**，不得扩大范围、不得新增删除。

| # | 复核项 | 复核要点（结合 F9~F12） | 交付物 |
| --- | --- | --- | --- |
| R1 | 资产名与 Release 实际资产一致性 | `Pick` 硬编码 `QiDian-<ver>-portable.zip` vs `/releases/latest` 的 `assets[].name`；`tag_name` 去 v 前缀与 `Compare()` 点分数字；`_probe/release.json` 的 tag/产物名、`dist/` 命名、`_probe/pack.ps1` 生成链路、`docs/使用说明*.txt` 七语描述是否一致；`size` 与 `browser_download_url` 可用性 | `--selftest-assets` 真跑日志 + 退出码 |
| R2 | 便携版 vs 安装版两种形态 | 便携包内含 `QiDian.portable` 标记（`pack.ps1:21`）；`Extract()` 只解出 exe，安装版升级后形态判定不变；安装版附加文件（卸载.exe、快捷方式）不丢；`AppPaths.Portable`/`DataDir` 判定 | 双形态 `--selftest-pure` + `--shot` 退出码 |
| R3 | 自覆盖与 `highestAvailable` / 提权 | `apply.bat` 由 `ProcessStartInfo(UseShellExecute=false)` 从主进程启动，继承其完整性级别；管理员会话 High / 标准用户 Medium 下安装目录可写性；`copy /Y` 30 次 × `ping -n 2` ≈60s 重试是否足够等 exe 句柄释放（含 `--broker` 提权代理进程占用）；`highestAvailable` 清单与重启后提权状态 | 隔离目录 A/B 运行证据 + 完整性级别/句柄说明 |
| R4 | 重启 | `start "" "<old>"` 拉起新 exe；单实例互斥 `QiDianStartupManager.SingleInstance` + 唤醒事件；`App.Quit()` 3 秒定时（3606-3608）与 bat 等待窗口是否可能撞车 | 隔离副本真实重启前后版本/日志 |
| R5 | 失败回滚 | 无 `.bak`；`copy /Y` 失败时旧 exe 完好；**已知风险**：`Apply()` 返回 null 只代表「bat 已启动」，`LastUpdated` 随即写入（`Shell.cs:3603`），若 bat 最终 30 次全失败，`LastUpdated != Latest` 变 false，本次启动不再重试，且 bat 无失败日志/无用户回执 → 静默卡在旧版本 | 缺陷定级 + 修复（P0 若实证）/ FAIL 如实标注 |
| R6 | zip 解析 | `FindEocd`/U16/U32 central directory 边界；`Encoding.UTF8.GetString` 解中文文件名「启点启动管理器.exe」与 `Compress-Archive` 实际编码是否一致；method 0/8；`csize`/`usize` 校验；EOCD/注释/多条目边界 | `--selftest-update=<真包>` 退出码 + 解出字节数/PE 校验 |
| R7 | `Cancel()` | 「暂不更新」→ `AutoUpdater.Cancel()` 只清 `QiDian-update.zip`/`QiDian-new.exe`，不动运行中 exe；与 `_updCancelled` 一致；**不新增/不扩大任何删除** | 静态断言 + 隔离目录验证 |
| R8 | `LastUpdated` / 状态机 | `LastUpdated`、`_updCancelled`、`LastUpdateCheck`、`UpdOk/UpdLatest/UpdNewer/UpdError` 重启后幂等；`RestoreUpdateResult()` 回填；避免同版本反复升级 | `--selftest-pure` 断言 + 状态表 |
| R9 | 日志 | `AppPaths.Log` 覆盖检查、下载、解压、Apply 交付；**缺口**：bat 侧的 copy 成功/失败无日志，需补可见结论（在不新增删除的前提下） | 日志片段证据 |
| R10 | 安装器重构耦合点（`Setup.Compare`/防降级） | 安装器用 `File.Replace` 原子替换并写 `DisplayVersion`/`EstimatedSize`/`InstallLocation`/`QuietUninstallString`；自动更新只 `copy /Y` 覆盖 exe，**不更新卸载键元数据** → 升级后「exe 新版本、控制面板/向导仍显示旧版本」，`Setup.Compare()` 基于 `DisplayVersion` 的同版本重装/防降级判定可能误判（`Installer.cs:289-290,1438-1454`） | 隔离安装副本升级前后注册表/向导截图对照 |
| R11 | 安装器重构耦合点（其余） | `install-prefs.txt` 只在 `Settings.Load()` 应用一次并删除（`Settings.cs:106-131`），升级重启不应重放；`CreateBrokerTask(exe)` 路径不变；`QiDianData` 数据目录与 `apply.bat`/`QiDian-new.exe`/`QiDian-update.zip` 位置；`卸载.exe` 仍是旧安装器版本；快捷方式 `TargetPath` 仍指向被覆盖的 exe（路径不变，有效） | 逐项 PASS/FAIL 清单 |
| R12 | 探针与回归 | `--selftest-assets`、`--selftest-update` 重跑；`PageProbe` 七语 40 页 `CLIPSUM`/`ALIGNSUM`、`traymenu`/`tray`/`traystrict`/`geom`/`sysentry`/`deskshortcut`/`anim` 专项；双形态 `--selftest-pure` + `--shot`；隔离 Probe 安装/卸载回归；CI 绿 | 退出码 / 计数 / 截图 / 日志 |

**「重构安装器后」最可能出问题的三处耦合（工程师优先看）**：
1. **元数据不同步（R10）**：`File.Replace` + 卸载键写入 vs `copy /Y` 只换 exe，导致 `DisplayVersion` 陈旧、`Setup.Compare` 防降级/「重新安装 vX」判定失真；
2. **权限与原子性（R3/R5）**：bat 继承 Medium 完整性时安装目录不可写 → 30 次重试后静默放弃；且非原子覆盖 + 无 `.bak` + `LastUpdated` 提前写入 → 无回执的半升级状态；
3. **形态与资产（R1/R2/R6）**：`Pick` 硬编码便携资产名、zip 内中文 exe 名 UTF-8 解析、`QiDian.portable` 标记，任一处与重构后的打包/安装形态不一致即导致「下载成功但解不出主程序」。

**验收标准**：12 项逐项给 `PASS / FAIL / 限制说明`，FAIL 项必须给根因、修复或「如实标注未验证」；不得洗绿。P0-7 的最低交付 = R1/R2/R5/R6/R10/R12 有真实运行证据，其余至少静态断言或日志证据。

### 3.6 P1 / P2 补充条目

| ID | 现状 → 期望行为 → 验收标准 |
| --- | --- |
| P1-1 | 现状：9 项菜单无「使用说明」直达 → 期望：见 §3.1 第 3 项，`ShowPage(2)` + `ShowAboutTab(1)` → 验收：七语文案正确、子页签落在「使用说明」、`traymenu` 项数断言同步，菜单高度 ≤ 工作区高 - 16 |
| P1-2 | 现状：静默检查结论只在胶囊/持久化里，状态栏无回执；失败后 `LastUpdated` 可能提前写入 → 期望：静默路径写一次轻量状态栏回执，失败可恢复重试（不弹窗） → 验收：见 §3.4 验收标准 + 失败注入后下个 `Due()` 周期能重新发起 |
| P1-3 | 现状：安装版自升级后 `DisplayVersion`/`EstimatedSize` 不同步（R10）→ 期望：修到「控制面板版本、向导判定、exe 版本一致」，或给出明确不修的结论与用户可见提示；涉及写注册表属系统级动作，需先出改动清单确认 → 验收：隔离 Probe 安装副本升级后注册表值与 exe 版本一致、`Setup.Compare` 三态（更旧/相同/更新）判定正确、真机注册表零改动 |
| P2-1 | 现状：状态列只有短文案 → 期望：ToolTip 显示完整失败原因与「上次检查：yyyy-MM-dd HH:mm」→ 验收：七语 ToolTip 真译、不裁切 |
| P2-2 | 现状：状态文字继承 `MenuItemStyle` 的 `SubBrush` → 期望：按 §3.2 状态表着色（Accent/Success/RiskMed），与 `RenderUpdate()` 一致 → 验收：深/浅主题下对比度可读，主题切换后颜色回填 |

---

## 4. 非功能要求

| 项 | 要求 |
| --- | --- |
| **兼容性底线** | Win7 SP1 + .NET Framework 4.x；不得使用 4.5+ API（沿用 `DeflateStream`/`CompositionTarget.TransformToDevice` 口径）；`build.sh` / `build_installer.sh` / `_probe/build_probe.sh` 的 `-r` 引用集不变；Roslyn `csc.dll` 直接编译，无 csproj |
| **七语真译** | zh-CN/en-US/ja-JP/ko-KR/ru-RU/zh-TW/de-DE；新增文案一律 `I18n.A()` 五语 + `_de` 真译表（禁止英文回退），繁中由字表自动转换；中文原文作 key，`I18n.T`/XAML key 同步；日志正文用 `I18n.LogText`；`static I18n()` 首行仍为 `InitOverrides()`；审计口径保持 `A()` / key / `_de` 覆盖 100%、`SI18n` 109 条零空零英文回退零汉字 |
| **依赖** | 不新增第三方依赖、不新增 NuGet/程序集引用、不改 `-r`；`src/Core/*.cs` 通配自动纳入构建的机制不变 |
| **文件与历史** | **只新增不删除文件**（本 PRD 与新增探针/文档均为新增）；`CHANGELOG.md` 只在头部追加 v1.25.4 段，历史条目原文保留不改；README 仍只留最新两版；改动前留快照 `H:/Core/_pre_v1254` 可回退，回退用 `git revert` |
| **安全边界** | 删除类操作一律不做；不碰真机安装 `D:\Stftware\QiDian`；安装/卸载回归只跑隔离 Probe 副本；不执行 `sc.exe`、不删服务、不改 `ImagePath`、不新增提权/runas；涉及系统级风险（注册表写、提权、全量还原）先出评估与改动清单、确认后动手 |
| **探针可验证** | 新增/扩展的状态机与菜单结构必须有 `PageProbe` 专项（真实弹出菜单、量 X、量宽、断言文案与状态），输出 `PASS/FAIL` 计数 + `Environment.Exit(0)`；`traystrict` 的 `Pump()` 保持纯 `Thread.Sleep`；外部鼠标干扰如实标 INCONCLUSIVE，不洗绿 |
| **交付证据** | 真实运行证据：截图、退出码、日志、探针计数、七语审计数字；如实列出环境限制导致的未验证链路（如 Win7 SP1 真机、正式升级的 `copy /Y` 真机触发）；沿用 v1.17.0 起的已知限制口径 |
| **发版清单** | 版本号 `src/Program.cs` + `src/Setup/Installer.cs` 同步；CHANGELOG 追加；关于页 `AddLog` + 七语词条；`docs/card.svg`、`docs/兼容性说明.md`、`_probe/pack.ps1`、`docs/使用说明*.txt`（7 个 Manual 资源，两处 `-resource:` 同步）、`_probe/release.json`、`docs/发展计划.md` 按既有流程同步 |

---

## 5. 待确认问题（含推荐默认值，不阻塞后续）

| # | 歧义 | 推荐默认值 |
| --- | --- | --- |
| Q1 | 新增按钮 2 个还是 3 个 | **交付 3 个**（P0-1、P0-2 + P1-1「使用说明」）；若七语长译或菜单高度（> 工作区高 - 16）压力超标，裁剪 P1-1 只交 2 个 P0 |
| Q2 | 「加宽一点」的目标宽度 | **菜单 `MinWidth=260` DIP**（取 `max(自适应, 260)`，不覆盖自适应），状态列 `MinWidth=92` DIP；以 `traymenu` 七语实测 `clipped=0` 为准，必要时上调 |
| Q3 | 点「检查更新」后菜单是否保持打开 | **保持到结论（≤8s）或至少 1.5s**，期间状态列实时刷新；`StaysOpen`/钩子收起语义与点空白/ESC 即时收起保持不变，不改 `ShowWindow()` |
| Q4 | 启动静默检查是否写状态栏 / 是否 Toast | **写一次轻量状态栏回执，不 Toast**；`Notify=false` 时零气泡 |
| Q5 | 启动静默检查发现新版后是否仍自动下载并 3 秒重启 | **保持现有行为不变**（不改历史行为），仅补可见状态与失败保护；若要求更严格「不打扰」，另案评审改为「只提示、用户点升级」 |
| Q6 | 状态列文案长度 | **短文案**（≤12 汉字 / ≤18 拉丁字符），完整原因与检查时刻放 ToolTip 与状态栏 |
| Q7 | R10「安装版自升级后 `DisplayVersion` 不同步」是否本版修 | **本版先复核并给结论/日志/提示**；修复列 P1-3，因涉及写注册表（系统级动作）需先出改动清单、确认后再动手 |
| Q8 | `apply.bat` 中 `del /F /Q` 与 `Cancel()` 的既有删除是否调整 | **只复核、不调整、不扩大**；如需新增清理必须先经用户点名 + 二次确认（用户硬约束） |

---

## 6. 验收与证据要求（交付前「整个软件详细检查和测试一遍」）

1. 改动前快照 `H:/Core/_pre_v1254`，全程不碰真机安装；所有改动可 `git revert` 回退。
2. `--selftest-pure`（CI 口径）/ `--selftest`（提权黑盒）/ `--shot` 真实渲染，记录通过/失败/跳过数与退出码。
3. 七语 40 页灰盒：`CLIPSUM clipped=0`、`ALIGNSUM off=0`、无 `EX`/`CLIPFAIL`/`GRABFAIL`、末尾 `ALLDONE`；`traymenu` 升级版专项中/德（建议七语）逐项 PASS；`tray`/`traystrict`/`geom`/`anim`/`sysentry`/`deskshortcut` 专项复跑。
4. 更新链路专证据：`--selftest-assets`、`--selftest-update=<真包>` 日志与退出码；启动单次检查请求计数；点击→「检查中…」→终态截图两张；失败注入回执。
5. 翻译全量审计：`A()` / key / `_de` / 覆盖 100%、`SI18n` 109 条、七语 README 审计 PASS。
6. 双形态（便携版 / 隔离 Probe 安装版）`--selftest-pure` + `--shot`；隔离安装/卸载退出码全 0；R1~R12 复核表逐项结论。
7. CI 绿后发版；`CHANGELOG.md` 追加 v1.25.4；产物 `QiDian-1.25.4-portable.zip` / `QiDian-1.25.4-setup.exe`。
8. **如实标注**未验证链路（Win7 SP1 真机、真机正式升级的 `copy /Y`、外部鼠标干扰导致的 INCONCLUSIVE），不洗绿、不糊弄。
