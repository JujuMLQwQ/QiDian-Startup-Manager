# 增量 PRD · v1.25.8 —— 启点 · 启动管理器 / QiDian Startup Manager

> 文档性质：**增量 PRD + 可验收标准（AC）**，面向架构师 / 开发 / QA。
> 基线：git HEAD `6607f20`（v1.25.7 已发版，工作区干净），快照 `H:/Core/_pre_v1257`。
> 目标版本：**v1.25.8**。
> 本文件为产品侧产出，**不改任何产品源码**；文中「行号」均以 `6607f20` 为准。
> 共同推进：**DeepSeek 与 WorkBuddy**。

---

## 0. 一页速览（TL;DR）

| # | 用户原话 | 现状定性 | 建议方案 | AC 条数 |
|---|---|---|---|---|
| ① | 窗口最小尺寸感觉还可以继续加宽那么一点 | 1300×860 是 `MinWidth/MinHeight`；加宽不是改一个 XAML 属性，而是 **5 处数值联动 + 三层尺寸防线 + 工作区夹取** | 1300 → **1360** DIP（+60 / +4.6%），高度 860 不变；同步 5 处常量，走既有 `geom` 专项验三层 | **8** |
| ② | 浅色主题不好看，有的地方不显眼，完全和白色背景融合 | **可量化的对比度塌陷**：`CardHover/Bg` CR=**1.011**（几乎同色），`Border/Card`=1.243，`TextMuted/Card`=**2.544**（低于 WCAG AA 4.5） | 只改 `Theme.Apply(false)` 的一支画刷 hex（18 支集合/顺序不变），按 Fluent Light 分层重设 10 个画刷并给出量化下限 | **8** |
| ③ | 列表点击对应卡片也能进详情页，只能点小箭头好麻烦 | `card` Border 无任何输入绑定，唯一入口是 `CmdDetails` 小箭头；已有 `list.MouseDoubleClick` 与 `SelectionMode=Extended` 多选 | **单击卡片主体进详情** + 修饰键/多选态/操作区三重保护 + 与双击去重；hover 手型与箭头变化；保留小箭头 | **9** |
| ④ | 软件内的输入框输入内容进去都被挡完了 | 灰盒实测量到 **`PART_ContentHost` 视口只有 18 DIP**，而行盒 16.50（雅黑 @12.5）~17.29（Segoe UI @13）→ 余量 ≤1.5 DIP；叠加浅色下输入框描边/底色近乎不可见 | 收窄垂直 Padding（`9,7→9,2`、`10,8→10,4`）把视口抬到 ≥24 DIP（建议 28），不改固定高度与圆角语义；与 ② 共用色值 | **9**（含 1 条复现门槛） |

**合计 34 条 AC。** 三项需要先拍板：**最小宽度具体数值、浅色色值方向、③ 单击 vs 双击取舍**（见 §7）。

---

## 1. 需求背景与用户原话逐条映射

用户本轮给出 4 项「优化」，措辞全部为主观感受（「感觉还可以」「感觉不好看」「好麻烦」「被挡完了」）。PRD 的首要职责是把主观描述转成**可量化、可复现、可回归**的工程判据。

| 原话（逐字） | 需求类型 | 转译后的工程命题 | 归属 |
|---|---|---|---|
| `1.窗口最小尺寸感觉还可以继续加宽那么一点` | 数值调整 + 视觉平衡 | 在保持三层尺寸防线、DPI 换算、小工作区夹取、持久化恢复的前提下，把最小/默认宽度从 1300 提高一个「一点」的量级；不得引入新裁切 | P0-A |
| `2.浅色主题感觉不好看，有的地方不显眼，感觉完全和白色背景融合了一样，优化一下` | 视觉设计判断 | 浅色画刷的结构对比度不足（hover/选中/描边/次要文字/状态胶囊/输入框边框）；以 WCAG 与 Fluent Light 分层为参照，给出可测的 CR / ΔY 下限 | P0-B |
| `3.列表点击对应卡片也能进详情页，目前只能点右边的小箭头进去好麻烦` | 功能增量 + 交互缺陷 | 扩大进详情页的命中区到整行卡片；同时必须不破坏多选、批量、双击、按钮、页面动画 | P0-C |
| `4.软件内的输入框输入内容进去都被挡完了。。。` | 交互缺陷（疑似裁切/遮挡） | 输入框内容视口不足 + 浅色下边框/底色不可辨；需真实输入复现后定性，覆盖全部 TextBox、七语字形、IME、粘贴长文本 | P0-D |

**产品目标（3 个正交目标）**
1. **看得清**：浅色主题下所有界面层级、状态与输入控件具备可量化的最小对比度，深色主题零回归。
2. **点得到**：进详情页的路径从「唯一小箭头」变成「整行可点」，且多选/批量/双击等既有能力零回归。
3. **写得进**：任意语言、任意输入方式（键盘 / IME / 粘贴）在任意输入框内都不被垂直裁切，且输入框边界可见。

---

## 2. 证据、量测口径与核查边界

QA 与架构师可直接复跑的只读证据（都在 `H:/Core/_out/qd1258_pm/`，**非产品目录**）：

| 证据 | 内容 | 用途 |
|---|---|---|
| `contrast.py` / 本文 §3.2 表 | 现有浅色 18 支画刷的 WCAG 相对亮度 Y、两两 CR 与 ΔY；深色对照 | ② 的量化基线 |
| `candidate.py` / 本文 §3.2 表 | 建议浅色画刷的同一组指标 | ② 的验收目标 |
| `fontmetrics.py` | 直接读 `C:\Windows\Fonts\msyh.ttc` / `segoeui.ttf` 的 `head`/`hhea` 表算行盒：`msyh` line/em=1.3198 → @12.5 = **16.50 DIP**、@13 = 17.16；`segoeui` 1.3301 → @12.5 = **16.63**、@13 = 17.29 | ④ 的视口下限依据 |
| `_out/qd1257/qa/gray/zh-CN/metrics.txt` | v1.25.7 真实灰盒逐元素几何：`M editor_task bd Border 267 494 973 34` 与 `M editor_task PART_ContentHost ScrollViewer 277 502 953 18` | ④ 的真实复现数据（18 DIP 视口） |
| `_out/qd1257/qa/gray/zh-CN/page_theme.png` / `page_editor_task.png` | 浅色态真实截图（`zh-CN.log:203 theme to dark=False`，此后所有页均为浅色） | ② 的视觉举证 |
| `_out/qd1258_pm_field_zoom.png` | 用 ffmpeg 对 `page_editor_task.png` 裁 `crop=1020:180:250:290` 后 2× 放大，可见 FieldBox 为 34 DIP 无边框浅色条 | ② 与 ④ 的交叠证据 |
| Windows 11 Fluent / VS 主题色 token（Microsoft Learn） | 浅色 `CardBackgroundFillDefault=#B2FFFFFF`、`CardStrokeDefaultSolid=#FFEBEBEB`/`#FFDADADA`、Fluent neutral `Background2=#F3F3F3` / `Background1=#FFFFFF`；WCAG 2.0 AA 正文 **4.5:1**、WCAG 2.1 UI 组件/输入框边框 **3:1** | ② 的规范参照 |
| Autoruns / 任务管理器（Microsoft Learn「公用程式焦點 Autoruns」等） | 密集启动项列表的既有惯例：单击选中、**双击**打开目录/属性、右键菜单出更多选项 | ③ 的取舍参照 |

