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
        bool _animWin;                    // 正在逐帧跑最大化 / 还原，期间忽略再次点击
        System.Windows.Threading.DispatcherTimer _animTimer;
        RECT _normalRect;                 // 进最大化之前的普通态矩形（像素）
        bool _hasNormalRect;
        int _kindFilter = -1;     // -1 全部 0 注册表 1 文件夹 2 任务 3 托管
        int _stateFilter;         // 0 全部 1 启用 2 禁用 3 风险 4 缺失
        string _search = "";
        TextBlock _empty;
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
            foreach (var n in new[] { "BtnTheme", "BtnMin", "BtnMax", "BtnClose" })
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
            d["AccentBrush"] = Theme.Accent; d["Accent2Brush"] = Theme.Accent2;
            d["OkBrush"] = Theme.Success; d["WarnBrush"] = Theme.Warning; d["RiskBrush"] = Theme.RiskHigh;
            d["TrackBrush"] = Theme.Track;
            d["ConsoleBgBrush"] = Theme.ConsoleBg; d["ConsoleHeadBrush"] = Theme.ConsoleHead;
            d["TipMore"] = I18n.T("更多操作");
            // 托盘菜单这类不在窗口可视树里的弹层，DynamicResource 一路向上找不到窗口资源，
            // 会退到 Application 资源里找；这里同步一份，否则菜单只剩文字、没有底色和边框。
            var app = System.Windows.Application.Current != null ? System.Windows.Application.Current.Resources : null;
            if (app != null)
            {
                foreach (string key in new string[] {
                    "BgBrush", "PanelBrush", "CardBrush", "HoverBrush", "LineBrush",
                    "TextBrush", "SubBrush", "MutedBrush", "AccentBrush", "Accent2Brush",
                    "OkBrush", "WarnBrush", "RiskBrush", "TrackBrush", "ConsoleBgBrush", "ConsoleHeadBrush" })
                    app[key] = d[key];
            }
        }

        void Ui(Action a) { _win.Dispatcher.BeginInvoke(new Action(() => { try { a(); } catch (Exception ex) { AppPaths.Log(ex, "UI"); } })); }

        public void Init()
        {
            if (Settings.Current.FollowSystemTheme) Settings.Current.Dark = Theme.SystemDark();
            Theme.Apply(Settings.Current.Dark);
            BindThemeResources();
            _win.Title = I18n.T("启点 · 启动管理器");
            var titleLogo = Find<ContentControl>("TitleLogo");
            if (titleLogo != null) titleLogo.Content = Logo.Icon(22);
            var splashLogo = Find<ContentControl>("SplashLogo");
            if (splashLogo != null) splashLogo.Content = Logo.Icon(64);
            ApplyWindowChrome();
            _win.Dispatcher.BeginInvoke(new Action(ApplyNativeCorner), DispatcherPriority.Loaded);
            var aboutLogo = Find<ContentControl>("AboutLogo");
            if (aboutLogo != null) aboutLogo.Content = Logo.Icon(52);

            var list = Find<ListBox>("EntryList");
            list.ItemsSource = _view;
            list.MouseDoubleClick += (s, e) => { var it = list.SelectedItem as StartupEntry; if (it != null) ShowDetails(it); };
            list.SelectedItem = null;

            _empty = new TextBlock();
            _empty.Text = I18n.T("没有匹配的启动项");
            _empty.FontSize = 13;
            _empty.Foreground = Theme.TextMuted;
            _empty.HorizontalAlignment = HorizontalAlignment.Center;
            _empty.Margin = new Thickness(0, 40, 0, 0);
            _empty.Visibility = Visibility.Collapsed;
            var host = list.Parent as Panel;
            if (host != null) host.Children.Add(_empty);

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
            InitEditorPage();
            InitDetailsPage();
            InitLogPage();
            StartSplash();
            InitSettingsPage();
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
            foreach (var kv in navs)
            {
                var rb = kv.Key; int k = kv.Value;
                if (rb == null) continue;
                rb.Checked += (s, e) => { _kindFilter = k; _stateFilter = 0; ShowPage(0); SyncChips(); ApplyFilter(); };
            }
            var st = new Dictionary<RadioButton, int>();
            st[Find<RadioButton>("NavDisabled")] = 2;
            st[Find<RadioButton>("NavRisk")] = 3;
            st[Find<RadioButton>("NavMissing")] = 4;
            foreach (var kv in st)
            {
                var rb = kv.Key; int k = kv.Value;
                if (rb == null) continue;
                rb.Checked += (s, e) => { _stateFilter = k; ShowPage(0); SyncChips(); ApplyFilter(); };
            }

            var chips = new Dictionary<RadioButton, int>();
            chips[Find<RadioButton>("ChipAll")] = 0;
            chips[Find<RadioButton>("ChipOn")] = 1;
            chips[Find<RadioButton>("ChipOff")] = 2;
            chips[Find<RadioButton>("ChipRisk")] = 3;
            foreach (var kv in chips)
            {
                var rb = kv.Key; int k = kv.Value;
                if (rb == null) continue;
                rb.Checked += (s, e) => { _stateFilter = k; ApplyFilter(); };
            }

            BindStat("StatReg", 0); BindStat("StatFolder", 1); BindStat("StatTask", 2); BindStat("StatHosted", 3);

            // 第五张卡：上次开机耗时（只读系统日志，点一下重新读）
            var bootCard = Find<Border>("StatBoot");
            if (bootCard != null) bootCard.MouseLeftButtonUp += (s, e) => { BootStats.Refresh(); UpdateBootCard(); };
            UpdateBootCard();

            // CanLocal 表示本进程就能提权（管理员身份或代理进程）；否则看代理是否已常驻
            bool privReady = Priv.CanLocal || Priv.BrokerUp();
            var adminCard = Find<Border>("AdminCard");
            if (adminCard != null)
            {
                adminCard.Cursor = privReady ? Cursors.Arrow : Cursors.Hand;
                if (!privReady) adminCard.MouseLeftButtonUp += (s, e) => EnableBroker();
            }
            RefreshAdminCard();
            // 任务可能还指向旧位置（换过安装目录、装版与便携版互换）：管理员身份下自动改指向
            try { if (Settings.Current.AdminAutostart && SelfStart.EnsureTaskTarget()) RefreshAdminCard(); } catch { }

            // 提权入口全局只留侧栏这一张卡片，设置页不再放第二个「管理员开关」。
            // 代理没在线时卡片自己会变成可点的一次性 UAC 入口（文案与箭头由 RefreshAdminCard 管）。
            if (!privReady && SelfStart.IsTaskInstalled()) TryRunBrokerTask();

            var tabInfo = Find<RadioButton>("TabInfo");
            if (tabInfo != null) tabInfo.Checked += (s, e) => ShowAboutTab(0);
            var tabFaq = Find<RadioButton>("TabFaq");
            if (tabFaq != null) tabFaq.Checked += (s, e) => ShowAboutTab(1);
            var tabLog = Find<RadioButton>("TabLog");
            if (tabLog != null) tabLog.Checked += (s, e) => ShowAboutTab(2);
            var copyLic = Find<Button>("BtnCopyLicense");
            if (copyLic != null) copyLic.Click += (s, e) => CopyLicense();
            var gh = Find<Button>("BtnOpenGithub");
            if (gh != null) gh.Click += (s, e) => OpenUrl(RepoUrl);

            _win.StateChanged += (s, e) => { UpdateChromeMargin(); AnimateWindowState(); };
            _win.Closing += (s, e) => { SaveWindowState(); };
            HookCaptionDoubleClick();

            var vb = Find<TextBlock>("VersionBadge");
            if (vb != null) vb.Text = "v" + App.Version + (AppPaths.Portable ? " · " + I18n.T("便携") : "");

            SetStatus(I18n.T("就绪") + " · " + I18n.T("正在扫描启动项…"));
            // 启动必定扫描一次，但要等首帧画完：splash 的滑动动画先跑起来，别跟加载抢 CPU
            _win.Dispatcher.BeginInvoke(new Action(StartScan), DispatcherPriority.ApplicationIdle);
        }

        void UpdateChromeMargin()
        {
            var root = Find<Border>("RootBorder");
            if (root == null) return;
            if (_win.WindowState == WindowState.Maximized) root.BorderThickness = new Thickness(8);
            else root.BorderThickness = new Thickness(1);

            root.CornerRadius = new CornerRadius(0);
            var chrome = WindowChrome.GetWindowChrome(_win);
            if (chrome != null) chrome.CornerRadius = new CornerRadius(0);
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll", PreserveSig = true)]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Win11 用系统圆角（DWMWA_WINDOW_CORNER_PREFERENCE），Win10 及更早保持直角。</summary>
        void ApplyNativeCorner()
        {
            if (!OsInfo.IsWin11) return;
            try
            {
                var helper = new System.Windows.Interop.WindowInteropHelper(_win);
                IntPtr hwnd = helper.Handle;
                if (hwnd == IntPtr.Zero) return;
                int pref = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref pref, sizeof(int));
            }
            catch (Exception ex) { AppPaths.Log(ex, "圆角"); }
        }

        /// <summary>窗口最小尺寸锁在初始大小上；小屏时按工作区收一点，避免超出屏幕。</summary>
        void ApplyWindowChrome()
        {
            var wa = SystemParameters.WorkArea;
            double minW = 1180, minH = 720;
            if (wa.Width > 200) minW = Math.Min(minW, wa.Width - 40);
            if (wa.Height > 200) minH = Math.Min(minH, wa.Height - 40);
            _win.MinWidth = minW;
            _win.MinHeight = minH;

            var root = Find<Border>("RootBorder");
            if (root != null) root.CornerRadius = new CornerRadius(0);
            var chrome = WindowChrome.GetWindowChrome(_win);
            if (chrome != null) chrome.CornerRadius = new CornerRadius(0);
        }

        /// <summary>最大化 / 还原的过渡：窗口内容淡入，避免尺寸跳变后的硬切。</summary>
        void AnimateWindowState()
        {
            if (!Settings.Current.Animate) return;
            var target = _win.Content as FrameworkElement;
            if (target == null) return;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var dur = TimeSpan.FromMilliseconds(170);
            target.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.82, 1, dur) { EasingFunction = ease });
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct RECT { public int L, T, R, B; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct MONITORINFO { public int cbSize; public RECT Monitor; public RECT Work; public int Flags; }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
        static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);

        /// <summary>最大化 / 还原走逐帧改窗口矩形，系统那条「一帧跳过去」的硬切就没有了。</summary>
        void ToggleMaximize()
        {
            if (_animWin) return;
            var h = new System.Windows.Interop.WindowInteropHelper(_win).Handle;
            if (h == IntPtr.Zero) return;

            if (!Settings.Current.Animate)
            {
                _win.WindowState = _win.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                return;
            }

            RECT from;
            if (!GetWindowRect(h, out from)) return;

            if (_win.WindowState == WindowState.Maximized)
            {
                // 还原目标：优先用自己记下的普通态矩形。动画期间窗口一直处于 Normal，
                // WPF 的 RestoreBounds 会被这串 SetWindowPos 改写成接近全屏的尺寸，不能信。
                RECT to;
                if (_hasNormalRect && _normalRect.R - _normalRect.L > 300 && _normalRect.B - _normalRect.T > 200)
                {
                    to = _normalRect;
                }
                else
                {
                    var rb = _win.RestoreBounds;
                    if (rb.Width < 200 || rb.Height < 200) { _win.WindowState = WindowState.Normal; return; }
                    double sx = 1, sy = 1;
                    var ps = PresentationSource.FromVisual(_win);
                    if (ps != null && ps.CompositionTarget != null)
                    {
                        var m = ps.CompositionTarget.TransformToDevice;
                        sx = m.M11; sy = m.M22;
                    }
                    to = new RECT
                    {
                        L = (int)Math.Round(rb.Left * sx),
                        T = (int)Math.Round(rb.Top * sy),
                        R = (int)Math.Round((rb.Left + rb.Width) * sx),
                        B = (int)Math.Round((rb.Top + rb.Height) * sy)
                    };
                }
                _hasNormalRect = false;
                // 先切回普通态（WPF 会立刻按普通尺寸摆放），紧接着钉回最大化矩形，避免露一帧
                _win.WindowState = WindowState.Normal;
                MovePx(h, from);
                AnimateRect(h, from, to, null);
            }
            else
            {
                var to = WorkAreaPx(h);
                if (to.R - to.L < 200 || to.B - to.T < 200) { _win.WindowState = WindowState.Maximized; return; }
                _normalRect = from;          // 先记好，还原时就照这个矩形回来
                _hasNormalRect = true;
                AnimateRect(h, from, to, delegate { _win.WindowState = WindowState.Maximized; });
            }
        }

        /// <summary>12 帧 × 15ms 的 ease-out 收放，比系统动画轻，长任务也不会堆积。</summary>
        void AnimateRect(IntPtr h, RECT from, RECT to, Action done)
        {
            if (_animTimer != null) { _animTimer.Stop(); _animTimer = null; }
            _animWin = true;
            int frame = 0;
            const int total = 12;
            _animTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
            _animTimer.Tick += delegate
            {
                frame++;
                double t = Math.Min(1.0, (double)frame / total);
                double k = 1 - (1 - t) * (1 - t);
                var r = new RECT
                {
                    L = from.L + (int)Math.Round((to.L - from.L) * k),
                    T = from.T + (int)Math.Round((to.T - from.T) * k),
                    R = from.R + (int)Math.Round((to.R - from.R) * k),
                    B = from.B + (int)Math.Round((to.B - from.B) * k)
                };
                MovePx(h, r);
                if (frame >= total)
                {
                    _animTimer.Stop();
                    _animTimer = null;
                    _animWin = false;
                    if (done != null) done();
                }
            };
            _animTimer.Start();
        }

        static void MovePx(IntPtr h, RECT r)
        {
            const uint SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;
            SetWindowPos(h, IntPtr.Zero, r.L, r.T, Math.Max(100, r.R - r.L), Math.Max(100, r.B - r.T), SWP_NOZORDER | SWP_NOACTIVATE);
        }

        RECT WorkAreaPx(IntPtr h)
        {
            var mi = new MONITORINFO();
            mi.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(mi);
            var mon = MonitorFromWindow(h, 2);   // MONITOR_DEFAULTTONEAREST
            if (mon != IntPtr.Zero && GetMonitorInfo(mon, ref mi)) return mi.Work;
            var wa = System.Windows.SystemParameters.WorkArea;
            return new RECT { L = (int)wa.Left, T = (int)wa.Top, R = (int)wa.Right, B = (int)wa.Bottom };
        }

        const int WM_NCLBUTTONDBLCLK = 0x00A3;
        const int HTCAPTION = 2;

        /// <summary>双击标题栏也走同一条动画，不再闪一下。</summary>
        void HookCaptionDoubleClick()
        {
            try
            {
                var h = new System.Windows.Interop.WindowInteropHelper(_win).Handle;
                if (h == IntPtr.Zero) return;
                var src = System.Windows.Interop.HwndSource.FromHwnd(h);
                if (src != null) src.AddHook(CaptionProc);
            }
            catch (Exception ex) { AppPaths.Log(ex, "挂钩双击标题栏"); }
        }

        IntPtr CaptionProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_NCLBUTTONDBLCLK && wParam.ToInt32() == HTCAPTION)
            {
                handled = true;                 // 自己接手，系统那条瞬间最大化的默认处理就不再走
                if (!_animWin) ToggleMaximize();
            }
            return IntPtr.Zero;
        }

        /// <summary>默认自己想办法提权：登记过登录任务就让计划任务把代理静默拉起来，不打扰用户。</summary>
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

        /// <summary>启动遮罩：logo 进度条来回滑动，扫描结束或超时后淡出。</summary>
        void StartSplash()
        {
            var bar = Find<Border>("SplashBar");
            if (bar != null && Settings.Current.Animate)
            {
                var tt = bar.RenderTransform as TranslateTransform;
                if (tt == null) { tt = new TranslateTransform(); bar.RenderTransform = tt; }
                var anim = new DoubleAnimation(0, 150, TimeSpan.FromMilliseconds(1100))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
                };
                tt.BeginAnimation(TranslateTransform.XProperty, anim);
            }
            // 兜底：8 秒内没扫完也要放行
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
            t.Tick += (s, e) => { t.Stop(); EndSplash(); };
            t.Start();
        }

        bool _splashDone;

        /// <summary>扫描结束后淡出启动遮罩。</summary>
        public void EndSplash()
        {
            if (_splashDone) return;
            _splashDone = true;
            var splash = Find<Grid>("Splash");
            if (splash == null) return;
            if (!Settings.Current.Animate) { splash.Visibility = Visibility.Collapsed; return; }
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260))
            { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
            fade.Completed += (s, e) => splash.Visibility = Visibility.Collapsed;
            splash.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        void BindStat(string name, int kind)
        {
            var b = Find<Border>(name);
            if (b == null) return;
            b.MouseLeftButtonUp += (s, e) =>
            {
                _kindFilter = kind; _stateFilter = 0;
                var rb = Find<RadioButton>(kind == 0 ? "NavReg" : kind == 1 ? "NavFolder" : kind == 2 ? "NavTask" : "NavHosted");
                if (rb != null) rb.IsChecked = true; else { SyncChips(); ApplyFilter(); }
            };
            b.MouseEnter += (s, e) => b.Background = Theme.CardHover;
            b.MouseLeave += (s, e) => b.Background = Theme.Card;
        }

        void SyncChips()
        {
            if (_stateFilter == 0 && _kindFilter >= 0) return;
        }

        public void ToggleTheme()
        {
            Settings.Current.Dark = !Settings.Current.Dark;
            Settings.Current.Save();
            ApplyTheme();
        }

        Image _snap;

        /// <summary>主题切换：先把旧画面抓成快照，换肤后让快照淡出，形成一次真正的交叉溶解，减轻深浅色硬切带来的刺眼感。</summary>
        public void ApplyTheme()
        {
            if (_snap == null) _snap = Find<Image>("ThemeSnap");
            var el = _win.Content as FrameworkElement;
            if (_snap == null || el == null || !Settings.Current.Animate || el.ActualWidth < 2)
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
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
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
            var olds = new Brush[] { Theme.Bg, Theme.Panel, Theme.Card, Theme.CardHover, Theme.Border, Theme.TextMain, Theme.TextSub, Theme.TextMuted, Theme.Accent, Theme.Accent2, Theme.Success, Theme.Warning, Theme.RiskHigh, Theme.RiskMed, Theme.RiskLow, Theme.Track };
            Theme.Apply(Settings.Current.Dark);
            var news = new Brush[] { Theme.Bg, Theme.Panel, Theme.Card, Theme.CardHover, Theme.Border, Theme.TextMain, Theme.TextSub, Theme.TextMuted, Theme.Accent, Theme.Accent2, Theme.Success, Theme.Warning, Theme.RiskHigh, Theme.RiskMed, Theme.RiskLow, Theme.Track };
            var map = new Dictionary<Brush, Brush>();
            for (int i = 0; i < olds.Length; i++) if (olds[i] != null && !map.ContainsKey(olds[i])) map[olds[i]] = news[i];
            BindThemeResources();
            Dialogs.ResetStyles();
            foreach (var e in _all) e.RefreshBrushes();
            if (_empty != null) _empty.Foreground = Theme.TextMuted;
            var dot = Find<Ellipse>("AdminDot");
            if (dot != null) dot.Fill = (Priv.CanLocal || Priv.BrokerUp()) ? Theme.Success : Theme.Warning;
            var bar = Find<Border>("WarningBar");
            if (bar != null) bar.BorderBrush = Theme.Warning;
            Retint(_win, map);
            if (_page == 2) BuildAbout();
            if (_page == 1) SyncSettingsPage();
            if (_page == 3) BuildLogPage();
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

                var all = new List<StartupEntry>(fast.Items);
                Ui(() => Apply(fast));

                // 第二阶段：任务计划（每个任务一个 schtasks.exe，最慢），扫完并进现有列表
                ScanResult tasks = null;
                try { tasks = Scanner.ScanTasks(s => Ui(() => SetStatus(s))); }
                catch (Exception ex) { AppPaths.Log(ex, "扫描任务计划"); }
                if (tasks != null)
                {
                    all.AddRange(tasks.Items);
                    var done = tasks;
                    Ui(() => Merge(done));
                }

                // 第三阶段：只补签名（有磁盘缓存），属性通知让行自己刷新，不重建列表
                try { Scanner.EnrichSignatures(all); }
                catch (Exception ex) { AppPaths.Log(ex, "补签名"); }

                Ui(() =>
                {
                    _scanning = false;
                    RefreshStatusLine();
                    ApplyFilter();
                    var h = ScanCompleted; if (h != null) h();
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
            if (label != null) label.Text = I18n.T(hasBoot ? "上次开机" : "已运行");
            tb.Text = hasBoot ? BootStats.Text : BootStats.UptimeText;
            var card = Find<Border>("StatBoot");
            if (card == null) return;
            string tip = hasBoot
                ? I18n.T("上次开机耗时，来自系统「诊断-性能」日志；点一下重新读取")
                : I18n.T("系统没有记录开机耗时（诊断-性能日志未启用），这里显示本次已运行时长；点一下重新读取");
            var at = BootStats.LastBootAt;
            if (at.HasValue) tip = tip + "\n" + at.Value.ToString("yyyy-MM-dd HH:mm:ss");
            card.ToolTip = tip;
        }

        void Apply(ScanResult r)
        {
            _last = r;
            _all.Clear();
            _all.AddRange(r.Items);
            foreach (var e in _all) WireCommands(e);

            AnimateNumber("StatRegN", Count(0));
            AnimateNumber("StatFolderN", Count(1));
            AnimateNumber("StatTaskN", Count(2));
            AnimateNumber("StatHostedN", Count(3));
            UpdateBootCard();

            RefreshStatusLine();
            var right = Find<TextBlock>("StatusRight");
            if (right != null) right.Text = I18n.T(Priv.CanLocal ? "管理员" : (Priv.BrokerUp() ? "提权代理" : "普通权限")) + " · " + OsInfo.Detailed;

            if (r.Warnings != null && r.Warnings.Count > 0) ShowWarnings(r.Warnings);
            ApplyFilter();
            EnsureHostedAutostart();
            EndSplash();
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
            if (!Settings.Current.Animate || from == value) { t.Text = value.ToString(); return; }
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
            en.CmdToggle = new RelayCommand(o => Toggle(en), o => !en.Busy);
            en.CmdRun = new RelayCommand(o => Run(en), o => !en.Busy);
            en.CmdDelete = new RelayCommand(o => Delete(en), null);
            en.CmdLocate = new RelayCommand(o => Locate(en), null);
            en.CmdEdit = new RelayCommand(o => OpenMenu(en, o as FrameworkElement), null);
        }

        // ================= 过滤 =================
        void ApplyFilter()
        {
            var q = _all.AsEnumerable();
            if (_kindFilter >= 0) q = q.Where(x => (int)x.Kind == _kindFilter);
            switch (_stateFilter)
            {
                case 1: q = q.Where(x => !x.Disabled && !x.Missing); break;
                case 2: q = q.Where(x => x.Disabled); break;
                case 3: q = q.Where(x => x.RiskLevel == "high" || x.RiskLevel == "medium" || x.RiskLevel == "low"); break;
                case 4: q = q.Where(x => x.Missing || !x.FileExists); break;
            }
            if (_search.Length > 0)
            {
                string s = _search.ToLowerInvariant();
                q = q.Where(x => (x.Name ?? "").ToLowerInvariant().Contains(s)
                    || (x.Command ?? "").ToLowerInvariant().Contains(s)
                    || (x.Publisher ?? "").ToLowerInvariant().Contains(s)
                    || (x.Location ?? "").ToLowerInvariant().Contains(s));
            }
            var list = q.OrderBy(x => (int)x.Kind).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            _view.Clear();
            foreach (var x in list) _view.Add(x);

            var hint = Find<TextBlock>("CountHint");
            if (hint != null) hint.Text = list.Count == 0 ? "" : (I18n.T("共") + " " + list.Count + " " + I18n.T("项"));
            if (_empty != null) _empty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ================= 操作 =================
        void Toggle(StartupEntry e)
        {
            if (e.Busy) return;
            bool enable = e.Disabled;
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
                        default: HostedSource.SetEnabled(e, enable); break;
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

        void Delete(StartupEntry e)
        {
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
                        default: HostedSource.Delete(e); break;
                    }
                }
                catch (Exception ex) { err = ex.Message; }
                Ui(() =>
                {
                    if (err != null) { ShowMessage(I18n.T("删除失败"), err, true); return; }
                    _all.Remove(e); _view.Remove(e); ApplyFilter();
                    SetStatus(I18n.T("已删除") + " " + e.Name);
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
                var psi = new ProcessStartInfo(file);
                if (!string.IsNullOrEmpty(e.Args)) psi.Arguments = e.Args;
                if (!string.IsNullOrEmpty(e.WorkDir)) psi.WorkingDirectory = e.WorkDir;
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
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

        ContextMenu OpenMenu(StartupEntry e, FrameworkElement anchor)
        {
            var cm = new ContextMenu();
            var mstyle = _win.TryFindResource("MenuStyle") as Style;
            if (mstyle != null) cm.Style = mstyle;
            cm.Background = Theme.Card;
            cm.Foreground = Theme.TextMain;
            cm.BorderBrush = Theme.Border;
            cm.FontFamily = Theme.FontUI;
            // 锚点就是那一行的「⋯」按钮：菜单落在按钮正下方 4px，右边缘与按钮右边缘对齐
            var tgt = anchor != null ? (UIElement)anchor : (UIElement)_win;
            cm.PlacementTarget = tgt;
            cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            cm.VerticalOffset = 4;
            cm.Opened += delegate
            {
                double dx = tgt.RenderSize.Width - cm.ActualWidth;
                if (dx > 0) dx = 0;
                cm.HorizontalOffset = dx;
            };
            AddMenu(cm, I18n.T("立即运行"), () => Run(e));
            AddMenu(cm, I18n.T("打开所在位置"), () => Locate(e));
            AddMenu(cm, I18n.T("复制命令"), () => Copy(e.Command));
            if (e.Kind == SourceKind.Hosted) AddMenu(cm, I18n.T("编辑"), () => ShowAdd(e));
            AddMenu(cm, I18n.T("详情"), () => ShowDetails(e));
            if (Settings.Current.AdvancedMenu)
            {
                var sepAdv = new Separator();
                var sstyleAdv = _win.TryFindResource("MenuSeparatorStyle") as Style;
                if (sstyleAdv != null) sepAdv.Style = sstyleAdv;
                cm.Items.Add(sepAdv);
                AddMenu(cm, I18n.T("以管理员身份运行"), () => RunAs(e));
                AddMenu(cm, I18n.T("复制文件路径"), () => Copy(string.IsNullOrEmpty(e.FilePath) ? e.ItemPath : e.FilePath));
                AddMenu(cm, I18n.T("计算文件哈希"), () => HashFile(e));
                AddMenu(cm, I18n.T("导出备份"), () => ExportEntry(e));
                AddMenu(cm, I18n.T("文件属性"), () => ShowProps(e));
            }
            var sep = new Separator();
            var sstyle = _win.TryFindResource("MenuSeparatorStyle") as Style;
            if (sstyle != null) sep.Style = sstyle;
            cm.Items.Add(sep);
            AddMenu(cm, I18n.T("删除"), () => Delete(e));
            cm.IsOpen = true;
            return cm;
        }

        void AddMenu(ContextMenu cm, string text, Action act)
        {
            var mi = new MenuItem();
            mi.Header = text;
            var ist = _win.TryFindResource("MenuItemStyle") as Style;
            if (ist != null) mi.Style = ist;
            mi.Foreground = Theme.TextMain;
            mi.Background = Theme.Card;
            mi.FontSize = 12.5;
            mi.Click += (s, e) => { try { act(); } catch (Exception ex) { AppPaths.Log(ex, "菜单"); } };
            cm.Items.Add(mi);
        }

        // ================= 页面（列表 / 设置 / 关于） =================
        int _page;

        public void ShowPage(int p)
        {
            bool changed = _page != p;
            _page = p;
            var list = Find<Grid>("PageList");
            var set = Find<Grid>("PageSettings");
            var about = Find<Grid>("PageAbout");
            var log = Find<Grid>("PageLog");
            var editor = Find<Grid>("PageEditor");
            var details = Find<Grid>("PageDetails");
            if (list != null) list.Visibility = p == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (set != null) set.Visibility = p == 1 ? Visibility.Visible : Visibility.Collapsed;
            if (about != null) about.Visibility = p == 2 ? Visibility.Visible : Visibility.Collapsed;
            if (log != null) log.Visibility = p == 3 ? Visibility.Visible : Visibility.Collapsed;
            if (editor != null && p != 4) editor.Visibility = Visibility.Collapsed;
            if (details != null && p != 5) details.Visibility = Visibility.Collapsed;
            StyleNav(Find<Button>("BtnSettings"), p == 1);
            StyleNav(Find<Button>("BtnAbout"), p == 2);
            StyleNav(Find<Button>("BtnLogs"), p == 3);
            if (p == 0)
            {
                var search = Find<TextBox>("SearchBox");
                if (search != null) search.Focus();
            }
            if (p == 1) SyncSettingsPage();
            if (p == 2) BuildAbout();
            if (p == 3) BuildLogPage();
            if (changed)
            {
                if (p == 0) AnimateIn(list);
                else if (p == 1) AnimateIn(set);
                else if (p == 2) AnimateIn(about);
                else if (p == 3) AnimateIn(log);
            }
        }

        /// <summary>页面切换动画：淡入 + 上浮，跟随动画总开关。</summary>
        void AnimateIn(FrameworkElement el)
        {
            if (el == null) return;
            var tt = el.RenderTransform as TranslateTransform;
            if (!Settings.Current.Animate)
            {
                el.Opacity = 1;
                if (tt != null) tt.Y = 0;
                return;
            }
            if (tt == null) { tt = new TranslateTransform(); el.RenderTransform = tt; }
            tt.Y = 10;
            el.Opacity = 0;
            var dur = TimeSpan.FromMilliseconds(230);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, dur) { EasingFunction = ease });
        }

        void ShowAboutTab(int i)
        {
            var info = Find<ScrollViewer>("AboutInfoPane");
            var faq = Find<ScrollViewer>("AboutFaqPane");
            var log = Find<ScrollViewer>("AboutLogPane");
            if (info != null) info.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (faq != null) faq.Visibility = i == 1 ? Visibility.Visible : Visibility.Collapsed;
            if (log != null) log.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
            if (_page != 2) return;
            if (i == 1) BuildFaq();
            if (i == 2) BuildChangelog();
            AnimateIn(i == 0 ? (FrameworkElement)info : i == 1 ? (FrameworkElement)faq : (FrameworkElement)log);
        }

        void StyleNav(Button b, bool active)
        {
            if (b == null) return;
            b.Foreground = active ? Theme.Accent : Theme.TextSub;
            b.Background = active ? Theme.CardHover : Brushes.Transparent;
            b.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }

        // ================= 设置页 =================
        void InitSettingsPage()
        {
            var st = Settings.Current;
            Chk("SetDark", st.Dark, v => { st.Dark = v; st.Save(); ApplyTheme(); });
            Chk("SetConfirmDelete", st.ConfirmDelete, v => { st.ConfirmDelete = v; st.Save(); });
            Chk("SetTray", st.CloseToTray, v => { st.CloseToTray = v; st.Save(); });
            Chk("SetMinTray", st.MinimizeToTray, v => { st.MinimizeToTray = v; st.Save(); });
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
            Chk("SetAdvMenu", st.AdvancedMenu, v => { st.AdvancedMenu = v; st.Save(); });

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
            var b4 = Find<Button>("BtnReset"); if (b4 != null) b4.Click += (s, e) =>
            {
                if (!Dialogs.Confirm(_win, I18n.T("恢复默认设置"), I18n.T("恢复默认设置") + "？")) return;
                Settings.Reset();
                SetStatus(I18n.T("已恢复默认设置"));
                App.Restart();
            };

            SyncSettingsPage();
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
            SetChk("SetTray", st.CloseToTray);
            SetChk("SetMinTray", st.MinimizeToTray);
            SetChk("SetFollowSystem", st.FollowSystemTheme);
            SetChk("SetSelfStart", SelfStart.IsEnabled());
            SetChk("SetStartHidden", st.AutoStartHidden);
            SetChk("SetAdvMenu", st.AdvancedMenu);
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
            var title = Find<TextBlock>("AdminTitle");
            var hint = Find<TextBlock>("AdminHint");
            var dot = Find<Ellipse>("AdminDot");
            if (title == null) return;
            var arrow = Find<TextBlock>("AdminArrow");
            bool task = SelfStart.IsTaskInstalled();
            string taskCmd = task ? SelfStart.TaskCommand() : null;
            bool staleArgs = task && !SelfStart.TaskMatchesArgs();
            bool stale = task && (!SelfStart.TaskMatchesExe(taskCmd) || staleArgs);
            bool broker = Priv.BrokerUp();
            bool ready = Priv.CanLocal || broker;
            if (arrow != null) arrow.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
            if (Priv.CanLocal)
            {
                title.Text = I18n.T("管理员权限");
                if (hint != null) hint.Text = stale ? I18n.T("登录任务还是旧参数或旧路径，启用代理时自动重建")
                    : task ? I18n.T("管理员常驻已启用") : I18n.T("全部来源均可读写");
                if (dot != null) dot.Fill = Theme.Success;
            }
            else if (broker)
            {
                title.Text = I18n.T("提权代理已就绪");
                if (hint != null) hint.Text = stale ? I18n.T("登录任务还是旧参数或旧路径，启用代理时自动重建")
                    : task ? I18n.T("管理员常驻已启用") : I18n.T("特权操作自动交给提权代理");
                if (dot != null) dot.Fill = stale ? Theme.Warning : Theme.Success;
            }
            else
            {
                title.Text = I18n.T("普通权限");
                if (hint != null) hint.Text = stale ? I18n.T("登录任务还是旧参数或旧路径，启用代理时自动重建")
                    : task ? I18n.T("管理员常驻已启用，重启后提权代理才在线") : I18n.T("点击启用提权代理");
                if (dot != null) dot.Fill = Theme.Warning;
            }
        }

        void SwitchLanguage(int idx)
        {
            var st = Settings.Current;
            if (idx < 0 || idx >= I18n.Codes.Length) return;
            if (I18n.Codes[idx] == st.Language) return;
            st.Language = I18n.Codes[idx];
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
        const string MailAddr = "jujuawa@qq.com";
        const string BiliUrl = "https://space.bilibili.com/1756877573";
        const string SignText = "只是想把心里想做的事，一件一件都做完 —— 若真能全部完成，那该有多好。";

        const string MitText = "MIT License\r\n\r\nCopyright (c) 2025 JujuMLQwQ\r\n\r\nPermission is hereby granted, free of charge, to any person obtaining a copy\r\nof this software and associated documentation files (the \"Software\"), to deal\r\nin the Software without restriction, including without limitation the rights\r\nto use, copy, modify, merge, publish, distribute, sublicense, and/or sell\r\ncopies of the Software, and to permit persons to whom the Software is\r\nfurnished to do so, subject to the following conditions:\r\n\r\nThe above copyright notice and this permission notice shall be included in all\r\ncopies or substantial portions of the Software.\r\n\r\nTHE SOFTWARE IS PROVIDED \"AS IS\", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR\r\nIMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,\r\nFITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE\r\nAUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER\r\nLIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,\r\nOUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE\r\nSOFTWARE.";

        void BuildAbout()
        {
            var info = Find<StackPanel>("AboutInfo");
            var title = Find<TextBlock>("AboutTitle");
            var sub = Find<TextBlock>("AboutSub");
            var tag = Find<TextBlock>("AboutTagline");
            if (title != null) title.Text = I18n.T("启点 · 启动管理器");
            if (tag != null)
                tag.Text = I18n.T("四类启动位置") + " · " + I18n.T("注册表") + " / " + I18n.T("启动文件夹")
                    + " / " + I18n.T("任务计划") + " / " + I18n.T("软件托管");
            if (sub != null)
                sub.Text = "v" + App.Version + " · " + I18n.T(AppPaths.Portable ? "便携版" : "安装版") + " · " + OsInfo.FullName;
            if (info != null)
            {
                info.Children.Clear();
                AddInfo(info, I18n.T("名称"), "启点 · 启动管理器（QiDian Startup Manager）");
                AddInfo(info, I18n.T("版本"), "v" + App.Version);
                AddInfo(info, I18n.T("运行环境"), OsInfo.FullName + "  ·  CLR " + Environment.Version);
                AddInfo(info, I18n.T("安装形态"), I18n.T(AppPaths.Portable ? "便携版" : "安装版"));
                AddInfo(info, I18n.T("数据目录"), AppPaths.DataDir);
                AddInfo(info, I18n.T("设计与实现"), I18n.T("AI 助手（Little Code Sauce）"));
                AddInfo(info, I18n.T("测试与验收"), "JujuMLQwQ");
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
            var aTag = Find<TextBlock>("AboutAuthorTag");
            if (aTag != null) aTag.Text = I18n.T("设计与实现 · AI 助手");
            var aName = Find<TextBlock>("AboutAuthorName");
            if (aName != null) aName.Text = "Little Code Sauce";

            var author = Find<StackPanel>("AboutAuthor");
            if (author != null)
            {
                author.Children.Clear();
                AddLink(author, "GitHub", RepoUrl, RepoUrl);
                AddLink(author, I18n.T("邮箱"), MailAddr, "mailto:" + MailAddr);
                AddLink(author, I18n.T("B站"), BiliUrl, BiliUrl);
            }
            var sign = Find<TextBlock>("AboutSign");
            if (sign != null) sign.Text = "“" + I18n.T(SignText) + "”";

            var lic = Find<TextBlock>("AboutLicense");
            if (lic != null) lic.Text = I18n.T(LicenseText);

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

        void BuildFaq()
        {
            var host = Find<StackPanel>("AboutFaq");
            if (host == null) return;
            host.Children.Clear();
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
                I18n.T("关于页与 README 署名改为：设计与实现由 AI 助手完成，JujuMLQwQ 负责测试与验收")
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
            ShowDetailsPage(e);
        }

        void ShowAdd() { ShowEditorPage(null); }
        void ShowAdd(StartupEntry e) { ShowEditorPage(e); }
        void ShowSettings() { Dialogs.ShowSettings(_win, Reload); }

        void Reload() { StartScan(); }

        bool Confirm(string title, string msg) { return Dialogs.Confirm(_win, title, msg); }
        void ShowMessage(string title, string msg, bool error) { Dialogs.Info(_win, title, msg, error); }
        public void SetStatus(string s) { var t = Find<TextBlock>("StatusText"); if (t != null) t.Text = s; }
    }
}
