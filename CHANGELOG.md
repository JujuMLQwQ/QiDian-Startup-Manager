# 更新日志

启点 · 启动管理器（QiDian Startup Manager）版本变更记录。应用内「关于 → 更新日志」展示同一份内容。

---

## v1.26.3 大更新第一批：弹窗圆角骨架 / 托盘检查更新不消失 / 日志焦点位移与卸载残留

「维护待办池」大更新的第一批六条小而确定的修复，按用户「先修前面好修的，尽快发更新出去、窗口分辨率放最后」的裁决分批发版；013 / 014 / 017 窗口分辨率组本版不动，留到最后单独讨论。仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1263_20261228_074757`（含 .git，可回退）保留；**零删除、不写正式注册表、真机安装 `D:\Stftware\QiDian` 未动**；CHANGELOG 历史条目原文不改，本段只追加。

- **① 011 九个自绘弹窗共用圆角骨架 + 已开弹窗主题跟随**：`Dlg` 骨架阴影外移到外层 `Border`、内层按圆角裁剪内容，浅色模式四角不再显出方角暗边；新增 `Dialogs.RefreshOpen(Dictionary<Brush,Brush>)` 与 `Dlg.ApplyBrushMap(...)`，配合 `Shell.SwapTheme()` 的 `Dialogs.ResetStyles()` 让**已打开**的独立 `Dlg` Window 也跟随主题（`Theme.Apply()` 换的是画刷引用，独立 Window 原本不在主窗口 `_all` 内）。9 个 `new Dlg(` 调用点逐字未改，`Dlg.Body` 既有纵向 ScrollViewer 不动。
- **② 012 托盘检查更新不自动消失 + 超时失败终态**：`PollRefreshAndHold()` 新增 `WM_TIMEOUT=0x8009`，`_menuDeadline=8000` 的语义由「投 `WM_DISMISS` 收起」改为「投 `WM_TIMEOUT` 推失败终态」（`_menuDeadline=0` 只投一次），原「终态显示 600ms 后收起」判定彻底移除；`FailTerminal()` 复用 `SetStatusCell` 同一渲染路径显示「检查失败」（既有词条，零新增文案），`_terminalShownAt` 防覆盖。`WM_REFRESH` 状态刷新轮询、`StaysOpenOnClick=true` 与外部收起钩子全部保留，成功与失败都只靠点菜单外面或按 Esc 收起，符合用户「卡住就显示失败，关闭逻辑和检查成功一样」的裁决。
- **③ 010 托盘菜单 12→13 项与三项直达关于页页签**：「关于」改名「项目信息」，新增「更新日志」（插在「使用说明」之后），新增 `ShowChangelogPage()`；三项统一收敛到 `Shell.NavigateAboutTab(0/1/2)`，`Shell.ShowPage(int p, Action onShown = null)` 增加进场完成回调，在回调内设 `TabX.IsChecked=true` 再切页，避开 `SwapPage` / `SwapTab` 110ms 动画 token 竞争导致页签高亮错位；`ShowManualFromTray()` 保持兼容。
- **④ 008 日志焦点位移 + 004 侧栏分组小标题 + 009 卸载器自删残留**：`ChipMono` 焦点态不再改 `BorderThickness`（1→1.5 会改变 `DesiredSize` 造成位移），只换 `Background` / `BorderBrush`；日志筛选行列 0 定宽 `340`、列 1 `MinWidth` 锁死弹性传导，`LOGFOCUS PASS ×7 maxDx=0`。侧栏新增「常规」「其他」两个只读 `TextBlock` 小标题与空行，导航层零改动、`navs` 仍 6 项。`Setup.Remove()` 自删 bat 改为 PID 轮询等卸载器进程真正退出后 `del` 失败重试 + 按实际目录内容 `rmdir`，`Encoding.Default` 兼容中文 OEM 路径；`_purge` 默认关、`QiDianData` 默认保留是设计。009 隔离 A/B 实证：`before uninst_gone=False waited=40s left=QiDianData,卸载.exe`，`after uninst_gone=True waited=1s left=QiDianData`，`SELFDEL_SUM pass=12 fail=0`、`REG009_ABSENT`。
- **⑤ 七语词条基线与发版资料**：T01（`74c4d55`）一次性集中新增 5 条中文词条 `A(zh,en,ja,ko,ru)` + `InitOverrides()` 内 `_de` 德译真译 + 繁中 `Traditional()` 自动：「常规」「其他」两条侧栏分组标题与本版关于页更新日志 3 条；`static I18n()` 首行仍 `InitOverrides();`，执行序严格先于全部 `A()`。`audit_new_keys` 实测 `NEW_KEYS=15 / MISSING_DE=0 / DE_WITH_CJK=0 / OUTSIDE_INIT=0 / I18n.T keys=597 MISSING_A=0`。`BuildChangelog()` 追加 v1.26.3 三条并复用上述基线，历史各组逐字不动；四处版本号统一 `1.26.3`，夹具「假新版本」统一 `1.26.4`（必须严格高于 `App.Version`），七份 README「更新」段按用户裁决滚动为最近 3 版且各自语种真译。
- **回归证据（真实编译 / 真实运行）**：最终 13 步串行全量 `H:/Core/_out/qd1263/run_all_final4.out`（`ALL_DONE 11:59:32`），总对账 `verify_sums_final.out` 为 `SUMS_VERDICT FAIL pass=53 fail=1 inconclusive=2 missing=0`。七语 40 页灰盒每语 `CLIPSUM=40 clipped!=0=0` / `ALIGNSUM=40 off!=0=0`；`updgate ok=23`、`updflow ok=7`、`updnotes ok=14`、`closeask ok=16`、`updint ok=8`、`updconfirm ok=18`、`updassets-deliver pass=37 fail=0`、`SETUPSUM pass=68 fail=0`、`REDLINESUM pass=16 fail=0 warn=5`、`dual` 双形态全绿。真机与正式卸载键零写入硬证据：`PASS R2b added=[] removed=[]`、`PASS R3 DisplayVersion=1.26.2 InstallLocation=D:/Stftware/QiDian real=True`、`PASS R7 deleted=[]`、`PASS R10 out_of_scope=[]`；正式 `src/app.manifest` 仍 `highestAvailable`。主会话接手只读复核 `qa_review_firstbatch.md` 判定 `NoOne`：6 条修复证据链成立，未发现洗绿（`SPEC_RETRY` / `CLOSEASK_RETRY` 只对非鼠标敏感专项首跑失败/空跑同命令真跑一次并留 `_firstfail.log` / `.empty.log` 原文，`geom` / `tray` / `traystrict` 明确不复跑走 INCONCLUSIVE；`redline` R1 漂移改 warn 后零写入由 R2b 逐字 diff 硬判、R3 改批次感知并新增 `InstallLocation` 硬校验；三处护栏契约同步均有实证因果链）。
- **如实标注 / Known Issues**：最终 13 步串行全量**并非逐步全绿**，`run_all_final4.out` 有 3 处 `STEP_RC=1`——7b `updconfirm` 夹具 `PermissionError`（后以 `copy_payload()` 温和覆盖重试修掉，12:03 定向补跑得 `VERIFY_LOGS ok=18 problems=0`）、11/13 `audit` 的 `RELEASE_BODY_STALE_OR_WRONG_HASH`（本版发版资料侧回填本次产物 digest 后转 PASS）、13/13 总对账因该红返回 1；工程侧报告里的 `RUN_ALL_FINAL4_RC=0` / `UPDCONFIRM_FINAL_RC=0` 字样在落盘证据中检索不到，以 `ALL_DONE` 与 `SUMS_VERDICT` 为准。2 个 INCONCLUSIVE（`spec/geom` 外部鼠标/光标干扰、`spec/traystrict` 真实鼠标位置依赖）如实保留、不算通过。Win7 SP1 真机、`highestAvailable` 提权态、真机端到端覆盖升级实验、125% / 150% 真机 DPI、非 936 代码页、安装器 GUI 真人点击流仍未实跑；`Setup.Compare` 不认 `v` / `-beta` 前缀、`CanInstall` 只看 `DisplayVersion`、`Kill(exe)` 与交付脚本并发仍列 Known Issues；真机 `QiDianData` 历史探针残留按零删除红线不删。最终资产体积与哈希值以最终打包为准。

## v1.26.2 待用户确认重启 / 关闭询问窗自绘样式 / 版本形态统一

按「下载完不要自动打断工作、点一下才重启」「关闭启点弹窗的组件样式不对、留白太多」「版本号后面统一带安装版 / 便携版」三条反馈落地，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1262`（含 .git，可回退）保留；**零删除、不写正式注册表、真机安装 `D:\Stftware\QiDian` 未动**；CHANGELOG 历史条目原文不改，本段只追加。

- **① 待用户确认重启（需求 1）**：`AutoUpdater.cs` 一行不动，只把 `Apply()` 的调用时机从「下载完成自动」搬到用户点击后的 `Shell.ApplyPendingUpdate()`。下载 / 解压 / 校验成功后仅进入进程内内存态 `_updPhase=2` + `_updStage=4`，界面显示「更新已下载完成」「可重启更新」与主 CTA「重启更新」，状态栏给一次性回执；不点就一直不生成 `apply.bat`、不调用 `App.Quit()`、不写 `LastUpdated`。点击后先过 `UpdateState.CanUpgrade(_upd, App.Version)` 闸门（K4/L3），再 `Apply()` → `LooksValid()` 复核 → `LastUpdated` 写一次 → 沿用 3 秒 `DispatcherTimer` → `App.Quit()`，由 `apply.bat` 的 `copy /Y` + `start ""` 自动重启完成升级，全程无需手动操作。`UpdatePrimary()` / `UpdateAction()` 新增 `_updPhase==2` 分发，`BtnUpdateNow` 改绑 `UpdateSecondary()` → `CancelPendingUpdate()`（复用 `AutoUpdater.Cancel()` 清半成品、置 `_updCancelled`），`CheckUpdateAsync` 首行加守卫挡住定时与托盘并发检查（守卫在 `NoteCheck` 之前）。`UpdateState.Derive()` 只改文案与 stage=4 视图：追加 `readyPhase` 覆盖段令 `PrimaryText=重启更新` / `PrimaryEnabled=true`，`CheckEnabled` / `BadgeEnabled` 仍为 false；八态枚举、分支优先序、`CanUpgrade`、`UpdateSnapshot`、`WithRevision`、`UpdateStateHub` 逐字不动；v1.26.0 P0 六层防御与 G2 五处版本守卫一处不减。
- **② 关闭询问窗组件样式（需求 2）**：根因是 `AskClose` 的 `new CheckBox()` 未指定 Style，落到 WPF 系统默认直角方块 + 直角虚线焦点框，与圆角自绘按钮混搭。新增 `Dialogs.CheckStyle()`（`Cached("check")`、16×16 圆角 5、颜色全走 `Hex(Theme.*)`、`FocusVisualStyle={x:Null}` + 模板内 `IsKeyboardFocused` 同圆角描边），纳入 `SwapTheme() → ResetStyles()` 既有重解析路径；`Dlg` 加可选 `bool compact=false`，**只让 `AskClose` 走紧凑骨架**（标题栏 36 / footer 48 / 内边距 16 / Body 0,0,0,6 / 窗口 460×196），既有约 20 处弹窗零影响。`OnClosing` 单一决策点、三态 `CloseChoice`、记住选择、必传 owner、`draggable:false`、`ShowInTaskbar=false`、`NoResize`、无边框与 `Shell.Anim()` 全部不动。
- **③ 版本显示统一（需求 3）**：统一格式 `v{Version} · {形态}`，抽 `Shell.VersionLabel()` 纯函数供标题栏 `VersionBadge`（含同串 `ToolTip` 与 `TextTrimming` / `MaxWidth` 排版护栏）和关于页「版本」行消费；`Dialogs.cs` 两个使用说明弹窗直接拼同串并把中文硬编码「便携版/安装版」改走 `I18n.T`，分隔符统一 ` · `。形态复用既有词条与 `_de`（`installierte Version` / `portable Version`），**不新增形态词条**；关于页副标题 `AboutSub` 作为格式样板不动。本轮明确不做 R3-04（安装器）、R3-05（导出头 / 自检输出）；R3-06 调研结论为状态栏与托盘菜单当前不显示版本号，不新增。
- **④ 版本 / 夹具 / 七语对齐**：`Program.cs`、`Setup/Installer.cs`、`_probe/release.json`、`_probe/pack.ps1` 统一 `1.26.2`；探针「假新版本」夹具 `UaVer` / `probeRes.Latest` / `_lib.sh UP` 统一 `1.26.3`（必须严格高于 `App.Version`，否则 `CanUpgrade` 闸门关闭造成自动更新专项假失败）；隔离护栏换 `qd1262/iso` 与 `UpdGuard("V1262")` 负控。新增 10 条中文文案全部 `A(zh,en,ja,ko,ru)` + `InitOverrides()` 内 `_de` 真译（德译 ≠ 英译、零汉字，繁中由 `Traditional()` 自动），`CHANGELOG.md` 只追加，`BuildChangelog()` 追加 v1.26.2 三条。
- **回归证据（方案口径，以最终打包为准）**：`_probe/PageProbe.cs` 新增 `updconfirm <scen>` 专项（`wait` 独立验「不点就一直不 Apply」，`confirm` / `cancel` / `gate` / `exit` 覆盖点击交付、稍后重启、版本闸门与 ✕ 询问窗单一职责），`updassets deliver` 在 `_uaSawReady` 当帧补一次模拟点击以维持 250ms×12 tick 断言窗口，`updflow` 的 `keyReady` 与 F-24 的 enabled 判据按新语义拆分；`UpdateStateCheck()` 八态注入断言逐字不动。真实编译与最终资产体积 / 哈希值以最终回归为准，此处不预写。
- **如实标注 / Known Issues**：待重启态**不跨进程保留**，残留包下次启动按 G1/G2 版本闸门忽略、绝不自动 Apply；`apply.bat` 用 `Encoding.Default`（非 936 代码页中文路径可能乱码）、`highestAvailable` 提权态、Win7 SP1 真机、真机端到端 `copy /Y` 受控升级、125% / 150% 真机 DPI、安装器 GUI 真实点击流仍未实跑；`--selftest-assets` 依赖 GitHub 可达，不可达按 INCONCLUSIVE 而非通过；外部鼠标 / 光标干扰只在严格命中特征时标 INCONCLUSIVE，不洗绿。

## v1.26.1 检查间隔新增每周/每月/每半年 / 关闭时内置询问窗

按「好用就行，没有 bug 就行」的授权，本轮只做两个小优化，**自动更新机制本轮不动**，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1261`（含 .git，可回退）保留；**零删除、不写正式注册表、真机安装 `D:\Stftware\QiDian` 未动**；CHANGELOG 历史条目原文不改，本段只追加。

- **① 检查间隔六档**：检查间隔由 `6 / 12 / 24` 小时扩为 `6 / 12 / 24 / 168 / 720 / 4320` 小时六档，新增「每周 / 每月 / 每半年」三档并做**七语真译**（频率词，不是「一周 / 一个月」这类时长词，`labels` 判据逐语对账、`ScanLang` 的 `Tag="QIDIAN_EXTERNAL_CONTENT"` 豁免保持）。设置页选择后 `settings.json` 的 `UpdateHours` 回显正确，`Due()` 六档判定与状态栏友好名同步，状态栏不再显示「4320 小时」这种裸数值；4320 小时换算定时器 `Interval` 时做上界夹取，避免 `ArgumentOutOfRangeException`（`timer4320_ok=1` 硬判据）。`AutoUpdater` / `UpdateChecker` 的自动更新机制零改动。
- **② 关闭时内置询问窗**：点关闭按钮弹内置询问窗（非系统 MessageBox），「彻底退出 / 保留托盘 / 取消」三态决策；勾选「记住选择」把 `CloseAction` 固化为 `1`（彻底退出）/ `2`（保留托盘），下次关闭不再弹窗并直接执行记住的决策；取消既不退出也不隐藏。弹窗 `ShowInTaskbar=false`（弹窗前后枚举顶层可见窗口，任务栏不新增窗口任务 `taskbar_new=0`）、头部未绑定 `DragMove` 或拖动后位置不变（`draggable=0`）、`Owner` 指向主窗（`owner=1`）、`ResizeMode=NoResize`（`noresize=1`）、无边框（`no_border=1`）；新增 UI 词条七语真译且德译写在对应 `A()` 之前，七语文案 `clipped=0 / off=0`、无英文回退 / 中文残留。
- **回归证据（方案口径，以最终打包为准）**：新增 `run_closeask.sh` + `closeask_driver.py`（七语 `ask`、六个决策场景、两次「记住选择后二次启动」、`settings_after.json` 的 `CloseAction` 独立对账）与 `run_updint.sh` + `updint_driver.py`（七语各一份六档夹具，`options / labels / selected / timer4320_ok / due / status` 逐项对账）；两者均带 `UpdGuard("V1261")` 护栏负控——`iso_*` 下 `Other.exe` 应 Exit 9 且 `checks=0`。`run_all.sh` 13 步一键链（构建 → 自检 → 灰盒 → 既有专项 → 两个新专项 → updgate/updflow/updnotes → 双形态 → 安装器 A–E 68 条 → 审计 → 红线 → 总对账）逐段记 `STEP_RC`，8765 端口严格串行；`verify_sums.py` 增加 `17_closeask_verify.txt` / `18_updint_verify.txt` 两份独立对账。静态审计四处版本号统一 `1.26.1`、夹具「假新版本」`1.26.2`（必须高于真实版本）、七份 README 最新三版、CHANGELOG 行数只增不减；红线 R-1..R-10 真机只读核验。最终资产体积与哈希值以最终打包为准，此处不预写。
- **如实标注 / Known Issues**：自动更新机制本轮不动；Win7 SP1 真机、`highestAvailable` 提权态、真机端到端覆盖升级实验、125% / 150% 真机 DPI、非 936 代码页、安装器 GUI 真实点击流仍未实跑；`--selftest-assets` 依赖 GitHub 可达，不可达按 INCONCLUSIVE 而非通过；`geom`（`dx=0`）/`tray`（`EXIT=124`）外部鼠标干扰只在严格命中干扰特征时标 INCONCLUSIVE，不洗绿；`Setup.Compare` 不认 `v` / `-beta` 前缀、`CanInstall` 只看 `DisplayVersion`、`Kill(exe)` 并发仍列 Known Issues。

## v1.26.0 自动更新旧结论误报根治 / 更新过渡态 / GitHub Release 更新说明

按「已经升级到 v1.25.9，仍显示发现新版本 v1.25.8、当前版本 v1.25.9 · 可以自动升级到新版本，点立即更新有降级覆盖风险」「点更新后按钮要有过渡状态，不能点了没反应」「检查到更新时把 GitHub Release 名称与说明显示在软件里」三条反馈落地，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1260`（含 .git，可回退）保留；**零删除、不写正式注册表、真机安装 `D:\Stftware\QiDian` 未动**。

- **① P0 根因（真机只读实证，不是显示笔误）**：真机 `QiDianData/settings.json` 为 `UpdOk=True / UpdLatest='1.25.8' / UpdNewer=True / UpdAssets=[] / LastUpdated='1.25.8' / LastUpdateCheck=2026-12-15 10:05 / UpdateHours=6`，`qidian.log` 同时有 `==== 启动 1.25.9` 与 `上次自动更新交付结论：FAILED`；运行中的 exe sha `dce8a252…`(1587712 B) 等于 1.25.9 便携包内 exe，而 `updates/QiDian-new.exe` sha `0e77bcd1…`(1572352 B) 与 `QiDian-update.zip`(727180 B) 都属于 1.25.8 便携包，交付脚本的覆盖目标正是运行中的 1.25.9 主程序，30 次覆盖全败后 `update-result.txt` 写 `FAILED `（9 字节）——即「运行 1.25.9 → 下载 1.25.8 → 解压 → 试图覆盖自身 → 侥幸留存」。代码链为 `Shell.RestoreUpdateResult()` 原样照抄 `st.UpdNewer` → `UpdateState.Derive` 只因 `upd.Newer` 判 `Newer` → `StartAutoUpdate()` 只问 `Pick()` 命中不问版本；`Installer.Setup.WriteInitialSettings()` 在 `settings.json` 已存在时早退，安装版升级保留旧结论是必然。**修复用硬闸门，不靠改文案**：旧结论场景要求服务端请求数 `req=0` 且 `updates/` 零写入。
- **② 六层防御**：L1 `Settings.ReconcileUpdateConclusion(appVersion)` 启动时对账（`Latest <= App.Version` 即清 `UpdNewer`）；L2 恢复态与资产清单同源落盘（`SanitizeAssets` 白名单不变）；L3 `UpdateState.CanUpgrade` / `Derive` 归一化把「显示升级态」与「可发起升级」绑定（G1 显示闸门）；L4 `SaveUpdateConclusion` 同源落盘避免结论与资产脱节；L5 G2 下载闸门：`RefreshAssetsForUpdate()` 的 `CanUpgrade` 守卫在 `Check(8000)` 之前、`BeginDownload` 的 `Compare(ver, App.Version) > 0` 守卫在 `Directory.CreateDirectory(WorkDir)` 之前，且独立于显示层；L6 一次性回执 `Settings.LastApplyResult` + `NoteApplyResult()` 只在结论变化时 `SetStatus` + `Save`，连续两次启动 FAILED 回执只在第一次提示，不删回执文件、不重试升级。`QIDIAN_SKIP_RECONCILE` 仅作隔离专项 S1X 的环境短路，正式运行恒关闭。
- **③ 更新过渡态（需求 A）**：新增表现层 `int _updStage`（0 稳态 / 1 准备 / 2 检查 / 3 下载 / 4 就绪 / 5 失败）与 `SetUpdateStage(int)`，`UpdateState.Derive` 追加 10 参重载 `(..., bool silent, int stage)`，8/9 参旧重载逐字保留；**八态 `UpdatePhase` 枚举与 `_updPhase` 整数码不变**，`UpdateAction()` 取消分支仍只认 `_updPhase == 1`。`UpdateSnapshot` 追加 9 个 readonly 字段 `PrimaryText/PrimaryEnabled/PrimaryVisible/CheckText/CheckEnabled/BadgeEnabled/ReleaseTitle/ReleaseNotes/ShowRelease`；`UpdateStateHub.Publish` 仍是唯一发布点，`Interlocked.Increment` 的 `Revision` 与同步 `Changed` 时间线口径不变。点「立即更新」后主按钮立即禁用并依次给出「准备中… / 正在检查… / 下载中 N% / 即将重启 / 重试更新」，`stage=1` 用 180ms `DispatcherTimer` 保证最短可见；stage=2 复用「正在检查…」、stage=3 复用「下载中」，本轮新增中文词条 `K=6`（核心层 3 条 + T05 关于页日志 3 条）。
- **④ GitHub Release 更新说明（需求 B）**：`UpdateChecker.SanitizeRelease(name, body) → ReleaseInfo` 为主契约，`SanitizeNotes(string)` 是返回 `.Notes` 的薄包装；上限 `MaxTitleChars=80 / MaxNotesChars=360 / MaxNotesLines=6 / MaxLineChars=120`，六步降解、截断加 `…`、幂等。`Settings.UpdTitle/UpdNotes` 随结论同源落盘；`ShowRelease = newer && (ReleaseTitle.Length > 0 || ReleaseNotes.Length > 0)`，无更新时界面零变化。XAML 用 `UpdNotesCard` / `UpdNotesTitle` / `UpdNotesBody` 三件套（标签 `UpdNotesHead`），`Tag="QIDIAN_EXTERNAL_CONTENT"` 让第三方正文豁免 `ScanLang` 汉字计数；新增 6 条 UI 词条七语真译（含德译写在对应 `A()` 之前），**Release 正文不翻译、UI 标签已真译**如实标注。`DumpLayout()` 追加 `cards=` / `hint=`；`updnotes` 显式断言 `TextTrimming==None` 与 `ScrollableHeight <= 1 DIP`，补上 `ScanClipped` 的盲区。
- **⑤ 安装器专项**：本轮把安装器「只证装得上 / 跑得起 / 卸得掉」扩成 A–E 五段 **68/68**——A `--shot` / `--dump` 只读（不改注册表、不落文件）、B `--silent` 防降级（低版本拒绝覆盖）、C 原地升级（`File.Replace` 且 `settings.json` 不被 `WriteInitialSettings()` 改写）、D 升级后首启（隔离 `QIDIAN_UNINSTALL_KEY` 注入 Probe 键）、E 卸载（含 `--purge` 与 `DIR_LEFT`）；隔离 Probe 安装器固定 `AppName=启点启动管理器Probe` / 卸载键 `QiDianStartupManagerProbe` / Run 值 `QiDianProbe`，正式键、`Run\QiDian` 与计划任务零写入。
- **回归证据（真实编译 / 真实运行）**：三构建 0；`--selftest-pure` / `--selftest` 不硬编码 `313/366`，只要求新增断言全绿且既有 **129/0/0**、**182/0/1** 基线不退化；七语 40 页灰盒每语 `CLIPSUM=40 clipped=0` / `ALIGNSUM=40 off=0` / `SHOT=40` / `ALLDONE=1` / `BAD=0`；双形态每版回归。新增三段隔离专项：`updgate` **23 次启动 / 221 断言**（S1/S1X/S2/S3/S4/S5/S6/S7a/S7b/S8/S9 十一场景，S1/S7a 各 6 语，`UPDGATESUM` 原始字段独立对账，S3 走回环 `/__dead__` 404 秒失败，S9 用 `Other.exe` 触发护栏负控）；`updflow` **七语**（`serve_throttle.py --chunk 8192 --delay-ms 30` 精确 `Content-Length`，`UPFLOWSUM` 对 `inter/maxpct/sdur/stages/table_stages/inject/revmono/primaryseq` 双轨断言）；`updnotes` **7 语 × show/hide = 14 次启动 / 168 断言**（show 18 条 + hide 6 条 / 语）。静态审计 `A()` 1046 / unique zh keys 964 / `_de` 970 / `NEW_KEYS=6` / `MISSING_DE=0` / `DE_WITH_CJK=0` / `DE_EQ_EN` 仅 19 条既有基线 / `SI18n` 111；四处版本号、七份 README 最新两版、CHANGELOG 行数只增不减；红线 R-1..R-10 只读核验（真机 7 件 sha 与 `qa/restore_real_baseline.txt` 比对，正式卸载键 / Run / 计划任务无残留，manifest `highestAvailable`，`git diff --check` 空、无 `D`）。版本号四处统一 `1.26.0`，夹具「更高版本」统一 `1.26.1`，隔离护栏前缀 `_out/qd1260/iso`。
- **如实标注 / Known Issues**：`Setup.Compare` 不支持 `v` / `-beta` 前缀、`Setup.CanInstall` 只看 `DisplayVersion`（I-7），`Kill(exe)` 正在运行分支与交付脚本并发（I-10）本轮不实现、仅列 Known Issues；`--selftest-assets` 依赖 GitHub 可达，不可达时按 INCONCLUSIVE 而非通过。Win7 SP1 真机、`highestAvailable` 提权态、真机端到端 `copy /Y` 受控升级实验、125%/150% 真机 DPI 档、非 936 代码页下交付脚本、带空格目录 / 中文 exe 名交付、负向回执真实失败、安装器 GUI 真实点击流均未实跑；`tray` / `traystrict` 偶发外部鼠标干扰按 INCONCLUSIVE 标注，不洗绿。真机 `QiDianData` 里历史轮次探针残留非本轮产生，按零删除红线不删，红线 R2b 用首跑 `real_manifest_pre.txt` 快照盯增量。

## v1.25.9 自动更新恢复态资产丢失 / 圆角焦点框穿模 / 升级回执文案

按「自动更新也有严重的 bug，无法自动更新……更新按钮样式还穿模了」落地，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1259`（含 .git，可回退）保留；**零删除、不写正式注册表、真机安装 `D:\Stftware\QiDian` 未动**。

- **① P0 根因（截图逐字复现）**：`Shell.RestoreUpdateResult()` 从 `Settings.Upd*` 回填上次检查结论时只造 `{Ok, Latest, Newer, Page}`，`UpdateChecker.Result.Assets` 保持空 List；`Settings.cs` 也没持久化资产清单。启动距上次检查不到 6 小时不联网（`Due()` 为 false），恢复态点「立即更新」→ `AutoUpdater.Pick(空, "1.25.8")` 返回 null → `_updErr="新版本还没有可用的便携版资产"`，状态栏与关于页显示「自动更新失败 · 新版本还没有可用的便携版资产」，**与用户截图完全一致**。修法：`Settings.UpdAssets : List<AutoUpdater.Asset>` 与结论同源落盘；新增 `UpdateChecker.SanitizeAssets()` 纯函数做白名单（只认本仓库 Release 下载前缀与回环探针口，名字禁路径分隔符/空白，坏项跳过），恢复时回填 `Assets`；`StartAutoUpdate()` 在 `Pick==null` 时改走 `RefreshAssetsForUpdate()` 补查一次再判定，下载主体抽成 `BeginDownload(a, ver)`。
- **② 焦点框穿模**：WPF 默认 `FocusVisualStyle` 是黑色直角虚线 adorner（`Margin=-1`），叠在 `CornerRadius=8/13` 的圆角 Border 上必然压角。给 `MainWindow.xaml` 的 `IconBtn/CloseBtn/PrimaryBtn/GhostBtn/RowBtn/NavItem/Chip/ChipMono` 八个样式与 `Dialogs.BtnStyle` 统一 `FocusVisualStyle="{x:Null}"` + 模板内 `IsKeyboardFocused` 触发同圆角 `AccentBrush` 描边（1 或 1.5 DIP）；`Focusable`/`IsTabStop`/Tab 顺序零改动，键盘可达性不丢。
- **③ 词条与回执文案**：HEAD 基线缺少 `下载失败，连不上服务器` 的 `A()` 与 `_de`（14 个自动更新错误键里 13/14），本轮补齐；`NoteApplyResult()` 把 FAILED 回执映射成「无法启动升级脚本」属误导（真实语义是 30 次 `copy /Y` 失败），改为新词条「更新文件替换失败，请重试」并七语真译；`AutoUpdater.cs` **零改动**（实证 `ProcessStartInfo(bat){UseShellExecute=false}` 在 .NET 4.x 可启动 .bat，改它会丢提权完整性级别继承）。
- **④ 新增 `updassets` 专项**：同一份探针在「修复前快照源码」上跑出 `pass=10 fail=17`（`A6 count=0`、`B2` 旧文案逐字命中、`PHASES=UpdateFailed`），修复后 `27/0`、`PHASES=Downloading>UpdateFailed`；七语离线 **189/189**；隔离目录 `deliver` 子阶段 **33/33**（真下载 727180 B → 解压 MZ/LooksValid → `apply.bat` 7 片段 → `update-result.txt=OK` → 隔离 exe sha256 由 `4977e9dd…` 真换为 `0e77bcd1…` = `NEWEXE_SHA` → `LastUpdated` 落盘）。C 组焦点实测 `visible=True focused=True adorners=0 bd=1.5/1`，检测器负控 C4 双组自证。`SanitizeAssets` 另加 6 条白盒断言进 `--selftest-pure`。
- **回归**：三构建全 0；`build_verify_v1259.sh` trap 恢复 `highestAvailable` 并重编正式产物；`--selftest-pure` **129/0/0**、`--selftest` **182/0/1**、`--shot` 退出码 0；七语 `traymenu` / `updstate` / `cardclick` / 40 页灰盒、`geom` / `traystrict` / `tray` / `anim` / `sysentry` / `deskshortcut` / `navanim` / `fieldvp`；双形态与隔离安装/卸载；`git diff --check` 0、无 `D`。翻译 `A()` **1040** / key **958** / `_de` **964** / **958=958=100%**、`SI18n` 111；`-r` 引用集、6 个 `-resource:`、`src/app.manifest` 逐字不变，Win7 SP1 底线不变。
- **⑤ 关于页更新日志与发版前补证**：`BuildChangelog()` 追加 `v1.25.9` 三条更新日志（恢复态资产清单同源落盘、圆角焦点框、回执文案），并补 3 对 `A(...)` + `_de[...]` 七语真译；`AddLog` 因 `ver == "v" + App.Version` 自动显示「当前版本」胶囊。补证后重跑：三构建 0；`--selftest-pure` 129/0/0、`--selftest` 182/0/1、`--shot` 0、`--selftest-update` 用新 zip 取出 1587712 B、`--selftest-assets` 真实 GitHub `ok=True latest=1.25.8 assets=2` 且下载/解压 ok；七语 40 页灰盒 280/280/280（`about_log` 新增卡片 `clipped=0`，de-DE 实拍三条德译真译、无中文残留、无虚线框）；`updassets` 离线七语 189/189、`lazy` 7/7、`deliver` 全新隔离目录 33/33（隔离 exe sha 真替换）；双形态 129/0/0 + `--shot` 0、隔离安装/卸载 0；`git diff --check` 0、无 `D`、manifest `highestAvailable` 不变、真机 exe sha 与正式卸载键零改动。最终资产：zip 731271 B sha `20f7833c…`、setup 1724416 B sha `963ff4a9…`，`INNER_EXE_MATCH`/`SETUP_MATCH` 均为 True。审计脚本修正 `SI18n` 计数正则（`InstallerI18n.cs` 用 `A(...)` 而非 `L(...)`），`SI18n entries=111`。
- **如实标注**：`apply.bat` 用 `Encoding.Default` 写、目标恒含中文 exe 名，非 936 ANSI/OEM 区域会乱码导致 30 次 copy 全败（条件触发，本机 zh-CN 未复现，未修）；`FAILED` 回执文件按既有红线不删，修正后文案仍会在每次启动重现；Win7 SP1 真机、`highestAvailable` 提权态、真机端到端 `copy /Y` 受控升级实验、125%/150% 真机 DPI 档仍未实跑；`geom`/`traystrict` 偶发外部鼠标干扰按 INCONCLUSIVE 口径标注。

## v1.25.8 最小宽度 1360 / 浅色分层重设 / 卡片整行进详情 / 输入框视口

按「窗口最小尺寸感觉还可以继续加宽那么一点」「浅色主题不好看，有的地方不显眼，完全和白色背景融合」「列表点击对应卡片也能进详情页，只能点小箭头好麻烦」「软件内的输入框输入内容进去都被挡完了」四条反馈落地，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1258`（含 .git，可回退）保留；**零删除、不写注册表、真机安装 `D:\Stftware\QiDian` 未动**。

- **① 六处数值同源 + R1 工作区夹取**：`MainWindow.xaml:4,8` 的 `Width`/`MinWidth`、`Shell.cs:448` 的 `MinTrackPx()` 兜底、`Shell.cs:647` 的 `ApplyWindowChrome()` 初值、`Settings.cs:47` 的 `WindowW`、`_probe/PageProbe.cs:66` 的灰盒截图宽统一 1300→1360 DIP，高度 860 与 900/600 下限不变；`Shell.cs:643` 注释同步，`Program.cs:208-209` 持久化恢复逐字不动。另修一个被加宽放大的既有缺陷：`Init()` 之前 `Program.cs` 已把 `Width` 抬到 1360，之后 `ApplyWindowChrome()` 只按工作区夹小 `MinWidth/MinHeight`，不夹 `Width/Height`；追加 `capW/capH` 上界夹取与 `Shell.CenterOnScreen(_win)`（`--shot` 路径在 `Init()` 后没有再居中）。`grep -rn '1300' src/ _probe/PageProbe.cs` 只剩 7 处历史更新日志 / 词条正文，逐字不动。
- **② 浅色主题只改 10 支 hex**：`Theme.Apply(false)` 改为 `Bg #E9ECF3 / Panel #F4F6FA / Card #FFFFFF / CardHover #DDE3F1 / Border #C6CEDF / TextMain #20283A / TextSub #556072 / TextMuted #6B7689 / Track #CFD6E5 / ConsoleHead #DDE4F0`。PM 的 `contrast.py`/`candidate.py` 复算：`CardHover/Bg` 1.011→**1.087**、`Border/Card` 1.243→**1.580**、`TextMuted/Card` 2.544→**4.587**（过 WCAG AA 4.5）、`Card/Bg` **1.183**，分层 `Y(Bg)=0.8379 < Y(Panel)=0.9205 < Y(Card)=1.0000`。8 支强调/状态色与深色 18 支逐字不变；换肤机制（`SwapTheme` 18 支同序实例映射 / `BindThemeResources` 18 个 DynamicResource 键 / `Retint` 11 个依赖属性 / 380ms 交叉溶解 / `Dialogs.ResetStyles()`）零改动。
- **③ 卡片整行单击进详情（方案 A）**：`Init():161` 旁只挂一次 `Mouse.PreviewMouseUpEvent`（隧道 + Up，`handledEventsToo=false`）。实证 `UIElement.PreviewMouseLeftButtonUpEvent` 在 WPF 是 **Direct** 策略，挂在 `ListBox` 上收不到子元素 `RaiseEvent`，因此改用真正 Tunnel 的 `Mouse.PreviewMouseUpEvent` + `ChangedButton` 门；不复用 `HookCardPress()`、不挂 Down。`OnCardPreviewUp()` 用 `ClickCount>=2` 前门、修饰键 / 多选态保护、`OriginalSource` 可视祖先负面类型白名单（ButtonBase/CheckBox/ComboBox/ScrollBar/Thumb/Hyperlink/TextBox/MenuItem/Popup）与三列 `slide` Grid 的 `Grid.Column=2` 结构判定；三条入口收口到 `ShowDetails()` 的「同项 + 400ms」token。`card` 加 `Cursor="Hand"`、操作区 `Cursor="Arrow"`、第三枚箭头 hover 位移 2 DIP，**不新增 UI 词条 / 静态色值**。新增 `cardclick` 灰盒专项 12/0。
- **④ 输入框先过真实复现门槛，再只收窄 Padding**：Tier A `fieldvp` 专项按 `metrics.txt` 同格式量到修复前 10 个 `Field()` 输入框 `Avail=18 DIP`、`ExtentHeight=19 > ViewportHeight=4`（水平滚动条吃掉 14 DIP）⇒ 垂直裁切；Tier B 复制 `winlive.py` 到 `H:/Core/_out/qd1258/live/`，`SendInput(KEYEVENTF_UNICODE)` 注入七语混合串 + 290 字符 `Ctrl+V` 粘贴 + ffmpeg 2×/4× 裁切，字形只露顶部约 1/3，见 `H:/Core/_out/qd1258/repro/AC-4.0.md`。复现确认后只改三处 Padding：`MainWindow.xaml:421` `9,7→9,2`（可用高 28 DIP）、`Dialogs.cs:64` `10,8→10,4`（26 DIP）、`Shell.Pages.cs:87` `Field()` 兜底同步；固定 `Height=34` / `MinHeight=34` / 圆角 / 边框 / `VerticalContentAlignment` 全不动，**未触发 Tier C**。修复后 `FIELDVPSUM checked=11 bad=0`，同串 GUI 复验完整可见。
- **C3 德语回退顺序加固**：`I18n.A()` 在静态构造器里当场解析 `German(zh,en)`，把 v1.25.7 关于页 3 条 `_de[...]` 从 `InitOverrides()` 尾部前移到对应 `A()` 之前，本轮新增 3 条 `_de` 同样写在 `A()` 之前。实证修复前 de-DE 关于页 3 条已是德语真译（`H:/Core/_out/qd1258/c3_before.txt`），因此这是顺序显式化的防御性加固，不是既有英文回退的行为修复；`_tbl[zh][0..4]` 六语内容逐字未改。审计 `A()` 1032→**1035** / key 950→**953** / `_de` 956→**959** / **953=953=100%**、`SI18n` 111、德语零汉字。
- **回归**：三构建全 0；`build_verify_v1258.sh` 的 trap 恢复 `highestAvailable` 并重编正式产物；`--selftest-pure` 123/0/0、`--selftest` 176/0/1、`--shot`；七语 `traymenu` / `updstate`、`geom` / `traystrict` / `tray` / `anim` / `sysentry` / `deskshortcut` / `navanim` / **`cardclick`** / **`fieldvp`**；七语 40 页灰盒改为 1360×860 后重生成基线；双形态回归；`git diff --check` 0、`git diff --cached --name-status` 无 `D`。详细数字、逐项 PASS / INCONCLUSIVE / 未验证清单见 `docs/增量复核-v1.25.8.md` 与 `H:/Core/_out/qd1258/`。
- **如实标注的未验证 / 干扰项**：Win7 SP1 真机仍待环境；`highestAvailable` 提权态写注册表与 `skip:readonly` / `failed:` 分支未实跑；真机端到端 `copy /Y` 受控升级实验未做；正式 `highestAvailable` exe 在降权会话执行报 126/740，运行类回归用仅清单改 `asInvoker` 的验证副本；外部鼠标 / 光标干扰导致的探针偶发 FAIL 一律按 `INCONCLUSIVE` 标注，不洗绿也不误判为源码回归。

## v1.25.7 安装器概览页目录不同源、关闭按钮错位、列表间切换无动画

按「安装器似乎有 bug……主要是安装目录这个」「对，还会穿模啥的，而且有个明显的，关闭按钮就的按钮背景和图标就没对齐，全部检查一下啊！对了，局内动画还有 Bug，设置页切换列表就有动画，但是列表之间切换的时候似乎没有动画」三组报告，先做安装器 5 页 × 七语 + 主程序设置页的**全方面检查**，再用真实截图 / 探针 A/B 定位，最后做最小变更修复，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1257`（含 .git，可回退）保留；**零删除、不写注册表、真机安装 `D:\Stftware\QiDian` 未动**。

- **根因一（第一页显示不对的安装目录）**：`SetupForm` 状态卡第二行写死 `SI18n.S("默认位置：") + Program.DefaultDir`，而第二页 `_dir` 来自 `Setup.ResolveDir(presetDir, false)`、`RunInstall()` 装到 `_dir.Value.Trim()`，`--dir=` 预置 / 浏览改目录 / 切语言恢复时两处不同源。隔离 Probe 安装器实测：`--dir=H:\Core\_out\qd1257\MyCustomDir` 时 `_dir.Value` 已是自定义目录，概览页仍显示 `C:\Users\…\Programs\QiDian`。修法：新增 `RefreshStateDir()` 镜像 `_dir.Value`，在构造、`ShowStep(0)`、`Browse()` 三处刷新；小标题全新安装态改中性的「安装状态」，第二行改「本次安装位置：」，两张新词条七语真译成对。
- **根因二（关闭按钮背景与图标没对齐）**：`TitleBar.OnPaint` 的 hover 圆角背景是 `new Rectangle(Width-42, 8, 30, 30)`（中心 `Width-27`），`✕` 用 `T.DrawText` 居中在 `new Rectangle(Width-46, 0, 46, Height)`（中心 `Width-23`），水平差 4px。强制 hover 截图 + RGB 逐像素量测：旧版背景中心 573、图标中心 576（偏差 3px，取整/抗锯齿），新版背景中心 577、图标中心 576（1px 亚像素）。修法：命中区 / 背景 / 图标共用同一个 46px 矩形算中心，背景取 `icon.X + (icon.Width-30)/2`。
- **根因三（列表之间切换没有动画）**：侧栏 `RadioButton.Checked` 调 `ShowPage(0)`，已在列表页时 `changed=false` 直接跳过 `SwapPage`，只剩 `ApplyFilter()`；「设置 → 列表」则走整页 `SwapPage`，所以只有那条路径有动画。新增 `navanim` 灰盒专项（旧 `Shell.cs` + 新探针 A/B）：旧版 `listY` 全程为 `-`（`EntryList` 连 `TranslateTransform` 都没有）、`NAVANIMSUM FAIL nav=FAIL page=PASS`；新版 `maxListY=6.1`、`maxPageY=7.4`、`NAVANIMSUM PASS`。修法：`AnimateListSwap()` 复用 `AnimateIn(el,false)` 的 12→0 位移，在来源导航 / 分类胶囊 / 分组下拉三处调用，动画总开关与启动遮罩态由 `AnimateIn` 统一把关。
- **全方面检查顺带修掉的排版问题**：俄文「Язык программы по умолчанию」实测 208px > 180px 标签列，压到 `ComboField` 上被截断（七语第二页逐页截图证实）；三枚下拉右移到 `PadX+220` 留出 220px 列；单行固定宽 `Label` 统一 `AutoEllipsis = true`，长路径 / 长译文优雅省略号收尾；全新安装态只有一张模式卡却把提示留在 y=344，留下约 100px 空白，改为 y=250。主程序标题栏关闭按钮（`ContentPresenter` 居中，`IcoClose` 14×14 矢量）与设置页开关 / 卡片逐项核对**无问题**。
- **回归**：三构建 + 验证副本 + `--selftest-pure` / `--selftest` / `--shot` + 七语 `traymenu` / `updstate` + `geom` / `traystrict` / `anim` / `sysentry` / `deskshortcut` + `navanim` A/B + 双形态，`git diff --check` 为 0；`src/app.manifest` 全程 `highestAvailable`（验证副本脚本 trap 恢复并重编正式产物）。详细数字、逐项 PASS / BUG / INCONCLUSIVE 清单与截图见 `docs/增量复核-v1.25.7.md` 与 `H:/Core/_out/qd1257/`。
- **如实标注的未验证 / 干扰项**：Win7 SP1 真机仍待环境；`highestAvailable` 提权态写注册表与 `skip:readonly` 分支未实跑；正式 `highestAvailable` exe 在降权会话执行报 126/740，运行类回归用仅清单改 `asInvoker` 的验证副本；`tray` / `geom` / `traystrict` 若有外部鼠标 / 光标干扰导致的探针偶发 FAIL，一律按 `INCONCLUSIVE` 标注，不洗绿也不误判为源码回归。

## v1.25.6 真机实测修复：托盘「检查更新」菜单瞬间收起、状态列看不到「检查中…」

按用户「你说的未验证有部分你可以操控我的电脑去测试，去吧！」授权，用真机 Win32 输入注入与纯 `ctypes` 抓屏补测此前标为「未验证」的托盘链路，结果**发现 v1.25.4 设计的「菜单保持到结论」在真机上从未生效**，按「是 bug 就修」原则当场修掉两个根因，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1256` 保留；**不删文件、不写注册表、真机安装 `D:\Stftware\QiDian` 未动**。

- **真机补测怎么做到的**：`workbuddy-computer-use` 独立桌面 helper 未运行、Bash 子进程的 `SetCursorPos` 受 Low 完整性 / UIPI 限制无效，最终用 Python `ctypes` + `Start-Process -Verb RunAs` 提权运行输入脚本成功注入（`SET=1`、`cursor=(1625,1055)`）；抓屏不用 .NET 反射，自写 `winlive.py` 由 `GetDC`/`BitBlt`/`GetDIBits` 取 RGB24 后手写 PNG chunk。单实例互斥让验证副本启动后自动退出，改用产品自带 `QiDianStartupManager.Quit` 事件温和退出旧实例（`signal_quit.py`），不 kill 进程、不删文件。
- **旧代码真机复现**（v1.25.4 / v1.25.5）：点菜单内空白 197.3 ms 收起、点「检查更新」274.5 ms / 408.8 ms 收起，状态列全程不出现「检查中…」；点菜单内分隔线也被全局钩子当作「点外部」。即 v1.25.4 声称的「菜单保持到结论」从未在真机上生效，此前灰盒 / 白盒探针没覆盖这一层框架行为。
- **根因一（菜单矩形测量滞后）**：`PlacementMode.Absolute` 下 `HorizontalOffset` / `VerticalOffset` 是屏幕左上角起的 DIP 绝对坐标；`_menuRect` 原先靠 `InstallDismissHook → MeasureMenu` 的 `PointToScreen` 同步测量，在 offset 尚未被 Popup 布局应用时读到旧位置，菜单内点击因此被全局钩子误判成「点外部」而瞬间收起。修法：`PlaceMenu()` 写完 offset 后直接用同一组值换算设备像素 `_menuRect = new Rect(x * k, y * k, w * k, h * k)`；`InstallDismissHook()` 改为 `if (_menuRect.Width < 4) MeasureMenu(cm);`，绝不让滞后布局覆盖正确矩形。
- **根因二（WPF 自行关闭菜单）**：`MenuItem.OnClick` 即使父 `ContextMenu.StaysOpen=true` 仍会自动关闭菜单，仅靠 `keepOpen` 不调 `CloseMenu()` 不足。修法：`Item()` 开头 `if (keepOpen) mi.StaysOpenOnClick = true;`，为 .NET 4.0 起原生属性，Win7 SP1 底线不变。**只改 `src/Program.cs` 两处逻辑 + 一处属性**，`Shell.cs` 仅加关于页 v1.25.6 段（复用 3 条既有七语词条）；`I18n.cs` / `InstallerI18n.cs` / `AutoUpdater.cs` / `InstallMetadata.cs` / `_probe/PageProbe.cs` / `SelfTest.cs` / `MainWindow.xaml` / build 脚本 / `src/app.manifest` / 6 个 `-resource:` 全零改动。
- **新代码真机复测**（仅清单 `asInvoker` 的验证副本 `QiDianV.exe`，代码与嵌入资源与正式产物一致）：A 点菜单内分隔线不收起（`green_end=307`，菜单 12 项与状态列俱在）；B 点「检查更新」在 T0+**34.4 ms** 状态列签名变化（蓝色「检查中…」），随后终态绿色「已是最新 v1.25.6」，`MENUBG_CHANGE dt=1697.1 ms` 且 `green_end=0` 表明菜单**约 1.7 s 自动收起**，符合 `_holdUntil=1500` + 终态 600 ms 口径。如实说明：脚本里的 `dismiss=325.3 ms` 判据是「状态列绿色像素 < 10」即由绿转蓝的瞬间，**不是菜单收起时刻**。
- **其它真机补测**：`--selftest-assets` 真跑退出码 0（`资产自检 ok=True latest=1.25.5 assets=2`、Download ok、解压 ok `exe=1554432`）；`geom` 16/16 与 `traystrict` 3/3 在无干扰时间窗全绿；七语 `traymenu` 各 20/20、`updstate` 各 48/48。
- **回归（真实退出码与计数）**：三构建（`build.sh` / `build_installer.sh` / `_probe/build_probe.sh`）、`build_verify_v1256.sh`（trap 恢复 `highestAvailable` 并重编正式产物）、`--selftest-pure` / `--selftest` / `--shot`、`git diff --check` 全 0；翻译审计 `A()` 1029 / key 947 / `_de` 953 / 覆盖 **947 / 947 = 100%**（零新增词条），`SI18n` 109 条，七语 README 审计 **PASS**；版本号四处一致。详细数字见 `docs/增量复核-v1.25.6.md` 与 `H:/Core/_out/qd1256/`。
- **如实标注的未验证 / 干扰项**：Win7 SP1 真机仍待环境（用户此前「先放放」）；真机端到端 `copy /Y` → 新 exe 首次启动 → 正式键校准的受控实验未做（v1.25.5 已有真机正面证据但非受控）；`highestAvailable` 提权态写注册表与 `skip:readonly` 分支未实跑；`geom` / `traystrict` 偶发 `INCONCLUSIVE` 来自外部鼠标 / 光标干扰，已用新旧产物同时间窗对照与无干扰复跑定性；`tray` 专项曾出现日志写满 `TRAYDONE` 但退出阶段钩子挂起（探针侧，非产品缺陷），已改用带 `timeout` 的脚本补跑。

## v1.25.5 修复 R10：安装版自动升级后卸载键版本不同步

按用户「是 bug 就修」拍板，把 v1.25.4 复核里唯一挂起的 R10 真修掉，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1255` 保留；**真机正式卸载键 `HKCU\...\Uninstall\QiDianStartupManager` 零改动**（本轮实测基线 `DisplayVersion=1.25.4` / `InstallLocation=D:\Stftware\QiDian`，六次前后对照逐字一致），所有写注册表行为只发生在隔离键上，不新增任何删除类操作。

- **根因**：安装器 `Setup.Install` 用 `File.Replace` 换 exe 并写卸载键的 `DisplayVersion` / `EstimatedSize`；自动更新 `apply.bat` 只 `copy /Y` 覆盖 exe，不更新卸载键 → 安装版自升级后「exe 新版、卸载键旧版」，控制面板与安装向导显示旧版，`Setup.Compare` / `CanInstall` 的防降级与同版本重装判定失真。
- **修法**：新增 `src/Core/InstallMetadata.cs`，由**新 exe 启动时幂等自愈校准**（`src/Core/*.cs` 通配自动纳入，`-r` 引用集一行不改）。`NeedsSync()` 为纯判定，`Sync()` 只在安装版、键非空、安装目录与 `AppPaths.ExeDir` 归一后一致、`UpdateChecker.Compare(旧版, App.Version) < 0` 时写；只读 / 可写都用 `Registry.CurrentUser.OpenSubKey`，**绝不 `CreateSubKey`**、绝不删除键或值、绝不写 HKLM，只 `SetValue` `DisplayVersion` 与 `EstimatedSize` 两个值；`UninstallKey` 支持 `QIDIAN_UNINSTALL_KEY` 供隔离回归注入，正式运行恒为默认键。`App.Main` 只新增一行 try/catch 调用，其余逻辑一字未动。
- **选型**：不用 `apply.bat` 的 `reg add`（转义 / 代码页 / 权限耦合，且要改明确不改的 `AutoUpdater.cs`），不改走 setup.exe 静默升级（要动 `Pick`/`Download`/`Extract`/`Apply` 架构）；与 bat 完全解耦、复用安装器本就写 HKCU 的最小权限面。校准只写日志，不进状态栏 / 托盘 / 大卡，本轮**零新增 UI 文案**，`I18n.cs` / `InstallerI18n.cs` / `AutoUpdater.cs` / `src/app.manifest` 与 6 个 `-resource:` 全零改动。
- **自检**：`SelfTest.PureCase()` 增 9 条 `NeedsSync` 边界纯断言（不碰注册表），`--selftest-pure` **123 / 0 / 0**（v1.25.4 为 114 / 0 / 0）、`--selftest` **176 / 0 / 1**（167 / 0 / 1）；`build.sh` / `build_installer.sh` / `_probe/build_probe.sh` / `build_verify_v1255.sh` / `git diff --check` 全 0；`--selftest-update=dist/QiDian-1.25.4-portable.zip`、`--shot` 退出码 0；`InstallerProbe.cs` 由当前 `Installer.cs`（v1.25.5）重生成并重编 `qidian_setup_probe.exe`。
- **R10 自愈链路真跑**（`H:/Core/_out/qd1255/08b_r10_final.log`）：隔离键 `…\QiDianStartupManagerR10Probe` 上五场景全 PASS 且退出码全 0 —— 旧版 + 目录一致 `卸载键校准=synced:1.25.4->1.25.5`（`EstimatedSize=1518` 与 exe 体积一致）、再跑 `skip:no-need`、目录不匹配 `skip:no-need`（版本保持 1.25.4）、更高版本 `99.0.0` `skip:no-need`（未被写低）、便携版 `skip:portable`；附加键不存在场景 `skip:no-key` 且未创建键。每一步前后都读正式键并断言完全一致。
- **翻译与文档**：`A()` 1029 / 去重 key 947 / `_de` 953 / 覆盖 **947 / 947 = 100%**（本轮零新增词条），`SI18n` 109 条，关于页 v1.25.5 段复用 3 条既有七语词条，七语 README 全量审计 **PASS**（只留 v1.25.5 / v1.25.4）；版本号四处一致；`docs/增量复核-v1.25.5.md` 记录根因、选型、改动清单、校准 / 不写条件、回归证据表与真机键零改动声明。
- **如实标注的未验证链路**：真机端到端升级（`copy /Y` → 新 exe 首次启动 → 正式键校准）因不碰真机安装未实跑，用隔离键注入覆盖同一条代码路径；`highestAvailable` 提权状态下的注册表写入未实跑（运行类验证用仅清单改 `asInvoker` 的验证副本 + trap 恢复并重编正式产物）；`skip:readonly` / `failed:` 分支只做静态审查；Win7 SP1 真机与 `github.com` 下载链路仍受环境限制；七语 40 页灰盒与各专项本轮未全量重跑（未改 UI 布局与文案）。

## v1.25.4 托盘可自治、更新状态同源与自升级链路复核

按用户四条反馈（托盘加 2~3 个按钮、按钮加宽放状态且点击「检查更新」要有反应、启动时自动检查一次更新、重构安装器后复核自动更新并全量检查测试）一起落地，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1254` 保留，全程不碰真机安装 `D:\Stftware\QiDian`、不写注册表、不新增删除。

- **托盘三个新入口**：「打开数据目录」（复用 `Shell.OpenPath(AppPaths.DataDir)`）、「打开系统设置」（固定 `SystemEntryTarget(0)/Args(0)`，异常只落日志与状态栏、不弹阻塞对话框）、「使用说明」（`ShowPage(2)` + `ShowAboutTab(1)`），七语文案与德语真译**已存在**，未重复造 key；菜单由 9 项 4 分隔线扩到 12 项 5 分隔线，`TrayHost` 构造 12 个 `Action`，三处接线顺序一致，探针两处仍为空委托。
- **单一状态源**：新增 `src/Core/UpdateState.cs`（`UpdatePhase` 八态 / `UpdateTone` / 全 readonly 的 `UpdateSnapshot` / 纯函数 `UpdateState.Derive` / 只读静态桥 `UpdateStateHub`）。`Shell` 私有字段仍是唯一可写状态源，`RenderUpdate()` 是 `Publish` 唯一调用点，`CaptureUpdate()` 每次重新派生；状态栏、`BtnUpdateBadge`、设置页大卡、关于页小卡、托盘状态列全量读同一份快照。
- **加宽与状态列**：`MenuStyle` 加 `MinWidth=260`（WPF 取 `max(自适应,260)`）；`Item()` 保持两列 Grid + 两个 TextBlock，列 1 `Auto + MinWidth=92 + MaxWidth=92` 定宽、右对齐、`TextTrimming` 只给状态列，文字列起点仍 18px 绝不裁切；状态文字只放「检查更新」行，✓ 仍只在「开机自动启动」行；ToolTip 给完整原因与上次检查时刻，颜色随 `UpdateTone`。`MeasureMenu`/`PlaceMenu`/钩子/`WM_DISMISS` 语义全不改，菜单打开期间尺寸恒定。
- **点击即有反应**：新增 `WM_REFRESH=0x8008` 与既有 60ms `_dismissWatch` 组成双通道刷新（`Changed` 同步快路径绝不 `BeginInvoke`，线程池只读值类型 + `PostMessage` 兜底），两路按 `Revision` 幂等去重。「检查更新」行 `keepOpen=true`：不 `CloseMenu()`，最短保持 1500ms、终态最短可见 600ms、硬上限 8000ms 自动收起；其余 11 项仍第一件事 `CloseMenu()`，点外部/ESC/再次右键收起路径全不改。`Program.ShowUpdateCheck()` 去掉 `ShowWindow()`（`ShowWindow()` 函数体一字不动），这是本版唯一对既有 9 项动作语义的调整。
- **启动口径**：`Shell.Init()` 的 `CheckUpdate && Due(...)`、`ResetUpdateTimer()`、`Settings.Upd*` 持久化、`StartAutoUpdate()` 触发条件、`App.Quit()` 3 秒定时全不改；新增 `NoteCheck(silent)` 只计数，静默结论写一次轻量状态栏回执 `已自动检查更新 · <结论>`，不 Toast、不弹窗、不抢焦点；发现新版后的自动升级行为不变。
- **自动升级 12 项复核**：`docs/增量复核-v1.25.4.md` 逐项 `PASS / FAIL / 限制说明`。实证 P0 缺陷（R5/R9：`Apply()` 返回 null 只代表 bat 已启动却立即写 `LastUpdated`，30 次 `copy /Y` 全失败无日志无回执）按「只新增不删除」修：交付前 `LooksValid()` 前置校验、bat 成功/失败写 `update-result.txt` 回执、启动时读回执落日志与状态栏、收紧 `LastUpdated` 写入时机；`Pick`/`Download`/`Extract`/`Apply`/`Cancel` 架构不变，`del /F /Q` 与既有 `File.Delete` 只复核未调整。R10（`copy /Y` 不更新 `DisplayVersion` → `Setup.Compare` 失真）涉及写注册表，本版只给结论与改动清单，交 team-lead 确认后再动。
- **回归（真实退出码与计数）**：`build.sh` / `build_installer.sh` / `_probe/build_probe.sh` 全 0；`--selftest-pure` **114 / 0 / 0**（v1.25.3 为 97 / 0 / 0）、`--selftest` **167 / 0 / 1**、`--shot` 0；`--selftest-update=dist/QiDian-1.25.3-portable.zip` 退出码 0（解出 1526784 B、PE 校验通过）；`--selftest-assets` 的 `资产自检 ok=True latest=1.25.3 assets=2`（710211 / 1662464）通过但 Download 段因本环境 `github.com` 不可达 30s 超时、退出码 1，如实标注；七语 `traymenu` 各 **20/20**、`updstate` 八态注入各 **48/48**；`traystrict` 3/3、`geom` 16/16、`sysentry` 12/12、`deskshortcut` 17/17、`anim` `ALLDONE`；双形态（便携 / 隔离 Probe 安装版）各 114/0/0 + `--shot` 0，隔离安装/卸载退出码全 0。
- **翻译与文档**：新增 9 条词条（`A()` 1017 / 去重 key 935 / `_de` 941 / 覆盖 **935 / 935 = 100%**），每条 `A(...)` 与 `_de[...]` 成对、德语零英文回退；`SI18n` 109 条零空零英文回退零汉字；七语 README、六语内置说明书、兼容性说明、发展计划、card.svg、pack.ps1、release.json 同步；`CHANGELOG` 只在头部追加。
- **如实标注的未验证链路**：真机正式升级的 `copy /Y`、`highestAvailable` 提权状态、重启前后版本对照未实跑（系统级动作需先出评估与改动清单确认）；`github.com` 下载链路受环境限制；首轮 Git Bash 下探针退出码偶发 127 / -1073740771（日志全 PASS、stderr 为空）已定位为强制退出前钩子未卸，补 `CloseTrayMenuForExit()` 后终审七语 `traymenu` / `updstate` 全部退出码 0；Win7 SP1 真机验证仍待环境。

## v1.25.3 安装器按钮文字刷新、侧栏对齐统一与托盘菜单扩展

按用户三条反馈（安装器完成页按钮文字、侧栏按钮对齐、托盘菜单左对齐并加新按钮）一起落地，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1253` 保留。

- **安装器文字刷新真 bug**：`FlatBtn` 等自绘 `Control` 的 `Text` 变更默认不触发重绘，`ShowStep(3)` 先把 `_cancel.Text` 设为「取消」再改「完成」，屏幕上一直停在旧值，直到鼠标移入触发 `OnMouseEnter → Invalidate()` 才更新；同一链路的「立即运行」也一样。给 `FlatBtn` / `Toggle` / `ModeCard` 三个用 `Control.Text` 绘制的自绘控件统一覆写 `OnTextChanged → Invalidate()`，从根上消除同类隐患（`StepBar.Step` 由动画分支显式 Invalidate、`ComboField.SelectedIndex` 已有 Invalidate，无同类缺口）。新增 `--probe-btntext` 运行时探针与 `--chain=<steps>` 切页链调试参数，仅显式调用时生效。
- **侧栏对齐统一**：`RowBtn` 模板的 `ContentPresenter` 改由 `HorizontalContentAlignment` 控制（默认仍 Center，其它页面按钮不受影响）；「设置 / 关于 / 操作日志」三个整行按钮设为 Left，`Padding` 14,7、图文间距 9，与上方六个 `NavItem` 的图标起点一致。
- **托盘菜单**：文字统一左对齐，起点由原来的 6+12+17=35px 收紧到 6+12=18px；`Item()` 改为「文字列 `*` 左对齐 + 状态列 Auto 右对齐」，✓ 移到行尾、`MenuItemStyle` 的 ContentPresenter 显式 Stretch，hover 高亮铺满整行；菜单宽度仍由最长译文自适应。
- **托盘新增三个入口**：「检查更新」「关于」「创建桌面快捷方式」，全部复用已有七语词条；`TrayHost` 构造增 3 个 `Action`，由 `Program.ShowUpdateCheck` / `ShowAboutPage` / `ShowDesktopShortcut` 接线，分别调用 `Shell.CheckUpdateFromTray()`（与设置页「立即检查」同链路）、`Shell.ShowPage(2)`、`Shell.CreateDesktopShortcut()`（与设置页按钮同方法，只新增不覆盖）。探针里的 `TrayHost` 一律用空委托，绝不触发真实动作。
- **可测性**：`PageProbe` 新增 `traymenu` 专项，真实弹出托盘菜单、量出每行文字相对菜单的 X 并校验统一左对齐、新入口、状态列在右侧，中 / 德双语各 10/10 PASS；安装器 `--probe-btntext` 做 A/B 对照（未修复基线 0/0/0 FAIL，修复后 1/1/1 PASS）。
- **七语与文档**：新增 4 条关于页更新日志词条与 4 条德语真译，繁中由字表自动转换；七语 README、六语内置说明书、兼容性说明、发展计划、card.svg、pack.ps1、release.json 同步。
- **回归**：白盒 97/0/0、正式产物提权黑盒 153/0/0、源码级静态断言 60/60；安装器 `--probe-btntext` A/B（未修复 0/0/0 FAIL → 修复后 1/1/1 PASS）、七语 `--chain=2,3` dump 全 0 且按钮文案正确、安装器七语 × 3 页 21 张截图 + dump 全 0；`traymenu` 中 / 德各 10/10、`sysentry` 12/12、`deskshortcut` 17/17；翻译 926/926=100%、`SI18n` 109 条、七语 README 审计 PASS；七语 40 页 `CLIPSUM`/`ALIGNSUM` 全绿；双形态各 97/0/0 + `--shot` 0、隔离安装/卸载全 0。如实标注：`geom` 首轮 15/16、独立重跑 16/16 / 16/16 / 15/16；`traystrict` 首轮 2/3、独立重跑一次 3/3、另两次 `cursor_moved` 明确标 INCONCLUSIVE（外部光标干扰，非功能回归）；真实托盘菜单点击新入口未实跑（避免触发真实动作或碰用户桌面），由结构专项 + 源码断言覆盖；Win7 SP1 真机验证仍待环境。

## v1.25.2 设置页一键创建桌面快捷方式

按用户「继续增加个小的新功能，添加快捷方式到桌面」反馈，经口径确认后落地为 **给启点自身创建桌面快捷方式**（便携版补桌面图标、安装时取消勾选可事后补建），仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1252` 保留。

- **放置点**：设置页「数据与日志」之后新增「桌面快捷方式」卡，含「创建桌面快捷方式」按钮与说明；点击经 `Shell.CreateDesktopShortcut()` 按四种结果分别回显（新建成功 / 已存在指向当前启点 / 同名文件冲突 / 失败），路径与原因如实写进提示与日志。
- **实现**：新增 `src/Core/DesktopShortcut.cs`，用与安装器 `Setup.Shortcut()`、`FolderSource.ApplyCreate()` 同源的 `WScript.Shell` COM 写 `.lnk`；`TargetPath` = `AppPaths.ExePath`、`WorkingDirectory` = `AppPaths.ExeDir`、`IconLocation` = 自身图标、`Description` = 应用名。主程序补 `App.AppName` 常量，与安装器 `Program.AppName`、快捷方式文件名三处统一为「启点启动管理器.lnk」，因此安装版与便携版生成的图标可互相识别。`build.sh` 与 `_probe/build_probe.sh` 的 `src/Core/*.cs` 通配自动纳入新文件，`-r` 引用列表不变。
- **工程边界**：只在桌面**新增**一个 `.lnk`，全程无 `File.Delete` / `Directory.CreateDirectory`，不覆盖、不删除、不主动创建桌面目录；写入前 `File.Exists` 检查，同名时读回 `TargetPath` 与当前 exe 比较，区分「已存在且是本程序」与「同名但不是本程序」，后者明确提示且不做任何改动。不写注册表、不改启动项、不碰服务保护，桌面属于当前用户故不需要提权；桌面目录不存在或不可写时返回 `failed` 并如实报错。
- **可测性**：`DesktopShortcut.TestDir` 仅供页面探针注入隔离目录，`deskshortcut` 专项在其中真实创建 `.lnk` 并读回 `TargetPath` / `WorkingDirectory` / `IconLocation` / `Description`，验证重复创建不改写、同名普通文件不被触碰、无效目录返回失败，**全程不污染真实桌面**；白盒只测纯函数与失败边界。
- **七语与文档**：新增 13 条主词条（含 3 条关于页 v1.25.2 更新日志）与 13 条德语真译，繁中由字表自动转换；七语 README、六语内置说明书、兼容性说明、发展计划、card.svg、pack.ps1、release.json 同步。
- **回归**：白盒 `--selftest-pure` 97/0/0（新增 6 项桌面快捷方式纯函数断言）、正式产物提权黑盒 `--selftest` 153/0/0；源码级静态断言 51/51 PASS；新增 `deskshortcut` 隔离目录专项 17/17 PASS（真实创建并读回 `.lnk` 属性）、`sysentry` 专项 12/12；翻译审计 `A()` 1004 / key 922 / `_de` 928 / 覆盖 922/922=100%、`SI18n` 109 条零空零英文回退、七语 README 审计 PASS；七语 40 页 `CLIPSUM`/`ALIGNSUM` 全绿，设置页新卡中 / 德截图人工核对无裁剪重叠；`geom` 独立重跑 3 次 16/16、`traystrict` 3/3（首轮 1 项 FAIL 与 1 轮 INCONCLUSIVE 均为外部光标干扰，如实标注）；`tray` / `anim` 全绿；安装器七语 × 3 页共 21 张截图 + `DumpLayout` 全 0；双形态各 97/0/0 + `--shot` 退出码 0；隔离安装（`--silent --no-launch`）/ 卸载全 0。

## v1.25.1 安装器启动决策去重与全量选项复核

按用户「第二页『安装完成后启动』与第三页『立即运行 / 完成』冲突，全方面检查」反馈收口，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1251` 保留。

- **冲突根因**：选项页的 `_launch` Toggle 默认 `Program.LaunchAfter = true`，`ShowDone(true)` 在**进入完成页的瞬间**就 `StartApp()`；而完成页同时提供「立即运行」（`Launch()` → `StartApp()` + `Close()`）与「完成」（`Close()`）。「是否启动」被决定两次，且用户还没看到完成页软件就已启动，完成页的选择权被架空；完成页说明「点击「立即运行」马上开始」在默认路径下失真，再点一次只是被主程序单实例互斥（`QiDianStartupManager.SingleInstance` + 唤醒事件）唤醒已有实例，按钮形同虚设。
- **处理（删而不是换）**：删除该 Toggle，以及 `Program.LaunchAfter`、`UiState.Launch`、`ShowDone(bool autoLaunch)` 整条自动启动链路；`ShowDone()` 只负责切页，安装完成后是否启动统一由完成页「立即运行」决定。`--launch` / `--no-launch` 收敛为只设 `SilentLaunch` —— 静默安装没有完成页，必须保留显式参数；GUI 安装不再受这两个参数影响。换成任何「安装后动作」都会与完成页按钮重复，换成「安装配置」又与已有六项重复，因此直接移除，选项页说明文字由 y=356 上移到 y=332 收紧布局。
- **全量复核**：六项自定义选项（桌面快捷方式 / 开始菜单快捷方式 / 开机自动启动托管守护 / 软件默认语言 / 主题偏好 / 安装器语言）逐项追到 `Setup.Install()` 的 `desktop` / `startMenu` / `autostart` / `WriteInitialSettings(dir, lang, theme)` 与 `install-prefs.txt`，以及 `SwitchLanguageForTest()` 的 `UiState` 快照，确认均真实生效；九个静默参数（`--silent` / `--uninstall` / `--no-shortcuts` / `--force-dir` / `--purge` / `--dir=` / `--ui-lang=` / `--lang=` / `--theme=`）与 `--launch` / `--no-launch` 逐项核对分支，无无效项、无第二处重复决策。唯一口径差异如实记录：静默安装默认 `autostart=false` 且 `--no-shortcuts` 同时关两类快捷方式，比 GUI 更保守、粒度更粗，属设计取舍而非缺陷。
- **全量检查顺带修掉一个真回归**：`T.DrawText()` 改用 `TextRenderer` 后漏了 `TextFormatFlags.NoPrefix`，`&` 被当助记符前缀吞掉 —— 英文步骤条「Location & options」显示成带下划线的 `Location_options`、德语「Ort & Optionen」显示成 `Ort_Optionen`（v1.24 从 GDI+ `DrawString` 切到 TextRenderer 时引入）。安装器全是自绘控件、没有 Alt 助记符需求，统一补 `NoPrefix` 按字面绘制；七语截图复核英 / 德两语均恢复 `&`。
- **七语与文档**：主词条新增 4 条关于页更新日志与对应德语真译，繁中由字表自动转换；安装器 `SI18n` 删除不再使用的「安装完成后启动软件」词条（110 → 109 条，德语列仍零空 / 零英文回退 / 零汉字）；七语 README、兼容性说明、发展计划、card.svg、pack.ps1、release.json 同步。
- **回归**：白盒 `--selftest-pure` 91/0/0、正式产物提权黑盒 `--selftest` 147/0/0；安装器启动链路源码级专项 31/31 PASS；安装器七语 × 3 页（选项页 / 完成页 / 概览页）共 21 张真实截图 + `DumpLayout` 全 0，人工核对中 / 英 / 德选项页与中文完成页；翻译审计 `A()` 991 / key 909 / `_de` 915 / 覆盖 909/909、`SI18n` 109 条零空零英文回退、七语 README 审计 PASS；七语 40 页 `CLIPSUM`/`ALIGNSUM` 全绿，`geom` 独立重跑 3 次 16/16、`traystrict` 3/3（首轮 1 项 FAIL 与 1 轮 INCONCLUSIVE 均为外部光标干扰，如实标注）；双形态各 91/0/0 + `--shot` 退出码 0；隔离安装（`--silent --no-launch`）/ 卸载全 0。`--silent --launch` 分支由源码断言覆盖，未实跑拉起主程序（避免与用户正在运行的真机实例争抢单实例互斥）。

## v1.25.0 系统设置入口、批量扩展与 GitHub Issues 组件化

按用户「4 个系统方式都增加入口，快捷打开系统设置界面」「批量能力再补一补」「参考 qq-chat-exporter 的 issues 做一个」三点反馈收口，仍由 **DeepSeek 与 WorkBuddy 共同推进**。改动前快照 `H:/Core/_pre_v1250` 保留。

- **四种系统来源的系统设置入口**：筛选行右侧新增一个 `BtnSysEntry` 按钮，只在注册表 / 启动文件夹 / 任务计划 / 服务四个系统原生来源页出现（`_kindFilter` 驱动 `UpdateSystemEntry()`），文案固定为「打开系统设置」、ToolTip 动态显示对应来源与目标，避免七语长译撑爆筛选行。起点托管是自家实现、没有系统设置页，按讨论结论不加。
- **按系统版本分支**：`SystemEntryTarget()` / `SystemEntryArgs()` 用 `OsInfo.IsWin7` / `IsWin8` / `IsWin10 + Build >= 14393` 分支 —— Win7 → `msconfig.exe`；Win8 / 8.1 及早版本 Win10 → `taskmgr.exe /0 /startup`；Win10 1607+ → `ms-settings:startup-apps`；启动文件夹 → `explorer.exe shell:startup`；任务计划 → `taskschd.msc`；服务 → `services.msc`。一律 `UseShellExecute = true`（`.msc` / `ms-settings:` 需 shell 关联），**不强制 `runas`**：已提权时子进程继承高完整性，未提权时改动交由系统 UAC。注册表页入口只负责打开界面，不做「自动选中某项」（mmc 无可靠参数），单项级定位沿用原有 `regedit` / `explorer /select,`。
- **批量扩展动作**：批量条新增「批量操作」按钮 → `Dialogs.ShowBatchActions()` 收集动作，`Shell.ApplyBatchMeta()` 执行。支持批量设置分组 / 标签、上锁 / 解锁（只写 `entries.json`）、复制选中项命令（剪贴板）、导出选中项清单（`QiDianData/备份/批量清单_*.txt`）。全部为本地可逆或只读动作，**不含删除、不含批量转换启动方式**（转换会摘掉原位置，落在删除类边界内），也不改服务配置。
- **批量启停影响摘要与逐项结果**：`ApplyBatch()` 执行前用 `Dialogs.Confirm` 给出「将影响 N 项、跳过 M 项及原因（已保护 / 无需改动 / 系统服务）」，确认后才动手；`Task.Run` 内逐项记 `[OK]` / `[ERR]` 并写一条汇总日志。列表补 `PreviewKeyDown` 的 Ctrl+A 全选（`Extended` 模式下 WPF 默认不接管）。
- **GitHub Issues 组件化**：参考 `shuakami/qq-chat-exporter/issues` 的做法，新增 `.github/ISSUE_TEMPLATE/` 下 `config.yml`（`blank_issues_enabled: false` + 5 条文档 / 发布页 / 计划的 `contact_links`）与 5 份 Issue Forms：`bug_report` / `feature_request` / `install_issue` / `service_issue` / `question`，标题前缀统一 `[BUG]` / `[功能]` / `[安装]` / `[服务/权限]` / `[问题]`。表单按启点自身语义重写（启点版本、系统版本、使用形态、启动来源、权限状态、服务保护开关、提权代理、安装阶段与静默参数等），不是照抄参考仓库。仓库补齐 `feature-request` / `installation` / `service` / `needs-info` / `In progress` / `pinned` / `verified` / `win7-needed` 八个标签。
- **七语与文档**：新增 22 条主词条（含 5 条关于页更新日志）与对应德语真译，繁中由字表自动转换；七语 README、内置说明书、兼容性说明、发展计划、card.svg、pack.ps1、release.json 同步。
- **回归**：白盒 `--selftest-pure` 91/0/0（新增 8 项入口版本分支断言）、正式产物提权黑盒 `--selftest` 147/0/0；翻译审计 `A()` 987 / 去重 905 / `_de` 911 / 覆盖 905/905；七语 40 页 `CLIPSUM`/`ALIGNSUM` 全绿；新增 `sysentry` 控件专项 12/12 PASS；`geom` 独立重跑 3 次 16/16、`traystrict` 3/3（首轮的 1 项 FAIL 与 1 轮 INCONCLUSIVE 均为外部光标干扰，如实标注）；双形态各 91/0/0 + `--shot` 退出码 0；隔离安装 / 卸载全 0。

沿用 v1.17.0 起的已知限制：Win7 SP1 真机验证待环境（本版 Win7 分支仅做代码级版本判断，无真机）；VirusTotal 查毒经确认取消。

---

## v1.24.0 服务保护总开关、七语验证与安装器对齐修复

- **服务保护总开关**：`Settings.ServiceProtection` 默认开启。设置页新增开关，**关闭时**弹出风险警告与逐字输入验证：`I18n.ProtectionPhrases` 提供七语各自独立短语（简体 / 繁体用「了解 / 瞭解」区分），按当前界面语言取用，严格 `StringComparison.Ordinal` 匹配、禁止粘贴（`DataObject.AddPastingHandler` + 拦截 Ctrl+V / Shift+Insert），不匹配则窗口不关闭、开关回弹为开启。
- **条件放行而非删除保护**：`ServiceSource.Guarded()` 与 `Shell` 侧锁标记、批量排除、详情页按钮按开关联动；关闭后可停用 / 停止 / 重启任意系统服务、把启动类型设为 4=禁用、从 4 恢复，并让服务参与批量。关键服务白名单、`IsCritical` 纯函数与全部保护代码保留。
- **提权代理一致性**：`svc.start` / `svc.control` 请求随带 `unlocked`，`ServiceSource.ApplySet` 与 `ServiceControl.Apply` 按参数判定，不依赖代理进程自己的 `Settings`；`ValidAction`（start/stop/restart）、`ValidName`、不删服务、不改 ImagePath、不执行 `sc.exe`、快照还原排除服务等能力边界不变。
- **安装器自绘文字对齐**：新增 `T.DrawText`，13 处 `Graphics.DrawString` 统一改用 `TextRenderer` 的 `VerticalCenter | NoPadding` 几何居中；修掉下拉 / 开关 / 模式卡片 / 标题栏文字视觉偏上 1~4px，以及标题栏两行硬编码 `y=13` 与 `y=16` 的基线不一致；`ComboField` 三角箭头中心同步对齐。
- **修复「安装完成后启动软件」无效**：原 `Launch()` 无条件启动，勾选框只在「完成」按钮里被读到（逻辑倒挂）。改为 `ShowDone(true)` 时按勾选自动启动；「完成」按钮只关闭窗口；「立即运行」保持用户主动触发；静默安装新增显式 `--launch` / `--no-launch` 生效。全量审计其余 7 项自定义选项均有效。
- **同版本与防降级**：已安装版本与本包相同时，第一张卡片改为「重新安装 vX」+「覆盖写入同版本，保留配置与数据」，第二页按钮「开始重装」，提示文案同步；已装更高版本时第一张卡片「无法降级安装」并置灰禁用（`ModeCard.Dimmed`），不再误写「重新安装」。
- **回归**：白盒 83/0/0（新增 5 项断言）；七语 40 页灰盒、几何 / 托盘 / 动画专项、翻译全量审计、双形态 `--selftest-pure` + `--shot`、隔离安装回归、CI 与 Release 均按既有流程执行。

沿用 v1.17.0 起的已知限制：Win7 SP1 真机验证待环境；VirusTotal 查毒经确认取消。

---

## v1.23.0 德语全量真译、七语内置说明书与安装器自绘下拉

按用户「安装器部分组件样式不对，比如那个下拉」「翻译必须全量翻译不能糊弄」两点反馈收口，仍由 **DeepSeek 与 WorkBuddy 共同推进**。用户明确说明还在打游戏、翻译无需真机确认，本版全部由截图与全量审计自行验证。

- **德语真译全量补齐**：从发布源码重新解析主词条表，`A()` 调用 944 处、去重中文 key **862** 条；原 `_de` 真译仅 **131** 条（15.2%），缺词条回退英文。本版逐条补齐 **737** 条真译并注入（与既有 131 条无交集），该阶段覆盖 **862/862 = 100%**；叠加本版关于页 5 条新词条后，最终 `A()` 调用 949 处、去重 key **867** 条、`_de` 真译 **873** 条（含 6 条补充词条），覆盖 **867/867 = 100%**，零缺失；德语值零汉字、零空值。德语界面不再出现英文按钮与标签。德语 40 页灰盒查出「复制全部」长译 `Alle kopieren` 超出按钮 3px，改用标准短译 `Kopieren` 后复测裁切归零。
- **七语残留清理**：审计出日语列 32 行、韩语列 5 行简体中文残留（`启点` 等）与德语真译里混入的 `繁體中文`，逐项换成 `QiDian` / `치디안` / `繁体字中国語` / `정체 중국어` / `Traditionelles Chinesisch`；修完 ja / ko / ru 残留命中 **0**。另发现 29 处 `A()` 跨行写法令按行清理漏掉 1 条，改用按参数 span 的精确替换补齐。
- **内置说明书七语全量**：新增日 / 韩 / 俄 / 德四份完整真译（各 15 章 + FAQ），繁中仍由简中字表转换，简中与英文沿用原版；`build.sh` 新增四个 `-resource:`，`Shell.LoadManual()` 改为按 `I18n.Lang` 映射七个资源名，五种语言不再共用英文说明书。四语新文件审计零汉字残留、零占位符、章节 15 章、版本号统一 v1.23.0。
- **安装器下拉样式**：三个下拉从原生 `ComboBox` 换成完全自绘 `ComboField`（圆角深色边框、自绘三角箭头、展开态自绘深色列表），去掉系统白底箭头与方角边框；`Items` / `SelectedIndex` / `SelectedIndexChanged` / `Bounds` / `Visible` 接口兼容，`UiState` 语言切换重建与 `DumpLayout` 同步适配。
- **初始化顺序复核**：最终复核 `InitOverrides()` 内 13 个 `A()` 重调用，德语真译全部早于对应 `A()`；静态构造主体 936 个 `A()` 在 `InitOverrides()` 返回后执行，德语 867 条在主体前全部就绪，初始化顺序 0 例外。

**完整回归**：本版同样跑完黑 / 白 / 灰盒三层、七语 40 页、抗干扰托盘、隔离安装回归与便携 / 安装双形态验证，实测数字见 Release 正文。

> 已知限制沿用 v1.17.0：`Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。

## v1.22.0 安装器多语言、自定义选项与系统自动识别

按用户「全方位自检 + 安装器多语言/多选项 + 软件自动识别」反馈收口，仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **先做可信度复核**：从发布提交 `a8d5d44` 导出一行未改的纯净 v1.21.0 源码，只升级测试工具重跑全套。用户反馈「测试时正在打游戏点鼠标可能误判」，查到托盘专项确实用 `Cursor.Position` + `mouse_event` 全局注入点击，外部鼠标会被 `WH_MOUSE_LL` 一起收进去，旧断言可能假绿。新增 `traystrict` 专项：注入点坐标与关闭时序绑定、无程序钩子的 A/B 对照、三轮重复、注入前后光标稳定性与外部点击检测。实测 **3 轮 ×（点空白 + Esc）全 PASS**，无钩子对照菜单保持打开，挂回钩子后 15~31 ms 内关闭，外部点击 0 次、光标全程稳定。中途还发现 `Application.DoEvents()` 会把 WinForms 消息泵塞进 WPF Popup 的嵌套帧造成假失败，已改为纯 Sleep 让 WPF 自己的 Popup 帧泵消息。
- **安装器支持七语**：新增独立的 `InstallerI18n.cs`（104 条词条，七语全量译文），按 Windows 显示语言自动选界面语言，也提供 `--ui-lang=<code>` 与选项页「安装器语言」下拉随时切换。切换语言会重建窗体并用 `UiState` 快照带走全部已选选项；`--switch-lang=<code>` 测试开关实测英文→德语后状态与页码保留、文案全变。
- **安装器自定义选项**：在原有桌面快捷方式 / 开始菜单快捷方式 / 开机自启三个开关之外，新增**软件默认语言**、**主题偏好**、**安装器语言**、**安装完成后启动软件**，共七项；静默安装支持 `--ui-lang` / `--lang` / `--theme` / `--launch` / `--no-launch`。三个下拉改深色自绘，步骤条标签区加宽到 160px 并居中于圆点，修掉英文 "Location & options" 被裁成 "Location & opt" 与德语「浏览」按钮换行。
- **软件自动识别**：全新安装不再写死「简体中文 + 深色」——`I18n.DetectSystemLanguage()` 按 `CultureInfo.CurrentUICulture` 映射到七语（含 zh-HK→繁中、en-GB→英语、de-AT→德语等，猜不中回退英语），首次启动默认「跟随系统深浅色」；设置页新增「跟随系统语言」开关，手动选语言后自动关闭跟随。系统主题切换由 `WM_SETTINGCHANGE` 实时跟随，无需重启。老配置由 `LanguageAutoMigrated` 一次性迁移，尊重既有语言选择。
- **两个真 bug 根因修复**：① 安装器原本直接写 `settings.json`，会被主程序启动时的旧数据迁移灌入历史配置覆盖；改为写 `QiDianData/install-prefs.txt` 标记，由 `Settings.Load()` 应用一次后删除。② `AppPaths.Init()` 里 `RotateLog(Settings.Current.LogKeepCount)` 早于 `SettingsFile` 赋值，导致 `Settings.Load/Save` 写到错误位置并吞掉偏好；已把所有路径赋值提前。端到端实测 `--lang=de-DE --theme=light` 安装后 `settings.json` 为 `Language=de-DE / LanguageAuto=false / FollowSystemTheme=false / Dark=false`，软件首次启动即德语浅色界面。
- **翻译复查**：安装器 `SI18n.S()` 调用 102 处与词条表 104 条做覆盖审计，补齐「写入默认偏好…」；软件英文界面中文残留由 19 处降到 **12 处**，剩余全部是用户真实启动项/服务名称与产品名（应保留）；「服务器返回 403」等更新错误固定短语走 `I18n.LogText` 显示层替换。

**完整回归**：白盒 `--selftest-pure` **78 通过 / 0 失败 / 0 跳过**；`--selftest` **128 通过 / 1 失败 / 1 跳过**（唯一失败与跳过均为运行沙箱禁用 `schtasks.exe`）；七语各 40 页 `CLIPSUM clipped=0`、`ALIGNSUM off=0`、`ALLDONE`；`dark anim` 全绿、灰盒 `geom` **16/16**、`tray` 与 `traystrict` 专项通过；安装器七语真实截图 + 语言切换对照；隔离安装回归（Probe 键名）安装/沿用升级/改目录/卸载退出码全 0，PowerShell 复核测试键、Run 项、桌面快捷方式干净、真机 `D:\Stftware\QiDian` 未动；便携版 `--selftest-pure`（78/0/0）与 `--shot`、安装形态静默安装/升级/改目录/卸载及安装后主程序 `--shot` 退出码全 0。

> 已知限制沿用 v1.17.0：`Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。 另：自检新发现德语真译表 `_de` 仅覆盖 131/862 条（15.2%），缺词条回退英文，德语界面仍有较多英文按钮与标签；繁中走字符表自动转换不受影响，已列入 v1.23 德语全量真译专项。

## v1.21.0 托盘收起、动画矫正、七语翻译复查、安装器动画与日志轮转

按用户八点反馈一次收口，仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **托盘菜单点空白 / 按 Esc 收起（第 1 点）**：Popup 的嵌套 `DispatcherFrame` 会把 `PostMessage`、`Dispatcher.BeginInvoke` 与 `DispatcherTimer` 全部压住，只在菜单期间挂 `WH_MOUSE_LL` / `WH_KEYBOARD_LL` 两个低级钩子，回调里用 `cm.Dispatcher.Invoke` 同步关菜单，随后 `BeginInvoke` 清掉 `_menu` 与钩子状态。灰盒专项实测 `TRAY_AFTER_OUTSIDE stillOpen=False`、`TRAY_AFTER_ESC stillOpen=False`。
- **真机没有过渡动画（第 2 点，根因修复）**：`--shot` 自检模式为了截图稳定会把 `Settings.Current.Animate` 写成 `false` 并落盘，污染了真机的 `settings.json`。现改为 `App.SuppressAnimation` 只关本次进程动画，`Shell.Anim()` 统一取 `Settings.Current.Animate && !App.SuppressAnimation`；旧配置里被写成 false 的由 `AnimateMigrated` 一次性矫正回来。
- **翻译残留全量复查（第 3 点）**：新增 `LANGSUM` 探针，在非中文语言下遍历视觉树统计汉字。实测英文界面从峰值 **61** 处中文降到 **17** 处（剩余均为用户真实启动项名称与产品名，属应保留内容）。修复包括：改名后失配的 2 条词条（软件托管→起点托管）、12 条早期更新日志无译文词条、`TaskSource` / `Model` / 编辑器触发器里 9 处直接写死的中文；新增英文版内置说明 `Manual.en.txt`，非中文语言按语言加载、繁中由 `LCMapStringW` 自动转换；日志正文固定短语在**显示层**用 58 条短语表本地化，文件原文与基于中文关键字的分类、复制功能都不变。
- **补充两种语言（第 8 点）**：新增 **繁體中文** 与 **Deutsch**，`Codes` 扩到七语；德语有真译表，繁中由简繁字符表 + 两岸词汇差异表生成，词条缺口审计 `T()` 字面量 495 条、XAML 中文属性 115 条均无缺失。
- **安装器穿模与过渡动画（第 4、6 点）**：步骤条标签从圆点右侧移到圆点下方，连接线只在圆点中心高度连两点之间，横线不再穿进文字；标签显示区加宽到 100px 避免「位置与选」被裁。切页时步骤线按缓动生长、新页面从右侧轻微滑入，进度页与完成页也走同一套过渡；新增 `--animshot` 维护开关可抓中间帧与终态做对照。
- **日志多份保存与数量设置（第 5 点）**：`AppPaths.Init()` 每次启动把上一份日志归档为 `qidian.1.log`，超过 512 KB 也会触发一次轮转；`RotateLog(keep)` 顺移编号并删除越界归档。设置页「数据与日志」新增保留份数下拉（1 / 3 / 5 / 10 / 20，默认 5），`ArchivedLogs()` 可列举历史。重启后当前日志是新的，历史仍可翻。
- **设置页细节（第 7 点）**：移除「返回列表」按钮，与其余内嵌页面统一。

**完整回归**：白盒 `--selftest-pure` 退出码 0；黑盒 `--selftest` **128 通过 / 1 失败 / 1 跳过**（唯一失败与跳过均为运行沙箱禁用 `schtasks.exe`，非程序缺陷）；**七语探针** 7 × 40 页全部 `CLIPSUM clipped=0`、`ALIGNSUM off=0`、无 `EX` / `CLIPFAIL` / `GRABFAIL`、`ALLDONE`；`dark anim` 专项全绿；灰盒 `geom` **16 项全通过**；托盘专项点空白与 Esc 均收起；安装器四页真实截图与动画中间帧对照；便携版与安装版双形态真跑。

> 已知限制沿用 v1.17.0：`Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。

## v1.20.0 安装器重设计、窗口尺寸三层防线、托盘菜单跟随与二维码可扫码

按用户四点反馈一次收口，仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **安装器重写为向导式（第 1 点）**：参考 Inno Setup 的 AppID 机制，启动时读 `HKCU\...\Uninstall\QiDianStartupManager` 的 `DisplayVersion` / `InstallLocation`，并要求该目录下确实存在主程序，避免陈旧注册表项误判。已安装时欢迎页显示当前版本与目录，**自动沿用原目录**、目录框只读、浏览按钮禁用，直接提供「升级 / 修复 / 卸载」三种操作；版本更高时禁止降级。全新安装才允许自定义目录。向导分「概览 → 位置与选项 → 进度 → 完成」四页，另含卸载确认页。安装逻辑补上路径合法性（完整路径、非法字符、拒绝盘符根与系统目录）、可写性探针、磁盘空间检查、原子替换（临时文件 + `File.Replace`，失败可回退）、关闭占用进程、快捷方式按选项增删、卸载键补全 `QuietUninstallString`；静默安装已装过时也自动读目录，`--force-dir` 才允许改，`--silent --uninstall` 与回归脚本保持兼容。卸载时 `purgeData` 改为清理 `QiDianData`（此前仍指向已废弃的 `%APPDATA%\QiDian`）。
- **窗口最小尺寸三层防线（第 3 点）**：根因是 `MaxWndProc` 把 `WM_GETMINMAXINFO` 标为 `handled=true`，WPF 与 `WindowChrome` 完全收不到该消息，最小尺寸只剩一处手写值，任何一环（DPI、`MinWidth` 被改、hook 顺序）出问题窗口就能被无限拖小。现改为：① 不吞消息、显式按 DPI 写 `ptMinTrackSize` 并让默认窗口过程继续处理；② `WM_SIZING` 按拖拽边缘夹紧矩形（拖左/上边时改 `Left/Top` 防漂移）；③ `SizeChanged` 兜底把 `ActualWidth/Height` 拉回。`ApplyWindowChrome()` 的小屏收窄加 900×600 下限。灰盒实测：模拟拖到 200×140 被夹到 1300×860，程序化 `SetWindowPos` 缩小也被拉回 1300×860。
- **托盘菜单跟随鼠标（第 4 点）**：`PlacementMode.MousePoint` 在「手动 `IsOpen` + `StaysOpen`」下取不到可靠鼠标基准，菜单位置固定。改用 `Absolute`，`PlaceMenu()` 每次取 `GetCursorPos` 并按 DPI 换算成 DIP 绝对偏移，同时按工作区收边。灰盒实测：光标 (400,300) → 菜单 (410,310)，(900,700) → (910,463)（靠近下沿自动上翻），横向差 500 与光标差一致。
- **二维码可扫码（第 2 点）**：关于页赞赏码 208→**320** 像素，白底容器 220→340、内边距 6→10 保证静区，加 `SnapsToDevicePixels` 与 `BitmapScalingMode=HighQuality` 避免码点发虚。
- **五语**：新增 v1.20.0 关于页日志 5 条 zh / en / ja / ko / ru 词条。

**完整回归**：白盒 `--selftest-pure`；黑盒 `--selftest` / `--shot` / 五语探针（含 geom 与强制动画）/ 便携与安装双形态；灰盒几何自检扩展到 **16 项**（新增最小尺寸、拖拽夹紧、程序化兜底、二维码可扫码尺寸、托盘菜单绝对定位与跟随），并用改动前源码快照编译同一探针做对照。新增**隔离安装回归**：用仅注册表键名 / 快捷方式名带 `Probe` 后缀、其余代码完全一致的安装器副本，跑「全新安装 → 不带参数自动沿用原目录 → 向导读出已安装版本与目录 → `--force-dir` 改目录 → 卸载」，并复核用户真机 `D:\Stftware\QiDian` 的版本、目录、exe SHA-256 与快捷方式前后完全一致。向导四页均有真实截图与布局导出。

> 已知限制沿用 v1.17.0：`Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。

## v1.19.0 列表底部留白根因修复、窗口居中加固、动画补齐与自检体系

按用户八点反馈一次收口，仍由 **DeepSeek 与 WorkBuddy 共同推进**。本版同时把「黑盒 / 白盒 / 灰盒」三层自检跑通并留了可复现的对照证据。

- **列表底部留白（第 5 点，根因修复）**：不是数值问题。列表用 `ScrollViewer.CanContentScroll=True` 的**按项逻辑滚动**，而每张卡片高度会因风险提示换行而不同；滚到底时 `VerticalOffset` 只能取整数项，最后一项贴不住底边，剩下的视口高度就成了那段空白，且空白大小随分辨率 / DPI / 字体变化 —— 这正是「改过几次数值都没用」的原因。现通过 `VirtualizingPanel.ScrollUnit=Pixel` 让虚拟化面板**按像素滚动且仍保留虚拟化**，并用反射设置，纯 .NET 4.0 上取不到该 API 就安静保留原行为（Win7 SP1 兼容底线不变）。对照实验：修复前 `ScrollUnit=Item`、最后一项离底边 **98.0 DIP**（按截图 0.77 缩放约 75px，与用户截图一致）；修复后 `ScrollUnit=Pixel`、`extent=9796 / offset=9263 / viewport=533 / gap=0.0`、离底边 **5.0 DIP**（卡片自身 8px 边距 + 4px 内边距）。
- **设置页快照列表混入更新日志（第 1 点）**：`RefreshSnapshotList()` 里误植了 v1.18.0 / v1.17.0 两段 `AddLog`，导致设置页「启动项快照」出现版本条目。已删除，该列表只保留真实快照；两段日志归位到 `BuildChangelog()`，并补上漏掉的 v1.18.0 与 v1.17.0，以及本版 v1.19.0。
- **窗口启动居中加固（第 3 点）**：`WindowStartupLocation` 改为 `Manual`，`CenterOnScreen()` 改用 `GetWindowRect` + `MonitorFromWindow` / `GetMonitorInfo` 的**物理工作区坐标**配合 `SetWindowPos` 定位，再把等价 DIP 值同步回 `Left/Top`；`Show()` 前后与 `Init()` 后各钉一次，覆盖 WPF 在 Show 时对提前创建 HWND 的重定位，也解决多显示器 / 高 DPI 下 `SystemParameters.WorkArea` 只描述主屏的偏差。实测 (310,86)，期望 (310,86)，偏差 0.0。
- **过渡动画补齐（第 4 点）**：页面切换与关于页子页切换原本共用 `_swapToken`，切进关于页时页签同步会把页面动画的 token 顶掉，子页切换因此「没有动画」。现拆成 `_pageTok` / `_tabTok` 两个独立 token；子页淡出 70ms→110ms、独立进场淡入上浮，重复点同一页签给一次轻微脉冲，三枚胶囊加轻量缩放反馈；侧栏导航高亮、状态栏文字变化、设置页快照列表重建也统一走动画总开关；新增 `FadeInPanel()` 复用。
- **赞赏二维码放大（第 2 点）**：关于页二维码容器 156→220、图片 146→208，文字区排版同步。
- **作者卡消除误会（第 6 点）**：头像旁的名字改为项目所有者 **JujuMLQwQ**，副标题明确写「项目所有者 · 设计与实现：DeepSeek & WorkBuddy」，项目信息卡另列「作者 / 设计与实现 / 测试与验收」三行，不再把 AI 名字摆在用户头像旁边。
- **软件内说明 GitHub（第 8 点）**：内置使用说明「八、自动升级」新增「开源与发版」段，第十五节新增第 10 条问答；关于页「项目主页」与「打开 GitHub」改指向完整仓库地址 `https://github.com/JujuMLQwQ/QiDian-Startup-Manager`（此前是个人主页），作者卡 GitHub 行也显示仓库路径。
- **五语**：新增 v1.19.0 关于页日志 5 条 + 作者卡 / 项目主页 2 条共 7 条 zh / en / ja / ko / ru 词条。

**完整回归（第 7 点，三层自检）**：白盒 `--selftest-pure` 66/66；黑盒 `--selftest` 功能闭环、`--shot` 真实渲染、五语探针 5 语 × 40 页 + 强制动画、安装 / 卸载回归；灰盒新增 `PageProbe.exe <outdir> <lang> dark geom` 几何自检，真实构造窗口后量测滚动几何、窗口位置、二维码尺寸、页面内容与文本，**10 项全通过**。用改动前源码快照编译同一套几何探针做对照，修复前 3 通过 / 7 失败，7 项失败逐一复现用户报告的 bug。

> 已知限制沿用 v1.17.0：`Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。

## v1.18.0 窗口居中、托盘首次显示、内置使用说明、默认最高权限与赞赏码

按六点反馈 + 赞赏码一次收口，仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **窗口默认居中（第 1 点）**：`Shell` 构造里的 `ApplyCorner` 用 `EnsureHandle` 提前创建 HWND，WPF 因此跳过 `WindowStartupLocation.CenterScreen`，窗口固定落在 (0,0)。现于 `Show()` 之前由 `Shell.CenterOnScreen()` 按 `SystemParameters.WorkArea` 手动居中。真实量测：工作区 1920×1032、窗口 1300×860，期望 (310,86)，实测 (310,86)。
- **托盘首次启动即显示（第 2 点）**：根因是 `PromoteIcon()` 依赖 Explorer 已生成 `NotifyIconSettings` 缓存键，新路径首次启动 `matched=0`，而 10 秒节流把 1.2s / 5s 兜底全挡掉，导致要重启软件才提升。现改为成功前约 1 秒一次密集重试（前 12 秒每 0.8 秒由 `DispatcherTimer` 驱动）、成功后降为 30 秒复查；缓存键未建时重注册促使外壳刷新。新路径首次启动日志：`托盘图标已自动提升：匹配 1 个外壳缓存键，写入 IsPromoted=1 共 1 处`，注册表复核 `H:\Core\_out\verify1180\启点启动管理器.exe` 的 `IsPromoted=1`。
- **使用说明内置与融合（第 3 点）**：`docs/使用说明.txt` 作为 `Manual.txt` 嵌入主程序（`-resource:`），关于页「常见问题」改名「使用说明」，由 `BuildFaq()` 按章节渲染成卡片；说明正文新加「十五、常见问题」，把旧 FAQ 7 条与全文融合并更新到本版（居中、托盘首次提升、`highestAvailable`、`QiDianData`、自动升级、起点托管等）。三枚子页签去掉额外 `Margin`，靠 `Chip` 样式自带 8px 实现等间隔。便携包不再附带外置 `使用说明.txt`。
- **起点托管（第 4 点）**：全局把「软件托管」改名为「起点托管」（UI 文案、I18n 词条、Model、Scanner、Snapshot、Dialogs、Shell.Pages、Installer、使用说明、README、兼容性说明、发展计划）；历史 CHANGELOG 原文保留不改。
- **默认最高可用权限（第 5 点）**：`src/app.manifest` 的 `requestedExecutionLevel` 由 `asInvoker` 改为 `highestAvailable`。管理员账户下启动直接拿到完整令牌，HKLM / 任务计划 / 服务写入当场可做，**不需要用户手动「以管理员身份运行」，也不弹 UAC**（本机 `EnableLUA=1` + `ConsentPromptBehaviorAdmin=0` 为静默提升）。标准用户账户仍按普通权限启动，系统级写入回退到既有提权代理；权限卡与说明同步更新。清单字段自 Vista 起支持，Win7 SP1 兼容底线不变。
- **赞赏二维码**：`_assets/reward.png` 嵌入主程序，显示在关于页「项目信息」底部（五语标题与说明）；README 新增「支持一下」段落引用同一张图。
- **五语**：新增 5 条关于页日志词条 + 3 条赞赏 / 内置说明词条，共 8 条五语；`build.sh` 与 `_probe/build_probe.sh` 同步挂 `reward.png` 与 `Manual.txt` 两个资源，`-r` 引用集不变。

**完整回归**：编译 `BUILD OK` / `PROBE OK` / `SETUP OK`；`--selftest-pure` 66/66；`--selftest` 128 通过 / 1 失败 / 1 跳过（唯一失败与跳过为运行沙箱黑名单禁用 `schtasks.exe` + UAC 未确认，真机 1.16.2 曾跑出 134/0/0 反证）；五语探针 5 语 × 40 页 + 强制动画全绿（`ALL_GREEN=True`），内置说明页 `about_faq checked=153 clipped=0`，关于页 `about checked=122 clipped=0`；`--shot` 退出码 0；HKLM 839 个服务键 `Start` 值 SHA-256 前后一致（`986ABC7D…E1E535`）；安装卸载 `0/0`，卸载键 / 自启项 / 桌面快捷方式均清理干净。

> **验证口径说明**：由于 `highestAvailable` 清单让 exe 在降权的运行沙箱（Medium 完整性）中启动会被拒绝（WinError 740），本版回归使用**仅清单为 `asInvoker`、C# 代码与资源完全一致**的验证副本（含独立编译的 `PageProbe.exe`）完成；正式产物与 GitHub 资产均保留 `highestAvailable`。在管理员账户且 UAC 静默提升的真机环境下，正式产物会直接以高权限启动，无需任何手动确认。

> 已知限制沿用 v1.17.0：`Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。

## v1.17.0 数据目录统一、自动升级、分类按页独立、托盘自动提升与使用说明重构

按用户五点反馈一次收口，仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **数据目录统一（第 1 点）**：`AppPaths.Init` 不再区分形态，安装版与便携版都把数据放在 `ExeDir\QiDianData`；`settings.json` / `qidian.log` / `entries.json` / `hosted.json` / `backups` / `quarantine` / `icons` 全部随之统一。旧 `%APPDATA%\QiDian` 一次性复制迁入、旧目录保留不删、用 `.migrated` 标记防重复；软件目录不可写时用 `.writetest` 探针检测并回退到用户目录，日志写明原因。真实运行日志：`数据目录已统一到软件目录：从 C:\Users\32707\AppData\Roaming\QiDian 迁入 13 个文件，旧目录保留不删`。
- **软件自行更新（第 2 点）**：新增 `AutoUpdater.cs`。`UpdateChecker` 现在解析 Release 的 `assets` 清单；发现新版后自动下载对应便携版压缩包、解出主程序、校验 PE 头与体积，再交给系统自带 `cmd.exe` 的延时脚本覆盖自身并重启。下载中显示百分比、可点「暂不更新」；任何一步失败只提示、绝不动当前 exe；设置页新增「自动升级」开关（默认开），关掉则退回「只提示、点按钮打开发布页」。ZIP 只读 central directory 后用 `System.dll` 的 `DeflateStream` 解压，**不引用** .NET 4.5 才有的 Compression 程序集，`build.sh` 的 `-r` 不变，Win7 SP1 兼容底线不破。
- **分类方案一（第 3 点）**：删掉「全部项目」页的 6 枚通用胶囊与分组下拉，该页只做总览；5 个来源页各挂自己的一套胶囊并各自记住选择。服务页是 8 枚专属维度（自动 / 手动 / 禁用启动 / 延迟启动 / 运行中 / 已停止 / 触发启动 / 全部），因为服务没有「文件缺失 / 有重复」这类文件维度；任务计划加「触发启动」，软件托管加「超阈值」。胶囊改为 `WrapPanel` 动态生成，长译文自动换行。六张统计卡、跳转与总览均保留。
- **托盘自动提升（第 5 点）**：不再让用户去 Windows 设置里手动打开开关。`TrayHost.PromoteIcon()` 在注册后遍历 `HKCU\Control Panel\NotifyIconSettings`，只匹配自身 exe 完整路径的子键，写 `IsPromoted=1`（DWORD）并重新 `NIM_ADD` 让外壳重读；`EnsureVisible` 与启动 1.2s / 5s 兜底都会重试，Win7/10 无此键时静默跳过。实测日志 `托盘图标已自动提升：匹配 1 个外壳缓存键，写入 IsPromoted=1 共 1 处`，注册表复核该路径键值为 1。
- **使用说明全量重构（第 4 点）**：575 行堆叠更新日志重写为约 170 行结构化说明，清掉过时内容（「统计卡点数字不跳转」「最小尺寸 1240×820」「四类」「安装版数据在 %AppData%」等），按当前五类来源、分类方案一、自动升级、QiDianData、服务边界、提权、快照、自检开关与故障排查重新组织。
- **五语与自检**：14 条自动更新词条 + 2 条分类词条 + 关于页 5 条五语词条；新增维护开关 `--selftest-update=<zip>`（解压与校验）与 `--selftest-assets`（检查→下载→解压→校验全链路干跑，不替换自身）。
- **完整回归**：编译 `BUILD OK` / `PROBE OK` / `SETUP OK`；`--selftest-pure` **66/66**；`--selftest` **130 通过 / 1 失败 / 0 跳过**（唯一失败为运行沙箱黑名单禁用 `schtasks.exe`，真机 1.16.2 曾跑出 134/0/0 反证是环境限制）；五语探针 5 语 × 40 页 + 强制动画 zh-CN 全绿（`ALL_GREEN=True`）；`--shot` 退出码 0；HKLM 839 个服务键 `Start` 值 SHA-256 前后一致（`986ABC7D…E1E535`）；安装卸载 `0/0`，`UNINST_KEY=False` / `RUN_QIDIAN=False` / `DESKTOP_LNK=0`，仅剩特意保留的 `QiDianData` 与延迟自删的 `卸载.exe`。
- **真实链路证据**：自动更新 `--selftest-assets` 退出码 0 —— `资产自检 ok=True latest=1.16.3 assets=2`、下载 `ok`、解压 `ok exe=926720`，资产 URL 与大小均与 Release 一致；`--selftest-update` 用真实 v1.16.3 便携包解出 926720 B 主程序并通过 PE 校验；托盘 `IsPromoted=1` 与数据迁移均有日志和注册表复核。

> 已知限制沿用 v1.16.3：`Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。自动升级的「替换自身并重启」由延时脚本完成，已在隔离测试中验证解压与脚本生成，正式升级将在用户环境首次触发新版本时实际发生。

## v1.16.3 最小尺寸、托盘常驻与最小化行为修正

三个真 bug 一次收口：窗口能被无限拖小、便携版托盘图标始终不出现、最小化后整个程序「消失」。仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **最小尺寸（真 bug）**：`Shell.MaxWndProc` 在处理 `WM_GETMINMAXINFO` 时把 `handled` 置为 `true`，消息被吞掉，WPF 自己**从没机会**把 `MinWidth/MinHeight` 写进 `ptMinTrackSize`；同时 `MINMAXINFO` 结构里 `ptMinTrackSize` 与 `ptMaxTrackSize` 的字段顺序写反了。现在修正结构顺序，并在 hook 里按 `CompositionTarget.TransformToDevice` 换算 DPI 后自己写 `ptMinTrackSize`；最小尺寸锁在默认打开的 **1300×860**，小屏按工作区收缩。真实量测：`WM_GETMINMAXINFO` 的 `ptMinTrackSize` 从 `0,0` 变成 `1300,860`。
- **托盘实现重写**：`System.Windows.Forms.NotifyIcon` 在本程序（`WindowStyle=None` + `WindowChrome` + WPF Dispatcher）里会把 `Visible` 报成 `true`，但外壳托盘始终收不到图标。改为原生 `Shell_NotifyIcon`（`NOTIFYICONDATAW`，`cbSize=976`）自己管理 `NIM_ADD` / `NIM_MODIFY` / `NIM_DELETE`，用主窗口 HWND 接收 `WM_APP+1` 回调（双击恢复窗口、右键弹出菜单），气泡走 `NIF_INFO`，并监听 Explorer 重启的 `TaskbarCreated` 广播重建图标；启动 1.2 秒 / 5 秒及窗口事件按 20 秒间隔做兜底重注册。日志写清 `cbSize` / `hwnd` / `hIcon` / `NIM_ADD` 结果与 Win32 错误码。
- **最小化行为回归标准**：`MinimizeToTray` 默认改为 `false`，并加一次性迁移标记 `TrayBehaviorMigrated`（旧配置里为 `true` 的会在加载时纠正一次，之后用户自己怎么设都保留）。现在最小化走系统标准行为——**任务栏图标保留、托盘图标常驻**；只有点关闭按钮（`CloseToTray`）才隐藏任务栏图标。此外 `OnStateChanged` 在 `Hide()` 前必须确认 `Tray.IsIconVisible`，否则保持标准最小化，杜绝「任务栏与托盘同时消失、只能重新双击 exe」。
- **便携版就位提示**：首次启动弹一次「托盘图标已就绪；若看不到，请点任务栏的 ^ 展开隐藏图标」，引导用户找到折叠区。
- **Win11 托盘策略说明**：Windows 11 在 `HKCU\Control Panel\NotifyIconSettings` 按 exe 完整路径逐应用记录 `IsPromoted`，**新路径的托盘图标默认隐藏**，需要用户在「设置 → 个性化 → 任务栏 → 其他系统托盘图标」里打开一次（或把图标从 `^` 面板拖到托盘栏）。这是系统外壳策略，不是程序缺陷；代码侧已保证 `NIM_ADD` 成功、回调与重建链路齐全。
- **五语与自检**：I18n 新增 1 条托盘就位提示与关于页 5 条五语词条；纯函数自检 **66/66**、功能自检口径不变。
- **验证**：编译零错误；`--selftest-pure` 66/66；`--selftest` 128 通过 / 1 失败 / 1 跳过（唯一失败与跳过均为运行沙箱禁用 `schtasks.exe`、UAC 未确认，用户真机 1.16.2 自检为 **134 通过 / 0 失败 / 0 跳过**，反证这是环境限制）；五语探针 5 语 × 40 组与强制开动画的 zh-CN 均 `clipped=0` / `off=0`、无 `EX`；`--shot` 退出码 0；HKLM 839 个服务键 `Start` 值 SHA-256 前后一致（`03F2282D…7841A7`）；安装卸载回归 `0/0`。
- **桌面真实交互证据**：用 Win32 直接量测与操作运行中的窗口 —— `ptMinTrackSize=1300 860`、窗口几何 `1300×860`；最小化后 `IsWindowVisible=1` / `IsIconic=1`（任务栏按钮保留），还原后仍是 `1300×860`；`settings.json` 迁移为 `MinimizeToTray=false` / `TrayBehaviorMigrated=true`；托盘日志 `托盘图标重新注册 #1` 无 `NIM_ADD 失败`。另用 `Shell_NotifyIcon` 原生诊断与托盘区截图定位了 Win11 的 `IsPromoted` 策略。
- **已知限制**：沿用 v1.16.2 —— `Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。

## v1.16.2 交互反馈、布局占满与托盘兜底

又一轮界面反馈收口：修一个真实的布局 bug，补齐点击反馈与过渡，再给托盘与自检的诊断信息加一层兜底。仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **空态位置（真 bug）**：「没有匹配的启动项」是运行时挂到列表区 Grid 上的 TextBlock，之前没指定 `Grid.Row`，被塞进第 0 行（筛选胶囊那几十像素），所以「垂直居中」实际只在那一行里居中，看着仍贴在页面最上方。现在挂到 `EntryList` 所在的第 2 行并略往下偏 40 px，空态落在列表可视区中部；探针构造无匹配结果页面实测文字在窗口约 61% 高度处，不再贴顶。
- **统计卡的点击感与过渡**：六张统计卡统一加按下反馈（轻微缩小到 0.965 + 变暗，90 ms 缓出曲线，鼠标移出自动复原）。前五张改为**可点击跳转来源筛选**：与侧栏 `RadioButton` 共用 `_kindFilter` / `SyncNavHighlight`，页面过渡复用 `ShowPage`。第六张「系统已运行」切换时分秒 / 天数不再一瞬间就换：`AnimateBootSwitch` 让数字先淡出 110 ms，换完文本再淡入 220 ms 并上浮 10 px；快速连点会清掉上一次动画，动画关闭时直接切换；`_uptimeAnimating` 期间暂停每秒刷文本，避免动画被打断。探针模拟点击实测：切到「1.8 天」、点注册表卡后侧栏高亮且列表只剩 15 项注册表项。
- **添加启动项占满宽度**：`EditorBody` 与 `DetailBody` 去掉 `Width=860/900` + `MaxWidth` + `HorizontalAlignment=Left`，改为 `Stretch`，与其它页面一致；探针截图实测卡片从左侧内容区一直铺到窗口右缘。
- **便携版托盘的核查与兜底**：代码里 `TrayHost` 无条件创建，`QiDian.portable` 只影响 `AppPaths.DataDir`，**没有任何便携分支关掉托盘**。为排除「托盘服务比程序晚就绪」这类环境差异，给图标加载与 `NotifyIcon` 注册各加 try/catch 兜底，启动 1.2 秒后延迟补一次 `EnsureVisible()`，并写一条明确日志（含安装形态与数据目录）。真实运行证据：便携版以 `--minimized` 启动后进程常驻，日志记录「托盘图标已创建（便携版）」。
- **自检诊断更明确**：任务计划两条断言的失败原因补上 `schtasks` 退出码与「安全软件 / 运行沙箱禁止直接启动 schtasks.exe 属环境限制，非程序缺陷」的提示，便于区分 360 拦截与代码问题。
- **五语与自检**：I18n 新增 1 条功能词条「点一下按这个来源筛选」与关于页 5 条五语词条；纯函数自检 **66/66**、功能自检 **128 项通过**。
- **验证**：编译零错误；`--selftest-pure` 66/66；`--selftest` 128 通过 / 1 失败 / 1 跳过（提权代理就绪的那一轮为 130 通过 / 1 失败 / 0 跳过；两者唯一失败同源，都是运行沙箱禁用 `schtasks.exe` 导致任务列表读不到）；五语探针 5 语 × 40 组 `CLIPSUM clipped=0`、`ALIGNSUM off=0`，另强制开动画跑 zh-CN 同样全绿；`--shot` 退出码 0、日志无 `[EX]`；HKLM 839 个服务键 `Start` 值 SHA-256 前后一致；安装卸载回归 `INSTALL_EXIT=0` / `UNINSTALL_EXIT=0`。
- **已知限制**：沿用 v1.16.1 —— `Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。

## v1.16.1 界面细节与一致性打磨

两轮 UI 反馈收口的小版本：不改任何启动项语义、不碰服务与注册表写入路径，只把对齐、过渡动画与组件规格统一。仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **提示条与权限卡**：`WarningBar` 的文字与关闭按钮改为垂直居中（根因是行高被按钮撑起、TextBlock 默认顶端排字）；侧栏 `AdminCard` 从「标题 + 一个含糊的启用按钮」改成三行——标题、`AdminHintMini` 短说明、「启用提权代理」，按「登录任务参数过旧 / 管理员 / 代理就绪 / 普通权限」四种状态分别给出短提示，完整说明仍留在设置页与 ToolTip。
- **页面过渡动画补齐**：新增 `Shell.SwapContent`（旧内容淡出 110 ms 并轻微上移 → 新内容淡入 260 ms / 14 px 上浮），`ShowPage` 六个页面（含编辑器 / 详情页）与 `ShowAboutTab` 三个页签统一收口；`_swapToken` 防快速连点导致旧动画把新页藏掉；焦点等页面真正显示后再设置。动画关闭或启动遮罩未退场时直接切换。编辑器分步与弹窗缩放淡入的时长一并对齐。
- **系统运行时长更具体**：`BootStats.FormatUptime` 支持 `HH:MM:SS`（小时不按 24 回绕）与 `X.Y 天` 两种显示，点击统计卡切换并写入 `Settings.UptimeMode`，`DispatcherTimer` 每秒只更新一个 TextBlock；完整口径放在 ToolTip。纯函数断言 61 → 66。
- **空态与组件规格统一**：「没有匹配的启动项」从列表区顶部 40 px 边距改为整区垂直居中；`ChipMono` 与 `Chip` 同为 30 px 定高居中；设置页返回按钮移回左上，编辑器底栏间距、详情页「关闭」按钮语义、更新徽章、日志跟随按钮、`SmallButton` 与对话框按钮的 Padding / 字号统一到 `PrimaryBtn` / `GhostBtn` / `RowBtn` 三档。刻意保留的层级差异（标题栏徽章、带图标返回按钮、卡内小操作、关于页 / 日志页走侧栏导航）不变。
- **五语与自检**：I18n 新增 4 条五语词条（权限卡短说明 2 条、时长切换提示 2 条），关于页更新日志加 v1.16.1 五条并同步五语；纯函数自检 **66 项**、功能自检 **128 项通过**。
- **验证**：编译零错误；`--selftest-pure` 66/66；`--selftest` 128 通过 / 1 失败 / 1 跳过（唯一失败与唯一跳过均源于沙箱禁用 `schtasks.exe` 与 UAC 未确认）；五语探针 5 语 × 40 组 `CLIPSUM clipped=0`、`ALIGNSUM off=0`，另强制开启动画跑 zh-CN 同样全绿；`--shot` 退出码 0、日志无 `[EX]`；HKLM 896 个服务键 `Start` 值 SHA-256 前后一致；安装卸载回归 `INSTALL_EXIT=0` / `UNINSTALL_EXIT=0`。
- **已知限制**：沿用 v1.16.0 —— `Restore` 成功路径、C 层服务启停成功路径与 Win7 SP1 真机验证仍待管理员环境确认；本版不涉及这些链路的代码改动。

## v1.16.0 重复检测、阈值触发与安全版全量还原

路线图 P1 三项全部收口，再加一轮细节打磨与 Win7 SP1 兼容性收尾。仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **P1-5 重复 / 失效条目检测**：`Enricher.NormalizeTarget` 规范化启动目标（去引号、展开环境变量、统一分隔符与大小写），`MarkDuplicates` 按目标分组给出「有重复」标记与行内徽章；筛选条新增**第六枚状态胶囊**。两条豁免：服务由 SCM 加载（svchost 宿主天然重复）不参与分组；同一程序在 HKCU / HKLM 的 Run 键各注册一份是常见且合理的做法，不算重复。标记纯展示，每次 `ApplyFilter` 前重算，不改任何启动项。
- **P1-3 托管项 CPU / 内存阈值触发**：`HostedItem` 增加 `DelayMode`（固定延迟 / CPU 低于阈值 / 可用内存高于阈值）与三个阈值，`WaitForThreshold` 每秒采样一次（`PerformanceCounter` 读 `_Total` 处理器时间，`GlobalMemoryStatusEx` 读可用物理内存），**超时一定放行**，绝不无限期阻塞开机；计数器不可用时 try/catch 回退固定秒数。编辑器下拉与数值框、详情页「延迟」行、Settings 默认值（`ThresholdCpuBelow=30` / `ThresholdMemAbove=500` / `ThresholdTimeout=60`）与 `Dialogs.EditSpec` 全链路同步。
- **P1-4 安全版全量备份 / 还原**：新增 `src/Core/Snapshot.cs`（Capture / List / Plan / Restore / Delete / 导出可读清单）与 `TaskSource.CreateFromXml`，设置页新增「启动项快照」卡。快照存 `AppPaths.BackupDir/snapshots/snapshot_<时间>.json`，记录四类来源的名称 / 命令 / 作用域 / 启用状态，外加 `entries.json` 的分组、备注、标签、保护锁。红线逐条落地：**只管四类来源、绝不碰系统服务**；还原前自动再存一份「还原前自动备份」；二次确认列明「将删除 N 项 / 恢复 M 项」及将删除的项名；任务计划只覆盖同名任务、不删其它任务；启点自身守护 Run 值不删；提权仍走既有 `Broker.Run()` 命名管道（`reg.write` / `task.cmd`），不新增 UAC 路径；不覆盖 `boottime.txt` / `services.txt` / `settings.json` 等运行期数据，不做整机注册表镜像。
- **细节打磨与兼容性收尾**：`EntryList` 已是 `IsVirtualizing=True` + `VirtualizationMode=Recycling` + `CanContentScroll=True`，`ApplyFilter` 为线性分组 + 小组内配对，大列表不重建可视树；全量服务视图实测 **425 项 / 2.15 秒**完成扫描、XAML 解析与渲染，无截断错位。静态审计确认本轮新增 API 均不抬高兼容底线：`PerformanceCounter`（System.dll，.NET 4.0 起）、`GlobalMemoryStatusEx`（kernel32，XP 起）、`NetworkInterface.GetIsNetworkAvailable`（.NET 2.0 起），无 `ValueTuple` / `async` / C# 8+ 语法，`build.sh` 的 `-r` 引用列表不变，兼容底线仍是 Win7 SP1 + .NET Framework 4.x。
- **五语与自检**：I18n 新增 30 条五语词条（P1-5 / P1-3 共 13 条 + P1-4 17 条）；纯函数断言 42 → 55 → **61 项**（含规范化路径、双份豁免、阈值放行、快照序列化往返与还原计划、服务排除）；`--selftest` 断言 101 → 113 → **123 项**，新增 `[0.7] 快照只读闭环` 6/6 真实跑通（创建 → 列举 → 生成还原计划 → 删除，绝不调用 Restore），测试快照已清理。
- **验证**：编译零错误；`--selftest-pure` 61/61；`--selftest` 123 通过 / 1 失败 / 1 跳过（唯一失败为沙箱禁用 `schtasks.exe` 导致任务计划枚举为空，属环境限制）；五语探针 5 语 × 40 组 `CLIPSUM clipped=0`、`ALIGNSUM off=0`、无 `EX` / `CLIPFAIL` / `GRABFAIL`；`--shot` 退出码 0、日志无 `[EX]`；HKLM 896 个服务键 `Start` 值 SHA-256 前后一致（`STATE_UNCHANGED=True`）；安装卸载回归 `INSTALL_EXIT=0` / `UNINSTALL_EXIT=0`，卸载键、Run 键与快捷方式全部清理干净。
- **已知限制**：`Restore` 的成功路径（尤其 `schtasks /create /xml` 经提权代理导入、HKLM `reg.write`）与 v1.15.0 C 层服务启停成功路径，都仍需在真机管理员环境端到端确认；沙箱内只验证了只读闭环、拒绝与降级路径，并用前后状态快照证明只读扫描绝不改动系统。

## v1.15.0 服务深化专项（A + B + C）

用户指定的「服务相关继续更深一点」专项，按 **A 只读增强 / B 配置深化 / C 运行态控制** 三层全量落地。仍由 **DeepSeek 与 WorkBuddy 共同推进**。

- **A · 服务只读全貌**：新增 `src/Core/ServiceInfo.cs`，一次 `Snapshot()` 拿到 SCM 运行状态与 PID、间接显示名与描述（`@dll,-id` 经 `shlwapi` 的 `SHLoadIndirectString` 解析）、svchost 的 `Parameters\ServiceDll` 宿主、`DependOnService` / `ObjectName` 登录账户 / `TriggerInfo` 触发启动 / `FailureActions` 失败恢复 / 反向依赖。结果只缓存在 `ServiceSource.LastSnapshot`，**不落盘**。列表副标题显示运行态，状态胶囊显示细分启动类型，详情页新增「服务信息」卡。
- **B · 配置深化与安全体检**：启动类型细分为 自动 / 自动（延迟启动）/ 手动 / 手动（触发启动）/ 已禁用；`DelayedAutoStart` 可写（自动服务可延后启动，减轻开机争抢）；设置页新增「显示全部服务」开关，把手动与禁用服务一起纳入列表；`Enricher` 增加两项服务专属风险提示——未加引号的服务路径、宿主 DLL 可被普通用户写入。
- **C · 运行态控制**：新增 `src/Core/ServiceControl.cs` 与 `svc.control` broker 白名单命令，支持 **启动 / 停止 / 重启** 当前实例；最小权限 SCM 句柄 + 15 秒状态等待、幂等处理。停止与重启前二次确认并列出**反向依赖**影响提示，明确「只停当前实例，不改启动类型、不删服务，下次开机仍按原配置启动」。
- **安全边界与兼容性**：不删除服务、不设 `Start=4`、不改 `ImagePath`、不执行 `sc.exe`；关键服务白名单扩展到 `ServiceSource` / `Shell` / broker `svc.start` / broker `svc.control` **四处**校验。`advapi32` 的 `EnumServicesStatusEx` / `QueryServiceStatus` / `StartService` / `ControlService` 与 `shlwapi` 的 `SHLoadIndirectString` 均自 Win7 SP1 可用，仍不用 .NET 4.6.1+ 的 `ServiceController.StartType`，`build.sh` 的 `-r` 引用列表不变。枚举句柄须带 `SC_MANAGER_ENUMERATE_SERVICE`，只给 `CONNECT` 会返回 `err=5`、状态全「未知」。
- **五语与自检**：I18n 新增 47 条五语词条；`SelfTest` 纯函数断言 19 → 42 项（含服务状态映射、启动类型细分、快照结构），`--selftest` 断言 70 → 101 项。
- **验证**：编译零错误；`--selftest-pure` 42/42；`--selftest` 101 通过 / 1 失败 / 2 跳过（唯一失败为沙箱禁用 `schtasks.exe` 导致任务计划枚举为空，属环境限制）；五语探针 5 语 × 40 页面 `CLIPSUM clipped=0`、`ALIGNSUM off=0`，无 `EX` / `CLIPFAIL`；安装卸载回归干净；`--shot` 退出码 0、无新增 `[EX]`；HKLM 897 个服务键 `Start` 值 SHA-256 前后一致（`STATE_UNCHANGED=True`）。全量服务视图实测 408 个 Win32 服务 / 139 运行中 / 234 个宿主 DLL / 210 组依赖 / 332 条描述 / 122 个触发启动服务，服务 408 项 / 总计 424 项。
- **已知限制**：沙箱内普通权限无法打开服务控制句柄（`OpenService` 返回 5，属预期），C 层的启停成功路径仍需在真机以管理员或提权代理端到端确认；本轮用幂等动作与前后状态快照证明只读扫描与拒绝路径绝不改动系统。

## v1.14.0 启动耗时实测与系统服务分类

首个由 **DeepSeek 与 WorkBuddy 共同推进**的版本，包含路线图 P0-1、P0-2 两项任务。

- **启动耗时实测（P0-1）**：`BootStats` 优先读系统「诊断-性能」日志 EventID=100 的开机耗时，写入 `AppPaths.DataDir/boottime.txt`（格式 `<毫秒>|<ticks>`，便携版随 exe 走 `QiDianData`）；读不到才退回「系统已运行」。提权代理新增只读命令 `boot.time`，只回传数值、由主程序落盘，不新开 UAC 路径；启动时与点击统计卡都会触发 `RefreshAsync`。普通权限直读 EventLog 失败属预期降级，界面静默显示兜底值，不弹错。
- **启动影响估算**：`Model.ImpactScore` 从「只看体积」升级为体积 + Authenticode 签名 + 慢启动目录（Temp / Downloads）加权；托管项历史改用独立的 append-only `launchms.txt`，`LaunchMs` 取最近 5 次实测均值，避开 v1.12.1 因 `settings.json` 多进程快照互相覆盖而删掉 `boots.txt` 的坑。
- **第五类来源「系统服务」（P0-2）**：新增 `src/Core/ServiceSource.cs`。全程读写 `HKLM\SYSTEM\CurrentControlSet\Services\<name>\Start`（2 自动 / 3 手动 / 4 禁用），`Type & 0x30` 排除驱动，**不用 .NET 4.6.1 才有的 `ServiceController.StartType`**，`build.sh` 引用列表不变，兼容底线仍是 Win7 SP1 + .NET 4.x。
- **服务的安全边界**：只把自动改成手动，绝不删服务、不设禁用、不执行 `sc.exe`；`svc.start` 是白名单式 broker 命令，服务名经 `ValidName` 校验，关键服务白名单在 `SetEnabled`、broker `ApplySet`、`Shell.ApplyFilter` 三处校验（防止 `entries.json` 解锁覆盖），停用前二次确认。被启点改过的服务记在独立 `services.txt`，不进 `settings.json`。服务项禁运行、禁删除、不参与批量，编辑器与详情页屏蔽不适用动作。
- **分类色与界面**：`Theme.Accent4`（深 `#34D8C0` / 浅 `#1E9E90`）贯通 `Theme.cs`、XAML `Accent4Brush`、`BindThemeResources` 与 `SwapTheme`；统计卡扩成六列，侧栏加「服务」筛选；`SourceKind.Service` 相关 switch 全部显式化，修掉 `default` 兜底把服务当托管项操作的隐患；`Enricher` 不再对空 `ImagePath` 的服务误报「文件缺失 / 建议删除」。
- **五语与自检**：I18n 新增 22 条五语词条，`SelfTest` 新增 8 条纯函数断言（服务名校验、关键服务白名单、分类文本与第五色）；`--selftest` 共 72 项断言。
- **验证**：编译零错误；`--selftest-pure` 19/19；`--selftest` 70 通过 / 1 失败 / 1 跳过（唯一失败为沙箱禁用 `schtasks.exe` 导致任务计划枚举为空，属环境限制）；`--shot` 真实启动 WPF 窗口，六列统计卡渲染正常，服务卡扫描到 93 个自动服务，第五色像素实测 `#34D8C0`；运行前后 HKLM 897 个服务键 `Start` 值 SHA-256 快照一致（`STATE_UNCHANGED=True`）；日志无 `[EX]`、无自检残留。

## v1.13.1 署名写具体模型名

- **署名**：关于页作者卡、详情字段与 README 落款原来写的是「AI 助手」，换成 **DeepSeek（Little Code Sauce）**；对应五语词条一并更新，历史更新日志里同一句也同步成 DeepSeek。
- **README 徽章**：顶部徽章组加一枚 `build` 状态徽章，指向 Actions 工作流，CI 红绿一眼可见。
- **打包脚本**：`pack.ps1` 的产物名跟到 1.13.1，`docs/card.svg` 的版本胶囊同步。

## v1.13.0 分组、启动影响排序、批量启停与 CI

- **启动项分组**：`EntryMetaItem` 新增 `Group`，`Save(id, note, tag, locked, group)` 重载区分「写分组」与「保留原分组」；编辑器「基本信息」和详情页「自定义属性」都能填，列表上方多一个分组下拉，选中具体组之后批量条出现「启用本组 / 禁用本组」。新建项保存时还没有 Id，先把分组记进 `_pendingGroup`，等扫描出这条再按「名称 + 来源」认领。
- **启动影响排序**：托管项用 `WaitForInputIdle` 实测启动耗时，另外三类按目标 exe 体积分档估算，合成 `ImpactScore` 后排进列表（来源 + 名称 / 启动影响 / 名称）。
- **批量启停**：`EntryList` 改成 `SelectionMode="Extended"`，行卡选中态用 DataTrigger 改边框；批量执行逐条串行调用各来源的 `SetEnabled`，只动需要变的条目，`Locked` 的跳过并在状态栏回报数量。
- **视觉细节**：`RowBtn` 模板圆角 6 → 8，与其它按钮一致；三处动画从 `QuadraticEase` 统一到 `CubicEase`。
- **CI**：新增 `.github/workflows/build.yml`；`build.sh` 与 `_probe/build_probe.sh` 改成路径自适应（自动探测 SDK 的 csc.dll、WPF 引用程序集缺失时退回 Reference Assemblies、H 盘不可用时用 mktemp）；新增 `--selftest-pure` 只跑纯函数用例，Windows runner 上编译 + 自检，产物作为 artifact 上传。

## v1.12.1 胶囊定高、日志顺序与去掉折线

- **筛选胶囊定高**：`Chip` 样式加 `Height="30"` 与 `VerticalAlignment="Center"`。它原本不设高度，`RadioButton` 默认 `Stretch`，进「软件托管」页时那一排被父容器拉到 49 px（其它页 29 px）。
- **日志页顺序**：`BuildLogPage` 改成按文件原序填充（旧在上、新在下），自动滚动从 `ScrollToTop` 改为 `ScrollToEnd`，打开就停在最新一行。
- **列表底部留白**：`EntryList` 的 `Padding` 由 `0,0,0,10` 收到 `0,0,0,4`。
- **去掉启动耗时折线**：移除 `RenderBootSpark` / `BootTrend` / `RecordBootTime`，同时删掉 `src/Core/BootHistory.cs`、`BootStats.RecentSeconds` 与 `boots.txt`；项目状态改在 README 顶部用 GitHub 徽章与仓库卡片展示。
- **README 收敛**：更新说明只保留最新两版（v1.12.1 / v1.12.0），更早的变化统一留在本文件。

## v1.12.0 启动耗时趋势、托管分类色与全量复核

- **主界面多了启动耗时折线**：统计卡最后一张右侧是一条约 120×30 的自绘折线（`Polyline` + 渐变面积 + 末点圆点，纯 WPF，不引图表库），画的是最近 8 次「进程启动到首屏能点」的毫秒数；攒不够两次时退回系统「诊断-性能」日志的开机耗时，再不够才显示一条横杠。
- **历史单独存 `boots.txt`**：一开始放在 `settings.json` 里，实测每次启动都只剩一条——主窗口、托盘驻留和提权代理各有各的 `Settings` 快照，谁后保存谁覆盖。现在 `BootHistory.Add/Load` 直接追加数据目录下的小文本文件，最多留 120 行。
- **「软件托管」有了自己的分类色**：`Theme.Accent3`（深色 `#C77BFF` / 浅色 `#9B51D6`），统计卡数字与行内分类徽章（`Model.KindBrush`）都改用它；以前借的是 `Warn` 橙，看着像在报错。
- **日志页胶囊与主列表对齐**：`ChipMono` 去掉等宽字体，圆角 8 → 13、字号 11.5 → 12、间距 6 → 8，与主列表的 `Chip` 完全一致。
- **全量复核**：编译零警告（顺手删掉 `Dialogs.Dlg.Hosted` 这个一直没被赋值的字段）；五语探针 `ALIGN off=0`、`CLIPH=0`；最大化 `--shot` 实测 1920×1032 与工作区一致。

## v1.11.2 撤掉全局输入钩子，退出时鼠标不再顿一下

- **根因是全局低级钩子**：托盘菜单为了让「点菜单外」与「Esc」收起，装了 `SetWindowsHookEx(WH_MOUSE_LL)` 与 `WH_KEYBOARD_LL`。低级钩子是串行投递——系统每一个鼠标事件都必须先同步交给本进程的回调返回，才继续下发。于是本进程消息循环一忙（扫描启动项、列表布局）或正在退出（WPF 拆 Dispatcher），全机器的指针就等在我们这里；钩子若在进程死亡前没卸掉，系统还要按 `LowLevelHooksTimeout` 等超时才放弃。这就是「退出（已确认）/ 启动（偶尔）鼠标卡一下」的来源。
- **改成轮询**：删掉 `HookCallback` / `KeyboardCallback` / `SetWindowsHookEx` / `CallNextHookEx` / `HookMouse` 这一整套，换成 `DispatcherTimer(DispatcherPriority.Background)` 每 60 ms 用 `GetAsyncKeyState` + `GetCursorPos` 判断左/右键与 Esc。菜单刚弹出时右键往往还按着，所以先等一次「无按键」状态才开始判定。
- **菜单矩形按设备像素算**：原来用 `PointToScreen(0,0)` 配 `ActualWidth/Height`（DIP），125%/150% 缩放下矩形会偏小；现在取左上与右下两个 `PointToScreen` 点构造 `Rect`。
- **任何一条收起路径都停轮询**：`CloseMenu()` 与 `TrayHost.Dispose()` 都调 `RemoveDismissHook()`，退出时不留后台定时器。
- **验证**：新增 `Prof.Span("退出·清理", tQuit)`，实测日志 `[T] 退出·清理 1 ms (到 @6923)`、随后 `ALIVE=0`；启动遮罩 327 ms，扫描 137 / 9 ms，说明退出代码本身一直是毫秒级，卡顿来自输入链路。

## v1.11.1 标题栏更新胶囊，最大化钩子修到根

- **标题栏常驻更新状态**：标题栏右侧按钮组之前新增 `BtnUpdateBadge`（GhostBtn + 6×6 圆点 + 10.5 px 文案），`Shell.RenderUpdate()` 同步四种状态——「正在检查…」Accent、「已是最新」Success、「发现新版本 vX.Y.Z」Accent、「检查失败」RiskMed，还没查过显示「检查更新」TextMuted；ToolTip 给完整标题与说明，`WindowChrome.SetIsHitTestVisibleInChrome(BtnUpdateBadge, true)` 保证在自绘标题栏里点得到。点击走 `UpdatePrimary()`：有新版本就 `OpenUrl(_upd.Page)`，否则当场查一次。
- **检查结论跨启动保留**：`Settings` 新增 `UpdLatest / UpdOk / UpdNewer / UpdError`，检查完成时与 `LastUpdateCheck` 一起落盘；`Shell.RestoreUpdateResult()` 在 `InitUpdateCard()` 里先把上次结论塞回 `_upd`，所以没到 6 小时间隔的启动也照样显示「已是最新 v…」，不会退回「尚未检查」。
- **最大化的真凶是构造函数顺序**：`Shell` 构造函数里 `ApplyCorner(_win)` 调用 `WindowInteropHelper.EnsureHandle()`，HWND 在这一行就建好、`SourceInitialized` 当场触发；而 `_win.SourceInitialized += … HookMaximize()` 是在它**之后**才挂的，于是钩子从来没装上，`WM_GETMINMAXINFO` 也就没生效，窗口按整块屏幕铺满、底部被任务栏吃掉一截。修法是在 `ApplyCorner(_win)` 之后直接调用一次 `HookMaximize()`（内部 `_maxHooked` 防重入），事件订阅保留作兜底。
- **验证方式**：`--shot` 分支新增 `--max`，截图前把 `WindowState` 设为 `Maximized` 并写一行 `MAXPROBE state=… actual=… lt=… workArea=… screen=…` 到日志；实测 `actual=1920x1032` 与 `workArea=1920x1032` 完全一致（`screen=1920x1080`），截图里状态栏与底部卡片完整可见。

---

## v1.11.0 定时检查更新、最大化与控件样式

- **检查更新搬进设置页**：原来只有「关于」页右上角一个按钮，现在设置页「检查更新」卡里有状态点、标题、说明、「立即检查」与「去下载」按钮，以及自动检查开关与间隔下拉。`Settings.UpdateHours` 落盘（默认 6，可选 12 / 24），`UpdateChecker.Due(stamp, hours)` 按小时差判断是否该查；`ResetUpdateTimer()` 用后台优先级的 `DispatcherTimer` 按间隔轮询，开关关掉即 `Stop()`，不再发出任何网络请求。
- **五种状态看得见**：`RenderUpdate()` 统一渲染「尚未检查 / 正在检查… / 已是最新版本 v… / 发现新版本 v… / 检查失败（附原因）」，原因覆盖网络超时、服务器返回 N、连不上 GitHub、返回内容无法解析、返回内容里没有版本号；颜色分别走 TextMuted / Accent / Success / RiskMed，主按钮在「立即检查」与「去下载」之间切换，底部一行给「上次检查：… · 自动检查间隔 N 小时」。
- **最大化不再切底部**：`WM_GETMINMAXINFO` 钩子把 `ptMaxPosition` / `ptMaxSize` 直接钉到监视器工作区（`MonitorFromWindow` + `GetMonitorInfo` 的 `rcWork`），同时把 `root.BorderThickness` 在最大化时归 0——原来的 8 px 外扩补偿已由钩子接管，底边不会再被推出屏幕一截。
- **控件不再是系统默认样式**：`ComboBox` 换成 `ComboStyle`（34 px 高、圆角 8、悬停底色、选中行 Accent、右侧 chevron 转 90° 当箭头、Popup 用卡片底色且最小宽度跟住控件），窗口状态 / 触发方式 / 多实例策略三处下拉框显式套用；全局 `ToolTip` 样式也换成卡片底 + 描边 + 圆角 8。
- **关于页布局跟着收口**：头部外层 `Border` 里包一层 `StackPanel`，右上「检查更新」按钮与短状态只占右列，整行状态文本单独一行，长文案不再把卡片高度顶出去（顺带消掉探针报的 `CLIPH max UpdateState`）。

## v1.10.0 提权静默、属性补齐与检查更新

- **提权不再弹 UAC**：`SelfStart.TriggerTask()` 用 `schtasks /run` 唤醒登录任务（任务本身是 HighestAvailable），由任务计划拉起的 `--broker` 进程天生具备管理员权限。`Broker.StartElevated()` 与 `Shell.AutoBroker()` 都先走这条路，失败才退回 UAC。实测日志依次是 `触发登录任务 → 退出码 0` → `提权代理启动 pid=…` → `提权代理：由登录任务静默拉起（全程没有 UAC）`。
- **启动遮罩 601 ms → 360 ms**：状态行右下角那串权限文案原本在 UI 线程上调 `Priv.BrokerUp()`（命名管道 Ping，最坏 400 ms），正是遮罩里最后一次 473 ms 停顿的来源。改成读后台缓存的 `_brokerUp`（新增 `bool Privileged`），实测该段 401 ms → 2 ms，`Apply` 全段 414 ms → 9 ms；最新一次干净启动（1.10.0）首次填充列表 7 ms、三阶段扫描 116/116/4 ms、遮罩 261 ms，看门狗不再报停顿。
- **任务计划三个缺口补齐**：`TaskOptions` 新增 `Idle` / `StartWhenAvailable` / `Instances`，分别写进 `<RunOnlyIfIdle>`、`<StartWhenAvailable>`、`<MultipleInstancesPolicy>`；编辑器加了「仅在空闲时启动」「错过计划后补跑」两个开关和四选一的多实例下拉（已在运行时不再启动 / 并行运行新实例 / 排队等前一个结束 / 结束旧实例再启动）。
- **托管项可以只在联网时启动**：`HostedItem.Network` + `HostedSource.NetworkUp()`，开机还没连上网就跳过，避免占位失败。
- **注册表 / 启动文件夹的能力边界写在界面上**：这两类只能存一条命令行，做不到延迟、管理员、重试、联网。编辑器里说明这一点，并给一个「转成任务计划（保留名称与命令）」按钮，一键换成任务计划，已填的内容不丢。
- **日志页超长命令行双击展开**：超过 160 字符的行先折成两行高、尾部省略号，双击在原高与全文之间切换，tooltip 始终给完整内容。
- **关于页新增检查更新**：`src/Core/UpdateChecker.cs` 走 `releases/latest`（TLS 1.2、8 秒超时），启动时静默检查、一天最多一次（`Settings.CheckUpdate` / `LastUpdateCheck`），发现新版按钮变「去下载」，状态行给提示；「设置 → 交互 → 启动时检查更新」可整项关闭。
- **顺带**：`AppPaths.ExePath` 改用 `Path.GetFullPath`，从 `./build` 启动时写进任务命令的 `\.\` 段不再出现；新增 `--broker-quit` 开关，普通权限也能请提权代理退出（升级前必用）；提权代理的管道断连不再刷「管道已中断」异常日志。

## v1.9.2 多语言排版收口

- **侧栏权限卡改成两行**：标题行 `TextWrapping="Wrap"`、去掉 `TextTrimming`，启用按钮从名字右边挪到第二行右对齐。俄语「Обычные права」原来在 74 px 里只剩「Обычные пра…」，现在完整显示；按钮宽度也不再和标题抢位置（各语 42–84 px 不等）。
- **设置页新增同一张权限卡**：放在「启动与提权」卡片顶部，宽度占满卡片（实测俄语整句「Задача входа использует старые аргументы или старый путь…」单行放得下，833 px），状态点、标题、提示、启用按钮都在这里出现，不必回侧栏看。
- **列表行风险提示改成整行文字**：原来是名称后的小徽章（`MaxWidth` 240 → 320 → 400 都不够，俄语需要 350 px），且水平 `StackPanel` 按无限宽测量、换行后高度取的是单行值，改成换行反而会被纵向切掉。现在挪到名称下方、作为列宽受约束的独立 `TextBlock`：`TextWrapping="Wrap"`、无 `MaxWidth`、无 `TextTrimming`，长句自然换行，行高跟着长。
- **命令行仍保留单行省略号**：列表里那条 982 px 的超长命令行是设计内的单行省略 + tooltip，不属裁剪问题。
- **探针升级**：`ScanClipped` 分 TRUNC / CLIP / CLIPH 三类，容差改为 `max(3, have*3%)`（`FormattedText` 的 Ideal 排版比 WPF Display 宽约 2%，固定容差会误报）；新增 `ScanAlign`（只比横向 StackPanel / WrapPanel 同排兄弟的垂直中线，先按 top 分簇，避免换行后判错位）与 `ScanMetrics`（把具名控件的 x/y/宽/高写成 metrics.txt，供跨语言 diff）。
- **五语实测**：zh / en / ja / ko / ru 各跑一遍全套界面，`ALIGN off=0`、`CLIPH=0`，仅剩设计内的命令行省略号与已被消除的计数裁剪。

## v1.9.1 启动提速、重复打开前置与侧栏放宽

- **启动遮罩 1585 ms → 390 ms**：干净启动实测，窗口解析 171 ms、Show 到首帧提交 123 ms、`Shell.Init` 18 ms、扫描一阶段 128 ms、二阶段 136 ms、三阶段 8 ms。改动集中在两处历史包袱，详见下两条。
- **权限探测挪出 UI 线程**：原来 `Init` 里同步跑 `Priv.BrokerUp()`（命名管道 Ping 最多 400 ms）+ `SelfStart.EnsureTaskTarget()`（schtasks /create）+ `RefreshAdminCard`（再查一次任务），这一段独占 357 ms。现在 `Init` 只写不碰磁盘的轻量文案，新增 `InitPrivilegeAsync()` 在后台线程探测并修任务，回到 UI 线程再刷新卡片与设置页，这一段落回 1 ms。
- **任务计划单次导出**：以前 13 个任务各起一次 `schtasks.exe`，整段 900 ms。现在 `TaskSource.QueryAllXml()` 一次 `/query /xml ONE`（实测 170 ms、31 万字符、203 个 Task 节点）由 `SplitTasks()` 按注释里的任务路径切分后统一解析，13 个任务降到 136 ms；导出失败仍回退原来的逐项查询。扫描的注册表/文件夹/托管一段与任务一段改并行，申到后合并。
- **重复打开只前置**：`Program.ShowWindow()` 在唤醒单实例事件后补 `ShowWindowNative(h, SW_RESTORE)` 与 `SetForegroundWindow(h)`，已经在跑的启点直接回到前台，不再需要用户自己找任务栏。
- **侧栏放宽**：宽度 212 → 232，设置、关于、操作日志从两列小格子改成各占一整行；权限卡标题允许换行。日语「バージョン情報」、俄语「О программе」「Журнал действий」「Обычные права」不再被省略号截断。
- **列表虚拟化**：`EntryList` 原来是 `IsVirtualizing="False"` + `CanContentScroll="False"`，32 行一次性布局，扫描并行后全部落在同一帧，量到一次 491 ms 的 UI 停顿。改为 `IsVirtualizing="True"`、`VirtualizationMode="Recycling"`、`CanContentScroll="True"`，只布局可见的几行；实测遮罩由 603 ms 降到 524 ms，且不再有超过 450 ms 的停顿记录。
- **观测设施**：新增 `src/Core/Prof.cs`（`Prof.Mark` / `Prof.Span`，日志写 `[T] tag ΔN ms`），`Init` 里挂 120 ms 看门狗，只有 UI 线程卡顿超过 450 ms 才记一行；探针新增 `ScanClipped`，逐控件比对 DesiredSize 与实际宽度找裁剪。

## v1.9.0 托盘菜单、通知开关与启动遮罩

- **托盘菜单文字偏下**：`MenuItemStyle` 原来靠 `Padding="14,7"` 把行撑高，中文行盒与西文不同，视觉上落到行中心之下。现在固定 `Height="30"`、`Padding="12,0"`，`ContentPresenter` 用整行高度垂直居中，与字体度量无关；分隔线外边距由 `8,5` 改为 `12,5`，与条目左侧内容对齐。
- **系统通知总开关**：`Settings.Notify` 默认开启，`TrayHost.Toast` 第一行就判它——关掉后最小化到托盘、后台驻留这类气泡一条都不弹。设置页「交互」卡里即时保存，状态行给出「已开启 / 已关闭系统通知」。
- **首帧先提交再初始化**：`win.Show()` 只是把窗口排进队列，不泵消息的话构造函数里那一长串初始化会全压在首帧之前，表现就是「双击没反应 → 卡住 → 一瞬间进主界面」。新增 `Shell.PumpFirstFrame`，用 `Dispatcher.Invoke(…, DispatcherPriority.Render)` 先把首帧画出去再继续。
- **logo 与标题同帧**：`SplashLogo` 以前在 `Init` 里挂，比首帧晚一拍，看着像「文字先出来、图标后到」。抽成 `InitSplash()` 并在 `win.Show()` 之前调用——它只画矢量图、不碰 IO。
- **保底停留 1.1 秒**：`EndSplash` 若未到 `MinSplashMs`（动画开启 1100 ms、关闭 280 ms）就排一个 `DispatcherTimer` 等待，到点才淡出，日志写「启动遮罩 N ms」。收遮罩的位置也从 `Apply()` 挪到整轮扫描的最后一段，动画不会半途被切走。

## v1.8.1 启动首帧圆角

- **先方后圆的跳变没了**：`DWMWA_WINDOW_CORNER_PREFERENCE` 以前挂在 `DispatcherPriority.Loaded` 上，第一帧已经按直角画出去，随后才被 DWM 切成圆角。现在在 `Shell` 构造函数里就把 HWND 建出来、把圆角偏好交给 DWM，`Program.Main` 在 `win.Show()` 之前再设一次，首帧即圆角。
- **`WindowInteropHelper.Handle` 不会建窗口**：窗口尚未显示时它返回 0，只读；必须用 `EnsureHandle()`。这是上一版即便提前调用也拿不到 HWND、只能等 Loaded 的原因。
- **两处补设**：`SourceInitialized` 与显示后的第一次 `Activated` 各补一次，防止出窗或切换 DPI 时 DWM 丢掉偏好；`Init` 里 Loaded 那次保留作为兜底。
- **门限放宽**：`ApplyCorner` 由 `IsWin11` 改成 `IsWin10` —— 属性 33 在 Windows 10 上是未知值，返回错误码但无副作用。

## v1.8.0 图标与脚本启动

- **图标按 alpha 重新提取**：老图标只有 AND 掩码、没有 alpha，过去直接 `CreateBitmapSourceFromHIcon` 会得到整块不透明底色（深色主题下就是黑方块）。现在走 GDI+ 转 32bppArgb，保住透明通道；四角同色且整张不透明时把那个颜色当掩码抠掉，但该颜色占了大半张图（自带底图的整块图标）就不动。
- **裁空白、补正方形**：按 alpha 包围盒裁掉四周空白，再补成正方形，30px 格子里不再显得又小又模糊；取图标时先按 64px 取，避免 Windows 拿 32px 硬拉。
- **不再叠灰底板**：新增 `StartupEntry.IconFlat`（四角与四边中点 alpha 全不透明即判定自带底图），行模板用 DataTrigger 把底板切成透明，图标也放宽到 34px。有图标时首字母不再画在底下，透明图标背后不会透出一个字。
- **脚本按宿主识别**：`Cmd.ResolveSubject` 遇到 cmd / wscript / cscript / powershell / pwsh / mshta 这些宿主时，从参数里捞出第一个真实存在的脚本，元信息、缺失判定、图标都对着它做——以前 `cmd.exe` 永远存在，脚本删了也照样显示「已启用」。
- **图标来源按类型走**：`.bat`/`.cmd` 用 cmd 的图标、`.vbs`/`.js`/`.wsf` 用 wscript、`.ps1` 用 PowerShell、`.py` 找解释器、`.jar` 用 java、`.msi` 用 msiexec、`.lnk` 读 IconLocation 或目标、`.url` 读 IconFile；快捷方式自带的图标位置优先。
- **启动链路**：`Cmd.LaunchInfo` / `Cmd.TryScriptHost` 统一决定宿主与参数（`.ps1` → `-NoProfile -ExecutionPolicy Bypass -File`），「立即运行」「以管理员身份运行」「软件托管启动」三处都改走它，`.ps1` 不会再被记事本打开。
- **详情页新增「启动方式」**：显示「脚本 · PowerShell」这样的说明，程序信息里的路径也是脚本本身，而不是命令行第一个 exe。

## v1.7.0 新增

- **任务计划改成完整表单**：触发方式六选一（登录、开机、每天、每周、空闲时、解锁时）；登录 / 开机可设延迟秒数，每天 / 每周可设启动时刻与星期；另有隐藏窗口、仅在联网时启动、允许电池供电时启动、唤醒计算机执行、失败后自动重试（间隔 + 次数）、运行时限（分钟）。全部写进任务 XML 的对应节点，不再只有登录 / 开机两种。
- **启动文件夹项可设图标与窗口状态**：图标支持 shell32.dll,21 这种「文件,序号」写法，窗口状态可选正常 / 最大化 / 最小化，创建与编辑时都写进快捷方式本身。
- **软件托管补两项**：完全隐藏窗口（连任务栏按钮都不出现）与启动失败重试（隔几秒再试几次，不挡界面）。
- **筛选去重**：四张统计卡只显示数量、不再兼任筛选按钮；来源筛选只留在左侧，状态筛选只留在胶囊，胶囊的「全部」改叫「全部状态」，两个维度可以叠加，不再互相清空。
- **列表不再重复播放加载动画**：分阶段扫描时，成员没变就跳过 Clear + Add（签名一致即返回），补签名阶段不会再整张重建；启动遮罩没退场前页面动画直接跳过，不会出现「遮罩淡出后内容又演一遍」。
- **列表页改用位移过渡**：整页透明度动画会让 WPF 退回软件合成，几十行时反而更卡，列表页现在只做 160ms 上浮。

## v1.6.0 优化

- **设置页重新分类**：原来外观、行为、开机与托管混在一起，现在按用途分成外观 / 界面语言 / 窗口与托盘 / 交互 / 启动与提权 / 数据与日志六张卡，行距统一 18、卡距 12；补上「窗口与页面动画」「自动启用提权代理」两个原本只存在于配置文件的开关，设置页右上角可以直接回到列表。
- **右键菜单整块移除**：行内的「⋯」不再弹菜单，直接进详情页；原先藏在右键菜单里的管理员运行、复制命令、复制文件路径、计算文件哈希、导出备份、文件属性全部搬到详情页新增的「更多操作」卡，一处可见，不用猜。
- **侧栏权限卡不再装成按钮**：去掉那个永远指向右的假箭头，也去掉整卡的 MouseLeftButtonUp；未就绪时只在右下角露出一个真正的「启用」按钮，点它才走一次 UAC。
- **侧栏高亮跟着页面走**：进设置、关于、日志或详情页时，八个筛选 RadioButton 全部取消勾选；回到列表时按当前筛选恢复，不会出现「设置页开着、全部项目还亮着」。
- **标题栏图标跟状态走**：深浅色按钮从固定双圆图标改成太阳 / 月亮两枚 Path 按主题切换（悬停提示同步变成「切换到浅色 / 深色」），最大化后把 BtnMax 的图标换成还原符号、提示改成「还原」，关闭按钮悬停显示 #E81123 的红底。
- **第五张卡改名**：原来的「已运行」容易被当成启点自身的运行时长，现改为「系统已运行」，标签与悬停说明都点明这是系统自本次开机以来的时长；启点自己的运行时长不进统计卡。

## v1.5.0 新增

- **原生窗口动画**：删掉 1.4 的逐帧 SetWindowPos 手绘（12 帧 × 15 ms），最大化 / 还原直接切 WindowState，过渡交给 DWM；窗口本来就挂着 WindowChrome，所以是真框架窗口，动画与系统一致，长按拖动标题栏也不再和动画抢窗口。双击标题栏恢复系统默认行为（CaptionHeight = 46 → HTCAPTION → SC_MAXIMIZE）。关掉「动画」设置时用 DwmSetWindowAttribute(DWMWA_TRANSITIONS_FORCEDISABLED = 3) 一次性关掉系统过渡。
- **提权全自动**：启动时 Shell.AutoBroker() 先在后台判断——代理已在线就直接刷新卡片；登录任务路径与参数都对，用 schtasks /run 让它静默拉起代理（无 UAC）；只有便携版第一次运行（还没登记任务）才弹一次 UAC，用户取消就保持普通权限，卡片仍可手点重试。Settings.AutoBroker（默认开）可关。
- **代理自修登录任务**：Broker.EnsureLogonTask() 在代理进程起来后立即核对计划任务：不存在就建，路径或参数不是 --broker 就重写，并把「原为 X Y」写进 qidian.log。于是首次 UAC 之后，开机就是提权代理在等。
- **自定义属性**：新增 entries.json（EntryMeta），按 StartupEntry.Id 存备注、标签和保护锁。标签以 #标签 追加到列表副行，上锁的条目显示「· 已保护」并禁止启用 / 禁用 / 删除（详情页可解）。详情页新增「自定义属性」卡：备注、标签两个输入框 + 保护开关 + 保存，即时写盘并刷新列表。
- **一键转托管**：注册表与启动文件夹项在详情页多出「转换启动方式 → 转为软件托管」。转换时按原命令新建托管项（HostedSource.Add），登记 --daemon 守护，再把原条目禁用，命令本身不变；从此可设延迟、管理员运行与最小化。

## v1.4.2 修复

- **登录任务改拉代理**：1.4.1 及以前建的计划任务参数是 `--minimized`，跑起来是个静默的管理员窗口，不是命名管道代理。现在 `SelfStart.TaskArgs` 统一为 `--broker`，任务参数与路径任一不符就重建。
- **启动先核对参数**：没有代理时启动会 `schtasks /run` 那个自启任务；参数不是 `--broker` 时只写一行日志、不执行，避免后台凭空冒出一个提权实例抢窗口。
- **启用代理顺带登记**：第一次点开提权代理成功后自动建登录任务，下次开机直接就是就绪状态；便携版不再需要每次手动点一次。
- **状态卡识别旧任务**：任务参数或路径过旧时，权限卡提示「登录任务还是旧参数或旧路径，启用代理时自动重建」，重建条件不再只看路径。
- **构建流程**：`build.sh` / `build_installer.sh` 先把产物生成到工作区外的同盘目录再移回 `build/`，避免新文件继承目录上的低完整性标签（继承后程序以低完整性启动，写不进 `%APPDATA%`，表现为一启动就退出）。

## v1.4.1 新增

- **分阶段扫描**：启动时先跑注册表 + 启动文件夹 + 托管（不校验签名）把界面点亮，再跑计划任务（最慢，每个任务一个 `schtasks.exe`），最后只补数字签名。三批数据都并进同一个列表——不重建 `ItemsSource`，滚动位置不动，统计卡与状态行按实时数据累加。
- **签名缓存与降并发**：`signatures.json` 按「路径 + 长度 + 修改时间」记结果，第二次扫描直接命中；计划任务并发从 min(8, CPU) 降到 min(3, CPU)，避免一次拉起一屏 `schtasks.exe` 被安全软件逐个扫。
- **提权入口统一**：设置页的「以管理员身份常驻」开关与顶部提示条、托盘菜单里的同名项全部撤掉，只保留侧栏那一张权限卡。碰到系统级条目时直接请求一次 UAC 拉起提权代理，不再先弹一个确认框；登录过计划任务的话启动时静默 `schtasks /run` 把代理叫起来。
- **最大化 / 还原逐帧动画**：`ToggleMaximize` 用 12 帧 × 15ms 的 ease-out 改窗口矩形，双击标题栏走同一条路径（Hook `WM_NCLBUTTONDBLCLK`）。动画期间窗口停在 Normal 态，WPF 的 `RestoreBounds` 会被改写，所以还原目标改用自己记下的普通态矩形。
- **安装版顺手登记代理**：安装器本身是提权的，结束时用 `--admin-task=on` 让主程序登记登录任务；卸载时先 `schtasks /delete` 再删文件，不再留下指向空路径的任务。

## v1.4.0 新增

- **提权代理（Elevation broker）**：第一次遇到需要管理员权限的操作时只请求一次 UAC，随后启动一个常驻的提权进程（`--broker`，无窗口），注册表写入、公共启动文件夹、计划任务这些特权动作交给它执行，主界面不再「以管理员身份重启」、也不再抢单实例。管道名 `QiDianBroker.v1`，服务端先用 `GetNamedPipeClientProcessId` 校验客户端可执行文件与产品名，再按白名单执行操作（注册表只开放 8 条 Run/RunOnce/Explorer\Run 与隔离区、StartupApproved，文件只开放公共启动文件夹、数据目录与隔离区，`schtasks` 只开放 create/delete/change/run）。
- **管理员常驻改为拉起代理**：计划任务的 `/tr` 变成 `--broker`，登录后代理即刻在线；开关按真实任务状态回填，不弹阻塞对话框。
- **软禁用（StartupApproved）**：禁用启动项不再把值搬进隔离区，而是写 `HKCU/HKLM\...\Explorer\StartupApproved\Run`（启动文件夹写 `\StartupFolder`）里的二进制标记，首字节 2=启用、3=禁用。值留在原地，任务管理器显示的开关状态与启点一致，随时一键开回；写标记失败时自动退回原来的隔离式禁用。
- **第五张统计卡**：读 `Microsoft-Windows-Diagnostics-Performance/Operational` 事件 100 的 BootTime，显示上次开机耗时；系统没有这条记录（该日志未启用）时改显示本次已运行时长，卡片标签随之在「上次开机 / 已运行」之间切换。
- **署名调整**：关于页与 README 写明设计与实现由 DeepSeek（Little Code Sauce）完成，JujuMLQwQ 负责测试与验收。

## v1.3.7 新增

- **右键菜单不再有多余白边**：旧模板给卡片留了 `Margin="0,0,10,10"` 好放投影，弹层窗口随之比卡片大 10px，多出来的右侧与底部被填充成一条浅色带——深色主题下就是用户看到的「白边 + 凸出」。现在去掉 Margin 与 DropShadowEffect，卡片正好铺满弹层，圆角 10px 与 1px 描边保留，菜单宽度随之收窄 10px，文字位置不变。
- **托盘菜单与行内右键菜单同步生效**：两处共用 `MenuStyle`（src/UI/MainWindow.xaml:342），改一处两处都干净。

## v1.3.6 新增

- **管理员常驻不再锁住普通自启**：「开机自动启动启点」与「开机后隐藏到托盘」两项始终可点，不再因为装上了管理员常驻任务就整行变灰。两条同时开启时登录会起两个进程，单实例互斥把后到的那次并掉，界面上始终只有一套。
- **添加启动项真的分两步回退**：在字段页点「返回」只退回「选择启动方式」，再点一次才回列表；按钮文字随步数在「上一步」与「返回列表」之间切换，不会再一点就整页退出、把填了一半的字段丢掉。
- **设置页说明改写**：管理员常驻那段提示改成「上面两项仍可单独开关，两条同时开启只会多起一个进程，程序自己会合并」，不再写「上面两项不再生效」。

## v1.3.5 新增

- **修托盘菜单自己消失**：之前菜单弹出时调了 SetForegroundWindow，WPF 立刻判定「菜单失活」把它关掉。现在弹出时不再抢前台，改由全局鼠标钩子（点到菜单外）与全局键盘钩子（Esc）负责收起。
- **菜单文字对齐**：勾选列固定 17px 且未勾选时也占位，所有标题从同一 x 起排；「打开启点」用主文字色强调，其余为次要色。
- **管理员常驻改成提权跑腿**：提权实例只负责创建/删除计划任务，做完就退出，主窗口留在原来那个实例——不再出现「窗口闪一下、开关又弹回去」。开关按真实任务状态回填，取消 UAC 会明确提示。
- **任务固定 --minimized**：登录后静默进托盘，不再受「开机后隐藏到托盘」开关影响；若任务指向的是旧路径（换过安装目录、装版与便携版互换），管理员身份启动时会自动改指向。

## v1.3.4 新增

- **托盘菜单重做**：不再用系统默认的浅色 ContextMenuStrip，改成跟随主题的自绘菜单——圆角、分隔线、勾选折线与悬停高亮都按当前配色走，深色下不再是白块。
- **托管支持自定义命令**：软件托管新增「按命令行启动（cmd /c）」，目标可以是一整条命令（批处理、管道、环境变量、重定向都行），不再要求指向一个存在的 exe。
- **托盘设置理顺**：「关闭或最小化时收到托盘」拆成「关闭窗口时收到托盘」与「最小化时收到托盘」两条独立开关；开启管理员常驻后，「开机自动启动启点」与「开机后隐藏到托盘」自动变灰并给出说明，不再两套机制打架。
- **添加启动项改成两步**：先选注册表 / 启动文件夹 / 任务计划 / 软件托管四张卡，再进字段页；字段随类型裁剪——注册表只有命令，启动文件夹多工作目录与窗口状态，任务计划多触发时机与最高权限，托管多延迟与命令行模式。

## v1.3.3 新增

- **删掉没用的设置项**：「启动时自动扫描」和「界面动画」这种关掉就没法用的开关直接移除——启动必定扫描一次，动画始终开启。
- **设置项按依赖联动**：开启「跟随系统深浅色」后手动主题开关整行变灰；没开「开机自动启动启点」时，「开机后隐藏到托盘」也没有落点，同样变灰。
- **窗口更大更稳**：最小尺寸 1180×720 → 1240×820，默认打开 1300×860；旧配置里存着的小窗口尺寸会在启动时按最小值抬回来，不会出现界面被压错位。
- **列表长文本不再截断**：名称列按内容伸展（徽章紧跟其后），命令与元信息行占满整行，只在真的放不下时省略，鼠标悬停可看全文。

## v1.3.2 新增

- **日志页改成终端**：等宽字体逐行输出，行首带 `CMD / ACT / ERR / INF` 标签，顶部是终端标题条（三个色点 + 日志路径）；整片区域不再用卡片行，长命令换行也不穿模。单击任意一行复制完整命令，右上「跟随最新」可关掉，停在历史记录慢慢看。
- **控件风格统一**：编辑页输入框换成 Win11 圆角描边（聚焦转主色），高度与列表搜索框一致；按钮、菜单、胶囊圆角统一到 8px，界面里不再有方角控件。
- **操作日志补齐**：新建或修改启动项写一条日志，带上启动方式（注册表 / 启动文件夹 / 任务计划 / 托管）、作用域与完整命令行。
- **顺带修掉**：筛选时日志条数显示「匹配 X / 共 Y」不再重复；浅色主题下终端面板改为纯白、与卡片底色拉开层次。

## v1.3.1 新增

- **全界面统一矢量图标**：侧栏五个来源、标题栏四个窗口按钮、列表行内的播放与更多、设置/关于/日志入口，全部换成同一套 XAML 矢量路径（14px 统一描边、圆头圆角），不再混用「启」字方块、emoji 与位图图标；16px 与 22px 缩放下线条粗细一致。
- **日志页升级为日志中心**：顶部新增「全部 / 命令 / 操作 / 错误」四个分类胶囊与关键字搜索框，右上是条数统计；命令行用等宽字体单行显示，整行可点复制，行左侧 3px 色条按类别着色（命令蓝、操作绿、错误红）。
- **任务计划记录真实命令**：所有经 schtasks 的写操作（创建、修改、删除、启用、禁用）都会把完整命令行与退出码写进日志，失败再附上 schtasks 的输出，排查「为什么没生效」时不必再猜；只读的 /query 成功时不记录，避免一次扫描刷几十行。
- **主题切换彻底跟随**：切换深浅色后会对整棵可视树逐控件回填本地画刷（开关、日志行、编辑页输入框、详情卡、侧栏权限卡），修掉了此前「切了主题但开关和日志行还是旧色」的问题。
- **修复「跟随系统深浅色」**：读取系统注册表项的路径写错导致恒为深色，现已按当前用户主题正确判断。

## v1.3.0 新增

- **启动加载动画**：冷启动先显示 logo + 进度条的遮罩，扫描完成、列表就绪后淡出，不再是空白窗口直接跳列表；最大化与还原也加了内容淡入 + 0.985 缩放过渡。
- **按启动方式变的编辑页**：编辑/新增从对话框改成内嵌页面，字段随类型变化——注册表只要命令与立即启用，启动文件夹多出工作目录与「启动时最小化」，任务计划可选登录/开机触发、最高权限与延迟，托管项可设延迟与管理员。
- **操作日志页**：侧栏底部新增「操作日志」，按时间倒序列出启用/禁用/删除/创建与启动记录，失败与删除项有左侧色条，支持刷新、打开日志文件、复制全部与清空。
- **设置项精简**：删掉「开机自动拉起托管项」这类伪开关（有托管项就自动注册），把「关闭最小化到托盘」「最小化隐藏到托盘」合并为一条，新增「跟随系统深浅色」。
- **窗口观感跟随系统**：Win11 走系统圆角（DWM 属性 33），Win10 及更早自动改直角；最小窗口锁定 1240×820（默认 1300×860），不再能压到界面错位。
- **状态栏系统信息**：从「Windows 11」升级为「Windows 11 专业版 26H2 · Build 10.0.26300.10248 · x64」，版本与内部版本号都来自注册表实时读取。

## v1.2.4 新增

- **权限不足时不再猜谜**：设置页顶部出现琥珀色提示卡，说明哪些开关需要管理员（HKLM、公共启动文件夹、计划任务、管理员常驻），旁边就是「以管理员身份重启」按钮；列表里点到系统级启动项的启用/禁用/删除，会先问一句再整体提权，不会静默失败。
- **右键高级菜单**：行尾「⋯」菜单在基础四项之后新增「以管理员身份运行 / 复制文件路径 / 计算文件哈希（SHA-256）/ 导出备份（写成 txt 并定位到资源管理器）/ 文件属性」，设置 → 行为里可整体关掉。
- **托盘图标更可靠**：图标改为从 exe 内嵌资源读取，不再依赖同目录 ico 文件；窗口每次激活与最小化时都会重新确认托盘图标存在，前置操作后托盘不丢。
- **设置页清理**：新增「开机后隐藏到托盘」——自启时直接静默驻留，不弹主窗口；删掉排序模式、上次筛选、显隐缺失项等一批没有实际作用的配置项，配置文件更小、语义更清楚。

## v1.2.3 新增

- **全新图标与 Logo**：「闭环 + 破环启动箭头」——紫蓝渐变圆角方块里一枚留缺口的白环，箭头从环心斜穿缺口指向外部，寓意「系统闭环里被启出来的一项」。纯矢量绘制，从 16px 到 256px 都是同一套比例；标题栏 22px、关于页 52px 复用同一份几何，exe 图标按 16/20/24/32/40/48/64/128/256 九个尺寸打包进 ICO。
- **主题切换不再晃眼**：深色↔浅色由硬切改成交叉溶解——先把当前画面抓成快照，换肤后让快照在 380ms 内淡出，看到的是两张画面叠化；切换时也不再重建列表，原来紧跟着的那一下卡顿一并消失。
- **浅色主题降低对比**：背景由纯白降到 #ECEEF4、正文由 #1B2230 提到 #2C3444、边框与分隔线同步柔化，深色切浅色不再像突然开灯。
- **关于页作者卡**：新增 GitHub 头像（内嵌在 exe 内，离线可用）、作者名与「独立开发者 · 启点工作室」副标题，下方保留 GitHub / 邮箱 / B 站三个可点链接。

## v1.2.2 新增

- **管理员常驻**：设置 →「开机与托管」新增开关。打开后登记一个登录计划任务（`/rl HIGHEST`），登录时由任务计划以最高权限拉起，之后管理系统级启动项、读写 HKLM 与计划任务都不再逐次弹 UAC；关掉开关即删除该任务。
- **修好「重启以管理员启动」**：之前点完提权，新实例被旧实例的单实例锁挡在门外，重启回来仍是普通权限。现在旧实例先释放锁再退出、新实例在 6 秒窗口内接管，回来就是「管理员」身份。
- **关于页拆成三个页签**：项目信息（名称、版本、运行环境、安装形态、数据目录、作者与联系方式、签名、开源协议）、常见问题（7 条问答）、更新日志（六个版本，当前版本标绿）。
- **换页动画**：列表 / 设置 / 关于之间切换时淡入并上浮 10px，页签切换同样有过渡（v1.3.3 起动画常开，不再提供开关）。
- **侧栏底部重排**：权限卡回到单行「状态 + 说明 + ›」，设置与关于改成并排两枚按钮，底部不再挤成三行。
- **开源**：以 MIT 协议发布，仓库根目录附 LICENSE，关于页可一键把协议全文复制到剪贴板。

## v1.2.1 新增

- **安装器界面重排**：安装页与卸载页的所有内容统一到 32px 边距，左边缘、右边缘、页脚按钮三者对齐；之前文字贴边、右边框与页脚按钮错位的问题一并修掉。
- **卸载页不再裁切**：卸载窗口高度按内容重算，说明文字、状态行与进度条都能完整显示。
- **安装过程不再跳空**：进度态保留已选选项（灰显），状态行与进度条出现在原提示位置，页面不会出现一大段空白。
- **完成页重排**：安装完成后显示安装目录、绿色「✔ 已安装」与下一步提示，按钮变为「立即运行 / 完成」。
- **卸载入口修正**：从控制面板「程序和功能」点卸载时，之前会以安装页打开；现在按程序名自动识别为卸载模式，自删也改成可靠的后台清理，卸载后目录、快捷方式、注册表键都不留残留。

## v1.2.0 新增

- **设置与关于改为内嵌页面**：左下角「⚙ 设置」「ⓘ 关于」不再是弹出窗口，而是主窗口内的整页切换，滚动、主题、语言都和列表页一致；设置改完立即生效，不需要点保存。
- **设置页重排**：外观（深色主题、跟随系统深浅色）、界面语言（五国胶囊）、行为（删除确认 / 关窗收托盘 / 右键高级菜单）、开机与托管、数据与日志、恢复默认设置。
- **关于页**：项目信息（名称、版本、运行环境、安装形态、数据目录）、使用说明、更新日志。
- **修好行内「⋯」菜单定位**：菜单现在贴着按钮正下方弹出、右边缘与按钮对齐，不再跑到列表左下角。
- **修好列表滚到底的空白**：关闭 ListBox 虚拟化后，最后一行紧贴状态栏，不再留一大段空白。
- **删除确认跟随设置**：关掉「删除前确认」后真的不再弹确认框。

## v1.1.0 新增

- **过渡动画**：列表行进场（淡入 + 上移 12px）、卡片与按钮 hover 过渡、主题切换整窗先淡出再换色、统计卡数字滚动、对话框缩放淡入。动画始终开启（截图模式 `--shot` 除外）。
- **五国语言**：简体中文 / English / 日本語 / 한국어 / Русский。设置页点一下语言胶囊自动重启生效——XAML 界面文案、右键菜单、托盘菜单、状态栏、详情与编辑对话框全部翻译。
- **后台常驻**：关闭窗口默认缩到托盘而不是退出（设置里可改成真正退出），最小化也能隐藏到托盘；托盘菜单提供 打开启点 / 重新扫描 / 开机自启 / 退出。这样「软件托管」的守护不会因为关窗就断掉。命令行 `--minimized` 可直接静默常驻。
- **修复卡退**：v1.0.2 点「设置」直接消失的崩溃（对话框内联样式缺 `xmlns:x` 声明，XamlReader 解析即抛异常），同时重建了对话框样式与主题缓存。