**核查边界（如实标注）**：本轮为产品侧只读核查，做了源码逐行核实、既有灰盒截图/几何量测的像素级复核、字体表与对比度纯计算。**未能做 GUI 真实键盘/IME 输入注入复现**：拟用于真实渲染输入框并打印 `ScrollViewer.ExtentHeight` 的独立 C# 核查探针（`_out/qd1258_pm/PmFieldProbe.cs`，未编译、未执行）被沙箱策略拒绝编译，`Add-Type` 亦被拒绝。因此 ④ 的**问题定性是「强证据 + 规范推导」，不是真机输入复现**，AC-4.0 把真机/隔离 Probe 输入复现列为开工门槛，请 QA 先补复现单再实现。

---

## 3. 逐项需求：现状核实、定性、方案与 AC

### 3.1 ① 窗口最小尺寸加宽

#### 现状核实结论（源码）

| 位置 | 事实 |
|---|---|
| `src/UI/MainWindow.xaml:4,8` | `Width="1300" Height="860"` / `MinWidth="1300" MinHeight="860"`；`WindowStyle=None`、`ResizeMode=CanResize`、`SnapsToDevicePixels=True`、`UseLayoutRounding=True` |
| `src/UI/Shell.cs:437-452` `MinTrackPx()` | 把 `_win.MinWidth/MinHeight`（DIP）乘 `PresentationSource.CompositionTarget.TransformToDevice` 得物理像素（`Math.Ceiling`）；异常兜底 `mw<900 → 1300`（`:448`）、`mh<600 → 860`（`:449`） |
| `src/UI/Shell.cs:499-518` `MaxWndProc` | `WM_GETMINMAXINFO=0x0024` 写 `ptMinTrackSize`（取 `Math.Max`），**不吞消息**（`return IntPtr.Zero`，`handled` 不置 true），让 WPF 自己再写一遍取较大值；同时写 `ptMaxPosition/ptMaxSize` 为物理工作区 |
| `src/UI/Shell.cs:470-495` | `WM_SIZING` 第二道防线：拖左/上边时改 `Left/Top` 防漂移 |
| `src/UI/Shell.cs:80-92` | 第三道防线：`SizeChanged` 里 `ActualWidth<MinWidth-1` 时 WPF 层拉回 |
| `src/UI/Shell.cs:644-657` `ApplyWindowChrome()` | **动态覆盖** `_win.MinWidth/MinHeight`：初值 `double minW=1300,minH=860`（`:647`），`Math.Min(minW, wa.Width-40)`、`Math.Max(900,…)`（下限 900/600） |
| `src/Program.cs:208-209` | 持久化恢复 `win.Width=Math.Max(st.WindowW, win.MinWidth)`，发生在 `Shell.Init()→ApplyWindowChrome()` **之前** |
| `src/UI/Shell.cs:581-615` `CenterOnScreen()` | 用 HWND 所在显示器**物理工作区** + `SetWindowPos` 钉位，`Math.Max(0,…)` 保证非负 |
| `_probe/PageProbe.cs:66` | `_win.Width=1300; _win.Height=860;` —— 探针把宽度写死，灰盒 40 页截图恒为 **1300×860** |

**结论：加宽必须同步 5 处数值**（XAML 的 Width/MinWidth、`MinTrackPx` 兜底、`ApplyWindowChrome` 初值、`PageProbe` 截图宽度），否则 `geom` 专项、`WM_GETMINMAXINFO` 与灰盒证据会互相打架。

#### 问题定性
「加宽那么一点」是**空间余量**诉求，不是修 Bug。1300 时侧栏 232 DIP、RootBorder 1px×2，内容区约 1066 DIP；`PageList` 实测 `x=251 w=1030`（`metrics.txt`）。列表行 `Grid.Column=1` 的名称列 `MaxWidth=560`，右侧操作区为 `Auto`（状态胶囊 + 3 枚 `RowBtn`），德/俄长文案与徽章叠加时最容易互相挤。加宽的价值全部落在内容区。

#### 建议方案（需主理人拍板数值）
**1300 → 1360 DIP（+60，+4.6%），Height 860 不变。**
依据：
- 内容区 1066 → 1126（`PageList` 1030 → 1090），约等于多出一枚状态胶囊的宽度，符合「那么一点」；
- 1360 在 1440 宽工作区下 `wa.Width-40=1400 > 1360`，可完整生效；在 1366 宽屏被 `ApplyWindowChrome` 夹到 1326，仍安全；
- 不改变 232 侧栏、46 标题栏、30 状态栏、`MaxWidth=560` 等任何局部约束，七语文案只是「更松」而非重排；
- 保持 `Height=860`、`MinHeight=860`，把变更面压到一维。

备选决策矩阵（供拍板）：

| 目标值 | 增量 | 1440×900 工作区 | 1366×768 工作区（`wa-40`） | 评价 |
|---|---|---|---|---|
| **1360（推荐）** | +60 / +4.6% | 完整 1360 | 夹到 1326 | 幅度最小、收益明确、风险最低 |
| 1380 | +80 / +6.2% | 完整 1380 | 夹到 1326 | 收益略大，仍安全 |
| 1400 | +100 / +7.7% | 恰为 `wa-40`，左右各约 20 DIP 余量 | 夹到 1326 | 已接近小屏临界，不建议 |

#### 可验收标准

- **AC-1.1（数值同源）** `MainWindow.xaml:4,8`、`Shell.cs:448` 的 `MinTrackPx` 兜底、`Shell.cs:647` 的 `ApplyWindowChrome` 初值、`_probe/PageProbe.cs:66` 的截图宽度，四处 **1300 全改为同一新值**；`MinTrackPx` 的 900/600 下限与 `ApplyWindowChrome` 的 900/600 下限保持；`Height/MinHeight=860` 逐字不变。用 `grep -rn '1300' src/ _probe/PageProbe.cs` 核对无遗漏。
- **AC-1.2（三层防线 / 现成 harness）** `_probe` 的 `geom` 专项（`PageProbe … geom`）`GEOMSUM fail=0`；日志中 `WM_GETMINMAXINFO 报告最小尺寸` 的 `minTrack` ≥ `ceil(新值*sx)-2`，`模拟拖拽到极小时被夹紧`（`request=200x140`）与 `程序化缩小后 WPF 兜底拉回` 的 `actual` 均 ≥ `ew-4`；`WM_GETMINMAXINFO` 仍**不吞消息**（`MaxWndProc` 该分支不出现 `handled=true`）。
- **AC-1.3（DPI）** 在 100% / 125% / 150% 三档，`MinTrackPx` 物理像素分别为 `新值 / 新值*1.25 / 新值*1.5`（±2 px），WPF `MinWidth` 恒为 DIP 新值；`geom` 日志 `dpi=` 与 `expect>=` 自洽，不出现二次换算。
- **AC-1.4（小工作区不越界）** 1366×768 → `MinWidth=1326`、`MinHeight=688`；1280×720 → `1240×680`；1024×768 → `984×688`。四者均满足 `≤ wa.Width-40` / `≤ wa.Height-40` 且 `≥900/600`；`CenterOnScreen` 后窗口四边不越出物理工作区（`Left≥0, Top≥0, Right≤wa.Right, Bottom≤wa.Bottom`，容差 2 px），不出现右侧/底部被切。
- **AC-1.5（持久化恢复）** 以 `WindowW/WindowH` 取 3 组旧值（小于 / 等于 / 大于新最小宽）启动，`Program.cs:208-209` 的 `Math.Max` 生效，`win.Width≥win.MinWidth`；`Maximized` 态与 `CenterOnScreen` 物理工作区钉位不受影响。
- **AC-1.6（七语不新增裁切）** 七语 40 页灰盒（截图尺寸应为 `新值×860`）`CLIPSUM clipped=0`、`ALIGNSUM off=0`，与 v1.25.7 `07_gray_sum.txt` 基线逐项对齐；`de-DE`/`ru-RU` 的 `page_list` / `page_settings` / `page_theme*` 重点人工复核。
- **AC-1.7（最大化不动）** `ptMaxSize` 仍等于物理工作区，`page_max` / `page_restore` 的 `SampleSizes` 采样序列与 v1.25.7 同口径，无新跳变。
- **AC-1.8（双形态）** 便携 / 隔离安装各跑一次 `--shot`，`SHOT_EXIT=0`，PNG 尺寸 `新值×860`；隔离安装/卸载全 0，`DIR_LEFT` 仅空 `QiDianData`。

