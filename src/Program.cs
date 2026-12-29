using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;

namespace QiDian
{
    public static class App
    {
        public const string Version = "1.26.3";
        /// <summary>与安装器 Program.AppName 保持一致：桌面快捷方式、开始菜单与卸载入口都用这个名字。</summary>
        public const string AppName = "启点启动管理器";
        const string MutexName = "QiDianStartupManager.SingleInstance";
        const string WakeName = "QiDianStartupManager.Wake";
        const string QuitName = "QiDianStartupManager.Quit";

        public static TrayHost Tray { get; set; }

        /// <summary>自检截图模式只关闭本次进程的动画，绝不写回用户配置。
        /// 以前直接把 Settings.Current.Animate 置 false，某次 Save() 就会把它落盘，
        /// 结果真机上「界面动画」被静默关掉，而测试环境是全新配置、动画照常。</summary>
        public static bool SuppressAnimation;

        static Mutex _mutex;
        static EventWaitHandle _wake;
        static EventWaitHandle _quitEvent;
        static Application _app;
        static Window _win;
        static Shell _shell;
        static bool _quitting;

        public static bool IsQuitting { get { return _quitting; } }

        [STAThread]
        public static void Main(string[] args)
        {
            AppPaths.Init();
            // v1.26.0 P0：启动结论对账。放在 AppPaths.Init() 之后（MigrateLegacy 已完成），
            // 用编译期常量 App.Version 把磁盘上的过期结论归一；不触网、不碰 UI、不碰注册表、幂等。
            try
            {
                bool reconciled = Settings.Current.ReconcileUpdateConclusion(Version);
                if (reconciled) Settings.Current.Save();
                AppPaths.Log("更新结论对账=" + (reconciled ? "已归一" : "无需改动"));
            }
            catch (Exception ex) { AppPaths.Log(ex, "更新结论对账"); }
            try
            {
                var prefs = Settings.Current;
                if (prefs.LanguageAuto)
                {
                    string detected = I18n.DetectSystemLanguage();
                    if (detected != prefs.Language) { prefs.Language = detected; prefs.Save(); }
                }
                I18n.Load(prefs.Language);
            }
            catch { }
            AppPaths.Log("==== 启动 " + Version + " argc=" + args.Length + " : " + string.Join(" ", args));

            // v1.25.5 R10：安装版自动升级只换 exe，新 exe 启动时把卸载键版本对齐（幂等、只写两个值）
            try { AppPaths.Log("卸载键校准=" + InstallMetadata.Sync()); } catch (Exception ex) { AppPaths.Log(ex, "卸载键校准入口"); }

            if (Has(args, Broker.Switch))
            {
                // 提权代理：不开窗口，只开管道。由计划任务在登录时拉起，或首次需要提权时用一次 UAC 拉起。
                try { Broker.Run(); }
                catch (Exception ex) { AppPaths.Log(ex, "提权代理"); }
                return;
            }
            if (Has(args, "--daemon"))
            {
                try { HostedSource.RunDaemon(); }
                catch (Exception ex) { AppPaths.Log(ex, "守护进程"); }
                return;
            }
            if (Has(args, "--run"))
            {
                try { RunById(Value(args, "--run")); }
                catch (Exception ex) { AppPaths.Log(ex, "手动运行"); }
                return;
            }
            if (Has(args, "--broker-quit"))
            {
                // 维护开关：让一个在跑的管理员代理自己退出。
                // 代理是最高权限进程，普通权限的 Stop-Process 结束不了它，升级/重装前只能靠这条。
                try
                {
                    string qerr;
                    Broker.Call("quit", null, 3000, out qerr);
                    AppPaths.Log("已请求提权代理退出：" + (qerr == null ? "ok" : qerr));
                }
                catch (Exception ex) { AppPaths.Log(ex, "退出提权代理"); }
                return;
            }
            if (Has(args, "--admin-task"))
            {
                bool on = Value(args, "--admin-task") != "off";
                bool ok;
                try { ok = on ? SelfStart.CreateTask() : SelfStart.DeleteTask(); }
                catch (Exception ex) { AppPaths.Log(ex, "管理员自启任务"); ok = false; }
                try
                {
                    Settings.Current.AdminAutostart = ok && on;
                    Settings.Current.Save();
                }
                catch (Exception ex) { AppPaths.Log(ex, "写入管理员自启设置"); }
                if (!ok)
                {
                    // 别弹模态框：这个实例是后台跑腿的，弹窗会挡在用户脸上。
                    // 结果由原实例轮询任务状态后写进状态栏，这里只留退出码给排查用。
                    AppPaths.Log("管理员自启任务：提权实例执行失败，退出码 3");
                    Environment.ExitCode = 3;
                    return;
                }
                // 提权实例只是个“跑腿的”：建完任务就退出，主窗口留给原来那个普通权限实例。
                // 旧版在这里接管主窗口（SignalQuitExisting 重启成管理员），用户看到的是窗口闪一下，
                // 开关还会因为单实例竞态弹回去，所以被当成“没生效”。
                return;
            }
            if (Has(args, "--selftest-pure"))
            {
                // CI 用：只跑纯函数用例，不碰注册表、任务计划与文件系统
                try { Environment.ExitCode = SelfTest.RunPure(); }
                catch (Exception ex) { AppPaths.Log(ex, "自检"); Environment.ExitCode = 2; }
                return;
            }
            if (Has(args, "--selftest"))
            {
                try { Environment.ExitCode = SelfTest.Run(); }
                catch (Exception ex) { AppPaths.Log(ex, "自检"); Environment.ExitCode = 2; }
                return;
            }
            if (Has(args, "--selftest-update"))
            {
                // 维护开关：拿一个真实便携版压缩包验证自更新的解压与校验链路，不联网、不替换自身
                try { Environment.ExitCode = SelfTest.UpdateCase(Value(args, "--selftest-update")); }
                catch (Exception ex) { AppPaths.Log(ex, "更新包自检"); Environment.ExitCode = 2; }
                return;
            }
            if (Has(args, "--selftest-assets"))
            {
                // 维护开关：确认 GitHub Release 资产清单能被解析成可直接下载的 URL
                try
                {
                    var r = UpdateChecker.Check(8000);
                    AppPaths.Log("资产自检 ok=" + r.Ok + " latest=" + r.Latest + " assets=" + r.Assets.Count);
                    foreach (var a in r.Assets) AppPaths.Log("  asset " + a.Name + " " + a.Size + " " + a.Url);
                    Environment.ExitCode = r.Ok && r.Assets.Count > 0 ? 0 : 1;
                    // 顺手把「检查 → 下载 → 解压 → 校验」整条链路真跑一遍，唯独不替换自身
                    var pick = AutoUpdater.Pick(r.Assets, r.Latest);
                    if (pick != null)
                    {
                        string derr = AutoUpdater.Download(pick, null);
                        AppPaths.Log("资产自检下载 " + (derr ?? "ok"));
                        if (derr == null)
                        {
                            string eerr = AutoUpdater.Extract();
                            AppPaths.Log("资产自检解压 " + (eerr ?? "ok") + " exe=" +
                                (eerr == null ? new System.IO.FileInfo(AutoUpdater.NewExe).Length : 0));
                            if (eerr != null || !AutoUpdater.LooksValid()) Environment.ExitCode = 1;
                        }
                        else Environment.ExitCode = 1;
                    }
                }
                catch (Exception ex) { AppPaths.Log(ex, "资产自检"); Environment.ExitCode = 2; }
                return;
            }

            bool shot = Has(args, "--shot");
            if (shot) App.SuppressAnimation = true;   // 截图取最终数值，不截动画中间帧；不改用户配置
            bool minimized = Has(args, "--minimized") || Has(args, "--tray");

            CreateWakeHandle();
            if (!shot && !AcquireSingle())
            {
                SignalExisting();
                return;
            }

            _app = new Application();
            _app.ShutdownMode = shot ? ShutdownMode.OnMainWindowClose : ShutdownMode.OnExplicitShutdown;
            _app.DispatcherUnhandledException += (s, e) =>
            {
                AppPaths.Log(e.Exception, "未处理");
                try { Dialogs.Info(null, I18n.T("出错了"), e.Exception.Message, true); } catch { }
                e.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                AppPaths.Log(e.ExceptionObject as Exception, "域未处理");

            Window win = null;
            long tBuild = Prof.Now;
            try
            {
                win = (Window)XamlReader.Parse(I18n.TranslateXaml(LoadXaml()));
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "加载界面");
                MessageBox.Show("界面加载失败：" + ex.Message, "启点", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var st = Settings.Current;
            // 旧配置里可能存着比最小尺寸还小的窗口，启动时按最小值抬回来
            if (st.WindowW > 600) win.Width = Math.Max(st.WindowW, win.MinWidth);
            if (st.WindowH > 400) win.Height = Math.Max(st.WindowH, win.MinHeight);
            // HWND 构造期就被提前创建，WPF 的 CenterScreen 定位会被跳过；改由 CenterOnScreen
            // 按物理工作区自己定位（Show 前后各一次），这里必须设 Manual，避免两套逻辑互相覆盖。
            win.WindowStartupLocation = WindowStartupLocation.Manual;

            _shell = new Shell(win);
            _win = win;
            _app.MainWindow = win;
            // Shell 构造里的 ApplyCorner 用 EnsureHandle 提前把 HWND 建出来了，WPF 因此跳过
            // WindowStartupLocation.CenterScreen 的定位，窗口会固定落在 (0,0)。Show 之前自己居中一次。
            Shell.CenterOnScreen(win);

            if (shot)
            {
                string path = Value(args, "--shot");
                if (string.IsNullOrEmpty(path)) path = "shot.png";
                bool maxShot = Has(args, "--max");   // 用来验证最大化尺寸是不是工作区而不是整块屏幕
                bool done = false;
                Action render = () =>
                {
                    if (done) return;
                    done = true;
                    try { if (maxShot) LogMaxGeometry(win); RenderToFile(win, path); Console.WriteLine("SHOT " + Path.GetFullPath(path)); }
                    catch (Exception ex) { AppPaths.Log(ex, "截图"); }
                    win.Close();
                };
                // 等行进场动画（220ms）走完再截图，否则抓到的是一列透明行
                _shell.ScanCompleted += () =>
                {
                    var settle = new DispatcherTimer();
                    settle.Interval = TimeSpan.FromMilliseconds(700);
                    settle.Tick += (s2, e2) => { settle.Stop(); render(); };
                    settle.Start();
                };
                Shell.ApplyCorner(win);   // 先设圆角再显示，首帧就是圆角
                _shell.InitSplash();      // logo 在显示之前挂上，首帧里图标与文字一起出现
                win.Show();
                Shell.CenterOnScreen(win);
                Shell.PumpFirstFrame(win);
                _shell.Init();
                if (st.Maximized || maxShot) win.WindowState = WindowState.Maximized;
                var t = new DispatcherTimer();
                t.Interval = TimeSpan.FromSeconds(20);
                t.Tick += (s, e) => { t.Stop(); render(); };
                t.Start();
                _app.Run();
                return;
            }

            win.Closing += OnClosing;
            win.StateChanged += OnStateChanged;

            Prof.Span("窗口解析与构造", tBuild);
            Prof.Mark("渲染层 tier=" + System.Windows.Media.RenderCapability.Tier);
            Shell.ApplyCorner(win);   // 先设圆角再显示，首帧就是圆角
            _shell.InitSplash();      // logo 在显示之前挂上，首帧里图标与文字一起出现
            long tShow = Prof.Now;
            if (minimized)
            {
                // 后台驻留：不显示主窗口，只留托盘图标并完成一次静默扫描
                win.Show();
                Shell.CenterOnScreen(win);
                win.Hide();
            }
            else
            {
                win.Show();
                // Show 时 WPF 仍可能把提前创建的 HWND 放回 (0,0)：紧接着按物理工作区再钉一次，
                // 首帧提交之前位置就已经是居中的，用户看不到左上角闪一下。
                Shell.CenterOnScreen(win);
                // 先把首帧提交出去，再跑那一长串初始化：否则窗口要等初始化结束才第一次上屏，
                // 表现就是「点开没反应 → 加载动画一动不动 → 一下子进主界面」
                Shell.PumpFirstFrame(win);
            }
            Prof.Span("Show 到首帧提交", tShow);
            long tInit = Prof.Now;
            _shell.Init();
            Prof.Span("Shell.Init", tInit);
            // Init 里 ApplyWindowChrome 会按工作区定最小尺寸，窗口尺寸可能刚变过，再校正一次居中
            if (!st.Maximized) Shell.CenterOnScreen(win);
            else if (!minimized) win.WindowState = WindowState.Maximized;

            long tTray = Prof.Now;
            Tray = new TrayHost(ShowWindow, ShowSettingsPage, ShowLogPage, () => { _shell.StartScan(); }, ToggleSelfStart, Quit,
                ShowUpdateCheck, ShowAboutPage, ShowDesktopShortcut, ShowDataDir, ShowSystemSettings, ShowManual,
                ShowChangelogPage);
            Tray.InstallTaskbarHook(win);
            Prof.Span("托盘图标", tTray);
            // 窗口在前台时也把托盘图标钉住：切换最小化/最大化、重新激活都补一次
            win.Activated += (s, e) => { if (Tray != null) Tray.EnsureVisible(); };
            win.StateChanged += (s, e) => { if (Tray != null) Tray.EnsureVisible(); };
            // 系统托盘服务与 Win11 外壳缓存都可能比程序晚就绪：新解压目录首次运行时，
            // NotifyIconSettings 里本程序路径的键要等 Explorer 记下来才能写 IsPromoted。
            // 前 12 秒每 0.8 秒补一次注册与提升，成功后 PromoteIcon 自己降频，不会一直闪图标。
            var trayFix = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
            int trayFixTicks = 0;
            trayFix.Tick += (s, e) =>
            {
                trayFixTicks++;
                if (Tray != null) Tray.EnsureVisible();
                if (trayFixTicks >= 15) trayFix.Stop();
            };
            trayFix.Start();
            if (minimized) Tray.Toast(I18n.T("启点仍在后台运行"));
            else if (AppPaths.Portable && Tray.IsIconVisible)
                Tray.Toast(I18n.T("托盘图标已就绪；若看不到，请点任务栏的 ^ 展开隐藏图标"));
            StartWakeListener();
            _app.Run();
        }

        // ================= 单实例 / 唤醒 =================
        static void CreateWakeHandle()
        {
            try { _wake = new EventWaitHandle(false, EventResetMode.AutoReset, WakeName); }
            catch (Exception ex) { AppPaths.Log(ex, "创建唤醒事件"); }
            try { _quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, QuitName); }
            catch (Exception ex) { AppPaths.Log(ex, "创建退出事件"); }
        }

        /// <summary>把窗口实际尺寸与工作区一起写日志，验证最大化不再被任务栏盖住。</summary>
        static void LogMaxGeometry(Window win)
        {
            string line = "MAXPROBE state=" + win.WindowState
                + " actual=" + (int)Math.Round(win.ActualWidth) + "x" + (int)Math.Round(win.ActualHeight)
                + " lt=" + (int)Math.Round(win.Left) + "," + (int)Math.Round(win.Top);
            try
            {
                var scr = System.Windows.Forms.Screen.PrimaryScreen;
                line += " workArea=" + scr.WorkingArea.Width + "x" + scr.WorkingArea.Height
                     + " screen=" + scr.Bounds.Width + "x" + scr.Bounds.Height;
            }
            catch (Exception ex) { line += " workArea=? " + ex.Message; }
            AppPaths.Log(line);
            Console.WriteLine(line);
        }

        static bool AcquireSingle()
        {
            try
            {
                _mutex = new Mutex(false, MutexName);
                for (int i = 0; i < 40; i++)
                {
                    bool got = false;
                    try { got = _mutex.WaitOne(i == 0 ? 0 : 150); }
                    catch (AbandonedMutexException) { got = true; }
                    if (got) return true;
                }
                return false;
            }
            catch (Exception ex) { AppPaths.Log(ex, "单实例"); return true; }
        }

        static void SignalExisting()
        {
            try
            {
                using (var ev = EventWaitHandle.OpenExisting(WakeName)) ev.Set();
            }
            catch (Exception ex) { AppPaths.Log(ex, "唤醒已有实例"); }
        }

        /// <summary>请已经在跑的那个实例退出（提权接管用）。</summary>
        static void SignalQuitExisting()
        {
            try
            {
                using (var ev = EventWaitHandle.OpenExisting(QuitName)) ev.Set();
            }
            catch (Exception ex) { AppPaths.Log(ex, "通知已有实例退出"); }
        }

        static void StartWakeListener()
        {
            if (_wake == null) return;
            var t = new Thread(() =>
            {
                while (true)
                {
                    int idx;
                    try
                    {
                        if (_quitEvent != null) idx = WaitHandle.WaitAny(new WaitHandle[] { _wake, _quitEvent });
                        else { _wake.WaitOne(); idx = 0; }
                    }
                    catch { break; }
                    if (idx == 1)
                    {
                        try { if (_app != null) _app.Dispatcher.BeginInvoke(new Action(Quit)); } catch { }
                        break;
                    }
                    try { if (_app != null) _app.Dispatcher.BeginInvoke(new Action(ShowWindow)); } catch { }
                }
            });
            t.IsBackground = true;
            t.Name = "qidian-wake";
            t.Start();
        }

        [DllImport("user32.dll")] static extern bool ShowWindowNative(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);

        public static void ShowWindow()
        {
            if (_win == null) return;
            try
            {
                if (!_win.IsVisible) _win.Show();
                if (_win.WindowState == WindowState.Minimized) _win.WindowState = WindowState.Normal;
                _win.Activate();
                // 有些场景（前台锁、窗口在别的虚拟桌面）Activate 拿不到焦点：
                // 直接把窗口还原并置前，双击图标就一定看得见。
                try
                {
                    IntPtr h = new System.Windows.Interop.WindowInteropHelper(_win).Handle;
                    ShowWindowNative(h, 9 /* SW_RESTORE */);
                    SetForegroundWindow(h);
                }
                catch { }
                _win.Topmost = true;
                _win.Topmost = false;
            }
            catch (Exception ex) { AppPaths.Log(ex, "显示窗口"); }
        }

        // ================= 关闭 / 最小化 / 退出 =================
        static void OnClosing(object s, CancelEventArgs e)
        {
            if (_quitting) return;
            // v1.26.1：唯一决策点，三态由 Settings.CloseAction 决定；CloseToTray 只作兼容镜像。
            int act = Settings.Current.CloseAction;
            if (act == 0)
            {
                // 必须先取消关闭：ShowDialog() 会起一层消息循环，窗口不能先消失。
                e.Cancel = true;
                Dialogs.CloseChoice choice;
                try { choice = Dialogs.AskClose(_win); }
                catch (Exception ex) { AppPaths.Log(ex, "关闭询问窗"); return; }
                if (choice == null || choice.Cancelled) return;   // ✕ / 取消：既不退出也不隐藏
                if (choice.Remember)
                {
                    Settings.Current.CloseAction = choice.KeepTray ? 2 : 1;
                    Settings.Current.CloseToTray = choice.KeepTray;
                    Settings.Current.Save();
                }
                act = choice.KeepTray ? 2 : 1;
            }
            // 托盘没注册成功时绝不把窗口藏起来，兜底走彻底退出。
            if (act == 2 && Tray != null)
            {
                e.Cancel = true;
                try { _win.Hide(); } catch { }
                Tray.Toast(I18n.T("启点仍在后台运行"));
                return;
            }
            _quitting = true;
            if (_app == null) return;
            _app.Dispatcher.BeginInvoke(new Action(() => { try { _app.Shutdown(); } catch { } }));
        }

        static void OnStateChanged(object s, EventArgs e)
        {
            if (_win == null) return;
            if (_win.WindowState != WindowState.Minimized) return;
            if (!Settings.Current.MinimizeToTray || Tray == null) return;
            _win.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                try
                {
                    // 托盘图标没真正注册成功时绝不 Hide：否则任务栏与托盘同时消失，
                    // 用户只能重新双击 exe 才能唤醒，等于把运行中的程序藏了起来。
                    if (Tray == null || !Tray.IsIconVisible)
                    {
                        if (Tray != null) Tray.ReRegister(true);
                        if (Tray == null || !Tray.IsIconVisible)
                        {
                            AppPaths.Log("托盘图标不可用，保持标准最小化（任务栏图标保留）");
                            return;
                        }
                    }
                    _win.Hide();
                    _win.WindowState = WindowState.Normal;
                    Tray.Toast(I18n.T("已最小化到托盘"));
                }
                catch { }
            }));
        }

        /// <summary>标题栏关闭按钮走这里：按设置决定隐藏到托盘还是退出。</summary>
        public static void RequestClose()
        {
            if (_win == null) return;
            try { _win.Close(); } catch { }
        }

        public static void MinimizeSmart()
        {
            if (_win == null) return;
            try { _win.WindowState = WindowState.Minimized; } catch { }
        }

        /// <summary>打开窗口并直接落到设置页 / 日志页（托盘菜单用）。</summary>
        public static void ShowSettingsPage()
        {
            ShowWindow();
            if (_shell != null) _shell.ShowPage(1);
        }

        public static void ShowLogPage()
        {
            ShowWindow();
            if (_shell != null) _shell.ShowPage(3);
        }

        public static void ShowAboutPage()
        {
            ShowWindow();
            if (_shell != null) _shell.NavigateAboutTab(0);
        }

        /// <summary>托盘「打开数据目录」：与设置页 BtnDataDir 同链路，只开目录不亮出窗口。</summary>
        public static void ShowDataDir()
        {
            if (_shell != null) _shell.OpenDataDirFromTray();
        }

        /// <summary>托盘「打开系统设置」：固定系统启动应用页，只开系统界面不改注册表。</summary>
        public static void ShowSystemSettings()
        {
            if (_shell != null) _shell.OpenSystemEntryFromTray();
        }

        /// <summary>托盘「使用说明」：亮出窗口后直达关于页的使用说明子页签 TabFaq(1)。</summary>
        public static void ShowManual()
        {
            ShowWindow();
            if (_shell != null) _shell.NavigateAboutTab(1);
        }

        /// <summary>托盘「更新日志」：亮出窗口后直达关于页的更新日志子页签 TabLog(2)。</summary>
        public static void ShowChangelogPage()
        {
            ShowWindow();
            if (_shell != null) _shell.NavigateAboutTab(2);
        }

        /// <summary>
        /// 托盘「检查更新」：与设置页按钮相同的手动检查链路。
        /// v1.25.4 起不再 ShowWindow()：SetForegroundWindow + Topmost 抖动会抢前台，
        /// 使 StaysOpen 的 Popup 被 WPF 当成失活立刻关掉，与「菜单保持到结论」直接冲突。
        /// SetStatus / RenderUpdate 只写 TextBlock，窗口隐藏时同样生效。ShowWindow() 函数体未改。
        /// </summary>
        public static void ShowUpdateCheck()
        {
            if (_shell != null) _shell.CheckUpdateFromTray();
        }

        /// <summary>托盘「创建桌面快捷方式」：与设置页按钮同一方法，回显状态在窗口里可见。</summary>
        public static void ShowDesktopShortcut()
        {
            ShowWindow();
            if (_shell != null) _shell.CreateDesktopShortcut();
        }

        static void ToggleSelfStart()
        {
            bool on = !SelfStart.IsEnabled();
            SelfStart.SetEnabled(on);
            if (Tray != null) Tray.SyncAutoStart();
            if (_shell != null)
            {
                _shell.RefreshSettingsView();
                _shell.SetStatus(on ? I18n.T("开机自启") + " ✓" : I18n.T("开机自启") + " ✕");
            }
        }

        public static void Quit()
        {
            _quitting = true;
            long tQuit = Prof.Now;
            try { if (Tray != null) { Tray.Dispose(); Tray = null; } } catch { }
            try { if (_wake != null) { _wake.Dispose(); _wake = null; } } catch { }
            try { if (_mutex != null) { try { _mutex.ReleaseMutex(); } catch { } _mutex.Dispose(); _mutex = null; } } catch { }
            Prof.Span("退出·清理", tQuit);
            if (_app != null) { try { _app.Shutdown(); } catch { } }
        }

        /// <summary>以管理员身份重新拉起自己；成功返回 true（调用方随后退出当前实例）。</summary>
        public static bool RelaunchElevated(string extraArgs)
        {
            try
            {
                var psi = new ProcessStartInfo(AppPaths.ExePath);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WorkingDirectory = AppPaths.ExeDir;
                if (!string.IsNullOrEmpty(extraArgs)) psi.Arguments = extraArgs;
                Process.Start(psi);
                AppPaths.Log("提权启动 " + extraArgs);
                return true;
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode != 1223) AppPaths.Log(ex, "提权启动");
                return false;
            }
            catch (Exception ex) { AppPaths.Log(ex, "提权启动"); return false; }
        }

        /// <summary>改语言后原地重启（释放单实例锁再拉起新进程）。</summary>
        public static void Restart()
        {
            _quitting = true;
            try { if (Tray != null) { Tray.Dispose(); Tray = null; } } catch { }
            try { if (_wake != null) { _wake.Dispose(); _wake = null; } } catch { }
            try { if (_mutex != null) { try { _mutex.ReleaseMutex(); } catch { } _mutex.Dispose(); _mutex = null; } } catch { }
            try
            {
                var psi = new ProcessStartInfo(AppPaths.ExePath);
                psi.UseShellExecute = true;
                psi.WorkingDirectory = AppPaths.ExeDir;
                Process.Start(psi);
            }
            catch (Exception ex) { AppPaths.Log(ex, "重启"); }
            if (_app != null) { try { _app.Shutdown(); } catch { } }
        }

        // ================= 杂项 =================
        static void RunById(string id)
        {
            var items = Scanner.Scan(null).Items;
            foreach (var e in items)
            {
                if (e.Id != id) continue;
                // 脚本交给对应宿主启动（.ps1 直接点了只会进记事本）
                Process.Start(Cmd.LaunchInfo(e.Command, e.WorkDir, false));
                return;
            }
            AppPaths.Log("未找到启动项 id=" + id);
        }

        static string LoadXaml()
        {
            var asm = typeof(App).Assembly;
            using (var s = asm.GetManifestResourceStream("MainWindow.xaml"))
            {
                if (s == null) throw new Exception("缺少界面资源 MainWindow.xaml");
                using (var r = new StreamReader(s, Encoding.UTF8))
                    return r.ReadToEnd();
            }
        }

        public static void RenderToFile(Window win, string path)
        {
            var el = win.Content as FrameworkElement;
            if (el == null) throw new Exception("窗口没有内容");
            win.UpdateLayout();
            el.UpdateLayout();
            int w = (int)Math.Round(el.ActualWidth), h = (int)Math.Round(el.ActualHeight);
            if (w < 10 || h < 10) throw new Exception("窗口尺寸异常 " + w + "x" + h);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var bg = new System.Windows.Media.DrawingVisual();
            using (var dc = bg.RenderOpen())
                dc.DrawRectangle(Theme.Bg, null, new Rect(0, 0, w, h));
            rtb.Render(bg);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
        }

        public static bool Has(string[] a, string name)
        {
            foreach (var s in a) if (string.Equals(s, name, StringComparison.OrdinalIgnoreCase) || s.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string Value(string[] a, string name)
        {
            foreach (var s in a)
            {
                if (s.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase)) return s.Substring(name.Length + 1);
                if (string.Equals(s, name, StringComparison.OrdinalIgnoreCase)) return "";
            }
            return null;
        }
    }

    /// <summary>系统托盘图标 + 自绘右键菜单（WinForms 自带菜单不跟主题，这里整块重画）。</summary>
    public class TrayHost : IDisposable
    {
        // WinForms 的 NotifyIcon 在本程序（WindowStyle=None + WindowChrome + WPF Dispatcher）里
        // 会把 Visible 报成 true，但外壳托盘始终收不到图标。改成自己调 Shell_NotifyIcon，
        // 用主窗口 HWND 收回调，NIM_ADD / NIM_DELETE 全在自己手里。
        System.Drawing.Icon _icon;   // 必须保住引用，否则 hIcon 句柄会被 GC 释放
        IntPtr _hIcon;
        IntPtr _hwnd;
        System.Windows.Controls.ContextMenu _menu;
        System.Threading.Timer _dismissWatch;
        System.Windows.Interop.HwndSource _popupSource;
        IntPtr _mouseHook, _keyHook;
        LowLevelMouseProc _mouseProc, _keyProc;
        readonly Action _open, _settings, _log, _rescan, _auto, _quit, _checkUpdate, _about, _deskShortcut;
        readonly Action _openDataDir, _openSysSettings, _openManual, _changelog;

        // 托盘状态列：只收 statusHost 行（当前只有「检查更新」），其余行仍按 ✓ / Hidden 渲染。
        readonly List<TextBlock> _statusCells = new List<TextBlock>();
        int _appliedRev = -1, _lastRev = -1;
        // TickCount 差值比较，防回绕；只在「检查更新」被点击后的保持窗口内非 0。
        volatile int _menuOpenedAt, _holdUntil, _menuDeadline, _terminalShownAt;

        const int NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
        const int NIF_MESSAGE = 0x01, NIF_ICON = 0x02, NIF_TIP = 0x04, NIF_INFO = 0x10;
        const int NIIF_INFO = 0x01;
        delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint threadId);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        static extern IntPtr GetModuleHandle(string name);
        const int WH_MOUSE_LL = 14, WH_KEYBOARD_LL = 13;

        const int WM_TRAY = 0x8001;          // WM_APP + 1：托盘回调消息
        const int WM_DISMISS = 0x8007;       // WM_APP + 7：外部收起路径专用（点菜单外面 / Esc）
        const int WM_REFRESH = 0x8008;       // WM_APP + 8：线程池请求只读刷新状态列（不改 IsOpen / _menuRect / 钩子）
        const int WM_TIMEOUT = 0x8009;       // WM_APP + 9：检查卡住 / 超时，把状态列推成失败终态（不收起菜单）
        const int WM_LBUTTONDBLCLK = 0x0203;
        const int WM_RBUTTONUP = 0x0205;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public int uFlags;
            public int uCallbackMessage;
            public IntPtr hIcon;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public int dwState;
            public int dwStateMask;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public int uVersion;             // 与 uTimeout 共用；NIF_INFO 时是超时毫秒
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public int dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        static extern bool Shell_NotifyIcon(int dwMessage, ref NOTIFYICONDATA lpData);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct CursorPoint { public int X; public int Y; }

        // 只读按键与光标状态，绝不接管输入：全局低级钩子会把每一个鼠标事件串行送进本进程，
        // 本进程一忙或者正在退出，整台机器的指针就会顿住——这里之前就是「启动/退出时鼠标卡一下」的来源。
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetCursorPos(out CursorPoint p);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);


        const int VK_LBUTTON = 0x01;
        const int VK_RBUTTON = 0x02;
        const int VK_ESCAPE = 0x1B;

        bool _watchPrimed;
        int _primedAt;
        Rect _menuRect;
        // 托盘图标常驻保障：WinForms 的 Visible 只是内部状态，外壳把图标吞掉后它仍是 true，
        // 所以必须能强制 NIM_DELETE + NIM_ADD 重新注册，而不是只检查属性。
        bool _iconRegistered;
        int _reRegCount;
        DateTime _lastReg = DateTime.MinValue;
        uint _taskbarCreatedMsg;
        System.Windows.Interop.HwndSource _hookSource;

        /// <summary>
        /// 收起菜单靠 60 ms 轮询，不装 SetWindowsHookEx。
        /// 全局低级钩子（WH_MOUSE_LL / WH_KEYBOARD_LL）会把系统里每一个鼠标键盘事件先同步投给本进程，
        /// 本进程一忙（扫描、布局）或者正在退出，整台机器的指针就会顿住——之前「启动/退出时鼠标卡一下」就是它。
        /// 这里只用 GetAsyncKeyState / GetCursorPos 看状态，输入链路完全不经过我们。
        /// </summary>
        void InstallDismissHook(ContextMenu cm)
        {
            RemoveDismissHook();
            EnsureDismissHwnd();
            try
            {
                // v1.25.6：_menuRect 由 PlaceMenu 用绝对 DIP 坐标直接算出（设备像素），
                // 此处只在确实没算出来时才退回同步测量，绝不让滞后布局覆盖正确矩形。
                if (_menuRect.Width < 4) MeasureMenu(cm);
                _watchPrimed = false;
                _primedAt = Environment.TickCount;
                // 开菜单瞬间 Current 已经是当下结论，别再补一次无意义的 WM_REFRESH。
                _lastRev = UpdateStateHub.Current.Revision;
                // 主路径：把 Win32 钩子挂到 Popup 自己的 HWND。StaysOpen 的 Popup 会捕获鼠标，
                // 点菜单外面的 WM_LBUTTONDOWN 一定送到这个窗口；ComponentDispatcher 的线程消息
                // 事件只收得到 WPF 内部注册消息，收不到它。
                _popupSource = System.Windows.PresentationSource.FromVisual(cm) as System.Windows.Interop.HwndSource;
                if (_popupSource != null) _popupSource.AddHook(PopupWndProc);
                // 兜底：线程池定时器不依赖 WPF 的 DispatcherFrame —— Popup 嵌套循环会让
                // DispatcherTimer 完全不 Tick，这正是「点空白处菜单不消失」的根因。
                // 只在菜单打开期间挂 WH_MOUSE_LL：回调仅做一次坐标判断与 PostMessage，
                // 不做扫描 / 布局，不会像早期实现那样拖住整台机器的指针。
                _mouseProc = MouseHookProc;
                _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, GetModuleHandle(null), 0);
                _keyProc = KeyHookProc;
                _keyHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyProc, GetModuleHandle(null), 0);
                _dismissWatch = new System.Threading.Timer(delegate { PollDismiss(); }, null, 60, 60);
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘菜单收起钩子"); cm.StaysOpen = false; }
        }

        /// <summary>确保有一个能收 WM_DISMISS 的宿主 HWND；探针等不注册托盘图标的场景也要能用。</summary>
        void EnsureDismissHwnd()
        {
            if (_hwnd != IntPtr.Zero && _hookSource != null) return;
            try
            {
                var win = System.Windows.Application.Current.MainWindow;
                if (win == null) return;
                IntPtr h = new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
                if (h == IntPtr.Zero) return;
                _hwnd = h;
                _hookSource = System.Windows.Interop.HwndSource.FromHwnd(h);
                if (_hookSource != null) _hookSource.AddHook(TrayWndProc);
            }
            catch { }
        }

        IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _menu != null)
            {
                int m = wParam.ToInt32();
                if (m == WM_LBUTTONDOWN || m == WM_RBUTTONDOWN || m == WM_NCLBUTTONDOWN || m == WM_NCRBUTTONDOWN)
                {
                    CursorPoint cp;
                    if (GetCursorPos(out cp) && !_menuRect.Contains(new Point(cp.X, cp.Y)))
                    {
                        // WH_MOUSE_LL 回调在安装钩子的线程（UI 线程）上下文执行，
                        // 可以直接改 IsOpen；任何 PostMessage / BeginInvoke 都会被 Popup 的
                        // 嵌套 DispatcherFrame 压在队列里，表现为「点了不消失」。
                        // 只置 IsOpen，清理由 Closed 事件做，避免在钩子回调栈里卸钩子。
                        var cm = _menu;
                        if (cm != null)
                        {
                            try { cm.Dispatcher.Invoke(new Action(delegate { if (_menu == cm) cm.IsOpen = false; })); } catch { }
                            // StaysOpen 的 Popup 关掉时不一定发 Closed，自己清状态；
                            // 卸钩子放到下一个 Dispatcher 周期，避免在钩子回调栈里 UnhookWindowsHookEx。
                            if (_menu == cm) _menu = null;
                            try { cm.Dispatcher.BeginInvoke(new Action(RemoveDismissHook)); } catch { }
                        }
                    }
                }
            }
            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        IntPtr KeyHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _menu != null && wParam.ToInt32() == WM_KEYDOWN)
            {
                int vk = System.Runtime.InteropServices.Marshal.ReadInt32(lParam);
                if (vk == VK_ESCAPE)
                {
                    var cm = _menu;
                    if (cm != null)
                    {
                        try { cm.Dispatcher.Invoke(new Action(delegate { if (_menu == cm) cm.IsOpen = false; })); } catch { }
                        if (_menu == cm) _menu = null;
                        try { cm.Dispatcher.BeginInvoke(new Action(RemoveDismissHook)); } catch { }
                    }
                }
            }
            return CallNextHookEx(_keyHook, nCode, wParam, lParam);
        }

        void MeasureMenu(ContextMenu cm)
        {
            try
            {
                Point o = cm.PointToScreen(new Point(0, 0));
                Point e = cm.PointToScreen(new Point(cm.ActualWidth, cm.ActualHeight));
                _menuRect = new Rect(o, e);   // 两个点都是设备像素，避免高 DPI 下宽高按 DIP 算偏小
            }
            catch { }
        }

        void RemoveDismissHook()
        {
            try { if (_popupSource != null) _popupSource.RemoveHook(PopupWndProc); } catch { }
            _popupSource = null;
            try { if (_mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; } } catch { }
            try { if (_keyHook != IntPtr.Zero) { UnhookWindowsHookEx(_keyHook); _keyHook = IntPtr.Zero; } } catch { }
            _mouseProc = null; _keyProc = null;
            try { if (_dismissWatch != null) { _dismissWatch.Dispose(); _dismissWatch = null; } } catch { }
            _watchPrimed = false;
        }

        const int WM_LBUTTONDOWN = 0x0201, WM_RBUTTONDOWN = 0x0204;
        const int WM_NCLBUTTONDOWN = 0x00A1, WM_NCRBUTTONDOWN = 0x00A4;
        const int WM_KEYDOWN = 0x0100;
        const int WM_CANCELMODE = 0x001F, WM_CAPTURECHANGED = 0x0215;

        IntPtr PopupWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (_menu == null) return IntPtr.Zero;
            try
            {
                if (msg == WM_KEYDOWN && wParam.ToInt32() == VK_ESCAPE) { CloseMenu(); return IntPtr.Zero; }
                // StaysOpen 的 Popup 在点菜单外面时会释放鼠标捕获并发 WM_CANCELMODE，
                // 但因为 StaysOpen 它自己不会关：这正是「点空白处不消失」的最终落点。
                // 用 PostMessage 收起，避免在 WndProc 调用栈里直接改 hook 链。
                if (msg == WM_CANCELMODE) { CloseMenu(); return IntPtr.Zero; }
                if (msg == WM_CAPTURECHANGED && _watchPrimed)
                {
                    CursorPoint cp;
                    if (GetCursorPos(out cp) && !_menuRect.Contains(new Point(cp.X, cp.Y))) CloseMenu();
                    return IntPtr.Zero;
                }
                if (msg != WM_LBUTTONDOWN && msg != WM_RBUTTONDOWN && msg != WM_NCLBUTTONDOWN && msg != WM_NCRBUTTONDOWN) return IntPtr.Zero;
                CursorPoint cp2;
                if (GetCursorPos(out cp2) && !_menuRect.Contains(new Point(cp2.X, cp2.Y))) CloseMenu();
            }
            catch { }
            return IntPtr.Zero;
        }

        /// <summary>线程池里只看物理键状态与光标位置，UI 操作一律贴回 Dispatcher。</summary>
        void PollDismiss()
        {
            try
            {
                if (_menu == null) return;
                if (!_watchPrimed)
                {
                    bool down = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0 || (GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0;
                    if (down && Environment.TickCount - _primedAt < 400) return;
                    _watchPrimed = true;
                }
                int esc = GetAsyncKeyState(VK_ESCAPE) & 0x8001;
                int lb = GetAsyncKeyState(VK_LBUTTON) & 0x8001;
                int rb = GetAsyncKeyState(VK_RBUTTON) & 0x8001;
                if (esc != 0) { UiCloseMenu(); return; }
                if (lb == 0 && rb == 0) { PollRefreshAndHold(); return; }
                CursorPoint cp;
                if (GetCursorPos(out cp) && !_menuRect.Contains(new Point(cp.X, cp.Y))) { UiCloseMenu(); return; }
                PollRefreshAndHold();
            }
            catch { }
        }

        /// <summary>
        /// 线程池边界：只读 int / Revision 等值类型并 PostMessage，绝不碰任何 DependencyObject。
        /// 012：兜底慢路径 WM_REFRESH 状态刷新轮询照常保留；_menuDeadline 的用途由
        /// 「投 WM_DISMISS 收起」改为「投 WM_TIMEOUT 推失败终态」；原「终态显示 600ms 后收起」
        /// 判定彻底移除。菜单不再自动消失，成功与失败都只靠点菜单外面 / Esc 收起。
        /// </summary>
        void PollRefreshAndHold()
        {
            int rev = UpdateStateHub.Current.Revision;
            if (rev != _lastRev)
            {
                _lastRev = rev;
                try { PostMessage(_hwnd, WM_REFRESH, IntPtr.Zero, IntPtr.Zero); } catch { }
            }
            if (_menuDeadline == 0) return;
            int now = Environment.TickCount;
            int age = now - _menuOpenedAt;
            if (age >= _menuDeadline && age >= _holdUntil)
            {
                _menuDeadline = 0;   // 只投一次，避免连发 WM_TIMEOUT
                try { PostMessage(_hwnd, WM_TIMEOUT, IntPtr.Zero, IntPtr.Zero); } catch { }
            }
        }

        /// <summary>Changed 快路径：必须同调用栈、绝不 BeginInvoke（实测嵌套帧会压住近 2 秒）。</summary>
        void OnUpdateStateChanged()
        {
            if (_menu == null) return;
            try
            {
                var app = System.Windows.Application.Current;
                if (app == null || !app.Dispatcher.CheckAccess()) return;
                RefreshStatus(UpdateStateHub.Current);
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘状态快路径"); }
        }

        /// <summary>收集 statusHost 行的状态列；ShowMenu 在 IsOpen=true 之前调用。</summary>
        void CollectStatusCells(ContextMenu cm)
        {
            _statusCells.Clear();
            foreach (object it in cm.Items)
            {
                var mi = it as MenuItem;
                if (mi == null) continue;
                var cell = mi.Tag as TextBlock;
                if (cell != null) _statusCells.Add(cell);
            }
        }

        /// <summary>
        /// 状态文字 + 可选 ✓ 的统一渲染点；文字列绝不裁切，状态列超宽只裁自身并留 ToolTip 全文。
        /// 012：forcedText/forcedBrush 是失败终态的同一条渲染路径，成功态与失败态共用本方法，
        /// 不开特殊通道、不投 WM_DISMISS；失败终态只显示结果文字，不加重试按钮。
        /// </summary>
        void SetStatusCell(TextBlock cell, UpdateSnapshot s, bool? check,
                           string forcedText = null, SolidColorBrush forcedBrush = null)
        {
            if (cell == null) return;
            bool host = cell.Tag is bool && (bool)cell.Tag;
            string text = "";
            bool visible = false;
            SolidColorBrush brush = Theme.TextMuted;
            string tip = null;
            if (forcedText != null)
            {
                text = forcedText;
                visible = true;
                brush = forcedBrush ?? Theme.TextMuted;
                tip = forcedText;
            }
            else if (host && s != null)
            {
                tip = s.Detail + " · " + I18n.T("上次检查") + "：" + s.LastCheck;
                if (!string.IsNullOrEmpty(s.ShortText))
                {
                    text = s.ShortText;
                    visible = true;
                    brush = Shell.ToneBrush(s.Tone);
                }
                // 接口预留：未来某行既要状态又要勾选时按 ✓ 前缀拼接。
                if (check.HasValue && check.Value) { text = "✓ " + text; visible = true; }
            }
            else if (check.HasValue && check.Value)
            {
                text = "✓";
                visible = true;
                brush = Theme.Accent;
            }
            cell.Text = text;
            cell.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
            cell.Foreground = brush;
            cell.ToolTip = tip;
        }

        /// <summary>
        /// 012 失败终态：超时后状态列显示「检查失败」，复用既有词条（_de 已齐，零新增文案）。
        /// 与成功终态的关闭逻辑完全一致 —— 不投 WM_DISMISS、不自动收起，只靠外部钩子收起。
        /// </summary>
        void FailTerminal()
        {
            if (_menu == null) return;
            if (_terminalShownAt != 0) return;   // 已经出过结论（成功或失败）就不覆盖
            _terminalShownAt = Environment.TickCount;
            foreach (var cell in _statusCells)
                SetStatusCell(cell, null, null, I18n.T("检查失败"), Theme.RiskHigh);
        }

        /// <summary>幂等：两条刷新通道最终都落到这里，按 Revision 去重；终态记下首次显示时刻。</summary>
        void RefreshStatus(UpdateSnapshot s)
        {
            if (s == null || s.Revision <= _appliedRev) return;
            _appliedRev = s.Revision;
            _lastRev = s.Revision;
            foreach (var cell in _statusCells) SetStatusCell(cell, s, null);
            bool terminal = !s.Busy && s.Phase != UpdatePhase.Idle;
            if (terminal)
            {
                if (_terminalShownAt == 0) _terminalShownAt = Environment.TickCount;
            }
            else _terminalShownAt = 0;
        }

        /// <summary>
        /// 线程池里不能直接碰 IsOpen（DependencyObject 属于 UI 线程），而 Dispatcher.BeginInvoke
        /// 会被 Popup 的嵌套 DispatcherFrame 压住（实测延迟近 2 秒）。改成往托盘宿主 HWND
        /// 投递一条自定义消息：WndProc 由消息循环直接调用，不走 Dispatcher 队列，立刻生效。
        /// </summary>
        void UiCloseMenu()
        {
            if (_menu == null) return;
            try { PostMessage(_hwnd, WM_DISMISS, IntPtr.Zero, IntPtr.Zero); } catch { }
        }

        void DismissTick()
        {
            try
            {
                if (_menu == null) { RemoveDismissHook(); return; }
                if (!_watchPrimed)
                {
                    if (Environment.TickCount - _primedAt > 400) _watchPrimed = true;
                    return;
                }
                if ((GetAsyncKeyState(VK_ESCAPE) & 0x8000) != 0) { CloseMenu(); return; }
                bool lb = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
                bool rb = (GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0;
                if (!lb && !rb) return;
                CursorPoint cp;
                if (!GetCursorPos(out cp)) return;
                if (!_menuRect.Contains(new Point(cp.X, cp.Y))) CloseMenu();
            }
            catch { }
        }

        public TrayHost(Action open, Action openSettings, Action openLog, Action rescan, Action toggleAuto, Action quit,
            Action checkUpdate, Action about, Action deskShortcut,
            Action openDataDir, Action openSysSettings, Action openManual, Action changelog)
        {
            _open = open; _settings = openSettings; _log = openLog;
            _rescan = rescan; _auto = toggleAuto; _quit = quit;
            _checkUpdate = checkUpdate; _about = about; _deskShortcut = deskShortcut;
            _openDataDir = openDataDir; _openSysSettings = openSysSettings; _openManual = openManual;
            _changelog = changelog;

            // 快路径：Shell.RenderUpdate() → Publish → Changed 同步派发（只在 UI 线程直接刷新）。
            UpdateStateHub.Changed += OnUpdateStateChanged;

            // 托盘图标安装版 / 便携版走的是同一套代码：QiDian.portable 只改数据目录，不关托盘。
            try { _icon = LoadAppIcon(); }
            catch (Exception ex) { AppPaths.Log(ex, "托盘图标加载"); }
            if (_icon == null) _icon = System.Drawing.SystemIcons.Application;
            try { _hIcon = _icon.Handle; } catch { _hIcon = IntPtr.Zero; }
            // 不在这里注册：NIM_ADD 必须带本进程的有效 HWND，InstallTaskbarHook 里一并完成。
        }

        NOTIFYICONDATA Base()
        {
            var d = new NOTIFYICONDATA();
            d.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NOTIFYICONDATA));
            d.hWnd = _hwnd;
            d.uID = 9901;
            d.uCallbackMessage = WM_TRAY;
            d.hIcon = _hIcon;
            d.szTip = "启点 · 启动管理器";
            return d;
        }

        void RemoveIcon()
        {
            try { var d = Base(); Shell_NotifyIcon(NIM_DELETE, ref d); } catch { }
        }

        /// <summary>真正向外壳注册图标：先 NIM_DELETE 再 NIM_ADD，返回值与错误码都记进日志。</summary>
        public void ReRegister(bool force)
        {
            if (!force && _iconRegistered) return;
            if (_hwnd == IntPtr.Zero) return;
            try
            {
                RemoveIcon();
                var d = Base();
                d.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
                bool ok = Shell_NotifyIcon(NIM_ADD, ref d);
                _iconRegistered = ok;
                _lastReg = DateTime.Now;
                _reRegCount++;
                if (!ok)
                    AppPaths.Log("托盘图标 NIM_ADD 失败 err=" + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                else if (_reRegCount <= 3 || force)
                    AppPaths.Log("托盘图标重新注册 #" + _reRegCount + (force ? "（强制）" : "") +
                        " 形态=" + (AppPaths.Portable ? "便携版" : "安装版") +
                        " cbSize=" + d.cbSize + " hwnd=" + _hwnd + " hIcon=" + _hIcon +
                        " iconSize=" + (_icon == null ? "null" : _icon.Width + "x" + _icon.Height));
                if (_reRegCount == 1 && ok)
                    AppPaths.Log("托盘图标已创建（" + (AppPaths.Portable ? "便携版" : "安装版") + "），数据目录 " + AppPaths.DataDir);
                if (ok) PromoteIcon();
            }
            catch (Exception ex)
            {
                _iconRegistered = false;
                AppPaths.Log(ex, "托盘图标重新注册");
            }
        }

        /// <summary>托盘图标是否确实注册过。Hide 窗口之前必须用它兜底，避免程序彻底看不见。</summary>
        public bool IsIconVisible { get { return _iconRegistered; } }

        bool _promoting;
        bool _promoteDone;
        DateTime _lastPromote = DateTime.MinValue;

        /// <summary>
        /// Windows 11 外壳按 exe 完整路径在 HKCU\Control Panel\NotifyIconSettings 记 IsPromoted，
        /// 新路径默认 0（图标被收进 ^ 隐藏面板）。这里把「仅属于自己路径」的键改成 1，
        /// 再重注册一次让外壳重读缓存；Win7/10 没有这个键时静默跳过。不需要用户手动点开关。
        /// </summary>
        public void PromoteIcon()
        {
            if (_promoting) return;
            // 新解压目录首次启动时，Explorer 还没为这条 exe 路径生成 NotifyIconSettings 缓存键，
            // 匹配不到就写不了 IsPromoted。成功之前密集重试（约 1 秒一次），成功后降为 30 秒复查，
            // 避免「第一次打开没托盘、重启软件才出现」。
            double gap = _promoteDone ? 30 : 1.0;
            if ((DateTime.Now - _lastPromote).TotalSeconds < gap) return;
            _promoting = true;
            _lastPromote = DateTime.Now;
            try
            {
                int matched = 0, changed = 0;
                using (var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
                {
                    if (root == null) return;
                    foreach (string name in root.GetSubKeyNames())
                    {
                        try
                        {
                            using (var k = root.OpenSubKey(name, true))
                            {
                                if (k == null) continue;
                                string p = k.GetValue("ExecutablePath") as string;
                                if (string.IsNullOrEmpty(p)) continue;
                                if (!string.Equals(p.Trim(), AppPaths.ExePath, StringComparison.OrdinalIgnoreCase)) continue;
                                matched++;
                                object v = k.GetValue("IsPromoted");
                                int cur = v == null ? 0 : Convert.ToInt32(v);
                                if (cur != 1)
                                {
                                    k.SetValue("IsPromoted", 1, Microsoft.Win32.RegistryValueKind.DWord);
                                    changed++;
                                }
                            }
                        }
                        catch { }
                    }
                }
                if (changed > 0)
                {
                    AppPaths.Log("托盘图标已自动提升：匹配 " + matched + " 个外壳缓存键，写入 IsPromoted=1 共 " + changed + " 处");
                    _promoteDone = true;
                    ReRegister(true);
                }
                else if (matched > 0)
                {
                    // 外壳键已存在且本来就是 1：提升链路已完成，不必再重复写。
                    _promoteDone = true;
                }
                else if (_reRegCount <= 14)
                {
                    // 缓存键还没建：重注册一次促使外壳刷新，随后由启动兜底定时器继续重试。
                    AppPaths.Log("托盘策略缓存尚无本程序条目，等待外壳创建后重试（第 " + _reRegCount + " 次注册）");
                    ReRegister(true);
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘图标自动提升"); }
            finally { _promoting = false; }
        }

        /// <summary>
        /// 保证图标常在：异常时立即重建；正常状态下每隔 20 秒借窗口事件补一次注册，
        /// 覆盖 Explorer 重启或外壳静默吞掉图标的情况，又不会频繁闪图标。
        /// </summary>
        public void EnsureVisible()
        {
            PromoteIcon();
            if (!IsIconVisible) { ReRegister(true); return; }
            if ((DateTime.Now - _lastReg).TotalSeconds >= 20) ReRegister(true);
        }

        /// <summary>监听 Explorer 重启后广播的 TaskbarCreated，重建托盘图标。</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint RegisterWindowMessage(string lpString);

        public void InstallTaskbarHook(Window win)
        {
            try
            {
                _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
                _hwnd = hwnd;
                // 主窗口只负责收 TaskbarCreated 广播（发给所有顶层窗口）。
                _hookSource = System.Windows.Interop.HwndSource.FromHwnd(hwnd);
                if (_hookSource != null) _hookSource.AddHook(TrayWndProc);

                // 回调窗口就用主窗口 HWND：实测 NIM_ADD 一直成功、消息能正常进 HwndSource hook。
                // 额外造隐藏窗口反而会在部分路径上被外壳拒绝（err=5），没有必要。
                ReRegister(true);
                AppPaths.Log("托盘消息钩子已挂载 TaskbarCreated=" + _taskbarCreatedMsg + " hwnd=" + _hwnd);
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘消息钩子"); }
        }

        IntPtr TrayWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // 纯读消息：不改 IsOpen、不改 _menuRect、不卸/装钩子、不抢前台焦点。
            if (msg == WM_REFRESH)
            {
                if (_menu != null) RefreshStatus(UpdateStateHub.Current);
                return IntPtr.Zero;
            }
            if (msg == WM_DISMISS) { CloseMenu(); return IntPtr.Zero; }
            if (msg == WM_TIMEOUT) { FailTerminal(); return IntPtr.Zero; }
            if (msg == WM_TRAY)
            {
                int ev = (int)(lParam.ToInt64() & 0xFFFF);
                if (ev == WM_LBUTTONDBLCLK) { try { _open(); } catch { } }
                else if (ev == WM_RBUTTONUP) { try { ShowMenu(); } catch { } }
                return IntPtr.Zero;
            }
            // StaysOpen 的 Popup 会把鼠标逻辑捕获到主窗口：点菜单外面的 WM_LBUTTONDOWN
            // 送到这个 HWND，而不是 Popup 自己的窗口。WndProc 由消息循环直接调用，
            // 不受 Dispatcher 队列 / 嵌套 DispatcherFrame 影响，收起是即时的。
            if (_menu != null)
            {
                if (msg == WM_KEYDOWN && wParam.ToInt32() == VK_ESCAPE) { CloseMenu(); return IntPtr.Zero; }
                if (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN || msg == WM_NCLBUTTONDOWN || msg == WM_NCRBUTTONDOWN)
                {
                    CursorPoint cp;
                    if (GetCursorPos(out cp) && !_menuRect.Contains(new Point(cp.X, cp.Y)))
                    { CloseMenu(); return IntPtr.Zero; }
                }
            }
            if (_taskbarCreatedMsg != 0 && msg == (int)_taskbarCreatedMsg)
            {
                AppPaths.Log("检测到任务栏重建，重新注册托盘图标");
                ReRegister(true);
            }
            return IntPtr.Zero;
        }

        /// <summary>每次弹出前重建：勾选状态永远是当下真实的，不和设置页打架。</summary>
        void ShowMenu()
        {
            try
            {
                CloseMenu();
                var cm = new ContextMenu();
                var win = System.Windows.Application.Current.MainWindow;
                var mstyle = win != null ? win.TryFindResource("MenuStyle") as Style : null;
                if (mstyle != null) cm.Style = mstyle;
                cm.Background = Theme.Card;
                cm.BorderBrush = Theme.Border;
                cm.FontFamily = Theme.FontUI;
                // 不用 MousePoint：WPF 弹层在「手动 IsOpen + StaysOpen」下取不到可靠的鼠标基准，
                // 菜单会固定在第一次的位置。改成 Absolute，由 PlaceMenu 把 GetCursorPos 的
                // 物理坐标换算成 DIP 后写绝对偏移，右键落在哪儿菜单就出现在哪儿。
                cm.Placement = PlacementMode.Absolute;
                // 托盘菜单没有真正的“菜单宿主”窗口，WPF 默认那套失活/捕获逻辑会让它刚弹出就自己关掉，
                // 所以改成常开：关不关由我们决定（选项点击、外面按下、Esc、再次右键）。
                // 常开：弹出时不抢前台（抢了前台 WPF 会立刻把它自己关掉），收不收由下面三个入口决定——
                // 选项点击、全局鼠标钩子点到菜单外、全局键盘钩子按 Esc。
                cm.StaysOpen = true;
                cm.Items.Add(Item("打开启点", _open, true, null));
                cm.Items.Add(Item("重新扫描", _rescan, false, null));
                cm.Items.Add(Sep());
                cm.Items.Add(Item("开机自动启动", _auto, false, SelfStart.IsEnabled()));
                cm.Items.Add(Sep());
                cm.Items.Add(Item("检查更新", _checkUpdate, false, null, true, true));
                cm.Items.Add(Item("创建桌面快捷方式", _deskShortcut, false, null));
                cm.Items.Add(Sep());
                cm.Items.Add(Item("打开数据目录", _openDataDir, false, null));
                cm.Items.Add(Item("打开系统设置", _openSysSettings, false, null));
                cm.Items.Add(Sep());
                cm.Items.Add(Item("设置…", _settings, false, null));
                cm.Items.Add(Item("操作日志", _log, false, null));
                cm.Items.Add(Item("项目信息", _about, false, null));
                cm.Items.Add(Item("使用说明", _openManual, false, null));
                cm.Items.Add(Item("更新日志", _changelog, false, null));
                cm.Items.Add(Sep());
                cm.Items.Add(Item("退出启点", _quit, false, null));
                cm.Opened += (s, e) =>
                {
                    PlaceMenu(cm);
                    // 这里千万别 SetForegroundWindow / Keyboard.Focus：托盘菜单的 popup 一旦被激活，
                    // WPF 会当成“菜单失活”立刻关掉它（实测 Opened 后紧接着就是 Closed）。
                    // 收起改由全局钩子负责，见 InstallDismissHook。
                    InstallDismissHook(cm);
                };
                cm.PreviewKeyDown += (s, e) =>
                {
                    if (e.Key == System.Windows.Input.Key.Escape) { CloseMenu(); e.Handled = true; }
                };
                cm.Closed += (s, e) => { RemoveDismissHook(); if (_menu == cm) _menu = null; };
                _menu = cm;
                // 右键弹出瞬间状态列就是当下真实结论（US4）：先收状态列再按 Revision 幂等刷新。
                CollectStatusCells(cm);
                RefreshStatus(UpdateStateHub.Current);
                cm.IsOpen = true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘菜单"); }
        }

        void CloseMenu()
        {
            // 只追加清理：不动原有 IsOpen=false / _menu=null / RemoveDismissHook 的顺序与语义。
            _statusCells.Clear();
            _appliedRev = -1;
            _lastRev = -1;
            _menuOpenedAt = _holdUntil = _terminalShownAt = _menuDeadline = 0;
            try { if (_menu != null) { _menu.IsOpen = false; _menu = null; } } catch { }
            RemoveDismissHook();   // 任何一条收起路径都先把轮询停掉，退出时不留后台定时器
        }

        /// <summary>
        /// Absolute 模式下 HorizontalOffset/VerticalOffset 就是屏幕左上角起的 DIP 绝对坐标。
        /// 每次右键都重新取光标位置并按工作区收边，菜单才会跟着鼠标，且不会掉到任务栏下面。
        /// </summary>
        void PlaceMenu(ContextMenu cm)
        {
            try
            {
                double w = cm.ActualWidth, h = cm.ActualHeight;
                if (w < 4 || h < 4) return;
                // 不用 VisualTreeHelper.GetDpi（.NET 4.6.2+ 才有），改用 4.0 已有的
                // CompositionTarget.TransformToDevice，保住 Win7 SP1 + .NET 4.x 兼容底线。
                double k = 1.0;
                var win = System.Windows.Application.Current.MainWindow;
                if (win != null)
                {
                    var ps = System.Windows.PresentationSource.FromVisual(win);
                    if (ps != null && ps.CompositionTarget != null && ps.CompositionTarget.TransformToDevice.M11 > 0)
                        k = ps.CompositionTarget.TransformToDevice.M11;
                }
                CursorPoint cp;
                if (!GetCursorPos(out cp)) return;
                double cx = cp.X / k, cy = cp.Y / k;          // 物理像素 → DIP
                var wa = SystemParameters.WorkArea;             // WPF 系统参数本身就是 DIP
                double x = cx + 10;
                double y = cy - h - 10;                          // 默认落在指针上方（托盘区常见）
                if (cy < wa.Top + wa.Height / 2) y = cy + 10;   // 屏幕上半部分就往下弹
                if (x + w > wa.Right - 8) x = wa.Right - w - 8;
                if (x < wa.Left + 8) x = wa.Left + 8;
                if (y < wa.Top + 8) y = wa.Top + 8;
                if (y + h > wa.Bottom - 8) y = wa.Bottom - h - 8;
                cm.HorizontalOffset = x;
                cm.VerticalOffset = y;
                // v1.25.6：Absolute 模式下 offset 就是屏幕左上角起的 DIP 绝对坐标，
                // 这里直接用同一组值换算成设备像素写 _menuRect。原先靠 InstallDismissHook
                // → MeasureMenu 的 PointToScreen 同步测量，在 offset 尚未被 Popup 布局应用时
                // 会读到旧位置，导致菜单内点击被全局钩子误判成「点外部」而瞬间收起
                // （真机实测：点「检查更新」274ms 收起、状态列全程不出现「检查中…」）。
                _menuRect = new Rect(x * k, y * k, w * k, h * k);
            }
            catch { }
        }

        /// <summary>菜单项：两列 Grid（列 0 * 左对齐文字，起点 6+12=18px；列 1 Auto/MinWidth=92 右对齐状态）。
        /// 不回退旧 35px 勾选列，文字列绝不裁切；状态列用 TextTrimming + ToolTip 承载长译。
        /// 只有「检查更新」行 statusHost=true 且 keepOpen=true，其余 12 项点击第一件事仍是 CloseMenu()。</summary>
        MenuItem Item(string text, Action click, bool strong, bool? check,
                      bool statusHost = false, bool keepOpen = false)
        {
            var mi = new MenuItem();
            // v1.25.6：WPF 的 MenuItem.OnClick 即使父级 ContextMenu.StaysOpen=true 也会自行把菜单关掉，
            // 仅靠 keepOpen 不调 CloseMenu() 不足以让「检查更新」菜单留到结论。用框架原生
            // StaysOpenOnClick（.NET 4.0 起，Win7 SP1 底线可用）从源头阻止这一层自动关闭。
            if (keepOpen) mi.StaysOpenOnClick = true;
            var win = System.Windows.Application.Current.MainWindow;
            var ist = win != null ? win.TryFindResource("MenuItemStyle") as Style : null;
            if (ist != null) mi.Style = ist;
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 92 });
            var lbl = new TextBlock
            {
                Text = I18n.T(text),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            if (strong) { lbl.FontWeight = FontWeights.SemiBold; lbl.Foreground = Theme.TextMain; }
            Grid.SetColumn(lbl, 0);
            row.Children.Add(lbl);
            var cell = new TextBlock
            {
                Text = "✓", FontSize = 11,
                Foreground = Theme.Accent,
                Margin = new Thickness(12, 0, 0, 0),
                MaxWidth = 92,   // 与 MinWidth 一起把状态列钉成定宽，菜单打开期间尺寸恒定、_menuRect 不重算
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Tag = statusHost ? (object)true : null,
                Visibility = check.HasValue && check.Value ? Visibility.Visible : Visibility.Hidden
            };
            Grid.SetColumn(cell, 1);
            row.Children.Add(cell);
            SetStatusCell(cell, UpdateStateHub.Current, check);
            mi.Header = row;
            mi.Tag = statusHost ? cell : null;
            mi.Click += (s, e) =>
            {
                if (!keepOpen) CloseMenu();   // 常开模式下必须自己收，否则点完还挂着
                else
                {
                    _menuOpenedAt = Environment.TickCount;
                    _holdUntil = 1500;
                    _menuDeadline = 8000;
                    _terminalShownAt = 0;
                }
                try { click(); } catch (Exception ex) { AppPaths.Log(ex, "托盘菜单"); }
            };
            return mi;
        }

        static Separator Sep()
        {
            var sep = new Separator();
            var win = System.Windows.Application.Current.MainWindow;
            var sst = win != null ? win.TryFindResource("MenuSeparatorStyle") as Style : null;
            if (sst != null) sep.Style = sst;
            return sep;
        }

        /// <summary>优先用内嵌的 app.ico，取不到再退回 exe 自带图标／系统默认。</summary>
        static System.Drawing.Icon LoadAppIcon()
        {
            try
            {
                var res = System.Windows.Application.GetResourceStream(new Uri("app.ico", UriKind.Relative));
                if (res != null && res.Stream != null) return new System.Drawing.Icon(res.Stream);
            }
            catch { }
            try
            {
                var ico = System.Drawing.Icon.ExtractAssociatedIcon(AppPaths.ExePath);
                if (ico != null) return ico;
            }
            catch { }
            return System.Drawing.SystemIcons.Application;
        }

        /// <summary>菜单每次弹出重建，勾选状态自查；保留空实现给旧调用点。</summary>
        public void SyncAutoStart() { }

        public void Toast(string msg)
        {
            // 设置页的「系统通知」总开关关掉后，托盘气泡一条都不弹（后台逻辑照旧）
            if (!Settings.Current.Notify || !_iconRegistered) return;
            try
            {
                var d = Base();
                d.uFlags = NIF_INFO;
                d.szInfo = msg;
                d.szInfoTitle = "启点";
                d.dwInfoFlags = NIIF_INFO;
                d.uVersion = 2200;             // NIF_INFO 时该字段是 uTimeout
                Shell_NotifyIcon(NIM_MODIFY, ref d);
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘气泡"); }
        }

        public void Dispose()
        {
            try { UpdateStateHub.Changed -= OnUpdateStateChanged; } catch { }
            RemoveDismissHook();
            try { if (_hookSource != null) { _hookSource.RemoveHook(TrayWndProc); _hookSource = null; } } catch { }
            RemoveIcon();
            try { if (_icon != null) { _icon.Dispose(); _icon = null; } } catch { }
            try { if (_menu != null) { _menu.IsOpen = false; _menu = null; } } catch { }
            _iconRegistered = false;
        }
    }
}
