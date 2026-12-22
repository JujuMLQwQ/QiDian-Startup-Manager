# 增量 PRD · v1.26.2（只描述相对 v1.26.1 的变更）

> 产品经理 许清楚（Xu / software-product-manager）· 共同署名 DeepSeek + WorkBuddy
> 基线：Latest **v1.26.1**（commit `eb381a4`，已发版）· 目标：v1.26.2 增量
> 本文件只做需求分析与文档，不改 `src/**`、不跑构建/回归。

---

## 1. 项目信息

| 项 | 内容 |
|---|---|
| Language | 中文（与用户语言一致）；产品内文案七语全量真译 |
| Programming Language | C# / .NET Framework 4.x / WPF 主程序 + WinForms 自绘安装器；无 csproj、无第三方依赖；Roslyn `csc.dll`，`-langversion:7.3`；Win7 SP1 底线 |
| Project Name | `qidian_startup_manager_v1_26_2` |
| 仓库 | `H:/Core/自启动管理器`（GitHub `JujuMLQwQ/QiDian-Startup-Manager`） |
| 版本性质 | 成熟项目**增量开发**，非新建项目；只描述相对 v1.26.1 的变更部分 |
| 关联设计 | `docs/增量设计-v1.26.0.md`（六层防御）、`docs/增量设计-v1.26.1.md`（关闭询问窗）、`docs/发展计划.md`、`CHANGELOG.md` |

### 原始需求复述（保留用户原意）

> 1. 自动更新需要优化，目前下载更新后直接就自动重启了，万一用户正在工作怎么办；下载完后应该显示「重启更新」这种提示，告诉用户重启后就更新新版本了，这个时候用户点击后软件才自动重启。
> 2. 关闭启点弹窗不好看，又老问题犯了，组件样式不对是主要问题，其他细节（留白太多等）自己改，我相信你。
> 3. 版本显示统一，部分地方只显示版本号，没显示是安装版还是便携版，我觉得这个可以做一下。

---

## 2. 产品目标

| # | 目标（一句话） |
|---|---|
| G1 | 自动更新下载完成后停在「待重启」态并明示「重启更新」，只有用户点击才重启并生效，绝不打断正在工作的用户。 |
| G2 | 关闭询问窗的组件样式与主程序自绘组件统一，收敛留白，三态行为不变。 |
| G3 | 所有可见的版本号统一带上「安装版 / 便携版」形态标识，且七语真译。 |

---

## 3. 用户故事

| ID | 对应 | 用户故事 |
|---|---|---|
| US-1 | 需求 1 | 作为**正在处理工作的用户**，我希望更新下载完不要立刻自动重启，而是显示「重启更新」提示，以便我自己挑时间重启、不被打断。 |
| US-2 | 需求 1 | 作为**准备更新版本的用户**，我希望点「重启更新」后软件自己重启并变成新版本，以便不必手动找文件覆盖或重新安装。 |
| US-3 | 需求 1 | 作为**暂时不想重启的用户**，我希望有「稍后重启」的退路，以便先把手上的事做完再更新。 |
| US-4 | 需求 2 | 作为**点标题栏 ✕ 的用户**，我希望询问窗的勾选框、按钮和主程序是同一套圆角自绘风格且留白紧凑，以便看着不像外挂的系统弹窗。 |
| US-5 | 需求 2 | 作为**使用深色/浅色主题或非中文界面的用户**，我希望询问窗在两种配色和七种语言下都不穿模、不裁切，以便观感一致。 |
| US-6 | 需求 3 | 作为**同时装过安装版与便携版的用户**，我希望每处版本号后面都标明形态，以便一眼确认当前跑的是哪一版。 |

---

## 4. 需求池（P0 必做 / P1 应做 / P2 可选）

### 4.1 需求 1 · 自动更新改为「用户确认后重启」