> ⚠️ **AC-1.4 可能暴露既有缺陷**：`Program.cs:208` 用 XAML 的 `MinWidth`（新值）抬 `Width`，而 `ApplyWindowChrome()` 之后才可能把 `MinWidth` 夹到 `wa.Width-40`（更小），于是 `Width`（新值）会大于工作区宽。1300 时已存在（1280×720 上超 20 DIP），加宽后放大到 80 DIP。见 §5 风险 R1，**需架构师评估是否需要把夹取提前或补一次 `Width` 收敛**。

---

### 3.2 ② 浅色主题结构对比度

#### 现状核实结论（源码）

- `src/UI/Theme.cs:66-85` `Theme.Apply(bool dark)`：深色/浅色各写 18 支 `SolidColorBrush` 静态字段。浅色支（`Theme.cs:77-84`）：
  `Bg=#ECEEF4 Panel=#F7F8FB Card=#FBFCFE CardHover=#E9EDF5 Border=#DFE4ED TextMain=#2C3444 TextSub=#626D7F TextMuted=#97A1B0 Accent=#6A5AE0 Accent2=#4A87E8 Accent3=#9B51D6 Accent4=#1E9E90 Success=#1F9C68 Warning=#C08033 RiskHigh=#D05750 RiskMed=#C08033 RiskLow=#4A87E8 Track=#DCE1EA ConsoleBg=#FFFFFF ConsoleHead=#E8EDF5`。
- `src/UI/Shell.cs:101-126` `BindThemeResources()`：把 `MainWindow.xaml:11-26` 的 `DynamicResource` 键（`BgBrush/PanelBrush/CardBrush/HoverBrush/LineBrush/TextBrush/SubBrush/MutedBrush/…`）指向 `Theme.*`，并同步 18 键到 `Application.Current.Resources`（托盘菜单等窗口外弹层）。
- `src/UI/Shell.cs:1040-1060` `SwapTheme()`：`olds`/`news` 各 18 支**同序**数组 → `Theme.Apply` → 生成 `Dictionary<Brush,Brush>` → `BindThemeResources` → `Dialogs.ResetStyles()` → `_all.RefreshBrushes()` → 修 4 处硬引用 → `Retint(_win,map)` 重刷整棵树 → 按页重建。
- `src/UI/Shell.cs:969-1018` `ApplyTheme()`：`RenderTargetBitmap` 抓旧画面 → `SwapTheme()` → `ThemeSnap` 380 ms 交叉溶解；动画关闭时直接 `SwapTheme()`。
- `src/UI/Shell.cs:1021-1037` `Retint()`：`BrushProps` 11 个依赖属性，只换本地值里的 `SolidColorBrush`，`DynamicResource` 的绑定值自动跳过。
- `src/UI/MainWindow.xaml`：视觉树中 **0 处**硬编码 `Background="#…"/Foreground="#…"/BorderBrush="#…"`；仅 `Window.Resources` 的深色默认值（`BindThemeResources` 启动时覆盖）与 `:1570-1571` 启动进度条渐变 2 个 `GradientStop`（`#7C6BFF→#4F9CFF`）。
- 换肤触发：`Shell.cs:143-145`（Init）、`:465-466`（`WM_SETTINGCHANGE` 跟随系统）、`:186→:942`（主题按钮 `ToggleTheme`）、`:2322/2353`（设置页 `SetDark`）。
- `CardHover` 的实际用途远不止 hover：`MainWindow.xaml:868`（图标底板）、`:928/931/935`（类型/分组/重复徽章）、`:951`（状态胶囊）、`:427`（`FieldBox` 底）、`:494`（`ComboStyle` 底）、`:456`（`ComboItem` 高亮）、`:392`（菜单项高亮）、`:970/975`（卡片 hover / 选中背景）。

#### 问题定性（量化）

| 配对 | 现状 CR | 现状 ΔY | 判读 |
|---|---|---|---|
| `CardHover / Bg` | **1.011** | **0.0103** | **几乎完全同色**。hover/选中行、状态胶囊、图标底板、输入框底色全部融进页面底色 —— 与用户「完全和白色背景融合了一样」逐字对应，是首要根因 |
| `Card / Bg` | 1.130 | 0.1177 | 近白卡（Y=0.973）压浅底（Y=0.855），1px 描边不足以勾出边界 |
| `Border / Card` | 1.243 | 0.2000 | 描边过淡，卡片边界/分隔线/输入框边框难辨 |
| `Border / Bg` | 1.100 | 0.0822 | 页面上的分隔线近乎消失 |
| `TextMuted / Card` | **2.544** | 0.6208 | 低于 WCAG 2.0 AA 正文 4.5:1；次要文字（Command/MetaLine/设置页说明/状态栏）偏灰 |
| `CardHover / Card` | 1.143 | 0.1280 | hover 反馈过弱 |
| `Track / Panel` | 1.236 | 0.1887 | 进度条/开关轨道偏弱 |
| `TextSub / Card` | 5.097 | — | 已达标，不得退化 |
| `Accent / Card` | 4.927 | — | 已达标，聚焦态可依赖它 |

深色支同口径对照：`CardHover/Card` CR=1.136、`Border/Card`=1.194、`TextMuted/Card`=3.099 —— **深色也有低数值，但深色靠绝对暗度差与发光强调色形成层级；浅色在近白区靠亮度差，1.011 的 hover 等于把亮卡直接染成背景色**，所以同一套「比例相近」的画刷在浅色下观感塌掉。参照 Windows 11 Fluent：`Background2=#F3F3F3`（页）/ `Background1=#FFFFFF`（卡/输入），卡片另配 `CardStrokeDefaultSolid=#FFEBEBEB`/`#FFDADADA` 描边与 elevation；本项目无阴影，因此**描边与 hover 必须比 Fluent 更实**。

#### 建议方案（需主理人拍板色值方向）

**只改 `Theme.Apply(false)` 分支的 hex 字面量**，18 支字段集合、顺序、`Theme.WithAlpha`、`BindThemeResources`/`SwapTheme`/`Retint`/`ApplyTheme` 全部零逻辑改动；深色分支逐字不动；`MainWindow.xaml` 不新增任何静态色值。
建议值（10 支，**强调色/状态色 8 支保持不变**，以免影响状态语义与既有真译/截图基线）：

| 画刷 | 现值 | 建议值 |
|---|---|---|
| `Bg` | `#ECEEF4` | `#E9ECF3` |
| `Panel` | `#F7F8FB` | `#F4F6FA` |
| `Card` | `#FBFCFE` | `#FFFFFF` |
| `CardHover` | `#E9EDF5` | `#DDE3F1` |
| `Border` | `#DFE4ED` | `#C6CEDF` |
| `TextMain` | `#2C3444` | `#20283A` |
| `TextSub` | `#626D7F` | `#556072` |
| `TextMuted` | `#97A1B0` | `#6B7689` |
| `Track` | `#DCE1EA` | `#CFD6E5` |
| `ConsoleHead` | `#E8EDF5` | `#DDE4F0` |

