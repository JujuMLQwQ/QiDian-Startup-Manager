using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Windows.Shapes;

namespace QiDian
{
    /// <summary>主窗口的控制器：把 XAML 里加载出来的控件和四类数据源接起来。</summary>
    public partial class Shell
    {
        readonly Window _win;
        readonly List<StartupEntry> _all = new List<StartupEntry>();
        readonly ObservableCollection<StartupEntry> _view = new ObservableCollection<StartupEntry>();
        ScanResult _last;
        bool _scanning;
        int _kindFilter = -1;     // -1 全部 0 注册表 1 文件夹 2 任务 3 托管 4 服务
        // 每个来源页各记自己的分类选择；总览页不参与筛选，固定为 0。
        readonly int[] _stateByKind = new int[5];
        int _stateFilter;         // 当前生效的分类码（见 StateCode）
        // 分类胶囊按来源独立：服务用的是启动类型 / 运行状态 / 延迟 / 触发启动，
        // 与「文件缺失 / 有重复」这类文件维度完全不同，不能共用一套。
        static readonly int[][] ChipsFor =
        {
            new[] { 0, 1, 2, 3, 4, 5 },              // 注册表
            new[] { 0, 1, 2, 3, 4, 5 },              // 启动文件夹
            new[] { 0, 1, 2, 3, 6 },                 // 任务计划
            new[] { 0, 1, 2, 3, 7 },                 // 起点托管
            new[] { 0, 10, 11, 12, 13, 14, 15, 6 }  // 服务
        };
        HashSet<string> _thresholdIds;   // 设置了 CPU / 内存阈值的托管项，5 秒缓存
        DateTime _thresholdAt;
        int _sortMode;            // 0 来源+名称 1 名称 2 启动影响 3 状态
        string _groupFilter = ""; // "" 全部；"\u0001" 未分组；其他为组名
        bool _syncingCombo;       // 重建下拉项时抑制 SelectionChanged 回环
        ListBox _list;            // 主列表，多选与批量操作要用
        // v1.25.8 ③：进详情的三条路径（CmdDetails / MouseDoubleClick / 卡片单击）收口到
        // ShowDetails()，用「同项 + 400ms」token 吞掉双击的第二次调用，避免详情页重建两次。
        long _detailsGateTick;
        StartupEntry _detailsGateEntry;
        string _viewSig = "";     // 当前列表的成员签名：成员没变就不重建，免得整列表闪一次
        string _search = "";
        TextBlock _empty;
        DispatcherTimer _uptimeTimer;  // 系统运行时长卡每秒走一次，只在兜底模式下改文本
        bool _uptimeAnimating;         // 切样式动画期间暂停每秒刷文本，免得动画被打断
        public bool DarkTheme { get { return Settings.Current.Dark; } }
        public event Action ScanCompleted;

        public Shell(Window win)
        {
            _win = win;
            var chrome = new WindowChrome();
            chrome.CaptionHeight = 46;
            chrome.ResizeBorderThickness = new Thickness(6);
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.CornerRadius = new CornerRadius(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(_win, chrome);
            // 必须在窗口第一次显示之前把系统圆角设好：以前挂在 DispatcherPriority.Loaded 上，
            // 首帧已经按直角画出去，随后才被 DWM 切成圆角，看上去就是「先方后圆」那一下跳变。
            ApplyCorner(_win);
            // ApplyCorner 里的 EnsureHandle 在这一行就把 HWND 建出来了，SourceInitialized 当场触发，
            // 之后再挂 SourceInitialized 永远不会走到 —— 以前最大化钩子就是这么丢的：窗口按屏幕尺寸
            // 铺满（1920x1080）而不是工作区（1920x1032），底部被任务栏盖掉一截。这里直接装上。
            HookMaximize();
            ApplyWindowTransitions(Shell.Anim());
            // HWND 建好时再补一次；显示后的第一次激活也补一次，免得 DWM 在 ShowWindow 时把偏好丢掉
            _win.SourceInitialized += (s, e) => { ApplyCorner(_win); HookMaximize(); };
            _win.Activated += FirstActivateCorner;
            // 第三道防线：任何绕过 Win32 尺寸约束的路径（外部 SetWindowPos、DWM、远程桌面改分辨率）
            // 让 ActualWidth/Height 掉到 MinWidth/MinHeight 以下时，WPF 层直接拉回来。
            _win.SizeChanged += (s, e) =>
            {
                try
                {
                    if (_win.WindowState != WindowState.Normal) return;
                    double mw = _win.MinWidth, mh = _win.MinHeight;
                    if (mw > 0 && _win.ActualWidth < mw - 1) _win.Width = mw;
                    if (mh > 0 && _win.ActualHeight < mh - 1) _win.Height = mh;
                }
                catch { }
            };
            foreach (var n in new[] { "BtnTheme", "BtnMin", "BtnMax", "BtnClose", "BtnUpdateBadge" })
            {
                var b = Find<Button>(n);
                if (b != null) WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            }
        }

        T Find<T>(string name) where T : class { return _win.FindName(name) as T; }

        void BindThemeResources()
        {
            var d = _win.Resources;
            d["BgBrush"] = Theme.Bg; d["PanelBrush"] = Theme.Panel; d["CardBrush"] = Theme.Card;
            d["HoverBrush"] = Theme.CardHover; d["LineBrush"] = Theme.Border;
            d["TextBrush"] = Theme.TextMain; d["SubBrush"] = Theme.TextSub; d["MutedBrush"] = Theme.TextMuted;
            d["AccentBrush"] = Theme.Accent; d["Accent2Brush"] = Theme.Accent2; d["Accent3Brush"] = Theme.Accent3;
            d["Accent4Brush"] = Theme.Accent4;
            d["OkBrush"] = Theme.Success; d["WarnBrush"] = Theme.Warning; d["RiskBrush"] = Theme.RiskHigh;
            d["TrackBrush"] = Theme.Track;
            d["ConsoleBgBrush"] = Theme.ConsoleBg; d["ConsoleHeadBrush"] = Theme.ConsoleHead;
            d["TipMore"] = I18n.T("更多操作");
            d["TipDetail"] = I18n.T("查看详情");
            // 托盘菜单这类不在窗口可视树里的弹层，DynamicResource 一路向上找不到窗口资源，
            // 会退到 Application 资源里找；这里同步一份，否则菜单只剩文字、没有底色和边框。
            var app = System.Windows.Application.Current != null ? System.Windows.Application.Current.Resources : null;
            if (app != null)
            {
                foreach (string key in new string[] {
                    "BgBrush", "PanelBrush", "CardBrush", "HoverBrush", "LineBrush",
                    "TextBrush", "SubBrush", "MutedBrush", "AccentBrush", "Accent2Brush",
                    "OkBrush", "WarnBrush", "RiskBrush", "TrackBrush", "ConsoleBgBrush", "ConsoleHeadBrush", "Accent3Brush", "Accent4Brush" })
                    app[key] = d[key];
            }
        }

        void Ui(Action a) { _win.Dispatcher.BeginInvoke(new Action(() => { try { a(); } catch (Exception ex) { AppPaths.Log(ex, "UI"); } })); }

        public void Init()
        {
            long t0 = Prof.Now;
            // UI 停顿看门狗：正常一帧十几毫秒，超过 450 ms 就说明界面线程被什么压住了，
            // 记下时间点，配合 [T] 前缀的各段耗时能直接定位是谁。
            var wd = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(120) };
            long last = Prof.Now;
            wd.Tick += (s, e) =>
            {
                long now = Prof.Now, gap = now - last;
                last = now;
                if (gap > 450) AppPaths.Log("[T] UI 停顿 " + gap + " ms (到 @" + now + ")");
            };
            wd.Start();
            if (Settings.Current.FollowSystemTheme) Settings.Current.Dark = Theme.SystemDark();
            Theme.Apply(Settings.Current.Dark);
            BindThemeResources();
            _win.Title = I18n.T("启点 · 启动管理器");
            var titleLogo = Find<ContentControl>("TitleLogo");
            if (titleLogo != null) titleLogo.Content = Logo.Icon(22);
            InitSplash();
            ApplyWindowChrome();
            // 构造函数里已经设过圆角，这里只补一次（WindowChrome 重新应用后 DWM 有时要重设才生效）
            _win.Dispatcher.BeginInvoke(new Action(ApplyNativeCorner), DispatcherPriority.Loaded);
            _win.Dispatcher.BeginInvoke(new Action(delegate { ApplyWindowTransitions(Shell.Anim()); }), DispatcherPriority.Loaded);
            var aboutLogo = Find<ContentControl>("AboutLogo");
            if (aboutLogo != null) aboutLogo.Content = Logo.Icon(52);

            var list = Find<ListBox>("EntryList");
            // 按像素滚动：修掉「滚到底部留一大块空白」（详见 EnablePixelScroll 的说明）
            EnablePixelScroll(list);
            list.ItemsSource = _view;
            list.MouseDoubleClick += (s, e) => { var it = list.SelectedItem as StartupEntry; if (it != null) ShowDetails(it); };
            // v1.25.8 ③：整行卡片单击进详情。挂 ListBox 一次（隧道 + Up），不随 Recycling 容器回收；
            // 不用 HookCardPress（统计卡专用冒泡式），不挂 Down（那时 ListBoxItem 还未选中）。
            // 注意：UIElement.PreviewMouseLeftButtonUpEvent 在 WPF 是 Direct 策略（实证挂在 ListBox 上收不到
            // 子元素 RaiseEvent），必须用真正 Tunnel 的 Mouse.PreviewMouseUpEvent + ChangedButton 门。
            list.AddHandler(Mouse.PreviewMouseUpEvent,
                            new MouseButtonEventHandler(OnCardPreviewUp), false);
            list.SelectedItem = null;

            _empty = new TextBlock();
            _empty.Text = I18n.T("没有匹配的启动项");
            _empty.FontSize = 13;
            _empty.Foreground = Theme.TextMuted;
            _empty.HorizontalAlignment = HorizontalAlignment.Center;
            // 列表区的 Grid 有三行（筛选 / 批量条 / ListBox）。以前没指定 Grid.Row，空态被塞进第 0 行，
            // 「垂直居中」只在筛选条那几十像素里居中，看着仍贴在页面最上方。挂到 ListBox 所在的行，
            // 再略往下偏一点，空态才真正落在列表可视区中部。
            _empty.VerticalAlignment = VerticalAlignment.Center;
            _empty.Margin = new Thickness(0, 40, 0, 0);
            _empty.Visibility = Visibility.Collapsed;
            var host = list.Parent as Panel;
            if (host != null)
            {
                var grid = host as Grid;
                if (grid != null) Grid.SetRow(_empty, Grid.GetRow(list));
                host.Children.Add(_empty);
            }

            Find<Button>("BtnClose").Click += (s, e) => CloseSmart();
            Find<Button>("BtnMin").Click += (s, e) => App.MinimizeSmart();
            Find<Button>("BtnMax").Click += (s, e) => ToggleMaximize();
            Find<Button>("BtnTheme").Click += (s, e) => ToggleTheme();
            Find<Button>("BtnRefresh").Click += (s, e) => StartScan();
            Find<Button>("BtnAdd").Click += (s, e) => ShowAdd();
            Find<Button>("BtnSettings").Click += (s, e) => ShowPage(1);
            var aboutBtn = Find<Button>("BtnAbout");
            if (aboutBtn != null) aboutBtn.Click += (s, e) => ShowPage(2);
            var logBtn = Find<Button>("BtnLogs");
            if (logBtn != null) logBtn.Click += (s, e) => ShowPage(3);
            t0 = Prof.Span("Init 绑定主界面", t0);
            InitEditorPage();
            InitDetailsPage();
            InitLogPage();
            StartSplash();
            InitSettingsPage();
            t0 = Prof.Span("Init 子页面", t0);
            Find<Button>("BtnWarningClose").Click += (s, e) => { var b = Find<Border>("WarningBar"); if (b != null) b.Visibility = Visibility.Collapsed; };

            var sb = Find<TextBox>("SearchBox");
            var hint = Find<TextBlock>("SearchHint");
            sb.TextChanged += (s, e) =>
            {
                _search = (sb.Text ?? "").Trim();
                if (hint != null) hint.Visibility = _search.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                ApplyFilter();
            };

            var navs = new Dictionary<RadioButton, int>();
            navs[Find<RadioButton>("NavAll")] = -1;
            navs[Find<RadioButton>("NavReg")] = 0;
            navs[Find<RadioButton>("NavFolder")] = 1;
            navs[Find<RadioButton>("NavTask")] = 2;
            navs[Find<RadioButton>("NavHosted")] = 3;
            navs[Find<RadioButton>("NavService")] = 4;
            foreach (var kv in navs)
            {
                var rb = kv.Key; int k = kv.Value;
                if (rb == null) continue;
                // 切来源时恢复该页自己的分类选择，并换上这一页专属的胶囊集合
                rb.Checked += (s, e) =>
                {
                    // 已经在列表页时 ShowPage(0) 的 changed=false 会跳过 SwapPage，
                    // 列表之间切换因此完全没有过渡；这里补一次只做位移的内容进场动画。
                    bool fromList = _page == 0;
                    _kindFilter = k;
                    _stateFilter = k >= 0 ? _stateByKind[k] : 0;
                    BuildChips();
                    UpdateSystemEntry();
                    ShowPage(0);
                    ApplyFilter();
                    if (fromList) AnimateListSwap();
                };
            }
            BuildChips();

            // 分组 / 排序 / 批量：选中行后批量启停，选某个分组时还能整组切
            _sortMode = Settings.Current.SortMode;
            _groupFilter = Settings.Current.GroupFilter ?? "";
            _list = Find<ListBox>("EntryList");
            if (_list != null) _list.SelectionChanged += (s, e) => UpdateBatchBar();
            var groupBox = Find<ComboBox>("GroupBox");
            if (groupBox != null)
                groupBox.SelectionChanged += (s, e) =>
                {
                    if (_syncingCombo) return;
                    var ci = groupBox.SelectedItem as ComboBoxItem;
                    _groupFilter = ci == null || ci.Tag == null ? "" : (string)ci.Tag;
                    Settings.Current.GroupFilter = _groupFilter;
                    Settings.Current.Save();
                    ApplyFilter();
                    AnimateListSwap();
                    UpdateBatchBar();
                };
            var sortBox = Find<ComboBox>("SortBox");
            SyncSortBox();
            if (sortBox != null)
                sortBox.SelectionChanged += (s, e) =>
                {
                    if (_syncingCombo) return;
                    _sortMode = sortBox.SelectedIndex < 0 ? 0 : sortBox.SelectedIndex;
                    Settings.Current.SortMode = _sortMode;
                    Settings.Current.Save();
                    ApplyFilter();
                };
            var bOn = Find<Button>("BtnBatchOn"); if (bOn != null) bOn.Click += (s, e) => BatchEnable(true);
            var bOff = Find<Button>("BtnBatchOff"); if (bOff != null) bOff.Click += (s, e) => BatchEnable(false);
            var bClear = Find<Button>("BtnBatchClear");
            if (bClear != null) bClear.Click += (s, e) => { if (_list != null) _list.SelectedItems.Clear(); UpdateBatchBar(); };
            var gOn = Find<Button>("BtnGroupOn"); if (gOn != null) gOn.Click += (s, e) => GroupEnable(true);
            var gOff = Find<Button>("BtnGroupOff"); if (gOff != null) gOff.Click += (s, e) => GroupEnable(false);
            var bEnt = Find<Button>("BtnSysEntry"); if (bEnt != null) bEnt.Click += (s, e) => OpenSystemEntry();
            var bMore = Find<Button>("BtnBatchMore"); if (bMore != null) bMore.Click += (s, e) => OpenBatchActions();
            UpdateSystemEntry();
            // Extended 模式下 WPF 不默认接管 Ctrl+A，这里补上「全选当前筛选结果」
            if (_list != null) _list.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.A && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    try { _list.SelectAll(); } catch { }
                    e.Handled = true;
                    UpdateBatchBar();
                }
            };

            BindStat("StatReg", 0); BindStat("StatFolder", 1); BindStat("StatTask", 2); BindStat("StatHosted", 3);
            BindStat("StatService", 4);

            // 第六张卡：有开机耗时记录就显示它，没有就显示系统运行时长（可点卡片切换时分秒 / 天数）。
            // 点一下同时向提权代理再要一次开机耗时，切样式和刷新互不干扰。
            var bootCard = Find<Border>("StatBoot");
            if (bootCard != null)
            {
                bootCard.Cursor = System.Windows.Input.Cursors.Hand;
                HookCardPress(bootCard, delegate
                {
                    // 切样式走一小段过渡：数字先淡出，换完文本再淡入上浮，不再一瞬间就变
                    AnimateBootSwitch(delegate
                    {
                        Settings.Current.UptimeMode = Settings.Current.UptimeMode == 1 ? 0 : 1;
                        Settings.Current.Save();
                        UpdateBootCard();
                    });
                    BootStats.RefreshAsync(delegate () { Ui(delegate { UpdateBootCard(); }); });
                });
            }
            UpdateBootCard();
            // 精确到秒的时钟要真的会走：每秒只改一个 TextBlock 的文本，不重扫、不重排其它控件
            _uptimeTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
            _uptimeTimer.Tick += (s, e) => TickUptime();
            _uptimeTimer.Start();
            t0 = Prof.Span("Init 统计卡与导航", t0);

            // 这一段以前全在 UI 线程上跑：Priv.BrokerUp() 等命名管道最多 400 ms，
            // SelfStart.EnsureTaskTarget() 还要起 schtasks —— 实测 357 ms，正好压住刚出现的加载动画，
            // 看起来就是「遮罩卡住不动，然后一下跳进主界面」。现在这里只做零成本的 UI 绑定。
            // 侧栏这张卡只当状态显示：不再整块当按钮、也不再挂一个假的箭头；
            // 真的需要动手时右下角露出一个货真价实的「启用」小按钮。
            var adminAction = Find<Button>("AdminAction");
            if (adminAction != null) adminAction.Click += (s, e) => EnableBroker();
            var adminAction2 = Find<Button>("AdminAction2");
            if (adminAction2 != null) adminAction2.Click += (s, e) => EnableBroker();
            // 这里不能直接 RefreshAdminCard：它要问 SelfStart（schtasks /query）才知道登录任务状态，
            // 又是 100 ms 起步。先摆一句不看磁盘的文案，后台探完再补细节。
            ApplyAdminView(I18n.T(Priv.CanLocal ? "管理员权限" : "普通权限"),
                           I18n.T(Priv.CanLocal ? "全部来源均可读写" : "特权操作需要提权代理"),
                           Priv.CanLocal, !Priv.CanLocal,
                           I18n.T(Priv.CanLocal ? "全部来源均可读写" : "启用后可管理 HKLM 与任务计划"));
            SyncTitleIcons();
            Task.Run(delegate () { InitPrivilegeAsync(); });

            // 检查更新：设置页与关于页共用一套状态；按设置的间隔定时检查
            InitUpdateCard();
            if (Settings.Current.CheckUpdate && UpdateChecker.Due(Settings.Current.LastUpdateCheck, Settings.Current.UpdateHours))
                CheckUpdateAsync(true);

            var tabInfo = Find<RadioButton>("TabInfo");
            if (tabInfo != null) tabInfo.Checked += (s, e) => { if (!_syncAboutTab) ShowAboutTab(0); };
            var tabFaq = Find<RadioButton>("TabFaq");
            if (tabFaq != null) tabFaq.Checked += (s, e) => { if (!_syncAboutTab) ShowAboutTab(1); };
            var tabLog = Find<RadioButton>("TabLog");
            if (tabLog != null) tabLog.Checked += (s, e) => { if (!_syncAboutTab) ShowAboutTab(2); };
            var copyLic = Find<Button>("BtnCopyLicense");
            if (copyLic != null) copyLic.Click += (s, e) => CopyLicense();
            var gh = Find<Button>("BtnOpenGithub");
            if (gh != null) gh.Click += (s, e) => OpenUrl(ProjectUrl);

            _win.StateChanged += (s, e) => { UpdateChromeMargin(); SyncTitleIcons(); };
            _win.Closing += (s, e) => { SaveWindowState(); };

            var vb = Find<TextBlock>("VersionBadge");
            if (vb != null)
            {
                // v1.26.2 R3-01/03：完整文案不省略形态；德语等长译由 XAML 的 MaxWidth /
                // TextTrimming 护栏兜底，ToolTip 承载同串，避免挤压标题栏相邻控件。
                vb.Text = VersionLabel();
                vb.ToolTip = VersionLabel();
            }