| ID | 需求 | 优先级 | 验收标准 | 涉及模块 |
|---|---|---|---|---|
| R1-01 | 下载 / 解压 / 校验完成后**停止自动 `Apply()` 与自动重启**，进入「待重启态」 | P0 | 下载完成后 3 秒、30 秒、直至用户点击前，进程仍在、`copy /Y` 未发生、`apply.bat` 未生成、`App.Quit()` 未调用；状态栏与更新卡停在待重启文案 | `Shell.cs`（`BeginDownload` 成功分支）；`AutoUpdater.cs` 内容逐字不动 |
| R1-02 | 待重启态 UI 明示「重启更新」，并说明「重启后即更新到新版本」 | P0 | 设置页更新大卡（标题/说明/主按钮）、关于页更新小卡、标题栏胶囊、状态栏一次性回执、托盘「检查更新」状态列均显示同语义文案；文案来自同一份 `UpdateSnapshot` | `UpdateState.cs`（`Derive` 的 `ReadyRestart` 分支 + stage=4 视图）、`Shell.cs`（`RenderUpdate` 唯一生产点）、`MainWindow.xaml` |
| R1-03 | 点击「重启更新」后才交付升级脚本并自动重启更新 | P0 | 点击 → `AutoUpdater.Apply()` → `LooksValid()` 复核 → 进程退出 → `apply.bat` 延时 `copy /Y` 覆盖自身并 `start` 拉起新 exe；全程无需用户手动操作；失败走既有 `UpdateFailed` 与回执语义 | `Shell.cs`（新增「点击重启」动作）、`AutoUpdater.Apply()`（**不改动，仅改调用时机**） |
| R1-04 | 八态状态机与分支优先序不变，仅把 `ReadyRestart` 语义由「即将重启」改为「待用户确认重启」 | P0 | `UpdatePhase` 枚举 8 项逐字不动；`Derive` 分支优先序不动；`UpdateSnapshot` 保持全 readonly；既有八态注入断言逐字不动 | `src/Core/UpdateState.cs` |
| R1-05 | stage=4 按钮视图：主 CTA 由「即将重启 / 禁用」改为「重启更新 / 可点且为唯一可点主操作」 | P0 | stage=4 时 `PrimaryText=重启更新`、`PrimaryEnabled=true`、`PrimaryVisible=true`；`CheckEnabled` / `BadgeEnabled` 仍为 false（不并发检查）；胶囊点击等价于主 CTA | `UpdateState.cs`（`Derive` 视图段）、`Shell.cs`（`RenderUpdate` / `UpdatePrimary` / `UpdateAction`） |
| R1-06 | `Settings.LastUpdated` 只在用户点击且 `Apply()` 成功后写入 | P0 | 停在待重启态时 `LastUpdated` 不变；`CheckUpdateAsync` 的 `LastUpdated != res.Latest` 重复升级闸门不被误触发；点击成功后写入目标版本 | `Shell.cs`、`Settings.cs`（读取口径不动） |
| R1-07 | 七语真译：新增中文文案全部 `A(zh,en,ja,ko,ru)` + 对应 `_de` 真译 | P0 | 新增 key 含「重启更新」「稍后重启」「新版本已下载完成…」「可重启更新」等；`_de` 写在 `InitOverrides()` 内、位于 `A()` 之前；德译 ≠ 英译、零汉字；繁中由 `Traditional()` 自动；`MISSING_DE=0` / `DE_WITH_CJK=0`；复用既有「安装版 / 便携版 / 暂不更新 / 取消」词条 | `src/Core/I18n.cs` |
| R1-08 | 提供「稍后重启」取消入口 | P1 | 点击后清掉半成品（复用既有 `AutoUpdater.Cancel()`）、回稳态、状态栏给回执；可再次点「立即更新」重新走一轮；不删当前正在运行的 exe | `Shell.cs`、`AutoUpdater.Cancel()`（不改） |
| R1-09 | 待重启态遇到用户退出 / 崩溃 / 下次启动，残留更新包不得被自动 Apply | P1 | 残留 `QiDian-new.exe` / zip 时，启动后仍走 G1/G2 版本闸门；不高于自身版本一律忽略，不写 `updates/`、不发 HTTP、不弹幻影 | `Shell.cs`、`UpdateState.cs`（闸门不动） |
| R1-10 | 便携版与安装版双形态都要真跑「下载 → 待重启 → 点击 → 覆盖升级」 | P1 | 两形态在**隔离目录**各跑通一条端到端链路；真机 `D:\Stftware\QiDian` 与正式卸载键零改动 | 回归/QA 侧；`AutoUpdater.cs` 不动 |