建议值实测（`candidate.py`）：`Card/Bg`=1.183、`CardHover/Bg`=**1.087**（ΔY=0.0712）、`CardHover/Card`=1.286、`Border/Card`=**1.580**、`Border/Bg`=1.336、`TextMuted/Card`=**4.587**、`TextSub/Card`=6.359、`TextMain/Card`=14.726、`Track/Panel`=1.348；分层 `Y(Bg)=0.8379 < Y(Panel)=0.9205 < Y(Card)=1.0000`。
**这是一组「可替换」的建议值**：架构师若选别的 hex，只要通过 AC-2.3 的所有下限即可。

#### 可验收标准

- **AC-2.1（换肤机制零改动）** `Theme.Apply` 的 18 支字段集合与顺序不变；`SwapTheme()` 的 `olds`/`news` 数组长度仍为 18 且一一对应；`BindThemeResources()`（含 `Application.Resources` 18 键同步）、`Retint()` 的 `BrushProps`、`ApplyTheme()` 的 380 ms 交叉溶解逻辑逐字不变；`MainWindow.xaml` 视觉树静态色值计数仍为 0。
- **AC-2.2（深色零回归）** 深色支 18 个 hex 与 v1.25.7 逐字一致；深色 `page_list` 截图与 v1.25.7 基线逐像素比对，差异仅限时钟/扫描计数等动态文本区域。
- **AC-2.3（量化下限，用 `contrast.py` 口径）** 浅色下必须全部满足：
  `Card/Bg ≥1.16`；**`CardHover/Bg ≥1.08 且 ΔY≥0.06`**；`CardHover/Card ≥1.25`；`Border/Card ≥1.50 且 ΔY≥0.35`；`Border/Bg ≥1.30`；**`TextMuted/Card ≥4.5`（WCAG 2.0 AA 正文）**；`TextSub/Card ≥5.0`；`TextMain/Card ≥10`；`Accent/Card ≥4.5`（聚焦描边，严于 WCAG 2.1 非文本 3:1）；`Track/Panel ≥1.30`；且 `Y(Bg)<Y(Panel)<Y(Card)`、`|Y(CardHover)-Y(Bg)|≥0.06`、`|Y(CardHover)-Y(Card)|≥0.20`。
- **AC-2.4（色值落地）** 若采用建议值，逐字核对 §3.2 表；若另选值，必须在复核文档里附同一张 CR/ΔY 表并全部通过 AC-2.3；`Accent/Accent2/Accent3/Accent4/Success/Warning/RiskHigh/RiskMed/RiskLow/ConsoleBg` 保持现值。
- **AC-2.5（7 类可辨区域，逐项浅色截图举证）** ① 列表卡片边界（含 1px `BorderBrush` 在 hover/选中时可见）；② 标题栏/状态栏/卡片分隔线；③ hover 态与多选选中态（选中仍为 `Accent` 边框，与 hover 底色可区分）；④ 次要文字（列表 Command/MetaLine、设置页说明、状态栏）；⑤ 状态胶囊与类型/分组/重复徽章；⑥ 输入框与下拉框边框（默认态 + 聚焦 `Accent` 态）；⑦ 统计卡、Tooltip、托盘菜单/下拉浮层（`Application.Resources` 同步路径）。每项给出裁切放大图（ffmpeg `crop` + `scale=…:flags=neighbor`）与前后对照像素读数。
- **AC-2.6（换肤路径全覆盖）** 启动态 `Theme.Apply`、主题按钮、设置页 `SetDark`、`FollowSystemTheme` 的 `WM_SETTINGCHANGE`（`Shell.cs:0x001A` 分支）四条路径均得到同一组新画刷；`ApplyTheme()` 的 `page_theme_70/200/330` 三帧无残影/半旧色/闪烁；`SwapTheme` 的 `BuildAbout/SyncSettingsPage/BuildLogPage` 三个重建分支与 `Retint` 本地值重刷后无「旧色孤岛」。
- **AC-2.7（翻译与灰盒）** 色值改动零新增 UI 文案：`I18n.cs` 维持 **950/950=100%**、`SI18n` **111**；七语 40 页浅色灰盒 `CLIPSUM clipped=0` / `ALIGNSUM off=0`；`traymenu` / `updstate` / `geom` / `traystrict` / `anim` / `sysentry` / `deskshortcut` / `navanim` 各专项基线不外退。
- **AC-2.8（无新 API / 构建面）** .NET Framework 4.x / Win7 SP1 底线不变；`-langversion:7.3`、`-r` 引用集、6 个 `-resource:`、`src/app.manifest` 全零改动；`git diff --check` 为 0。

---

### 3.3 ③ 点击卡片进详情页

#### 现状核实结论（源码）

| 位置 | 事实 |
|---|---|
| `src/UI/MainWindow.xaml:855-981` | `ListBox.ItemTemplate` 的 `Border x:Name="card"`（`Background=CardBrush`、`CornerRadius=10`、`Padding=14,11`、`BorderBrush=Transparent`、`BorderThickness=1`）**无任何输入绑定、无 Cursor、无 Click**；内部 `Grid x:Name="slide"` 三列：图标 `Auto` / 文本 `*` / 操作 `Auto` |
| `:959-965` | `Grid.Column=2` 仅有三枚 `RowBtn`：`CmdToggle`、`CmdRun`、`CmdDetails`（`ToolTip="{DynamicResource TipDetail}"`，图标 `IcoChevron`） |
| `:969-978` `DataTemplate.Triggers` | `IsMouseOver` → `Background=HoverBrush`、`BorderBrush=LineBrush`；`IsSelected` DataTrigger → `Background=HoverBrush`、`BorderBrush=AccentBrush` |
| `:847-854` | `SelectionMode="Extended"`、`VirtualizingStackPanel.IsVirtualizing=True`、`VirtualizationMode=Recycling`、`CanContentScroll=True` |
| `src/UI/Shell.cs:1370` | `en.CmdDetails = new RelayCommand(o => ShowDetails(en), null);`（在 `WireCommands` 里逐项绑定） |
| `src/UI/Shell.cs:161` | `list.MouseDoubleClick += (s,e)=>{ var it=list.SelectedItem as StartupEntry; if(it!=null) ShowDetails(it); };` —— **现有双击进详情** |
| `src/UI/Shell.cs:3890-3893` → `Shell.Pages.cs:1031` | `ShowDetails(e)` → `ShowDetailsPage(e)`；`InitDetailsPage()` 在 `Shell.Pages.cs:1010`；`Shell.Pages.cs:1153/1227` 详情页内部操作后会再次 `ShowDetailsPage(e)` |
| `src/UI/Shell.cs:279-286` | `_list.PreviewKeyDown` 补 `Ctrl+A` → `SelectAll()` + `UpdateBatchBar()` |
| `src/UI/Shell.cs:240,268-273` | `SelectionChanged → UpdateBatchBar()`；`BtnBatchClear` → `SelectedItems.Clear()`；`ApplyBatch` / `BatchEnable` / `GroupEnable` |
| `src/UI/Shell.cs:883-896` `HookCardPress()` | **已有可复用的卡片按压辅助**（`MouseLeftButtonDown/Up/MouseLeave` + `PressCard` 轻微缩放），但它在 Border 上冒泡式捕获，直接套到 `card` 会**连行内按钮一起触发、双击触发两次**，不能直接复用 |
| `src/UI/Shell.cs:2215-2219` `AnimateListSwap()` | v1.25.7 新增，挂在来源导航 / 分类胶囊 / 分组下拉三处，复用 `AnimateIn(el,false)` |
| `MainWindow.xaml:1428` | `BtnDetailBack` 详情页返回 |

#### 问题定性
纯**功能增量 + 命中区设计**。唯一入口是 12×12 的 `IcoChevron` 小箭头（用户「好麻烦」），但整行卡片在视觉上已是一个完整的、带 hover 反馈的「可点对象」，可点 affordance 与实际命中区严重不一致。风险不在新增点击，而在与 `Extended` 多选、批量条、既有双击、页面动画四套既有行为共存。

