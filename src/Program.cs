using System;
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
        public const string Version = "1.11.1";
        const string MutexName = "QiDianStartupManager.SingleInstance";
        const string WakeName = "QiDianStartupManager.Wake";
        const string QuitName = "QiDianStartupManager.Quit";

        public static TrayHost Tray { get; set; }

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
            try { I18n.Load(Settings.Current.Language); } catch { }
            AppPaths.Log("==== 启动 " + Version + " argc=" + args.Length + " : " + string.Join(" ", args));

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
            if (Has(args, "--selftest"))
            {
                try { Environment.ExitCode = SelfTest.Run(); }
                catch (Exception ex) { AppPaths.Log(ex, "自检"); Environment.ExitCode = 2; }
                return;
            }

            bool shot = Has(args, "--shot");
            if (shot) Settings.Current.Animate = false; // 截图取最终数值，不截动画中间帧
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
            win.WindowStartupLocation = WindowStartupLocation.CenterScreen;

            _shell = new Shell(win);
            _win = win;
            _app.MainWindow = win;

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
                win.Hide();
            }
            else
            {
                win.Show();
                // 先把首帧提交出去，再跑那一长串初始化：否则窗口要等初始化结束才第一次上屏，
                // 表现就是「点开没反应 → 加载动画一动不动 → 一下子进主界面」
                Shell.PumpFirstFrame(win);
            }
            Prof.Span("Show 到首帧提交", tShow);
            long tInit = Prof.Now;
            _shell.Init();
            Prof.Span("Shell.Init", tInit);
            if (st.Maximized && !minimized) win.WindowState = WindowState.Maximized;

            long tTray = Prof.Now;
            Tray = new TrayHost(ShowWindow, ShowSettingsPage, ShowLogPage, () => { _shell.StartScan(); }, ToggleSelfStart, Quit);
            Prof.Span("托盘图标", tTray);
            // 窗口在前台时也把托盘图标钉住：切换最小化/最大化、重新激活都补一次
            win.Activated += (s, e) => { if (Tray != null) Tray.EnsureVisible(); };
            win.StateChanged += (s, e) => { if (Tray != null) Tray.EnsureVisible(); };
            if (minimized) Tray.Toast(I18n.T("启点仍在后台运行"));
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
            if (Settings.Current.CloseToTray && Tray != null)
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
            try { if (Tray != null) { Tray.Dispose(); Tray = null; } } catch { }
            try { if (_wake != null) { _wake.Dispose(); _wake = null; } } catch { }
            try { if (_mutex != null) { try { _mutex.ReleaseMutex(); } catch { } _mutex.Dispose(); _mutex = null; } } catch { }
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
        readonly System.Windows.Forms.NotifyIcon _ni;
        System.Windows.Controls.ContextMenu _menu;
        readonly Action _open, _settings, _log, _rescan, _auto, _quit;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct HookPoint { public int X; public int Y; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct HookMouse { public HookPoint Pt; public uint MouseData; public uint Flags; public uint Time; public IntPtr Extra; }

        delegate IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam);

        delegate IntPtr KeyboardHookProc(int nCode, IntPtr wParam, IntPtr lParam);

        const int WH_MOUSE_LL = 14;
        const int WH_KEYBOARD_LL = 13;
        const int WM_LBUTTONDOWN = 0x0201;
        const int WM_RBUTTONDOWN = 0x0204;
        const int WM_KEYDOWN = 0x0100;
        const int WM_SYSKEYDOWN = 0x0104;
        const int VK_ESCAPE = 0x1B;

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int idHook, MouseHookProc lpfn, IntPtr hMod, uint threadId);

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowsHookExW")]
        static extern IntPtr SetWindowsHookExKb(int idHook, KeyboardHookProc lpfn, IntPtr hMod, uint threadId);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool UnhookWindowsHookEx(IntPtr hook);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);

        IntPtr _hook;
        MouseHookProc _hookProc;
        IntPtr _kbHook;
        KeyboardHookProc _kbProc;
        Rect _menuRect;

        /// <summary>
        /// 全局鼠标钩子：菜单弹出时软件通常不是前台窗口，WPF 靠失活关闭在这条路上不生效，
        /// 所以自己看鼠标按下位置——点在菜单矩形外就收起来。
        /// </summary>
        void InstallDismissHook(ContextMenu cm)
        {
            RemoveDismissHook();
            try
            {
                var o = cm.PointToScreen(new Point(0, 0));
                _menuRect = new Rect(o.X, o.Y, cm.ActualWidth, cm.ActualHeight);
                _hookProc = HookCallback;
                _hook = SetWindowsHookEx(WH_MOUSE_LL, _hookProc, IntPtr.Zero, 0);
                _kbProc = KeyboardCallback;
                _kbHook = SetWindowsHookExKb(WH_KEYBOARD_LL, _kbProc, IntPtr.Zero, 0);
                if (_hook == IntPtr.Zero)
                {
                    // 钩子装不上就别常开了，退回系统自己的关闭逻辑，免得关不掉
                    cm.StaysOpen = false;
                    AppPaths.Log("托盘菜单：鼠标钩子安装失败 code=" + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘菜单钩子"); }
        }

        void RemoveDismissHook()
        {
            try
            {
                if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
                if (_kbHook != IntPtr.Zero) UnhookWindowsHookEx(_kbHook);
            }
            catch { }
            _hook = IntPtr.Zero;
            _hookProc = null;
            _kbHook = IntPtr.Zero;
            _kbProc = null;
        }

        IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0)
                {
                    int msg = wParam.ToInt32();
                    if (msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN)
                    {
                        var d = (HookMouse)System.Runtime.InteropServices.Marshal.PtrToStructure(lParam, typeof(HookMouse));
                        if (!_menuRect.Contains(new Point(d.Pt.X, d.Pt.Y))) CloseMenu();
                    }
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘菜单钩子回调"); }
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        /// <summary>Esc 收起菜单：菜单拿不到焦点（抢焦点会把它自己关掉），只能靠全局键盘钩子听。</summary>
        IntPtr KeyboardCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0)
                {
                    int msg = wParam.ToInt32();
                    int vk = System.Runtime.InteropServices.Marshal.ReadInt32(lParam);
                    if ((msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN) && vk == VK_ESCAPE) CloseMenu();
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘菜单键盘钩子"); }
            return CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        public TrayHost(Action open, Action openSettings, Action openLog, Action rescan, Action toggleAuto, Action quit)
        {
            _open = open; _settings = openSettings; _log = openLog;
            _rescan = rescan; _auto = toggleAuto; _quit = quit;

            _ni = new System.Windows.Forms.NotifyIcon();
            _ni.Icon = LoadAppIcon();
            _ni.Text = "启点 · 启动管理器";
            _ni.Visible = true;
            _ni.DoubleClick += (s, e) => { try { _open(); } catch { } };
            _ni.MouseUp += (s, e) =>
            {
                if (e.Button != System.Windows.Forms.MouseButtons.Right) return;
                ShowMenu();
            };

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
                // 先按鼠标弹出，Opened 里再按工作区收边，避免掉到任务栏下面或贴边被切
                cm.Placement = PlacementMode.MousePoint;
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
                cm.Items.Add(Item("设置…", _settings, false, null));
                cm.Items.Add(Item("操作日志", _log, false, null));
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
                cm.Closed += (s, e) => { RemoveDismissHook(); _menu = null; };
                _menu = cm;
                cm.IsOpen = true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "托盘菜单"); }
        }

        void CloseMenu()
        {
            try { if (_menu != null) { _menu.IsOpen = false; _menu = null; } } catch { }
        }

        /// <summary>菜单跟着鼠标走，但按工作区收边：托盘在屏幕下沿时往上翻，点完自动消失（WPF 菜单自己捕获鼠标）。</summary>
        void PlaceMenu(ContextMenu cm)
        {
            try
            {
                double w = cm.ActualWidth, h = cm.ActualHeight;
                if (w < 4 || h < 4) return;
                var win = System.Windows.Application.Current.MainWindow;
                double k = win != null ? VisualTreeHelper.GetDpi(win).DpiScaleX : 1.0;
                if (k <= 0) k = 1.0;
                var p = System.Windows.Forms.Cursor.Position;
                double cx = p.X / k, cy = p.Y / k;
                var wa = SystemParameters.WorkArea;
                double dx = 10, dy = -h - 10;                 // 默认落在指针上方（托盘区常见）
                if (cy < wa.Top + wa.Height / 2) dy = 10;      // 屏幕上半部分就往下弹
                double x = cx + dx, y = cy + dy;
                if (x + w > wa.Right - 8) x = wa.Right - w - 8;
                if (x < wa.Left + 8) x = wa.Left + 8;
                if (y < wa.Top + 8) y = wa.Top + 8;
                if (y + h > wa.Bottom - 8) y = wa.Bottom - h - 8;
                cm.HorizontalOffset = x - cx;
                cm.VerticalOffset = y - cy;
            }
            catch { }
        }

        /// <summary>菜单项：勾选项前面留一列对勾位，没有勾选位的行不缩进，文字按样式垂直居中。</summary>
        MenuItem Item(string text, Action click, bool strong, bool? check)
        {
            var mi = new MenuItem();
            var win = System.Windows.Application.Current.MainWindow;
            var ist = win != null ? win.TryFindResource("MenuItemStyle") as Style : null;
            if (ist != null) mi.Style = ist;
            // 用固定列而不是 StackPanel：勾选列对每一行都占 17px，文字才真正左对齐，
            // 否则带 ✓ 的那一行会被自己的图标顶出去一格。
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(17) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tick = new TextBlock
            {
                Text = "✓", FontSize = 11,
                Foreground = Theme.Accent,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Visibility = check.HasValue && check.Value ? Visibility.Visible : Visibility.Hidden
            };
            Grid.SetColumn(tick, 0);
            row.Children.Add(tick);
            var lbl = new TextBlock { Text = I18n.T(text), VerticalAlignment = VerticalAlignment.Center };
            if (strong) { lbl.FontWeight = FontWeights.SemiBold; lbl.Foreground = Theme.TextMain; }
            Grid.SetColumn(lbl, 1);
            row.Children.Add(lbl);
            mi.Header = row;
            mi.Click += (s, e) =>
            {
                CloseMenu();   // 常开模式下必须自己收，否则点完还挂着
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

        /// <summary>主窗口在前台时也保证托盘图标存在（某些外壳会吞掉早先注册的图标）。</summary>
        public void EnsureVisible()
        {
            try { if (!_ni.Visible) { _ni.Visible = true; } }
            catch { }
        }

        /// <summary>菜单每次弹出重建，勾选状态自查；保留空实现给旧调用点。</summary>
        public void SyncAutoStart() { }

        public void Toast(string msg)
        {
            // 设置页的「系统通知」总开关关掉后，托盘气泡一条都不弹（后台逻辑照旧）
            if (!Settings.Current.Notify) return;
            try { _ni.ShowBalloonTip(2200, "启点", msg, System.Windows.Forms.ToolTipIcon.Info); } catch { }
        }

        public void Dispose()
        {
            try { _ni.Visible = false; _ni.Dispose(); } catch { }
            try { if (_menu != null) { _menu.IsOpen = false; _menu = null; } } catch { }
        }
    }
}