### 4.2 需求 2 · 关闭询问窗样式与留白

| ID | 需求 | 优先级 | 验收标准 | 涉及模块 |
|---|---|---|---|---|
| R2-01 | 勾选控件补齐自绘样式，消除「组件样式不对」 | P0 | `AskClose` 的 `CheckBox` 不再用 WPF 系统默认直角方块；改为与 `Dialogs.BtnStyle` / `MainWindow.xaml` 的 `Switch` 同族的圆角自绘样式；统一 `FocusVisualStyle={x:Null}` + 模板内 `IsKeyboardFocused` 同圆角描边，键盘可达性不丢、圆角不穿模 | `src/UI/Dialogs.cs`（`AskClose` + 新增样式工厂）、`MainWindow.xaml`（参照，不改） |
| R2-02 | 新增样式颜色全走 `Theme.*`，纳入样式缓存与主题切换重解析 | P0 | 不写死 hex；走 `Cached` / `ResetStyles()`；`SwapTheme() → ResetStyles()` 后深浅主题都重新解析；浅色只改 `Theme.Apply(false)` 的 10 支 hex；`Dialogs.InputStyle()` 缓存机制不变 | `Dialogs.cs`、`Theme.cs`（不改）、`Shell.cs`（`SwapTheme` 不改） |
| R2-03 | 留白收敛（用户授权细节自行判断） | P0 | 收敛窗口尺寸、标题栏 / footer 高度、Body 内边距与控件间距，使「一行问句 + 一个勾选项 + 一排按钮」紧凑不空旷；七语最长译文不裁切、不溢出、按钮不换行错位；深浅主题双验 | `Dialogs.cs`（`Dlg` 骨架与 `AskClose` 布局） |
| R2-04 | 三态行为与窗口硬约束全部不动 | P0 | 「彻底退出 / 保留托盘 / 取消」+「记住我的选择」语义不变；`Program.OnClosing` 仍是唯一决策点且「先 `e.Cancel=true` 再 `ShowDialog`」顺序不变；`Dlg` 必传 owner、`draggable=false`、`ShowInTaskbar=false`、`WindowStyle.None`、`NoResize`、`CenterOwner` 不变；`CloseAction` 仍是唯一决策源 | `Program.cs`（不改）、`Dialogs.cs`（仅样式/布局）、`Settings.cs`（不改） |
| R2-05 | 灰盒与键盘可达性回归 | P1 | 七语 40 页灰盒基线不变；Tab 聚焦时描边为同圆角强调色、无直角虚线穿模；`closeask` 专项 `taskbar_new=0` / `draggable=0` / `owner` / `noresize` / `no_border` 不回退 | QA 侧、`_probe/PageProbe.cs` |

### 4.3 需求 3 · 版本显示统一带形态

| ID | 需求 | 优先级 | 验收标准 | 涉及模块 |
|---|---|---|---|---|
| R3-01 | 统一格式 `v{Version} · {形态}`，形态词固定走 `I18n.T("安装版")` / `I18n.T("便携版")` | P0 | 标题栏 `VersionBadge` 安装版与便携版**都**显示形态（现状：安装版无形态、便携版只写「便携」）；分隔符统一 ` · `；复用既有词条七语真译与 `_de`（`installierte Version` / `portable Version`），不新增形态词条 | `Shell.cs:365`、`MainWindow.xaml:639`、`I18n.cs`（复用） |
| R3-02 | 其余可见点对齐同一格式，硬编码中文改走 I18n | P0 | 关于页副标题 `AboutSub`（已达标，作为格式样板）、关于页「版本」信息行、两个使用说明弹窗（`Dialogs.cs:844` 中文硬编码「便携版/安装版」→ `I18n.T`；`:928` 已达标）统一为 `v{Version} · {形态}`；既有「安装形态」信息行保留（零删除） | `Shell.cs:2842/2847/2849`、`Dialogs.cs:844/928` |
| R3-03 | 胶囊加长后的排版防挤压 | P1 | 德语 `installierte Version` 等最长译法下，标题栏胶囊不挤压相邻控件、不裁切、不换行错位；必要时用 ToolTip 承载完整文案但**不得省略形态** | `MainWindow.xaml:639`、`Shell.cs:365` |
| R3-04 | 安装器多处版本号补「安装版」形态 | P2 | 向导页眉 / 卡片标题 / 完成页等处的 `v{Version}` 后带形态，走 `InstallerI18n` 的 `SI18n.S()` 七语真译；安装器不显示「便携版」 | `src/Setup/Installer.cs`、`InstallerI18n.cs` |
| R3-05 | 启动项导出头 / 自检输出补形态 | P2 | `启点 · 启动管理器 · 启动项导出 v{Version}` 与 `启点自检 v{Version}` 后带形态；不影响文件格式与既有自检断言 | `Shell.cs:2040`、`Tools/SelfTest.cs:24/43` |
| R3-06 | 状态栏 / 托盘菜单当前不显示版本号 | P2 | 调研结论：`StatusText` 与托盘菜单 12 项均**不显示**版本号，不构成「只显示版本号」问题；本轮默认**不新增**，仅在待重启态由状态栏给一次性回执 | 不改（记录结论） |