**方案取舍（请主理人拍板，推荐 A）**

| 方案 | 做法 | 满足原话 | 多选/双击风险 |
|---|---|---|---|
| **A（推荐）** | 单击 `card` 主体（`Grid.Column=0/1` 与卡片空白）进详情；修饰键/多选态/操作区三重保护；双击路径去重；加 hover 手型与箭头视觉变化；**保留**小箭头 | ✔ 直接满足 | 中（靠 AC-3.2~3.5 兜住） |
| B（保守） | 保持双击，仅把整行 hover 改成手型、箭头更醒目、加「点击整行查看详情」提示 | ✘ 不满足「也能进详情页」 | 低 |
| C（折中） | 单击选中，第二次单击**已选中**行进详情（两段式） | 半个满足 | 低，但需新交互教学 |

选 A 的理由：Autoruns / 任务管理器等密集启动项列表的惯例是「单击选中、双击打开」，双击代价高；但本项目**已有多选的完整旁路**（修饰键、批量条、取消选择按钮）且卡片是「详情卡」而非「表格行」，把单击升级为进详情、把多选明确留给修饰键与批量态，是收益最高的做法。A 必须靠显式排除规则兜住既有能力。

**建议实现要点（供架构师评估，不是实现指令）**：在 `Shell` 侧对 `EntryList` 挂 `PreviewMouseLeftButtonUp`（或等价命中判定），用 `e.OriginalSource` 的可视祖先做白名单——只允许 `card`/`slide`/图标 `Border`/`TextBlock`/`Image`，排除 `Button`、`CheckBox`、`Hyperlink`、`ComboBox`、`ScrollBar`/`Thumb` 与 `Grid.Column=2` 整块；`ClickCount>=2` 跳过；`Keyboard.Modifiers` 含 `Ctrl/Shift/Alt` 跳过；`SelectedItems.Count>1` 跳过；取 `OriginalSource` 向上找 `ListBoxItem` → `DataContext as StartupEntry` → `ShowDetails(it)`（与 `CmdDetails`/`MouseDoubleClick` 同一入口，避免第三套逻辑）。

#### 可验收标准

- **AC-3.1（单击命中）** 在 `card` 的图标区、名称/命令/元数据文本区、卡片空白区分别单击，`ShowDetailsPage(e)` 恰好调用 **1 次**，详情页展示的项与所点行一致（名称、命令、来源、状态）。
- **AC-3.2（排除区不误触发）** 点三枚 `RowBtn`、状态胶囊、`CheckBox`/`Switch`、超链接、`ComboBox`、滚动条时**不进详情**；`CmdToggle` 仍切启停、`CmdRun` 仍运行、第三枚箭头仍进详情一次；`CmdDetails` 的 `RelayCommand` 绑定不变。
- **AC-3.3（多选不受损）** `SelectionMode=Extended` 不变；`Ctrl+单击`、`Shift+单击`、`Ctrl+A`（`PreviewKeyDown`）、`IsSelected` DataTrigger 高亮、`UpdateBatchBar()` 批量条、`BtnBatchOn/Off/Clear/More`、`ApplyBatch`/`GroupEnable` 全链路保持 v1.25.7 行为；**`Ctrl`/`Shift` 修饰下单击不进详情**。
- **AC-3.4（多选态保护）** `SelectedItems.Count>1` 时单击不进详情（或实现方给出等价、可观测、写进复核文档的规则），批量操作不被一次误点打断。
- **AC-3.5（双击不叠加）** 双击任意卡片 `ShowDetailsPage` 调用计数 = **1**；`list.MouseDoubleClick`（`Shell.cs:161`）与新增单击路径必须有明确去重（时间戳 token / `ClickCount` 判断 / 单入口收口三选一，由架构师定）；不出现详情页二次重建、动画叠帧、`ThemeSnap` 残影。
- **AC-3.6（返回与动画）** `BtnDetailBack` 返回列表后筛选/分组/排序/选中态与进入前一致；`ShowPage` 的 `SwapPage`/`AnimateIn`、`AnimateListSwap()` 三处调用点不受影响，`navanim` 专项 `NAVANIMSUM PASS`（`maxListY>0`、`maxPageY>0`）。
- **AC-3.7（可点提示）** hover 卡片主体 `Cursor=Hand`（操作区除外），箭头或 `card` 边框有可截图举证的变化；`ToolTip="{DynamicResource TipDetail}"` 保持七语真译、**不新增词条**（`I18n.cs` 950/950 不变）；提示不得新增静态色值（须走 `DynamicResource`）。
- **AC-3.8（七语 + 虚拟化）** 七语下点第一行、中间行、最后一行（含滚动后虚拟化回收再生成）均进对应详情，无错位/空详情；`VirtualizationMode=Recycling` 与 `EnablePixelScroll` 的 `ScrollUnit=Pixel`、`滚到底 gap<1.5` 不变。
- **AC-3.9（详情内自刷新）** `Shell.Pages.cs:1153/1227` 的 `ShowDetailsPage(e)` 重进路径不被改坏；详情页编辑/操作后返回详情内容正确。

---

### 3.4 ④ 输入框内容被挡

#### 现状核实结论（源码 + 真实几何量测）

| 位置 | 事实 |
|---|---|
| `MainWindow.xaml:303-318` `SearchBox` | `FontSize=13`、`VerticalContentAlignment=Center`、模板仅 `<ScrollViewer x:Name="PART_ContentHost" VerticalAlignment="Center"/>`，**无 Padding/Height** |
| `MainWindow.xaml:726` 宿主 | `Border … Height="36" Padding="12,0" BorderThickness=1`，内含 `TextBlock ⌕`、`TextBox SearchBox Margin="22,0,0,0"`、`TextBlock SearchHint Margin="23,0,0,0" IsHitTestVisible=False` |
| `Shell.cs:203-209` | `sb.TextChanged` → `_search=(sb.Text??"").Trim()`、`hint.Visibility = 长度==0 ? Visible : Collapsed`、`ApplyFilter()`。提示**不拦截点击**，输入非空必定隐藏 |
| `MainWindow.xaml:417-441` `FieldBox` | `FontSize=12.5`、**`Padding="9,7"`**、**`Height="34"`**、`BorderThickness=1` `CornerRadius=8`、`Border Padding="{TemplateBinding Padding}"` 内 `ScrollViewer PART_ContentHost VerticalAlignment="Center"`；`IsMouseOver` / `IsKeyboardFocusWithin` → `BorderBrush=AccentBrush` |
| `Shell.Pages.cs:68-88` `Field()` | 代码创建 TextBox：`FontSize=12.5`、**`MinHeight=34`**、`VerticalContentAlignment=Center`、`HorizontalAlignment=Stretch`，套 `FieldBox` 样式；失败兜底同样 `Padding=9,7` |
| `Shell.Pages.cs:567-760` | 编辑器页 `_edName/_edGroup/_edTarget/_edArgs/_edWorkdir/_edIcon/_edTime/_edDays/_edDelay/_edCpuBelow/_edMemAbove/...` 全部走 `Field()`；`_edTarget` 命令行态额外 `FontFamily=Theme.FontMono` `FontSize=12` |
| `Shell.Pages.cs:1284-1290` | 详情页「自定义属性」备注/标签/分组三个 `Field()`（`MinWidth` 420/200/200） |
| `Dialogs.cs:60-71` `InputStyle()` | `Padding='10,8'`、`FontSize=12.5`、`ScrollViewer PART_ContentHost Margin='{TemplateBinding Padding}' VerticalAlignment='Center'` |
| `Dialogs.cs:182-191` `Input()` | `tb.Height=36`、`tb.FontSize=12.5`；调用点 `:264, :317, :489-510`（新增/编辑启动项、分组标签名等） |
| `MainWindow.xaml:474-533` `ComboStyle` | `Height=34`，**非可编辑**（未设 `IsEditable`），`ContentPresenter Margin="10,0,28,0" VerticalAlignment=Center`；`GroupBox`/`SortBox` 额外 `Height=30` |
| `MainWindow.xaml:388-390` 注释 | 「行高固定 30、上下留白交给内部居中：以前靠 Padding 撑高度，中文字形带的行高不一致…」—— 项目已有同类问题史 |
| **`metrics.txt`（v1.25.7 灰盒实测）** | `M editor_task bd Border 267 494 973 34` ↔ `M editor_task PART_ContentHost ScrollViewer 277 502 953 18`；`M splash SearchBox TextBox 286 62 747 34` |
| `fontmetrics.py` | `msyh.ttc` hhea `a=2167 d=-536 g=0 /upem=2048` → line/em **1.3198** → @12.5 = **16.50 DIP**、@13 = 17.16；`segoeui.ttf` 1.3301 → @12.5 = **16.63**、@13 = **17.29** |