            t0 = Prof.Span("Init 管理员与托盘状态", t0);
            SetStatus(I18n.T("就绪") + " · " + I18n.T("正在扫描启动项…"));
            NoteApplyResult();   // 放在状态栏初始文案之后，保证失败回执不会被覆盖
            // 启动必定扫描一次，但要等首帧画完：splash 的滑动动画先跑起来，别跟加载抢 CPU
            _win.Dispatcher.BeginInvoke(new Action(StartScan), DispatcherPriority.ApplicationIdle);
        }

        void UpdateChromeMargin()
        {
            var root = Find<Border>("RootBorder");
            if (root == null) return;
            // 最大化尺寸已经钉在工作区上，不再需要 8 px 外扩补偿；留 0 免得四周多出一圈底色边框
            if (_win.WindowState == WindowState.Maximized) root.BorderThickness = new Thickness(0);
            else root.BorderThickness = new Thickness(1);

            root.CornerRadius = new CornerRadius(0);
            var chrome = WindowChrome.GetWindowChrome(_win);
            if (chrome != null) chrome.CornerRadius = new CornerRadius(0);
        }


        // ---- 最大化时别越过工作区 ----
        // WindowStyle=None + WindowChrome 的窗口最大化时会被外扩一圈（给缩放手柄预留），
        // 底边因此落到任务栏下面，状态栏最下面几个像素就被切掉一点。
        // 在 WM_GETMINMAXINFO 里把最大化尺寸钉死在显示器工作区，切边问题消失。
        const int WM_GETMINMAXINFO = 0x0024;
        const int WM_SIZING = 0x0214;
        const int MONITOR_DEFAULTTONEAREST = 2;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct POINT { public int X; public int Y; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMaxTrackSize;   // Win32 顺序：max 在前、min 在后，别调换
            public POINT ptMinTrackSize;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

        bool _maxHooked;

        void HookMaximize()
        {
            if (_maxHooked) return;
            try
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(_win).EnsureHandle();
                var src = System.Windows.Interop.HwndSource.FromHwnd(hwnd);
                if (src == null) return;
                src.AddHook(MaxWndProc);
                _maxHooked = true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "最大化钩子"); }
        }

        /// <summary>
        /// 窗口最小尺寸（物理像素）。MinWidth/MinHeight 是 DIP，Win32 的尺寸约束都是设备像素，
        /// 必须按当前 PresentationSource 的缩放换算；取不到时按 100% 处理并留一道下限兜底。
        /// </summary>
        void MinTrackPx(out int w, out int h)
        {
            double sx = 1, sy = 1;
            var ps = System.Windows.PresentationSource.FromVisual(_win);
            if (ps != null && ps.CompositionTarget != null)
            {
                var m = ps.CompositionTarget.TransformToDevice;
                if (m.M11 > 0) sx = m.M11;
                if (m.M22 > 0) sy = m.M22;
            }
            double mw = _win.MinWidth, mh = _win.MinHeight;
            if (double.IsNaN(mw) || mw < 900) mw = 1360;
            if (double.IsNaN(mh) || mh < 600) mh = 860;
            w = (int)Math.Ceiling(mw * sx);
            h = (int)Math.Ceiling(mh * sy);
        }

        IntPtr MaxWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // 系统主题（Windows 设置里切深浅色）会广播 WM_SETTINGCHANGE，
            // 开着「跟随系统深浅色」时立刻跟上，不用重启软件。绝不吞消息。
            if (msg == 0x001A)
            {
                try
                {
                    var st = Settings.Current;
                    if (st.FollowSystemTheme)
                    {
                        bool d = Theme.SystemDark();
                        if (d != st.Dark) { st.Dark = d; st.Save(); ApplyTheme(); }
                    }
                }
                catch { }
                return IntPtr.Zero;
            }
            // 第二道防线：用户拖拽边框时系统发 WM_SIZING，直接把矩形夹到最小尺寸。
            // 拖左边/上边时改 Left/Top 而不是 Right/Bottom，窗口才不会一边缩一边漂移。
            if (msg == WM_SIZING)
            {
                try
                {
                    int mw, mh; MinTrackPx(out mw, out mh);
                    var r = (RECT)System.Runtime.InteropServices.Marshal.PtrToStructure(lParam, typeof(RECT));
                    int edge = wParam.ToInt32();
                    bool change = false;
                    if (r.Right - r.Left < mw)
                    {
                        if (edge == 1 || edge == 4 || edge == 7) r.Left = r.Right - mw;
                        else r.Right = r.Left + mw;
                        change = true;
                    }
                    if (r.Bottom - r.Top < mh)
                    {
                        if (edge == 3 || edge == 4 || edge == 5) r.Top = r.Bottom - mh;
                        else r.Bottom = r.Top + mh;
                        change = true;
                    }
                    if (change) System.Runtime.InteropServices.Marshal.StructureToPtr(r, lParam, true);
                }
                catch (Exception ex) { AppPaths.Log(ex, "拖拽尺寸夹紧"); }
                return IntPtr.Zero;
            }
            if (msg != WM_GETMINMAXINFO) return IntPtr.Zero;
            try
            {
                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                var mi = new MONITORINFO();
                mi.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFO));
                if (!GetMonitorInfo(monitor, ref mi)) return IntPtr.Zero;
                var mmi = (MINMAXINFO)System.Runtime.InteropServices.Marshal.PtrToStructure(lParam, typeof(MINMAXINFO));
                mmi.ptMaxPosition.X = mi.rcWork.Left - mi.rcMonitor.Left;
                mmi.ptMaxPosition.Y = mi.rcWork.Top - mi.rcMonitor.Top;
                mmi.ptMaxSize.X = mi.rcWork.Right - mi.rcWork.Left;
                mmi.ptMaxSize.Y = mi.rcWork.Bottom - mi.rcWork.Top;
                // 第一道防线：显式写 ptMinTrackSize（按 DPI 换算），并且【不吞消息】。
                // 以前这里标 handled=true，WPF 与 WindowChrome 就完全收不到 WM_GETMINMAXINFO，
                // 最小尺寸只剩这一处手写值，任何一环（DPI、MinWidth 被改、hook 顺序）出问题
                // 窗口就能被无限拖小 —— 这正是反复修不好的原因。现在让默认窗口过程继续处理，
                // 它会按 WPF 自己的 MinWidth/MinHeight 再写一遍，两者取较大值由系统保证。
                int mw, mh; MinTrackPx(out mw, out mh);
                mmi.ptMinTrackSize.X = Math.Max(mmi.ptMinTrackSize.X, mw);
                mmi.ptMinTrackSize.Y = Math.Max(mmi.ptMinTrackSize.Y, mh);
                System.Runtime.InteropServices.Marshal.StructureToPtr(mmi, lParam, true);
            }
            catch (Exception ex) { AppPaths.Log(ex, "最大化尺寸"); }
            return IntPtr.Zero;
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll", PreserveSig = true)]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        bool _cornerOnce;
        void FirstActivateCorner(object s, EventArgs e)
        {
            if (_cornerOnce) return;
            _cornerOnce = true;
            ApplyCorner(_win);
            _win.Activated -= FirstActivateCorner;
        }

        /// <summary>Win11 用系统圆角（DWMWA_WINDOW_CORNER_PREFERENCE），Win10 及更早保持直角。</summary>
        void ApplyNativeCorner() { ApplyCorner(_win); }

        /// <summary>
        /// 提前把窗口圆角偏好交给 DWM。取 Handle 会顺带创建 HWND，所以在 Show 之前调用也有效，
        /// 首帧就是圆的；重复调用无害，主题切换或重设 WindowChrome 之后可以再调一次补上。
        /// </summary>
        static bool _cornerLogged;
        public static void ApplyCorner(Window win)
        {
            // WindowInteropHelper.Handle 不会替你建窗口，未显示时返回 0；要首帧就圆必须先 EnsureHandle 把 HWND 建出来。
            // DWMWA_WINDOW_CORNER_PREFERENCE 在 Win10 上是未知属性（返回错误码，无副作用），所以门限放宽到 Win10。
            if (win == null || !OsInfo.IsWin10) return;
            try
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
                if (hwnd == IntPtr.Zero) return;
                int pref = 2; // DWMWCP_ROUND
                int ret = DwmSetWindowAttribute(hwnd, 33, ref pref, sizeof(int));
                if (!_cornerLogged)
                {
                    _cornerLogged = true;
                    AppPaths.Log("系统圆角已应用 hwnd=" + hwnd + " ret=" + ret + (win.IsVisible ? "（窗口已显示）" : "（显示前）"));
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "圆角"); }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

        /// <summary>
        /// 窗口的 HWND 在构造期就被 ApplyCorner 的 EnsureHandle 提前建好，
        /// WPF 不会再走 WindowStartupLocation.CenterScreen 的定位逻辑，结果窗口固定落在 (0,0)。
        /// 之前只在 Show 前按 DIP 写 Left/Top，Show 时 WPF 仍可能把窗口放回 (0,0)，
        /// 且 SystemParameters.WorkArea 只描述主屏、随 DPI 缩放换算，多显示器与高 DPI 下都会偏。
        /// 这里直接用 HWND 所在显示器的物理工作区 + SetWindowPos 定位，再把等价的 DIP 值
        /// 同步回 Left/Top 保持一致；Show 前后各调一次，首帧与稳定帧都在屏幕正中。
        /// </summary>
        public static void CenterOnScreen(Window win)
        {
            try
            {
                if (win == null || win.WindowState == WindowState.Maximized) return;
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
                if (hwnd == IntPtr.Zero)
                {
                    // HWND 尚未建立（理论上不会走到）：退回 DIP 方案
                    var wa = SystemParameters.WorkArea;
                    double dw = win.Width, dh = win.Height;
                    if (double.IsNaN(dw) || dw <= 0) dw = win.MinWidth;
                    if (double.IsNaN(dh) || dh <= 0) dh = win.MinHeight;
                    win.Left = wa.Left + Math.Max(0, (wa.Width - dw) / 2);
                    win.Top = wa.Top + Math.Max(0, (wa.Height - dh) / 2);
                    return;
                }
                RECT r;
                if (!GetWindowRect(hwnd, out r)) return;
                int w = r.Right - r.Left, h = r.Bottom - r.Top;
                if (w <= 0 || h <= 0) return;
                IntPtr mon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                var mi = new MONITORINFO();
                mi.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFO));
                if (!GetMonitorInfo(mon, ref mi)) return;
                int x = mi.rcWork.Left + Math.Max(0, (mi.rcWork.Right - mi.rcWork.Left - w) / 2);
                int y = mi.rcWork.Top + Math.Max(0, (mi.rcWork.Bottom - mi.rcWork.Top - h) / 2);
                SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                double sx = 1, sy = 1;
                var ps = System.Windows.PresentationSource.FromVisual(win);
                if (ps != null && ps.CompositionTarget != null)
                {
                    var m = ps.CompositionTarget.TransformToDevice;
                    sx = m.M11; sy = m.M22;
                }
                if (sx > 0 && sy > 0) { win.Left = x / sx; win.Top = y / sy; }
            }
            catch { }
        }

        /// <summary>
        /// 列表默认按「项」逻辑滚动（CanContentScroll=True），而每张卡片高度会因风险提示换行而不同。
        /// 滚到底时 VerticalOffset 只能取整数项，最后一项贴不住底边，剩下的视口高度就是那段空白；
        /// 空白大小随分辨率 / DPI / 字体变化，改 Margin 或 Padding 的数值治不了根。
        /// .NET 4.5+ 的 VirtualizingPanel.ScrollUnit=Pixel 让虚拟化面板按像素滚动且仍虚拟化，
        /// 这里用反射设置，纯 .NET 4.0 上取不到该 API 就安静保留原行为。
        /// </summary>
        static void EnablePixelScroll(ListBox list)
        {
            try
            {
                var t = typeof(VirtualizingPanel);
                var m = t.GetMethod("SetScrollUnit", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (m == null) return;
                var ps = m.GetParameters();
                if (ps.Length != 2 || !ps[1].ParameterType.IsEnum) return;
                object pixel = Enum.Parse(ps[1].ParameterType, "Pixel");
                m.Invoke(null, new object[] { list, pixel });
            }
            catch (Exception ex) { AppPaths.Log(ex, "像素滚动"); }
        }

        /// <summary>窗口最小尺寸就是默认打开尺寸（1360×860），不能再往小拖；小屏时按工作区收一点，避免超出屏幕。</summary>
        void ApplyWindowChrome()
        {
            var wa = SystemParameters.WorkArea;
            double minW = 1360, minH = 860;
            if (wa.Width > 200) minW = Math.Min(minW, wa.Width - 40);
            if (wa.Height > 200) minH = Math.Min(minH, wa.Height - 40);
            // 小屏收窄也要有下限：否则工作区异常/多显示器切换时会把最小尺寸压到接近 0，
            // 表现同样是「窗口能一直缩下去」。
            minW = Math.Max(900, minW);
            minH = Math.Max(600, minH);
            _win.MinWidth = minW;
            _win.MinHeight = minH;
            // v1.25.8 R1：Program.cs:208 在 Init() 之前用 XAML 的 MinWidth 把 Width 抬到 1360，
            // 本函数按工作区夹小 MinWidth/MinHeight 之后，必须把 Width/Height 一并收敛到
            // [minW, wa.Width] / [minH, wa.Height]，否则小工作区上窗口会越过工作区被切。
            double capW = wa.Width > 200 ? wa.Width : double.PositiveInfinity;
            double capH = wa.Height > 200 ? wa.Height : double.PositiveInfinity;
            if (!double.IsNaN(_win.Width)) _win.Width = Math.Max(minW, Math.Min(_win.Width, capW));
            if (!double.IsNaN(_win.Height)) _win.Height = Math.Max(minH, Math.Min(_win.Height, capH));
            Shell.CenterOnScreen(_win);

            var root = Find<Border>("RootBorder");
            if (root != null) root.CornerRadius = new CornerRadius(0);
            var chrome = WindowChrome.GetWindowChrome(_win);
            if (chrome != null) chrome.CornerRadius = new CornerRadius(0);
        }

        /// <summary>动画总开关：用户设置优先，自检截图模式只在本次进程内临时关闭，绝不改配置。</summary>
        public static bool Anim() { return Settings.Current.Animate && !App.SuppressAnimation; }

        /// <summary>
        /// 窗口过渡开关。动画总开关关掉时（截图、低配机），把系统的最大化/还原过渡一并禁用，
        /// 免得界面其它动效停了、窗口还在自己缩放。
        /// </summary>
        void ApplyWindowTransitions(bool enabled)
        {
            try
            {
                var helper = new System.Windows.Interop.WindowInteropHelper(_win);
                IntPtr hwnd = helper.Handle;
                if (hwnd == IntPtr.Zero) return;
                int off = enabled ? 0 : 1;
                DwmSetWindowAttribute(hwnd, 3, ref off, sizeof(int));   // DWMWA_TRANSITIONS_FORCEDISABLED
            }
            catch (Exception ex) { AppPaths.Log(ex, "窗口过渡"); }
        }

        /// <summary>
        /// 最大化 / 还原直接切 WindowState：窗口挂着 WindowChrome，本身就是带真框架的窗口，
        /// DWM 那条缩放过渡本来就能用。1.4 里我们反过来用 SetWindowPos 逐帧顶窗口，
        /// 把系统动画盖成一段明显的卡顿；1.5.0 全部删掉，交回系统。
        /// </summary>
        void ToggleMaximize()
        {
            _win.WindowState = _win.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        /// <summary>默认自己想办法提权：登记过登录任务就让计划任务把代理静默拉起来，不打扰用户。</summary>
        /// <summary>
        /// 初始化提权状态的后台部分：探测代理、修正登录任务指向，再把结果推回界面。
        /// 这些都要等慢 IO（命名管道 Ping、schtasks），放在 UI 线程上就是一次 350 ms 的硬停顿。
        /// </summary>
        void InitPrivilegeAsync()
        {
            bool broker = false, changed = false;
            try { broker = Priv.CanLocal || Priv.BrokerUp(); } catch { }
            try { changed = Settings.Current.AdminAutostart && SelfStart.EnsureTaskTarget(); } catch { }
            Ui(delegate
            {
                _brokerUp = broker;
                RefreshAdminCard(broker);
                SyncSettingsPage();
                if (changed) SetStatus(I18n.T("已把登录任务指向当前程序"));
            });
            // 提权入口全局只留侧栏这一张卡片，设置页不再放第二个「管理员开关」。
            if (!broker) AutoBroker();
            // 代理就绪后向它要一次开机耗时（复用现有管道，不新开 UAC；代理没起来就静默跳过）
            BootStats.RefreshAsync(delegate () { Ui(delegate { UpdateBootCard(); }); });
        }

        /// <summary>
        /// 全自动提权：登录任务已经指向本程序且参数是 --broker，就让计划任务把代理静默拉起来，
        /// 连 UAC 都不出现；只有便携版第一次运行（还没建过任务）才弹一次。代理起来后自己会补好任务。
        /// </summary>
        void AutoBroker()
        {
            if (!Settings.Current.AutoBroker) return;
            Task.Run(delegate
            {
                try
                {
                    if (Priv.BrokerUp()) { Ui(delegate { RefreshAdminCard(); }); return; }
                    if (Priv.CanLocal)
                    {
                        // 界面自己就是管理员：顺手把任务补齐，下次开机不必再升
                        if (!SelfStart.TaskMatchesArgs() || !SelfStart.TaskMatchesExe(SelfStart.TaskCommand()))
                            SelfStart.CreateTask();
                        Ui(delegate { RefreshAdminCard(); });
                        return;
                    }
                    // 只要登录任务在，它就是 HighestAvailable：触发它，进程由任务计划拉起，全程不弹 UAC。
                    // 任务还指向旧路径/旧参数也先试——拉起来的照样是提权代理，它进场后会自己把任务改对。
                    bool started = false;
                    if (SelfStart.IsTaskInstalled())
                    {
                        started = SelfStart.TriggerTask();
                        for (int i = 0; started && i < 12 && !Priv.BrokerUp(); i++) System.Threading.Thread.Sleep(250);
                        started = Priv.BrokerUp();
                        if (started) AppPaths.Log("提权代理：由登录任务静默拉起（全程没有 UAC）");
                        else AppPaths.Log("登录任务没能拉起代理，改用 UAC");
                    }
                    if (!started)
                    {
                        Ui(delegate { SetStatus(I18n.T("正在启用提权代理…")); });
                        bool ok = Broker.StartElevated();
                        AppPaths.Log(ok ? "首次启用提权代理：UAC 已确认" : "首次启用提权代理：UAC 未确认");
                        if (!ok) { Ui(delegate { RefreshAdminCard(); }); return; }
                    }
                    Ui(delegate { RefreshAdminCard(); });
                }
                catch (Exception ex) { AppPaths.Log(ex, "自动启用提权代理"); }
            });
        }

        void TryRunBrokerTask()
        {
            try
            {
                if (!SelfStart.TaskMatchesArgs())
                {
                    // 旧版任务跑的是 --minimized，拉起来是个静默的管理员窗口，不是代理；宁可不动
                    AppPaths.Log("登录任务参数不是 " + SelfStart.TaskArgs + "，跳过自动拉起（启用提权代理时会重建）");
                    return;
                }
                string output;
                int code = SelfStart.Run("schtasks.exe", "/run /tn \"" + SelfStart.TaskName + "\"", out output);
                if (code != 0)
                {
                    AppPaths.Log("自动拉起提权代理失败: " + output);
                    return;
                }
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
                t.Tick += delegate { t.Stop(); RefreshAdminCard(); };
                t.Start();
            }
            catch (Exception ex) { AppPaths.Log(ex, "自动拉起提权代理"); }
        }

        /// <summary>
        /// 启动遮罩的 logo：只画矢量图、不碰 IO，所以能在 win.Show() 之前调用，
        /// 首帧里图标与标题是同一帧出现的（以前在 Init 里挂，晚一帧，看着像「字先出来、图标后到」）。
        /// </summary>
        public void InitSplash()
        {
            var logo = Find<ContentControl>("SplashLogo");
            if (logo != null && logo.Content == null) logo.Content = Logo.Icon(64);
            var hint = Find<TextBlock>("SplashHint");
            if (hint != null) hint.Text = I18n.T("正在扫描四类启动项…");
        }

        /// <summary>
        /// 把首帧真正提交出去再继续初始化：Show() 只是把窗口排进队列，不泵一次消息的话，
        /// 构造函数里那一长串初始化会全压在首帧之前，用户看到的就是「点了没反应 → 不动 → 直接进主界面」。
        /// </summary>
        public static void PumpFirstFrame(Window win)
        {
            if (win == null) return;
            try { win.Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.Render); }
            catch (Exception ex) { AppPaths.Log(ex, "首帧"); }
        }

        readonly System.Diagnostics.Stopwatch _splashClock = new System.Diagnostics.Stopwatch();
        bool _splashDone, _splashWaiting;
        bool _brokerUp;   // 后台探测到的提权代理状态：UI 线程上不再 Ping 那 400 ms

        /// <summary>是否具备特权：只读缓存，绝不在 UI 线程上等命名管道（Priv.BrokerUp() 最坏 400 ms，启动时那一下正好卡在遮罩里）。</summary>
        bool Privileged { get { return Priv.CanLocal || _brokerUp; } }

        /// <summary>遮罩至少露这么久：扫描再快也不至于一闪而过，动画要看得见。</summary>
        int MinSplashMs { get { return Shell.Anim() ? 620 : 220; } }

        /// <summary>启动遮罩：logo 进度条来回滑动，扫描结束（且露够最短时间）后淡出。</summary>
        void StartSplash()
        {
            if (!_splashClock.IsRunning) _splashClock.Start();
            var bar = Find<Border>("SplashBar");
            if (bar != null && Shell.Anim())
            {
                var tt = bar.RenderTransform as TranslateTransform;
                if (tt == null) { tt = new TranslateTransform(); bar.RenderTransform = tt; }
                var anim = new DoubleAnimation(0, 150, TimeSpan.FromMilliseconds(700))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
                };
                tt.BeginAnimation(TranslateTransform.XProperty, anim);
            }
            // 兜底：8 秒内没扫完也要放行
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
            t.Tick += (s, e) => { t.Stop(); EndSplash(); };
            t.Start();
        }

        /// <summary>扫描结束后淡出启动遮罩；没露够最短时间就先等一会儿再淡。</summary>
        public void EndSplash()
        {
            if (_splashDone || _splashWaiting) return;
            int left = _splashClock.IsRunning ? MinSplashMs - (int)_splashClock.ElapsedMilliseconds : 0;
            if (left > 0)
            {
                _splashWaiting = true;
                var hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(left) };
                hold.Tick += (s, e) => { hold.Stop(); _splashWaiting = false; EndSplash(); };
                hold.Start();
                return;
            }
            _splashDone = true;
            var splash = Find<Grid>("Splash");
            if (splash == null) return;
            AppPaths.Log("启动遮罩 " + _splashClock.ElapsedMilliseconds + " ms");
            if (!Shell.Anim()) { splash.Visibility = Visibility.Collapsed; return; }
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            fade.Completed += (s, e) => splash.Visibility = Visibility.Collapsed;
            splash.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        void BindStat(string name, int kind)
        {
            var b = Find<Border>(name);
            if (b == null) return;
            // 统计卡点一下就按这个来源筛选：和侧栏 RadioButton 走同一套状态，页面过渡复用 ShowPage。
            b.Cursor = System.Windows.Input.Cursors.Hand;
            b.ToolTip = I18n.T("点一下按这个来源筛选");
            HookCardPress(b, delegate
            {
                _kindFilter = kind;
                _stateFilter = _stateByKind[kind];
                BuildChips();
                ShowPage(0);
                SyncNavHighlight(0);
                ApplyFilter();
            });
        }

        /// <summary>统计卡是 Border，没有按钮的 IsPressed；给六张卡补统一的按下反馈（轻微缩小 + 变暗）。</summary>
        void HookCardPress(Border b, Action click)
        {
            if (b == null) return;
            b.RenderTransformOrigin = new Point(0.5, 0.5);
            b.RenderTransform = new ScaleTransform(1, 1);
            b.MouseLeftButtonDown += (s, e) => PressCard(b, true);
            b.MouseLeftButtonUp += (s, e) => { PressCard(b, false); if (click != null) click(); };
            b.MouseLeave += (s, e) => PressCard(b, false);
        }

        void PressCard(Border b, bool down)
        {
            var st = b.RenderTransform as ScaleTransform;
            if (st == null) return;
            double to = down ? 0.965 : 1.0;
            b.Opacity = down ? 0.86 : 1.0;
            if (!Shell.Anim()) { st.ScaleX = to; st.ScaleY = to; return; }
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var ax = new DoubleAnimation(st.ScaleX, to, TimeSpan.FromMilliseconds(90)) { EasingFunction = ease };
            var ay = new DoubleAnimation(st.ScaleY, to, TimeSpan.FromMilliseconds(90)) { EasingFunction = ease };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, ax);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, ay);
        }

        /// <summary>切换时长样式时给数字一小段淡出 / 淡入上浮，与页面过渡同一套曲线；动画关闭时直接换。</summary>
        void AnimateBootSwitch(Action mid)
        {
            var tb = Find<TextBlock>("StatBootN");
            if (tb == null || !Shell.Anim()) { if (mid != null) mid(); return; }
            // 快速连点：清掉上一次尚未完成的淡出，别让 _uptimeAnimating 卡在 true
            if (_uptimeAnimating)
            {
                tb.BeginAnimation(UIElement.OpacityProperty, null);
                tb.Opacity = 1;
                _uptimeAnimating = false;
            }
            _uptimeAnimating = true;
            var tt = tb.RenderTransform as TranslateTransform;
            if (tt == null) { tt = new TranslateTransform(); tb.RenderTransform = tt; }
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(110)) { EasingFunction = ease };
            fadeOut.Completed += (s, e) =>
            {
                if (mid != null) mid();
                tt.Y = 10;
                var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease };
                var slide = new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease };
                fadeIn.Completed += (s2, e2) => { _uptimeAnimating = false; };
                tb.BeginAnimation(UIElement.OpacityProperty, fadeIn);
                tt.BeginAnimation(TranslateTransform.YProperty, slide);
            };
            tb.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }

        public void ToggleTheme()
        {
            Settings.Current.Dark = !Settings.Current.Dark;
            Settings.Current.Save();
            ApplyTheme();
        }

        /// <summary>标题栏按钮跟着状态走：深色显示太阳（点了切浅色），浅色显示月亮；最大化后换成「还原」图标。</summary>
        void SyncTitleIcons()
        {
            var sun = Find<System.Windows.Shapes.Path>("ThemeSunIcon");
            var moon = Find<System.Windows.Shapes.Path>("ThemeMoonIcon");
            bool dark = Settings.Current.Dark;
            if (sun != null) sun.Visibility = dark ? Visibility.Visible : Visibility.Collapsed;
            if (moon != null) moon.Visibility = dark ? Visibility.Collapsed : Visibility.Visible;
            var themeBtn = Find<Button>("BtnTheme");
            if (themeBtn != null) themeBtn.ToolTip = I18n.T(dark ? "切换到浅色" : "切换到深色");
            bool maxed = _win.WindowState == WindowState.Maximized;
            var maxIcon = Find<System.Windows.Shapes.Path>("MaxIcon");
            if (maxIcon != null)
            {
                var geo = _win.TryFindResource(maxed ? "IcoRestore" : "IcoMax") as Geometry;
                if (geo != null) maxIcon.Data = geo;
            }
            var maxBtn = Find<Button>("BtnMax");
            if (maxBtn != null) maxBtn.ToolTip = I18n.T(maxed ? "还原" : "最大化");
        }

        Image _snap;

        /// <summary>主题切换：先把旧画面抓成快照，换肤后让快照淡出，形成一次真正的交叉溶解，减轻深浅色硬切带来的刺眼感。</summary>
        public void ApplyTheme()
        {
            if (_snap == null) _snap = Find<Image>("ThemeSnap");
            var el = _win.Content as FrameworkElement;
            if (_snap == null || el == null || !Shell.Anim() || el.ActualWidth < 2)
            {
                SwapTheme();
                return;
            }

            RenderTargetBitmap shot = null;
            try
            {
                int w = (int)Math.Ceiling(el.ActualWidth), h = (int)Math.Ceiling(el.ActualHeight);
                _snap.Visibility = Visibility.Collapsed;
                shot = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                shot.Render(el);
            }
            catch { shot = null; }

            SwapTheme();
            if (shot == null) return;

            _snap.BeginAnimation(UIElement.OpacityProperty, null);
            _snap.Source = shot;
            _snap.Opacity = 1;
            _snap.Visibility = Visibility.Visible;

            var fade = new DoubleAnimation
            {
                From = 1,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(380),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            fade.Completed += (s, e) =>
            {
                _snap.BeginAnimation(UIElement.OpacityProperty, null);
                _snap.Visibility = Visibility.Collapsed;
                _snap.Source = null;
            };
            _snap.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        static readonly DependencyProperty[] BrushProps = new DependencyProperty[]
        {
            Control.BackgroundProperty, Control.ForegroundProperty, Control.BorderBrushProperty,
            TextBlock.BackgroundProperty, TextBlock.ForegroundProperty, TextBlock.TextDecorationsProperty,
            Panel.BackgroundProperty, Border.BackgroundProperty, Border.BorderBrushProperty,
            Shape.FillProperty, Shape.StrokeProperty
        };

        /// <summary>代码里赋的 Theme.X 是本地值，换主题不会自己更新；这里按旧画刷→新画刷把整棵树重刷一遍。
        /// DynamicResource 的绑定值读出来不是 SolidColorBrush，会自动跳过。</summary>
        void Retint(DependencyObject node, Dictionary<Brush, Brush> map)
        {
            if (node == null || !(node is Visual || node is System.Windows.Media.Media3D.Visual3D)) return;
            int n = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < n; i++) Retint(VisualTreeHelper.GetChild(node, i), map);
            foreach (var dp in BrushProps)
            {
                object v = node.ReadLocalValue(dp);
                if (v == DependencyProperty.UnsetValue) continue;
                var br = v as SolidColorBrush;
                if (br == null) continue;
                Brush nb;
                if (!map.TryGetValue(br, out nb)) continue;
                try { node.SetValue(dp, nb); } catch { }
            }
        }

        void SwapTheme()
        {
            var olds = new Brush[] { Theme.Bg, Theme.Panel, Theme.Card, Theme.CardHover, Theme.Border, Theme.TextMain, Theme.TextSub, Theme.TextMuted, Theme.Accent, Theme.Accent2, Theme.Accent3, Theme.Accent4, Theme.Success, Theme.Warning, Theme.RiskHigh, Theme.RiskMed, Theme.RiskLow, Theme.Track };
            Theme.Apply(Settings.Current.Dark);
            var news = new Brush[] { Theme.Bg, Theme.Panel, Theme.Card, Theme.CardHover, Theme.Border, Theme.TextMain, Theme.TextSub, Theme.TextMuted, Theme.Accent, Theme.Accent2, Theme.Accent3, Theme.Accent4, Theme.Success, Theme.Warning, Theme.RiskHigh, Theme.RiskMed, Theme.RiskLow, Theme.Track };
            var map = new Dictionary<Brush, Brush>();
            for (int i = 0; i < olds.Length; i++) if (olds[i] != null && !map.ContainsKey(olds[i])) map[olds[i]] = news[i];
            BindThemeResources();
            Dialogs.ResetStyles();
            // 011：Dlg 是独立 Window，不在 _all 里；用同一份 olds→news map 刷新已打开弹窗。
            Dialogs.RefreshOpen(map);
            foreach (var e in _all) e.RefreshBrushes();
            if (_empty != null) _empty.Foreground = Theme.TextMuted;
            var dot = Find<Ellipse>("AdminDot");
            if (dot != null) dot.Fill = Privileged ? Theme.Success : Theme.Warning;
            var dot2 = Find<Ellipse>("AdminDot2");
            if (dot2 != null) dot2.Fill = Privileged ? Theme.Success : Theme.Warning;
            var bar = Find<Border>("WarningBar");
            if (bar != null) bar.BorderBrush = Theme.Warning;
            Retint(_win, map);
            if (_page == 2) BuildAbout();
            if (_page == 1) SyncSettingsPage();
            if (_page == 3) BuildLogPage();
            SyncTitleIcons();
        }

        /// <summary>
        /// 启用提权代理：只弹一次 UAC 拉起常驻的 --broker 实例，之后特权写操作走命名管道交给它，
        /// 主窗口保持原样——不再像旧版那样整窗重启、丢界面状态。
        /// </summary>
        void EnableBroker()
        {
            if (Priv.CanLocal) { RefreshAdminCard(); SyncSettingsPage(); return; }
            if (Priv.BrokerUp())
            {
                SetStatus(I18n.T("提权代理已在运行"));
                RefreshAdminCard(); SyncSettingsPage();
                return;
            }
            SetStatus(I18n.T("正在请求管理员权限…"));
            bool ok = Broker.StartElevated();
            RefreshAdminCard();
            SyncSettingsPage();
            SetStatus(ok ? I18n.T("提权代理已就绪，特权操作会自动交给它")
                         : I18n.T("提权没有完成：请在 UAC 提示里点「是」，或以管理员身份运行启点。"));
            // 代理在线后顺手登记登录任务：下次开机直接就是就绪状态，用户不用再点一次
            if (ok)
            {
                try
                {
                    if (!SelfStart.TaskMatchesArgs())
                    {
                        bool made = SelfStart.CreateTask();
                        if (!made) AppPaths.Log("提权代理登录任务创建失败");
                    }
                    else if (!Settings.Current.AdminAutostart)
                    {
                        Settings.Current.AdminAutostart = true;
                        Settings.Current.Save();
                    }
                    RefreshAdminCard();
                }
                catch (Exception ex) { AppPaths.Log(ex, "登记提权代理登录任务"); }
            }
        }

        void SaveWindowState()
        {
            var st = Settings.Current;
            if (_win.WindowState == WindowState.Normal)
            {
                st.WindowW = _win.Width; st.WindowH = _win.Height;
            }
            st.Maximized = _win.WindowState == WindowState.Maximized;
            st.Save();
        }

        void CloseSmart() { App.RequestClose(); }

        // ================= 扫描 =================
        public void StartScan()
        {
            if (_scanning) return;
            _scanning = true;
            SetStatus(I18n.T("正在扫描启动项…"));
            Task.Run(() =>
            {
                long tScan = Prof.Now;
                // 第二阶段（任务计划）不依赖第一阶段：一起开跑，别串在后面当尾巴。
                // 任务计划现在是一次 schtasks 导出全部 XML（~170 ms），不再是 13 次进程启动的 900 ms。
                ScanResult taskRes = null;
                var taskJob = Task.Run(delegate ()
                {
                    try { taskRes = Scanner.ScanTasks(s => Ui(() => SetStatus(s))); }
                    catch (Exception ex) { AppPaths.Log(ex, "扫描任务计划"); }
                });
                // 第一阶段：注册表 + 文件夹 + 托管（不校验签名），先让界面亮出来
                ScanResult fast = null; string err = null;
                try { fast = Scanner.ScanFast(s => Ui(() => SetStatus(s))); }
                catch (Exception ex) { err = ex.Message; AppPaths.Log(ex, "扫描"); }

                if (fast == null)
                {
                    Ui(() =>
                    {
                        _scanning = false;
                        SetStatus(I18n.T("扫描失败") + "：" + err);
                        ShowMessage(I18n.T("扫描失败"), err, true);
                    });
                    return;
                }

                tScan = Prof.Span("扫描·第一阶段(注册表+文件夹+托管)", tScan);
                var all = new List<StartupEntry>(fast.Items);
                Ui(() => { long tA = Prof.Now; Apply(fast); Prof.Span("UI·首次填充列表", tA); });

                // 第二阶段：等任务计划那一路回来，并进现有列表
                try { taskJob.Wait(); } catch { }
                var tasks = taskRes;
                if (tasks != null)
                {
                    all.AddRange(tasks.Items);
                    var done = tasks;
                    Ui(() => { long tM = Prof.Now; Merge(done); Prof.Span("UI·并入任务计划", tM); });
                }

                tScan = Prof.Span("扫描·第二阶段(任务计划)", tScan);
                // 第三阶段：只补签名（有磁盘缓存），属性通知让行自己刷新，不重建列表
                long tSig = Prof.Now;
                try { Scanner.EnrichSignatures(all); }
                catch (Exception ex) { AppPaths.Log(ex, "补签名"); }
                Prof.Span("扫描·第三阶段(签名)", tScan);
                Prof.Span("扫描·补签名全程", tSig);

                Ui(() =>
                {
                    long tUi = Prof.Now;
                    _scanning = false;
                    RefreshStatusLine();
                    tUi = Prof.Span("收尾·状态行", tUi);
                    ApplyFilter();
                    tUi = Prof.Span("收尾·列表", tUi);
                    EndSplash();
                    tUi = Prof.Span("收尾·遮罩", tUi);
                    var h = ScanCompleted; if (h != null) h();
                    Prof.Span("收尾·完成回调", tUi);
                });
            });
        }

        /// <summary>第二阶段的数据并进现有列表：不重建 ItemsSource，滚动位置不动。</summary>
        void Merge(ScanResult r)
        {
            if (r == null) return;
            if (r.Items.Count == 0)
            {
                if (r.Warnings != null && r.Warnings.Count > 0) ShowWarnings(r.Warnings);
                return;
            }
            if (_last != null)
            {
                _last.Items.AddRange(r.Items);
                _last.ElapsedMs += r.ElapsedMs;
                if (r.Warnings != null) _last.Warnings.AddRange(r.Warnings);
            }
            foreach (var e in r.Items) { _all.Add(e); WireCommands(e); }
            _all.Sort(delegate (StartupEntry a, StartupEntry b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            AnimateNumber("StatTaskN", Count(2));
            if (r.Warnings != null && r.Warnings.Count > 0) ShowWarnings(r.Warnings);
            ApplyFilter();
            EnsureHostedAutostart();
            RefreshStatusLine();
        }

        void ShowWarnings(List<string> warnings)
        {
            var bar = Find<Border>("WarningBar");
            var wt = Find<TextBlock>("WarningText");
            if (bar != null && wt != null && warnings != null && warnings.Count > 0)
            {
                wt.Text = string.Join("  ", warnings.ToArray());
                bar.Visibility = Visibility.Visible;
            }
        }

        /// <summary>状态行按当前列表实时算，三个阶段的数据合并进来都能对上。</summary>
        void RefreshStatusLine()
        {
            int total = _all.Count;
            int enabled = _all.Count(x => !x.Disabled);
            int disabled = total - enabled;
            int missing = _all.Count(x => x.Missing || !x.FileExists);
            int risk = _all.Count(x => x.RiskVisible);
            long ms = _last != null ? _last.ElapsedMs : 0;
            SetStatus(string.Format("{0} · {1} {2} {3} · {4} {5} · {6} {7} · {8} {9} · {10} {11} · {12} {13} ms",
                I18n.T("扫描完成"), I18n.T("共"), total, I18n.T("项"),
                I18n.T("启用"), enabled, I18n.T("禁用"), disabled,
                I18n.T("缺失"), missing, I18n.T("风险"), risk,
                I18n.T("耗时"), ms));
        }

        /// <summary>刷新第五张卡：优先显示上次开机耗时，系统没记录就改显示本次已运行时长。</summary>
        void UpdateBootCard()
        {
            var tb = Find<TextBlock>("StatBootN");
            if (tb == null) return;
            bool hasBoot = BootStats.HasBootTime;
            var label = Find<TextBlock>("StatBootLabel");
            // 兜底值取的是系统自本次开机以来的时长（GetTickCount64），不是启点自己的运行时长，标签要写清楚
            if (label != null) label.Text = I18n.T(hasBoot ? "上次开机" : "系统已运行");
            double up = BootStats.UptimeSeconds();
            tb.Text = hasBoot ? BootStats.Text : BootStats.FormatUptime(up, Settings.Current.UptimeMode);
            var card = Find<Border>("StatBoot");
            if (card == null) return;
            string tip = hasBoot
                ? I18n.T("上次开机耗时，来自系统「诊断-性能」日志；点一下重新读取")
                : I18n.T("系统没有记录开机耗时（诊断-性能日志未启用），这里显示的是系统自本次开机以来的运行时长，不是启点自身的运行时长；点一下重新读取");
            var at = BootStats.LastBootAt;
            if (at.HasValue) tip = tip + "\n" + at.Value.ToString("yyyy-MM-dd HH:mm:ss");
            if (!hasBoot)
            {
                tip += "\n" + BootStats.UptimeDetail(up);
                tip += "\n" + I18n.T(Settings.Current.UptimeMode == 1 ? "点一下切换为时分秒" : "点一下切换为天数显示");
            }
            card.ToolTip = tip;
        }

        /// <summary>精确到秒的时钟每秒走一格：只改文本，不重建卡片、不碰列表。</summary>
        void TickUptime()
        {
            if (_win == null || !_win.IsLoaded || BootStats.HasBootTime || _uptimeAnimating) return;
            var tb = Find<TextBlock>("StatBootN");
            if (tb == null) return;
            string s = BootStats.FormatUptime(BootStats.UptimeSeconds(), Settings.Current.UptimeMode);
            if (tb.Text != s) tb.Text = s;
        }

        void Apply(ScanResult r)
        {
            _last = r;
            _all.Clear();
            _all.AddRange(r.Items);
            foreach (var e in _all) WireCommands(e);

            // 新建时填的分组：扫描拿到新条目后再按「名称 + 来源」认领回来
            if (_pendingGroup.Length > 0)
            {
                var hit = _all.FirstOrDefault(x => x.Name == _pendingName && (int)x.Kind == _pendingKind);
                if (hit != null)
                {
                    EntryMeta.Save(hit.Id, hit.Note, hit.Tag, hit.Locked, _pendingGroup);
                    hit.Group = _pendingGroup;
                    AppPaths.Log("启动项分组：" + _pendingName + " → " + _pendingGroup);
                    _pendingGroup = "";
                }
            }

            long tAp = Prof.Now;
            AnimateNumber("StatRegN", Count(0));
            AnimateNumber("StatFolderN", Count(1));
            AnimateNumber("StatTaskN", Count(2));
            AnimateNumber("StatHostedN", Count(3));
            AnimateNumber("StatServiceN", Count(4));
            tAp = Prof.Span("Apply·统计卡数字", tAp);
            UpdateBootCard();
            tAp = Prof.Span("Apply·开机耗时卡", tAp);

            RefreshStatusLine();
            tAp = Prof.Span("Apply·状态行", tAp);
            var right = Find<TextBlock>("StatusRight");
            if (right != null) right.Text = I18n.T(Priv.CanLocal ? "管理员" : (_brokerUp ? "提权代理" : "普通权限")) + " · " + OsInfo.Detailed;
            tAp = Prof.Span("Apply·右下状态", tAp);

            if (r.Warnings != null && r.Warnings.Count > 0) ShowWarnings(r.Warnings);
            tAp = Prof.Span("Apply·警告", tAp);
            ApplyFilter();
            SyncGroupBox();
            UpdateBatchBar();
            tAp = Prof.Span("Apply·过滤与列表", tAp);
            EnsureHostedAutostart();
            Prof.Span("Apply·托管自启同步", tAp);
            // 这里不收遮罩：任务计划与签名还有两段，等整轮扫描结束再淡出，动画才连贯
        }

        /// <summary>有启用的托管项时自动把启点注册为登录启动项，没有就撤掉——不需要用户手动开。</summary>
        void EnsureHostedAutostart()
        {
            try
            {
                bool need = _all.Any(x => x.Kind == SourceKind.Hosted && !x.Disabled);
                bool has = HostedSource.IsSelfRegistered();
                if (need && !has) HostedSource.RegisterSelf();
                else if (!need && has) HostedSource.UnregisterSelf();
            }
            catch (Exception ex) { AppPaths.Log(ex, "托管自启同步"); }
        }

        int Count(int kind) { return _all.Count(x => (int)x.Kind == kind); }

        /// <summary>统计卡数字滚动，新值与旧值不同才动。</summary>
        void AnimateNumber(string name, int value)
        {
            var t = Find<TextBlock>(name);
            if (t == null) return;
            int from;
            if (!int.TryParse(t.Text, out from)) from = 0;
            if (!Shell.Anim() || from == value) { t.Text = value.ToString(); return; }
            var timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromMilliseconds(26);
            const int steps = 9;
            int i = 0;
            timer.Tick += (s, e) =>
            {
                i++;
                double p = (double)i / steps;
                double eased = 1 - Math.Pow(1 - p, 3);
                int v = (int)Math.Round(from + (value - from) * eased);
                if (i >= steps) { v = value; timer.Stop(); }
                t.Text = v.ToString();
            };
            timer.Start();
        }

        void WireCommands(StartupEntry e)
        {
            var en = e;
            bool svc = en.Kind == SourceKind.Service;
            en.CmdToggle = new RelayCommand(o => Toggle(en), o => !en.Busy);
            // 服务不是普通可执行文件：不提供「运行」与「删除」，只留启用/禁用（改启动类型）
            en.CmdRun = new RelayCommand(o => Run(en), o => !en.Busy && !svc);
            en.CmdDelete = new RelayCommand(o => Delete(en), o => !svc);
            en.CmdLocate = new RelayCommand(o => Locate(en), null);
            en.CmdDetails = new RelayCommand(o => ShowDetails(en), null);
        }

        // ================= 过滤 =================
        /// <summary>按当前来源页重建分类胶囊；总览页不放任何分类，也不显示分组下拉。</summary>
        void BuildChips()
        {
            var bar = Find<WrapPanel>("ChipBar");
            if (bar == null) return;
            var hint = Find<TextBlock>("CountHint");
            bar.Children.Clear();
            if (_kindFilter >= 0 && _kindFilter < ChipsFor.Length)
            {
                var style = _win.TryFindResource("Chip") as Style;
                foreach (int code in ChipsFor[_kindFilter])
                {
                    var rb = new RadioButton { GroupName = "chip", Content = ChipLabel(code), Tag = code };
                    if (style != null) rb.Style = style;
                    rb.IsChecked = code == _stateFilter;
                    int c = code;
                    rb.Checked += (s, e) =>
                    {
                        _stateFilter = c;
                        if (_kindFilter >= 0 && _kindFilter < _stateByKind.Length) _stateByKind[_kindFilter] = c;
                        ApplyFilter();
                        AnimateListSwap();
                    };
                    bar.Children.Add(rb);
                }
            }
            if (hint != null) bar.Children.Add(hint);
            var group = Find<ComboBox>("GroupBox");
            if (group != null) group.Visibility = _kindFilter < 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>分类码对应的五语文案，尽量短，避免长译文把胶囊挤断。</summary>
        static string ChipLabel(int code)
        {
            switch (code)
            {
                case 1: return I18n.T("已启用");
                case 2: return I18n.T("已禁用");
                case 3: return I18n.T("有风险");
                case 4: return I18n.T("文件缺失");
                case 5: return I18n.T("有重复");
                case 6: return I18n.T("触发启动");
                case 7: return I18n.T("超阈值");
                case 10: return I18n.T("自动");
                case 11: return I18n.T("手动");
                case 12: return I18n.T("禁用启动");
                case 13: return I18n.T("延迟启动");
                case 14: return I18n.T("运行中");
                case 15: return I18n.T("已停止");
                default: return I18n.T("全部");
            }
        }

        /// <summary>托管项阈值配置读一次、缓存 5 秒，别让每次筛选都重读 hosted.json。</summary>
        HashSet<string> ThresholdIds()
        {
            if (_thresholdIds == null || (DateTime.Now - _thresholdAt).TotalSeconds > 5)
            {
                var set = new HashSet<string>();
                try
                {
                    foreach (var it in HostedSource.Load())
                        if (it.CpuBelow > 0 || it.MemAbove > 0) set.Add(it.Id);
                }
                catch { }
                _thresholdIds = set;
                _thresholdAt = DateTime.Now;
            }
            return _thresholdIds;
        }

        void ApplyFilter()
        {
            // P1-5：列表每次合并后重算重复标记（纯展示，不写任何启动项）
            try { Enricher.MarkDuplicates(_all); } catch (Exception ex) { AppPaths.Log(ex, "重复检测"); }
            // 备注 / 标签 / 保护锁存在 entries.json，扫描出来的每条都按 Id 认领一次
            foreach (var e in _all)
            {
                var m = EntryMeta.Get(e.Id);
                e.Note = m.Note;
                e.Tag = m.Tag;
                // 关键系统服务的白名单锁不能被 entries.json 覆盖，否则用户在详情页一解锁就能停掉 RpcSs
                e.Locked = m.Locked || (e.Kind == SourceKind.Service && ServiceSource.Guarded(e.ItemPath));
                e.Group = m.Group;
                // 托管项有实测耗时（拉起后到窗口可交互），其它来源只能用体积估
                if (e.Kind == SourceKind.Hosted && e.ImpactMs == 0)
                {
                    var hi = HostedSource.Get(e.ItemPath);
                    if (hi != null) e.ImpactMs = hi.LaunchMs;
                }
            }
            var q = _all.AsEnumerable();
            if (_kindFilter >= 0) q = q.Where(x => (int)x.Kind == _kindFilter);
            if (_groupFilter.Length > 0)
            {
                if (_groupFilter == "\u0001") q = q.Where(x => string.IsNullOrEmpty(x.Group));
                else q = q.Where(x => x.Group == _groupFilter);
            }
            switch (_stateFilter)
            {
                case 1: q = q.Where(x => !x.Disabled && !x.Missing); break;
                case 2: q = q.Where(x => x.Disabled); break;
                case 3: q = q.Where(x => x.RiskLevel == "high" || x.RiskLevel == "medium" || x.RiskLevel == "low"); break;
                case 4: q = q.Where(x => x.Missing || !x.FileExists); break;
                case 5: q = q.Where(x => x.IsDuplicate); break;
                case 6: q = q.Where(x => x.Kind == SourceKind.Service
                    ? (x.Service != null && x.Service.TriggerStart)
                    : !string.IsNullOrEmpty(x.TaskTrigger)); break;
                case 7: q = q.Where(x => ThresholdIds().Contains(x.ItemPath)); break;
                case 10: q = q.Where(x => x.Service != null && x.Service.StartType == 2); break;
                case 11: q = q.Where(x => x.Service != null && x.Service.StartType == 3); break;
                case 12: q = q.Where(x => x.Service != null && x.Service.StartType == 4); break;
                case 13: q = q.Where(x => x.Service != null && x.Service.Delayed); break;
                case 14: q = q.Where(x => x.Service != null && x.Service.StateKnown && x.Service.State == 4); break;
                case 15: q = q.Where(x => x.Service != null && x.Service.StateKnown && x.Service.State != 4); break;
            }
            if (_search.Length > 0)
            {
                string s = _search.ToLowerInvariant();
                q = q.Where(x => (x.Name ?? "").ToLowerInvariant().Contains(s)
                    || (x.Command ?? "").ToLowerInvariant().Contains(s)
                    || (x.Publisher ?? "").ToLowerInvariant().Contains(s)
                    || (x.Location ?? "").ToLowerInvariant().Contains(s));
            }
            var filtered = q.ToList();
            List<StartupEntry> list;
            switch (_sortMode)
            {
                case 1: list = filtered.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); break;
                case 2: list = filtered.OrderByDescending(x => x.ImpactScore).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); break;
                case 3: list = filtered.OrderBy(x => x.Disabled ? 1 : 0).ThenBy(x => (int)x.Kind).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); break;
                default: list = filtered.OrderBy(x => (int)x.Kind).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); break;
            }

            var hint = Find<TextBlock>("CountHint");
            if (hint != null) hint.Text = list.Count == 0 ? "" : (I18n.T("共") + " " + list.Count + " " + I18n.T("项"));
            if (_empty != null) _empty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // 扫描分三段，合并任务、补签名、刷新状态行都会再走一次这里；
            // 每次都 Clear + Add 会把每一行的容器重建一遍，看起来就像「加载动画又放了一次」。
            var sig = new System.Text.StringBuilder();
            foreach (var x in list) { sig.Append(x.Id); sig.Append('|'); }
            string sigText = sig.ToString();
            if (sigText == _viewSig) return;
            _viewSig = sigText;
            _view.Clear();
            foreach (var x in list) _view.Add(x);
        }

        // ================= 系统设置入口 =================
        /// <summary>四种系统原生来源对应的 Windows 自带管理界面；起点托管是自家实现，没有系统设置页。
        /// 传 Version 的重载是纯函数，供白盒自检覆盖各系统版本分支。</summary>
        internal static string SystemEntryTarget(int kind, System.Version ver)
        {
            bool win7 = ver != null && ver.Major == 6 && ver.Minor == 1;
            bool settingsUri = ver != null && ver.Major >= 10 && ver.Build >= 14393;
            switch (kind)
            {
                // 注册表 Run 没有专属设置页：Win8+ 的任务管理器「启动」页最接近，
                // Win10 1607+ 起有 ms-settings:startup-apps，Win7 只能走 msconfig。
                case 0:
                    if (win7) return "msconfig.exe";
                    if (settingsUri) return "ms-settings:startup-apps";
                    return "taskmgr.exe";
                case 1: return "explorer.exe";          // shell:startup
                case 2: return "taskschd.msc";
                case 4: return "services.msc";
                default: return null;
            }
        }

        internal static string SystemEntryTarget(int kind) { return SystemEntryTarget(kind, OsInfo.Ver); }

        internal static string SystemEntryArgs(int kind, System.Version ver)
        {
            bool win7 = ver != null && ver.Major == 6 && ver.Minor == 1;
            bool settingsUri = ver != null && ver.Major >= 10 && ver.Build >= 14393;
            if (kind == 0 && !win7 && !settingsUri) return "/0 /startup";
            if (kind == 1) return "shell:startup";
            return "";
        }

        internal static string SystemEntryArgs(int kind) { return SystemEntryArgs(kind, OsInfo.Ver); }

        static string SystemEntryLabel(int kind)
        {
            switch (kind)
            {
                case 0: return "注册表";
                case 1: return "启动文件夹";
                case 2: return "任务计划";
                case 4: return "服务";
                default: return "";
            }
        }

        void UpdateSystemEntry()
        {
            var b = Find<Button>("BtnSysEntry");
            if (b == null) return;
            string target = SystemEntryTarget(_kindFilter);
            b.Visibility = target == null ? Visibility.Collapsed : Visibility.Visible;
            if (target == null) return;
            b.ToolTip = I18n.T("打开系统设置") + " · " + I18n.T(SystemEntryLabel(_kindFilter)) + " (" + target + ")";
        }

        void OpenSystemEntry()
        {
            string target = SystemEntryTarget(_kindFilter);
            if (target == null) return;
            try
            {
                // .msc / ms-settings: URI 必须走 shell 关联；不强制 runas，
                // 已提权时子进程继承高完整性，未提权时改动交由系统 UAC 处理。
                var psi = new ProcessStartInfo(target, SystemEntryArgs(_kindFilter));
                psi.UseShellExecute = true;
                Process.Start(psi);
                SetStatus(I18n.T("已打开系统设置"));
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "系统设置入口 " + target);
                ShowMessage(I18n.T("无法打开系统设置"), ex.Message, true);
            }
        }

        // ================= 批量扩展动作 =================
        void OpenBatchActions()
        {
            if (_list == null) return;
            var targets = new List<StartupEntry>();
            foreach (var o in _list.SelectedItems) { var e = o as StartupEntry; if (e != null) targets.Add(e); }
            if (targets.Count == 0) return;
            var act = Dialogs.ShowBatchActions(_win, targets.Count);
            if (act == null || act.Mode == 0) return;
            ApplyBatchMeta(targets, act);
        }

        /// <summary>批量动作只写 entries.json、剪贴板或备份目录，不删除任何启动项、不改服务配置。</summary>
        void ApplyBatchMeta(List<StartupEntry> targets, Dialogs.BatchAction act)
        {
            int ok = 0;
            var errs = new List<string>();
            var sb = new StringBuilder();
            foreach (var e in targets)
            {
                try
                {
                    switch (act.Mode)
                    {
                        case 1: EntryMeta.Save(e.Id, e.Note, e.Tag, e.Locked, act.Value); e.Group = act.Value; break;
                        case 2: EntryMeta.Save(e.Id, e.Note, act.Value, e.Locked, e.Group); e.Tag = act.Value; break;
                        case 3: EntryMeta.Save(e.Id, e.Note, e.Tag, true, e.Group); e.Locked = true; break;
                        case 4: EntryMeta.Save(e.Id, e.Note, e.Tag, false, e.Group); e.Locked = false; break;
                        case 5: sb.AppendLine(e.Name + "\t" + (e.Command ?? "")); break;
                        case 6: sb.AppendLine(BatchExportLine(e)); break;
                    }
                    ok++;
                }
                catch (Exception ex) { AppPaths.Log(ex, "批量操作 " + e.Name); errs.Add(e.Name); }
            }
            string result = sb.ToString();
            if (act.Mode == 5)
            {
                try { Clipboard.SetText(result); } catch (Exception ex) { AppPaths.Log(ex, "复制命令"); }
            }
            else if (act.Mode == 6)
            {
                try
                {
                    if (!Directory.Exists(AppPaths.BackupDir)) Directory.CreateDirectory(AppPaths.BackupDir);
                    string file = System.IO.Path.Combine(AppPaths.BackupDir, "批量清单_" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
                    string head = I18n.T("名称") + "\t" + I18n.T("来源") + "\t" + I18n.T("状态") + "\t" + I18n.T("命令");
                    File.WriteAllText(file, head + "\n" + result, Encoding.UTF8);
                    SetStatus(I18n.T("已导出备份") + " " + System.IO.Path.GetFileName(file));
                }
                catch (Exception ex) { AppPaths.Log(ex, "导出批量清单"); ShowMessage(I18n.T("导出失败"), ex.Message, true); }
            }
            if (act.Mode >= 1 && act.Mode <= 4)
            {
                ApplyFilter();
                SyncGroupBox();
                UpdateBatchBar();
                SetStatus(I18n.T("已批量修改") + " " + ok + " " + I18n.T("项"));
            }
            else if (act.Mode == 5) SetStatus(I18n.T("已复制") + " " + ok + " " + I18n.T("项"));
            AppPaths.Log("[批量] mode=" + act.Mode + " ok=" + ok + " 失败=" + errs.Count
                + " 项=" + string.Join(",", targets.Select(x => x.Name).ToArray()));
            if (errs.Count > 0) ShowMessage(I18n.T("部分失败"), string.Join("\n", errs.ToArray()), true);
        }

        static string BatchExportLine(StartupEntry e)
        {
            return (e.Name ?? "") + "\t" + e.KindText + "\t" + e.StateText + "\t" + (e.Command ?? "");
        }

        // ================= 分组 / 排序 / 批量 =================
        void SyncSortBox()
        {
            var cb = Find<ComboBox>("SortBox");
            if (cb == null) return;
            _syncingCombo = true;
            try
            {
                cb.Items.Clear();
                cb.Items.Add(new ComboBoxItem { Content = I18n.T("来源 + 名称"), Tag = 0 });
                cb.Items.Add(new ComboBoxItem { Content = I18n.T("名称"), Tag = 1 });
                cb.Items.Add(new ComboBoxItem { Content = I18n.T("启动影响") + " ↓", Tag = 2 });
                cb.Items.Add(new ComboBoxItem { Content = I18n.T("状态"), Tag = 3 });
                cb.SelectedIndex = _sortMode >= 0 && _sortMode < cb.Items.Count ? _sortMode : 0;
            }
            finally { _syncingCombo = false; }
        }

        void SyncGroupBox()
        {
            var cb = Find<ComboBox>("GroupBox");
            if (cb == null) return;
            _syncingCombo = true;
            try
            {
                var groups = _all.Select(x => x.Group ?? "").Where(s => s.Length > 0)
                                 .Distinct().OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase).ToList();
                int ungrouped = _all.Count(x => string.IsNullOrEmpty(x.Group));
                cb.Items.Clear();
                cb.Items.Add(new ComboBoxItem { Content = I18n.T("全部分组"), Tag = "" });
                if (ungrouped > 0) cb.Items.Add(new ComboBoxItem { Content = I18n.T("未分组") + " · " + ungrouped, Tag = "\u0001" });
                foreach (var g in groups) cb.Items.Add(new ComboBoxItem { Content = g + " · " + _all.Count(x => x.Group == g), Tag = g });
                int idx = 0;
                for (int i = 1; i < cb.Items.Count; i++)
                {
                    var ci = cb.Items[i] as ComboBoxItem;
                    if (ci != null && (string)ci.Tag == _groupFilter) { idx = i; break; }
                }
                cb.SelectedIndex = idx;
            }
            finally { _syncingCombo = false; }
        }

        void UpdateBatchBar()
        {
            var bar = Find<Border>("BatchBar");
            var txt = Find<TextBlock>("BatchText");
            if (bar == null) return;
            int n = _list == null ? 0 : _list.SelectedItems.Count;
            bool groupMode = _groupFilter.Length > 0 && _groupFilter != "\u0001";
            if (n == 0 && !groupMode) { bar.Visibility = Visibility.Collapsed; return; }
            bar.Visibility = Visibility.Visible;
            // 组名是用户自己起的，不做翻译
            if (txt != null) txt.Text = n > 0 ? I18n.T("已选") + " " + n + " " + I18n.T("项") : _groupFilter;
            var gon = Find<Button>("BtnGroupOn");
            var goff = Find<Button>("BtnGroupOff");
            if (gon != null) gon.Visibility = groupMode ? Visibility.Visible : Visibility.Collapsed;
            if (goff != null) goff.Visibility = groupMode ? Visibility.Visible : Visibility.Collapsed;
            var bon = Find<Button>("BtnBatchOn"); if (bon != null) bon.IsEnabled = n > 0;
            var boff = Find<Button>("BtnBatchOff"); if (boff != null) boff.IsEnabled = n > 0;
            var bcl = Find<Button>("BtnBatchClear"); if (bcl != null) bcl.IsEnabled = n > 0;
        }

        void BatchEnable(bool enable)
        {
            if (_list == null) return;
            var targets = new List<StartupEntry>();
            foreach (var o in _list.SelectedItems) { var e = o as StartupEntry; if (e != null) targets.Add(e); }
            ApplyBatch(targets, enable);
        }

        /// <summary>整组启停：分组筛选选中某个具体组时，一键把整组打开或关掉（相当于组级预设）。</summary>
        void GroupEnable(bool enable)
        {
            if (_groupFilter.Length == 0 || _groupFilter == "\u0001") return;
            var targets = _all.Where(x => x.Group == _groupFilter).ToList();
            ApplyBatch(targets, enable);
        }

        void ApplyBatch(List<StartupEntry> targets, bool enable)
        {
            if (targets == null || targets.Count == 0) return;
            // 系统服务不参与批量：批量没有逐项二次确认，误停服务代价太大，请在列表里单独操作
            int svc = targets.Count(x => x.Kind == SourceKind.Service);
            if (svc > 0) SetStatus(I18n.T("系统服务请逐项操作，批量启停不会改动服务"));
            // 只动需要变的：要启用时跳过已启用的，要禁用时跳过已禁用的；上锁的一律不碰
            bool bulkServices = !Settings.Current.ServiceProtection;
            var work = targets.Where(x => !x.Locked && x.Disabled == enable && (bulkServices || x.Kind != SourceKind.Service)).ToList();
            int locked = targets.Count(x => x.Locked && (bulkServices || x.Kind != SourceKind.Service));
            if (work.Count == 0)
            {
                SetStatus(locked > 0 ? I18n.T("选中的项都已被保护") : I18n.T("没有需要改的项"));
                return;
            }
            // 执行前给一份影响摘要：哪些要动、哪些跳过、跳过的原因分别是什么
            var workSet = new HashSet<StartupEntry>(work);
            int skipLocked = 0, skipSvc = 0, skipSame = 0;
            foreach (var x in targets)
            {
                if (workSet.Contains(x)) continue;
                if (x.Locked && (bulkServices || x.Kind != SourceKind.Service) && x.Disabled == enable) skipLocked++;
                else if (!bulkServices && x.Kind == SourceKind.Service && !x.Locked && x.Disabled == enable) skipSvc++;
                else skipSame++;
            }
            string summary;
            try
            {
                summary = string.Format(I18n.T("将影响 {0} 项，跳过 {1} 项（已保护 {2}，无需改动 {3}，系统服务 {4}）"),
                    work.Count, targets.Count - work.Count, skipLocked, skipSame, skipSvc);
            }
            catch { summary = I18n.T("批量操作确认") + " " + work.Count; }
            if (!Dialogs.Confirm(_win, I18n.T("批量操作确认"),
                summary + "\n" + (enable ? I18n.T("启用") : I18n.T("禁用")))) return;
            var admin = work.FirstOrDefault(x => x.NeedsAdmin);
            if (admin != null && !Priv.CanLocal && !NeedAdmin(admin, enable ? I18n.T("启用") : I18n.T("禁用"))) return;
            foreach (var e in work) e.Busy = true;
            SetStatus((enable ? I18n.T("正在启用") : I18n.T("正在禁用")) + " " + work.Count + " " + I18n.T("项") + "…");
            Task.Run(delegate ()
            {
                int ok = 0;
                var errs = new List<string>();
                var lines = new List<string>();
                foreach (var e in work)
                {
                    try
                    {
                        switch (e.Kind)
                        {
                            case SourceKind.Registry: RegistrySource.SetEnabled(e, enable); break;
                            case SourceKind.Folder: FolderSource.SetEnabled(e, enable); break;
                            case SourceKind.Task: TaskSource.SetEnabled(e.ItemPath, enable); break;
                            case SourceKind.Service: ServiceSource.SetEnabled(e, enable); break;
                            case SourceKind.Hosted: HostedSource.SetEnabled(e, enable); break;
                        }
                        ok++;
                        lines.Add("[OK] " + e.Name);
                    }
                    catch (Exception ex)
                    {
                        AppPaths.Log(ex, "批量切换 " + e.Name);
                        errs.Add(e.Name);
                        lines.Add("[ERR] " + e.Name + " " + ex.Message);
                    }
                }
                AppPaths.Log("[批量启停] 目标=" + (enable ? "启用" : "禁用")
                    + " 成功=" + ok + " 失败=" + errs.Count + "\n" + string.Join("\n", lines.ToArray()));
                Ui(delegate ()
                {
                    foreach (var e in work) { e.Busy = false; if (!errs.Contains(e.Name)) e.Disabled = !enable; }
                    ApplyFilter();
                    UpdateBatchBar();
                    string s = (enable ? I18n.T("已启用") : I18n.T("已禁用")) + " " + ok + " " + I18n.T("项");
                    if (errs.Count > 0) s += " · " + I18n.T("失败") + " " + errs.Count;
                    SetStatus(s);
                    if (errs.Count > 0) ShowMessage(I18n.T("部分失败"), string.Join("\n", errs.ToArray()), true);
                });
            });
        }

        // ================= 操作 =================
        void Toggle(StartupEntry e)
        {
            if (e.Busy) return;
            if (e.Locked)
            {
                // 关键系统服务的锁由白名单强制，详情页的保护开关对服务项是禁用的，
                // 不能再引导用户去「解除保护」。
                if (e.Kind == SourceKind.Service)
                {
                    SetStatus(I18n.T("服务保护已开启"));
                    ShowMessage(I18n.T("服务保护已开启"), I18n.T("这项操作受服务保护限制，请先在设置页关闭「服务保护」并通过验证。"), false);
                    return;
                }
                SetStatus(I18n.T("这一项已被保护"));
                ShowMessage(I18n.T("这一项已被保护"), I18n.T("先在详情页的自定义属性里解除保护，再来启用或禁用。"), false);
                return;
            }
            bool enable = e.Disabled;
            // 系统服务停用是系统级操作：白名单之外也必须二次确认，且明确告知只是改启动类型、不会删除服务
            if (e.Kind == SourceKind.Service && !enable)
            {
                string warn = I18n.T("停用系统服务") + "\n\n" + e.Name + "\n\n"
                            + I18n.T("这会把服务的启动类型从「自动」改为「手动」：服务不会被删除，系统仍可在需要时启动它，但下次开机不再自动运行。关键系统服务已被锁定，无法停用。");
                if (!Confirm(I18n.T("停用系统服务"), warn)) return;
            }
            if (!NeedAdmin(e, enable ? I18n.T("启用") : I18n.T("禁用"))) return;
            e.Busy = true;
            SetStatus((enable ? I18n.T("正在启用") : I18n.T("正在禁用")) + " " + e.Name + "…");
            Task.Run(() =>
            {
                string err = null;
                try
                {
                    switch (e.Kind)
                    {
                        case SourceKind.Registry: RegistrySource.SetEnabled(e, enable); break;
                        case SourceKind.Folder: FolderSource.SetEnabled(e, enable); break;
                        case SourceKind.Task: TaskSource.SetEnabled(e.ItemPath, enable); break;
                        case SourceKind.Service: ServiceSource.SetEnabled(e, enable); break;
                        case SourceKind.Hosted: HostedSource.SetEnabled(e, enable); break;
                    }
                }
                catch (Exception ex) { err = ex.Message; AppPaths.Log(ex, "切换"); }
                Ui(() =>
                {
                    e.Busy = false;
                    if (err != null) { SetStatus(I18n.T("操作失败")); ShowMessage(I18n.T("操作失败"), err, true); return; }
                    e.Disabled = !enable;
                    SetStatus((enable ? I18n.T("已启用") : I18n.T("已禁用")) + " " + e.Name);
                    ApplyFilter();
                });
            });
        }

        void Run(StartupEntry e)
        {
            // 纵深防御：服务没有 UI 入口可调用这里，但万一被间接触发，
            // 也不能按普通启动项把 ImagePath 的 exe 手工拉起来（会绕过服务控制管理器）。
            if (e.Kind == SourceKind.Service) return;
            Task.Run(() =>
            {
                string err = null;
                try
                {
                    if (e.Kind == SourceKind.Task) TaskSource.Run("/run /tn \"" + e.ItemPath + "\"", 15000);
                    else if (e.Kind == SourceKind.Hosted)
                    {
                        var it = HostedSource.Get(e.ItemPath);
                        if (it == null) throw new Exception("托管项不存在：" + e.ItemPath);
                        HostedSource.Launch(it, true);
                    }
                    else
                    {
                        var psi = new ProcessStartInfo();
                        psi.FileName = AppPaths.ExePath;
                        psi.Arguments = "--run \"" + e.Id + "\"";
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                }
                catch (Exception ex) { err = ex.Message; }
                Ui(() => { if (err != null) ShowMessage(I18n.T("启动失败"), err, true); else SetStatus(I18n.T("已启动") + " " + e.Name); });
            });
        }

        void Delete(StartupEntry e, Action done = null)
        {
            // 系统服务不允许删除：启点只调整启动类型，删服务会把系统组件一起拆掉
            if (e.Kind == SourceKind.Service)
            {
                ShowMessage(I18n.T("系统服务不能删除"), I18n.T("启点只调整服务的启动类型，不会删除系统服务；需要卸载服务请用系统自带的服务管理器或厂商卸载程序。"), false);
                return;
            }
            if (e.Locked) { SetStatus(I18n.T("这一项已被保护")); ShowMessage(I18n.T("这一项已被保护"), I18n.T("先在详情页的自定义属性里解除保护，再来删除。"), false); return; }
            if (!NeedAdmin(e, I18n.T("删除"))) return;
            if (Settings.Current.ConfirmDelete)
            {
                string msg = string.Format(I18n.T("确定要删除「{0}」吗？"), e.Name) + "\n" + I18n.T("这项启动会从系统中移除（注册表项可在备份目录找回）。");
                if (!Confirm(I18n.T("删除启动项"), msg)) return;
            }
            Task.Run(() =>
            {
                string err = null;
                try
                {
                    switch (e.Kind)
                    {
                        case SourceKind.Registry: RegistrySource.Delete(e); break;
                        case SourceKind.Folder: FolderSource.Delete(e); break;
                        case SourceKind.Task: TaskSource.Delete(e.ItemPath); break;
                        case SourceKind.Hosted: HostedSource.Delete(e); break;
                    }
                }
                catch (Exception ex) { err = ex.Message; }
                Ui(() =>
                {
                    if (err != null) { ShowMessage(I18n.T("删除失败"), err, true); return; }
                    _all.Remove(e); _view.Remove(e); ApplyFilter();
                    SetStatus(I18n.T("已删除") + " " + e.Name);
                    if (done != null) done();
                });
            });
        }

        /// <summary>系统级启动项需要管理员权限：直接请求一次 UAC 起代理，用户点的就是这一步操作，不再多弹一个确认框。</summary>
        bool NeedAdmin(StartupEntry e, string action)
        {
            if (Priv.CanLocal || !e.NeedsAdmin) return true;
            if (Priv.BrokerUp()) return true;
            SetStatus(I18n.T("正在请求管理员权限…"));
            bool ok = Broker.StartElevated();
            RefreshAdminCard();
            SyncSettingsPage();
            if (ok) return true;
            SetStatus(I18n.T("提权没有完成：请在 UAC 提示里点「是」。"));
            return false;
        }

        void RunAs(StartupEntry e)
        {
            try
            {
                string file = !string.IsNullOrEmpty(e.FilePath) ? e.FilePath : Cmd.ExtractExe(e.Command);
                if (string.IsNullOrEmpty(file)) { ShowMessage(I18n.T("启动失败"), I18n.T("无法确定要运行的程序"), true); return; }
                // 脚本按宿主提权运行，其它程序原样 runas
                Process.Start(Cmd.LaunchInfo(e.Command, e.WorkDir, true));
                SetStatus(I18n.T("已请求管理员运行") + " " + e.Name);
            }
            catch (Exception ex) { AppPaths.Log(ex, "管理员运行"); SetStatus(I18n.T("已取消管理员运行")); }
        }

        void HashFile(StartupEntry e)
        {
            string path = null;
            if (!string.IsNullOrEmpty(e.FilePath) && File.Exists(e.FilePath)) path = e.FilePath;
            else if (!string.IsNullOrEmpty(e.ItemPath) && File.Exists(e.ItemPath)) path = e.ItemPath;
            if (path == null)
            {
                ShowMessage(I18n.T("计算文件哈希"), I18n.T("这一项没有可校验的文件（计划任务或程序已缺失）。"), true);
                return;
            }
            string target = path;
            SetStatus(I18n.T("正在计算哈希…"));
            Task.Run(() =>
            {
                try
                {
                    string sha;
                    using (var sha256 = System.Security.Cryptography.SHA256.Create())
                    using (var fs = File.OpenRead(target))
                    {
                        byte[] hash = sha256.ComputeHash(fs);
                        var sb = new StringBuilder(hash.Length * 2);
                        foreach (byte b in hash) sb.Append(b.ToString("x2"));
                        sha = sb.ToString();
                    }
                    string info = target + "\n\nSHA-256\n" + sha + "\n\n" + I18n.T("大小") + "：" + new FileInfo(target).Length.ToString("N0") + " B";
                    Ui(() => { SetStatus(I18n.T("已计算文件哈希")); Dialogs.Info(_win, I18n.T("文件哈希"), info, false); });
                }
                catch (Exception ex) { Ui(() => ShowMessage(I18n.T("计算失败"), ex.Message, true)); }
            });
        }

        void ExportEntry(StartupEntry e)
        {
            try
            {
                if (!Directory.Exists(AppPaths.BackupDir)) Directory.CreateDirectory(AppPaths.BackupDir);
                string safe = string.Concat(e.Name.Split(System.IO.Path.GetInvalidFileNameChars())).Trim();
                if (safe.Length > 40) safe = safe.Substring(0, 40);
                string file = System.IO.Path.Combine(AppPaths.BackupDir, "导出_" + safe + "_" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
                var sb = new StringBuilder();
                sb.AppendLine("启点 · 启动管理器 · 启动项导出 v" + App.Version);
                sb.AppendLine(I18n.T("导出时间") + "：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine(I18n.T("名称") + "：" + e.Name);
                sb.AppendLine(I18n.T("类型") + "：" + e.KindText);
                sb.AppendLine(I18n.T("状态") + "：" + (e.Disabled ? I18n.T("已禁用") : I18n.T("已启用")));
                sb.AppendLine(I18n.T("位置") + "：" + e.Location);
                sb.AppendLine(I18n.T("命令") + "：" + e.Command);
                if (!string.IsNullOrEmpty(e.RegKey)) { sb.AppendLine("Hive：" + e.Hive); sb.AppendLine("Key：" + e.RegKey); sb.AppendLine("Value：" + e.RegValue); }
                if (!string.IsNullOrEmpty(e.ItemPath)) sb.AppendLine("Item：" + e.ItemPath);
                if (!string.IsNullOrEmpty(e.FilePath)) sb.AppendLine("Program：" + e.FilePath);
                File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
                SetStatus(I18n.T("已导出备份") + " " + System.IO.Path.GetFileName(file));
                try { Process.Start("explorer.exe", "/select,\"" + file + "\""); } catch { }
            }
            catch (Exception ex) { ShowMessage(I18n.T("导出失败"), ex.Message, true); }
        }

        void ShowProps(StartupEntry e)
        {
            string path = null;
            if (!string.IsNullOrEmpty(e.FilePath) && File.Exists(e.FilePath)) path = e.FilePath;
            else if (!string.IsNullOrEmpty(e.ItemPath) && File.Exists(e.ItemPath)) path = e.ItemPath;
            if (path == null) { Locate(e); return; }
            try
            {
                var psi = new ProcessStartInfo(path);
                psi.UseShellExecute = true;
                psi.Verb = "properties";
                Process.Start(psi);
            }
            catch (Exception ex) { AppPaths.Log(ex, "文件属性"); Locate(e); }
        }

        void Locate(StartupEntry e)
        {
            try
            {
                if (e.Kind == SourceKind.Registry)
                {
                    Copy(RegPath(e));
                    try { Process.Start("regedit.exe", "/navigate:" + RegPath(e)); }
                    catch { Process.Start("regedit.exe"); }
                    SetStatus(I18n.T("注册表路径已复制到剪贴板，并已打开注册表编辑器"));
                    return;
                }
                if (!string.IsNullOrEmpty(e.FilePath) && File.Exists(e.FilePath))
                {
                    Process.Start("explorer.exe", "/select,\"" + e.FilePath + "\"");
                    return;
                }
                if (e.Kind == SourceKind.Folder && File.Exists(e.ItemPath))
                {
                    Process.Start("explorer.exe", "/select,\"" + e.ItemPath + "\"");
                    return;
                }
                Process.Start("explorer.exe", "\"" + (e.Location ?? AppPaths.ExeDir) + "\"");
            }
            catch (Exception ex) { ShowMessage(I18n.T("打不开位置"), ex.Message, true); }
        }

        // 右键/「⋯」下拉菜单已移除：行内第三个按钮直接进详情页，运行/定位/编辑/删除都在详情页里。
        // ================= 页面（列表 / 设置 / 关于） =================
        int _page;
        bool _syncNav;   // 程序化勾选侧栏筛选项时，别让 Checked 里的 ShowPage 再绕回来
        bool _syncAboutTab;   // 010：程序化同步关于页三页签高亮时，别让 Checked 再播一次 SwapTab

        public void ShowPage(int p, Action onShown = null)
        {
            int oldPage = _page;
            bool changed = oldPage != p;
            _page = p;
            var pages = new FrameworkElement[]
            {
                Find<Grid>("PageList"), Find<Grid>("PageSettings"), Find<Grid>("PageAbout"),
                Find<Grid>("PageLog"), Find<Grid>("PageEditor"), Find<Grid>("PageDetails")
            };
            FrameworkElement prev = oldPage >= 0 && oldPage < pages.Length ? pages[oldPage] : null;
            FrameworkElement next = p >= 0 && p < pages.Length ? pages[p] : null;
            // 先把无关页面收掉，只留旧页做淡出、新页做进场；六个页面统一走同一条过渡路径
            foreach (var el in pages)
                if (el != null && el != prev && el != next) el.Visibility = Visibility.Collapsed;
            StyleNav(Find<Button>("BtnSettings"), p == 1);
            StyleNav(Find<Button>("BtnAbout"), p == 2);
            StyleNav(Find<Button>("BtnLogs"), p == 3);
            // 设置/关于/日志是独立页面，侧栏的「全部项目」等筛选项不该继续亮着。
            SyncNavHighlight(p);
            if (p == 1) SyncSettingsPage();
            if (p == 2) BuildAbout();
            if (p == 3) BuildLogPage();
            // 列表页几十行，整页透明度动画会让 WPF 退回软件合成，所以只上浮；其余页面淡入 + 上浮
            Action shown = delegate
            {
                if (p == 0)
                {
                    var search = Find<TextBox>("SearchBox");
                    if (search != null) search.Focus();
                }
                // 编辑页要等新页面真正显示出来才能聚焦，否则过渡期间 Focus 会被 WPF 丢掉
                if (p == 4 && _edName != null) { _edName.Focus(); _edName.CaretIndex = _edName.Text.Length; }
                // 010：托盘落点靠「进场完成回调」收口 ShowPage 与 ShowAboutTab 两个 110ms 动画 token。
                if (onShown != null) onShown();
            };
            if (changed) SwapPage(prev, next, 110, p != 0, shown);
            else
            {
                if (next != null) next.Visibility = Visibility.Visible;
                shown();
            }
        }

        /// <summary>
        /// 页面 / 页签的统一交叉过渡：旧内容先淡出并轻微上移，收起后再让新内容淡入 + 上浮。
        /// token 用来防快速连点：旧动画的 Completed 回来时若已经有更新的切换，就什么都不做，
        /// 免得把刚显示的新页面又藏掉。动画总开关关闭、截图模式或启动遮罩未退场时直接切换。
        /// </summary>
        readonly int[] _pageTok = new int[1], _tabTok = new int[1];
        // 页面切换与关于页子页切换各自持有 token：以前共用一个 _swapToken，
        // 切进关于页时 BuildAbout 触发的页签同步会把页面动画的 token 顶掉，
        // 结果就是「关于页三个子页切换没有过渡动画」。用数组做 token 容器，动画回调能读到最新值。
        void SwapPage(FrameworkElement from, FrameworkElement to, int outMs, bool fade, Action after)
        {
            SwapContentCore(from, to, outMs, fade, after, _pageTok);
        }
        void SwapTab(FrameworkElement from, FrameworkElement to, int outMs, bool fade, Action after)
        {
            SwapContentCore(from, to, outMs, fade, after, _tabTok);
        }
        void SwapContentCore(FrameworkElement from, FrameworkElement to, int outMs, bool fade, Action after, int[] tok)
        {
            if (to == null) { if (after != null) after(); return; }
            int token = ++tok[0];
            bool animate = Shell.Anim() && _splashDone;
            if (from == null || from == to || !animate)
            {
                if (from != null && from != to) from.Visibility = Visibility.Collapsed;
                to.Visibility = Visibility.Visible;
                AnimateIn(to, fade);
                if (after != null) after();
                return;
            }
            // 淡出期间新页保持收起，避免两层控件叠在一起
            to.Visibility = Visibility.Collapsed;
            var tt = from.RenderTransform as TranslateTransform;
            if (tt == null) { tt = new TranslateTransform(); from.RenderTransform = tt; }
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            tt.Y = 0;
            var dur = TimeSpan.FromMilliseconds(outMs);
            var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fadeOut = new DoubleAnimation(1, 0, dur) { EasingFunction = easeIn };
            fadeOut.Completed += delegate
            {
                if (token != tok[0]) return;
                from.Visibility = Visibility.Collapsed;
                from.BeginAnimation(UIElement.OpacityProperty, null);
                from.Opacity = 1;
                tt.Y = 0;
                to.Visibility = Visibility.Visible;
                AnimateIn(to, fade);
                if (after != null) after();
            };
            from.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -6, dur) { EasingFunction = easeIn });
        }

        /// <summary>页面进场动画：淡入 + 上浮，跟随动画总开关。fade=false 时只上浮——
        /// 整页（尤其是几十行的列表）做透明度动画会让 WPF 退回软件合成，反而更卡。</summary>
        void AnimateIn(FrameworkElement el, bool fade = true)
        {
            if (el == null) return;
            // 启动遮罩还没退场时不要播页面动画：遮罩一淡出，后面的内容正好再演一遍，看着像加载了两次
            if (!_splashDone) { el.Opacity = 1; var pre = el.RenderTransform as TranslateTransform; if (pre != null) pre.Y = 0; return; }
            var tt = el.RenderTransform as TranslateTransform;
            if (!Shell.Anim())
            {
                el.Opacity = 1;
                if (tt != null) tt.Y = 0;
                return;
            }
            if (tt == null) { tt = new TranslateTransform(); el.RenderTransform = tt; }
            var dur = TimeSpan.FromMilliseconds(fade ? 260 : 200);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            if (!fade)
            {
                el.Opacity = 1;
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, dur) { EasingFunction = ease });
                return;
            }
            tt.Y = 14;
            el.Opacity = 0;
            el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, dur) { EasingFunction = ease });
        }

        /// <summary>列表内部换页（来源导航 / 分类胶囊 / 分组下拉）的内容进场动画。
        /// 复用 AnimateIn(fade=false)：只做 12→0 的位移，不给几十行的 ListBox 做整页
        /// 透明度动画，避免 WPF 退回软件合成；动画总开关与启动遮罩态由 AnimateIn 统一把关。</summary>
        void AnimateListSwap()
        {
            AnimateIn(Find<FrameworkElement>("EntryList"), false);
        }

        void ShowAboutTab(int i)
        {
            var panes = new FrameworkElement[]
            {
                Find<ScrollViewer>("AboutInfoPane"), Find<ScrollViewer>("AboutFaqPane"), Find<ScrollViewer>("AboutLogPane")
            };
            FrameworkElement from = null;
            foreach (var el in panes) if (el != null && el.Visibility == Visibility.Visible) from = el;
            var to = i >= 0 && i < panes.Length ? panes[i] : panes[0];
            // 不在关于页时只同步可见性，不播动画（切回关于页由 ShowPage 负责进场）
            if (_page != 2)
            {
                foreach (var el in panes) if (el != null) el.Visibility = el == to ? Visibility.Visible : Visibility.Collapsed;
                return;
            }
            if (i == 1) BuildFaq();
            if (i == 2) BuildChangelog();
            // 独立 token + 稍长的交叉淡出：页签切换和整页切换互不打断，快速连点也不会把内容藏掉
            if (from == to) Pulse(to);
            else SwapTab(from, to, 110, true, null);
            BumpTab(i);
        }

        /// <summary>重复点同一个页签时给一次轻微的内容脉冲，避免「点了没反应」。</summary>
        void Pulse(FrameworkElement el)
        {
            if (el == null || !Shell.Anim()) return;
            var tt = el.RenderTransform as TranslateTransform;
            if (tt == null) { tt = new TranslateTransform(); el.RenderTransform = tt; }
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            tt.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(6, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        }

        /// <summary>三枚子页签胶囊选中时给一下轻量缩放反馈（不改画刷，避免污染共享资源）。</summary>
        void BumpTab(int i)
        {
            if (!Shell.Anim()) return;
            var b = Find<FrameworkElement>(i == 0 ? "TabInfo" : (i == 1 ? "TabFaq" : "TabLog"));
            if (b == null) return;
            var st = b.RenderTransform as ScaleTransform;
            if (st == null) { st = new ScaleTransform(1, 1); b.RenderTransform = st; b.RenderTransformOrigin = new Point(0.5, 0.5); }
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            st.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(0.94, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            st.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(0.94, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        }

        void StyleNav(Button b, bool active)
        {
            if (b == null) return;
            b.Foreground = active ? Theme.Accent : Theme.TextSub;
            b.Background = active ? Theme.CardHover : Brushes.Transparent;
            b.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            // 导航高亮不再硬切：给一个短促的淡入，跟着动画总开关走
            if (active && Shell.Anim() && b.IsLoaded)
            {
                var tt = b.RenderTransform as TranslateTransform;
                if (tt == null) { tt = new TranslateTransform(); b.RenderTransform = tt; }
                tt.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(-4, 0, TimeSpan.FromMilliseconds(180))
                    { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
        }

        /// <summary>
        /// 侧栏高亮跟着页面走：设置/关于/日志/编辑/详情都是独立页面，这时的筛选项一个都不该亮；
        /// 回到列表再按当前的来源/状态筛选恢复对应那一条。
        /// </summary>
        void SyncNavHighlight(int p)
        {
            if (_syncNav) return;
            _syncNav = true;
            try
            {
                if (p != 0)
                {
                    foreach (var n in new string[] { "NavAll", "NavReg", "NavFolder", "NavTask", "NavHosted", "NavService" })
                    {
                        var b = Find<RadioButton>(n);
                        if (b != null && b.IsChecked != false) b.IsChecked = false;
                    }
                    return;
                }
                // 状态筛选住在顶部胶囊里，侧栏只高亮「来源」
                string target = _kindFilter == 0 ? "NavReg"
                    : _kindFilter == 1 ? "NavFolder"
                    : _kindFilter == 2 ? "NavTask"
                    : _kindFilter == 3 ? "NavHosted"
                    : _kindFilter == 4 ? "NavService"
                    : "NavAll";
                var rb = Find<RadioButton>(target);
                if (rb != null && rb.IsChecked != true) rb.IsChecked = true;
            }
            finally { _syncNav = false; }
        }

        // ================= 设置页 =================
        void InitSettingsPage()
        {
            var st = Settings.Current;
            Chk("SetDark", st.Dark, v => { st.Dark = v; st.Save(); ApplyTheme(); });
            Chk("SetConfirmDelete", st.ConfirmDelete, v => { st.ConfirmDelete = v; st.Save(); });
            Chk("SetNotify", st.Notify, v =>
            {
                st.Notify = v; st.Save();
                SetStatus(I18n.T(v ? "已开启系统通知" : "已关闭系统通知"));
            });
            Chk("SetCheckUpdate", st.CheckUpdate, v => { st.CheckUpdate = v; st.Save(); ResetUpdateTimer(); RenderUpdate(); });
            Chk("SetAutoUpdate", st.AutoUpdate, v => { st.AutoUpdate = v; st.Save(); RenderUpdate(); });
            Chk("SetMinTray", st.MinimizeToTray, v => { st.MinimizeToTray = v; st.Save(); });
            Chk("SetLangAuto", st.LanguageAuto, v =>
            {
                st.LanguageAuto = v;
                if (v)
                {
                    string d = I18n.DetectSystemLanguage();
                    if (d != st.Language)
                    {
                        st.Language = d;
                        st.Save();
                        SetStatus(I18n.T("切换语言后启点会自动重启"));
                        App.Restart();
                        return;
                    }
                }
                st.Save();
            });
            Chk("SetFollowSystem", st.FollowSystemTheme, v =>
            {
                st.FollowSystemTheme = v; st.Save();
                ApplyTheme();
            });
            Chk("SetSelfStart", SelfStart.IsEnabled(), v =>
            {
                SelfStart.SetEnabled(v);
                if (App.Tray != null) App.Tray.SyncAutoStart();
                SetStatus(I18n.T("开机自动启动启点") + " · " + (v ? I18n.T("启用") : I18n.T("已禁用")));
            });
            Chk("SetStartHidden", st.AutoStartHidden, v =>
            {
                st.AutoStartHidden = v; st.Save();
                if (SelfStart.IsEnabled()) SelfStart.SetEnabled(true);   // 重写自启命令里的启动参数
                SetStatus(I18n.T("开机自启参数已更新"));
            });
            Chk("SetAnimate", st.Animate, v =>
            {
                st.Animate = v; st.Save();
                SetStatus(I18n.T(v ? "已开启窗口与页面动画" : "已关闭窗口与页面动画"));
            });
            Chk("SetAutoBroker", st.AutoBroker, v =>
            {
                st.AutoBroker = v; st.Save();
                if (v && !Priv.CanLocal && !Priv.BrokerUp()) AutoBroker();
                SetStatus(I18n.T(v ? "已开启自动启用提权代理" : "已关闭自动启用提权代理"));
            });
            Chk("SetServiceProtection", st.ServiceProtection, v =>
            {
                if (!v && !Dialogs.VerifyProtection(_win)) { SetChk("SetServiceProtection", true); return; }
                st.ServiceProtection = v; st.Save();
                SetStatus(I18n.T(v ? "服务保护已开启" : "验证通过，服务保护已关闭"));
                StartScan();   // 锁标记由 Scan 按开关重算，立即重扫一次
            });
            Chk("SetShowAllServices", st.ShowAllServices, v =>
            {
                st.ShowAllServices = v; st.Save();
                SetStatus(I18n.T("显示全部服务") + " · " + I18n.T(v ? "已启用" : "已禁用"));
                StartScan();   // 默认视图与全量视图条目数不同，立即重扫一次
            });

            // v1.26.1：关闭主窗口三态下拉，替换旧的「关闭窗口时收到托盘」开关。
            // 写 CloseAction 时同步镜像字段 CloseToTray，避免遗留入口把它覆盖回去。
            var closeBox = Find<ComboBox>("SetCloseAction");
            if (closeBox != null)
            {
                foreach (int act in new int[] { 0, 1, 2 })
                {
                    string label = act == 0 ? I18n.T("每次询问") : act == 1 ? I18n.T("彻底退出") : I18n.T("保留托盘");
                    closeBox.Items.Add(new ComboBoxItem { Content = label, Tag = act });
                }
                closeBox.SelectionChanged += (s2, e2) =>
                {
                    if (_syncingCombo) return;
                    var it = closeBox.SelectedItem as ComboBoxItem;
                    if (it == null || !(it.Tag is int)) return;
                    int act = (int)it.Tag;
                    var st2 = Settings.Current;
                    if (act == st2.CloseAction) return;
                    st2.CloseAction = act;
                    st2.CloseToTray = act == 2;
                    st2.Save();
                };
                SelectCloseAction(st.CloseAction);
            }

            var keep = Find<ComboBox>("SetLogKeep");
            if (keep != null)
            {
                foreach (int n in new int[] { 1, 3, 5, 10, 20 })
                    keep.Items.Add(new ComboBoxItem { Content = n + " " + I18n.T("份"), Tag = n });
                keep.SelectionChanged += (s2, e2) =>
                {
                    if (_syncingCombo) return;
                    var it = keep.SelectedItem as ComboBoxItem;
                    if (it == null || !(it.Tag is int)) return;
                    int n = (int)it.Tag;
                    if (n == Settings.Current.LogKeepCount) return;
                    Settings.Current.LogKeepCount = n;
                    Settings.Current.Save();
                    try { AppPaths.RotateLog(n); } catch { }
                    SetStatus(I18n.T("日志保留份数") + " · " + n + " " + I18n.T("份"));
                };
                SelectLogKeep(Settings.Current.LogKeepCount);
            }

            for (int i = 0; i < I18n.Codes.Length; i++)
            {
                var rb = Find<RadioButton>("Lang" + i);
                if (rb == null) continue;
                int idx = i;
                rb.Checked += (s, e) => SwitchLanguage(idx);
            }

            var b1 = Find<Button>("BtnDataDir"); if (b1 != null) b1.Click += (s, e) => OpenPath(AppPaths.DataDir);
            var b2 = Find<Button>("BtnLog"); if (b2 != null) b2.Click += (s, e) => ShowPage(3);
            var b3 = Find<Button>("BtnBackup"); if (b3 != null) b3.Click += (s, e) => OpenPath(AppPaths.BackupDir);
            var bDs = Find<Button>("BtnDesktopShortcut"); if (bDs != null) bDs.Click += (s, e) => CreateDesktopShortcut();
            var b4 = Find<Button>("BtnReset"); if (b4 != null) b4.Click += (s, e) =>
            {
                if (!Dialogs.Confirm(_win, I18n.T("恢复默认设置"), I18n.T("恢复默认设置") + "？")) return;
                Settings.Reset();
                SetStatus(I18n.T("已恢复默认设置"));
                App.Restart();
            };

            // P1-4 启动项快照：创建 / 打开目录 / 列表里的还原与删除
            var snapC = Find<Button>("BtnSnapshotCreate");
            if (snapC != null) snapC.Click += (s, e) =>
            {
                var d = Snapshot.Capture(I18n.T("手动创建"));
                RefreshSnapshotList();
                SetStatus(I18n.T("已创建快照") + " · " + d.Id + " · " + d.Total + " " + I18n.T("项"));
            };
            var snapD = Find<Button>("BtnSnapshotDir");
            if (snapD != null) snapD.Click += (s, e) =>
            {
                try { Directory.CreateDirectory(Snapshot.SnapshotsDir); } catch { }
                OpenPath(Snapshot.SnapshotsDir);
            };

            SyncSettingsPage();
            RefreshSnapshotList();
        }

        /// <summary>依赖项没有落点时把整行压暗并禁用，避免用户对着无效开关反复点。</summary>
        static void DimRow(CheckBox box, bool enabled)
        {
            if (box == null) return;
            box.IsEnabled = enabled;
            var row = box.Parent as FrameworkElement;
            if (row != null) row.Opacity = enabled ? 1.0 : 0.45;
        }

        void SyncSettingsPage()
        {
            var st = Settings.Current;
            SetChk("SetDark", st.Dark);
            SetChk("SetConfirmDelete", st.ConfirmDelete);
            SetChk("SetNotify", st.Notify);
            SetChk("SetCheckUpdate", st.CheckUpdate);
            SetChk("SetAutoUpdate", st.AutoUpdate);
            SelectUpdateHours(st.UpdateHours);
            SelectLogKeep(st.LogKeepCount);
            SelectCloseAction(st.CloseAction);
            SetChk("SetMinTray", st.MinimizeToTray);
            SetChk("SetFollowSystem", st.FollowSystemTheme);
            SetChk("SetLangAuto", st.LanguageAuto);
            SetChk("SetSelfStart", SelfStart.IsEnabled());
            SetChk("SetStartHidden", st.AutoStartHidden);
            SetChk("SetAnimate", st.Animate);
            SetChk("SetAutoBroker", st.AutoBroker);
            SetChk("SetShowAllServices", st.ShowAllServices);
            SetChk("SetServiceProtection", st.ServiceProtection);
            // 跟随系统时手动主题开关无意义；未开自启时“隐藏到托盘”也没有落点
            DimRow(Find<CheckBox>("SetDark"), !st.FollowSystemTheme);
            // 提权统一交给侧栏那张卡片，设置页不再有「管理员常驻」开关；
            // 普通自启与「隐藏到托盘」始终可点，登录时多起的进程由单实例互斥合并。
            DimRow(Find<CheckBox>("SetSelfStart"), true);
            DimRow(Find<CheckBox>("SetStartHidden"), true);
            var rb = Find<RadioButton>("Lang" + I18n.Index);
            if (rb != null) rb.IsChecked = true;
        }

        void SetChk(string name, bool v) { var c = Find<CheckBox>(name); if (c != null) c.IsChecked = v; }

        // ================= P1-4 启动项快照 =================

        /// <summary>设置页里的快照列表（最多 8 份），每行带「还原」「删除」。</summary>
        void RefreshSnapshotList()
        {
            var host = Find<StackPanel>("SnapshotList");
            if (host == null) return;
            host.Children.Clear();
            // 这里只列真实快照。v1.18.0 曾把两段「关于页更新日志」误植到本列表，
            // 导致设置页的启动项快照里出现 v1.x.x 的版本条目；日志统一由 BuildChangelog 负责。
            var list = Snapshot.List();
            if (list.Count == 0)
            {
                host.Children.Add(new TextBlock
                {
                    Text = I18n.T("还没有快照，点「创建快照」先存一份。"),
                    FontSize = 11, Foreground = Theme.TextMuted,
                    Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap
                });
                FadeInPanel(host);
                return;
            }
            for (int i = 0; i < list.Count && i < 8; i++)
            {
                var d = list[i];
                string sid = d.Id;
                var row = new Grid { Margin = new Thickness(0, 8, 0, 0) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(new TextBlock
                {
                    Text = d.Created + " · " + d.Total + " " + I18n.T("项"),
                    FontSize = 12, Foreground = Theme.TextMain, TextTrimming = TextTrimming.CharacterEllipsis
                });
                sp.Children.Add(new TextBlock
                {
                    Text = sid + (string.IsNullOrEmpty(d.Reason) ? "" : " · " + d.Reason),
                    FontSize = 10, Foreground = Theme.TextMuted, TextTrimming = TextTrimming.CharacterEllipsis
                });
                row.Children.Add(sp);
                var bR = SmallButton("还原", () => DoRestore(sid), false);
                bR.Margin = new Thickness(8, 0, 0, 0);
                Grid.SetColumn(bR, 1);
                row.Children.Add(bR);
                var bD = SmallButton("删除快照", () =>
                {
                    if (!Dialogs.Confirm(_win, I18n.T("删除快照"), I18n.T("删除快照") + " " + sid + "？")) return;
                    Snapshot.Delete(sid);
                    RefreshSnapshotList();
                    SetStatus(I18n.T("已删除快照") + " · " + sid);
                }, false);
                bD.Margin = new Thickness(8, 0, 0, 0);
                Grid.SetColumn(bD, 2);
                row.Children.Add(bD);
                host.Children.Add(row);
            }
            FadeInPanel(host);
        }

        /// <summary>二次确认后异步执行还原；确认框里列明将删除的项与数量。</summary>
        void DoRestore(string id)
        {
            var p = Snapshot.Plan(id);
            if (p.Snapshot == null) { ShowMessage(I18n.T("还原快照"), I18n.T("快照不存在或已损坏"), true); return; }
            string msg = I18n.T("还原会删除快照之后新增的启动项，再按快照重建；还原前会自动再存一份快照，任务计划只覆盖同名任务。")
                + Environment.NewLine + Environment.NewLine + p.Summary;
            if (p.ToRemove.Count > 0)
            {
                msg += Environment.NewLine + I18n.T("将删除") + "：";
                for (int i = 0; i < p.ToRemove.Count && i < 8; i++)
                    msg += Environment.NewLine + "  · " + (p.ToRemove[i].Name ?? "");
                if (p.ToRemove.Count > 8) msg += Environment.NewLine + "  …";
            }
            if (!Dialogs.Confirm(_win, I18n.T("还原快照"), msg)) return;
            SetStatus(I18n.T("正在还原快照…"));
            Task.Run(() =>
            {
                var r = Snapshot.Restore(id);
                Ui(() =>
                {
                    RefreshSnapshotList();
                    Reload();
                    if (r.Ok)
                        SetStatus(I18n.T("还原完成") + " · " + r.Removed + " " + I18n.T("删除") + " / " + r.Restored + " " + I18n.T("恢复"));
                    else
                        ShowMessage(I18n.T("还原快照"), I18n.T("部分项目还原失败，可查看日志或还原回退快照") + "：" + string.Join("；", r.Failures.ToArray()), true);
                });
            });
        }

        /// <summary>外部（托盘菜单）改过状态后，把设置页的开关与压暗状态重新对齐。</summary>
        public void RefreshSettingsView()
        {
            try { SyncSettingsPage(); } catch (Exception ex) { AppPaths.Log(ex, "刷新设置页"); }
            try { RefreshAdminCard(); } catch { }
        }

        void Chk(string name, bool init, Action<bool> on)
        {
            var c = Find<CheckBox>(name);
            if (c == null) return;
            c.IsChecked = init;
            c.Click += (s, e) => { try { on(c.IsChecked == true); } catch (Exception ex) { AppPaths.Log(ex, "设置"); } };
        }

        /// <summary>登录任务（提权代理常驻）的开关：界面上已不暴露这个开关，保留给内部与自动化调用。</summary>
        public void ToggleAdminStart(bool on)
        {
            bool current = SelfStart.IsTaskInstalled();
            if (on == current) { RefreshAdminCard(); return; }

            // 建/删登录计划任务需要管理员权限：先确保提权代理在线（本会话只问一次 UAC），
            // 之后 schtasks 由代理执行，开关按真实任务状态回填，主窗口不重启。
            if (!Priv.CanLocal && !Priv.BrokerUp())
            {
                SetStatus(I18n.T("正在请求管理员权限…"));
                if (!Broker.StartElevated())
                {
                    RefreshAdminCard();
                    SetStatus(I18n.T("提权没有完成：请在 UAC 提示里点「是」。"));
                    return;
                }
            }

            bool ok = on ? SelfStart.CreateTask() : SelfStart.DeleteTask();
            bool now = SelfStart.IsTaskInstalled();
            Settings.Current.AdminAutostart = ok && now;
            Settings.Current.Save();
            RefreshAdminCard();
            SetStatus(ok ? (on ? I18n.T("已启用管理员常驻") : I18n.T("已关闭管理员常驻"))
                         : I18n.T("无法创建管理员启动任务，请确认当前账户属于管理员组。"));
        }

        void RefreshAdminCard()
        {
            // 调用点常常就在 UI 线程（按钮、托盘菜单）：Ping 管道要 400 ms，读任务要起 schtasks，
            // 全部挪到后台，UI 只负责最后把文案贴上去。
            Task.Run(delegate ()
            {
                bool broker = false;
                try { broker = Priv.BrokerUp(); } catch { }
                RefreshAdminCard(broker);
            });
        }

        void RefreshAdminCard(bool broker)
        {
            // schtasks /query 是外部进程，冷启动能到 200-400 ms：
            // 之前整段跑在 UI 线程上，正是启动遮罩末尾那次 473 ms 停顿的来源。
            bool task = false, stale = false;
            try
            {
                task = SelfStart.IsTaskInstalled();
                if (task)
                {
                    string taskCmd = SelfStart.TaskCommand();
                    stale = !SelfStart.TaskMatchesExe(taskCmd) || !SelfStart.TaskMatchesArgs();
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "读登录任务状态"); }
            Ui(delegate { ApplyAdminCard(broker, task, stale); });
        }

        /// <summary>权限卡片只在 UI 线程上贴文案：数据已经在后台算好，这里不能再碰磁盘与管道。</summary>
        void ApplyAdminCard(bool broker, bool task, bool stale)
        {
            _brokerUp = broker;
            bool ready = Priv.CanLocal || broker;
            string title, hint;
            bool warn = false;
            if (Priv.CanLocal)
            {
                title = I18n.T("管理员权限");
                hint = stale ? I18n.T("登录任务还是旧参数或旧路径，启用代理时自动重建")
                    : task ? I18n.T("管理员常驻已启用") : I18n.T("全部来源均可读写");
            }
            else if (broker)
            {
                title = I18n.T("提权代理已就绪");
                hint = stale ? I18n.T("登录任务还是旧参数或旧路径，启用代理时自动重建")
                    : task ? I18n.T("管理员常驻已启用") : I18n.T("特权操作自动交给提权代理");
                warn = stale;
            }
            else
            {
                title = I18n.T("普通权限");
                hint = stale ? I18n.T("登录任务还是旧参数或旧路径，启用代理时自动重建")
                    : task ? I18n.T("管理员常驻已启用，重启后提权代理才在线") : I18n.T("提权代理未启用，点右侧启用");
                warn = true;
            }
            // 侧栏窄卡片只放得下一行短说明；完整 hint 仍留在设置页宽卡片与 ToolTip 里
            string mini = stale ? I18n.T("登录任务参数过旧，启用时自动重建")
                : Priv.CanLocal ? I18n.T("全部来源均可读写")
                : broker ? I18n.T("特权操作自动交给提权代理")
                : I18n.T("启用后可管理 HKLM 与任务计划");
            ApplyAdminView(title, hint, ready, warn, mini);
        }

        /// <summary>
        /// 权限状态有两处显示：侧栏只放得下短标题 + 一行短说明，设置页「启动与提权」里那张宽卡片才放得下整句话。
        /// 三处必须同时更新，否则窄栏那行在俄语/日语下会被省略号吃掉一半。
        /// </summary>
        void ApplyAdminView(string title, string hint, bool ready, bool warn, string mini = null)
        {
            var t1 = Find<TextBlock>("AdminTitle");
            if (t1 == null) return;
            t1.Text = title;
            var t2 = Find<TextBlock>("AdminTitle2");
            if (t2 != null) t2.Text = title;
            var h = Find<TextBlock>("AdminHint");
            if (h != null) h.Text = hint;
            var hm = Find<TextBlock>("AdminHintMini");
            if (hm != null) hm.Text = mini ?? hint;
            var card = Find<Border>("AdminCard");
            if (card != null) card.ToolTip = title + " · " + hint;
            var dotBrush = warn ? Theme.Warning : Theme.Success;
            var d1 = Find<Ellipse>("AdminDot");
            if (d1 != null) d1.Fill = dotBrush;
            var d2 = Find<Ellipse>("AdminDot2");
            if (d2 != null) d2.Fill = dotBrush;
            var a1 = Find<Button>("AdminAction");
            if (a1 != null) a1.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
            var a2 = Find<Button>("AdminAction2");
            if (a2 != null) a2.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        }

        void SwitchLanguage(int idx)
        {
            var st = Settings.Current;
            if (idx < 0 || idx >= I18n.Codes.Length) return;
            if (I18n.Codes[idx] == st.Language) return;
            st.Language = I18n.Codes[idx];
            st.LanguageAuto = false;   // 手选过就不再跟随系统
            st.Save();
            SetStatus(I18n.T("切换语言后启点会自动重启"));
            App.Restart();
        }

        void OpenPath(string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { ShowMessage(I18n.T("打不开位置"), ex.Message, true); }
        }

        /// <summary>设置页「创建桌面快捷方式」：只新增文件，已有同名文件一律不碰，结果如实回显。</summary>
        /// <summary>设置页与托盘菜单共用；只新增 .lnk，不覆盖、不删除。</summary>
        public void CreateDesktopShortcut()
        {
            string detail;
            string r = DesktopShortcut.Create(out detail);
            switch (r)
            {
                case "created":
                    SetStatus(I18n.T("已创建桌面快捷方式"));
                    ShowMessage(I18n.T("已创建桌面快捷方式"), I18n.T("桌面快捷方式已放在桌面，双击即可打开启点。") + "\n" + detail, false);
                    break;
                case "exists-ours":
                    SetStatus(I18n.T("桌面快捷方式已存在"));
                    ShowMessage(I18n.T("桌面快捷方式已存在"), I18n.T("桌面上已有指向当前启点的快捷方式，未做任何改动。") + "\n" + detail, false);
                    break;
                case "name-conflict":
                    SetStatus(I18n.T("桌面已有同名文件"));
                    ShowMessage(I18n.T("桌面已有同名文件"), I18n.T("桌面上已存在同名文件，为安全起见未覆盖、未删除。") + "\n" + detail, true);
                    break;
                default:
                    SetStatus(I18n.T("创建桌面快捷方式失败"));
                    ShowMessage(I18n.T("创建桌面快捷方式失败"), detail, true);
                    break;
            }
        }

        void OpenLog()
        {
            try
            {
                if (!File.Exists(AppPaths.LogFile)) { ShowMessage(I18n.T("查看日志"), I18n.T("还没有日志文件。"), false); return; }
                Process.Start("notepad.exe", "\"" + AppPaths.LogFile + "\"");
            }
            catch (Exception ex) { ShowMessage(I18n.T("查看日志"), ex.Message, true); }
        }

        // ================= 关于页 =================
        const string RepoUrl = "https://github.com/JujuMLQwQ";
        // 项目仓库：软件内「项目主页」与「打开 GitHub」都指向这里，自动升级的资产也来自这个仓库。
        const string ProjectUrl = "https://github.com/JujuMLQwQ/QiDian-Startup-Manager";
        const string MailAddr = "jujuawa@qq.com";
        const string BiliUrl = "https://space.bilibili.com/1756877573";
        const string SignText = "只是想把心里想做的事，一件一件都做完 —— 若真能全部完成，那该有多好。";

        const string MitText = "MIT License\r\n\r\nCopyright (c) 2025 JujuMLQwQ\r\n\r\nPermission is hereby granted, free of charge, to any person obtaining a copy\r\nof this software and associated documentation files (the \"Software\"), to deal\r\nin the Software without restriction, including without limitation the rights\r\nto use, copy, modify, merge, publish, distribute, sublicense, and/or sell\r\ncopies of the Software, and to permit persons to whom the Software is\r\nfurnished to do so, subject to the following conditions:\r\n\r\nThe above copyright notice and this permission notice shall be included in all\r\ncopies or substantial portions of the Software.\r\n\r\nTHE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR\r\nIMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,\r\nFITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE\r\nAUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER\r\nLIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,\r\nOUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE\r\nSOFTWARE.";

        /// <summary>
        /// v1.26.2 R3-01：统一的版本显示格式 v{Version} · {形态}。
        /// 纯函数：不读 UI、不写盘、不发网络；形态复用既有 I18n「安装版 / 便携版」词条。
        /// </summary>
        internal static string VersionLabel()
        {
            return "v" + App.Version + " · " + I18n.T(AppPaths.Portable ? "便携版" : "安装版");
        }

        void BuildAbout()
        {
            var info = Find<StackPanel>("AboutInfo");
            var title = Find<TextBlock>("AboutTitle");
            var sub = Find<TextBlock>("AboutSub");
            var tag = Find<TextBlock>("AboutTagline");
            if (title != null) title.Text = I18n.T("启点 · 启动管理器");
            if (tag != null)
                tag.Text = I18n.T("四类启动位置") + " · " + I18n.T("注册表") + " / " + I18n.T("启动文件夹")
                    + " / " + I18n.T("任务计划") + " / " + I18n.T("起点托管");
            if (sub != null)
                sub.Text = "v" + App.Version + " · " + I18n.T(AppPaths.Portable ? "便携版" : "安装版") + " · " + OsInfo.FullName;
            if (info != null)
            {
                info.Children.Clear();
                AddInfo(info, I18n.T("名称"), "启点 · 启动管理器（QiDian Startup Manager）");
                AddInfo(info, I18n.T("版本"), VersionLabel());
                AddInfo(info, I18n.T("运行环境"), OsInfo.FullName + "  ·  CLR " + Environment.Version);
                AddInfo(info, I18n.T("安装形态"), I18n.T(AppPaths.Portable ? "便携版" : "安装版"));
                AddInfo(info, I18n.T("数据目录"), AppPaths.DataDir);
                AddInfo(info, I18n.T("作者"), "JujuMLQwQ");
                AddInfo(info, I18n.T("设计与实现"), I18n.T("DeepSeek（Little Code Sauce） · WorkBuddy"));
                AddInfo(info, I18n.T("测试与验收"), "JujuMLQwQ");
                AddInfo(info, I18n.T("项目主页"), ProjectUrl);
            }

            var logoHost = Find<ContentControl>("AboutLogo");
            if (logoHost != null) logoHost.Content = Logo.Icon(52);
            var avatar = Find<Ellipse>("AboutAvatar");
            var fb = Find<TextBlock>("AboutAvatarFallback");
            if (avatar != null)
            {
                ImageSource src = Logo.Avatar();
                if (src != null)
                {
                    var ib = new ImageBrush(src) { Stretch = Stretch.UniformToFill };
                    avatar.Fill = ib;
                    if (fb != null) fb.Visibility = Visibility.Collapsed;
                }
                else
                {
                    avatar.Fill = Theme.CardHover;
                    if (fb != null) fb.Visibility = Visibility.Visible;
                }
            }
            // 作者卡写项目所有者本人；共同编写者放在副标题与「项目信息」的「设计与实现」行，
            // 避免把 AI 名字摆在用户头像旁边，造成「作者是 AI」的误会。
            var aTag = Find<TextBlock>("AboutAuthorTag");
            if (aTag != null) aTag.Text = I18n.T("项目所有者 · 设计与实现：DeepSeek & WorkBuddy");
            var aName = Find<TextBlock>("AboutAuthorName");
            if (aName != null) aName.Text = "JujuMLQwQ";

            var author = Find<StackPanel>("AboutAuthor");
            if (author != null)
            {
                author.Children.Clear();
                AddLink(author, "GitHub", "github.com/JujuMLQwQ/QiDian-Startup-Manager", ProjectUrl);
                AddLink(author, I18n.T("邮箱"), MailAddr, "mailto:" + MailAddr);
                AddLink(author, I18n.T("B站"), BiliUrl, BiliUrl);
            }
            var sign = Find<TextBlock>("AboutSign");
            if (sign != null) sign.Text = "“" + I18n.T(SignText) + "”";

            var lic = Find<TextBlock>("AboutLicense");
            if (lic != null) lic.Text = I18n.T(LicenseText);

            var rwTitle = Find<TextBlock>("RewardTitle");
            if (rwTitle != null) rwTitle.Text = I18n.T("支持一下");
            var rwText = Find<TextBlock>("RewardText");
            if (rwText != null) rwText.Text = I18n.T("如果启点帮你省下了折腾启动项的时间，欢迎扫码赞赏。金额随意，心意最重要；项目会继续免费开源。");
            var rwImg = Find<Image>("RewardImage");
            if (rwImg != null) rwImg.Source = Logo.Reward();

            BuildFaq();
            BuildChangelog();
        }

        const string LicenseText = "本程序以 MIT 许可证开源：可以自由使用、修改、分发，也可以用于商业项目，只需保留版权声明与许可证原文。软件按「现状」提供，不附带任何担保。";

        void AddInfo(Panel host, string label, string value)
        {
            var g = new Grid();
            g.Margin = new Thickness(0, 0, 0, 7);
            g.ColumnDefinitions.Add(new ColumnDefinition());
            // 标签列自适应：英文「Design & implementation」比中文长，写死 92 会被截断
            g.ColumnDefinitions[0].Width = GridLength.Auto;
            g.ColumnDefinitions[0].MinWidth = 92;
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
            var l = new TextBlock();
            l.Text = label; l.FontSize = 12; l.Foreground = Theme.TextMuted; l.VerticalAlignment = VerticalAlignment.Top;
            // 自适应列之后必须留出间隙，否则英文长标签会贴住右侧取值
            l.Margin = new Thickness(0, 0, 14, 0);
            var v = new TextBlock();
            v.Text = value; v.FontSize = 12; v.Foreground = Theme.TextMain; v.TextWrapping = TextWrapping.Wrap;
            Grid.SetColumn(v, 1);
            g.Children.Add(l);
            g.Children.Add(v);
            host.Children.Add(g);
        }

        void AddBullet(Panel host, string text)
        {
            var t = new TextBlock();
            t.Text = "•   " + text;
            t.FontSize = 12;
            t.Foreground = Theme.TextSub;
            t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new Thickness(0, 0, 0, 8);
            t.LineHeight = 19;
            host.Children.Add(t);
        }

        /// <summary>内置的中文使用说明（Manual.txt 嵌入资源，已融合原来的常见问题）。</summary>
        static string LoadManual()
        {
            try
            {
                var asm = typeof(Shell).Assembly;
                // 七种语言各自读对应的内置说明；繁体中文仍由简中原文做字表转换。
                // 任何语言都不再回退英文说明书，避免切语言后整页英文或中文残留。
                string res;
                switch (I18n.Lang)
                {
                    case "zh-CN": res = "Manual.txt"; break;
                    case "zh-TW": res = "Manual.txt"; break;
                    case "ja-JP": res = "Manual.ja.txt"; break;
                    case "ko-KR": res = "Manual.ko.txt"; break;
                    case "ru-RU": res = "Manual.ru.txt"; break;
                    case "de-DE": res = "Manual.de.txt"; break;
                    default: res = "Manual.en.txt"; break;
                }
                using (var s = asm.GetManifestResourceStream(res))
                {
                    if (s == null) return "";
                    using (var r = new StreamReader(s, Encoding.UTF8))
                    {
                        string text = r.ReadToEnd();
                        return I18n.Lang == "zh-TW" ? I18n.ToTraditional(text) : text;
                    }
                }
            }
            catch { return ""; }
        }

        static bool IsSection(string l)
        {
            if (l.StartsWith("# ")) return true;   // 英文说明用 "# " 标记章节，避免与正文编号混淆
            if (l.Length < 2 || l.IndexOf('、') < 0) return false;
            return "一二三四五六七八九十".IndexOf(l[0]) >= 0;
        }

        /// <summary>关于页「使用说明」：把内置说明按章节渲染成卡片；常见问题已融进第十五节。</summary>
        void BuildFaq()
        {
            var host = Find<StackPanel>("AboutFaq");
            if (host == null) return;
            host.Children.Clear();
            string text = LoadManual();
            if (text.Length == 0) { BuildFaqLegacy(host); return; }

            var sections = new List<KeyValuePair<string, List<string>>>();
            string title = "";
            var body = new List<string>();
            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string l = raw.TrimEnd();
                if (l.Length == 0) { if (body.Count > 0) body.Add(""); continue; }
                bool sep = true;
                foreach (char c in l) if (c != '=' && c != '-') { sep = false; break; }
                if (sep && l.Length >= 3) continue;
                    if (IsSection(l))
                    {
                        if (title.Length > 0 || body.Count > 0)
                            sections.Add(new KeyValuePair<string, List<string>>(title, new List<string>(body)));
                        title = l.StartsWith("# ") ? l.Substring(2) : l; body.Clear(); continue;
                    }
                body.Add(l);
            }
            if (title.Length > 0 || body.Count > 0)
                sections.Add(new KeyValuePair<string, List<string>>(title, new List<string>(body)));

            foreach (var sec in sections)
            {
                var card = new Border();
                card.Background = Theme.Card;
                card.CornerRadius = new CornerRadius(10);
                card.Padding = new Thickness(16, 14, 16, 14);
                card.Margin = new Thickness(0, 0, 0, 10);
                var sp = new StackPanel();
                if (sec.Key.Length > 0)
                {
                    var q = new TextBlock();
                    q.Text = sec.Key;
                    q.FontSize = 12.5; q.FontWeight = FontWeights.SemiBold; q.Foreground = Theme.TextMain;
                    q.TextWrapping = TextWrapping.Wrap;
                    q.Margin = new Thickness(0, 0, 0, 8);
                    sp.Children.Add(q);
                }
                var a = new TextBlock();
                a.Text = string.Join("\n", sec.Value.ToArray()).TrimEnd();
                a.FontSize = 12; a.Foreground = Theme.TextSub; a.TextWrapping = TextWrapping.Wrap;
                a.LineHeight = 19;
                sp.Children.Add(a);
                card.Child = sp;
                host.Children.Add(card);
            }
        }

        /// <summary>嵌入资源缺失时的兜底：仍显示五语的常见问题，不让页面空白。</summary>
        void BuildFaqLegacy(Panel host)
        {
            string[][] qa = new string[][]
            {
                new string[] { "禁用启动项会把它删掉吗？", "不会。注册表与启动文件夹的项会移入隔离区，随时可以原样启用；只有「删除」才会真正移除。" },
                new string[] { "为什么有的项显示「文件缺失」？", "它的启动命令指向的程序已经不在了，通常是卸载残留。这类项建议直接删除，留着每次开机都会白跑一趟。" },
                new string[] { "「以管理员身份常驻」有什么用？", "用来管理系统级（需要管理员权限）的启动项与计划任务。开启后会创建一个登录计划任务，登录时静默提权，不再每次弹 UAC。" },
                new string[] { "点了提权，为什么要重新打开程序？", "Windows 的权限在进程启动那一刻确定，无法中途提升。启点会以管理员身份重新拉起自己，旧窗口随即退出。" },
                new string[] { "便携版和安装版有什么区别？", "便携版解压即用，配置与日志写在程序目录，适合放 U 盘；安装版装到用户目录，带桌面与开始菜单快捷方式，并注册卸载入口。" },
                new string[] { "任务计划里的项为什么不能编辑？", "任务由系统计划服务托管，触发条件请用 Windows 任务计划程序修改；启点负责列出、启用、禁用与删除。" },
                new string[] { "关掉窗口后程序去哪了？", "默认收到系统托盘，托管守护继续工作；双击托盘图标即可回来，右键菜单可以彻底退出。" }
            };
            for (int i = 0; i < qa.Length; i++)
            {
                var card = new Border();
                card.Background = Theme.Card;
                card.CornerRadius = new CornerRadius(10);
                card.Padding = new Thickness(16, 14, 16, 14);
                card.Margin = new Thickness(0, 0, 0, 10);
                var sp = new StackPanel();
                var q = new TextBlock();
                q.Text = (i + 1) + ".  " + I18n.T(qa[i][0]);
                q.FontSize = 12.5; q.FontWeight = FontWeights.SemiBold; q.Foreground = Theme.TextMain;
                q.TextWrapping = TextWrapping.Wrap;
                var a = new TextBlock();
                a.Text = I18n.T(qa[i][1]);
                a.FontSize = 12; a.Foreground = Theme.TextSub; a.TextWrapping = TextWrapping.Wrap;
                a.Margin = new Thickness(0, 7, 0, 0); a.LineHeight = 20;
                sp.Children.Add(q);
                sp.Children.Add(a);
                card.Child = sp;
                host.Children.Add(card);
            }
        }

        void BuildChangelog()
        {
            var host = Find<StackPanel>("AboutChanges");
            if (host == null) return;
            host.Children.Clear();
            // v1.26.0 新增 3 条七语真译词条（含 _de 德译与繁中转换）；v1.25.9 新增 3 条；v1.25.8 新增 3 条；v1.25.7 复用既有七语词条。
            // v1.26.1 新增 3 条七语真译词条（含 _de 德译与繁中转换）。
            // v1.26.2 新增 3 条七语真译词条（含 _de 德译与繁中转换），历史各组逐字不动。
            // v1.26.3 本版 3 条走 T01 已预埋的七语真译 + _de 德译基线，历史各组逐字不动。
            AddLog(host, "v1.26.3", new string[]
            {
                I18n.T("九个自绘弹窗共用同一副圆角骨架：阴影外移、内容按圆角裁剪，浅色模式四角不再显出方角暗边；切换深浅主题时已打开的弹窗颜色也会跟随。"),
                I18n.T("托盘「检查更新」菜单不再自动消失：超时后状态列显示「检查失败」，成功与失败都靠点菜单外面或按 Esc 收起；托盘「关于」改名「项目信息」并新增「更新日志」，三项分别直达关于页三个页签。"),
                I18n.T("日志页筛选按钮不再随焦点或七语计数位移，侧栏新增「常规」「其他」只读分组小标题；卸载器会等自身进程退出后再删除，卸载后不再残留卸载.exe。"),
            });
            AddLog(host, "v1.26.2", new string[]
            {
                I18n.T("自动更新下载完成后不再自动重启：界面显示「更新已下载完成」与「重启更新」，点一下才自动重启并更新到新版本，正在工作时不会被打断；也可点「稍后重启」取消，残留包下次启动按版本闸门忽略。"),
                I18n.T("关闭询问窗的勾选框改用与主程序同族的自绘圆角样式，颜色随主题切换；窗口留白整体收紧，三态决策、记住选择与无边框不可拖动的行为不变。"),
                I18n.T("版本号统一显示为「v{版本} · 安装版/便携版」：标题栏胶囊、关于页版本行与两个使用说明弹窗都带形态标识，复用既有七语词条与德语真译，不新增形态词条。"),
            });
            AddLog(host, "v1.26.1", new string[]
            {
                I18n.T("检查间隔新增「每周 / 每月 / 每半年」三档（168 / 720 / 4320 小时），下拉与状态栏改用频率词；定时器轮询间隔夹取到 24 小时以内，真正的检查间隔仍由节流判定负责，长周期不再抛异常。"),
                I18n.T("关闭主窗口时新增询问窗：可彻底退出、保留托盘后台运行或取消，并能记住选择；设置页与两处遗留窗口统一收敛为同一套三态设置，不再互相覆盖。"),
                I18n.T("补齐六档间隔、关闭询问窗与三态设置的七语真译（含德语真译与繁体中文自动转换），并重跑灰盒、自动更新专项与安装版回归。"),
            });
            AddLog(host, "v1.26.0", new string[]
            {
                I18n.T("已是最新版本时不再误报「发现新版本」：启动时对账上次检查结论，只有 GitHub 上确实更新的版本才会显示更新提示与按钮；旧结论不会再触发下载或覆盖安装。"),
                I18n.T("点「立即更新」后按钮立即禁用并依次显示准备中、正在检查、下载进度、即将重启等过渡状态，不再出现点了没反应、过一会才报失败。"),
                I18n.T("检测到更新时自动从 GitHub Release 获取更新说明并在设置页展示；没有更新时界面保持原样。更新说明作为第三方内容做长度与行数净化，不参与七语文案翻译。"),
            });
            AddLog(host, "v1.25.9", new string[]
            {
                I18n.T("修复启动后未联网检查时点「立即更新」误报「新版本还没有可用的便携版资产」：上次检查的 Release 资产清单现在与结论一起保存，恢复时回填，缺失时先联网补查再下载。"),
                I18n.T("圆角按钮获得键盘焦点时不再叠出黑色直角虚线框：主界面自绘样式与弹窗按钮统一改为同圆角的高亮描边，Tab 顺序与键盘可达性不变。"),
                I18n.T("补齐下载失败提示的七语真译，并把升级替换失败的回执文案从「无法启动升级脚本」改为「更新文件替换失败，请重试」，不再把文件替换失败误说成脚本启动失败。"),
            });
            AddLog(host, "v1.25.8", new string[]
            {
                I18n.T("窗口最小宽度加宽到 1360 DIP（高度 860 不变），六处数值同源并在小工作区把实际宽高收敛回工作区；浅色主题重设十支分层画刷，卡片、描边与次要文字不再与白色背景融合。"),
                I18n.T("列表卡片整行现在可以直接单击进详情页，小箭头按钮仍保留；修饰键、多选态、三枚行内按钮与状态胶囊都不会误触发，双击只进一次详情，卡片悬停改手型。"),
                I18n.T("输入框只收窄内边距：主界面、编辑器与弹窗输入框的内容区可用高度由 18 提至 28/26 DIP，七语混合串、中文输入与两百字以上粘贴都不再被垂直裁掉；高度、圆角与边框不变。"),
            });
            AddLog(host, "v1.25.7", new string[]
            {
                I18n.T("安装器第一页的安装目录改为镜像第二页真正使用的目录，预置或浏览改目录、返回概览时都不再显示过期路径；标题也改成中性的「安装状态」。"),
                I18n.T("标题栏关闭按钮的悬停圆角背景与 ✕ 图标重新按同一矩形居中；第二页语言标签不再压到下拉框，长路径与长文案用省略号收尾。"),
                I18n.T("侧栏来源、分类胶囊与分组筛选切换列表时补上进场动画，和从设置页切回列表的整页过渡走同一套开关；七语下重排了安装器第二页的标签列。"),
            });
            AddLog(host, "v1.25.6", new string[]
            {
                I18n.T("托盘菜单加宽，并在「检查更新」行右侧显示实时状态：检查中、已是最新、新版、下载进度、检查失败都就地可见。"),
                I18n.T("更新状态收敛为单一数据源，状态栏、标题栏胶囊、设置页大卡与关于页小卡同源；点「检查更新」后菜单保持到结论。"),
                I18n.T("启动时自动检查仍只查一次且不打扰，结论写一次轻量状态栏回执；自动升级链路完成 12 项复核并留下真实运行证据。"),
            });
            AddLog(host, "v1.25.5", new string[]
            {
                I18n.T("已安装与本安装包相同版本时，第一项改为「重新安装」并同步按钮与提示文案；已装更高版本时该项置灰禁用，不再误写「重新安装」。"),
                I18n.T("发现新版本后软件自行下载、校验、替换并重启；可随时暂不更新，设置页能关掉自动升级。"),
                I18n.T("新增安装/升级/修复/卸载隔离回归与向导多页几何自检；黑、白、灰盒三层自检全部重跑。"),
            });
            AddLog(host, "v1.25.4", new string[]
            {
                I18n.T("托盘新增「打开数据目录 / 打开系统设置 / 使用说明」三个入口，右键即可直达排障位置与内置手册。"),
                I18n.T("托盘菜单加宽，并在「检查更新」行右侧显示实时状态：检查中、已是最新、新版、下载进度、检查失败都就地可见。"),
                I18n.T("更新状态收敛为单一数据源，状态栏、标题栏胶囊、设置页大卡与关于页小卡同源；点「检查更新」后菜单保持到结论。"),
                I18n.T("启动时自动检查仍只查一次且不打扰，结论写一次轻量状态栏回执；自动升级链路完成 12 项复核并留下真实运行证据。"),
            });
            AddLog(host, "v1.25.3", new string[]
            {
                I18n.T("修复安装器进入完成页时按钮文字停在「取消」：自绘控件文字变更补上重绘，不必把鼠标移上去就会显示「完成」与「立即运行」。"),
                I18n.T("侧栏「设置 / 关于 / 操作日志」三个按钮改为左对齐，图标起点与上方六个来源导航项统一。"),
                I18n.T("托盘菜单文字统一左对齐并收紧缩进，状态勾选移到右侧，整行高亮不再短一截。"),
                I18n.T("托盘新增「检查更新 / 关于 / 创建桌面快捷方式」三个入口，与设置页、关于页的按钮走同一条链路。"),
            });
            AddLog(host, "v1.25.2", new string[]
            {
                I18n.T("设置页新增「创建桌面快捷方式」：便携版可补桌面图标，安装时取消勾选也能事后补建，与安装器生成的快捷方式同名同属性。"),
                I18n.T("只新增不覆盖：桌面上已有同名文件时明确提示，绝不覆盖或删除任何已有文件；桌面目录不可写时如实报错。"),
                I18n.T("页面探针新增 deskshortcut 专项，在隔离目录真实创建并读回快捷方式属性，不污染真实桌面。"),
            });
            AddLog(host, "v1.25.1", new string[]
            {
                I18n.T("移除安装器第二页「安装完成后启动软件」选项：与完成页「立即运行 / 完成」重复决策，默认勾选还会在进入完成页瞬间自动启动，架空用户选择。"),
                I18n.T("安装完成后是否启动统一由完成页「立即运行」决定；静默安装没有完成页，仍由显式 --launch / --no-launch 控制。"),
                I18n.T("全量复核安装器六项自定义选项与九个静默参数，确认均真实生效；选项页说明文字上移收紧布局。"),
                I18n.T("修复安装器自绘文字里 & 被吞掉：英文「Location & options」与德语「Ort & Optionen」曾显示成带下划线的 Location_options / Ort_Optionen，现统一补 TextFormatFlags.NoPrefix 按字面绘制。"),
            });
            AddLog(host, "v1.25.0", new string[]
            {
                I18n.T("四种系统来源页新增「打开系统设置」入口：一键进入 Windows 自带的启动应用页、启动文件夹、任务计划程序与服务管理器。"),
                I18n.T("入口按系统版本分支：Win7 走 msconfig，Win8+ 走任务管理器启动页，Win10 1607+ 走设置里的启动应用页；不强制提权，改动交由系统 UAC 处理。"),
                I18n.T("批量操作扩展：可批量设置分组 / 标签 / 上锁解锁、复制选中项命令、导出选中项清单，只写本地元数据与备份，不删除启动项。"),
                I18n.T("批量启停执行前先给出影响摘要并确认，逐项结果写进日志；列表新增 Ctrl+A 全选当前筛选结果。"),
                I18n.T("GitHub Issues 改用结构化表单：问题、功能、安装、服务与权限、使用问题五类模板，配套标签与文档入口。"),
            });
            AddLog(host, "v1.24.0", new string[]
            {
                I18n.T("新增服务保护总开关：默认开启，关闭时需通过风险警告与当前界面语言的逐字输入验证，七语各自独立短语且禁止粘贴。"),
                I18n.T("服务保护关闭后可完整操作任意系统服务（含设为禁用与批量），提权代理随请求接收开关状态；动作与名称白名单等能力边界保留。"),
                I18n.T("安装器自绘文字统一改用 GDI 几何居中，修掉下拉、开关、模式卡片与标题栏里文字偏上 1~4px 及标题栏两行不同基线的问题。"),
                I18n.T("修复「安装完成后启动软件」选项无效：改为进入完成页时按勾选自动启动；静默安装新增显式 --launch / --no-launch 生效。"),
                I18n.T("已安装与本安装包相同版本时，第一项改为「重新安装」并同步按钮与提示文案；已装更高版本时该项置灰禁用，不再误写「重新安装」。"),
            });
            AddLog(host, "v1.23.0", new string[]
            {
                I18n.T("德语真译全量补齐：主词条表 862 条逐条给出德语译文，注入后覆盖率 100%，删掉英文回退；德语界面不再出现英文按钮与标签。"),
                I18n.T("七语内置使用说明各自提供完整真译（日 / 韩 / 俄 / 德），繁体中文仍由字表转换；不再让五种语言共用一份英文说明书。"),
                I18n.T("安装器三个下拉换成完全自绘的深色圆角控件：收起态自绘三角箭头、展开态自绘列表，去掉系统白底箭头与方角边框。"),
                I18n.T("清理日语 / 韩语 / 俄语词条里的简体中文残留，并修掉德语真译里混入的「繁體中文」；七语残留审计归零。"),
                I18n.T("修复跨行词条的残留清理漏网：改用按参数位置的精确替换，德语覆盖与残留审计重新全量复核。")
            });
            AddLog(host, "v1.22.0", new string[]
            {
                I18n.T("安装器支持七语界面与安装语言选择：按 Windows 显示语言自动选界面语言，选项页可随时切换，切换后重建窗体并完整保留已选选项。"),
                I18n.T("安装器新增自定义选项：软件默认语言、主题偏好、安装器语言、安装完成后启动软件，连同原有快捷方式与开机自启开关共七项；静默安装支持 --ui-lang / --lang / --theme / --launch。"),
                I18n.T("全新安装按系统语言与系统主题自动初始化：首次启动不再写死简体中文加深色，设置页可开关「跟随系统语言」；系统主题切换时通过 WM_SETTINGCHANGE 实时跟随。"),
                I18n.T("安装器写「首次启动偏好」标记、由主程序在设置加载时应用一次，避开旧数据迁移覆盖；并修正 AppPaths.Init 里 RotateLog 早于 SettingsFile 赋值的顺序问题。"),
                I18n.T("托盘收起补上抗干扰严格验证：注入点坐标与关闭时序绑定、无钩子 A/B 对照、三轮重复与外部鼠标输入检测；更新检查的「服务器返回 403」等固定短语也在显示层本地化。"),
                I18n.T("安装器词条覆盖审计补齐 104 条七语译文，七语 40 页页面探针全绿；软件英文界面中文残留由 19 处降到 12 处，剩余均为真实启动项名称与产品名。")
            });
            AddLog(host, "v1.21.0", new string[]
            {
                I18n.T("托盘菜单点空白处或按 Esc 会立刻收起：菜单期间挂全局低级鼠标与键盘钩子，同步关掉弹窗并清掉监听状态。"),
                I18n.T("修复真机没有过渡动画：截图自检只关掉本次进程动画、不再写进设置；旧配置里被写成关闭的一次性矫正回来。"),
                I18n.T("界面翻译全量复查：补齐七语词条，更新日志与内置使用说明按语言加载（英文版 / 繁体自动转换），日志正文固定短语在显示层本地化。"),
                I18n.T("安装器步骤条重排：标签移到圆点下方、连接线不再穿进文字；切页时步骤线生长、新页面轻微滑入，形成过渡动画。"),
                I18n.T("日志改为按启动轮转与 512 KB 双触发归档，设置页可选保留 1 / 3 / 5 / 10 / 20 份；重启后当前日志是新的，历史仍可翻。"),
                I18n.T("新增繁體中文与 Deutsch 两种语言；设置页移除「返回列表」按钮，细节与各页统一。")
            });
            AddLog(host, "v1.20.0", new string[]
            {
                I18n.T("安装器重写为向导式：已安装时自动读取原目录与版本，直接升级或修复，不用再手填路径。"),
                I18n.T("窗口最小尺寸改为三层防线，拖拽、系统调整与程序化缩到极小都会被拉回，不再出现「缩到没有」。"),
                I18n.T("托盘右键菜单改为按光标绝对坐标定位，鼠标在哪儿菜单就在哪儿，并按工作区自动收边。"),
                I18n.T("赞赏二维码放大到 320 像素并加白底静区，手机摄像头可以稳定扫码读取。"),
                I18n.T("新增安装/升级/修复/卸载隔离回归与向导多页几何自检；黑、白、灰盒三层自检全部重跑。")
            });
            AddLog(host, "v1.19.0", new string[]
            {
                I18n.T("设置页「启动项快照」不再混入版本更新日志；关于页更新日志补回漏掉的 v1.17.0 与 v1.18.0。"),
                I18n.T("列表改为按像素滚动，滚到底不再留出一大块空白：不同分辨率与缩放比例下最后一项都贴住底边。"),
                I18n.T("窗口启动居中改为按显示器工作区的物理坐标定位，多显示器与高 DPI 缩放时也落在正中。"),
                I18n.T("关于页三个子页、侧栏导航与列表刷新补上统一的过渡动画；赞赏二维码放大到更好扫的尺寸。"),
                I18n.T("作者卡明确区分项目所有者与共同编写者；使用说明补上 GitHub 开源与发版说明，并重跑全套代码与界面自检。")
            });
            AddLog(host, "v1.18.0", new string[]
            {
                I18n.T("窗口默认在屏幕正中打开；此前窗口句柄被提前创建，系统居中定位被跳过，才会固定在左上角。"),
                I18n.T("托盘首次启动就会显示，不用再重启一次软件：图标提升会在外壳生成缓存键之前持续重试。"),
                I18n.T("使用说明已内置到软件里：关于页的「常见问题」改名「使用说明」，并融合了原来的常见问题与全文说明。"),
                I18n.T("程序清单改为 highestAvailable，管理员账户下启动即拿到完整权限，不用再手动「以管理员身份运行」。"),
                I18n.T("「软件托管」改名为「起点托管」；关于页三枚子页签改为等间隔，并加入了赞赏二维码。")
            });
            AddLog(host, "v1.17.0", new string[]
            {
                I18n.T("安装版与便携版数据统一放在软件目录的 QiDianData，旧配置一次性迁入且旧目录保留。"),
                I18n.T("发现新版本后软件自行下载、校验、替换并重启；可随时暂不更新，设置页能关掉自动升级。"),
                I18n.T("分类改为每个来源页独立一套，服务页用启动类型与运行状态等专属维度，总览页只做总览。"),
                I18n.T("托盘图标由程序自动提升显示，不用再去系统设置里手动打开托盘开关。"),
                I18n.T("使用说明全量重构，按当前功能重新组织，清掉过时内容与堆叠的更新日志。")
            });
            AddLog(host, "v1.16.3", new string[]
            {
                I18n.T("窗口最小尺寸锁在默认打开的 1300×860，不能再一直往小拖；小屏自动按工作区收缩。"),
                I18n.T("最小化改回系统标准行为：任务栏图标保留，托盘图标始终常驻；只有点关闭按钮才隐藏任务栏图标。"),
                I18n.T("托盘图标支持强制重新注册，并监听 Explorer 重启的 TaskbarCreated 广播，启动后 1.2 秒与 5 秒各补一次。"),
                I18n.T("托盘图标没真正就绪时绝不隐藏窗口，避免任务栏与托盘同时消失；旧配置的「最小化时隐藏到托盘」一次性纠正。"),
                I18n.T("便携版启动弹一次托盘就位提示，引导展开任务栏隐藏图标区；窗口与托盘行为均有真实点击验证。")
            });
            AddLog(host, "v1.16.2", new string[]
            {
                I18n.T("「没有匹配的启动项」不再贴在页面顶部：修好列表区 Grid 行归属后，空态落在列表可视区中部。"),
                I18n.T("六张统计卡都有按下反馈；前五张点一下直接按对应来源筛选，切页面沿用同一套过渡动画。"),
                I18n.T("「系统已运行」切换时分秒 / 天数时，数字先淡出再淡入上浮，不再一瞬间就换。"),
                I18n.T("添加启动项与详情页的内容区改为占满宽度，右边不再留一大块空白。"),
                I18n.T("便携版与安装版共用同一套托盘，图标注册加了兜底与延迟补注册；自检把 schtasks 被拦截的原因写得更清楚。")
            });
            AddLog(host, "v1.16.1", new string[]
            {
                I18n.T("提示条文字与关闭按钮改为垂直居中；侧栏权限卡补上状态短说明，按钮明确写成「启用提权代理」。"),
                I18n.T("六个页面与关于页三个页签统一过渡动画：旧内容淡出、新内容淡入上浮，快速切换也不会把页面藏掉。"),
                I18n.T("「系统已运行」改成小时 + 分钟 + 秒，点一下统计卡可切换成天数显示，每秒更新一次。"),
                I18n.T("「没有匹配的启动项」改为整区居中；返回按钮位置、胶囊高度与全部按钮的间距字号统一到三档规格。"),
                I18n.T("纯函数自检 66 项、功能自检 128 项通过；本版只动界面，不改启动项与服务的安全边界。")
            });
            AddLog(host, "v1.16.0", new string[]
            {
                I18n.T("新增重复 / 失效条目检测：按规范化目标分组标出指向同一程序的启动项，服务与 HKCU / HKLM 双份豁免；筛选条多一枚「有重复」胶囊与行内徽章。"),
                I18n.T("托管项延迟启动新增 CPU / 内存阈值触发：每秒采样一次，超时一定放行，编辑器与详情页可配，默认值写在设置里。"),
                I18n.T("设置页新增「启动项快照」：一键保存四类来源的全量清单，需要时还原；还原前自动再存一份，二次确认列明删除 / 恢复项，服务不参与。"),
                I18n.T("还原只覆盖同名任务计划、不删启点自身守护项，提权仍走既有代理，不新增 UAC 路径，也不覆盖运行期数据文件。"),
                I18n.T("细节打磨与 Win7 SP1 兼容收尾：大列表虚拟化与全量视图实测；30 条五语词条、纯函数自检 61 项、功能自检 123 项。")
            });
            AddLog(host, "v1.15.0", new string[]
            {
                I18n.T("服务详情页新增「服务信息」卡：运行状态、进程 ID、间接显示名与描述、宿主 DLL、依赖服务、登录账户、触发启动、失败恢复与反向依赖一次看全，只读不落盘。"),
                I18n.T("启动类型细分为自动 / 自动（延迟启动）/ 手动 / 手动（触发启动）/ 已禁用；自动服务可开关延迟启动，减轻开机争抢资源。"),
                I18n.T("设置页新增「显示全部服务」：默认只列自动启动的服务，打开后可连手动与禁用服务一起查看。"),
                I18n.T("服务详情页新增启动 / 停止 / 重启当前实例，停止与重启前二次确认并提示受影响的反向依赖；只影响当前运行，不改启动类型、不删服务。"),
                I18n.T("新增服务安全体检：未加引号的服务路径与可被普通用户写入的宿主 DLL 会给出风险提示；47 条五语文案与深浅主题同步。")
            });
            AddLog(host, "v1.14.0", new string[]
            {
                I18n.T("启动耗时改为实测：优先读系统诊断日志里的真实开机秒数，读不到才退回「系统已运行」；提权代理只回传数值，缓存由主程序落盘。"),
                I18n.T("启动影响估算更贴近实际：程序体积之外还看数字签名与下载/临时目录，托管项改为取最近几次实测启动耗时的平均值。"),
                I18n.T("新增第五类来源「服务」：开机自动启动的 Windows 服务与注册表、启动文件夹、任务计划、软件托管并列显示，统计卡扩成六张。"),
                I18n.T("系统服务只能逐项调整启动类型（自动 ↔ 手动），关键服务已锁定且停用需二次确认；启点不删除服务、不批量启停服务。"),
                I18n.T("第五种分类色与五语文案同步，深浅主题切换也能正确重绑；自 v1.14.0 起由 DeepSeek 与 WorkBuddy 共同维护。")
            });
            AddLog(host, "v1.13.1", new string[]
            {
                I18n.T("关于页与 README 的署名改成具体模型名：DeepSeek（Little Code Sauce）"),
                I18n.T("README 顶部新增构建状态徽章，CI 红绿一眼可见")
            });
            AddLog(host, "v1.13.0", new string[]
            {
                I18n.T("启动项能分组了：编辑器和详情页都能填分组，列表上方按组筛选，选中一个具体组还能整组启用或禁用"),
                I18n.T("列表新增「启动影响」排序：托管项按实测启动耗时，其它三类按程序体积估算，影响大的排前面"),
                I18n.T("列表支持 Ctrl / Shift 多选，选中后可以批量启用或禁用；上了保护的条目会跳过"),
                I18n.T("细节统一：按钮圆角一律 8 px，界面动画统一走 CubicEase，编译零警告"),
                I18n.T("仓库接上 GitHub Actions：每次推送自动编译并跑纯函数自检，出问题红灯提醒")
            });
            AddLog(host, "v1.12.1", new string[]
            {
                I18n.T("筛选胶囊固定成 30 px 高：进「软件托管」页时不会再被拉高一截，五处筛选条现在一样高"),
                I18n.T("日志页改成旧在上、新在下，打开就停在最新一行；关掉设置里的自动滚动才保持原位"),
                I18n.T("列表底部留白收紧，滚到最后一行不再拖着一段空白"),
                I18n.T("去掉统计卡上的启动耗时折线（数据与文件一并移除），改在 README 用 GitHub 徽章和仓库卡片展示项目状态"),
                I18n.T("README 的更新说明只保留最新两版，更早的变化统一留在 CHANGELOG")
            });
            AddLog(host, "v1.12.0", new string[]
            {
                I18n.T("「软件托管」补了自己的分类色（紫色），统计卡数字和行内徽章不再借用警示橙"),
                I18n.T("日志页的筛选胶囊与主列表统一了圆角、字号和间距"),
                I18n.T("全量复核：编译零警告，五语界面无对齐偏差、无竖向裁剪")
            });
            AddLog(host, "v1.11.2", new string[]
            {
                I18n.T("托盘菜单不再挂全局鼠标与键盘钩子：以前它会把每个鼠标事件同步送进本进程，退出或扫描时整台机器的指针会顿一下；现在只按 60 ms 读一次按键状态"),
                I18n.T("退出流程加了计时：实测收尾 1 ms，托盘菜单在任何一条收起路径上都会立刻停掉轮询")
            });
            AddLog(host, "v1.11.1", new string[]
            {
                I18n.T("标题栏右上角常驻更新状态：已是最新、发现新版本、检查失败一眼可见，点一下就能查或去下载"),
                I18n.T("最大化尺寸改由工作区驱动，底边与状态栏不再被任务栏盖住")
            });
            AddLog(host, "v1.11.0", new string[]
            {
                I18n.T("检查更新搬进设置页：能看到状态、手动检查、选 6 / 12 / 24 小时自动检查"),
                I18n.T("检查结果分四种状态：正在检查、已是最新、发现新版、检查失败并说明原因"),
                I18n.T("最大化时底边不再越过工作区，状态栏不会被任务栏切掉一条"),
                I18n.T("下拉框和提示气泡换成应用自己的深色样式，不再用系统默认的浅色控件"),
                I18n.T("关掉自动检查后不再发起任何网络请求；想查时点「立即检查」")
            });
            AddLog(host, "v1.10.0", new string[]
            {
                I18n.T("启动项属性补齐：任务计划新增「仅在空闲时启动」「错过计划后补跑」与多实例策略，托管项新增「仅在联网时启动」"),
                I18n.T("提权改成真的不再打扰：登录任务本身就是最高权限，普通权限也能触发它拉起代理，第二次以后不弹 UAC"),
                I18n.T("关于页新增「检查更新」：一天最多静默查一次 GitHub 最新版本，也可以随时手动查"),
                I18n.T("日志页的超长命令行默认只占两行，双击就地展开，单击仍然复制整条"),
                I18n.T("注册表与启动文件夹条目会说明它们做不到的四件事，并给出一键转成任务计划的入口")
            });
            AddLog(host, "v1.9.2", new string[]
            {
                I18n.T("侧栏权限卡改成两行：标题可换行、启用按钮独占一行，俄语长标题不再被省略号吃掉"),
                I18n.T("设置页「启动与提权」里也放了同一张权限卡，卡片够宽，整句提示一行就放得下"),
                I18n.T("列表行的风险提示从名称后的小徽章改成名称下方的整行彩色文字，长句换行显示而不是被截断")
            });
            AddLog(host, "v1.9.1", new string[]
            {
                I18n.T("启动遮罩从 1.6 秒压到 0.4 秒：任务计划改成一次导出后统一解析，权限探测挪到后台线程，UI 线程不再被 schtasks 卡住"),
                I18n.T("任务计划扫描从「每项起一个 schtasks 进程」改为一次 /query /xml 全量解析，13 项任务的这一阶段由 900 ms 降到 136 ms"),
                I18n.T("启点已经开着时再双击一次，只把窗口恢复到前台，不再重复拉起第二个实例"),
                I18n.T("侧栏加宽并把设置、关于、操作日志改成各占一整行，日语与俄语的长按钮名不再被省略号截断"),
                I18n.T("主列表改用虚拟化：32 项一次成形也只布局看得见的几行，启动不再卡那 491 ms，滚动时行按需生成")
            });
            AddLog(host, "v1.9.0", new string[]
            {
                I18n.T("托盘菜单改为固定行高并真正垂直居中，分隔线跟着条目内边距对齐，文字不再看着偏"),
                I18n.T("设置新增「系统通知」总开关，关掉后托盘气泡一条都不弹"),
                I18n.T("启动遮罩至少停留 1.1 秒，扫描再快也看得见动画，不再一闪而过"),
                I18n.T("首帧先提交再跑初始化，logo 与标题同一帧出现，不再「字先出来、图标后到」")
            });
            AddLog(host, "v1.8.1", new string[]
            {
                I18n.T("启动首帧就是圆角：圆角偏好改在窗口显示之前交给 DWM，不再先方后圆那一下跳变"),
                I18n.T("显示后的第一次激活再补一次，避免出窗或切换 DPI 时 DWM 把圆角偏好丢掉"),
                I18n.T("圆角门限放宽到 Windows 10，旧系统上这个属性无效，没有副作用"),
                I18n.T("窗口构造阶段就把窗口句柄建出来，首帧少一次重建")
            });
            AddLog(host, "v1.8.0", new string[]
            {
                I18n.T("图标按 alpha 重新提取：抠掉残留底色、裁掉四周空白并补齐正方形，自带底图的图标不再叠一层灰底板"),
                I18n.T("脚本启动项按宿主处理：批处理走 cmd、VBScript 与 JScript 走 wscript、PowerShell 走 -File，列表与详情页显示的是脚本本身而不是宿主"),
                I18n.T("立即运行与以管理员身份运行都会按脚本类型挑宿主，.ps1 不会再被记事本打开"),
                I18n.T("详情页新增「启动方式」一行，说明这一项其实是由解释器拉起的")
            });
            AddLog(host, "v1.7.0", new string[]
            {
                I18n.T("任务计划可配六种触发方式（登录、开机、每天、每周、空闲、解锁），延迟、时刻、星期、联网与电池条件、失败重试、运行时限都能改"),
                I18n.T("启动文件夹项可以改图标和窗口状态，新建时就写进快捷方式"),
                I18n.T("起点托管支持完全隐藏窗口与启动失败重试"),
                I18n.T("统计卡不再承担筛选，来源只看左侧、状态只看胶囊；分阶段扫描不再重建整张列表")
            });
            AddLog(host, "v1.6.0", new string[]
            {
                I18n.T("侧栏权限卡不再装成按钮：拿掉假箭头和整块点击，没就绪时右下角只露出一个真正的「启用」按钮"),
                I18n.T("右键菜单整块移除：行内「⋯」直接进详情页；管理员运行、复制命令与路径、文件哈希、导出备份、文件属性集中到详情页的「更多操作」卡"),
                I18n.T("设置页重新分类为外观、界面语言、窗口与托盘、交互、启动与提权、数据与日志，行距统一；补上动画与自动提权代理开关，右上角加「返回列表」"),
                I18n.T("打开设置、关于、日志或详情页时侧栏的筛选项不再继续高亮，回到列表会按当前筛选恢复"),
                I18n.T("标题栏图标跟着状态走：深色显示太阳、浅色显示月亮，最大化后换成还原图标，关闭按钮悬停变红"),
                I18n.T("第五张卡改叫「系统已运行」并说明统计口径：那是系统自本次开机的时长，不是启点自己的运行时长")
            });
            AddLog(host, "v1.5.0", new string[]
            {
                I18n.T("最大化与还原改用系统自带的窗口动画，双击标题栏也回来了；不再手绘帧，长按拖动标题栏也不掉帧"),
                I18n.T("提权改成自动：登记过登录任务就由它把代理静默拉起，只有第一次运行才弹一次 UAC，之后不再问"),
                I18n.T("代理一起来就把登录任务补好：路径换了、参数还是旧的都自动重写，开机即是就绪状态"),
                I18n.T("启动项可以加备注、标签与保护锁：标签显示在列表副行，上锁后不能误启用、禁用或删除"),
                I18n.T("注册表与启动文件夹项可以一键转为软件托管，之后就能设延迟、管理员运行与最小化")
            });
            AddLog(host, "v1.4.2", new string[]
            {
                I18n.T("登录任务改为拉起提权代理（常驻 --broker），旧版遗留的 --minimized 任务不再把界面拉成管理员窗口"),
                I18n.T("第一次点「启用提权代理」成功后自动登记登录任务，下次开机就是就绪状态；参数过旧的任务会被重写"),
                I18n.T("启动时先核对登录任务的参数，不是代理就只写日志不执行，避免后台再冒出一个提权窗口"),
                I18n.T("计划任务的重建条件放宽到「路径或参数不一致」，不再只看路径")
            });
            AddLog(host, "v1.4.1", new string[]
            {
                I18n.T("首屏不再等全部扫描：注册表、启动文件夹与托管先出结果，计划任务与数字签名随后并入，列表不重建也不跳滚动位置"),
                I18n.T("提权入口只留侧栏一张卡片：设置页与托盘菜单里的「管理员常驻」开关撤掉，碰到系统级条目直接请求一次 UAC，之后由提权代理代做"),
                I18n.T("最大化与还原改成逐帧动画，双击标题栏走同一条路径；修掉动画改写普通态尺寸、导致还原回不到原窗口的问题"),
                I18n.T("安装版在安装时顺手登记登录计划任务，提权代理登录即在线；卸载时一并删除，不再留下指向空路径的任务")
            });
            AddLog(host, "v1.4.0", new string[]
            {
                I18n.T("提权代理：需要管理员权限时只请求一次 UAC，之后由常驻的提权进程代做，界面不再重启"),
                I18n.T("管理员常驻改为拉起提权代理，登录后即刻在线，不再靠第二个实例抢窗口"),
                I18n.T("禁用启动项改用系统软禁用标记：值留在原地，任务管理器看到的开关状态一致，随时能一键开回"),
                I18n.T("顶部新增第五张卡「上次开机」：读系统诊断日志算出的开机耗时，没有记录就显示本次已运行时长"),
                I18n.T("关于页与 README 署名改为：设计与实现由 DeepSeek 完成，JujuMLQwQ 负责测试与验收")
            });
            AddLog(host, "v1.3.7", new string[]
            {
                I18n.T("托盘菜单与右键菜单去掉为投影预留的 10px 边距：弹层与卡片同尺寸，右缘和下缘不再多出一条浅色带（深色主题下像白色凸起）"),
                I18n.T("圆角 10px 与 1px 描边保留，菜单整体窄了 10px，文字位置不变；托盘菜单与列表行右键菜单共用同一套样式，一处改好两处都干净")
            });
            AddLog(host, "v1.3.6", new string[]
            {
                I18n.T("添加启动项改成真正的两步回退：在字段页点返回只回到「选择启动方式」，再点一次才回列表，按钮文字随之变成「上一步」"),
                I18n.T("管理员常驻不再锁住「开机自动启动启点」与「开机后隐藏到托盘」：两项始终可点，同时开启时登录只保留一个进程"),
                I18n.T("设置页管理员常驻的提示改写：说清两项仍可单独开关，不再写「上面两项不再生效」")
            });
            AddLog(host, "v1.3.5", new string[]
            {
                I18n.T("修托盘菜单刚弹出就消失：不再抢前台激活，改由全局鼠标与键盘钩子收起——点空白处或按 Esc 才关"),
                I18n.T("托盘菜单勾选列改成固定宽度，所有文字左对齐；「打开启点」保持强调色，其余为次要色"),
                I18n.T("管理员常驻改为提权跑腿：提权实例只负责建计划任务，建完即退，主窗口留在原实例，开关按真实任务状态回填"),
                I18n.T("计划任务固定带 --minimized，登录后静默进托盘；不再受「开机后隐藏到托盘」开关影响")
            });
            AddLog(host, "v1.3.4", new string[]
            {
                I18n.T("托盘菜单重做：跟随主题配色、圆角、勾选与悬停高亮，不再是系统默认的浅色菜单"),
                I18n.T("软件托管支持「按命令行启动（cmd /c）」：整条命令交给 cmd，批处理、管道与环境变量都能用"),
                I18n.T("托盘设置理顺：「关闭窗口收到托盘」与「最小化收到托盘」拆成两条，管理员常驻接管时相关项自动变灰"),
                I18n.T("添加启动项改为两步：先选注册表 / 启动文件夹 / 任务计划 / 软件托管，再按类型只显示需要的字段")
            });
            AddLog(host, "v1.3.3", new string[]
            {
                I18n.T("删除没有意义的设置项：「启动时自动扫描」与「界面动画」改为始终开启，设置页不再出现"),
                I18n.T("设置项按依赖联动：跟随系统时手动主题变灰，未开自启时「开机后隐藏到托盘」变灰"),
                I18n.T("窗口最小尺寸放大到 1240×820，默认打开 1300×860，列表与详情页都更宽松"),
                I18n.T("列表里的长名称与长命令不再被截断：名称按内容伸展、命令占满整行，悬停可看全文")
            });
            AddLog(host, "v1.3.2", new string[]
            {
                I18n.T("日志页改为终端样式：等宽字体、CMD / ACT / ERR / INF 行内标签与终端标题条，不再用卡片行"),
                I18n.T("统一控件圆角：输入框、按钮、菜单与胶囊对齐 Win11 的 8px 圆角，输入框高度与搜索框一致"),
                I18n.T("新建或修改启动项时写入一条操作日志，记录启动方式与完整命令行"),
                I18n.T("日志页新增「跟随最新」开关，关闭后可停在历史记录慢慢看")
            });
            AddLog(host, "v1.3.1", new string[]
            {
                I18n.T("全界面统一矢量图标：侧栏、标题栏与行内操作尺寸一致，不再混用字符与图片"),
                I18n.T("日志页升级为日志中心：命令 / 操作 / 错误分类、关键字搜索、命令一点即复制"),
                I18n.T("任务计划改为记录实际执行的命令与退出码，失败原因一并留在日志里"),
                I18n.T("修复深浅色切换后部分控件不跟随的问题：开关、日志行、编辑页字段与详情卡"),
                I18n.T("修复「跟随系统深浅色」读取系统设置失败、始终回落到深色的问题")
            });
            AddLog(host, "v1.3.0", new string[]
            {
                "启动加载动画、窗口最大化与还原过渡，页面切换更顺滑",
                "新建与编辑改为内嵌页面，字段随启动方式变化",
                "新增操作日志页面，启用 / 禁用 / 删除 / 编辑全程留痕",
                "设置项精简：托管自启改为自动、托盘两项合并、新增跟随系统主题",
                "窗口圆角跟随系统（Win11 圆角、Win10 直角），锁定最小尺寸",
                "状态栏显示完整系统版本，如 Windows 11 专业版 24H2 · Build 10.0.26300.10248"
            });
            AddLog(host, "v1.2.4", new string[]
            {
                I18n.T("非管理员时设置页与列表操作给出明确权限提示，可一键提权"),
                I18n.T("右键菜单新增管理员运行、复制路径、文件哈希、导出备份与文件属性，可在设置关闭"),
                I18n.T("托盘图标在前台时也常驻，改用内嵌图标，不再受文件图标缺失影响"),
                I18n.T("设置页新增「开机后隐藏到托盘」，移除无效配置项")
            });
            AddLog(host, "v1.2.3", new string[]
            {
                "全新应用图标与界面 Logo：闭环中穿出的启动箭头",
                "深浅色切换改为画面交叉溶解，浅色主题降低对比、不再晃眼",
                "关于页新增作者头像与信息卡"
            });
            AddLog(host, "v1.2.2", new string[]
            {
                "管理员常驻：创建登录计划任务，登录时静默提权启动",
                "修复点「以管理员身份重启」后仍然是普通权限的问题",
                "关于页拆成项目信息 / 常见问题 / 更新日志三个页签",
                "新增作者信息、签名与 MIT 开源协议",
                "页面切换加入淡入上浮动画，侧栏底部重新排布"
            });
            AddLog(host, "v1.2.1", new string[] { "安装器界面重排，内容统一 32px 边距", "卸载页不再裁切内容，卸载入口可从控制面板直接进入" });
            AddLog(host, "v1.2.0", new string[] { "设置与关于改为内嵌页面", "修复行内「更多」菜单定位与列表底部留白" });
            AddLog(host, "v1.1.0", new string[] { "过渡动画、五国语言、后台常驻", "修复打开设置导致程序退出" });
            AddLog(host, "v1.0.2", new string[] { "修正命令行解析与任务计划去重，风险判定更准确" });
            AddLog(host, "v1.0.1", new string[] { "四类启动位置统一管理的首个版本" });
        }

        void AddLog(Panel host, string ver, string[] lines)
        {
            var card = new Border();
            card.Background = Theme.Card;
            card.CornerRadius = new CornerRadius(10);
            card.Padding = new Thickness(16, 14, 16, 12);
            card.Margin = new Thickness(0, 0, 0, 10);
            var sp = new StackPanel();
            var head = new StackPanel();
            head.Orientation = Orientation.Horizontal;
            var chip = new Border();
            chip.Background = Theme.Accent;
            chip.CornerRadius = new CornerRadius(5);
            chip.Padding = new Thickness(7, 2, 7, 3);
            var vt = new TextBlock();
            vt.Text = ver; vt.FontSize = 10.5; vt.Foreground = Brushes.White; vt.FontWeight = FontWeights.SemiBold;
            chip.Child = vt;
            head.Children.Add(chip);
            if (ver == "v" + App.Version)
            {
                var cur = new TextBlock();
                cur.Text = I18n.T("当前版本"); cur.FontSize = 10.5; cur.Foreground = Theme.Success;
                cur.Margin = new Thickness(8, 0, 0, 0); cur.VerticalAlignment = VerticalAlignment.Center;
                head.Children.Add(cur);
            }
            sp.Children.Add(head);
            foreach (string line in lines)
            {
                var t = new TextBlock();
                t.Text = "•   " + I18n.T(line);
                t.FontSize = 12; t.Foreground = Theme.TextSub; t.TextWrapping = TextWrapping.Wrap;
                t.Margin = new Thickness(0, 8, 0, 0); t.LineHeight = 19;
                sp.Children.Add(t);
            }
            card.Child = sp;
            host.Children.Add(card);
        }

        void AddLink(Panel host, string label, string text, string url)
        {
            var g = new Grid();
            g.Margin = new Thickness(0, 0, 0, 7);
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions[0].Width = new GridLength(92);
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
            var l = new TextBlock();
            l.Text = label; l.FontSize = 12; l.Foreground = Theme.TextMuted; l.VerticalAlignment = VerticalAlignment.Top;
            var v = new TextBlock();
            v.Text = text; v.FontSize = 12; v.Foreground = Theme.Accent2; v.TextWrapping = TextWrapping.Wrap;
            v.Cursor = Cursors.Hand; v.ToolTip = url;
            v.MouseLeftButtonUp += (s, e) => OpenUrl(url);
            Grid.SetColumn(v, 1);
            g.Children.Add(l);
            g.Children.Add(v);
            host.Children.Add(g);
        }

        UpdateChecker.Result _upd;
        DispatcherTimer _updTimer;
        bool _updBusy;
        int _updPhase;        // 0 空闲 / 1 下载中 / 2 已下载完成，等待用户确认重启
        int _updPct;
        string _updErr = "";
        bool _updCancelled;   // 本次启动里用户点过「暂不更新」，不再自动重试
        // v1.26.0：表现层阶段（0 稳态 / 1 准备中 / 2 检查中 / 3 下载中 / 4 待用户确认重启 / 5 失败可重试）。
        // 不改八态枚举、不改 _updPhase 的 0/1/2 语义；只影响按钮视图，托盘与状态文案逐字不变。
        int _updStage;
        UpdateSnapshot _updSnap;   // 仅缓存最近一次 RenderUpdate 的只读快照，不是状态源

        /// <summary>只读可观测性入口：供 PageProbe 读表现层阶段，不是状态源。</summary>
        public int UpdateStage { get { return _updStage; } }

        /// <summary>唯一阶段写入口：只置字段 + 重绘（RenderUpdate 是唯一发布点）。</summary>
        void SetUpdateStage(int stage)
        {
            _updStage = stage;
            RenderUpdate();
        }

        /// <summary>
        /// stage=1 的最短可见帧：点击处理函数里先同步渲染一帧「准备中…」，
        /// 180 ms 后再启动实际网络动作，保证是真实渲染过的一帧而不是假动画。
        /// </summary>
        void RunAfterPreparing(Action next)
        {
            var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(180) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                try { next(); }
                catch (Exception ex) { AppPaths.Log(ex, "更新过渡"); SetUpdateStage(0); }
            };
            t.Start();
        }

        /// <summary>唯一派生入口：把 Shell 私有字段折算成一份不可变快照，不写状态、不触网。</summary>
        internal UpdateSnapshot CaptureUpdate()
        {
            return CaptureUpdate(false);
        }

        internal UpdateSnapshot CaptureUpdate(bool silent)
        {
            return UpdateState.Derive(_updBusy, _updPhase, _updPct, _updErr, _upd,
                Settings.Current.LastUpdateCheck, Settings.Current.AutoUpdate, App.Version, silent, _updStage);
        }

        /// <summary>语义色 → 主题画刷；与 RenderUpdate / TrayHost 状态列共用一套映射。</summary>
        internal static SolidColorBrush ToneBrush(UpdateTone tone)
        {
            switch (tone)
            {
                case UpdateTone.Accent: return Theme.Accent;
                case UpdateTone.Success: return Theme.Success;
                case UpdateTone.RiskMed: return Theme.RiskMed;
                default: return Theme.TextMuted;
            }
        }

        /// <summary>自动检查的可选间隔（小时）：6 / 12 / 24 / 168(每周) / 720(每月) / 4320(每半年，按 30 天/月)。</summary>
        static readonly int[] UpdateIntervals = { 6, 12, 24, 168, 720, 4320 };

        /// <summary>
        /// v1.26.1：下拉与状态栏共用的友好名。前三档沿用「h + 小时」的既有口径逐字不变，
        /// 后三档用频率词，避免出现「自动检查间隔 4320 小时」这种反直觉文案。
        /// </summary>
        internal static string IntervalLabel(int h)
        {
            switch (h)
            {
                case 168: return I18n.T("每周");
                case 720: return I18n.T("每月");
                case 4320: return I18n.T("每半年");
                default: return h + " " + I18n.T("小时");
            }
        }

        void InitUpdateCard()
        {
            var aboutBtn = Find<Button>("BtnCheckUpdate");
            if (aboutBtn != null) aboutBtn.Click += (s, e) => { UpdatePrimary(); };
            var nowBtn = Find<Button>("BtnUpdateNow");
            if (nowBtn != null) nowBtn.Click += (s, e) => { UpdateSecondary(); };
            var getBtn = Find<Button>("BtnUpdateGet");
            if (getBtn != null) getBtn.Click += (s, e) => { UpdateAction(); };
            // 标题栏右上角那枚常驻状态胶囊：点它有新版就升级（或开发布页），否则当场查一次
            var badgeBtn = Find<Button>("BtnUpdateBadge");
            if (badgeBtn != null) badgeBtn.Click += (s, e) => { UpdatePrimary(); };

            var box = Find<ComboBox>("SetUpdateHours");
            if (box != null)
            {
                foreach (int h in UpdateIntervals)
                {
                    var it = new ComboBoxItem();
                    it.Content = IntervalLabel(h);
                    it.Tag = h;
                    box.Items.Add(it);
                }
                SelectUpdateHours(Settings.Current.UpdateHours);
                box.SelectionChanged += (s, e) =>
                {
                    var sel = box.SelectedItem as ComboBoxItem;
                    if (sel == null || !(sel.Tag is int)) return;
                    int h = (int)sel.Tag;
                    if (h == Settings.Current.UpdateHours) return;
                    Settings.Current.UpdateHours = h;
                    Settings.Current.Save();
                    ResetUpdateTimer();
                    RenderUpdate();
                };
            }
            RestoreUpdateResult();
            RenderUpdate();
            ResetUpdateTimer();
        }

        /// <summary>
        /// v1.25.4 R5/R9 回执：延时脚本 30 次 copy 全失败时，下个进程启动留一条日志与轻量状态栏回执，
        /// 不弹窗、不 Toast、不抢焦点、不删结果文件、不重试升级。
        /// </summary>
        void NoteApplyResult()
        {
            try
            {
                string r = AutoUpdater.ReadApplyResult();
                if (string.IsNullOrEmpty(r)) return;
                // v1.26.0 I-6：日志每次都落（诊断不丢），但状态栏提示与写盘只在结论变化时发生一次。
                AppPaths.Log("上次自动更新交付结论：" + r);
                string conclusion = r.IndexOf("FAILED", StringComparison.OrdinalIgnoreCase) >= 0 ? "FAILED" : "OK";
                if (Settings.Current.LastApplyResult == conclusion) return;
                Settings.Current.LastApplyResult = conclusion;
                Settings.Current.Save();
                if (conclusion == "FAILED")
                    // v1.25.9：回执 FAILED 的真实语义是延时脚本 30 次 copy 失败（句柄/权限/代码页），
                    // 不是「无法启动升级脚本」；不删结果文件、不重试升级。
                    SetStatus(I18n.T("自动更新失败") + " · " + I18n.T("更新文件替换失败，请重试"));
            }
            catch (Exception ex) { AppPaths.Log(ex, "上次自动更新交付结论"); }
        }

        /// <summary>把上次检查的结论塞回来：没过期的启动也能直接看到「已是最新 / 发现新版本」。</summary>
        void RestoreUpdateResult()
        {
            var st = Settings.Current;
            if (st.UpdOk)
            {
                if (string.IsNullOrEmpty(st.UpdLatest)) return;
                // v1.25.9：恢复结论必须连资产清单一起回填；只回填 Latest/Newer 会让「立即更新」
                // 在没联网检查的启动里必然走到 Pick==null，误报「新版本还没有可用的便携版资产」。
                var rel = UpdateChecker.SanitizeRelease(st.UpdTitle, st.UpdNotes);
                var restored = new UpdateChecker.Result {
                    Ok = true, Latest = st.UpdLatest,
                    Title = rel.Title, Notes = rel.Notes,
                    Page = UpdateChecker.ReleasesPage,
                    Assets = UpdateChecker.SanitizeAssets(st.UpdAssets)
                };
                // v1.26.0 L2：恢复态一律按自身版本重算 Newer，绝不信任磁盘上的 UpdNewer。
                restored.Newer = UpdateState.CanUpgrade(restored, App.Version);
                _upd = restored;
            }
            else if (!string.IsNullOrEmpty(st.UpdError))
            {
                _upd = new UpdateChecker.Result { Ok = false, Error = st.UpdError };
            }
        }

        /// <summary>
        /// v1.26.0 L4：检查结论的同源落盘关口。LastUpdateCheck 与 8 个 Upd* 字段一次写完，
        /// Title/Notes 与 Assets 都是外部输入，分别过 SanitizeRelease / SanitizeAssets。
        /// </summary>
        void SaveUpdateConclusion(UpdateChecker.Result res)
        {
            if (res == null) res = new UpdateChecker.Result { Error = "检查更新失败" };
            var rel = UpdateChecker.SanitizeRelease(res.Title, res.Notes);
            var st = Settings.Current;
            st.LastUpdateCheck = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            st.UpdOk = res.Ok;
            st.UpdLatest = res.Ok ? (res.Latest ?? "") : "";
            st.UpdNewer = UpdateState.CanUpgrade(res, App.Version);
            st.UpdError = res.Ok ? "" : (res.Error ?? "");
            st.UpdAssets = res.Ok ? UpdateChecker.SanitizeAssets(res.Assets)
                                  : new List<AutoUpdater.Asset>();
            st.UpdTitle = res.Ok ? rel.Title : "";
            st.UpdNotes = res.Ok ? rel.Notes : "";
            st.Save();
        }

        void SelectUpdateHours(int hours)
        {
            var box = Find<ComboBox>("SetUpdateHours");
            if (box == null) return;
            foreach (object o in box.Items)
            {
                var it = o as ComboBoxItem;
                if (it != null && it.Tag is int && (int)it.Tag == hours) { box.SelectedItem = it; return; }
            }
            if (box.Items.Count > 0) box.SelectedIndex = 0;
        }

        /// <summary>设置页三态下拉回显；重建选中项时抑制 SelectionChanged 回环。</summary>
        void SelectCloseAction(int act)
        {
            var box = Find<ComboBox>("SetCloseAction");
            if (box == null) return;
            _syncingCombo = true;
            try
            {
                foreach (object o in box.Items)
                {
                    var it = o as ComboBoxItem;
                    if (it != null && it.Tag is int && (int)it.Tag == act) { box.SelectedItem = it; return; }
                }
                if (box.Items.Count > 0) box.SelectedIndex = 0;
            }
            finally { _syncingCombo = false; }
        }

        void SelectLogKeep(int n)
        {
            var box = Find<ComboBox>("SetLogKeep");
            if (box == null) return;
            _syncingCombo = true;
            try
            {
                foreach (object o in box.Items)
                {
                    var it = o as ComboBoxItem;
                    if (it != null && it.Tag is int && (int)it.Tag == n) { box.SelectedItem = it; return; }
                }
                if (box.Items.Count > 0) box.SelectedIndex = 2;
            }
            finally { _syncingCombo = false; }
        }

        void UpdatePrimary()
        {
            // v1.26.2 A4：胶囊（BtnUpdateBadge）与关于页（BtnCheckUpdate）在待重启态等价于主 CTA。
            if (_updPhase == 2) { ApplyPendingUpdate(); return; }
            if (_updBusy || _updPhase != 0) return;
            // G2 闸门①：旧结论绝不进入任何动作，只按自身版本重算出的 newer 决策。
            bool upgradeable = UpdateState.CanUpgrade(_upd, App.Version);
            // 点击处理函数第一行同步进入 stage=1：按钮当场禁用变字，且恰好 Publish 一次。
            _updBusy = true;                 // stage=1 对应既有八态中的 Checking
            SetUpdateStage(1);
            SetStatus(I18n.T("准备中…") + " · " + I18n.T("正在向 GitHub 查询最新版本"));
            RunAfterPreparing(delegate ()
            {
                _updBusy = false;
                if (upgradeable) { UpdateAction(); return; }
                CheckUpdateAsync(false);
            });
        }

        /// <summary>更新卡的主按钮：自动升级开启时下载并替换自身，关掉时只打开发布页。</summary>
        void UpdateAction()
        {
            if (_updPhase == 1)
            {
                AutoUpdater.Cancel();
                _updPhase = 0;
                _updCancelled = true;
                SetUpdateStage(0);
                SetStatus(I18n.T("已暂不更新"));
                return;
            }
            // v1.26.2 A4：设置页主 CTA（BtnUpdateGet）在待重启态直达「重启更新」动作。
            if (_updPhase == 2) { ApplyPendingUpdate(); return; }
            // G2 闸门②：取消分支继续只认 _updPhase==1，其余动作一律过版本闸门。
            if (!UpdateState.CanUpgrade(_upd, App.Version)) { SetUpdateStage(0); return; }
            // 设置页主 CTA 的点击首行同步进入 stage=1：按钮当场禁用变字，恰好 Publish 一次。
            _updBusy = true;
            SetUpdateStage(1);
            SetStatus(I18n.T("准备中…") + " · " + I18n.T("正在向 GitHub 查询最新版本"));
            RunAfterPreparing(delegate ()
            {
                _updBusy = false;
                if (Settings.Current.AutoUpdate) StartAutoUpdate();
                else { SetUpdateStage(0); OpenUrl(_upd.Page); }
            });
        }

        /// <summary>
        /// v1.26.2 A2：「重启更新」的主 CTA 动作。原 BeginDownload 成功分支里
        /// Apply() / LooksValid() / LastUpdated / 3 秒 DispatcherTimer → App.Quit() 整段原样搬迁至此，
        /// 只把触发点从「下载完成自动」改为「用户点击后」；AutoUpdater.cs 一行不动。
        /// </summary>
        void ApplyPendingUpdate()
        {
            // 新点击路径必须先过 CanUpgrade（G2 全链路唯一「是否升级」事实源），绝不裸用 upd.Newer。
            if (_updPhase != 2 || !UpdateState.CanUpgrade(_upd, App.Version)) { SetUpdateStage(0); return; }
            string ver = _upd == null ? "" : (_upd.Latest ?? "");
            string err = AutoUpdater.Apply();
            if (err != null)
            {
                _updPhase = 0;
                _updErr = err;
                SetUpdateStage(5);
                SetStatus(I18n.T("自动更新失败") + " · " + I18n.T(err));
                return;
            }
            // v1.25.4 R5：收紧 LastUpdated 写入时机，交付前再复核一次主程序可用性。
            if (!AutoUpdater.LooksValid())
            {
                _updPhase = 0;
                _updErr = "更新包里的主程序不可用";
                SetUpdateStage(5);
                SetStatus(I18n.T("自动更新失败") + " · " + I18n.T(_updErr));
                return;
            }
            Settings.Current.LastUpdated = ver;
            Settings.Current.Save();
            SetStatus(I18n.T("正在重启更新"));
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            t.Tick += (s, e) => { t.Stop(); App.Quit(); };
            t.Start();
        }

        /// <summary>
        /// v1.26.2 A3：「稍后重启」副入口。复用 AutoUpdater.Cancel() 清半成品、回稳态，
        /// _updCancelled 阻止本次启动自动重下；用户仍可点「立即更新」手动重走一轮。
        /// </summary>
        void CancelPendingUpdate()
        {
            if (_updPhase != 2) return;
            AutoUpdater.Cancel();
            _updPhase = 0;
            _updErr = "";
            _updCancelled = true;
            SetUpdateStage(0);
            SetStatus(I18n.T("已暂不更新"));
        }

        /// <summary>v1.26.2 A4：BtnUpdateNow 在待重启态是「稍后重启」，其余态沿用原主 CTA 行为。</summary>
        void UpdateSecondary()
        {
            if (_updPhase == 2) { CancelPendingUpdate(); return; }
            UpdatePrimary();
        }

        /// <summary>发现新版后由软件自己完成下载 → 解压 → 校验 → 交付延时脚本 → 重启。</summary>
        void StartAutoUpdate()
        {
            // G2 闸门③：只看真实可比版本号，不看结论里的 Newer 字段。
            if (_updPhase != 0 || !UpdateState.CanUpgrade(_upd, App.Version)) return;
            var a = AutoUpdater.Pick(_upd.Assets, _upd.Latest);
            if (a == null)
            {
                // v1.25.9：旧配置（没有持久化资产清单）或 Release 资产被改名时，先联网补一次
                // 检查再判定，不能把手头没有清单直接当成「服务端没有资产」误报出去。
                RefreshAssetsForUpdate();
                return;
            }
            BeginDownload(a, _upd.Latest);
        }

        /// <summary>
        /// v1.25.9：资产清单缺失时的自愈补检查。只在用户点了「立即更新」后发生一次，
        /// 不参与启动静默检查计数；拿到真实清单就接着下载，仍拿不到才给真实结论，
        /// 且失败态 canGet 仍为真（「去下载」入口不被吞掉）。
        /// </summary>
        void RefreshAssetsForUpdate()
        {
            // G2 闸门④：必须在 Task.Run(... Check(8000)) 之前，旧结论连一次 HTTP 请求都不发。
            if (_updBusy || _updPhase != 0 || !UpdateState.CanUpgrade(_upd, App.Version)) return;
            _updBusy = true;
            _updErr = "";
            SetUpdateStage(2);
            SetStatus(I18n.T("正在检查…") + " · " + I18n.T("正在向 GitHub 查询最新版本"));
            Task.Run(delegate () { return UpdateChecker.Check(8000); }).ContinueWith(delegate (Task<UpdateChecker.Result> t)
            {
                UpdateChecker.Result res;
                try { res = t.Result; }
                catch (Exception ex)
                {
                    AppPaths.Log(ex, "补取更新资产");
                    res = new UpdateChecker.Result { Error = "检查更新失败" };
                }
                Ui(delegate ()
                {
                    _updBusy = false;
                    if (res.Ok)
                    {
                        _upd = res;
                        SaveUpdateConclusion(res);
                        ResetUpdateTimer();
                        // 补查可能发现「其实已是最新」（本机版本比服务器还新）：只更新结论，
                        // 绝不因为手上有资产清单就把同版/旧版 zip 下载回来覆盖自身。
                        bool canUpgrade = UpdateState.CanUpgrade(res, App.Version);
                        var a = canUpgrade ? AutoUpdater.Pick(res.Assets, res.Latest) : null;
                        if (a != null) { BeginDownload(a, res.Latest); return; }
                        _updErr = "";
                        if (!canUpgrade)
                        {
                            SetUpdateStage(0);
                            SetStatus(CaptureUpdate(false).StatusText);
                            return;
                        }
                        // 服务端确实没有对应资产：给出真实原因，并保留「去下载」入口
                        _updErr = "新版本还没有可用的便携版资产";
                        SetUpdateStage(5);
                        SetStatus(I18n.T("自动更新失败") + " · " + I18n.T(_updErr));
                        return;
                    }
                    _updErr = string.IsNullOrEmpty(res.Error) ? "检查更新失败" : res.Error;
                    SetUpdateStage(5);
                    SetStatus(I18n.T("自动更新失败") + " · " + I18n.T(_updErr));
                });
            });
        }

        /// <summary>下载主体；a 与 ver 来自同一份检查结果，避免两处读 _upd 产生竞态。</summary>
        void BeginDownload(AutoUpdater.Asset a, string ver)
        {
            // G2 闸门⑤：下载前最后一道版本校验，必须早于 AutoUpdater.Download() 里
            // Directory.CreateDirectory(WorkDir) 与任何 HTTP 请求。旧版绝不写 updates/ 下任何文件。
            if (a == null || string.IsNullOrEmpty(ver) || UpdateChecker.Compare(ver, App.Version) <= 0)
            {
                AppPaths.Log("更新下载被版本闸门拦下：ver=" + (ver ?? "") + " 当前=" + App.Version);
                _updErr = "";
                SetUpdateStage(0);
                SetStatus(CaptureUpdate(false).StatusText);
                return;
            }
            _updPhase = 1; _updPct = 0; _updErr = "";
            SetUpdateStage(3);
            Task.Run(delegate ()
            {
                // 进入后台后的第一行、Download 之前再判一次，杜绝后台路径绕过闸门。
                if (UpdateChecker.Compare(ver, App.Version) <= 0)
                {
                    Ui(delegate () { _updPhase = 0; _updErr = ""; SetUpdateStage(0); });
                    return;
                }
                string err = AutoUpdater.Download(a, delegate (int pct)
                {
                    Ui(delegate () { _updPct = pct; RenderUpdate(); });
                });
                if (err == null) err = AutoUpdater.Extract();
                Ui(delegate ()
                {
                    if (err != null)
                    {
                        _updPhase = 0;
                        _updErr = err;
                        SetUpdateStage(5);
                        SetStatus(I18n.T("自动更新失败") + " · " + I18n.T(err));
                        return;
                    }
                    // v1.26.2 A1：下载 / 解压 / 校验完成只进入「待用户确认重启」内存态：
                    // 不再 Apply()、不再生成 apply.bat、不再 Quit()、不写 LastUpdated，
                    // 业务逻辑整段搬到 ApplyPendingUpdate()，由用户点击才触发（A2）。
                    _updPhase = 2;
                    SetUpdateStage(4);
                    SetStatus(CaptureUpdate(false).StatusText);
                });
            });
        }

        /// <summary>按设置的小时数重设定时器；关掉自动检查就停掉。</summary>
        void ResetUpdateTimer()
        {
            if (_updTimer == null)
            {
                _updTimer = new DispatcherTimer(DispatcherPriority.Background);
                _updTimer.Tick += (s, e) =>
                {
                    if (!Settings.Current.CheckUpdate) return;
                    if (!UpdateChecker.Due(Settings.Current.LastUpdateCheck, Settings.Current.UpdateHours)) return;
                    CheckUpdateAsync(true);
                };
            }
            _updTimer.Stop();
            // v1.26.1：DispatcherTimer.Interval 的上限是 Int32.MaxValue 毫秒（≈596 小时），
            // 720 / 4320 小时直接 FromHours 会抛 ArgumentOutOfRangeException。这里只夹取「轮询间隔」，
            // 真正的检查间隔由 Tick 首行 UpdateChecker.Due(LastUpdateCheck, UpdateHours) 判定
            // （启动检查也走 Due()），语义完全等价，只是轮询更勤而每次 Tick 先被 Due() 挡掉。
            int hours = Settings.Current.UpdateHours < 1 ? 6 : Settings.Current.UpdateHours;
            _updTimer.Interval = TimeSpan.FromHours(Math.Min(hours, 24));
            if (Settings.Current.CheckUpdate) _updTimer.Start();
        }

        /// <summary>把当前检查状态同时画到设置页大卡和关于页小卡上。</summary>
        void RenderUpdate()
        {
            var title = Find<TextBlock>("UpdTitle");
            var hint = Find<TextBlock>("UpdHint");
            var dot = Find<Ellipse>("UpdDot");
            var last = Find<TextBlock>("UpdLast");
            var nowBtn = Find<Button>("BtnUpdateNow");
            var getBtn = Find<Button>("BtnUpdateGet");

            // 单一状态源：所有文案与颜色都从这一份快照读；Publish 在这里是唯一发布点。
            var snap = CaptureUpdate();
            _updSnap = snap;
            UpdateStateHub.Publish(snap);
            string t = snap.Title;
            string sub = snap.Detail;
            SolidColorBrush col = ToneBrush(snap.Tone);

            if (title != null) title.Text = t;
            if (hint != null) hint.Text = sub;
            if (dot != null) dot.Fill = col;
            if (nowBtn != null)
            {
                nowBtn.IsEnabled = snap.CheckEnabled;
                nowBtn.Content = snap.CheckText;
                // v1.26.2 A6：待重启态把副入口改造成「稍后重启」（走 UpdateSecondary → CancelPendingUpdate）。
                if (snap.Phase == UpdatePhase.ReadyRestart)
                {
                    nowBtn.IsEnabled = true;
                    nowBtn.Content = I18n.T("稍后重启");
                }
            }
            if (getBtn != null)
            {
                getBtn.Visibility = snap.PrimaryVisible ? Visibility.Visible : Visibility.Collapsed;
                // stage=3 时设置页主 CTA 是唯一取消入口：「暂不更新」保持可点，
                // UpdateAction() 的取消分支也继续只认 _updPhase==1。
                bool cancelling = snap.Phase == UpdatePhase.Downloading;
                getBtn.IsEnabled = cancelling || snap.PrimaryEnabled;
                getBtn.Content = cancelling ? I18n.T("暂不更新") : snap.PrimaryText;
            }

            if (last != null)
            {
                string when = Settings.Current.LastUpdateCheck;
                string stamp = string.IsNullOrEmpty(when) ? I18n.T("还没有检查过") : I18n.T("上次检查") + "：" + when;
                string plan = Settings.Current.CheckUpdate
                    ? I18n.T("自动检查间隔") + " " + IntervalLabel(Settings.Current.UpdateHours)
                    : I18n.T("自动检查已关闭");
                last.Text = stamp + " · " + plan;
            }

            // 标题栏胶囊：一眼能看到「已是最新 / 发现新版本 / 检查失败」，不用翻到关于页
            var badge = Find<Button>("BtnUpdateBadge");
            if (badge != null)
            {
                string bt = snap.BadgeText;
                SolidColorBrush bc = ToneBrush(snap.BadgeTone);
                var btxt = Find<TextBlock>("UpdBadgeText");
                if (btxt != null) btxt.Text = bt;
                var bdot = Find<Ellipse>("UpdBadgeDot");
                if (bdot != null) bdot.Fill = bc;
                badge.ToolTip = t + " · " + sub;
                // v1.26.2 A6：胶囊在待重启态作为主 CTA 可点；BadgeEnabled 的 Derive 语义不变（仍 false）。
                badge.IsEnabled = snap.BadgeEnabled || snap.Phase == UpdatePhase.ReadyRestart;
                badge.Visibility = Visibility.Visible;
            }

            // v1.26.0：有更新才显示 GitHub Release 说明卡；无更新时 Collapsed，界面零变化。
            var notesCard = Find<Border>("UpdNotesCard");
            if (notesCard != null)
                notesCard.Visibility = snap.ShowRelease ? Visibility.Visible : Visibility.Collapsed;
            var notesTitle = Find<TextBlock>("UpdNotesTitle");
            if (notesTitle != null) notesTitle.Text = snap.ReleaseTitle;
            var notesBody = Find<TextBlock>("UpdNotesBody");
            if (notesBody != null) notesBody.Text = snap.ReleaseNotes;

            var ab = Find<TextBlock>("UpdateState");
            if (ab != null) ab.Text = t + " · " + sub;
            var abSm = Find<TextBlock>("UpdAboutState");
            if (abSm != null) abSm.Text = snap.AboutText;
            var abBtn = Find<Button>("BtnCheckUpdate");
            if (abBtn != null)
            {
                abBtn.IsEnabled = snap.PrimaryEnabled;
                // 失败态关于页主 CTA 给「重试更新」，设置页主 CTA 保留「立即更新」入口。
                abBtn.Content = snap.Phase == UpdatePhase.UpdateFailed
                    ? I18n.T("重试更新") : snap.PrimaryText;
            }
        }

        /// <summary>托盘「检查更新」入口；与设置页「立即检查」同链路。</summary>
        public void CheckUpdateFromTray() { CheckUpdateAsync(false); }

        /// <summary>托盘「打开数据目录」：与设置页 BtnDataDir 完全同一个方法。</summary>
        public void OpenDataDirFromTray() { OpenPath(AppPaths.DataDir); }

        /// <summary>托盘「打开系统设置」：固定 kind=0 的系统启动应用页，异常只落日志与状态栏，不弹阻塞对话框。</summary>
        public void OpenSystemEntryFromTray()
        {
            string target = SystemEntryTarget(0);
            if (target == null) return;
            try
            {
                var psi = new ProcessStartInfo(target, SystemEntryArgs(0));
                psi.UseShellExecute = true;
                Process.Start(psi);
                SetStatus(I18n.T("已打开系统设置"));
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "托盘系统设置入口 " + target);
                SetStatus(I18n.T("无法打开系统设置"));
            }
        }

        /// <summary>
        /// 010 托盘三项唯一落点入口：亮出窗口 → ShowPage(2) → 页面进场完成回调内
        /// 先同步 TabInfo/TabFaq/TabLog.IsChecked，再 ShowAboutTab(i)。
        /// i∈{0,1,2} 与菜单顺序、关于页三个子页签顺序一一对应；不再三处各写一遍导航，
        /// 也不让 SwapPage(110ms) 与 SwapTab(110ms) 的动画 token 竞争。
        /// </summary>
        public void NavigateAboutTab(int i)
        {
            int tab = i < 0 || i > 2 ? 0 : i;
            ShowPage(2, delegate
            {
                string[] names = { "TabInfo", "TabFaq", "TabLog" };
                _syncAboutTab = true;
                try
                {
                    for (int k = 0; k < names.Length; k++)
                    {
                        var rb = Find<RadioButton>(names[k]);
                        if (rb != null) rb.IsChecked = k == tab;
                    }
                }
                finally { _syncAboutTab = false; }
                ShowAboutTab(tab);
            });
        }

        /// <summary>托盘「使用说明」：收敛到统一落点路径 TabFaq(1)。</summary>
        public void ShowManualFromTray() { NavigateAboutTab(1); }

        void CheckUpdateAsync(bool silent)
        {
            // v1.26.2 A7：待重启态挡住定时 / 托盘并发检查；守卫在 NoteCheck 之前，F-19 不回归。
            if (_updBusy || _updPhase == 2) return;
            UpdateStateHub.NoteCheck(silent);
            _updBusy = true;
            SetUpdateStage(2);
            if (!silent) SetStatus(CaptureUpdate().StatusText);
            Task.Run(delegate () { return UpdateChecker.Check(8000); }).ContinueWith(delegate (Task<UpdateChecker.Result> t)
            {
                UpdateChecker.Result res;
                try { res = t.Result; }
                catch (Exception ex) { AppPaths.Log(ex, "检查更新"); res = new UpdateChecker.Result { Error = "检查更新失败" }; }
                Ui(delegate ()
                {
                    _updBusy = false;
                    _upd = res;
                    SaveUpdateConclusion(res);
                    SetUpdateStage(0);
                    ResetUpdateTimer();
                    // 结论统一由同一份快照生成：手动路径写完整结论，启动静默路径只写一次轻量回执。
                    SetStatus(CaptureUpdate(silent).StatusText);
                    if (UpdateState.CanUpgrade(res, App.Version) &&
                        Settings.Current.AutoUpdate && !_updCancelled && Settings.Current.LastUpdated != res.Latest)
                        StartAutoUpdate();
                });
            });
        }

        void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { AppPaths.Log(ex, "open url " + url); SetStatus(I18n.T("打不开位置")); }
        }

        void CopyLicense()
        {
            try
            {
                Clipboard.SetText(MitText);
                SetStatus(I18n.T("协议全文已复制到剪贴板"));
            }
            catch (Exception ex) { AppPaths.Log(ex, "clipboard"); SetStatus(I18n.T("复制失败")); }
        }

        public static string RegPath(StartupEntry e)
        {
            string root = "HKEY_CURRENT_USER";
            if (e.Hive == "HKLM") root = "HKEY_LOCAL_MACHINE";
            else if (e.Hive == "HKLM32") root = "HKEY_LOCAL_MACHINE";
            string key = e.RegKey ?? "";
            if (e.Hive == "HKLM32" && !key.StartsWith("Software\\Wow6432Node", StringComparison.OrdinalIgnoreCase))
                key = "Software\\Wow6432Node\\" + key;
            return root + "\\" + key;
        }

        void Copy(string s)
        {
            try { Clipboard.SetText(s ?? ""); SetStatus(I18n.T("已复制到剪贴板")); } catch { }
        }

        void ShowDetails(StartupEntry e)
        {
            if (e == null) return;
            long now = Environment.TickCount;
            if (_detailsGateEntry == e && now - _detailsGateTick < 400) return;
            _detailsGateTick = now;
            _detailsGateEntry = e;
            ShowDetailsPage(e);
        }

        /// <summary>v1.25.8 ③：ListBox 上的隧道 Up 回调。所有条件都是「不进详情」的门，绝不吞事件。</summary>
        void OnCardPreviewUp(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            if (e.ClickCount >= 2) return;
            if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt)) != 0) return;
            if (_page != 0 || _list == null) return;
            if (_list.SelectedItems.Count > 1) return;
            var it = HitCardEntry(e.OriginalSource as DependencyObject);
            if (it == null) return;
            ShowDetails(it);
        }

        /// <summary>
        /// v1.25.8 ③：从 OriginalSource 上溯到 ListBoxItem 取 DataContext；途中命中按钮 / 操作区
        /// 即排除。正面白名单由「走到 ListBoxItem 且未被排除」隐式给出，不依赖模板内 x:Name。
        /// </summary>
        StartupEntry HitCardEntry(DependencyObject src)
        {
            DependencyObject cur = src, prev = null;
            bool blocked = false;
            while (cur != null && !(cur is ListBoxItem))
            {
                if (cur is System.Windows.Controls.Primitives.ButtonBase
                    || cur is CheckBox || cur is ComboBox || cur is ComboBoxItem
                    || cur is System.Windows.Controls.Primitives.ScrollBar
                    || cur is System.Windows.Controls.Primitives.Thumb
                    || cur is System.Windows.Documents.Hyperlink
                    || cur is TextBox || cur is PasswordBox
                    || cur is MenuItem || cur is ContextMenu
                    || cur is System.Windows.Controls.Primitives.Popup)
                { blocked = true; break; }
                // 操作区：走到三列 slide Grid 时，若它的直接子节点落在 Grid.Column=2，整块排除
                var g0 = cur as Grid;
                var pe = prev as UIElement;
                if (g0 != null && g0.ColumnDefinitions.Count == 3 && pe != null
                    && Grid.GetColumn(pe) == 2) { blocked = true; break; }
                prev = cur;
                DependencyObject next = VisualTreeHelper.GetParent(cur);
                if (next == null && cur is ContentElement)
                    next = LogicalTreeHelper.GetParent(cur);
                cur = next;
            }
            if (blocked) return null;
            var lbi = cur as ListBoxItem;
            if (lbi == null) return null;
            return lbi.DataContext as StartupEntry;
        }

        void ShowAdd() { ShowEditorPage(null); }
        void ShowAdd(StartupEntry e) { ShowEditorPage(e); }
        void ShowSettings() { Dialogs.ShowSettings(_win, Reload); }

        void Reload() { StartScan(); }

        bool Confirm(string title, string msg) { return Dialogs.Confirm(_win, title, msg); }
        void ShowMessage(string title, string msg, bool error) { Dialogs.Info(_win, title, msg, error); }
        public void SetStatus(string s)
        {
            var t = Find<TextBlock>("StatusText");
            if (t == null || t.Text == s) return;
            t.Text = s;
            // 状态文字变化给一次短淡入，扫描进度秒级刷新时也不会一直闪（文本相同直接跳过）
            if (!Shell.Anim() || !t.IsLoaded) return;
            t.BeginAnimation(UIElement.OpacityProperty, null);
            t.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0.45, 1, TimeSpan.FromMilliseconds(160))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        /// <summary>页面内局部内容重建后的淡入 + 轻微上浮，供设置页快照列表等复用。</summary>
        void FadeInPanel(FrameworkElement el)
        {
            if (el == null || !Shell.Anim() || !el.IsLoaded) return;
            var tt = el.RenderTransform as TranslateTransform;
            if (tt == null) { tt = new TranslateTransform(); el.RenderTransform = tt; }
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            el.BeginAnimation(UIElement.OpacityProperty, null);
            el.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            tt.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        }
    }
}