### 4.4 全局 / 版本对齐

| ID | 需求 | 优先级 | 验收标准 | 涉及模块 |
|---|---|---|---|---|
| R0-01 | 版本号与夹具对齐 1.26.2 | P0 | `Program.cs:21`、`Setup/Installer.cs:18`、`_probe/release.json`、`_probe/pack.ps1` 统一；`_probe/PageProbe.cs` 的 `UaVer` 升到 **1.26.3**（假新版本夹具）、护栏目录换 `qd1262/iso`，否则 `Compare(latest, App.Version) > 0` 不成立、自动更新专项全崩 | 工程师 / QA 侧 |
| R0-02 | `CHANGELOG.md` 历史原文不改只追加；`BuildChangelog` 追加 v1.26.2 组 | P0 | 历史各组逐字不动；新增 3 条（对应三条需求）并七语真译；共同署名 DeepSeek + WorkBuddy | `CHANGELOG.md`、`Shell.cs:BuildChangelog`、`I18n.cs` |
| R0-03 | 零删除、改动前留快照可回退 | P0 | 不删任何源码/文档/历史词条；改动前快照落 `H:/Core/_pre_v1262`；失败可一键回退到 v1.26.1 | 工程流程 |
| R0-04 | v1.26.0 六层防御与 G1/G2 一律不回退 | P0 | 见 §6.2 清单，逐条保持 | `UpdateState.cs`、`Shell.cs`、`AutoUpdater.cs`、`UpdateChecker.cs` |

**条目数：25 条**（P0 = 17，P1 = 5，P2 = 3）；其中需求 1 共 10 条、需求 2 共 5 条、需求 3 共 6 条、全局对齐 4 条。

---

## 5. UI 设计说明

### 5.1 需求 1 ·「重启更新」提示

**出现位置**（沿用现有控件，不新增窗口、不新增页面）：

| 位置 | 现有控件 | 待重启态呈现 |
|---|---|---|
| 设置页「更新」大卡 | `UpdTitle` / `UpdHint` / `BtnUpdateGet` / `BtnUpdateNow` / `UpdLast` | 主区显示「更新已下载完成，重启后生效」+ 主按钮**「重启更新」**（强调色、可点）；「立即检查」禁用；副入口「稍后重启」 |
| 关于页更新小卡 | `UpdateState` / `UpdAboutState` / `BtnCheckUpdate` | 同语义短文案 + 「重启更新」可点 |
| 标题栏胶囊 | `BtnUpdateBadge` / `UpdBadgeText` / `UpdBadgeDot` | 短文案「可重启更新」+ Accent 色点，点击等价于主 CTA；ToolTip 带完整说明 |
| 状态栏 | `StatusText` | 进入待重启态时给**一次性**回执，不承载按钮、不抢焦点 |
| 托盘「检查更新」行状态列 | `SetStatusCell` 消费 `UpdateStateHub.Current` | 随快照显示同语义状态，无需改代码，但译文要覆盖七语 |

**按钮文案与状态流**：