#### 问题定性
**根因 A（结构性，已量到）**：`FieldBox` 与 `Dialogs.InputStyle` 都把垂直 Padding 塞进固定高度里 ——
`34 − 2(BorderThickness) − 14(Padding 7+7) = 18 DIP`；`36 − 2 − 16(Padding 8+8) = 18 DIP`。
`PART_ContentHost` 是 `ScrollViewer`（默认按视口裁剪），实测 **18 DIP 视口**；而中文/西里尔/拉丁回退字体的行盒是 **16.50~17.29 DIP**，余量仅 **0.7~1.5 DIP（上下各不到 0.75）**。任何一点额外占用（`UseLayoutRounding` 取整、光标高度、IME 组字下划线、候选框回显、DPI 缩放、字体回退）都会把字形上下缘切掉，观感即「输入的内容被挡」。
**根因 B（叠加，与 ② 同源）**：`FieldBox` 底是 `HoverBrush=#E9EDF5`（与 `Bg` CR=1.011）、边框是 `LineBrush=#DFE4ED`（与白卡 CR=1.243）。浅色下输入框本身近乎「融进背景」，被裁掉的字与看不见的边界叠加，主观上就是「内容被挡完了」。`field_zoom.png` 2× 裁切图可直接看到 34 DIP 的无边框浅色条。
**SearchBox 判定**：视口 34 DIP（无 Padding），垂直空间充足；`SearchHint` 非空即隐藏且不拦截点击 ⇒ **不是垂直裁切重灾区**，但需纳入 AC-4.3/4.6 做不回归验证。
**ComboStyle 判定**：非可编辑，无输入态；只需验证选中项文字在 `Height=30/34` 下不被裁（AC-4.3 末项）。

> ⚠️ 定性为「强证据 + 规范推导」，**不是真机输入复现**（见 §2 核查边界）。实现前必须由 QA 补 AC-4.0 复现单，确认是垂直裁切、水平遮挡还是 IME 层问题；若复现结论指向别的根因，以复现结论为准修订本节。

#### 建议方案
**最小变更、保持行高**：把垂直 Padding 从「撑高度」改成「给文字留边」，不动固定 `Height`/`CornerRadius`/`BorderThickness`/`VerticalContentAlignment`：
- `FieldBox`：`Padding="9,7"` → **`"9,2"`** ⇒ 视口 `34−2−4 = 28 DIP`（行盒的 **1.70×**，上下各 ~5.75 DIP 余量）；`Field()` 的 `MinHeight=34` 与样式 `Height=34` 保持一致。
- `Dialogs.InputStyle()`：`Padding='10,8'` → **`'10,4'`** ⇒ 视口 `36−2−8 = 26 DIP`（**1.58×**）。
- 若架构师认为 28 DIP 仍不足，可把 `Height` 抬到 38/40 并把 `ComboStyle`、`GroupBox`/`SortBox` 同排中线重新对齐（会扩大变更面，需过 AC-4.7 的 `ALIGNSUM`）。
- 与 ② 联动：输入框底色/边框的可辨性由 AC-2.3 的新画刷一并解决，**④ 不再单独改色**。

#### 可验收标准

- **AC-4.0（开工门槛 · 真实复现）** QA 在真机或隔离 Probe 上真实输入并截图，产出复现单：明确「哪个输入框 / 哪种语言 / 什么输入串 / 是否 IME」，给出裁切前后像素对比；确认根因为垂直裁切后按下列条目验收。若复现不支持本定性，先回报主理人修订 PRD。
- **AC-4.1（基线可复算）** 复核文档记录 §3.4 的 18 DIP 视口、行盒 16.50/16.63/17.16/17.29 DIP 与 `metrics.txt` 行号，作为修复前后对照。
- **AC-4.2（视口下限）** 全部 `TextBox` 的 `PART_ContentHost` `ActualHeight ≥ 24 DIP`（建议 28 DIP），且 `ScrollViewer.ExtentHeight ≤ ViewportHeight + 0.5`（无垂直滚动/裁切）；视口 / 行盒 ≥ **1.4×**；在灰盒 `metrics.txt` 同格式 dump 中可逐项核对。
- **AC-4.3（输入框全集）** `SearchBox`；编辑器页全部 `Field()` TextBox（含 `_edName/_edGroup/_edTarget/_edArgs/_edWorkdir/_edIcon/_edTime/_edDays/_edDelay/_edRestartMin/_edRestartCnt/_edLimit/_edCpuBelow/_edMemAbove` 等，按 `_editKind` 分支出现的都算）；详情页自定义属性 备注/标签/分组；`Dialogs.Input()` 全部弹窗输入框（`Dialogs.cs:264/317/489-510`）；`ComboStyle` 选中项文字（`GroupBox`/`SortBox` 的 `Height=30` 也覆盖）。逐项给出 `ActualHeight / ViewportHeight` 数值。
- **AC-4.4（七语字形）** 七语各输入同一串混合测试串（简体中文 / English / 日本語かな / 한국어 / Русский / 繁中 / Deutsch 变音与长复合词），逐语 ffmpeg 裁切 2× 放大确认上下无切边；`de-DE`/`ru-RU` 优先。
- **AC-4.5（中文 IME）** 微软拼音候选输入 + 上屏：候选框与组字下划线不被输入框裁剪，上屏文字完整、光标可见、聚焦态 `AccentBrush` 边框完整。
- **AC-4.6（粘贴长文本）** 粘贴 200+ 字符单行、带空格完整路径、带 `\r\n` 多行：水平滚动正常、垂直不裁、圆角（`CornerRadius=8`）不裁切内容与聚焦边框。
- **AC-4.7（布局不回归）** `FieldBox` 的 `CornerRadius=8`、`BorderThickness=1`、`VerticalContentAlignment=Center`、聚焦/悬停 `BorderBrush→AccentBrush` 语义不变；`FieldBlock` 的 label/input/hint 三段间距不变；同行 `ComboStyle Height=34`、`GroupBox/SortBox Height=30` 中线对齐，七语灰盒 `ALIGNSUM off=0`、`CLIPSUM clipped=0`。
- **AC-4.8（与 ② 联动）** 浅色下输入框底 `HoverBrush`/描边 `LineBrush` 满足 AC-2.3 的 `Border/Card≥1.50`、`CardHover/Bg≥1.08`，聚焦态 `Accent/Card≥4.5`；深色下输入框外观与 v1.25.7 基线一致（除视口变大外无视觉差）。

---

## 4. 交互边界与回归风险清单

| ID | 边界 / 风险 | 触发面 | 必须验证 | 建议责任 |
|---|---|---|---|---|
| R1 | `Program.cs:208` 用 XAML `MinWidth` 抬 `Width`，`ApplyWindowChrome()` 之后才按工作区夹小 `MinWidth` → 小屏上 `Width` 可能超出工作区（1300 已有，加宽放大） | ① | AC-1.4 / AC-1.5 | **架构师评估**是否把夹取提前或补一次 `Width` 收敛 |
| R2 | 三层尺寸防线 + `MinTrackPx` DPI 换算 + `ApplyWindowChrome` 下限 900/600 + `PageProbe` 截图宽度，任一处漏改即自相矛盾 | ① | AC-1.1~1.3 | 架构师 / QA |
| R3 | `WM_GETMINMAXINFO` **绝不能吞消息**（历史反复修不好的根因）；`WM_SIZING` 拖左/上边改 `Left/Top` 防漂移 | ① | AC-1.2 | 架构师 |
| R4 | 换色必须走 `Theme.Apply` 同一组 18 支静态画刷；新增 XAML 静态色值会导致 `SwapTheme`/`Retint` 不刷新；`olds/news` 数组顺序错位会串色 | ② | AC-2.1 / 2.6 | **架构师评估** |
| R5 | `CardHover` 一处改动牵动 9 类控件（hover/选中/胶囊/徽章/图标底板/输入框/下拉/菜单项），易过度调整 | ② | AC-2.5 | 开发 / QA |
| R6 | `ApplyTheme()` 的 380 ms 交叉溶解 + `Retint` 整树重刷 + 三处按页重建，改色后快速连切主题可能出现半旧色孤岛 | ② | AC-2.6 | QA |
| R7 | 单击与 `SelectionMode=Extended` 天然冲突：`ListBoxItem` 在 `MouseLeftButtonDown` 就选中，新单击处理若挂在 Down 会先选中再跳页，批量条状态错乱 | ③ | AC-3.3 / 3.4 | **架构师评估** |
| R8 | `list.MouseDoubleClick`（`Shell.cs:161`）与新增单击双入口 → 双击两次进详情 / 详情页重建 | ③ | AC-3.5 | **架构师评估** |
| R9 | 冒泡式 `HookCardPress`（`Shell.cs:883`）直接套 `card` 会连三枚 `RowBtn` 一起触发；必须用 `OriginalSource` 可视祖先白名单 | ③ | AC-3.2 | 架构师 |
| R10 | 命中区扩大后，`AnimateListSwap()` / `ShowPage` 的进场动画与 `BtnDetailBack` 返回态可能被快速连点打断 | ③ | AC-3.6 | QA |
| R11 | `VirtualizationMode=Recycling` 下容器复用，事件挂载若按容器而非按 `ListBox` 会漏挂/重复挂 | ③ | AC-3.8 | 架构师 |
| R12 | ④ 与 ② 共用 `HoverBrush`/`LineBrush`：两处并行修改若顺序不定，截图基线会互相污染；建议**先定色值再改输入框** | ②④ | §6 依赖 | 主理人 |
| R13 | 修 Padding 可能改变 `FieldBox` 与 `ComboStyle`/`GroupBox`/`SortBox` 的同行中线，以及 `FieldBlock` 三段间距 | ④ | AC-4.7 | QA |
| R14 | 七语字号/字体回退（雅黑 / Segoe UI / Meiryo / Malgun / 繁中）、125%/150% DPI、中文 IME 是 ④ 的高危组合，历史已有「中文字形行高不一致」注释（`MainWindow.xaml:388`） | ④ | AC-4.4~4.6 | QA |
| R15 | 既有 `geom`/`traystrict` 偶发 `INCONCLUSIVE` 来自外部鼠标/光标干扰；按 v1.25.7 QA §4.3 口径如实标注，不洗绿 | 全部 | 复核文档 | QA |

---

## 5. 明确「不做」范围（防止范围膨胀）

1. **不大改深色主题**：`Theme.Apply(true)` 的 18 支 hex 逐字不动；不为深色补新的层级/阴影。
2. **不重构列表虚拟化**：`VirtualizingStackPanel`、`VirtualizationMode=Recycling`、`EnablePixelScroll` 的像素滚动、行模板三列结构不变。
3. **不引入第三方依赖 / 新 API**：无 NuGet、无 .csproj、不改 `-r` 引用集与 6 个 `-resource:`；`-langversion:7.3`、.NET Framework 4.x、Win7 SP1 底线不变（不使用 4.6.1+ API）。
4. **不动 `src/app.manifest`**：`highestAvailable` 保持；验证副本如需 `asInvoker` 由脚本 trap 恢复并重编正式产物。
5. **不改安装器自绘控件**（`src/Setup/Installer.cs` 界面绘制、`InstallerI18n.cs` 的 `SI18n` 111 条）：除非 AC-4.0 复现证实「被挡」发生在安装器目录输入框；当前证据全部指向主程序。
6. **不改 XAML 静态色值机制**：不新增 `Background="#…"` 等硬编码；启动进度条渐变（`:1570-1571`）不在本轮范围。
7. **不新增 UI 文案 / 词条**：③ 的提示复用既有 `TipDetail` 等 `DynamicResource`；`I18n.cs` 950/950、`SI18n` 111 不变（发版所需 `BuildChangelog()` 的 3 条新词条属于发版惯例，见 §6，需七语真译成对）。
8. **不改列表数据结构与详情/编辑页业务逻辑**：`Model.cs`、`Scanner.cs`、`RelayCommand`、`ApplyBatch`、`EntryMeta` 零改动。
9. **不动真机已安装目录 `D:\Stftware\QiDian`**；不写 HKLM、不创建/删除注册表键；不 push、不发 Release。
10. **全程零删除**：`git diff --cached --name-status` 不得出现 `D`；`CHANGELOG.md` 只追加。

---

## 6. 版本目标 v1.25.8 与既有发版惯例对齐

本轮是**功能增量 + 视觉设计判断 + 交互缺陷**组合（非纯 BugFix），按 v1.25.7 的发版清单逐项对齐：