```
[发现新版] ──点「立即更新」──> [准备中…] ──> [下载中 x% · 暂不更新可点]
                                              │ 下载/解压/校验成功（新增：不 Apply、不 Quit）
                                              v
                              ★[待重启态 / ReadyRestart, stage=4]
                                 标题：更新已下载完成
                                 说明：重启后即更新到新版本，点「重启更新」立即生效
                                 主按钮：「重启更新」（唯一可点主操作）
                                 副入口：「稍后重启」（P1）
                                 胶囊：「可重启更新」
                                  │
                    ┌─────────────┴─────────────┐
              点「重启更新」                点「稍后重启」/ 不点
                    v                             v
        AutoUpdater.Apply()              AutoUpdater.Cancel() → 回稳态
        → LooksValid() 复核               （不点则一直保持待重启态，
        → LastUpdated 写盘                  用户可继续工作，绝不自动重启）
        → App.Quit()
        → apply.bat 延时 copy /Y 覆盖自身
        → start 拉起新 exe（= 自动重启并生效）
```

- 八态枚举数量与名称不变；只把 `ReadyRestart` 的语义从「即将重启」改为「待用户确认重启」，并同步 `Derive` 里 `shortText / title / detail / badge` 与 stage=4 的 `PrimaryText / PrimaryEnabled`。
- 失败路径沿用 `UpdateFailed` + `重试更新` 与 `apply.bat` 回执语义，不新增错误分支。
- **不新增弹窗、不做二次确认**：用户明确要求「点击后软件才自动重启」，一次点击即执行。

### 5.2 需求 2 · 关闭询问窗

**组件样式方向**（只给方向与验收，具体数值交架构师/工程师判断，用户已授权）：

1. **根因**：`AskClose` 里 `new CheckBox()` 只手工设了 Content / Foreground / FontFamily / FontSize / Margin，**没有指定 Style** → 落到 WPF 系统默认直角方块 + 默认直角虚线焦点框；而按钮走 `Dialogs.BtnStyle`（圆角 8、`FocusVisualStyle={x:Null}`、模板内 `IsKeyboardFocused` 同圆角描边），主窗口有 8 个自绘样式与 `Switch` 圆角开关。这个混搭就是用户说的「组件样式不对 / 老问题又犯了」。
2. **对齐方案**：给勾选控件补一个 `Dialogs` 内的自绘样式（与 `BtnStyle` 同族：圆角、Theme 强调色、`FocusVisualStyle={x:Null}` + `IsKeyboardFocused` 同圆角描边），纳入 `Cached` 缓存与 `ResetStyles()`；颜色一律取 `Theme.*`，浅色只由 `Theme.Apply(false)` 的 10 支 hex 派生。
3. **留白收敛方向**：`Dlg` 骨架当前标题栏 44 / footer 58 / `ScrollViewer.Padding=18,0,26,0` / `Body.Margin=0,2,6,10` / 窗口 500×250，对「一行问句 + 一个勾选项 + 三枚按钮」偏空旷；整体等比收紧窗口高度、行高、内边距与控件间距，让内容成组居中而不飘。以七语最长译文（尤其德语）为上限做排版校验。
4. **不动清单**：三态 + 记住选择、`OnClosing` 单一决策点与 `e.Cancel` 顺序、`Dlg` 无边框 / 不可拖动 / 不可缩放 / `CenterOwner` / `ShowInTaskbar=false` / 必传 owner、动画 `Shell.Anim()`。

### 5.3 需求 3 · 版本显示统一格式

**统一格式：`v{Version} · {形态}`**（分隔符 ` · `），形态词复用既有 `I18n.T("安装版")` / `I18n.T("便携版")` 词条（已含七语真译与 `_de`）。

| 位置 | 现状 | 目标 |
|---|---|---|
| 标题栏 `VersionBadge` | `v1.26.1`，便携版加 ` · 便携`，**安装版无形态** | `v1.26.2 · 安装版` / `v1.26.2 · 便携版` |
| 关于页副标题 `AboutSub` | `v1.26.1 · 安装版/便携版 · OS` ✔ | 格式样板，不动 |
| 关于页「版本」信息行 | `v1.26.1` | `v1.26.2 · 安装版/便携版`（「安装形态」行保留） |
| 使用说明弹窗（中文） | 硬编码「便携版 / 安装版」 | 改走 `I18n.T`，格式对齐 |
| 使用说明弹窗（英文） | 已走 `I18n.T` ✔ | 格式对齐 |
| 安装器 | 多处 `v1.26.1` | P2 补「安装版」，走 `SI18n.S()` |
| 导出头 / 自检输出 | `…v1.26.1` | P2 补形态 |
| 状态栏 / 托盘菜单 | 不显示版本号 | 默认不新增（调研结论） |

---

## 6. 约束与风险

### 6.1 硬约束（逐条复述，不得打折）

1. **七语全量真译**：zh-CN / en-US / ja-JP / ko-KR / ru-RU / zh-TW / de-DE；新增中文文案必须有对应 `_de` **真译**且写在 `A()` **之前**；德译 ≠ 英译、零汉字；繁中由 `Traditional()` 自动。
2. **便携版与安装版双形态都要真跑**，不是只编译通过。
3. **零删除**：不删源码、文档、历史词条、历史 CHANGELOG 原文。
4. **改动前留快照可回退**。
5. **真机 `D:\Stftware\QiDian` 与正式卸载键零改动**（端到端覆盖升级只能在隔离目录验证）。
6. **`CHANGELOG.md` 历史原文不改只追加**。
7. **共同署名 DeepSeek + WorkBuddy**。
8. 技术栈冻结：C# / .NET Framework 4.x / WPF + WinForms 自绘安装器，Roslyn `csc.dll` `-langversion:7.3`，无 csproj / 无第三方依赖，Win7 SP1 底线。

### 6.2 不能回退的 v1.26.0 防御（P0 红线）

| 层 | 内容 | 本轮要求 |
|---|---|---|
| L1 | 启动结论对账 `Settings.ReconcileUpdateConclusion()` | 逐字不动 |
| L2 | 恢复态重算 `Shell.RestoreUpdateResult()` | 逐字不动 |
| **L3 / G1** | `UpdateState.CanUpgrade()` 是**唯一「是否升级」事实源**；`Derive` 顶部归一化 + `upgradePhase` 门控；禁止裸用 `upd.Newer` | 只改 `ReadyRestart` 文案与 stage=4 视图，**不得碰判定逻辑** |
| L4 | 同源落盘 `Shell.SaveUpdateConclusion(res)` | 逐字不动 |
| **L5 / G2** | 五处下载闸门：`UpdatePrimary` / `UpdateAction` / `StartAutoUpdate` / `RefreshAssetsForUpdate` / `BeginDownload`，且 `BeginDownload` 后台第一行再判一次 | 一处不减；新增「重启更新」点击路径**不得绕过**版本闸门 |
| L6 | 回执语义 `ParseApplyResult` / `NoteApplyResult` | 逐字不动 |
| 单一状态源 | `Shell` 私有字段唯一可写、`Derive` 唯一派生、`UpdateStateHub.Publish` 唯一发布、`RenderUpdate` 唯一生产、托盘按 `Revision` 幂等消费 | 保持；待重启态仍从同一份 `UpdateSnapshot` 派生 |
| 口径 | 版本比较唯一走 `UpdateChecker.Compare`；八态枚举与 `Derive` 分支优先序不动；`UpdateSnapshot` 全 readonly | 保持 |
| 冻结文件 | `AutoUpdater.cs` 的 `Download / Extract / LooksValid / Apply / Cancel / ParseApplyResult / ReadApplyResult` 与 `apply.bat` 内容；`UpdateChecker.cs` 的 `Check / Compare / SanitizeAssets / Due` | **一行不动**；只把 `Apply()` 的**调用时机**从「下载完成自动」挪到「用户点击后」 |

### 6.3 自动更新改动的系统级风险