| 项 | 位置 / 口径 | v1.25.8 要求 |
|---|---|---|
| 版本号 | `src/Program.cs:21` `App.Version`、`src/Setup/Installer.cs:18` `Version`、`_probe/release.json`（`tag_name`/`name`/`body`）、`docs/发展计划.md:3` 当前版本 | 四处一致 `1.25.8`；`docs/发展计划.md:162` 追加一行版本记录 |
| 探针宽度常量 | `_probe/PageProbe.cs:66` | 随 ① 同步（**本轮新增的第 5 处**，否则灰盒证据与产品不符） |
| CHANGELOG | `CHANGELOG.md` | **只追加** `## v1.25.8 …` 段于顶部（`---` 之后）；既有段落一字不动；`CHANGELOG_APPEND_ONLY=True` |
| 应用内更新日志 | `src/UI/Shell.cs:3034` `BuildChangelog()` | 追加 `AddLog(host,"v1.25.8", new[]{ I18n.T(...) ×3 })`；3 条新文案**七语真译成对**（`A()` 5 语 + `_de` 德译 + `_twWords` 繁中），审计口径由 950/950、956 变为 953/953、959，或复用既有词条维持 950/950 —— **由主理人拍板并在复核文档写明** |
| 翻译 | `src/Core/I18n.cs`（基线 `A()` 1032 / key 950 / `_de` 956，**950/950=100%**）、`src/Setup/InstallerI18n.cs`（`SI18n` 111） | 零漏译；`audit_v1258.py` / `audit_readme_v1258.py` 全量 PASS |
| 七语 README | `README.md` + 6 语（当前各 3 处 `1.25.7`） | 版本号与新特性描述同步，七语全量审计 PASS |
| 视觉物料 | `docs/card.svg`（当前 `v1.25.7`） | 版本号同步 |
| 手册 | `docs/使用说明.txt` + 5 语 = **6 个 Manual**，`-resource:` 6 条不变 | 仅在确有文案/交互变化时同步；本轮 ③ 的「点击整行进详情」建议在 6 个手册中补一句 |
| 兼容性 / 计划 | `docs/兼容性说明.md:436`、`docs/发展计划.md:162` | 追加 v1.25.8 段，记录四项优化与 Win7 SP1 / DPI 口径 |
| 产物 | `dist/QiDian-1.25.8-portable.zip`、`QiDian-1.25.8-setup.exe` | 三构建（`build.sh` / `build_installer.sh` / `_probe/build_probe.sh`）全 0 |
| 回归 | `--selftest-pure` **123/0/0**、`--selftest` **176/0/1**、`--shot` 0；七语 `traymenu`/`updstate`、`geom`/`traystrict`/`anim`/`sysentry`/`deskshortcut`/`navanim`；七语 40 页灰盒；双形态每版回归；隔离 Probe 安装/卸载 | 基线不得外退；`git diff --check` 0；`git diff --cached --name-status` 无 `D` |
| 署名 / 红线 | **DeepSeek 与 WorkBuddy 共同推进**；改动前快照 `H:/Core/_pre_v1258`（含 .git 可回退）；零删除、不写注册表、真机 `D:\Stftware\QiDian` 未动 | 写入 CHANGELOG / release.json / 复核文档 |
| 复核文档 | `docs/增量复核-v1.25.8.md` | 逐项 PASS/BUG/INCONCLUSIVE、真实数字与截图、`Known Issues` 如实标注；证据落 `H:/Core/_out/qd1258/` |

---

## 7. 优先级、依赖与待拍板选择点

### 优先级（需求池）

| 优先级 | 条目 | 说明 |
|---|---|---|
| **P0（Must）** | ① 尺寸数值同步 5 处 + `geom` 三层验收；② 浅色画刷重设并满足 CR 下限；③ 单击卡片进详情 + 三重保护；④ 输入框视口 ≥24 DIP + 真实复现 | 全部对应用户原话，缺一不可 |
| **P1（Should）** | ③ 的 hover 手型/箭头视觉提示；④ 的 IME 与七语字形专项截图；① 的小工作区 `Width` 收敛（若 R1 判定需修） | 提升完成度，依赖 P0 结论 |
| **P2（Nice）** | 统计卡 / Tooltip / 托盘浮层在浅色下的额外 elevation（描边加粗等）、`ComboStyle` 与输入框的视觉族统一 | 可能扩大变更面，本轮不做（见 §5.6） |

### 依赖与可并行性

```
[拍板] ① 最小宽度数值 ──────┐
[拍板] ② 浅色色值方向 ──┐  ├──▶ 灰盒基线重生成（七语 40 页 / 双形态 --shot / 所有截图证据）
                        │  │
                        ▼  │
                  ④ 输入框视口修复（与②共用 HoverBrush/LineBrush，须②先定）
                        │
[拍板] ③ 单击 vs 双击取舍 ──┴──▶ ③ 实现与多选/双击/动画回归（相对独立，可与①②④并行）
```

- **必须先定数值**：① 的宽度、② 的色值。这两项决定**所有截图基线**，未定就重跑灰盒等于白跑。
- **必须先复现**：④ 的 AC-4.0 复现单。
- **可并行**：③ 的交互实现与 ①②④ 无共享文件（除 `I18n.cs` 发版词条），可独立开工。
- **串行**：② 色值 → ④ 输入框（避免画刷污染截图）；① 数值 → 灰盒基线 → 复核文档。

### 需要主理人拍板的选择点

1. **最小宽度具体数值**：推荐 **1360 DIP**（+60）；备选 1380 / 1400，见 §3.1 决策矩阵。同时请裁决 **R1**：是否在 v1.25.8 内顺手修 `Program.cs:208` 与 `ApplyWindowChrome()` 的 `Width`/`MinWidth` 顺序（属既有缺陷，加宽会放大）。
2. **浅色色值方向**：是否采用 §3.2 建议的 10 支 hex（保持 8 支强调/状态色不动），还是「只调 `CardHover`/`Border`/`TextMuted` 三支最小集」。前者一次到位、后者变更面更小但 `Card/Bg` 仍 1.130。
3. **③ 单击 vs 双击取舍**：推荐 **方案 A**（单击主体进详情 + 保护规则）；若担心多选回归，退到 **方案 C**（两段式）或 **方案 B**（不满足原话，不推荐）。
4. **`BuildChangelog()` 的 3 条新词条**：新增七语真译（950→953）还是复用既有词条（950/950 不变）。
5. **④ 是否允许抬高 `Height`**（34→38/40）：推荐先只收窄 Padding；若 AC-4.0 复现显示 IME 仍需空间，再授权抬高并同步 `ComboStyle` 中线。

### 明确需要架构师评估的技术风险

- **R1**：持久化 `Width` 恢复与工作区夹取的先后顺序（加宽放大既有越界）。
- **R2/R3**：5 处数值联动与 `WM_GETMINMAXINFO` 不吞消息、`WM_SIZING` 防漂移、`MinTrackPx` DPI 换算的一致性。
- **R4/R6**：`Theme.Apply` 18 支画刷集合/顺序、`SwapTheme` 的 `olds/news` 映射、`Retint` 本地值重刷、380 ms 交叉溶解的换肤闭包是否允许「只改 hex」。
- **R7/R8/R9/R11**：`ListBoxItem` 选中时机与单击处理应挂在 `Preview…Up` 还是 `Down`；`OriginalSource` 可视祖先白名单的可行边界；`MouseDoubleClick` 去重方案（token / `ClickCount` / 单入口收口）；虚拟化回收下事件挂载点。
- **R12**：② 与 ④ 的修改顺序与共用画刷，避免截图基线互相污染。
- **R13/R14**：Padding 修改对同行中线、`FieldBlock` 间距、七语字体回退与 DPI 取整的影响；是否需要 `ScrollViewer.ExtentHeight` 级别的自动化断言（建议加入 `metrics.txt` 同格式 dump 或新增专项）。

---

## 8. 验收总表（QA 可直接照跑）

| 组 | AC 数 | 主证据形态 |
|---|---|---|
| ① 尺寸 | 8（AC-1.1~1.8） | `grep` 数值同源、`geom` 日志、三档 DPI、三种小工作区、七语 40 页灰盒、双形态 `--shot` |
| ② 浅色 | 8（AC-2.1~2.8） | `contrast.py`/`candidate.py` 指标表、7 类区域 ffmpeg 裁切前后对照、深色逐像素、换肤四路径 + 三帧过渡 |
| ③ 卡片 | 9（AC-3.1~3.9） | 命中/排除矩阵、多选与批量链路、`ShowDetailsPage` 调用计数、`navanim` 专项、七语 + 虚拟化行位 |
| ④ 输入框 | 9（AC-4.0~4.8） | 真实输入复现单、`metrics.txt` 视口 dump、七语字形截图、IME、长文本粘贴、`ALIGNSUM` |
| **合计** | **34** | 全部落 `H:/Core/_out/qd1258/`，结论汇总 `docs/增量复核-v1.25.8.md` |

**验收完成定义**：34 条 AC 全绿或按 R15 口径如实标注 `INCONCLUSIVE`；§6 发版清单逐项核对；三构建 / 自检 / 专项 / 双形态全绿；`git diff --check` 0、无 `D`；零删除、真机安装目录与注册表未动。