| # | 风险 | 缓解 / 验收要求 |
|---|---|---|
| RK-1 | **待重启态是进程内内存状态**：用户不点而关机/退出/崩溃，`QiDian-new.exe` 与 zip 留在 `updates/`，下次启动可能拿到半成品 | 下次启动必须继续走 G1/G2 闸门，不高于自身版本一律忽略；**绝不自动 Apply**；残留清理复用既有 `Cancel()` 语义（不删运行中的 exe） |
| RK-2 | **进程退出与 `apply.bat` 的竞态**：`ping` 延时 `copy /Y` 需等主进程退出、exe 句柄释放 | 沿用既有「30 次重试 + OK/FAILED 回执」；点击后仍由 `App.Quit()` 正常退出，不改脚本内容；隔离目录双形态实跑验证 |
| RK-3 | **`LastUpdated` 写早了**：停在待重启态就写盘，会让 `CheckUpdateAsync` 的 `LastUpdated != res.Latest` 闸门误判「已更新」而不再提示 | 只在 `Apply()` 成功后写（R1-06） |
| RK-4 | **待重启态的并发动作**：托盘「检查更新」、`UpdatePrimary`、点击 ✕ 退出 | 检查类入口一律禁用或走既有闸门；退出路径不得误触发 `Apply()`；`OnClosing` 单一决策点不变 |
| RK-5 | **关闭询问窗与待重启态叠加** | 默认不叠加提示，关闭流程保持单一职责（见 §7 Q5） |
| RK-6 | 既有 Known Issues 沿用：`apply.bat` 用 `Encoding.Default`（非 936 代码页中文路径可能乱码）、`highestAvailable` 提权态、Win7 SP1、125%/150% DPI、真机端到端 `copy /Y` 覆盖升级未实跑 | 隔离目录验证；真机与正式卸载键零改动 |
| RK-7 | 胶囊与询问窗在**德语等长译**下的排版溢出 / 直角虚线焦点框穿模 | 七语 40 页灰盒 + 深浅主题双验 + 键盘可达性断言 |

### 6.4 其他约束

- 版本四处（`Program.cs`、`Installer.cs`、`release.json`、`pack.ps1`）与夹具 `UaVer` / 护栏目录必须同步，否则自动更新专项会「看起来像机制被改坏了」的假失败。
- 需求 2 的样式改动不得改 `Theme.Apply(false)` 的 10 支 hex 之外的硬编码颜色，也不得破坏 `SwapTheme() → ResetStyles()` 的重解析路径。

---

## 7. 待确认问题（不拍板即按推荐默认值执行）

| # | 问题 | 推荐默认值 |
|---|---|---|
| Q1 | 待重启态要不要给「稍后重启」取消入口？ | **要**。复用既有 `AutoUpdater.Cancel()` 清半成品并回稳态，用户可再次点「立即更新」重下一轮；不点也一直保持待重启态。 |
| Q2 | 待重启态要不要跨进程保留（下次启动继续提示）？ | **不保留**，仅本次会话内有效；残留包下次启动按版本闸门忽略，绝不自动 Apply。实现最简、风险最低。 |
| Q3 | 版本形态标识要覆盖到安装器 / 导出文件 / 自检输出吗？ | **P0 只覆盖主程序可见 UI**（标题栏胶囊、关于页、两个使用说明弹窗）；安装器 / 导出头 / 自检输出列 P1/P2，本轮有余力再做。 |
| Q4 | 关闭询问窗的勾选控件用哪种自绘样式？ | **与主窗口 `Switch` 同族的小号圆角勾选/开关样式**（颜色走 Theme、同圆角焦点描边），不引入系统默认 CheckBox 外观。 |
| Q5 | 点 ✕ 时若正处于待重启态，询问窗要不要加一行「有更新待重启」？ | **不加**，保持关闭流程单一职责；待重启提示只在更新卡 / 胶囊 / 状态栏呈现。 |

---

## 附：给主理人确认的大白话版（≤10 行，供转用户点头）

1. 更新下载完不会再自己重启了，你正在干活也不会被打断。
2. 下好后界面上会出现一个「重启更新」按钮，写明「重启后就是新版本」。
3. 你不点，它就一直照常开着；想晚点弄可以点「稍后重启」。
4. 你点一下，它才自动重启，重启完就是新版，不用你手动装。
5. 关软件时那个小窗会修好看：勾选框和按钮跟主程序一套样式，空白收紧，选项不变。
6. 版本号后面统一加「安装版」或「便携版」，不再有的地方只写个数字。
7. 七种语言的文字都跟着翻好，深色浅色两种配色都试过。
8. 老版本那些防出错的保护一条不撤，真机上的正式安装一点不动。
9. 改之前先留备份，随时能退回去。
10. 安装版和便携版都会真的跑一遍，不是只改改样子。
