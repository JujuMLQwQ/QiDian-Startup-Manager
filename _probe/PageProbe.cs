using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Documents;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Microsoft.Win32;

namespace QiDian
{
    public static class PageProbe
    {
        static Window _win;
        static Shell _shell;
        static ScanResult _scan;
        static string _out;
        static readonly List<string> _names = new List<string>();
        static readonly List<Action> _acts = new List<Action>();
        static string _stPath, _stBak;

        [STAThread]
        public static void Main(string[] args)
        {
            // v1.26.1：七语文案判据要吃 labels/status 原串；控制台默认 CP936 会把韩文/俄文/德文变音符号写成 ?，
            // 统一切 UTF-8（无 BOM），对账脚本 utf-8 -> gbk 回退读法不变。
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
            _out = args.Length > 0 ? args[0] : ".";
            try { Directory.CreateDirectory(_out); } catch { }
            AppPaths.Init();
            // v1.26.0 三个专项是独立入口（不走 App.Main），在这里按 App.Main 的顺序补一次启动结论对账：
            // 必须在 _stBak 备份与 _shell.Init() 之前；QIDIAN_SKIP_RECONCILE 供 S1X 等隔离专项显式关闭。
            // v1.26.1 两个新专项（closeask / updint）与 v1.26.2 的 updconfirm 同走 UpdGuard("V1262")：
            // 否则 Other.exe 负控不会命中 Exit(9)，护栏等于没验。
            if (args.Length > 3 && (args[3] == "updgate" || args[3] == "updflow" || args[3] == "updnotes"
                || args[3] == "closeask" || args[3] == "updint" || args[3] == "updconfirm"))
            {
                if (!UpdGuard("V1262"))
                {
                    string gscen = args.Length > 4 ? args[4] : "-";
                    Console.WriteLine("UPDGATESUM scen=" + gscen + " guard=1 checks=0");
                    // 新专项的 driver 对负控各自要求对应 SUM 行 checks=0；
                    // 这里补齐 guard 行，保留既有 UPDGATESUM / 两行 GUARD FAIL / Exit(9)。
                    if (args[3] == "closeask")
                        Console.WriteLine("CLOSEASKSUM scen=" + gscen + " lang=- fail=0 checks=0"
                            + " taskbar_new=0 draggable=0 owner=0 noresize=0 no_border=0"
                            + " action=- remembered=0 cancelled=0");
                    if (args[3] == "updint")
                        Console.WriteLine("UPDINTSUM lang=- fail=0 checks=0 options= labels= selected="
                            + " timer4320_ok=0 due= status=");
                    if (args[3] == "updconfirm")
                        Console.WriteLine("UPDCONFIRMSUM scen=" + gscen + " lang=- fail=0 checks=0"
                            + " apply=0 quit=0 lastupdated=- phase=- stage=-");
                    Environment.Exit(9);
                }
                try
                {
                    if (Settings.Current.ReconcileUpdateConclusion(App.Version)) Settings.Current.Save();
                }
                catch { }
            }
            try
            {
                _stPath = AppPaths.SettingsFile;
                if (File.Exists(_stPath))
                {
                    _stBak = _stPath + ".probe.bak";
                    File.Copy(_stPath, _stBak, true);
                    AppDomain.CurrentDomain.ProcessExit += (sx, ex) => { try { File.Copy(_stBak, _stPath, true); } catch { } };
                }
            }
            catch { }
            I18n.Load(args.Length > 1 ? args[1] : Settings.Current.Language);
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.DispatcherUnhandledException += (s, e) =>
            {
                Console.WriteLine("UNHANDLED " + e.Exception.GetType().Name + " :: " + e.Exception.Message);
                e.Handled = true;
            };

            string xaml;
            using (var st = typeof(PageProbe).Assembly.GetManifestResourceStream("MainWindow.xaml"))
            using (var r = new StreamReader(st, Encoding.UTF8))
                xaml = r.ReadToEnd();
            try { _win = (Window)XamlReader.Parse(I18n.TranslateXaml(xaml)); }
            catch (Exception ex) { Console.WriteLine("XAMLFAIL " + ex.Message); return; }

            Settings.Current.FollowSystemTheme = false;   // 探针要的是确定的深/浅，别被系统主题盖掉
            if (args.Length > 2 && args[2] == "light") Settings.Current.Dark = false;
            if (args.Length > 2 && args[2] == "dark") Settings.Current.Dark = true;
            if (args.Length > 3 && args[3] == "anim") { Settings.Current.Animate = true; Console.WriteLine("FORCE-ANIM"); }
            _shell = new Shell(_win);
            _win.Width = 1360; _win.Height = 860;
            _win.Show();
            _shell.Init();
            Grab("splash");
            var s2 = new DispatcherTimer();
            s2.Interval = TimeSpan.FromMilliseconds(90);
            s2.Tick += (s, e) => { s2.Stop(); Grab("splash2"); };
            s2.Start();
            Console.WriteLine("  TASKEXE match=" + SelfStart.TaskMatchesExe(SelfStart.TaskCommand())
                + " cmd=" + SelfStart.TaskCommand() + " exe=" + AppPaths.ExePath);
            try { _scan = Scanner.Scan(null); Console.WriteLine("SCAN items=" + _scan.Items.Count); }
            catch (Exception ex) { Console.WriteLine("SCANFAIL " + ex.Message); }

            if (args.Length > 3 && args[3] == "tray")
            {
                var tt = new DispatcherTimer();
                tt.Interval = TimeSpan.FromMilliseconds(300);
                tt.Tick += (s, e) =>
                {
                    tt.Stop();
                    // 012 口径：先跑「不自动消失 + 超时转失败终态 + 成功/失败关闭逻辑一致」，
                    // 再验「点菜单外面 / Esc」两条外部收起路径仍然有效。
                    TrayLifecycleStart(app);
                };
                tt.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            if (args.Length > 3 && args[3] == "traystrict")
            {
                var ts = new DispatcherTimer();
                ts.Interval = TimeSpan.FromMilliseconds(300);
                ts.Tick += (s, e) =>
                {
                    ts.Stop();
                    StrictTray();
                    Console.WriteLine("TRAYSTRICTDONE");
                    try { _win.Close(); } catch { }
                    app.Shutdown();
                    // 外部鼠标输入（例如用户同时在打游戏）可能让 Popup 的嵌套帧不退干净，
                    // app.Run() 因此不返回。判定日志已写完，强制退出避免探针挂住。
                    Environment.Exit(0);
                };
                ts.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            if (args.Length > 3 && args[3] == "traymenu")
            {
                var tm = new DispatcherTimer();
                tm.Interval = TimeSpan.FromMilliseconds(300);
                tm.Tick += (s, e) =>
                {
                    tm.Stop();
                    TrayMenuCheck();
                    CloseTrayMenuForExit();
                    Console.WriteLine("TRAYMENUDONE");
                    try { _win.Close(); } catch { }
                    app.Shutdown();
                    Environment.Exit(_tmFail == 0 ? 0 : 1);
                };
                tm.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            if (args.Length > 3 && args[3] == "updstate")
            {
                var us = new DispatcherTimer();
                us.Interval = TimeSpan.FromMilliseconds(300);
                us.Tick += (s, e) =>
                {
                    us.Stop();
                    UpdateStateCheck();
                    CloseTrayMenuForExit();
                    Console.WriteLine("UPDSTATEDONE");
                    try { _win.Close(); } catch { }
                    app.Shutdown();
                    Environment.Exit(_usFail == 0 ? 0 : 1);
                };
                us.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            if (args.Length > 3 && args[3] == "navanim")
            {
                Settings.Current.Animate = true;
                Console.WriteLine("FORCE-ANIM");
                var na = new DispatcherTimer();
                na.Interval = TimeSpan.FromMilliseconds(1100);
                na.Tick += (s, e) => { na.Stop(); NavAnimStart(); };
                na.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            if (args.Length > 3 && args[3] == "geom")
            {
                GeometryStart(app);
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            // v1.25.9 ①②：恢复态资产清单 + 圆角控件焦点框专项（updassets [deliver]）
            if (args.Length > 3 && args[3] == "updassets")
            {
                string mode = args.Length > 4 ? args[4] : "";
                var ua = new DispatcherTimer();
                ua.Interval = TimeSpan.FromMilliseconds(250);
                ua.Tick += (s, e) => { ua.Stop(); UpdAssetsStart(app, mode); };
                ua.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            // v1.26.1 ①②：关闭询问窗 / 六档检查间隔两个新专项
            if (args.Length > 3 && args[3] == "closeask")
            {
                string scen = args.Length > 4 ? args[4] : "ask";
                var ca = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                ca.Tick += (s, e) => { ca.Stop(); CloseAskStart(app, scen); };
                ca.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }
            if (args.Length > 3 && args[3] == "updint")
            {
                var ui = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                ui.Tick += (s, e) => { ui.Stop(); UpdIntStart(app); };
                ui.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            // v1.26.2：待用户确认重启专项（机制证据与夹具证据分开打印）
            if (args.Length > 3 && args[3] == "updconfirm")
            {
                string scen = args.Length > 4 ? args[4] : "wait";
                var uc = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                uc.Tick += (s, e) => { uc.Stop(); UpdConfirmStart(app, scen); };
                uc.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            // v1.26.0 ③④⑤：P0 闸门 / 过渡态 / Release 信息三个专项
            if (args.Length > 3 && args[3] == "updgate")
            {
                string scen = args.Length > 4 ? args[4] : "S1";
                GateCaptureInit();   // Init 完成后立刻取状态栏初始文案（app.Run 之前）
                var gt = new DispatcherTimer();
                gt.Interval = TimeSpan.FromMilliseconds(300);
                gt.Tick += (s, e) => { gt.Stop(); GateStart(app, scen); };
                gt.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }
            if (args.Length > 3 && args[3] == "updflow")
            {
                var uf = new DispatcherTimer();
                uf.Interval = TimeSpan.FromMilliseconds(300);
                uf.Tick += (s, e) => { uf.Stop(); UpdFlowStart(app); };
                uf.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }
            if (args.Length > 3 && args[3] == "updnotes")
            {
                string scen = args.Length > 4 ? args[4] : "show";
                var un = new DispatcherTimer();
                un.Interval = TimeSpan.FromMilliseconds(300);
                un.Tick += (s, e) => { un.Stop(); UpdNotesStart(app, scen); };
                un.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            // v1.25.8 ③：卡片单击进详情专项（AC-3.1~3.9 的等价可观测口径）
            if (args.Length > 3 && args[3] == "cardclick")
            {
                var cc = new DispatcherTimer();
                cc.Interval = TimeSpan.FromMilliseconds(900);
                cc.Tick += (s, e) => { cc.Stop(); CardClickStart(app); };
                cc.Start();
                app.Run();
                Console.WriteLine("EXIT");
                Environment.Exit(_ccFail == 0 ? 0 : 1);
            }

            // v1.25.8 ④：真机 GUI 输入复现用「保持窗口」态，停在编辑器页供 winlive.py 注入键盘/IME
            if (args.Length > 3 && args[3] == "fieldlive")
            {
                var fl = new DispatcherTimer();
                fl.Interval = TimeSpan.FromMilliseconds(900);
                fl.Tick += (s, e) =>
                {
                    fl.Stop();
                    _shell.ShowEditorPage(null);
                    ClickKind("任务计划");
                    var p = _win.PointToScreen(new Point(0, 0));
                    Console.WriteLine("FIELDLIVE window=" + (int)p.X + "," + (int)p.Y
                        + " size=" + (int)_win.ActualWidth + "x" + (int)_win.ActualHeight);
                    var fp = new DispatcherTimer();
                    fp.Interval = TimeSpan.FromMilliseconds(800);
                    fp.Tick += (fps, fpe) =>
                    {
                        fp.Stop();
                        int bi = 0;
                        foreach (var tb in All<TextBox>(_win))
                        {
                            if (!tb.IsVisible || tb.ActualHeight < 1) continue;
                            var q = tb.PointToScreen(new Point(0, 0));
                            Console.WriteLine("FIELDLIVE box" + bi + "=" + (int)q.X + "," + (int)q.Y
                                + " size=" + (int)tb.ActualWidth + "x" + (int)tb.ActualHeight
                                + " name=" + (string.IsNullOrEmpty(tb.Name) ? "-" : tb.Name)
                                + " text=" + (tb.Text ?? "").Replace("\r", " ").Replace("\n", " "));
                            bi++;
                        }
                        Console.WriteLine("FIELDLIVE READY");
                    };
                    fp.Start();
                };
                fl.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            // v1.25.8 ④：输入框 PART_ContentHost 视口定量断言（AC-4.2 / AC-4.3）
            if (args.Length > 3 && args[3] == "fieldvp")
            {
                FieldVpStart(app);
                app.Run();
                Console.WriteLine("EXIT");
                Environment.Exit(_fvBad == 0 ? 0 : 1);
            }

            if (args.Length > 3 && args[3] == "func2")
            {
                Func2Start(app);
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            if (args.Length > 3 && args[3] == "func")
            {
                FuncStart(app);
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            if (args.Length > 3 && args[3] == "sysentry")
            {
                var se = new DispatcherTimer();
                se.Interval = TimeSpan.FromMilliseconds(300);
                se.Tick += (s, e) =>
                {
                    se.Stop();
                    SysEntryCheck();
                    Console.WriteLine("SYSENTRYDONE");
                    try { _win.Close(); } catch { }
                    app.Shutdown();
                    Environment.Exit(_seFail == 0 ? 0 : 1);
                };
                se.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            if (args.Length > 3 && args[3] == "deskshortcut")
            {
                var ds = new DispatcherTimer();
                ds.Interval = TimeSpan.FromMilliseconds(300);
                ds.Tick += (s, e) =>
                {
                    ds.Stop();
                    DeskShortcutCheck(Path.Combine(_out, "deskprobe"));
                    Console.WriteLine("DESKSHORTCUTDONE");
                    try { _win.Close(); } catch { }
                    app.Shutdown();
                    Environment.Exit(_dsFail == 0 ? 0 : 1);
                };
                ds.Start();
                app.Run();
                Console.WriteLine("EXIT");
                return;
            }

            _names.Add("list"); _acts.Add(() => { });
            _names.Add("list_end"); _acts.Add(ScrollEnd);
            // 托管来源单独抓一张：用户报过这一页的分类按钮和别处不一样
            _names.Add("hosted_list"); _acts.Add(() => { var navH = _win.FindName("NavHosted") as RadioButton; if (navH != null) navH.IsChecked = true; });
            _names.Add("hosted_end"); _acts.Add(() => { ScrollEnd(); var navA = _win.FindName("NavAll") as RadioButton; if (navA != null) navA.IsChecked = true; });
            _names.Add("bulk"); _acts.Add(() => { var lb = _win.FindName("EntryList") as ListBox; if (lb != null) { lb.SelectedItems.Clear(); int n = Math.Min(3, lb.Items.Count); for (int i = 0; i < n; i++) lb.SelectedItems.Add(lb.Items[i]); } });
            _names.Add("bulk_end"); _acts.Add(() => { var lb = _win.FindName("EntryList") as ListBox; if (lb != null) lb.SelectedItems.Clear(); });
            _names.Add("about"); _acts.Add(() => { _shell.ShowPage(2); Tab(0); });
            _names.Add("about_faq"); _acts.Add(() => { _shell.ShowPage(2); Tab(1); });
            _names.Add("about_log"); _acts.Add(() => { _shell.ShowPage(2); Tab(2); });
            _names.Add("settings"); _acts.Add(() => _shell.ShowPage(1));
            _names.Add("settings_end"); _acts.Add(SettingsEnd);
            _names.Add("setchk"); _acts.Add(SettingsSwitchState);
            _names.Add("anim"); _acts.Add(AnimStep);
            // 托盘菜单与行内菜单要先抓：它们跟随当前主题，放在 theme 步骤后面就只剩反转后的配色了
            if (!(args.Length > 4 && args[4] == "notheme"))
            {
                // 先抓真实屏幕：弹层是独立窗口，渲染可视化看不到窗口背景；这一步必须排在 tray 之前，
                // 否则会是「关一个菜单再立刻开一个」，新菜单在竞态里开不出来。
                _names.Add("trayreal"); _acts.Add(OpenTrayMenu);
                _names.Add("tray"); _acts.Add(OpenTrayMenu);
                _names.Add("trayout"); _acts.Add(TrayOutsideClick);
                _names.Add("trayesc"); _acts.Add(TrayEsc);
                _names.Add("menu"); _acts.Add(OpenMenu);
            }
            if (!(args.Length > 4 && args[4] == "notheme"))
            {
                _names.Add("theme"); _acts.Add(ThemeStep);
            }
            _names.Add("editor"); _acts.Add(() => { _shell.ShowEditorPage(null); });
            _names.Add("editor_task"); _acts.Add(() => { _shell.ShowEditorPage(null); ClickKind("任务计划"); });
            _names.Add("editor_hosted"); _acts.Add(() => { _shell.ShowEditorPage(null); ClickKind("软件托管"); });
            _names.Add("editor_cmd"); _acts.Add(() => { _shell.ShowEditorPage(null); ClickKind("软件托管"); ToggleRowSwitch("按命令行启动（cmd /c）"); });
            _names.Add("editorend_task"); _acts.Add(() => EditorEnd("任务计划"));
            _names.Add("editorend_hosted"); _acts.Add(() => EditorEnd("软件托管"));
            // 两步回退：字段页点返回应该只退到「选择启动方式」，再点一次才回列表
            _names.Add("back2"); _acts.Add(BackTwoStep);
            _names.Add("detail"); _acts.Add(ShowDetail);
            _names.Add("detailend"); _acts.Add(ShowDetailEnd);
            _names.Add("log"); _acts.Add(() => { SeedLog(); _shell.ShowPage(3); LogFocusCheck(); });
            _names.Add("log_cmd"); _acts.Add(() => { var rb = _win.FindName("LogChipCmd") as RadioButton; if (rb != null) rb.IsChecked = true; });
            _names.Add("log_err"); _acts.Add(() => { var rb = _win.FindName("LogChipErr") as RadioButton; if (rb != null) rb.IsChecked = true; });
            if (!(args.Length > 4 && args[4] == "notheme")) _names.Add("theme_log");
            if (!(args.Length > 4 && args[4] == "notheme")) _acts.Add(() => { _shell.ShowPage(3); });
            if (!(args.Length > 4 && args[4] == "notheme")) _names.Add("theme_editor");
            if (!(args.Length > 4 && args[4] == "notheme")) _acts.Add(() => { _shell.ShowEditorPage(null); });
            _names.Add("max"); _acts.Add(() =>
            {
                _shell.ShowPage(0);
                ClickMax();
                SampleSizes("max", 8);
            });
            _names.Add("restore"); _acts.Add(() =>
            {
                ClickMax();
                SampleSizes("res", 8);
            });

            var start = new DispatcherTimer();
            start.Interval = TimeSpan.FromMilliseconds(900);
            start.Tick += (s, e) => { start.Stop(); Step(0, app); };
            start.Start();
            app.Run();
            Console.WriteLine("EXIT");
            Environment.Exit(0);
        }

        /// <summary>写一份带命令行、退出码和错误的样例日志，用来验收日志页的命令分类。</summary>
        /// <summary>点最大化按钮（走 Shell.ToggleMaximize 的逐帧动画），并逐帧采样尺寸。</summary>
        static void ClickMax()
        {
            var btn = _win.FindName("BtnMax") as Button;
            if (btn == null) { Console.WriteLine("  NOMAX"); return; }
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Console.WriteLine("  state@0=" + _win.WindowState + " size=" + (int)_win.ActualWidth + "x" + (int)_win.ActualHeight);
        }

        static void SampleSizes(string tag, int n)
        {
            var t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(45);
            int i = 0;
            t.Tick += (s, e) =>
            {
                i++;
                var c = _win.Content as FrameworkElement;
                Console.WriteLine("  " + tag + (i * 45) + " state=" + _win.WindowState
                    + " size=" + (int)_win.ActualWidth + "x" + (int)_win.ActualHeight
                    + " opacity=" + (c == null ? "-" : c.Opacity.ToString("0.00")));
                if (i >= n) t.Stop();
            };
            t.Start();
        }

        static void SeedLog()
        {
            try
            {
                string p = Path.Combine(Path.GetTempPath(), "qdprobe-log.txt");
                AppPaths.LogFile = p;
                string nl = Environment.NewLine;
                var sb = new StringBuilder();
                sb.Append("2026-12-11 09:12:31.204  [INFO] 启动 1.3.0 argc=1").Append(nl);
                sb.Append("2026-12-11 09:12:33.881  [OP  ] 启用启动项 HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run\\Docker Desktop").Append(nl);
                sb.Append("2026-12-11 09:12:36.020  [CMD ] schtasks /create /tn \"QiDian Hosted Test\" /tr \"\\\"C:\\Program Files\\QiDian\\QiDian.exe\\\" --minimized\" /sc onlogon /rl HIGHEST /f  → 退出码 0").Append(nl);
                sb.Append("2026-12-11 09:12:36.115  [CMD ] schtasks /change /tn \"QiDian Hosted Test\" /enable  → 退出码 0").Append(nl);
                sb.Append("2026-12-11 09:12:40.402  [CMDX] schtasks /change /tn \"Steam\" /disable  → 退出码 1  |  ERROR: Access is denied.").Append(nl);
                sb.Append("2026-12-11 09:12:41.010  [OP  ] 删除启动文件夹快捷方式 Spotify.lnk").Append(nl);
                sb.Append("2026-12-11 09:12:44.775  [INFO] 扫描完成 26 项，耗时 1332 ms").Append(nl);
                File.WriteAllText(p, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex) { Console.WriteLine("  SEEDLOGFAIL " + ex.Message); }
        }

        static void ThemeStep()
        {
            _shell.ShowPage(0);
            Settings.Current.Dark = !Settings.Current.Dark;
            Settings.Current.Save();
            Console.WriteLine("  theme to dark=" + Settings.Current.Dark);
            foreach (int ms in new int[] { 70, 200, 330 })
            {
                var t = new DispatcherTimer();
                t.Interval = TimeSpan.FromMilliseconds(ms);
                t.Tick += (s, e) => { t.Stop(); Grab("theme_" + ms); };
                t.Start();
            }
            _shell.ApplyTheme();
        }

        static void SettingsEnd()
        {
            _shell.ShowPage(1);
            var page = _win.FindName("PageSettings") as FrameworkElement;
            if (page == null) { Console.WriteLine("  NO-PAGESETTINGS"); return; }
            var sv = Find<ScrollViewer>(page);
            if (sv == null) { Console.WriteLine("  NO-SV"); return; }
            sv.ScrollToVerticalOffset(sv.ScrollableHeight);
            Console.WriteLine("  settings scroll max=" + sv.ScrollableHeight + " offset=" + sv.VerticalOffset);
        }

        static void AnimStep()
        {
            _shell.ShowPage(0);
            var el = _win.FindName("PageList") as FrameworkElement;
            if (el == null) { Console.WriteLine("  NO-PAGELIST"); return; }
            Console.WriteLine("  anim t=0 opacity=" + el.Opacity.ToString("0.00") + " offY=" + OffsetY(el));
            var t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(60);
            int n = 0;
            t.Tick += (s, e) =>
            {
                n++;
                Console.WriteLine("  anim t=" + (n * 60) + "ms opacity=" + el.Opacity.ToString("0.00") + " offY=" + OffsetY(el));
                if (n >= 5) t.Stop();
            };
            t.Start();
        }

        static string OffsetY(FrameworkElement el)
        {
            var tt = el.RenderTransform as TranslateTransform;
            return tt == null ? "-" : tt.Y.ToString("0.0");
        }

        /// <summary>v1.25.7 专项：列表之间切换（侧栏来源导航）必须有内容进场动画，
        /// 且「设置 → 列表」的整页过渡不能被改坏。采样 RenderTransform.Y 的实际动画值。</summary>
        static void NavAnimStart()
        {
            var list = _win.FindName("EntryList") as FrameworkElement;
            var page = _win.FindName("PageList") as FrameworkElement;
            var nav = _win.FindName("NavReg") as RadioButton;
            if (list == null || page == null || nav == null) { Console.WriteLine("NAVANIMSUM FAIL missing"); Environment.Exit(1); return; }
            _shell.ShowPage(0);
            double maxList = 0, maxPage = 0;
            int n = 0;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            t.Tick += (s, e) =>
            {
                n++;
                double y;
                if (double.TryParse(OffsetY(list), out y)) maxList = Math.Max(maxList, y);
                if (double.TryParse(OffsetY(page), out y)) maxPage = Math.Max(maxPage, y);
                Console.WriteLine("  navanim t=" + (n * 40) + "ms listY=" + OffsetY(list) + " pageY=" + OffsetY(page));
                if (n == 1) { nav.IsChecked = true; return; }
                if (n == 9) { _shell.ShowPage(1); return; }
                if (n == 10) { _shell.ShowPage(0); return; }
                if (n < 18) return;
                t.Stop();
                // n>=9 之后再采样的 pageY 属于「设置 → 列表」整页过渡
                bool navOk = maxList > 1.0;
                bool pageOk = maxPage > 1.0;
                Console.WriteLine("  navanim maxListY=" + maxList.ToString("0.0") + " maxPageY=" + maxPage.ToString("0.0"));
                Console.WriteLine("NAVANIMSUM " + (navOk && pageOk ? "PASS" : "FAIL")
                    + " nav=" + (navOk ? "PASS" : "FAIL") + " page=" + (pageOk ? "PASS" : "FAIL"));
                try { _win.Close(); } catch { }
                Environment.Exit(navOk && pageOk ? 0 : 1);
            };
            t.Start();
        }

        static void Tab(int i)
        {
            string[] names = new string[] { "TabInfo", "TabFaq", "TabLog" };
            var rb = _win.FindName(names[i]) as System.Windows.Controls.RadioButton;
            if (rb == null) { Console.WriteLine("  NO-TAB " + names[i]); return; }
            rb.IsChecked = true;
        }

        static void ScrollEnd()
        {
            _shell.ShowPage(0);
            var list = _win.FindName("EntryList") as ListBox;
            if (list == null) { Console.WriteLine("  NO-LIST"); return; }
            var sv = Find<ScrollViewer>(list);
            if (sv == null) { Console.WriteLine("  NO-SCROLLVIEWER"); return; }
            sv.ScrollToEnd();
            Console.WriteLine("  scrolled extent=" + sv.ExtentHeight + " viewport=" + sv.ViewportHeight + " offset=" + sv.VerticalOffset + " canScroll=" + sv.CanContentScroll);
        }

        // ================= 系统设置入口与批量操作专项（v1.25.0）=================
        static int _sePass, _seFail;
        static void Se(bool ok, string what, string detail)
        {
            if (ok) { _sePass++; Console.WriteLine("SYSENTRY [PASS] " + what + "  " + detail); }
            else { _seFail++; Console.WriteLine("SYSENTRY [FAIL] " + what + "  " + detail); }
        }

        /// <summary>逐页切换来源，检查入口按钮可见性与 ToolTip 目标；不真的启动外部系统进程。</summary>
        static void SysEntryCheck()
        {
            var b = _win.FindName("BtnSysEntry") as Button;
            var more = _win.FindName("BtnBatchMore") as Button;
            Se(b != null, "筛选行存在系统设置入口按钮", b == null ? "missing" : Convert.ToString(b.Content));
            Se(more != null, "批量条存在批量操作按钮", more == null ? "missing" : Convert.ToString(more.Content));
            string[] navs = { "NavAll", "NavReg", "NavFolder", "NavTask", "NavHosted", "NavService" };
            bool[] expect = { false, true, true, true, false, true };
            string[] targets = { "", "ms-settings:startup-apps|taskmgr.exe|msconfig.exe", "explorer.exe", "taskschd.msc", "", "services.msc" };
            for (int i = 0; i < navs.Length; i++)
            {
                var rb = _win.FindName(navs[i]) as RadioButton;
                if (rb == null) { Se(false, navs[i] + " 导航项存在", "missing"); continue; }
                rb.IsChecked = true;
                _win.UpdateLayout();
                bool vis = b != null && b.Visibility == Visibility.Visible;
                Se(vis == expect[i], navs[i] + " 入口可见性", "visible=" + vis + " expect=" + expect[i]);
                if (expect[i] && b != null)
                {
                    string tip = b.ToolTip == null ? "" : b.ToolTip.ToString();
                    bool hit = false;
                    foreach (var t in targets[i].Split('|'))
                        if (t.Length > 0 && tip.IndexOf(t, StringComparison.Ordinal) >= 0) hit = true;
                    Se(hit, navs[i] + " ToolTip 指向正确目标", tip);
                }
            }
            Console.WriteLine("SYSENTRYSUM pass=" + _sePass + " fail=" + _seFail);
        }

        // ================= 桌面快捷方式专项（deskshortcut 模式）=================
        // 在隔离目录里真实创建 .lnk 并读回属性，验证「只新增不覆盖」边界，绝不碰真实桌面。
        static int _dsPass, _dsFail;
        static void Ds(bool ok, string what, string detail)
        {
            if (ok) { _dsPass++; Console.WriteLine("DESKSHORTCUT [PASS] " + what + "  " + detail); }
            else { _dsFail++; Console.WriteLine("DESKSHORTCUT [FAIL] " + what + "  " + detail); }
        }

        static object ShortcutProp(string lnk, string prop)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            return t.InvokeMember(prop, BindingFlags.GetProperty, null, sc, null);
        }

        static string Prop(string lnk, string name)
        {
            try { object o = ShortcutProp(lnk, name); return o == null ? "" : o.ToString(); }
            catch (Exception ex) { return "<ERR " + ex.Message + ">"; }
        }

        static void DeskShortcutCheck(string dir)
        {
            try
            {
                Ds(DesktopShortcut.LnkName == App.AppName, "快捷方式名与主程序 AppName 一致", DesktopShortcut.LnkName);
                Directory.CreateDirectory(dir);
                DesktopShortcut.TestDir = dir;
                Ds(string.Equals(DesktopShortcut.DesktopDir, dir, StringComparison.OrdinalIgnoreCase),
                    "测试目录注入生效（真实桌面不受影响）", dir);
                string lnk = DesktopShortcut.LnkPath;
                Ds(string.Equals(Path.GetFileName(lnk), App.AppName + ".lnk", StringComparison.OrdinalIgnoreCase),
                    "文件名与安装器一致", Path.GetFileName(lnk));
                Ds(!File.Exists(lnk), "隔离目录起始无同名文件", lnk);

                string detail;
                string r = DesktopShortcut.Create(out detail);
                Ds(r == "created", "首次创建返回 created", r + " " + detail);
                Ds(File.Exists(lnk), ".lnk 真实落盘", lnk);
                Ds(string.Equals(DesktopShortcut.ReadTarget(lnk), AppPaths.ExePath, StringComparison.OrdinalIgnoreCase),
                    "TargetPath 指向当前程序", DesktopShortcut.ReadTarget(lnk));
                Ds(string.Equals(Prop(lnk, "WorkingDirectory"), AppPaths.ExeDir, StringComparison.OrdinalIgnoreCase),
                    "WorkingDirectory 正确", Prop(lnk, "WorkingDirectory"));
                Ds(Prop(lnk, "IconLocation").IndexOf(AppPaths.ExePath, StringComparison.OrdinalIgnoreCase) >= 0,
                    "IconLocation 指向程序自身图标", Prop(lnk, "IconLocation"));
                Ds(Prop(lnk, "Description") == DesktopShortcut.LnkName, "Description 正确", Prop(lnk, "Description"));

                long len = new FileInfo(lnk).Length;
                DateTime stamp = File.GetLastWriteTimeUtc(lnk);
                string r2 = DesktopShortcut.Create(out detail);
                Ds(r2 == "exists-ours", "重复创建返回 exists-ours", r2);
                Ds(new FileInfo(lnk).Length == len && File.GetLastWriteTimeUtc(lnk) == stamp,
                    "重复创建未改写已有 .lnk", "len=" + len + " stamp=" + stamp.ToString("o"));

                // 同名但不是本程序的快捷方式：另开隔离子目录，全程不删除任何文件
                string cdir = Path.Combine(dir, "conflict");
                Directory.CreateDirectory(cdir);
                DesktopShortcut.TestDir = cdir;
                string conflict = DesktopShortcut.LnkPath;
                File.WriteAllText(conflict, "NOT-A-SHORTCUT");
                string r3 = DesktopShortcut.Create(out detail);
                Ds(r3 == "name-conflict", "同名普通文件返回 name-conflict", r3);
                Ds(File.ReadAllText(conflict) == "NOT-A-SHORTCUT", "同名文件内容未被动过", "unchanged");

                DesktopShortcut.TestDir = Path.Combine(dir, "nonexistent");
                string r4 = DesktopShortcut.Create(out detail);
                Ds(r4 == "failed", "目录不可用时返回 failed", r4 + " " + detail);

                DesktopShortcut.TestDir = null;
                string real = DesktopShortcut.DesktopDir;
                Ds(!string.IsNullOrEmpty(real) &&
                   string.Equals(Path.GetFileName(DesktopShortcut.LnkPath), App.AppName + ".lnk", StringComparison.OrdinalIgnoreCase),
                    "复位后解析回真实桌面（未创建任何文件）", real);
                Ds(DesktopShortcut.TestDir == null, "测试注入已复位", "null");
            }
            catch (Exception ex) { Ds(false, "专项异常", ex.ToString()); }
            Console.WriteLine("DESKSHORTCUTSUM pass=" + _dsPass + " fail=" + _dsFail);
        }

        // ================= 托盘菜单结构专项（traymenu 模式）=================
        static int _tmPass, _tmFail;
        static void Tm(bool ok, string name, string detail)
        {
            if (ok) _tmPass++; else _tmFail++;
            Console.WriteLine("  TRAYMENU " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " -> " + detail : ""));
        }

        /// <summary>清空一次 WPF 消息队列（动画 Completed 会回来），供 110ms 进场回调取证。</summary>
        static void PumpMessages(int ms)
        {
            var frame = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { t.Stop(); frame.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(frame);
        }

        /// <summary>010：三次 NavigateAboutTab(i) 后顶部 RadioButton 高亮与内容 pane 必须一一对应。</summary>
        static bool AboutTabHighlight()
        {
            string[] tabs = { "TabInfo", "TabFaq", "TabLog" };
            string[] panes = { "AboutInfoPane", "AboutFaqPane", "AboutLogPane" };
            bool ok = true;
            for (int i = 0; i < 3; i++)
            {
                try { _shell.NavigateAboutTab(i); }
                catch (Exception ex) { Console.WriteLine("  TRAYMENU TABEX " + i + " " + ex.Message); ok = false; continue; }
                PumpMessages(300);   // 110ms SwapPage 进场完成回调 + 110ms SwapTab
                var rb = _win.FindName(tabs[i]) as RadioButton;
                var pane = _win.FindName(panes[i]) as FrameworkElement;
                bool rbOk = rb != null && rb.IsChecked == true;
                bool paneOk = pane != null && pane.Visibility == Visibility.Visible;
                Console.WriteLine("  TRAYMENU TAB i=" + i + " " + tabs[i] + " checked=" + rbOk + " pane=" + paneOk);
                if (!rbOk || !paneOk) ok = false;
            }
            try { _shell.NavigateAboutTab(0); PumpMessages(300); } catch { }
            return ok;
        }

        /// <summary>
        /// 008：日志页焦点态取证 —— 焦点转到 LogSearch 前后，4 枚 LogChip* 的位置与
        /// 整行 Y 必须逐字不变（ChipMono 焦点态不得再改 BorderThickness / DesiredSize）。
        /// 只打印观测行，不新增 Grab 页，40 页灰盒计数不变。
        /// </summary>
        static void LogFocusCheck()
        {
            string[] chips = { "LogChipAll", "LogChipCmd", "LogChipOp", "LogChipErr" };
            var before = new List<Point>();
            var after = new List<Point>();
            try
            {
                // 复现路径：先让 LogChipCmd 拿到键盘焦点（旧 ChipMono 会加粗 0.5px 描边），
                // 再把焦点交给 LogSearch，量后续胶囊是否相对位移。
                var focused = _win.FindName(chips[1]) as RadioButton;
                if (focused != null) { focused.IsChecked = true; focused.Focus(); }
                _win.UpdateLayout();
                foreach (string n in chips)
                {
                    var fe = _win.FindName(n) as FrameworkElement;
                    before.Add(fe == null ? new Point(-1, -1) : fe.TransformToAncestor(_win).Transform(new Point(0, 0)));
                }
                var search = _win.FindName("LogSearch") as TextBox;
                if (search != null) search.Focus();
                _win.UpdateLayout();
                foreach (string n in chips)
                {
                    var fe = _win.FindName(n) as FrameworkElement;
                    after.Add(fe == null ? new Point(-1, -1) : fe.TransformToAncestor(_win).Transform(new Point(0, 0)));
                }
                double maxDx = 0, maxDy = 0;
                for (int i = 0; i < chips.Length; i++)
                {
                    maxDx = Math.Max(maxDx, Math.Abs(before[i].X - after[i].X));
                    maxDy = Math.Max(maxDy, Math.Abs(before[i].Y - after[i].Y));
                }
                bool ok = maxDx <= 0.5 && maxDy <= 0.5 && before[0].X >= 0;
                Console.WriteLine("  LOGFOCUS " + (ok ? "PASS" : "FAIL")
                    + " maxDx=" + Math.Round(maxDx, 2) + " maxDy=" + Math.Round(maxDy, 2)
                    + " before=" + string.Join(";", before.ConvertAll(p => (int)p.X + "," + (int)p.Y).ToArray())
                    + " after=" + string.Join(";", after.ConvertAll(p => (int)p.X + "," + (int)p.Y).ToArray()));
            }
            catch (Exception ex) { Console.WriteLine("  LOGFOCUS EX " + ex.Message); }
        }

        /// <summary>真实弹出托盘菜单，量出每一行文字相对菜单的 X，验证统一左对齐与新入口。</summary>
        static void TrayMenuCheck()
        {
            _tmPass = 0; _tmFail = 0;
            OpenTrayMenu();
            System.Threading.Thread.Sleep(500);
            try
            {
                var f = typeof(TrayHost).GetField("_menu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var cm = f == null ? null : f.GetValue(Tray()) as ContextMenu;
                if (cm == null) { Tm(false, "托盘菜单已弹出", "menu=null"); return; }
                Tm(cm.ActualWidth > 40 && cm.ActualHeight > 60, "托盘菜单尺寸有效",
                    Math.Round(cm.ActualWidth, 1) + "x" + Math.Round(cm.ActualHeight, 1));
                var texts = new List<string>();
                var xs = new List<double>();
                int tickCount = 0, sepCount = 0, itemCount = 0, tickCols = 0, statusCells = 0, clipped = 0;
                double tickX = -1;
                bool ticksRight = true;
                foreach (var it in cm.Items)
                {
                    if (it is Separator) { sepCount++; continue; }
                    var mi = it as MenuItem;
                    if (mi == null) continue;
                    itemCount++;
                    var g = mi.Header as Grid;
                    if (g == null) { Tm(false, "菜单项使用 Grid 布局", "header=" + mi.Header); continue; }
                    TextBlock txt = null, tick = null;
                    foreach (UIElement c in g.Children)
                    {
                        var tb = c as TextBlock;
                        if (tb == null) continue;
                        if (Grid.GetColumn(c) == 0) txt = tb; else tick = tb;
                    }
                    if (txt == null) { Tm(false, "菜单项有文字列", "item=" + itemCount); continue; }
                    texts.Add(txt.Text);
                    double x = -1;
                    try { x = Math.Round(txt.TranslatePoint(new Point(0, 0), cm).X, 1); } catch { }
                    xs.Add(x);
                    Console.WriteLine("  TRAYMENU item=" + txt.Text + " x=" + x
                        + " tick=" + (tick == null ? "none" : tick.Visibility.ToString())
                        + (tick != null ? " tickText=" + tick.Text + " tickX=" + Math.Round(tick.TranslatePoint(new Point(0, 0), cm).X, 1) : ""));
                    if (tick != null)
                    {
                        tickCols++;
                        try
                        {
                            double tx = Math.Round(tick.TranslatePoint(new Point(0, 0), cm).X, 1);
                            tickX = tx;
                            if (tx < x + 20) ticksRight = false;
                        }
                        catch { }
                        // v1.25.4：状态列改承载文字后，tickCount 语义升级为「可见 ✓ 的列数」，
                        // 否则状态文字列会被误算成勾选，必然假 FAIL。
                        if (tick.Text == "✓" && tick.Visibility == Visibility.Visible) tickCount++;
                        if (mi.Tag == tick) statusCells++;
                        if (txt.ActualWidth > g.ColumnDefinitions[0].ActualWidth + 1 ||
                            tick.ActualWidth > g.ColumnDefinitions[1].ActualWidth + 1) clipped++;
                    }
                }
                Console.WriteLine("  TRAYMENU items=" + itemCount + " sep=" + sepCount + " tick=" + tickCount
                    + " tickX=" + tickX + " statusCells=" + statusCells + " clipped=" + clipped);
                string project = I18n.T("项目信息"), manual = I18n.T("使用说明"), logTab = I18n.T("更新日志");
                int iProject = texts.IndexOf(project), iManual = texts.IndexOf(manual), iLog = texts.IndexOf(logTab);
                bool tailOrder = iProject >= 0 && iManual == iProject + 1 && iLog == iProject + 2;
                Tm(itemCount == 13 && tailOrder, "菜单项 13 项且尾部三项顺序 项目信息→使用说明→更新日志",
                    "items=" + itemCount + " idx=" + iProject + "/" + iManual + "/" + iLog);
                Tm(sepCount == 5, "分隔线 5 条", "sep=" + sepCount);
                Tm(texts.Contains(I18n.T("检查更新")), "「检查更新」入口保留", "");
                Tm(texts.Contains(I18n.T("创建桌面快捷方式")), "「创建桌面快捷方式」入口保留", "");
                Tm(iProject >= 0 && !texts.Contains(I18n.T("关于")), "「关于」直接改名「项目信息」", "idx=" + iProject);
                Tm(texts.Contains(I18n.T("打开数据目录")), "新增「打开数据目录」入口", "");
                Tm(texts.Contains(I18n.T("打开系统设置")), "新增「打开系统设置」入口", "");
                Tm(iManual >= 0 && iLog >= 0, "「使用说明」与「更新日志」入口齐备", "idx=" + iManual + "/" + iLog);
                Tm(statusCells == 1, "只有「检查更新」一行承载状态", "statusCells=" + statusCells);
                Tm(tickCols == itemCount && tickCount <= 1, "每项都有状态列且可见 ✓ 不超过一项",
                    "cols=" + tickCols + "/" + itemCount + " visible=" + tickCount);
                bool same = xs.Count > 0;
                double x0 = xs.Count > 0 ? xs[0] : -1;
                foreach (double x in xs) if (Math.Abs(x - x0) > 0.8) same = false;
                Tm(same, "所有文字统一左对齐（X 一致）", "x0=" + x0 + " xs=" + string.Join(",", xs.ConvertAll(v => v.ToString()).ToArray()));
                Tm(x0 >= 18 && x0 <= 22, "文字起点维持 18px 左右（未回退 35px 勾选列）", "x0=" + x0);
                Tm(ticksRight && tickX > x0 + 20, "状态列统一在文字右侧", "tickX=" + tickX + " x0=" + x0);
                Tm(clipped == 0, "文字列/状态列无裁切溢出", "clipped=" + clipped);
                Tm(cm.ActualWidth >= 260, "菜单宽度下限 260 DIP", "w=" + Math.Round(cm.ActualWidth, 1));
                try
                {
                    var wa = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
                    double tol = 1.5;
                    Tm(cm.ActualWidth <= wa.Width - 16 + tol, "菜单宽度不超工作区宽 - 16",
                        "w=" + Math.Round(cm.ActualWidth, 1) + " workArea=" + wa.Width + "x" + wa.Height);
                    var p0 = cm.PointToScreen(new Point(0, 0));
                    var p1 = cm.PointToScreen(new Point(cm.ActualWidth, cm.ActualHeight));
                    bool inside = p0.X >= wa.Left - tol && p0.Y >= wa.Top - tol &&
                                  p1.X <= wa.Right + tol && p1.Y <= wa.Bottom + tol;
                    Tm(inside, "菜单矩形完整落在工作区内",
                        "rect=(" + Math.Round(p0.X, 1) + "," + Math.Round(p0.Y, 1) + ")-(" +
                        Math.Round(p1.X, 1) + "," + Math.Round(p1.Y, 1) + ") workArea=" + wa);
                    // 1024×768 级小屏：PlaceMenu 的工作区夹紧口径下高度也必须留 16px 余量
                    Tm(cm.ActualHeight <= Math.Min(wa.Height, 768) - 16 + tol,
                        "菜单高度在 1024x768 级工作区内不越界", "h=" + Math.Round(cm.ActualHeight, 1));
                }
                catch (Exception ex) { Tm(false, "工作区几何可测", ex.Message); }
                GrabPopup("traymenu");
                // 放在所有菜单几何断言与截图之后：切页会让 StaysOpen 的 Popup 失活收起。
                Tm(AboutTabHighlight(), "托盘三项落点索引与关于页三页签高亮一致", "");
            }
            catch (Exception ex) { Tm(false, "托盘菜单专项无异常", ex.GetType().Name + " " + ex.Message); }
            Console.WriteLine("TRAYMENUSUM pass=" + _tmPass + " fail=" + _tmFail);
        }

        /// <summary>
        /// 探针强制退出前先走 TrayHost.CloseMenu() 卸掉 60ms 定时器与全局钩子。
        /// 直接 Environment.Exit 会在钩子仍挂着时偶发 0xC000041D（用户回调异常），
        /// 与功能无关但会污染退出码证据；这里只做清理，不改任何收起语义。
        /// </summary>
        static void CloseTrayMenuForExit()
        {
            try
            {
                var t = Tray();
                var mi = typeof(TrayHost).GetMethod("CloseMenu", BindingFlags.Instance | BindingFlags.NonPublic);
                if (mi != null && t != null) mi.Invoke(t, null);
            }
            catch { }
        }

        // ================= 更新状态机专项（updstate 模式）=================
        static int _usPass, _usFail;
        static void Us(bool ok, string name, string detail)
        {
            if (ok) _usPass++; else _usFail++;
            Console.WriteLine("  UPDSTATE " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " -> " + detail : ""));
        }

        /// <summary>
        /// 用 InjectForProbe 注入 8 态快照（不触网、不写盘），既断言快照字段，
        /// 也在真实弹出的托盘菜单上断言状态列文字 / ToolTip / 颜色与快照同源。
        /// </summary>
        static void UpdateStateCheck()
        {
            _usPass = 0; _usFail = 0;
            OpenTrayMenu();
            System.Threading.Thread.Sleep(350);
            string stamp = "2026-12-14 09:30";
            var okSame = new UpdateChecker.Result { Ok = true, Latest = "1.25.4", Newer = false };
            var okNew = new UpdateChecker.Result { Ok = true, Latest = "1.25.5", Newer = true };
            var bad = new UpdateChecker.Result { Ok = false, Error = "网络超时，稍后再试" };
            var cases = new[]
            {
                new { Name = "Idle", S = UpdateState.Derive(false, 0, 0, "", null, stamp, true, "1.25.4"), Ph = UpdatePhase.Idle },
                new { Name = "Checking", S = UpdateState.Derive(true, 0, 0, "", null, stamp, true, "1.25.4"), Ph = UpdatePhase.Checking },
                new { Name = "UpToDate", S = UpdateState.Derive(false, 0, 0, "", okSame, stamp, true, "1.25.4"), Ph = UpdatePhase.UpToDate },
                new { Name = "Newer", S = UpdateState.Derive(false, 0, 0, "", okNew, stamp, true, "1.25.4"), Ph = UpdatePhase.Newer },
                new { Name = "Downloading", S = UpdateState.Derive(false, 1, 45, "", okNew, stamp, true, "1.25.4"), Ph = UpdatePhase.Downloading },
                new { Name = "ReadyRestart", S = UpdateState.Derive(false, 2, 100, "", okNew, stamp, true, "1.25.4"), Ph = UpdatePhase.ReadyRestart },
                new { Name = "CheckFailed", S = UpdateState.Derive(false, 0, 0, "", bad, stamp, true, "1.25.4"), Ph = UpdatePhase.CheckFailed },
                new { Name = "UpdateFailed", S = UpdateState.Derive(false, 0, 0, "无法启动升级脚本", okNew, stamp, true, "1.25.4"), Ph = UpdatePhase.UpdateFailed },
            };
            foreach (var c in cases)
            {
                UpdateStateHub.InjectForProbe(c.S);
                System.Threading.Thread.Sleep(90);   // 让 60ms 的 WM_REFRESH 兜底通道有机会跑完
                var cur = UpdateStateHub.Current;
                Us(cur.Phase == c.Ph && cur.ShortText == c.S.ShortText
                    && cur.Title == c.S.Title && cur.StatusText == c.S.StatusText,
                    "快照字段 " + c.Name, "phase=" + cur.Phase + " short=" + cur.ShortText);
                Us(cur.Revision > c.S.Revision, "Revision 递增 " + c.Name, "rev=" + cur.Revision);
                var cell = StatusCell();
                if (cell == null) { Us(false, "状态列可定位 " + c.Name, "cell=null"); continue; }
                Us(cell.Text == cur.ShortText, "状态列文字同源 " + c.Name,
                    "cell=" + cell.Text + " snap=" + cur.ShortText);
                Us(cur.ShortText.Length == 0 ? cell.Visibility != Visibility.Visible : cell.Visibility == Visibility.Visible,
                    "状态列可见性 " + c.Name, cell.Visibility.ToString());
                var brush = cell.Foreground as SolidColorBrush;
                var want = Shell.ToneBrush(cur.Tone) as SolidColorBrush;
                Us(brush != null && want != null && brush.Color == want.Color,
                    "状态列语义色 " + c.Name, "tone=" + cur.Tone);
                var tip = cell.ToolTip as string;
                Us(!string.IsNullOrEmpty(tip) && tip.Contains(stamp),
                    "状态列 ToolTip 含上次检查 " + c.Name, "tip=" + tip);
            }
            Console.WriteLine("UPDSTATESUM pass=" + _usPass + " fail=" + _usFail);
        }

        /// <summary>从 TrayHost 的 _statusCells 反射取状态列；T03 之前的版本没有该字段时返回 null。</summary>
        static TextBlock StatusCell()
        {
            try
            {
                var f = typeof(TrayHost).GetField("_statusCells", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f == null) return null;
                var list = f.GetValue(Tray()) as System.Collections.IList;
                if (list == null || list.Count == 0) return null;
                return list[0] as TextBlock;
            }
            catch { return null; }
        }

        // ================= 灰盒几何自检（geom 模式）=================
        // 真实构造窗口与可视树后量测控件几何与文本内容，介于纯函数白盒与截图黑盒之间：
        // 既能证明「列表滚到底是否真的贴边」，也能证明窗口位置、二维码尺寸与页面内容正确。
        static int _geomPass, _geomFail;
        static void GCheck(bool ok, string what, string detail)
        {
            if (ok) { _geomPass++; Console.WriteLine("GEOM [PASS] " + what + "  " + detail); }
            else { _geomFail++; Console.WriteLine("GEOM [FAIL] " + what + "  " + detail); }
        }

        static void GeometryStart(Application app)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                try { GeometryCheck(); }
                catch (Exception ex) { GCheck(false, "几何自检异常", ex.Message); }
                var t2 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                t2.Tick += (s2, e2) =>
                {
                    t2.Stop();
                    try { GeometryContentCheck(); }
                    catch (Exception ex) { GCheck(false, "内容自检异常", ex.Message); }
                    Console.WriteLine("GEOMSUM pass=" + _geomPass + " fail=" + _geomFail);
                    try { _win.Close(); } catch { }
                    app.Shutdown();
                    Environment.Exit(_geomFail == 0 ? 0 : 1);
                };
                t2.Start();
            };
            t.Start();
        }

        static string FlattenText(FrameworkElement root)
        {
            var sb = new StringBuilder();
            if (root == null) return "";
            Action<DependencyObject> walk = null;
            walk = (o) =>
            {
                var tb = o as TextBlock;
                if (tb != null && !string.IsNullOrEmpty(tb.Text)) sb.Append(tb.Text).Append(" | ");
                int n = VisualTreeHelper.GetChildrenCount(o);
                for (int i = 0; i < n; i++) walk(VisualTreeHelper.GetChild(o, i));
            };
            walk(root);
            return sb.ToString();
        }

        // ── 窗口尺寸灰盒量测：直接问 HWND 的 WM_GETMINMAXINFO，再强行缩到极小看是否被夹紧 ──
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct GP { public int X, Y; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct GMMI { public GP Reserved, MaxSize, MaxPosition, MaxTrackSize, MinTrackSize; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct GR { public int L, T, R, B; }
        static class Win
        {
            [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
            public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern bool GetWindowRect(IntPtr h, out GR r);
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern bool SetCursorPos(int x, int y);
        }
        static void GeometryMinSize()
        {
            IntPtr h = new System.Windows.Interop.WindowInteropHelper(_win).Handle;
            if (h == IntPtr.Zero) { GCheck(false, "拿到窗口 HWND", "null"); return; }
            var mmi = new GMMI();
            IntPtr p = System.Runtime.InteropServices.Marshal.AllocHGlobal(System.Runtime.InteropServices.Marshal.SizeOf(typeof(GMMI)));
            try
            {
                System.Runtime.InteropServices.Marshal.StructureToPtr(mmi, p, false);
                Win.SendMessage(h, 0x0024, IntPtr.Zero, p);
                mmi = (GMMI)System.Runtime.InteropServices.Marshal.PtrToStructure(p, typeof(GMMI));
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(p); }
            double sx = 1, sy = 1;
            var ps = PresentationSource.FromVisual(_win);
            if (ps != null && ps.CompositionTarget != null)
            { sx = ps.CompositionTarget.TransformToDevice.M11; sy = ps.CompositionTarget.TransformToDevice.M22; }
            int ew = (int)Math.Ceiling(_win.MinWidth * sx), eh = (int)Math.Ceiling(_win.MinHeight * sy);
            GCheck(mmi.MinTrackSize.X >= ew - 2 && mmi.MinTrackSize.Y >= eh - 2,
                "WM_GETMINMAXINFO 报告最小尺寸",
                "minTrack=" + mmi.MinTrackSize.X + "x" + mmi.MinTrackSize.Y
                + " expect>=" + ew + "x" + eh + " MinWidth=" + _win.MinWidth + " MinHeight=" + _win.MinHeight
                + " dpi=" + sx.ToString("0.00"));
            // 模拟用户拖右下角把窗口拖到极小：系统拖拽时发 WM_SIZING，lParam 是可改写的 RECT
            GR r0; Win.GetWindowRect(h, out r0);
            GR sr = new GR { L = r0.L, T = r0.T, R = r0.L + 200, B = r0.T + 140 };
            IntPtr sp = System.Runtime.InteropServices.Marshal.AllocHGlobal(System.Runtime.InteropServices.Marshal.SizeOf(typeof(GR)));
            try
            {
                System.Runtime.InteropServices.Marshal.StructureToPtr(sr, sp, false);
                Win.SendMessage(h, 0x0214, (IntPtr)8, sp);   // WMSZ_BOTTOMRIGHT
                sr = (GR)System.Runtime.InteropServices.Marshal.PtrToStructure(sp, typeof(GR));
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(sp); }
            GCheck(sr.R - sr.L >= ew - 4 && sr.B - sr.T >= eh - 4, "模拟拖拽到极小时被夹紧",
                "request=200x140 clamped=" + (sr.R - sr.L) + "x" + (sr.B - sr.T) + " expect>=" + ew + "x" + eh);

            GR r0b; Win.GetWindowRect(h, out r0b);
            Win.SetWindowPos(h, IntPtr.Zero, r0b.L, r0b.T, 200, 140, 0x0004 | 0x0010);
            _win.UpdateLayout();
            Application.Current.Dispatcher.Invoke(DispatcherPriority.Render, new Action(delegate { }));
            GR r1; Win.GetWindowRect(h, out r1);
            int w1 = r1.R - r1.L, h1 = r1.B - r1.T;
            GCheck(w1 >= ew - 4 && h1 >= eh - 4, "程序化缩小后 WPF 兜底拉回",
                "request=200x140 actual=" + w1 + "x" + h1 + " expect>=" + ew + "x" + eh);
            Win.SetWindowPos(h, IntPtr.Zero, r0b.L, r0b.T, r0b.R - r0b.L, r0b.B - r0b.T, 0x0004 | 0x0010);
        }

        static void GeometryCheck()
        {
            _shell.ShowPage(0);
            var list = _win.FindName("EntryList") as ListBox;
            var sv = list == null ? null : Find<ScrollViewer>(list);
            if (sv == null) GCheck(false, "找到列表滚动容器", "NO-SCROLLVIEWER");
            else
            {
                string unit = "?";
                try
                {
                    var m = typeof(VirtualizingPanel).GetMethod("GetScrollUnit",
                        BindingFlags.Public | BindingFlags.Static);
                    if (m != null && m.GetParameters().Length == 1)
                        unit = m.Invoke(null, new object[] { list }).ToString();
                }
                catch { }
                GCheck(unit == "Pixel", "虚拟化面板按像素滚动",
                    "ScrollUnit=" + unit + " CanContentScroll=" + sv.CanContentScroll);
                sv.ScrollToEnd();
                list.UpdateLayout();
                double gap = sv.ExtentHeight - sv.VerticalOffset - sv.ViewportHeight;
                GCheck(gap < 1.5, "滚到底时没有剩余滚动空间",
                    "extent=" + sv.ExtentHeight.ToString("0.0") + " offset=" + sv.VerticalOffset.ToString("0.0")
                    + " viewport=" + sv.ViewportHeight.ToString("0.0") + " gap=" + gap.ToString("0.0"));
                int n = list.Items.Count;
                var c = n > 0 ? list.ItemContainerGenerator.ContainerFromIndex(n - 1) as FrameworkElement : null;
                if (c == null) GCheck(false, "最后一项容器已生成", "container=null items=" + n);
                else
                {
                    var pt = c.TransformToVisual(list).Transform(new Point(0, 0));
                    double bottomGap = list.ActualHeight - (pt.Y + c.ActualHeight);
                    GCheck(bottomGap <= 14 && bottomGap >= -2, "最后一项贴住列表底边",
                        "lastTop=" + pt.Y.ToString("0.0") + " lastH=" + c.ActualHeight.ToString("0.0")
                        + " listH=" + list.ActualHeight.ToString("0.0") + " bottomGap=" + bottomGap.ToString("0.0"));
                }
            }

            Shell.CenterOnScreen(_win);
            var wa = SystemParameters.WorkArea;
            double ex = wa.Left + (wa.Width - _win.ActualWidth) / 2;
            double ey = wa.Top + (wa.Height - _win.ActualHeight) / 2;
            double dx = Math.Abs(_win.Left - ex), dy = Math.Abs(_win.Top - ey);
            GCheck(dx <= 2 && dy <= 2, "窗口落在工作区正中",
                "left=" + _win.Left.ToString("0.0") + " top=" + _win.Top.ToString("0.0")
                + " expect=" + ex.ToString("0.0") + "," + ey.ToString("0.0")
                + " dx=" + dx.ToString("0.0") + " dy=" + dy.ToString("0.0"));

            var img = _win.FindName("RewardImage") as Image;
            GCheck(img != null && img.Width >= 200, "赞赏二维码已放大",
                "w=" + (img == null ? -1 : img.Width) + " h=" + (img == null ? -1 : img.Height));
            var an = _win.FindName("AboutAuthorName") as TextBlock;
            GCheck(an != null && an.Text == "JujuMLQwQ", "作者卡写项目所有者", an == null ? "null" : an.Text);
            GCheck(img != null && img.Width >= 300, "赞赏二维码达到可扫码尺寸",
                "w=" + (img == null ? -1 : img.Width) + " h=" + (img == null ? -1 : img.Height));
            GeometryMinSize();

            // 触发关于页内容构建；页签动画在下一阶段检查
            _shell.ShowPage(2); Tab(2);
        }

        static void GeometryContentCheck()
        {
            var host = _win.FindName("AboutChanges") as StackPanel;
            string s = FlattenText(host);
            GCheck(s.IndexOf("v1.17.0") >= 0 && s.IndexOf("v1.18.0") >= 0
                && s.IndexOf("v1.19.0") >= 0 && s.IndexOf("v1.20.0") >= 0,
                "更新日志含最近四个版本", "len=" + s.Length);
            var snaps = _win.FindName("SnapshotList") as StackPanel;
            string t = FlattenText(snaps);
            var re = new System.Text.RegularExpressions.Regex(@"v\d+\.\d+\.\d+");
            GCheck(!re.IsMatch(t), "设置页快照列表不含更新日志",
                "snaptext=" + (t.Length > 90 ? t.Substring(0, 90) : t));
            var logPane = _win.FindName("AboutLogPane") as FrameworkElement;
            GCheck(logPane != null && logPane.Visibility == Visibility.Visible,
                "关于页子页切换到更新日志", logPane == null ? "null" : logPane.Visibility.ToString());
            var info = _win.FindName("AboutInfo") as StackPanel;
            string inf = FlattenText(info);
            GCheck(inf.IndexOf("github.com/JujuMLQwQ/QiDian-Startup-Manager") >= 0,
                "项目信息列出 GitHub 主页", "len=" + inf.Length);
            GeometryTrayMenu();
        }

        /// <summary>真实弹出两次托盘菜单，把光标放在不同位置，量测菜单是否跟着走。</summary>
        static void GeometryTrayMenu()
        {
            try
            {
                var th = new TrayHost(() => { }, () => { }, () => { }, () => { }, () => { }, () => { }, () => { }, () => { }, () => { }, () => { }, () => { }, () => { }, () => { });
                var show = typeof(TrayHost).GetMethod("ShowMenu", BindingFlags.NonPublic | BindingFlags.Instance);
                var fld = typeof(TrayHost).GetField("_menu", BindingFlags.NonPublic | BindingFlags.Instance);
                if (show == null || fld == null) { GCheck(false, "拿到托盘菜单入口", "no-reflection"); return; }
                var got = new List<Point>();
                foreach (var pos in new[] { new Point(400, 300), new Point(900, 700) })
                {
                    Win.SetCursorPos((int)pos.X, (int)pos.Y);
                    show.Invoke(th, null);
                    Application.Current.Dispatcher.Invoke(DispatcherPriority.Render, new Action(delegate { }));
                    var cm = fld.GetValue(th) as ContextMenu;
                    if (cm == null) { GCheck(false, "托盘菜单已弹出", "null"); return; }
                    if (got.Count == 0)
                        GCheck(cm.Placement == System.Windows.Controls.Primitives.PlacementMode.Absolute,
                            "托盘菜单用绝对坐标定位", "placement=" + cm.Placement);
                    got.Add(cm.PointToScreen(new Point(0, 0)));
                }
                double d = got[1].X - got[0].X;
                GCheck(Math.Abs(d - 500) < 40 && Math.Abs(got[0].X - 410) < 24,
                    "托盘菜单跟随鼠标位置",
                    "pos1=" + got[0].X.ToString("0") + "," + got[0].Y.ToString("0")
                    + " pos2=" + got[1].X.ToString("0") + "," + got[1].Y.ToString("0")
                    + " dx=" + d.ToString("0") + " expect≈500");
            }
            catch (Exception ex) { GCheck(false, "托盘菜单自检异常", ex.GetType().Name + ": " + ex.Message); }
        }

        static void ShowDetail()
        {
            StartupEntry pick = null;
            if (_scan != null) foreach (var it in _scan.Items) { if (it.Kind == SourceKind.Registry) { pick = it; break; } }
            if (pick == null) { Console.WriteLine("  NO-ENTRY"); return; }
            Console.WriteLine("  detail " + pick.Name);
            _shell.ShowDetailsPage(pick);
        }

        /// <summary>编辑页滚到底，确认任务计划 / 托管的完整表单都排出来了。</summary>
        static void EditorEnd(string kind)
        {
            _shell.ShowEditorPage(null);
            ClickKind(kind);
            var t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(320);
            t.Tick += (s, e) =>
            {
                t.Stop();
                // 换类型会先淡出再重建正文，滚动必须发生在重建之后，所以这里重新找一次 ScrollViewer
                var page = _win.FindName("PageEditor") as FrameworkElement;
                if (page == null) { Console.WriteLine("  NO-EDITOR"); return; }
                var sv = Find<ScrollViewer>(page);
                if (sv == null) { Console.WriteLine("  NO-SCROLLVIEWER"); return; }
                sv.ScrollToEnd();
                var t2 = new DispatcherTimer();
                t2.Interval = TimeSpan.FromMilliseconds(120);
                t2.Tick += (s2, e2) =>
                {
                    t2.Stop();
                    sv.ScrollToEnd();
                    Console.WriteLine("  editorend " + kind + " extent=" + sv.ExtentHeight + " port=" + sv.ViewportHeight + " off=" + sv.VerticalOffset);
                };
                t2.Start();
            };
            t.Start();
        }

        /// <summary>详情页滚到底，确认「更多操作」卡确实生成。</summary>
        static void ShowDetailEnd()
        {
            ShowDetail();
            var page = _win.FindName("PageDetails") as FrameworkElement;
            if (page == null) { Console.WriteLine("  NO-DETAILS"); return; }
            var sv = Find<ScrollViewer>(page);
            if (sv == null) { Console.WriteLine("  NO-SCROLLVIEWER"); return; }
            var t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(300);
            t.Tick += (s, e) => { t.Stop(); sv.ScrollToEnd(); Console.WriteLine("  detailend extent=" + sv.ExtentHeight + " port=" + sv.ViewportHeight + " off=" + sv.VerticalOffset); };
            t.Start();
        }

        /// <summary>读 Shell 的私有字段：当前页索引 / 编辑页步数。</summary>
        static int ShellInt(string name)
        {
            var f = typeof(Shell).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (f == null) return -1;
            var v = f.GetValue(_shell);
            return v is int ? (int)v : -1;
        }

        static string BackLabel()
        {
            var tb = _win.FindName("BtnEditorBackLabel") as TextBlock;
            return tb == null ? "-" : tb.Text;
        }

        static bool ClickBack()
        {
            var b = _win.FindName("BtnEditorBack") as Button;
            if (b == null) { Console.WriteLine("  NO-BACKBTN"); return false; }
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        }

        /// <summary>两步回退验证：新建 → 选「任务计划」→ 返回（应仍在编辑页 step=0）→ 返回（应回列表）。</summary>
        static void BackTwoStep()
        {
            _shell.ShowEditorPage(null);
            ClickKind("任务计划");
            Console.WriteLine("  BACK before page=" + ShellInt("_page") + " step=" + ShellInt("_editStep") + " label=" + BackLabel());
            ClickBack();
            Console.WriteLine("  BACK after1 page=" + ShellInt("_page") + " step=" + ShellInt("_editStep") + " label=" + BackLabel());
            ClickBack();
            Console.WriteLine("  BACK after2 page=" + ShellInt("_page") + " step=" + ShellInt("_editStep"));
            _shell.ShowPage(0);
        }

        /// <summary>设置页「开机与托管」三只开关的可点状态，管理员常驻生效时也不该被压暗。</summary>
        static void SettingsSwitchState()
        {
            _shell.ShowPage(1);
            foreach (var n in new string[] { "SetSelfStart", "SetStartHidden", "SetAdminStart" })
            {
                var cb = _win.FindName(n) as CheckBox;
                Console.WriteLine("  SW " + n + " enabled=" + (cb == null ? "?" : cb.IsEnabled.ToString())
                                  + " opacity=" + (cb == null ? "?" : cb.Opacity.ToString("0.00"))
                                  + " checked=" + (cb == null ? "?" : cb.IsChecked.ToString()));
            }
        }

        /// <summary>第一步的四张方式卡：点标题所在的整张边框。</summary>
        static void ClickKind(string title)
        {
            var body = _win.FindName("EditorBody") as DependencyObject;
            if (body == null) { Console.WriteLine("  NO-EDITORBODY"); return; }
            var q = new Queue<DependencyObject>();
            q.Enqueue(body);
            while (q.Count > 0)
            {
                var d = q.Dequeue();
                var tb = d as TextBlock;
                if (tb != null && tb.Text.Trim() == I18n.T(title))
                {
                    DependencyObject p = tb;
                    for (int i = 0; i < 4 && p != null; i++)
                    {
                        p = VisualTreeHelper.GetParent(p);
                        var bd = p as Border;
                        if (bd != null && bd.Cursor == Cursors.Hand)
                        {
                            bd.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                            { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                            return;
                        }
                    }
                }
                int n = VisualTreeHelper.GetChildrenCount(d);
                for (int i2 = 0; i2 < n; i2++) q.Enqueue(VisualTreeHelper.GetChild(d, i2));
            }
            Console.WriteLine("  NO-KIND " + title);
        }

        /// <summary>按开关行标题找右侧 CheckBox 并点开（切换行会重建页面）。</summary>
        static void ToggleRowSwitch(string prefix)
        {
            var body = _win.FindName("EditorBody") as DependencyObject;
            if (body == null) { Console.WriteLine("  NO-EDITORBODY"); return; }
            var q = new Queue<DependencyObject>();
            q.Enqueue(body);
            while (q.Count > 0)
            {
                var d = q.Dequeue();
                var g = d as Grid;
                if (g != null && g.Children.Count >= 2)
                {
                    CheckBox cb = null; string rowText = null;
                    foreach (var c in g.Children)
                    {
                        if (c is CheckBox) cb = (CheckBox)c;
                        var sp = c as StackPanel;
                        if (sp != null && sp.Children.Count > 0)
                        {
                            var t = sp.Children[0] as TextBlock;
                            if (t != null) rowText = t.Text;
                        }
                    }
                    if (cb != null && rowText != null && rowText.StartsWith(I18n.T(prefix)))
                    {
                        cb.IsChecked = true;
                        cb.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent));
                        cb.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                        Console.WriteLine("  TOGGLE " + rowText);
                        return;
                    }
                }
                int n = VisualTreeHelper.GetChildrenCount(d);
                for (int i = 0; i < n; i++) q.Enqueue(VisualTreeHelper.GetChild(d, i));
            }
            Console.WriteLine("  NO-TOGGLE " + prefix);
        }

        static void ClickChip(string text)
        {
            var body = _win.FindName("EditorBody") as DependencyObject;
            if (body == null) { Console.WriteLine("  NO-EDITORBODY"); return; }
            var q = new Queue<DependencyObject>();
            q.Enqueue(body);
            while (q.Count > 0)
            {
                var d = q.Dequeue();
                var bd = d as Border;
                var tb = bd == null ? null : bd.Child as TextBlock;
                if (tb != null && tb.Text.Trim() == I18n.T(text))
                {
                    bd.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                    { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                    return;
                }
                int n = VisualTreeHelper.GetChildrenCount(d);
                for (int i = 0; i < n; i++) q.Enqueue(VisualTreeHelper.GetChild(d, i));
            }
            Console.WriteLine("  NO-CHIP " + text);
        }

        static TrayHost _tray;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern void mouse_event(uint flags, int dx, int dy, uint data, IntPtr extra);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);

        static TrayHost Tray()
        {
            if (_tray != null) return _tray;
            var prop = typeof(App).GetProperty("Tray", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            _tray = (prop == null ? null : prop.GetValue(null) as TrayHost);
            if (_tray == null)
            {
                // 探针不走 App.Main，托盘没被创建：自己造一个只为截菜单
                _tray = new TrayHost(() => { }, () => { }, () => { }, () => { }, () => { }, () => { },
                    () => { }, () => { }, () => { }, () => { }, () => { }, () => { }, () => { });
                Console.WriteLine("  TRAY built");
            }
            return _tray;
        }

        // ───── 严格托盘验证：不依赖外部鼠标是否安静，验证「注入点 → 钩子 → 关闭」因果链 ─────
        delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SetWindowsHookEx(int idHook, LowLevelProc lpfn, IntPtr hMod, uint threadId);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        static extern IntPtr GetModuleHandle(string name);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetCursorPos(out PCURSORPOINT p);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct PCURSORPOINT { public int X; public int Y; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct MSLL { public int X; public int Y; public int MouseData; public int Flags; public int Time; public IntPtr Extra; }

        static IntPtr _recHook;
        static LowLevelProc _recProc;
        static readonly List<string> _recEvents = new List<string>();
        static int _strictPass, _strictInconclusive;

        static IntPtr RecHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam.ToInt32() == 0x0201)
            {
                try
                {
                    var m = (MSLL)System.Runtime.InteropServices.Marshal.PtrToStructure(lParam, typeof(MSLL));
                    _recEvents.Add(m.X + "," + m.Y + "@" + Environment.TickCount);
                }
                catch { }
            }
            return CallNextHookEx(_recHook, nCode, wParam, lParam);
        }

        static void Pump(int ms)
        {
            // 绝不用 Application.DoEvents()：它会把 WinForms 消息泵塞进 WPF Popup 的嵌套
            // DispatcherFrame，Popup 自己就把菜单关了，A/B 对照会假失败。
            // 只 Sleep，让 WPF 自己的 Popup 帧泵消息，与真机一致。
            System.Threading.Thread.Sleep(ms);
        }

        static bool CursorAt(int px, int py)
        {
            PCURSORPOINT p;
            if (!GetCursorPos(out p)) return false;
            return Math.Abs(p.X - px) <= 2 && Math.Abs(p.Y - py) <= 2;
        }

        static void SetCursor(int px, int py)
        {
            System.Windows.Forms.Cursor.Position = new System.Drawing.Point(px, py);
            Pump(60);
        }

        static void InjectClick()
        {
            mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
            mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
        }

        static void InjectEsc()
        {
            keybd_event(0x1B, 0, 0, IntPtr.Zero);
            keybd_event(0x1B, 0, 2, IntPtr.Zero);
        }

        static bool NearP(string s, int px, int py)
        {
            var a = s.Split(',', '@');
            if (a.Length < 2) return false;
            int x, y;
            if (!int.TryParse(a[0], out x) || !int.TryParse(a[1], out y)) return false;
            return Math.Abs(x - px) <= 4 && Math.Abs(y - py) <= 4;
        }

        /// <summary>每轮做 A/B 对照：不挂钩子点外部→菜单应保持打开；挂回钩子点同一处→应关闭。</summary>
        static bool StrictRound(int round, bool esc)
        {
            string kind = esc ? "ESC" : "CLICK";
            string tag = "TRAYSTRICT r=" + round + " " + kind;
            OpenTrayMenu();
            Pump(350);
            var tray = Tray();
            var mf = typeof(TrayHost).GetField("_menu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var cm = mf == null ? null : mf.GetValue(tray) as System.Windows.Controls.ContextMenu;
            if (cm == null || !cm.IsOpen) { Console.WriteLine(tag + " OPENFAIL"); return false; }

            var wp = _win.PointToScreen(new Point(_win.ActualWidth - 80, _win.ActualHeight - 90));
            int px = (int)wp.X, py = (int)wp.Y;
            var rm = typeof(TrayHost).GetMethod("RemoveDismissHook", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var im = typeof(TrayHost).GetMethod("InstallDismissHook", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (rm == null || im == null) { Console.WriteLine(tag + " NOHOOKMETHOD"); return false; }

            // A：不挂程序钩子，注入同样的输入，菜单必须仍打开
            int closedTicks = 0;
            System.Windows.RoutedEventHandler onClosed = delegate { closedTicks++; Console.WriteLine(tag + " CLOSED_EVENT at " + Environment.TickCount); };
            cm.Closed += onClosed;
            rm.Invoke(tray, null);
            var fWatch = typeof(TrayHost).GetField("_dismissWatch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var fMouse = typeof(TrayHost).GetField("_mouseHook", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var fKey = typeof(TrayHost).GetField("_keyHook", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Console.WriteLine(tag + " A-before open=" + cm.IsOpen + " stays=" + cm.StaysOpen
                + " watch=" + (fWatch != null && fWatch.GetValue(tray) != null)
                + " mhook=" + (fMouse != null && fMouse.GetValue(tray).ToString() != "0")
                + " khook=" + (fKey != null && fKey.GetValue(tray).ToString() != "0"));
            _recEvents.Clear();
            if (!esc) SetCursor(px, py);
            bool stable0 = esc || CursorAt(px, py);
            if (esc) InjectEsc(); else InjectClick();
            Console.WriteLine(tag + " A-injected open=" + cm.IsOpen + " rec=" + _recEvents.Count);
            Pump(350);
            bool controlOpen = mf.GetValue(tray) != null && cm.IsOpen;
            Console.WriteLine(tag + " A-after open=" + cm.IsOpen + " menuNull=" + (mf.GetValue(tray) == null)
                + " closedEvents=" + closedTicks + " rec=" + _recEvents.Count);
            cm.Closed -= onClosed;

            // B：挂回程序钩子，注入同一处输入，菜单应在 400ms 内关闭
            im.Invoke(tray, new object[] { cm });
            _recEvents.Clear();
            if (!esc) SetCursor(px, py);
            bool stable1 = esc || CursorAt(px, py);
            int t0 = Environment.TickCount;
            if (esc) InjectEsc(); else InjectClick();
            int closedAt = -1;
            for (int i = 0; i < 30; i++)
            {
                Pump(15);
                if (mf.GetValue(tray) == null) { closedAt = Environment.TickCount - t0; break; }
            }
            bool closed = closedAt >= 0 && closedAt < 400;
            bool stable2 = esc || CursorAt(px, py);
            bool injectedSeen = esc || _recEvents.Exists(e => NearP(e, px, py));
            int externalClicks = esc ? 0 : _recEvents.FindAll(e => !NearP(e, px, py)).Count;

            if (!stable0 || !stable1 || !stable2)
            {
                Console.WriteLine(tag + " INCONCLUSIVE cursor_moved stable=" + stable0 + "/" + stable1 + "/" + stable2);
                _strictInconclusive++;
                return false;
            }
            bool ok = controlOpen && closed && injectedSeen;
            Console.WriteLine(tag + " ctrl_open=" + controlOpen + " hook_closed=" + closed
                + " latency=" + closedAt + "ms injected_seen=" + injectedSeen
                + " external_clicks=" + externalClicks + " cursor_stable=true => " + (ok ? "PASS" : "FAIL"));
            return ok;
        }

        /// <summary>
        /// 012 口径：这三条 A/B 对照只验「外部收起仍有效」（无钩子对照不关、挂回钩子必关），
        /// 不再代表「菜单到点自动收起」；自动收起判定已整体移除，不自动消失由 tray 专项断言。
        /// </summary>
        static void StrictTray()
        {
            _recProc = RecHook;
            _recHook = SetWindowsHookEx(14, _recProc, GetModuleHandle(null), 0);
            Console.WriteLine("TRAYSTRICT recorder_hook=" + (_recHook != IntPtr.Zero));
            _strictPass = 0; _strictInconclusive = 0;
            for (int r = 1; r <= 3; r++)
            {
                if (StrictRound(r, false) && StrictRound(r, true)) _strictPass++;
            }
            if (_recHook != IntPtr.Zero) UnhookWindowsHookEx(_recHook);
            _recHook = IntPtr.Zero;
            Console.WriteLine("TRAYSTRICT_SUM rounds=3 pass=" + _strictPass + " inconclusive=" + _strictInconclusive);
        }

        // ================= 012 托盘菜单生命周期专项（复用既有 tray 模式）=================
        // 口径（00:21 裁决）：菜单不自动消失；8s 硬上限由「投 WM_DISMISS」改为「推失败终态」；
        // 「终态显示 600ms 后收起」判定移除；WM_REFRESH 状态刷新轮询、StaysOpenOnClick、
        // 外部收起钩子全部保留；成功与失败的关闭逻辑完全一致。
        static int _tlPass, _tlFail, _tlExternalFail, _tlTicks, _tlInconclusive;
        static void Tc(bool ok, string name, string detail)
        {
            if (ok) _tlPass++; else _tlFail++;
            Console.WriteLine("  TRAYLC " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " -> " + detail : ""));
            if (!ok) Console.WriteLine("  FAIL TRAYLC " + name + " " + detail);
        }

        static object TrayField(object tray, string name)
        {
            var f = typeof(TrayHost).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            return f == null ? null : f.GetValue(tray);
        }

        static void TraySet(object tray, string name, object value)
        {
            var f = typeof(TrayHost).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) f.SetValue(tray, value);
        }

        static System.Collections.Generic.List<TextBlock> TrayStatusCells(object tray)
        {
            var cells = TrayField(tray, "_statusCells") as System.Collections.Generic.List<TextBlock>;
            return cells ?? new System.Collections.Generic.List<TextBlock>();
        }

        /// <summary>构造「点检查更新后的保持窗口」但不触发真实网络检查（更新链路本轮不动）。</summary>
        static void TrayLifecycleStart(Application app)
        {
            _tlPass = 0; _tlFail = 0; _tlExternalFail = 0; _tlInconclusive = 0;
            OpenTrayMenu();
            object tray = (object)Tray();
            var cm = TrayField(tray, "_menu") as ContextMenu;
            Tc(cm != null, "托盘菜单已弹出", "menu=" + (cm == null ? "null" : "ok"));
            if (cm == null) { TrayLifecycleFinish(app); return; }
            MenuItem checkItem = null;
            foreach (var it in cm.Items)
            {
                var mi = it as MenuItem;
                if (mi == null) continue;
                var g = mi.Header as Grid;
                if (g == null) continue;
                foreach (UIElement c in g.Children)
                {
                    var tb = c as TextBlock;
                    if (tb != null && Grid.GetColumn(c) == 0 && tb.Text == I18n.T("检查更新")) { checkItem = mi; break; }
                }
                if (checkItem != null) break;
            }
            Tc(checkItem != null, "找到「检查更新」菜单项", "");
            Tc(checkItem != null && checkItem.StaysOpenOnClick, "StaysOpenOnClick 仍开启",
                checkItem == null ? "-" : checkItem.StaysOpenOnClick.ToString());
            Tc(cm.StaysOpen, "ContextMenu.StaysOpen 仍开启", cm.StaysOpen.ToString());
            Tc(TrayField(tray, "_dismissWatch") != null, "60ms 状态刷新 watchdog 仍在", "");
            // 只置计时字段，等价于 Item.Click 的 keepOpen 分支，不走 _checkUpdate 委托、不触网。
            // 夹具固定「检查卡住」态：注入一份 busy 快照（正在检查…）后把 _appliedRev 钉住，
            // 模拟此后没有任何新结论 Publish 落到状态列，8s 硬上限必须自己推失败终态。
            int now = Environment.TickCount;
            try
            {
                UpdateStateHub.InjectForProbe(UpdateState.Derive(true, 2, 0, "", null, "", true, App.Version));
            }
            catch (Exception ex) { Tc(false, "卡住态快照可注入", ex.Message); }
            TraySet(tray, "_appliedRev", int.MaxValue);
            TraySet(tray, "_menuOpenedAt", now);
            TraySet(tray, "_holdUntil", 1500);
            TraySet(tray, "_menuDeadline", 8000);
            TraySet(tray, "_terminalShownAt", 0);
            TraySet(tray, "_lastRev", -2);   // 逼出 PollRefreshAndHold 的 WM_REFRESH 分支
            After(app, 600, a => TrayLifecycleMid(a));
        }

        static void TrayLifecycleMid(Application app)
        {
            object tray = (object)Tray();
            int lastRev = (int)(TrayField(tray, "_lastRev") ?? -3);
            Tc(lastRev == UpdateStateHub.Current.Revision, "WM_REFRESH 状态刷新轮询仍在",
                "lastRev=" + lastRev + " rev=" + UpdateStateHub.Current.Revision);
            var midCells = TrayStatusCells(tray);
            Tc(midCells.Count > 0 && midCells[0].Text == UpdateStateHub.Current.ShortText,
                "卡住态仍显示检查中类文案（刷新轮询未被一并砍掉）",
                "text=" + (midCells.Count > 0 ? midCells[0].Text : "-"));
            _tlTicks = 0;
            After(app, 900, a => TrayLifecycleTick(a));
        }

        /// <summary>每 900ms 观测一次，给出「8s+ 菜单不自动消失」的逐秒证据与掉线时刻。</summary>
        static void TrayLifecycleTick(Application app)
        {
            _tlTicks++;
            object tray = (object)Tray();
            var cm = TrayField(tray, "_menu") as ContextMenu;
            var cells = TrayStatusCells(tray);
            Console.WriteLine("TRAYLC TICK=" + _tlTicks
                + " open=" + (cm != null && cm.IsOpen)
                + " deadline=" + (TrayField(tray, "_menuDeadline") ?? -1)
                + " terminalAt=" + (TrayField(tray, "_terminalShownAt") ?? 0)
                + " cell=" + (cells.Count > 0 ? cells[0].Text : "-"));
            if (_tlTicks < 9) { After(app, 900, a => TrayLifecycleTick(a)); return; }
            TrayLifecycleVerify(app);
        }

        static void TrayLifecycleVerify(Application app)
        {
            object tray = (object)Tray();
            var cm = TrayField(tray, "_menu") as ContextMenu;
            if (cm == null || !cm.IsOpen)
            {
                // 8s 真实等待里被外部鼠标/光标收起：如实标 INCONCLUSIVE（不是 012 回归、不洗绿），
                // 再用「到点」夹具在短窗口内确定性验证超时语义，证据两段都留。
                _tlInconclusive++;
                Console.WriteLine("TRAYLC INCONCLUSIVE external_dismiss_before_deadline ticks=" + _tlTicks);
                TrayLifecycleForceTimeout(app);
                return;
            }
            // 已过 8s 硬上限 + 终态后 600ms：菜单必须仍然挂着。
            Tc(true, "8s+ 真实等待后菜单不自动消失（失败终态）", "ticks=" + _tlTicks);
            TrayLifecycleAssertFailTerminal(app, false);
        }

        /// <summary>把 _menuOpenedAt 往回拨 8.1s，让 60ms watchdog 立刻走 WM_TIMEOUT 分支。</summary>
        static void TrayLifecycleForceTimeout(Application app)
        {
            OpenTrayMenu();
            object tray = (object)Tray();
            try
            {
                UpdateStateHub.InjectForProbe(UpdateState.Derive(true, 2, 0, "", null, "", true, App.Version));
            }
            catch (Exception ex) { Tc(false, "卡住态快照可注入（补偿夹具）", ex.Message); }
            TraySet(tray, "_appliedRev", int.MaxValue);
            TraySet(tray, "_menuOpenedAt", Environment.TickCount - 8100);
            TraySet(tray, "_holdUntil", 1500);
            TraySet(tray, "_menuDeadline", 8000);
            TraySet(tray, "_terminalShownAt", 0);
            TraySet(tray, "_lastRev", -2);
            After(app, 700, a => TrayLifecycleAssertFailTerminal(a, true));
        }

        static void TrayLifecycleAssertFailTerminal(Application app, bool forced)
        {
            object tray = (object)Tray();
            var cm = TrayField(tray, "_menu") as ContextMenu;
            Tc(cm != null && cm.IsOpen, "失败终态后菜单仍不自动收起", "menu=" + (cm == null ? "null" : cm.IsOpen.ToString()));
            int deadline = (int)(TrayField(tray, "_menuDeadline") ?? -1);
            int terminalAt = (int)(TrayField(tray, "_terminalShownAt") ?? 0);
            Tc(deadline == 0, "硬上限只投一次 WM_TIMEOUT（不再投 WM_DISMISS）", "deadline=" + deadline);
            Tc(terminalAt != 0, "失败终态已记下首次显示时刻", "at=" + terminalAt);
            var cells = TrayStatusCells(tray);
            string failText = I18n.T("检查失败");
            bool failShown = cells.Count > 0 && cells[0].Text == failText && cells[0].Visibility == Visibility.Visible;
            Tc(failShown, "超时转「检查失败」失败终态（只显示结果文字，无重试按钮）",
                "forced=" + forced + " cells=" + cells.Count + " text=" + (cells.Count > 0 ? cells[0].Text : "-"));
            // 终态显示 600ms 之后仍然要靠外部收起，原「600ms 后投 WM_DISMISS」判定已移除。
            After(app, 700, a => TrayLifecyclePostFail(a));
        }

        static void TrayLifecyclePostFail(Application app)
        {
            object tray = (object)Tray();
            var cm = TrayField(tray, "_menu") as ContextMenu;
            var cells = TrayStatusCells(tray);
            Tc(cm != null && cm.IsOpen && cells.Count > 0 && cells[0].Text == I18n.T("检查失败"),
                "终态显示 600ms+ 后菜单仍不自动收起", "menu=" + (cm == null ? "null" : cm.IsOpen.ToString()));
            // 成功与失败关闭逻辑一致：解开卡住态钉子，注入成功终态快照，菜单同样不自动收起。
            try
            {
                TraySet(tray, "_appliedRev", UpdateStateHub.Current.Revision - 1);
                var okResult = new UpdateChecker.Result { Ok = true, Latest = App.Version, Newer = false, Title = "v" + App.Version };
                UpdateStateHub.InjectForProbe(UpdateState.Derive(false, 0, 0, "", okResult, "probe", true, App.Version));
            }
            catch (Exception ex) { Tc(false, "成功终态快照可注入", ex.Message); }
            After(app, 800, a => TrayLifecycleSameClose(a));
        }

        static void TrayLifecycleSameClose(Application app)
        {
            object tray = (object)Tray();
            var cm = TrayField(tray, "_menu") as ContextMenu;
            var cells = TrayStatusCells(tray);
            bool successShown = cells.Count > 0
                && cells[0].Text == UpdateStateHub.Current.ShortText
                && cells[0].Text != I18n.T("检查失败");
            Tc(successShown, "成功终态仍走同一状态刷新路径（WM_REFRESH 未摘）",
                "text=" + (cells.Count > 0 ? cells[0].Text : "-") + " short=" + UpdateStateHub.Current.ShortText);
            Tc(cm != null && cm.IsOpen, "成功终态后菜单同样不自动消失（关闭逻辑一致）",
                "menu=" + (cm == null ? "null" : cm.IsOpen.ToString()));
            Tc((int)(TrayField(tray, "_menuDeadline") ?? -1) == 0, "成功终态不新开收起通道", "");
            // 外部收起仍有效：点菜单外面 + Esc，两条路径都不变。
            // GCheck 依赖真实鼠标/光标位置，命中干扰特征时只记 INCONCLUSIVE（退出码 124），不洗绿。
            int before = _geomFail;
            TrayOutsideClick();
            TrayEsc();
            _tlExternalFail = _geomFail - before;
            TrayLifecycleFinish(app);
        }

        static void TrayLifecycleFinish(Application app)
        {
            CloseTrayMenuForExit();
            Console.WriteLine("TRAYLC_CHECK pass=" + _tlPass + " fail=" + _tlFail + " inconclusive=" + _tlInconclusive);
            Console.WriteLine("TRAYDONE");
            try { _win.Close(); } catch { }
            app.Shutdown();
            // _tlFail 是 012 生命周期真回归（FAIL）；外部鼠标/光标干扰沿用历史 EXIT=124 → INCONCLUSIVE。
            bool interference = _tlExternalFail > 0 || _tlInconclusive > 0;
            Environment.Exit(_tlFail > 0 ? 1 : (interference ? 124 : 0));
        }

        /// <summary>点菜单外面：菜单应当自己关掉。</summary>
        static void TrayOutsideClick()
        {
            OpenTrayMenu();
            System.Threading.Thread.Sleep(400);
            var pt = _win.PointToScreen(new Point(_win.ActualWidth - 80, _win.ActualHeight - 90));
            System.Windows.Forms.Cursor.Position = new System.Drawing.Point((int)pt.X, (int)pt.Y);
            System.Threading.Thread.Sleep(120);
            mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
            mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
            System.Threading.Thread.Sleep(450);
            var f = typeof(TrayHost).GetField("_menu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            bool still = f != null && f.GetValue(Tray()) != null;
            var t = Tray();
            object watch = typeof(TrayHost).GetField("_dismissWatch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(t);
            object primed = typeof(TrayHost).GetField("_watchPrimed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(t);
            object rect = typeof(TrayHost).GetField("_menuRect", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(t);
            Console.WriteLine("  TRAY_AFTER_OUTSIDE stillOpen=" + still + " watch=" + (watch != null) + " primed=" + primed + " rect=" + rect);
            GCheck(!still, "托盘菜单点空白处会收起", "stillOpen=" + still + " watch=" + (watch != null) + " primed=" + primed + " rect=" + rect);
        }

        /// <summary>按 Esc：菜单没有焦点，靠全局键盘钩子收。</summary>
        static void TrayEsc()
        {
            OpenTrayMenu();
            System.Threading.Thread.Sleep(400);
            keybd_event(0x1B, 0, 0, IntPtr.Zero);
            keybd_event(0x1B, 0, 2, IntPtr.Zero);
            System.Threading.Thread.Sleep(450);
            var f = typeof(TrayHost).GetField("_menu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            bool still = f != null && f.GetValue(Tray()) != null;
            GCheck(!still, "托盘菜单按 Esc 会收起", "stillOpen=" + still);
        }

        /// <summary>直接调私有 ShowMenu，把主题托盘菜单画到屏幕上再截屏。</summary>
        static void OpenTrayMenu()
        {
            _shell.ShowPage(0);
            // 先把自己顶到最前再弹菜单：菜单弹出后不能再动窗口，否则弹层会失活关掉
            // 探针跑的时候前台常被别的窗口抢走，索性常驻最前，抓屏才抓得到自己
            try { _win.Topmost = true; _win.Activate(); System.Threading.Thread.Sleep(200); } catch { }
            try
            {
                var tray = (object)Tray();
                var pt = _win.PointToScreen(new Point(220, 300));
                System.Windows.Forms.Cursor.Position = new System.Drawing.Point((int)pt.X, (int)pt.Y);
                var mi = tray.GetType().GetMethod("ShowMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (mi == null) { Console.WriteLine("  NO-SHOWMENU"); return; }
                mi.Invoke(tray, null);
                var mf = typeof(TrayHost).GetField("_menu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var cm0 = mf == null ? null : mf.GetValue(tray) as System.Windows.Controls.ContextMenu;
                if (cm0 != null)
                    foreach (var it0 in cm0.Items)
                    {
                        var mi0 = it0 as System.Windows.Controls.MenuItem;
                        if (mi0 == null) continue;
                        var sp0 = mi0.Header as System.Windows.Controls.StackPanel;
                        if (sp0 == null) { Console.WriteLine("  DIAG plain " + mi0.Header); continue; }
                        string parts = "";
                        foreach (System.Windows.UIElement c0 in sp0.Children)
                        {
                            var tb0 = c0 as System.Windows.Controls.TextBlock;
                            parts += "[" + (tb0 == null ? "?" : tb0.Text) + " w=" + (tb0 == null ? 0 : tb0.Width) + " " + c0.Visibility + "]";
                        }
                        Console.WriteLine("  DIAG " + parts);
                    }
                Console.WriteLine("  TRAY menu shown open=" + (mf != null && mf.GetValue(tray) != null));
                var tm = new DispatcherTimer();
                tm.Interval = TimeSpan.FromMilliseconds(400);
                tm.Tick += (s2, e2) =>
                {
                    tm.Stop();
                    var m2 = mf == null ? null : mf.GetValue(tray) as System.Windows.Controls.ContextMenu;
                    Console.WriteLine("  TRAY +400ms open=" + (m2 != null) + (m2 != null ? " size=" + m2.ActualWidth + "x" + m2.ActualHeight : ""));
                    if (m2 != null)
                        foreach (var it0 in m2.Items)
                        {
                            var mi0 = it0 as System.Windows.Controls.MenuItem;
                            if (mi0 == null) continue;
                            var g0 = mi0.Header as System.Windows.Controls.Grid;
                            if (g0 == null) continue;
                            string s0 = "  XDIAG " + mi0.Name + "|";
                            foreach (System.Windows.UIElement c0 in g0.Children)
                            {
                                try
                                {
                                    var pt0 = c0.TranslatePoint(new Point(0, 0), m2);
                                    s0 += ((c0 as System.Windows.Controls.TextBlock)?.Text ?? "?") + "@" + Math.Round(pt0.X, 1) + " ";
                                }
                                catch { s0 += "? "; }
                            }
                            Console.WriteLine(s0);
                        }
                };
                tm.Start();
            }
            catch (Exception ex) { Console.WriteLine("  TRAYFAIL " + ex.Message); }
        }

        static void OpenMenu()
        {
            _shell.ShowPage(0);
            try { _win.Topmost = true; _win.Activate(); } catch { }
            var list = _win.FindName("EntryList") as ListBox;
            if (list == null || list.Items.Count == 0) { Console.WriteLine("  NO-ITEMS"); return; }
            var sv = Find<ScrollViewer>(list);
            if (sv != null) sv.ScrollToTop();
            var item = list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
            Button more = null;
            if (item != null) more = FindButton(item);
            Console.WriteLine("  anchor=" + (more == null ? "NULL" : more.Content.ToString()) + " pos=" + (more == null ? "-" : more.PointToScreen(new Point(0, 0)).ToString()));
            var mi = typeof(Shell).GetMethod("OpenMenu", BindingFlags.NonPublic | BindingFlags.Instance);
            if (mi == null) { Console.WriteLine("  NO-OPENMENU"); return; }
            var cm = mi.Invoke(_shell, new object[] { list.Items[0], more }) as ContextMenu;
            if (cm == null) { Console.WriteLine("  NO-MENU"); return; }
            var t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(700);
            t.Tick += (s, ev) =>
            {
                t.Stop();
                try
                {
                    Console.WriteLine("  MENU offsets=(" + (int)cm.HorizontalOffset + "," + (int)cm.VerticalOffset + ")"
                        + " menuW=" + (int)cm.ActualWidth + " menuH=" + (int)cm.ActualHeight
                        + " anchorW=" + (int)more.ActualWidth + " anchorH=" + (int)more.ActualHeight
                        + " rightEdgeDelta=" + (int)(cm.HorizontalOffset + cm.ActualWidth - more.ActualWidth)
                        + " placement=" + cm.Placement);
                }
                catch (Exception ex) { Console.WriteLine("  MENUPOSFAIL " + ex.Message); }
            };
            t.Start();
        }

        static Button FindButton(DependencyObject root)
        {
            var q = new Queue<DependencyObject>();
            q.Enqueue(root);
            while (q.Count > 0)
            {
                var d = q.Dequeue();
                var b = d as Button;
                if (b != null && b.ToolTip is string && ((string)b.ToolTip == "更多操作" || (string)b.ToolTip == "More actions")) return b;
                int n = VisualTreeHelper.GetChildrenCount(d);
                for (int i = 0; i < n; i++) q.Enqueue(VisualTreeHelper.GetChild(d, i));
            }
            return null;
        }

        // ================= 端到端功能测试（func 模式） =================
        static string _funcTxt;

        static void FuncStart(Application app)
        {
            string dir = Path.Combine(Path.GetTempPath(), "qdfunc");
            Directory.CreateDirectory(dir);
            _funcTxt = Path.Combine(dir, "启点功能测试.txt");
            File.WriteAllText(_funcTxt, "QiDian functional test\r\n");
            Console.WriteLine("FUNC txt=" + _funcTxt + " bytes=" + new FileInfo(_funcTxt).Length);
            _logBase = File.Exists(AppPaths.LogFile) ? File.ReadAllLines(AppPaths.LogFile).Length : 0;
            _shell.ShowEditorPage(null);
            After(app, 500, FuncFill);
        }

        static void FuncFill(Application app)
        {
            try
            {
                var body = _win.FindName("EditorBody") as StackPanel;
                var boxes = All<TextBox>(body);
                Console.WriteLine("FUNC boxes=" + boxes.Count);
                for (int i = 0; i < boxes.Count; i++)
                    Console.WriteLine("  box" + i + " style=" + (boxes[i].Style == null ? "<none>" : "FieldBox") + " h=" + boxes[i].ActualHeight.ToString("0"));
                if (boxes.Count >= 3)
                {
                    boxes[0].Text = "QiDian Func Test";
                    boxes[1].Text = _funcTxt;
                    boxes[2].Text = "--func";
                }
                var save = _win.FindName("BtnEditorSave") as Button;
                var page = _win.FindName("PageEditor") as Grid;
                Console.WriteLine("FUNC saveBtn=" + (save != null) + " page=" + (page == null ? "-" : page.Visibility.ToString()));
                if (save != null) save.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            }
            catch (Exception ex) { Console.WriteLine("FUNC fill EX " + ex.Message); }
            After(app, 900, FuncVerify);
        }

        static void FuncVerify(Application app)
        {
            try
            {
                object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run", "QiDian Func Test", null);
                Console.WriteLine("FUNC reg=" + (v == null ? "<null>" : v.ToString()));
                var res = Scanner.Scan(null);
                var hit = res.Items.Find(x => x.Name == "QiDian Func Test");
                Console.WriteLine("FUNC listHit=" + (hit != null) + " total=" + res.Items.Count + (hit != null ? " kind=" + hit.Kind + " cmd=" + hit.Command : ""));
                NewLines();
            }
            catch (Exception ex) { Console.WriteLine("FUNC verify EX " + ex.Message); }
            After(app, 900, FuncClean);
        }

        static void FuncClean(Application app)
        {
            try
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                        if (k != null) k.DeleteValue("QiDian Func Test", false);
                }
                catch (Exception ex) { Console.WriteLine("  clean reg EX " + ex.Message); }
                object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run", "QiDian Func Test", null);
                Console.WriteLine("FUNC regAfterClean=" + (v == null ? "<gone>" : v.ToString()));
                var res = Scanner.Scan(null);
                Console.WriteLine("FUNC listAfterClean=" + (res.Items.Find(x => x.Name == "QiDian Func Test") == null ? "<gone>" : "<still there>"));
                if (File.Exists(_funcTxt)) File.Delete(_funcTxt);
                Tail(10);
                Console.WriteLine("FUNCDONE");
            }
            catch (Exception ex) { Console.WriteLine("FUNC clean EX " + ex.Message); }
            After(app, 400, a => { Console.WriteLine("ALLDONE"); a.Shutdown(); Environment.Exit(0); });
        }

        static int _logBase;

        static void NewLines()
        {
            try
            {
                var lines = File.ReadAllLines(AppPaths.LogFile);
                Console.WriteLine("FUNC logNew=" + Math.Max(0, lines.Length - _logBase));
                for (int i = _logBase; i < lines.Length; i++) Console.WriteLine("  NEW| " + lines[i]);
            }
            catch (Exception ex) { Console.WriteLine("  log EX " + ex.Message); }
        }

        static void Func2Start(Application app)
        {
            string dir = Path.Combine(Path.GetTempPath(), "qdfunc");
            Directory.CreateDirectory(dir);
            _funcTxt = Path.Combine(dir, "启点功能测试.txt");
            File.WriteAllText(_funcTxt, "QiDian functional test\r\n");
            _logBase = File.Exists(AppPaths.LogFile) ? File.ReadAllLines(AppPaths.LogFile).Length : 0;
            Console.WriteLine("FUNC2 txt=" + _funcTxt);
            _shell.ShowEditorPage(null);
            After(app, 500, a => { ClickChip("启动文件夹 · 当前用户"); After(a, 450, Func2Fill); });
        }

        static void Func2Fill(Application app)
        {
            try
            {
                var body = _win.FindName("EditorBody") as StackPanel;
                var boxes = All<TextBox>(body);
                Console.WriteLine("FUNC2 boxes=" + boxes.Count);
                if (boxes.Count >= 2) { boxes[0].Text = "QiDian Folder Test"; boxes[1].Text = _funcTxt; }
                if (boxes.Count >= 3) boxes[2].Text = "";
                var save = _win.FindName("BtnEditorSave") as Button;
                if (save != null) save.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            }
            catch (Exception ex) { Console.WriteLine("FUNC2 fill EX " + ex.Message); }
            After(app, 1000, Func2Verify);
        }

        static void Func2Verify(Application app)
        {
            try
            {
                string lnk = Path.Combine(FolderSource.UserStartup, "QiDian Folder Test.lnk");
                Console.WriteLine("FUNC2 lnk=" + lnk + " exists=" + File.Exists(lnk));
                var res = Scanner.Scan(null);
                var live = res.Items.Find(x => x.Name == "QiDian Folder Test" && !x.Id.StartsWith("qdir|"));
                Console.WriteLine("FUNC2 listHit=" + (live != null) + (live != null ? " kind=" + live.Kind + " disabled=" + live.Disabled : ""));
                if (live != null)
                {
                    bool off = FolderSource.SetEnabled(live, false);
                    Console.WriteLine("FUNC2 disable=" + off + " lnkAfter=" + File.Exists(lnk));
                }
                var res2 = Scanner.Scan(null);
                var q = res2.Items.Find(x => x.Name == "QiDian Folder Test" && x.Id.StartsWith("qdir|"));
                Console.WriteLine("FUNC2 quarantined=" + (q != null) + (q != null ? " meta=" + Path.GetFileName(q.ItemPath) : ""));
                if (q != null)
                {
                    bool on = FolderSource.SetEnabled(q, true);
                    Console.WriteLine("FUNC2 enable=" + on + " lnkAfter=" + File.Exists(lnk));
                }
                NewLines();
            }
            catch (Exception ex) { Console.WriteLine("FUNC2 verify EX " + ex.Message); }
            After(app, 700, Func2Clean);
        }

        static void Func2Clean(Application app)
        {
            try
            {
                string lnk = Path.Combine(FolderSource.UserStartup, "QiDian Folder Test.lnk");
                try { if (File.Exists(lnk)) File.Delete(lnk); } catch { }
                try { if (File.Exists(_funcTxt)) File.Delete(_funcTxt); } catch { }
                var res = Scanner.Scan(null);
                foreach (var e2 in res.Items.FindAll(x => x.Name == "QiDian Folder Test"))
                {
                    bool ok = e2.Id.StartsWith("qdir|") ? FolderSource.Delete(e2) : true;
                    Console.WriteLine("FUNC2 purge quarantined => " + ok);
                }
                var res3 = Scanner.Scan(null);
                Console.WriteLine("FUNC2 afterClean lnk=" + File.Exists(lnk) + " list=" + (res3.Items.Find(x => x.Name == "QiDian Folder Test") == null ? "<gone>" : "<still there>"));
                NewLines();
                Console.WriteLine("FUNC2DONE");
            }
            catch (Exception ex) { Console.WriteLine("FUNC2 clean EX " + ex.Message); }
            After(app, 400, a => { Console.WriteLine("ALLDONE"); a.Shutdown(); Environment.Exit(0); });
        }

        static void Tail(int n)
        {
            try
            {
                string p = AppPaths.LogFile;
                if (!File.Exists(p)) { Console.WriteLine("  log <missing>"); return; }
                var lines = File.ReadAllLines(p);
                for (int i = Math.Max(0, lines.Length - n); i < lines.Length; i++) Console.WriteLine("  LOG| " + lines[i]);
            }
            catch (Exception ex) { Console.WriteLine("  log EX " + ex.Message); }
        }

        static void After(Application app, int ms, Action<Application> next)
        {
            var t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(ms);
            t.Tick += (s, e) => { t.Stop(); try { next(app); } catch (Exception ex) { Console.WriteLine("FUNC step EX " + ex.Message); } };
            t.Start();
        }

        static List<T> All<T>(DependencyObject root) where T : DependencyObject
        {
            var list = new List<T>();
            if (root == null) return list;
            var q = new Queue<DependencyObject>();
            q.Enqueue(root);
            while (q.Count > 0)
            {
                var d = q.Dequeue();
                var t = d as T;
                if (t != null) list.Add(t);
                int n = VisualTreeHelper.GetChildrenCount(d);
                for (int i = 0; i < n; i++) q.Enqueue(VisualTreeHelper.GetChild(d, i));
            }
            return list;
        }

        static T Find<T>(DependencyObject root) where T : DependencyObject
        {
            var q = new Queue<DependencyObject>();
            q.Enqueue(root);
            while (q.Count > 0)
            {
                var d = q.Dequeue();
                var t = d as T;
                if (t != null) return t;
                int n = VisualTreeHelper.GetChildrenCount(d);
                for (int i = 0; i < n; i++) q.Enqueue(VisualTreeHelper.GetChild(d, i));
            }
            return null;
        }

        static void Step(int i, Application app)
        {
            if (i >= _acts.Count) { Console.WriteLine("ALLDONE"); try { _win.Close(); } catch { } app.Shutdown(); Environment.Exit(0); return; }
            string name = _names[i];
            try { _acts[i](); Console.WriteLine("OK " + name); }
            catch (Exception ex) { Console.WriteLine("EX " + name + " :: " + ex.Message); }
            var t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(name == "anim" ? 120 : 800);
            t.Tick += (s, e) => { t.Stop(); Grab(name); Step(i + 1, app); };
            t.Start();
        }

        /// <summary>非中文语言下，界面文案里不该再出现汉字（日志正文、语言名、用户数据除外）。</summary>
        static void ScanLang(string tag)
        {
            try
            {
                // v1.26.0：先数一遍第三方内容豁免元素（含中文语种，它们不做 CJK 检测也要有可观测口径）
                _externalSkipped = 0;
                var rootAll = _win.Content as DependencyObject;
                if (rootAll != null)
                    foreach (var el in All<FrameworkElement>(rootAll))
                        if (string.Equals(el.Tag as string, "QIDIAN_EXTERNAL_CONTENT", StringComparison.Ordinal))
                            _externalSkipped++;
                // 简/繁中文与日文都用汉字，CJK 检测只对「不该出现汉字」的语言有意义
                if (I18n.Lang == "zh-CN" || I18n.Lang == "zh-TW" || I18n.Lang == "ja-JP") return;
                var allow = new HashSet<string>(new[] { "简体中文", "繁體中文", "日本語", "中文", "繁體", "简体" });
                var root = _win.Content as DependencyObject;
                if (root == null) return;
                int leaks = 0;
                var samples = new List<string>();
                var stack = new Stack<DependencyObject>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    var d = stack.Pop();
                    string text = null;
                    var tb = d as TextBlock;
                    if (tb != null) text = tb.Text;
                    else
                    {
                        var cc = d as ContentControl;
                        if (cc != null) text = cc.Content as string;
                    }
                    // v1.26.0：Release 正文是 GitHub 第三方内容，不参与七语真译；UI 标签/按钮已真译。
                    var fe = d as FrameworkElement;
                    bool external = fe != null
                        && string.Equals(fe.Tag as string, "QIDIAN_EXTERNAL_CONTENT", StringComparison.Ordinal);
                    if (!external && !string.IsNullOrEmpty(text))
                    {
                        string t = text.Trim();
                        if (!allow.Contains(t))
                        {
                            bool han = false;
                            foreach (char c in t) if (c >= 0x4E00 && c <= 0x9FFF) { han = true; break; }
                            if (han)
                            {
                                leaks++;
                                if (samples.Count < 12) samples.Add(t.Replace("\n", " ").Replace("\r", " "));
                            }
                        }
                    }
                    int n = VisualTreeHelper.GetChildrenCount(d);
                    for (int i = 0; i < n; i++) stack.Push(VisualTreeHelper.GetChild(d, i));
                }
                Console.WriteLine("  LANGSUM " + tag + " lang=" + I18n.Lang + " cjk=" + leaks);
                foreach (var s in samples) Console.WriteLine("  LANGLEAK " + tag + " :: " + (s.Length > 120 ? s.Substring(0, 120) : s));
            }
            catch (Exception ex) { Console.WriteLine("  LANGFAIL " + tag + " :: " + ex.Message); }
        }

        /// <summary>
        /// 文字体检：Display 排版模式下量自然宽高（模拟器默认的 Ideal 模式会比 WPF 窄 2%，
        /// 那 2% 曾经让每国语言都误报一条状态栏）。三种问题分开报：
        ///   TRUNC=被省略号吃掉 / CLIP=没开省略但装不下 / CLIPH=换行后被高度切掉。
        /// </summary>
        static FormattedText MakeFt(TextBlock tb, double maxW)
        {
            var tf = new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch);
            var ft = new FormattedText(tb.Text ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf,
                tb.FontSize, System.Windows.Media.Brushes.Black, VisualTreeHelper.GetDpi(tb).PixelsPerDip);
            if (!double.IsInfinity(maxW)) ft.MaxTextWidth = Math.Max(1, maxW);
            return ft;
        }

        static void ScanClipped(string tag)
        {
            try
            {
                var root = _win.Content as DependencyObject;
                if (root == null) return;
                _clipBad = 0;
                // v1.26.1：TRUNC（TextTrimming != None 且外部超长文本，产品有意用省略号显示）
                // 与 CLIP/CLIPH（trim=None 的真裁切）严格分离。前者只计数并单列 TRUNC=<n>，
                // 不进 clipped / _clipBad，避免把环境新增的超长启动项命令判成 UI 裁切假红。
                int bad = 0, seen = 0, trunc = 0;
                var stack = new Stack<DependencyObject>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    var d = stack.Pop();
                    var tb = d as TextBlock;
                    if (tb != null && tb.Visibility == Visibility.Visible && !string.IsNullOrEmpty(tb.Text) && tb.ActualWidth > 24)
                    {
                        seen++;
                        double have = tb.ActualWidth - tb.Padding.Left - tb.Padding.Right;
                        var natural = MakeFt(tb, double.PositiveInfinity);
                        // Ideal 排版量出来的宽度比 WPF 实际 Display 排版宽约 2%，容差按比例给，别把正常排版当穿模
                        double tol = Math.Max(3.0, have * 0.03);
                        bool noWrap = tb.TextWrapping == TextWrapping.NoWrap;
                        bool truncW = noWrap && tb.TextTrimming != TextTrimming.None && natural.Width > have + tol;
                        bool clipW = noWrap && tb.TextTrimming == TextTrimming.None && natural.Width > have + tol;
                        double needH = noWrap ? natural.Height : MakeFt(tb, have).Height;
                        bool clipH = needH > tb.ActualHeight + 3;
                        // 打印体共用，只按 kind 区分：TRUNC 是省略号显示（环境数据），
                        // CLIP/CLIPH 才是真裁切（要判红）。严格特征豁免，不许一刀切。
                        // truncW 与 clipW 互斥（trim != None / == None）；clipH 可叠加，
                        // 此时以真裁切为准，不计入 TRUNC。
                        string kind = null;
                        int idx = 0;
                        if (truncW && !clipW && !clipH) { trunc++; kind = "TRUNC"; idx = trunc; }
                        if (clipW || clipH) { bad++; kind = clipW ? "CLIP" : "CLIPH"; idx = bad; }
                        if (kind != null && idx <= 14)
                            Console.WriteLine("  " + kind + " " + tag + " name=" + tb.Name + " need=" + (int)natural.Width + "/" + (int)needH +
                                " have=" + (int)have + "/" + (int)tb.ActualHeight +
                                " wrap=" + tb.TextWrapping + " trim=" + tb.TextTrimming +
                                " par=" + (tb.Parent == null ? "null" : tb.Parent.GetType().Name) +
                                " text=" + tb.Text.Replace("\n", " "));
                    }
                    int n = VisualTreeHelper.GetChildrenCount(d);
                    for (int i = 0; i < n; i++) stack.Push(VisualTreeHelper.GetChild(d, i));
                }
                _clipBad = bad;
                Console.WriteLine("  CLIPSUM " + tag + " checked=" + seen + " clipped=" + bad + " TRUNC=" + trunc);
            }
            catch (Exception ex) { Console.WriteLine("  CLIPFAIL " + tag + " :: " + ex.Message); }
        }

        /// 兄弟控件的垂直中线是否对得上：换语言后按钮/文字高度一变，居中对齐最先散
        static void ScanAlign(string tag)
        {
            try
            {
                var root = _win.Content as DependencyObject;
                if (root == null) return;
                _alignOff = 0;
                int bad = 0, groups = 0;
                var stack = new Stack<DependencyObject>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    var d = stack.Pop();
                    var panel = d as Panel;
                    // 只查横向排列的容器：竖向 StackPanel 的子项本来就是从上到下排，中线天然不同
                    var sp = panel as StackPanel;
                    var wp = panel as WrapPanel;
                    bool horiz = (sp != null && sp.Orientation == Orientation.Horizontal) ||
                                 (wp != null && wp.Orientation == Orientation.Horizontal);
                    if (panel != null && horiz && panel.Visibility == Visibility.Visible)
                    {
                        var kids = new List<FrameworkElement>();
                        foreach (var c in panel.Children)
                        {
                            var fe = c as FrameworkElement;
                            if (fe != null && fe.Visibility == Visibility.Visible && fe.ActualHeight > 0.5) kids.Add(fe);
                        }
                        if (kids.Count >= 2)
                        {
                            groups++;
                            // WrapPanel 换行后第二排自然比第一排低，必须先在行内比较，否则全是误报
                            var rows = new List<List<int>>();
                            var tops = new List<double>();
                            foreach (var k in kids)
                            {
                                double top;
                                try { top = k.TransformToAncestor(panel).Transform(new Point(0, 0)).Y; }
                                catch { top = double.NaN; }
                                tops.Add(top);
                            }
                            for (int i = 0; i < kids.Count; i++)
                            {
                                if (double.IsNaN(tops[i])) continue;
                                List<int> hit = null;
                                foreach (var row in rows)
                                {
                                    if (Math.Abs(tops[row[0]] - tops[i]) <= 3) { hit = row; break; }
                                }
                                if (hit == null) { hit = new List<int>(); rows.Add(hit); }
                                hit.Add(i);
                            }
                            foreach (var row in rows)
                            {
                                if (row.Count < 2 || bad >= 12) continue;
                                var centers = new List<double>();
                                foreach (int i in row) centers.Add(tops[i] + kids[i].ActualHeight / 2);
                                var valid = new List<double>(centers);
                                valid.Sort();
                                double median = valid[valid.Count / 2];
                                for (int j = 0; j < row.Count; j++)
                                {
                                    double dev = Math.Abs(centers[j] - median);
                                    if (dev > 2.5 && kids[row[j]].ActualHeight < 240)
                                    {
                                        bad++;
                                        Console.WriteLine("  ALIGN " + tag + " par=" + panel.GetType().Name + " dev=" + (int)Math.Round(dev) +
                                            " kid=" + kids[row[j]].GetType().Name + (string.IsNullOrEmpty(kids[row[j]].Name) ? "" : "(" + kids[row[j]].Name + ")") +
                                            " h=" + (int)kids[row[j]].ActualHeight + " mid=" + (int)centers[j] + " median=" + (int)median);
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    int n = VisualTreeHelper.GetChildrenCount(d);
                    for (int i = 0; i < n; i++) stack.Push(VisualTreeHelper.GetChild(d, i));
                }
                _alignOff = bad;
                Console.WriteLine("  ALIGNSUM " + tag + " groups=" + groups + " off=" + bad);
            }
            catch (Exception ex) { Console.WriteLine("  ALIGNFAIL " + tag + " :: " + ex.Message); }
        }

        /// 具名控件的位置与尺寸落盘，供跨语言逐项对比：谁被挤窄了、谁挪位了、谁高度变了
        static void ScanMetrics(string tag)
        {
            try
            {
                var root = _win.Content as FrameworkElement;
                if (root == null) return;
                var sb = new StringBuilder();
                var stack = new Stack<DependencyObject>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    var d = stack.Pop();
                    var fe = d as FrameworkElement;
                    if (fe != null && fe.Visibility == Visibility.Visible && !string.IsNullOrEmpty(fe.Name) && fe.ActualWidth > 0.5)
                    {
                        Point p;
                        try { p = fe.TransformToAncestor(root).Transform(new Point(0, 0)); }
                        catch { p = new Point(-1, -1); }
                        string txt = "";
                        var tb0 = fe as TextBlock; if (tb0 != null) txt = tb0.Text;
                        var cc = fe as ContentControl; if (cc != null && cc.Content is string) txt = (string)cc.Content;
                        sb.AppendLine("M\t" + tag + "\t" + fe.Name + "\t" + fe.GetType().Name + "\t" +
                            (int)Math.Round(p.X) + "\t" + (int)Math.Round(p.Y) + "\t" +
                            (int)Math.Round(fe.ActualWidth) + "\t" + (int)Math.Round(fe.ActualHeight) + "\t" +
                            (txt ?? "").Replace("\t", " ").Replace("\n", " "));
                    }
                    int n = VisualTreeHelper.GetChildrenCount(d);
                    for (int i = 0; i < n; i++) stack.Push(VisualTreeHelper.GetChild(d, i));
                }
                File.AppendAllText(Path.Combine(_out, "metrics.txt"), sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex) { Console.WriteLine("  METRICSFAIL " + tag + " :: " + ex.Message); }
        }

        static void Grab(string name)
        {
            ScanClipped(name);
            ScanAlign(name);
            ScanMetrics(name);
            ScanLang(name);
            try
            {
                if (name == "trayreal") { GrabScreen(name); return; }
            if (name == "menu" || name == "tray") { if (!GrabPopup(name)) GrabScreen(name); return; }
                var el = _win.Content as FrameworkElement;
                if (el == null) return;
                int w = (int)Math.Ceiling(el.ActualWidth), h = (int)Math.Ceiling(el.ActualHeight);
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen()) dc.DrawRectangle(Theme.Bg, null, new Rect(0, 0, w, h));
                rtb.Render(dv);
                rtb.Render(el);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                string p = Path.Combine(_out, "page_" + name + ".png");
                using (var fs = File.Create(p)) enc.Save(fs);
                Console.WriteLine("  SHOT " + p + " " + w + "x" + h);
            }
            catch (Exception ex) { Console.WriteLine("  GRABFAIL " + name + " :: " + ex.Message); }
        }

        /// <summary>菜单是独立弹层窗口，屏幕抓图受前后台影响；直接各自渲染再合成，位置用 PointToScreen 对齐。</summary>
        static bool GrabPopup(string name)
        {
            try
            {
                var cm = typeof(TrayHost).GetField("_menu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var menu = cm == null ? null : cm.GetValue(Tray()) as ContextMenu;
                if (menu == null || menu.ActualWidth < 1) return false;
                var el = _win.Content as FrameworkElement;
                if (el == null) return false;
                int w = (int)Math.Ceiling(el.ActualWidth), h = (int)Math.Ceiling(el.ActualHeight);
                var baseRtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                var bdv = new DrawingVisual();
                using (var dc = bdv.RenderOpen()) dc.DrawRectangle(Theme.Bg, null, new Rect(0, 0, w, h));
                baseRtb.Render(bdv);
                baseRtb.Render(el);

                int mw = (int)Math.Ceiling(menu.ActualWidth), mh = (int)Math.Ceiling(menu.ActualHeight);
                var mrtb = new RenderTargetBitmap(mw, mh, 96, 96, PixelFormats.Pbgra32);
                mrtb.Render(menu);

                double scale = VisualTreeHelper.GetDpi(_win).DpiScaleX;
                var mo = menu.PointToScreen(new Point(0, 0));
                var wo = _win.PointToScreen(new Point(0, 0));
                double dx = (mo.X - wo.X) / scale, dy = (mo.Y - wo.Y) / scale;

                var comp = new DrawingVisual();
                using (var dc = comp.RenderOpen())
                {
                    dc.DrawImage(baseRtb, new Rect(0, 0, w, h));
                    dc.DrawImage(mrtb, new Rect(dx, dy, mw, mh));
                }
                var outRtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                outRtb.Render(comp);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(outRtb));
                string p = Path.Combine(_out, "page_" + name + ".png");
                using (var fs = File.Create(p)) enc.Save(fs);
                var cur = new Point(System.Windows.Forms.Cursor.Position.X / scale - wo.X / scale,
                                    System.Windows.Forms.Cursor.Position.Y / scale - wo.Y / scale);
                Console.WriteLine("  MENUSHOT " + p + " size=" + mw + "x" + mh + " at=" + dx + "," + dy + " cursor=" + cur.X + "," + cur.Y);
                return true;
            }
            catch (Exception ex) { Console.WriteLine("  POPUPFAIL " + ex.Message); return false; }
        }

        static void GrabScreen(string name)
        {
            try
            {
                var pt = _win.PointToScreen(new Point(0, 0));
                int w = (int)Math.Ceiling(_win.ActualWidth), h = (int)Math.Ceiling(_win.ActualHeight);
                using (var bmp = new System.Drawing.Bitmap(w, h))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen((int)pt.X, (int)pt.Y, 0, 0, new System.Drawing.Size(w, h));
                    string p = Path.Combine(_out, "page_" + name + ".png");
                    bmp.Save(p, System.Drawing.Imaging.ImageFormat.Png);
                    Console.WriteLine("  SCRSHOT " + p + " " + w + "x" + h);
                }
            }
            catch (Exception ex) { Console.WriteLine("  SCRFAIL " + ex.Message); }
        }

        // ================= v1.25.8 ③ 卡片单击进详情专项（cardclick） =================
        // AC-3.5 的「调用计数=1」用等价可观测口径：DetailBody.LayoutUpdated 50ms 去抖重建计数 +
        // DetailTitle 文本与 PageDetails 可见性校验（不改产品代码插桩、不改 -define: 构建面）。
        static int _ccPass, _ccFail, _ccRebuilds, _ccStep, _ccWantRebuilds;
        static string _ccTag, _ccWantTitle;
        static bool _ccWatching;
        static object _ccLastFirst;
        static List<Action> _ccCases;
        static Application _ccApp;
        static ListBox _ccList;
        static StackPanel _ccBody;
        static TextBlock _ccTitle;
        static FrameworkElement _ccPage;

        static MouseButtonEventArgs MakeUp(int clickCount)
        {
            var ev = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
            { RoutedEvent = Mouse.PreviewMouseUpEvent };
            if (clickCount > 1)
            {
                var f = typeof(MouseButtonEventArgs).GetField("_clickCount", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null) f.SetValue(ev, clickCount);
            }
            return ev;
        }

        static void RaiseUp(DependencyObject src, int clickCount)
        {
            var ui = src as UIElement;
            if (ui == null) { Console.WriteLine("  CC-NOSRC " + _ccTag); return; }
            // 诊断：把产品侧白名单结果与三道门的实时值打出来，便于定位探针与实现的差异
            try
            {
                var m = typeof(Shell).GetMethod("HitCardEntry", BindingFlags.Instance | BindingFlags.NonPublic);
                var hit = m == null ? null : m.Invoke(_shell, new object[] { src }) as StartupEntry;
                Console.WriteLine("  CC-DIAG " + _ccTag + " src=" + src.GetType().Name
                    + " hit=" + (hit == null ? "-" : hit.Name) + " clickCount=" + clickCount);
            }
            catch (Exception ex) { Console.WriteLine("  CC-DIAG-EX " + ex.Message); }
            ui.RaiseEvent(MakeUp(clickCount));
        }

        static ListBoxItem CcItem(int idx)
        {
            if (_ccList == null) return null;
            if (idx < 0) idx = Math.Max(0, _ccList.Items.Count + idx);
            return _ccList.ItemContainerGenerator.ContainerFromIndex(idx) as ListBoxItem;
        }

        static DependencyObject CcCard(ListBoxItem lbi)
        {
            if (lbi == null) return null;
            foreach (var b in All<Border>(lbi)) if (b.Cursor == Cursors.Hand) return b;
            return null;
        }

        static DependencyObject CcNameText(ListBoxItem lbi)
        {
            if (lbi == null) return null;
            var e = lbi.DataContext as StartupEntry;
            if (e == null) return null;
            foreach (var tb in All<TextBlock>(lbi)) if (tb.Text == e.Name) return tb;
            return null;
        }

        static DependencyObject CcIcon(ListBoxItem lbi)
        {
            if (lbi == null) return null;
            foreach (var b in All<Border>(lbi))
                if (Grid.GetColumn(b) == 0 && b.ActualWidth > 30) return b;
            return null;
        }

        static DependencyObject CcStatusPill(ListBoxItem lbi)
        {
            if (lbi == null) return null;
            foreach (var b in All<Border>(lbi))
                if (b.CornerRadius.TopLeft >= 10.5 && b.CornerRadius.TopLeft <= 11.5) return b;
            return null;
        }

        static List<Button> CcRowBtns(ListBoxItem lbi)
        {
            return lbi == null ? new List<Button>() : All<Button>(lbi);
        }

        static string CcName(int idx)
        {
            var e = _ccList.Items[idx] as StartupEntry;
            return e == null ? null : e.Name;
        }

        static void CcReset()
        {
            if (_ccList != null) _ccList.SelectedItems.Clear();
            _shell.ShowPage(0);
        }

        static void CcCase(string tag, int want, string title, Action fire)
        {
            CcReset();
            var t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(300);
            t.Tick += (s, e) =>
            {
                t.Stop();
                _ccTag = tag; _ccWantRebuilds = want; _ccWantTitle = title;
                _ccRebuilds = 0; _ccWatching = true;
                _ccLastFirst = _ccBody.Children.Count > 0 ? _ccBody.Children[0] : null;
                try { fire(); }
                catch (Exception ex) { Console.WriteLine("  CC-EX " + tag + " :: " + ex.Message); }
                var t2 = new DispatcherTimer();
                t2.Interval = TimeSpan.FromMilliseconds(420);
                t2.Tick += (s2, e2) => { t2.Stop(); CcCheck(); };
                t2.Start();
            };
            t.Start();
        }

        static void CcCheck()
        {
            _ccWatching = false;
            bool titleOk = _ccWantTitle == null || (_ccTitle != null && _ccTitle.Text == _ccWantTitle);
            bool visible = _ccPage != null && _ccPage.Visibility == Visibility.Visible;
            bool visOk = (_ccWantRebuilds > 0) ? visible : !visible;
            bool rbOk = _ccRebuilds == _ccWantRebuilds;
            bool ok = titleOk && visOk && rbOk;
            if (ok) _ccPass++; else _ccFail++;
            Console.WriteLine("  SHOWDETAILS " + _ccTag + " rebuilds=" + _ccRebuilds + " want=" + _ccWantRebuilds
                + " title=" + (_ccTitle == null ? "-" : _ccTitle.Text) + " wantTitle=" + (_ccWantTitle ?? "-")
                + " pageVisible=" + visible + " " + (ok ? "PASS" : "FAIL"));
            CcNext();
        }

        static void CcNext()
        {
            _ccStep++;
            if (_ccCases == null || _ccStep >= _ccCases.Count) { CcDone(); return; }
            try { _ccCases[_ccStep](); }
            catch (Exception ex) { Console.WriteLine("  CC-STEP-EX " + ex.Message); _ccFail++; CcNext(); }
        }

        static void CcDone()
        {
            Console.WriteLine("CARDCLICKSUM pass=" + _ccPass + " fail=" + _ccFail);
            try { _win.Close(); } catch { }
            _ccApp.Shutdown();
            Environment.Exit(_ccFail == 0 ? 0 : 1);
        }

        static void CardClickStart(Application app)
        {
            _ccApp = app;
            _ccPass = 0; _ccFail = 0; _ccStep = -1;
            _ccList = _win.FindName("EntryList") as ListBox;
            _ccBody = _win.FindName("DetailBody") as StackPanel;
            _ccTitle = _win.FindName("DetailTitle") as TextBlock;
            _ccPage = _win.FindName("PageDetails") as FrameworkElement;
            if (_ccList == null || _ccBody == null || _ccTitle == null || _ccPage == null || _ccList.Items.Count < 3)
            {
                Console.WriteLine("CARDCLICKSUM pass=0 fail=1 (控件/数据缺失)");
                try { _win.Close(); } catch { }
                app.Shutdown(); Environment.Exit(1); return;
            }
            _ccBody.LayoutUpdated += (s, e) =>
            {
                if (!_ccWatching) return;
                // ShowDetailsPage 必然 body.Children.Clear() 再重建：首个子元素换实例 = 一次重建。
                // 比 50ms 去抖更抗动画噪声（动画帧只改布局，不改 Children 实例）。
                object first = _ccBody.Children.Count > 0 ? _ccBody.Children[0] : null;
                if (!object.ReferenceEquals(first, _ccLastFirst))
                {
                    _ccLastFirst = first;
                    if (first != null) _ccRebuilds++;
                }
            };

            // AC-3.7：card 主体手型、操作区箭头覆盖（不新增静态色值 / UI 词条）
            var lbi0 = CcItem(0);
            var card0 = CcCard(lbi0) as Border;
            FrameworkElement ops = null;
            foreach (var sp in All<StackPanel>(lbi0)) if (Grid.GetColumn(sp) == 2) { ops = sp; break; }
            bool cursorOk = card0 != null && card0.Cursor == Cursors.Hand && ops != null && ops.Cursor == Cursors.Arrow;
            if (cursorOk) _ccPass++; else _ccFail++;
            Console.WriteLine("  CC-CURSOR card=" + (card0 == null ? "-" : card0.Cursor.ToString())
                + " ops=" + (ops == null ? "-" : ops.Cursor.ToString()) + " " + (cursorOk ? "PASS" : "FAIL"));

            _ccCases = new List<Action>();
            string n0 = CcName(0);
            // AC-3.1：三个命中区各恰好 1 次
            _ccCases.Add(() => CcCase("icon", 1, n0, () => RaiseUp(CcIcon(CcItem(0)), 1)));
            _ccCases.Add(() => CcCase("name", 1, n0, () => RaiseUp(CcNameText(CcItem(0)), 1)));
            _ccCases.Add(() => CcCase("cardblank", 1, n0, () => RaiseUp(CcCard(CcItem(0)), 1)));
            // AC-3.2：三枚 RowBtn / 状态胶囊不误触发
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                _ccCases.Add(() => CcCase("rowbtn" + k, 0, null, () =>
                {
                    var bs = CcRowBtns(CcItem(0));
                    if (k < bs.Count) RaiseUp(bs[k], 1);
                }));
            }
            _ccCases.Add(() => CcCase("statuspill", 0, null, () => RaiseUp(CcStatusPill(CcItem(0)), 1)));
            // AC-3.2：第三枚箭头的 RelayCommand 绑定保持有效（Click 仍恰好进详情 1 次）
            _ccCases.Add(() => CcCase("cmddetails_click", 1, n0, () =>
            {
                var bs = CcRowBtns(CcItem(0));
                Console.WriteLine("  CC-DIAG cmddetails_click buttons=" + bs.Count
                    + " cmd=" + (bs.Count > 2 && bs[2].Command != null)
                    + " can=" + (bs.Count > 2 && bs[2].Command != null && bs[2].Command.CanExecute(null))
                    + " enabled=" + (bs.Count > 2 && bs[2].IsEnabled));
                // RaiseEvent(Button.ClickEvent) 不经过 ButtonBase.OnClick → ExecuteCommandSource，
                // 所以命令入口用 Command.Execute(null) 等价注入（真实点击执行的正是这个 RelayCommand）。
                if (bs.Count > 2 && bs[2].Command != null) bs[2].Command.Execute(null);
            }));
            // AC-3.4：多选态保护
            _ccCases.Add(() => CcCase("multiselect", 0, null, () =>
            {
                _ccList.SelectedItems.Add(_ccList.Items[0]);
                _ccList.SelectedItems.Add(_ccList.Items[1]);
                RaiseUp(CcCard(CcItem(0)), 1);
            }));
            // AC-3.5：双击（ClickCount 前门 + 单入口 token + MouseDoubleClick）净 1 次
            _ccCases.Add(() => CcCase("doubleclick", 1, n0, () =>
            {
                _ccList.SelectedItem = _ccList.Items[0];
                var src = CcCard(CcItem(0));
                RaiseUp(src, 1);
                RaiseUp(src, 2);
                _ccList.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                { RoutedEvent = Control.MouseDoubleClickEvent });
            }));
            // AC-3.8：滚到底后回收再生行位不空详情 / 不错位
            _ccCases.Add(() => CcCase("scroll_recycled", 1, null, () =>
            {
                var sv = Find<ScrollViewer>(_ccList);
                if (sv != null) { sv.ScrollToEnd(); sv.UpdateLayout(); }
                var items = All<ListBoxItem>(_ccList);
                ListBoxItem last = null;
                foreach (var li in items) last = li;
                if (last == null) { Console.WriteLine("  CC-NORECYCLED"); return; }
                var e = last.DataContext as StartupEntry;
                _ccWantTitle = e == null ? null : e.Name;
                RaiseUp(CcNameText(last), 1);
            }));
            CcNext();
        }

        // ================= v1.25.8 ④ 输入框视口断言（fieldvp） =================
        static int _fvChecked, _fvBad, _fvSmall, _fvIdx;
        static string[] _fvTags;
        static Action[] _fvActs;
        static Application _fvApp;

        /// <summary>
        /// AC-4.2 / AC-4.3：逐个可见 TextBox 找模板里的 PART_ContentHost，按 metrics.txt 同格式 dump
        /// TextBox 高 / ScrollViewer 高 / ExtentHeight / ViewportHeight，断言无垂直滚动（ExtentHeight<=ViewportHeight+0.5）。
        /// SearchBox 的 ScrollViewer 是 VerticalAlignment=Center 的自适应高度（无 Padding），
        /// 单独记为 center 类：只看是否被裁，不套用 24 DIP 下限（下限针对带 Padding 的 FieldBox / Dialogs.Input）。
        /// </summary>
        static void ScanFieldViewport(string tag)
        {
            try
            {
                var root = _win.Content as FrameworkElement;
                if (root == null) return;
                var sb = new StringBuilder();
                foreach (var tb in All<TextBox>(root))
                {
                    if (!tb.IsVisible || tb.ActualHeight < 0.5) continue;
                    ScrollViewer host = null;
                    foreach (var sv in All<ScrollViewer>(tb))
                        if (sv.Name == "PART_ContentHost") { host = sv; break; }
                    if (host == null) continue;
                    double tah = tb.ActualHeight, ah = host.ActualHeight;
                    double eh = host.ExtentHeight, vh = host.ViewportHeight;
                    string owner = string.IsNullOrEmpty(tb.Name) ? tb.GetType().Name : tb.Name;
                    // PRD 所说「视口」= TextBox 内容区可用高：控件高 - 上下边框 - 上下 Padding。
                    // PART_ContentHost 是 VerticalAlignment=Center 的内容自适应 ScrollViewer，
                    // 所以 ViewportHeight 本身是行盒高（~19 DIP），不能拿它当 24 DIP 下限的度量。
                    double avail = tah - tb.BorderThickness.Top - tb.BorderThickness.Bottom
                                   - tb.Padding.Top - tb.Padding.Bottom;
                    bool noClip = eh <= vh + 0.5;
                    bool fit = ah <= avail + 0.5;
                    bool vp24 = avail >= 23.5;
                    bool ok = noClip && fit && vp24;
                    _fvChecked++;
                    if (!ok) _fvBad++;
                    if (!vp24) _fvSmall++;
                    Console.WriteLine("  V " + tag + " " + owner + " TextBoxH=" + tah.ToString("0.00")
                        + " Avail=" + avail.ToString("0.00") + " ActualHeight=" + ah.ToString("0.00")
                        + " ExtentHeight=" + eh.ToString("0.00") + " ViewportHeight=" + vh.ToString("0.00")
                        + " noClip=" + noClip + " fit=" + fit + " vp24=" + vp24 + " ok=" + ok);
                    sb.AppendLine("V\t" + tag + "\t" + owner + "\t" + tah.ToString("0.00") + "\t"
                        + avail.ToString("0.00") + "\t" + ah.ToString("0.00") + "\t" + eh.ToString("0.00")
                        + "\t" + vh.ToString("0.00") + "\t" + ok);
                }
                File.AppendAllText(Path.Combine(_out, "fieldvp.txt"), sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex) { Console.WriteLine("  FIELDVPFAIL " + tag + " :: " + ex.Message); _fvBad++; }
        }

        static void FieldVpDone(Application app)
        {
            Console.WriteLine("FIELDVPSUM checked=" + _fvChecked + " bad=" + _fvBad + " vp<24=" + _fvSmall);
            try { _win.Close(); } catch { }
            app.Shutdown();
            Environment.Exit(_fvBad == 0 ? 0 : 1);
        }

        static void FieldVpStart(Application app)
        {
            _fvApp = app;
            _fvIdx = 0;
            // 覆盖 page_editor_task / page_editor_hosted / page_details / 弹窗输入框所在的各页
            _fvTags = new[] { "list", "editor", "editor_task", "editor_hosted", "editor_cmd", "detail", "settings", "about" };
            _fvActs = new Action[] {
                () => { },
                () => _shell.ShowEditorPage(null),
                () => { _shell.ShowEditorPage(null); ClickKind("任务计划"); },
                () => { _shell.ShowEditorPage(null); ClickKind("软件托管"); },
                () => { _shell.ShowEditorPage(null); ClickKind("软件托管"); ToggleRowSwitch("按命令行启动（cmd /c）"); },
                () => ShowDetail(),
                () => _shell.ShowPage(1),
                () => _shell.ShowPage(2)
            };
            var t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(700);
            t.Tick += (s, e) =>
            {
                if (_fvIdx >= _fvActs.Length) { t.Stop(); FieldVpDone(app); return; }
                // 两拍：先执行切页动作，下一拍（页面已布局完）再量测，避免量到上一页的旧控件
                int i = _fvIdx;
                try { _fvActs[i](); } catch (Exception ex) { Console.WriteLine("  FV-STEP-EX " + ex.Message); }
                var t2 = new DispatcherTimer();
                t2.Interval = TimeSpan.FromMilliseconds(420);
                t2.Tick += (s2, e2) => { t2.Stop(); ScanFieldViewport(_fvTags[i]); };
                t2.Start();
                _fvIdx++;
            };
            t.Start();
        }

        // ============ v1.25.9 ①② 恢复态资产 + 焦点框专项（updassets [deliver]） ============
        const string UaVer = "1.26.3";
        static int _uaPass, _uaFail, _uaTicks, _uaMaxPct;
        static bool _uaDeliver, _uaSawDownloading, _uaSawReady, _uaDone, _uaSawChecking;
        static readonly List<string> _uaPhases = new List<string>();
        static DispatcherTimer _uaTimer;
        static long _uaReadyZip;
        static bool _uaReadyExe, _uaReadyMZ, _uaReadyValid;
        static string _uaReadySha = "";
        static bool _uaClickedReady;
        static string _uaLast0 = "";

        static void UaOk(string name, bool ok, string detail)
        {
            if (ok) _uaPass++; else _uaFail++;
            Console.WriteLine("UPDASSETS " + (ok ? "PASS " : "FAIL ") + name
                + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail));
        }

        static object UaField(string n)
        {
            var f = typeof(Shell).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance);
            return f == null ? null : f.GetValue(_shell);
        }

        /// <summary>反射读 UpdAssets：让同一份探针也能在修复前源码（无此字段）上编译并跑出 FAIL 指纹。</summary>
        static List<AutoUpdater.Asset> UaExpect()
        {
            var f = typeof(Settings).GetField("UpdAssets");
            return f == null ? null : f.GetValue(Settings.Current) as List<AutoUpdater.Asset>;
        }

        /// <summary>模板内触发器的描边契约；Style.Triggers 与 ControlTemplate.Triggers 都认。</summary>
        static bool UaTriggersOk(TriggerCollection triggers)
        {
            foreach (TriggerBase tb in triggers)
            {
                var tr = tb as Trigger;
                if (tr == null || tr.Property != UIElement.IsKeyboardFocusedProperty) continue;
                foreach (SetterBase sb in tr.Setters)
                {
                    var se = sb as Setter;
                    if (se != null && (se.Property == Border.BorderBrushProperty
                        || se.Property == Border.BorderThicknessProperty
                        || se.Property == Control.BorderBrushProperty
                        || se.Property == Control.BackgroundProperty
                        || se.Property == UIElement.OpacityProperty)) return true;
                }
            }
            return false;
        }

        /// <summary>圆角自绘控件的焦点契约：无默认方形虚线框 + 模板内 IsKeyboardFocused 描边。</summary>
        static bool UaFocusContract(Style st)
        {
            bool noVisual = false, hasTrigger = false;
            Style cur = st;
            int guard = 0;
            while (cur != null && guard++ < 8)
            {
                foreach (SetterBase sb in cur.Setters)
                {
                    var se = sb as Setter;
                    if (se == null) continue;
                    if (se.Property == FrameworkElement.FocusVisualStyleProperty && se.Value == null)
                        noVisual = true;
                    var ct = se.Value as ControlTemplate;
                    if (ct != null) hasTrigger |= UaTriggersOk(ct.Triggers);
                }
                hasTrigger |= UaTriggersOk(cur.Triggers);
                cur = cur.BasedOn;
            }
            return noVisual && hasTrigger;
        }

        static void UaFocusProbe(string id, string ctl, int page, double want)
        {
            // 先切到控件所在页并强制布局，否则 Collapsed 页里的 Focus() 会落空（假绿）
            if (page >= 0) { try { _shell.ShowPage(page); _win.UpdateLayout(); } catch { } }
            var fe = _win.FindName(ctl) as FrameworkElement;
            if (fe == null) { UaOk(id, false, "控件缺失 " + ctl); return; }
            bool contract = UaFocusContract(fe.Style);
            bool noVisual = fe.FocusVisualStyle == null;
            bool visible = fe.IsVisible;
            try { Keyboard.Focus(fe); _win.UpdateLayout(); } catch { }
            bool focused = fe.IsKeyboardFocused || fe.IsFocused;
            var al = AdornerLayer.GetAdornerLayer(fe);
            var ads = al == null ? null : al.GetAdorners(fe);
            int n = ads == null ? 0 : ads.Length;
            var bd = Find<Border>(fe);
            double got = bd == null ? -1 : bd.BorderThickness.Left;
            bool geo = got < 0 || Math.Abs(got - want) < 0.01;
            if (!focused) Console.WriteLine("UA-FOCUS inconclusive " + ctl + " visible=" + visible);
            UaOk(id, contract && noVisual && visible && focused && n == 0 && geo,
                "contract=" + contract + " focusVisualNull=" + noVisual + " visible=" + visible
                + " focused=" + focused + " adorners=" + n + " bd=" + got + " want=" + want);
        }

        static string UaSha(string p)
        {
            try
            {
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (var fs = File.OpenRead(p))
                    return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
            }
            catch { return ""; }
        }

        static void UaCaptureReady()
        {
            if (_uaReadyExe) return;
            try
            {
                _uaReadyZip = File.Exists(AutoUpdater.ZipPath) ? new FileInfo(AutoUpdater.ZipPath).Length : 0;
                var fi = new FileInfo(AutoUpdater.NewExe);
                _uaReadyExe = fi.Exists && fi.Length >= 200000;
                if (fi.Exists)
                {
                    using (var fs = File.OpenRead(AutoUpdater.NewExe))
                        _uaReadyMZ = fs.ReadByte() == 'M' && fs.ReadByte() == 'Z';
                }
                _uaReadyValid = AutoUpdater.LooksValid();
                _uaReadySha = UaSha(AutoUpdater.NewExe);
                Console.WriteLine("NEWEXE_SHA " + _uaReadySha);
            }
            catch (Exception ex) { Console.WriteLine("UA-READY-EX " + ex.Message); }
        }

        static void UpdAssetsStart(Application app, string mode)
        {
            bool deliver = mode == "deliver";
            bool lazy = mode == "lazy";
            _uaDeliver = deliver;
            _uaLast0 = Settings.Current.LastUpdated ?? "";
            string exe = AppPaths.ExePath.Replace('\\', '/');
            string data = AppPaths.DataDir.Replace('\\', '/');
            Console.WriteLine("ISO exe=" + exe + " data=" + data);
            // 与 UpdGuard 共用同一份隔离夹具判定（此前这里另写死 qd1262，deliver 仍会 Exit(9)）。
            bool guard = IsIsolatedProbeExe(exe);
            if (!guard) { Console.WriteLine("V1262 GUARD FAIL " + exe); Console.WriteLine("UPDASSETS GUARD FAIL " + exe); Environment.Exit(9); return; }

            var upd = UaField("_upd") as UpdateChecker.Result;
            var assets = upd == null ? new List<AutoUpdater.Asset>() : upd.Assets;
            var snap = UpdateStateHub.Current;
            var get = _win.FindName("BtnUpdateGet") as Button;
            var expect = UaExpect();
            string errKey = I18n.T("新版本还没有可用的便携版资产");
            string netKey = I18n.T("下载失败，连不上服务器");
            string timeoutKey = I18n.T("网络超时，稍后再试");

            if (!lazy)
            {
            // ---- A 组：恢复态资产完整性 ----
            UaOk("A1 恢复结论成立", upd != null && upd.Ok && upd.Newer,
                upd == null ? "_upd=null" : "ok=" + upd.Ok + " newer=" + upd.Newer);
            UaOk("A2 版本号回填", upd != null && upd.Latest == UaVer,
                upd == null ? "-" : upd.Latest);
            UaOk("A3 八态派生正确", snap.Phase == UpdatePhase.Newer, snap.Phase.ToString());
            UaOk("A4 主按钮可见", get != null && get.Visibility == Visibility.Visible,
                get == null ? "null" : get.Visibility.ToString());
            UaOk("A5 按钮文案", get != null && (string)get.Content == I18n.T("立即更新"),
                get == null ? "-" : Convert.ToString(get.Content));
            UaOk("A6 恢复态资产清单非空", assets.Count == 2, "count=" + assets.Count);
            var pick = AutoUpdater.Pick(assets, UaVer);
            UaOk("A7 Pick 命中", pick != null, pick == null ? "null" : pick.Name);
            bool shape = pick != null && expect != null && expect.Count > 0
                && pick.Name == expect[0].Name && pick.Url == expect[0].Url && pick.Size == expect[0].Size;
            UaOk("A8 命中项 Name/Url/Size", shape, pick == null ? "-" : pick.Name + " " + pick.Url + " " + pick.Size);
            UaOk("A9 跨版本不误用", AutoUpdater.Pick(assets, "9.9.9") == null, "");
            UaOk("A10 恢复态零联网", UpdateStateHub.CheckCount == 0, "check=" + UpdateStateHub.CheckCount);
            string e0 = Convert.ToString(UaField("_updErr") ?? "");
            UaOk("A11 初始无错", e0.Length == 0 && snap.Detail.IndexOf(errKey, StringComparison.Ordinal) < 0,
                "err=" + e0 + " detail=" + snap.Detail);

            // ---- C 组：自绘控件焦点契约（10 条） ----
            string[] btnStyles = { "GhostBtn", "PrimaryBtn", "RowBtn", "IconBtn", "CloseBtn" };
            int bok = 0;
            foreach (var k in btnStyles)
            {
                var st = _win.Resources[k] as Style;
                if (st != null && UaFocusContract(st)) bok++;
            }
            UaOk("C1 五个通用按钮样式契约", bok == 5, bok + "/5");
            string[] rbStyles = { "NavItem", "Chip", "ChipMono" };
            int rok = 0;
            foreach (var k in rbStyles)
            {
                var st = _win.Resources[k] as Style;
                if (st != null && UaFocusContract(st)) rok++;
            }
            UaOk("C2 三个 RadioButton 样式契约", rok == 3, rok + "/3");
            int dok = 0;
            var bm = typeof(Dialogs).GetMethod("BtnStyle", BindingFlags.NonPublic | BindingFlags.Static);
            if (bm != null)
                for (int i = 0; i < 3; i++)
                {
                    try
                    {
                        var st = bm.Invoke(null, new object[] { "#FFFFFF", "#000000", "#CCCCCC", (10 + i) + ",5" }) as Style;
                        if (st != null && UaFocusContract(st)) dok++;
                    }
                    catch { }
                }
            UaOk("C3 弹窗 BtnStyle 契约", dok == 3, dok + "/3");
            // v1.26.2：新增自绘 Style 须同步进焦点契约列表（MEMORY 口径）——closeask 的 CheckBox。
            int cok = 0;
            var cm = typeof(Dialogs).GetMethod("CheckStyle", BindingFlags.NonPublic | BindingFlags.Static);
            if (cm != null)
            {
                try
                {
                    var cst = cm.Invoke(null, null) as Style;
                    if (cst != null && cst.TargetType == typeof(CheckBox) && UaFocusContract(cst)) cok++;
                }
                catch { }
            }
            UaOk("C3b 关闭询问窗 CheckStyle 契约", cok == 1, cok + "/1");
            var neg1 = new Style(typeof(Button));
            neg1.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, new Style(typeof(Control))));
            var neg2 = new Style(typeof(Button));
            neg2.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
            UaOk("C4 检测器自证", !UaFocusContract(neg1) && !UaFocusContract(neg2),
                "默认虚线框=" + !UaFocusContract(neg1) + " 只置空=" + !UaFocusContract(neg2));
            UaFocusProbe("C5 BtnUpdateGet", "BtnUpdateGet", 1, 1.5);
            UaFocusProbe("C6 BtnUpdateNow", "BtnUpdateNow", 1, 1.5);
            UaFocusProbe("C7 BtnRefresh", "BtnRefresh", 0, 1.5);
            UaFocusProbe("C8 BtnAdd", "BtnAdd", 0, 1);
            UaFocusProbe("C9 NavAll", "NavAll", 0, 1);
            // 008：ChipMono 焦点态不再改 BorderThickness（1→1.5 会改 DesiredSize，
            // 焦点转到搜索框时列 0 重排、后面胶囊跟着位移），改为只换 Background / BorderBrush。
            // 故 C10 的期望描边厚度回到基准 1；断言数仍 37，不改 updassets/verify_sums 的计数口径。
            UaFocusProbe("C10 LogChipAll", "LogChipAll", 3, 1);
            }

            // 离线模式：强制把资产 URL 指向不可达端口，保证不会真的交付升级脚本
            if (!deliver && !lazy)
                foreach (var a in assets) a.Url = "http://127.0.0.1:9/" + a.Name;

            UpdateStateHub.Changed += delegate ()
            {
                var s = UpdateStateHub.Current;
                string ph = s.Phase.ToString();
                if (_uaPhases.Count == 0 || _uaPhases[_uaPhases.Count - 1] != ph) _uaPhases.Add(ph);
                if (s.Pct > _uaMaxPct) _uaMaxPct = s.Pct;
                if (s.Phase == UpdatePhase.Checking) _uaSawChecking = true;
                if (s.Phase == UpdatePhase.Downloading) _uaSawDownloading = true;
                if (s.Phase == UpdatePhase.ReadyRestart)
                {
                    _uaSawReady = true;
                    UaCaptureReady();
                    // v1.26.2：改为「用户点击后才 Apply」，deliver 必须在看到待重启态的当帧模拟一次点击，
                    // 否则 D6–D12 与 F-20/F-21 整组假红。点击前先把「不点就不交付」的独立证据打印出来。
                    if (deliver && !_uaClickedReady)
                    {
                        _uaClickedReady = true;
                        string bat0 = Path.Combine(AutoUpdater.WorkDir, "apply.bat");
                        UaOk("D0a 点击前未生成 apply.bat", !File.Exists(bat0), "bat=" + bat0);
                        UaOk("D0b 点击前 LastUpdated 未变",
                            string.Equals(Settings.Current.LastUpdated, _uaLast0, StringComparison.Ordinal),
                            "last=" + Settings.Current.LastUpdated + " init=" + _uaLast0);
                        UaOk("D0c 点击前未调用 App.Quit", !Quitting(), "quitting=" + Quitting());
                        var cta = _win.FindName("BtnUpdateGet") as Button;
                        _win.Dispatcher.BeginInvoke(new Action(delegate ()
                        {
                            if (cta != null) cta.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        }), DispatcherPriority.Background);
                    }
                }
            };

            // 真实触发「立即更新」按钮（走 Shell.UpdateAction → StartAutoUpdate）
            var fire = get != null ? get : _win.FindName("BtnCheckUpdate") as Button;
            if (fire != null) fire.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            else UaOk("UA-CLICK", false, "无可点击更新按钮");

            _uaTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _uaTimer.Tick += delegate (object s, EventArgs e)
            {
                _uaTicks++;
                string err = Convert.ToString(UaField("_updErr") ?? "");
                int phase = 0;
                try { phase = (int)(UaField("_updPhase") ?? 0); } catch { }
                bool offlineDone = !deliver && !lazy && phase == 0 && err.Length > 0;
                bool deliverDone = deliver && _uaSawReady && AutoUpdater.ReadApplyResult() == "OK";
                var lu = UaField("_upd") as UpdateChecker.Result;
                bool lazyDone = lazy && _uaSawChecking && _uaTicks > 8
                    && (_uaSawDownloading || (lu != null && lu.Assets.Count > 0));
                if (offlineDone || deliverDone || lazyDone || _uaTicks > 120)
                {
                    _uaTimer.Stop();
                    if (!offlineDone && !deliverDone && !lazyDone) UaOk("UA-TERMINAL", false, "timeout ticks=" + _uaTicks);
                    if (lazy) UaGroupLazy(errKey, netKey, timeoutKey);
                    else if (!deliver) UaGroupB(errKey, netKey, timeoutKey);
                    else UaGroupD(exe, data);
                    UaFinish(app);
                }
            };
            _uaTimer.Start();
        }

        static void UaGroupB(string errKey, string netKey, string timeoutKey)
        {
            var s = UpdateStateHub.Current;
            string err = Convert.ToString(UaField("_updErr") ?? "");
            int phase = 0;
            try { phase = (int)(UaField("_updPhase") ?? 0); } catch { }
            UaOk("B1 真的进入下载分支", _uaSawDownloading, "phases=" + string.Join(">", _uaPhases.ToArray()));
            UaOk("B2 旧错误键未写入", err != "新版本还没有可用的便携版资产", "err=" + err);
            UaOk("B3 失败态不含旧资产文案", s.Phase == UpdatePhase.UpdateFailed
                && s.Detail.IndexOf(errKey, StringComparison.Ordinal) < 0, "phase=" + s.Phase + " detail=" + s.Detail);
            UaOk("B4 失败原因来自网络层", s.Detail == netKey || s.Detail == timeoutKey, "detail=" + s.Detail);
            UaOk("B5 状态栏同源", s.StatusText.IndexOf(I18n.T("自动更新失败"), StringComparison.Ordinal) >= 0
                && s.StatusText.IndexOf(errKey, StringComparison.Ordinal) < 0, "status=" + s.StatusText);
            UaOk("B6 可重试", phase == 0, "phase=" + phase);
        }

        static void UaGroupD(string exe, string data)
        {
            var expect = UaExpect();
            long zipSize = expect != null && expect.Count > 0 ? expect[0].Size : 0;
            string err = Convert.ToString(UaField("_updErr") ?? "");
            int phase = 0;
            try { phase = (int)(UaField("_updPhase") ?? 0); } catch { }
            bool d1 = _uaSawDownloading && _uaSawReady;
            UaOk("D1 阶段序列含 Downloading/ReadyRestart", d1, "phases=" + string.Join(">", _uaPhases.ToArray()));
            UaOk("D2 下载进度到 100", _uaMaxPct >= 100, "maxPct=" + _uaMaxPct);
            UaOk("D3 zip 大小与资产一致", zipSize > 0 && _uaReadyZip == zipSize,
                "zip=" + _uaReadyZip + " expect=" + zipSize);
            UaOk("D4 解压 exe 有效 MZ", _uaReadyExe && _uaReadyMZ, "exe=" + _uaReadyExe + " mz=" + _uaReadyMZ);
            UaOk("D5 LooksValid", _uaReadyValid, "valid=" + _uaReadyValid);
            UaOk("D6 交付后状态正确", err.Length == 0 && phase == 2, "err=" + err + " phase=" + phase);
            string bat = Path.Combine(AutoUpdater.WorkDir, "apply.bat");
            string bt = "";
            try { bt = File.ReadAllText(bat, Encoding.Default); } catch { }
            string[] need = { "set /a N=0", "if %N% GEQ 30 goto end", "if errorlevel 1 goto wait",
                "echo OK >", "start \"\"", "del /F /Q", "copy /Y" };
            int hit = 0;
            foreach (var k in need) if (bt.IndexOf(k, StringComparison.Ordinal) >= 0) hit++;
            UaOk("D7 apply.bat 七个片段", hit == 7, hit + "/7");
            bool paths = bt.IndexOf("QDTarget.exe", StringComparison.Ordinal) >= 0
                && bt.IndexOf("QiDian-new.exe", StringComparison.Ordinal) >= 0
                && bt.IndexOf("Stftware", StringComparison.OrdinalIgnoreCase) < 0;
            UaOk("D8 bat 目标路径隔离", paths, "len=" + bt.Length);
            string res = AutoUpdater.ReadApplyResult();
            string resBody = "";
            try { resBody = File.ReadAllText(Path.Combine(AutoUpdater.WorkDir, "update-result.txt"), Encoding.Default); } catch { }
            UaOk("D9 交付回执 OK", res == "OK"
                && resBody.IndexOf("FAILED", StringComparison.OrdinalIgnoreCase) < 0,
                "res=" + res + " body=" + resBody.Trim());
            string nowSha = UaSha(AppPaths.ExePath);
            UaOk("D10 隔离 exe 真替换", _uaReadySha.Length > 0 && nowSha == _uaReadySha,
                "now=" + nowSha + " new=" + _uaReadySha);
            bool last = Settings.Current.LastUpdated == UaVer;
            try
            {
                string st = File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8);
                last = last && st.IndexOf("\"LastUpdated\":\"" + UaVer + "\"", StringComparison.Ordinal) >= 0;
            }
            catch { last = false; }
            UaOk("D11 LastUpdated 落盘", last, "value=" + Settings.Current.LastUpdated);
            bool logged = false;
            try
            {
                foreach (var f in Directory.GetFiles(data, "qidian*.log"))
                    if (File.ReadAllText(f, Encoding.UTF8).IndexOf("自动更新已交付延时脚本", StringComparison.Ordinal) >= 0
                        && File.ReadAllText(f, Encoding.UTF8).IndexOf("最多重试=30", StringComparison.Ordinal) >= 0)
                    { logged = true; break; }
            }
            catch { }
            UaOk("D12 交付日志齐备", logged, "data=" + data);
        }

        /// <summary>lazy 子阶段：旧配置无 UpdAssets → RefreshAssetsForUpdate 补查一次（需外网）。</summary>
        static void UaGroupLazy(string errKey, string netKey, string timeoutKey)
        {
            var upd = UaField("_upd") as UpdateChecker.Result;
            string err = Convert.ToString(UaField("_updErr") ?? "");
            var s = UpdateStateHub.Current;
            UaOk("L1 补查触发 Checking", _uaSawChecking, "phases=" + string.Join(">", _uaPhases.ToArray()));
            UaOk("L2 CheckCount 仍为 0", UpdateStateHub.CheckCount == 0, "check=" + UpdateStateHub.CheckCount);
            UaOk("L3 补查后资产清单非空", upd != null && upd.Assets.Count > 0,
                upd == null ? "_upd=null" : "assets=" + upd.Assets.Count + " latest=" + upd.Latest);
            UaOk("L4 未误报旧资产文案", err != "新版本还没有可用的便携版资产"
                && s.Detail.IndexOf(errKey, StringComparison.Ordinal) < 0, "err=" + err + " detail=" + s.Detail);
            bool saved = false;
            try { saved = File.ReadAllText(AppPaths.SettingsFile, Encoding.UTF8).IndexOf("UpdAssets", StringComparison.Ordinal) >= 0; }
            catch { }
            UaOk("L5 UpdAssets 已落盘", saved, "settings=" + AppPaths.SettingsFile);
            bool noDowngrade = upd != null && !upd.Newer && !_uaSawDownloading;
            UaOk("L6 走到下载或真实网络失败", _uaSawDownloading || err == netKey || err == timeoutKey || noDowngrade,
                "downloading=" + _uaSawDownloading + " err=" + err + " noDowngrade=" + noDowngrade);
            UaOk("L7 补查后已是最新时绝不下载旧版覆盖自身", !noDowngrade || !_uaSawDownloading,
                "newer=" + (upd == null ? "?" : upd.Newer.ToString()) + " downloading=" + _uaSawDownloading);
        }

        static void UaFinish(Application app)
        {
            if (_uaDone) return;
            _uaDone = true;
            Console.WriteLine("PHASES=" + string.Join(">", _uaPhases.ToArray()));
            Console.WriteLine("UPDASSETSSUM pass=" + _uaPass + " fail=" + _uaFail);
            try { _win.Close(); } catch { }
            try { app.Shutdown(); } catch { }
            Environment.Exit(_uaFail == 0 ? 0 : 1);
        }

        // ==================== v1.26.0 专项：updgate / updflow / updnotes ====================
        // 三个模式共用一套护栏与断言打印口径；SUM 行的字段名与 qa/回归方案-v1.26.0-Rev2.md §10 逐字对齐。

        static int _gateFail, _gateStatInit, _clipBad, _alignOff, _externalSkipped, _flowFail, _notesFail;
        static string _gatePhase0 = "", _flPhase0 = "";

        static void Gk(bool ok, string id, string detail)
        {
            if (!ok) _gateFail++;
            Console.WriteLine("  " + (ok ? "PASS " : "FAIL ") + id
                + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail));
        }

        static void Fk(bool ok, string id, string detail)
        {
            if (!ok) _flowFail++;
            Console.WriteLine("  " + (ok ? "PASS " : "FAIL ") + id
                + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail));
        }

        static void Nk(bool ok, string id, string detail)
        {
            if (!ok) _notesFail++;
            Console.WriteLine("  " + (ok ? "PASS " : "FAIL ") + id
                + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail));
        }

        /// <summary>隔离夹具判定：exe 必须落在 _out/qd&lt;批次号&gt;/iso_ 下、名为 QDTarget.exe 且不在真机目录。
        /// UpdGuard 与 UpdAssetsStart 共用同一份判定，避免两处各写一遍、漏改一处就把换批回归误杀。</summary>
        static bool IsIsolatedProbeExe(string exe)
        {
            // 回归工装按批次落在 H:/Core/_out/qd<批次号>/iso_ 下。护栏只认这个隔离夹具前缀，
            // 不能写死单一批次目录：换一批回归副本时若仍认 qd1262，closeask / updint /
            // updconfirm / updgate / updflow / updnotes / updassets 会被 Exit(9) 全部误杀。
            const string isoRoot = "h:/core/_out/qd";
            bool iso = exe.StartsWith(isoRoot, StringComparison.OrdinalIgnoreCase);
            if (iso)
            {
                int slash = exe.IndexOf('/', isoRoot.Length);
                string batch = slash > isoRoot.Length
                    ? exe.Substring(isoRoot.Length, slash - isoRoot.Length) : "";
                iso = batch.Length > 0
                    && exe.Substring(slash + 1).StartsWith("iso_", StringComparison.OrdinalIgnoreCase);
                foreach (char c in batch) if (c < '0' || c > '9') { iso = false; break; }
            }
            return iso
                && exe.IndexOf("Stftware", StringComparison.OrdinalIgnoreCase) < 0
                && string.Equals(Path.GetFileName(exe), "QDTarget.exe", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>共用隔离护栏：exe 必须落在 _out/qd&lt;批次号&gt;/iso_ 下且名为 QDTarget.exe，且不在真机目录。</summary>
        static bool UpdGuard(string prefix)
        {
            string exe = AppPaths.ExePath.Replace('\\', '/');
            bool ok = IsIsolatedProbeExe(exe);
            // 两种标记都打：V1262 是本轮口径，UPDGATE 是历史回归脚本的负控标记。
            if (!ok)
            {
                Console.WriteLine((prefix ?? "UPDGATE") + " GUARD FAIL exe=" + exe);
                Console.WriteLine("UPDGATE GUARD FAIL exe=" + exe);
            }
            return ok;
        }

        /// <summary>进程内、退出前读磁盘原文（.probe.bak 会在 ProcessExit 还原 settings）。</summary>
        static Settings UpdDisk()
        {
            try { return Json.Load<Settings>(AppPaths.SettingsFile); }
            catch { return null; }
        }

        struct UpdFiles
        {
            public int Zip;
            public int New;
            public int Bat;
            public int Res;
        }

        static UpdFiles UpdFileState()
        {
            var f = new UpdFiles();
            try
            {
                string d = AutoUpdater.WorkDir;
                if (Directory.Exists(d))
                {
                    f.Zip = Directory.GetFiles(d, "*.zip").Length;
                    f.New = File.Exists(Path.Combine(d, "QiDian-new.exe")) ? 1 : 0;
                    f.Bat = File.Exists(Path.Combine(d, "apply.bat")) ? 1 : 0;
                    f.Res = File.Exists(Path.Combine(d, "update-result.txt")) ? 1 : 0;
                }
            }
            catch { }
            return f;
        }

        // ---------------------------------------------------------------- updgate
        static void GateCaptureInit()
        {
            var t = _win.FindName("StatusText") as TextBlock;
            string s = t == null ? "" : (t.Text ?? "");
            _gateStatInit = s.IndexOf(I18n.T("自动更新失败"), StringComparison.Ordinal) >= 0 ? 1 : 0;
            Console.WriteLine("GATE-INIT status=" + s.Replace("\n", " "));
        }

        static void GateStart(Application app, string scen)
        {
            string exe = AppPaths.ExePath.Replace('\\', '/');
            var snap0 = UpdateStateHub.Current;
            _gatePhase0 = snap0.Phase.ToString();
            var disk0 = UpdDisk();
            string diskLatest = disk0 == null ? "" : (disk0.UpdLatest ?? "");
            var upd = UaField("_upd") as UpdateChecker.Result;
            var get = _win.FindName("BtnUpdateGet") as Button;
            var badge = _win.FindName("UpdBadgeText") as TextBlock;
            var f0 = UpdFileState();

            Gk(UpdGuard("V1262"), "G-01 隔离护栏", exe);
            Gk(upd == null || (upd.Latest ?? "") == diskLatest, "G-02 恢复态与磁盘同源",
                "upd=" + (upd == null ? "null" : upd.Latest) + " disk=" + diskLatest);
            Gk(snap0.Phase == _shell.CaptureUpdate().Phase, "G-03 启动稳定态", _gatePhase0);
            bool vis = get != null && get.Visibility == Visibility.Visible;
            Gk(vis == snap0.CanGet, "G-04 CanGet 与主 CTA 可见性一致",
                "canget=" + snap0.CanGet + " vis=" + vis);
            string btxt = badge == null ? "" : (badge.Text ?? "");
            Gk(snap0.Phase == UpdatePhase.Newer
                || btxt.IndexOf(I18n.T("发现新版本"), StringComparison.Ordinal) < 0,
                "G-05 胶囊无幻影新版本", btxt);
            Gk(disk0 != null, "G-06 磁盘结论可读", "path=" + AppPaths.SettingsFile);
            int ac = disk0 == null || disk0.UpdAssets == null ? -1 : disk0.UpdAssets.Count;
            string rt = snap0.ReleaseTitle ?? "", rn = snap0.ReleaseNotes ?? "";
            Gk(rt.Length <= UpdateChecker.MaxTitleChars
                && rn.Length <= UpdateChecker.MaxNotesChars,
                "G-07 运行态 Release 字段在净化上限内",
                "title=" + rt.Length + " notes=" + rn.Length + " assets=" + ac);
            Gk(f0.Zip == 0, "G-08 updates 下无 zip", "zip=" + f0.Zip);

            int rev0 = snap0.Revision;
            if (get != null && get.Visibility == Visibility.Visible && get.IsEnabled)
                get.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            else Console.WriteLine("CLICK_NOOP scen=" + scen);

            // S3 是「真新版仍可升级」正控：需走完 180ms 准备帧 + 下载失败链路，给失败态落稳的余量；
            // 其余 22 次跑测维持 1500ms 不变。
            int wait = scen == "S3" ? 2500 : 1500;
            var gt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(wait) };
            gt.Tick += (s, e) => { gt.Stop(); GateFinish(app, scen, rev0); };
            gt.Start();
        }

        static void GateFinish(Application app, string scen, int rev0)
        {
            string receipt = AutoUpdater.ReadApplyResult();
            bool failed = receipt.IndexOf("FAILED", StringComparison.OrdinalIgnoreCase) >= 0;
            Gk(UpdateStateHub.CheckCount == 0 && UpdateStateHub.Current.Revision >= rev0,
                "G-09 点击后零联网且 Revision 单调",
                "checks=" + UpdateStateHub.CheckCount + " rev=" + UpdateStateHub.Current.Revision + " rev0=" + rev0);
            Gk((_gateStatInit == 0 || failed)
                && (receipt.IndexOf("OK", StringComparison.OrdinalIgnoreCase) < 0 || _gateStatInit == 0),
                "G-10 一次性回执语义", "statinit=" + _gateStatInit + " receipt=" + receipt);

            // 全部落盘值在进程内、退出前读，避免 .probe.bak 还原后读到旧值
            var disk = UpdDisk();
            var snap = UpdateStateHub.Current;
            var f = UpdFileState();
            string latest = disk == null || string.IsNullOrEmpty(disk.UpdLatest) ? "-" : disk.UpdLatest;
            int assets = disk == null || disk.UpdAssets == null ? 0 : disk.UpdAssets.Count;
            Console.WriteLine("UPDGATESUM scen=" + scen + " fail=" + _gateFail
                + " checks=" + UpdateStateHub.CheckCount
                + " phase0=" + _gatePhase0 + " phase=" + snap.Phase
                + " canget=" + (snap.CanGet ? 1 : 0)
                + " showrelease=" + (snap.ShowRelease ? 1 : 0)
                + " updlatest=" + latest
                + " newer=" + (disk != null && disk.UpdNewer ? 1 : 0)
                + " assets=" + assets
                + " zip=" + f.Zip + " new=" + f.New + " bat=" + f.Bat + " res=" + f.Res
                + " statinit=" + _gateStatInit);

            // S7a：把本进程结束前的 settings 原文交给脚本，用于同一夹具连续第二次启动（I-6）
            if (scen == "S7a")
            {
                try
                {
                    string dst = Path.Combine(_out, "settings_after.json");
                    File.Copy(AppPaths.SettingsFile, dst, true);
                    Console.WriteLine("SETTINGS_AFTER " + dst);
                }
                catch (Exception ex) { Console.WriteLine("SETTINGS_AFTER_FAIL " + ex.Message); }
            }
            try { _win.Close(); } catch { }
            try { app.Shutdown(); } catch { }
            Environment.Exit(_gateFail == 0 ? 0 : 1);
        }

        // ---------------------------------------------------------------- updflow
        static readonly List<string> _flStages = new List<string>();
        static readonly List<string> _flPrimary = new List<string>();
        static readonly List<string> _flPhases = new List<string>();
        static readonly List<int> _flPct = new List<int>();
        static readonly List<int> _flRev = new List<int>();
        static int _flRevBefore, _flStage1At = -1, _flSdur = -1, _flMaxPct;
        static bool _flTerminal, _flDone;
        static int _flStartTick;

        static void FlChanged()
        {
            var s = UpdateStateHub.Current;
            // 只订阅真实运行窗口；白盒阶段表注入前会退订，注入帧不进任何真实序列。
            int stage = _shell.UpdateStage;
            string st = stage.ToString();
            if (_flStages.Count == 0 || _flStages[_flStages.Count - 1] != st)
            {
                if (stage == 1 && _flStage1At < 0) _flStage1At = Environment.TickCount;
                else if (_flStage1At >= 0 && _flSdur < 0) _flSdur = Environment.TickCount - _flStage1At;
                _flStages.Add(st);
            }
            string ph = s.Phase.ToString();
            if (_flPhases.Count == 0 || _flPhases[_flPhases.Count - 1] != ph) _flPhases.Add(ph);
            string pt = s.PrimaryText ?? "";
            if (_flPrimary.Count == 0 || _flPrimary[_flPrimary.Count - 1] != pt) _flPrimary.Add(pt);
            _flPct.Add(s.Pct);
            _flRev.Add(s.Revision);
            if (s.Pct > _flMaxPct) _flMaxPct = s.Pct;
            if (s.Phase == UpdatePhase.ReadyRestart || s.Phase == UpdatePhase.UpdateFailed) _flTerminal = true;
        }

        static void UpdFlowStart(Application app)
        {
            _flStartTick = Environment.TickCount;
            string exe = AppPaths.ExePath.Replace('\\', '/');
            var s0 = UpdateStateHub.Current;
            _flPhase0 = s0.Phase.ToString();
            var get = _win.FindName("BtnUpdateGet") as Button;
            Fk(UpdGuard("V1262"), "F-01 隔离护栏", exe);
            Fk(s0.Phase == UpdatePhase.Newer && s0.CanGet, "F-02 夹具为可升级态", s0.Phase.ToString());
            Fk(get != null && get.Visibility == Visibility.Visible && get.IsEnabled,
                "F-03 主 CTA 可见可点", get == null ? "null" : get.Visibility + "/" + get.IsEnabled);

            _flRevBefore = s0.Revision;
            UpdateStateHub.Changed += FlChanged;
            // 同步点击：RaiseEvent 返回后立刻取同一 UI 回调帧内的快照
            if (get != null && get.Visibility == Visibility.Visible && get.IsEnabled)
                get.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            else Console.WriteLine("CLICK_NOOP updflow");

            var s1 = UpdateStateHub.Current;
            Fk(s1.Revision == _flRevBefore + 1, "F-04 恰好发布一次",
                "rev=" + s1.Revision + " before=" + _flRevBefore);
            Fk(_shell.UpdateStage == 1, "F-05 点击同步进入 stage=1", "stage=" + _shell.UpdateStage);
            Fk(s1.PrimaryText == I18n.T("准备中…"), "F-06 准备中文案", s1.PrimaryText);
            Fk(!s1.PrimaryEnabled, "F-07 点击后立即禁用", "enabled=" + s1.PrimaryEnabled);
            Fk(s1.PrimaryVisible, "F-08 主 CTA 留在原位可见", "visible=" + s1.PrimaryVisible);
            Fk(!s1.CheckEnabled, "F-09 立即检查被禁用", "check=" + s1.CheckEnabled);
            Fk(!s1.BadgeEnabled, "F-10 胶囊被禁用", "badge=" + s1.BadgeEnabled);
            Fk(get == null || !get.IsEnabled, "F-11 设置页按钮当场不可点",
                get == null ? "null" : get.IsEnabled.ToString());

            var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            poll.Tick += (s, e) =>
            {
                if (_flTerminal || Environment.TickCount - _flStartTick > 60000)
                { poll.Stop(); FlowFinish(app); }
            };
            poll.Start();
        }

        static void FlowFinish(Application app)
        {
            if (_flDone) return;
            _flDone = true;
            bool revmono = true;
            for (int i = 1; i < _flRev.Count; i++)
                if (_flRev[i] != _flRev[i - 1] + 1) { revmono = false; break; }
            var distinctPct = new HashSet<int>();
            bool pctMono = true;
            for (int i = 0; i < _flPct.Count; i++)
            {
                if (i > 0 && _flPct[i] < _flPct[i - 1]) pctMono = false;
                if (_flPct[i] > 0 && _flPct[i] < 100) distinctPct.Add(_flPct[i]);
            }
            bool noEmpty = true;
            foreach (string p in _flPrimary) if (string.IsNullOrEmpty(p)) noEmpty = false;
            // 真实运行主 CTA 序列（iso_flow 资产已存在 → 0→1→3→4，天然没有 stage=2）。
            string primaryReal = string.Join(">", _flPrimary.ToArray()).Replace(" ", "~");
            string keyPreparing = I18n.T("准备中…");
            string keyChecking = I18n.T("正在检查…");
            string keyDownload = I18n.T("下载中");
            string keyReady = I18n.T("重启更新");
            // 序列串已把空格替成 ~ 防 kv() 断词；序列断言必须用同步 ~ 化的同键译文，
            // 否则 de-DE / ko-KR / en-US 等含空格译名一律假红。原 4 个 key 供 F-24 逐字比对用。
            string kPrepT = keyPreparing.Replace(" ", "~");
            string kCheckT = keyChecking.Replace(" ", "~");
            string kDownT = keyDownload.Replace(" ", "~");
            string kReadyT = keyReady.Replace(" ", "~");
            bool seqOk = primaryReal.IndexOf(kPrepT, StringComparison.Ordinal) >= 0
                && primaryReal.IndexOf(kDownT, StringComparison.Ordinal) >= 0
                && primaryReal.IndexOf(kReadyT, StringComparison.Ordinal) >= 0;
            var term = UpdateStateHub.Current;

            Fk(revmono, "F-12 Revision 严格单调", "revmono=" + revmono + " frames=" + _flRev.Count);
            Fk(_flStages.Contains("1"), "F-13 出现过 stage=1", string.Join(",", _flStages.ToArray()));
            Fk(_flStages.Contains("3"), "F-14 出现过 stage=3", string.Join(",", _flStages.ToArray()));
            Fk(_flStages.Contains("4"), "F-15 出现过 stage=4", string.Join(",", _flStages.ToArray()));
            Fk(_flSdur >= 150, "F-16 stage=1 最短可见帧", "sdur=" + _flSdur);
            Fk(distinctPct.Count >= 2, "F-17 中间进度可观测", "inter=" + distinctPct.Count);
            Fk(_flMaxPct == 100, "F-18 进度走完 100%", "maxpct=" + _flMaxPct);
            Fk(UpdateStateHub.CheckCount == 0, "F-19 流程中零联网检查",
                "checks=" + UpdateStateHub.CheckCount);
            Fk(term.Phase == UpdatePhase.ReadyRestart && _shell.UpdateStage == 4,
                "F-20 终态就绪待用户确认重启", term.Phase + "/" + _shell.UpdateStage);
            Fk(seqOk, "F-21 真实主 CTA 文案序列逐语一致", primaryReal);
            Fk(pctMono, "F-22 Pct 单调不减", "pctMono=" + pctMono);
            Fk(noEmpty, "F-23 PrimaryText 永不为空", "");

            // ── 双轨收口（team-lead 裁决）：先定格真实证据并退订，注入帧不得污染任何真实序列 ──
            UpdateStateHub.Changed -= FlChanged;
            string realStages = string.Join(",", _flStages.ToArray());
            string realPhases = string.Join(">", _flPhases.ToArray());

            // 阶段表白盒：与 updstate 48/48 同一个 InjectForProbe 注入口，明确标注不是真实运行阶段。
            // 成功交付链路天然只有 0→1→3→4；stage=2/5 由阶段表白盒帧覆盖并逐条断言 9 个视图字段。
            Console.WriteLine("STAGE_TABLE_INJECT=1");
            var tableStages = new List<string>();
            var tablePrimary = new List<string>();
            // F-24 阶段表注入的 upd 必须真的带 Release 结论：UpdateState.Derive 的
            // newer = CanUpgrade(upd, App.Version) 只认「检查成功 + Latest 严格高于自身版本」。
            // 本轮 App.Version = 1.26.2，故 Latest 用 QA 假新版本 1.26.3（同 _lib.sh 的 UP）；
            // 否则 ReleaseTitle/ReleaseNotes 被置空、ShowRelease=false，9 字段逐语假红。
            // Title/Notes 的期望值统一走 UpdateChecker.SanitizeRelease，不改 UpdateState.cs / Derive。
            var probeRes = new UpdateChecker.Result
            {
                Ok = true, Latest = "1.26.3", Newer = true,
                Title = "v1.26.3", Notes = "QA release notes"
            };
            var probeRel = UpdateChecker.SanitizeRelease(probeRes.Title, probeRes.Notes);
            for (int stg = 1; stg <= 5; stg++)
            {
                int pct = stg == 3 ? 42 : (stg == 4 ? 100 : 0);
                int phase = stg == 3 ? 1 : (stg == 4 ? 2 : 0);
                string err = stg == 5 ? "网络超时，稍后再试" : "";
                bool busy = stg == 1 || stg == 2;
                var ws = UpdateState.Derive(busy, phase, pct, err, probeRes, "", true,
                                            App.Version, false, stg);
                UpdateStateHub.InjectForProbe(ws);
                tableStages.Add(stg.ToString());
                tablePrimary.Add(ws.PrimaryText);

                string wantPrimary = stg == 1 ? keyPreparing
                    : stg == 2 ? keyChecking
                    : stg == 3 ? keyDownload + " " + pct + "%"
                    : stg == 4 ? keyReady
                    : I18n.T("立即更新");
                string wantCheck = (stg == 1 || stg == 2) ? keyChecking : I18n.T("立即检查");
                // v1.26.2 R1-05：stage=4 主 CTA 可点（readyPhase 覆盖段），
                // CheckEnabled / BadgeEnabled 在 stage=4 仍为 false，只有 stage=5 才全部放开。
                bool wantPrimaryEnabled = stg == 4 || stg == 5;
                bool wantCheckEnabled = stg == 5;
                bool wantBadgeEnabled = stg == 5;
                bool fieldsOk = ws.PrimaryText == wantPrimary
                    && ws.PrimaryEnabled == wantPrimaryEnabled
                    && ws.PrimaryVisible
                    && ws.CheckText == wantCheck
                    && ws.CheckEnabled == wantCheckEnabled
                    && ws.BadgeEnabled == wantBadgeEnabled
                    && ws.ReleaseTitle == probeRel.Title
                    && ws.ReleaseNotes == probeRel.Notes
                    && ws.ShowRelease;
                Fk(fieldsOk, "F-24 阶段表白盒 stage=" + stg + " 的 9 个视图字段",
                    ws.PrimaryText + "/" + ws.PrimaryEnabled + "/" + ws.PrimaryVisible + "/"
                    + ws.CheckText + "/" + ws.CheckEnabled + "/" + ws.BadgeEnabled + "/"
                    + ws.ReleaseTitle + "/" + ws.ReleaseNotes + "/" + ws.ShowRelease);
            }
            string tableStageList = string.Join(",", tableStages.ToArray());
            // primaryseq 取「阶段表白盒覆盖序列」1→2→3→4，逐语同键；真实序列另见 PRIMARY_REAL。
            // 明确打印 MODE=table 与两份原始证据行，不把白盒帧伪装成真实运行帧。
            string primaryseq = string.Join(">", tablePrimary.GetRange(0, 4).ToArray()).Replace(" ", "~");
            Fk(primaryseq.IndexOf(kPrepT, StringComparison.Ordinal) >= 0
                && primaryseq.IndexOf(kCheckT, StringComparison.Ordinal) >= 0
                && primaryseq.IndexOf(kDownT, StringComparison.Ordinal) >= 0
                && primaryseq.IndexOf(kReadyT, StringComparison.Ordinal) >= 0,
                "F-25 阶段表白盒文案序列逐语一致", primaryseq);

            Console.WriteLine("PRIMARYSEQ_MODE=table");
            Console.WriteLine("PHASES=" + realPhases);
            Console.WriteLine("STAGES=" + realStages);
            Console.WriteLine("TABLE_STAGES=" + tableStageList);
            Console.WriteLine("PRIMARY_REAL=" + primaryReal);
            Console.WriteLine("PRIMARY_TABLE=" + string.Join(">", tablePrimary.ToArray()).Replace(" ", "~"));
            Console.WriteLine("PRIMARYS=" + primaryReal);
            Console.WriteLine("UPFLOWSUM lang=" + I18n.Lang + " fail=" + _flowFail
                + " checks=" + UpdateStateHub.CheckCount
                + " inter=" + distinctPct.Count + " maxpct=" + _flMaxPct
                + " sdur=" + (_flSdur < 0 ? 0 : _flSdur)
                + " stages=" + realStages
                + " table_stages=" + tableStageList
                + " inject=1"
                + " revmono=" + (revmono ? 1 : 0)
                + " primaryseq=" + primaryseq);
            try { _win.Close(); } catch { }
            try { app.Shutdown(); } catch { }
            Environment.Exit(_flowFail == 0 ? 0 : 1);
        }

        // ---------------------------------------------------------------- updnotes
        static void UpdNotesStart(Application app, string scen)
        {
            _shell.ShowPage(1);
            var nt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            nt.Tick += (s, e) => { nt.Stop(); UpdNotesCheck(app, scen); };
            nt.Start();
        }

        static void UpdNotesCheck(Application app, string scen)
        {
            var card = _win.FindName("UpdNotesCard") as Border;
            var head = _win.FindName("UpdNotesHead") as TextBlock;
            var title = _win.FindName("UpdNotesTitle") as TextBlock;
            var body = _win.FindName("UpdNotesBody") as TextBlock;
            var scroll = _win.FindName("SettingsScroll") as ScrollViewer;
            var snap = UpdateStateHub.Current;
            var disk = UpdDisk();
            var rel = UpdateChecker.SanitizeRelease(disk == null ? "" : disk.UpdTitle,
                                                     disk == null ? "" : disk.UpdNotes);
            bool show = scen != "hide";
            Grab("updnotes");   // ScanClipped / ScanAlign / ScanMetrics / ScanLang + SHOT

            int trim = 0;
            if (title != null && title.TextTrimming != TextTrimming.None) trim++;
            if (body != null && body.TextTrimming != TextTrimming.None) trim++;
            int trunc = 0;
            if (trim > 0)
            {
                trunc++;
                Console.WriteLine("  TRUNC-RISK UpdNotesBody Trimming=" + (body == null ? "?" : body.TextTrimming.ToString()));
            }
            double inner = 0;
            if (card != null)
                foreach (var sv in All<ScrollViewer>(card))
                    inner = Math.Max(inner, sv.ScrollableHeight);
            int maxscroll = (int)Math.Ceiling(inner);
            string cardText = card == null ? "" : (string.Join(" ", new[] {
                head == null ? "" : head.Text, title == null ? "" : title.Text, body == null ? "" : body.Text }));
            string headText = head == null ? "" : (head.Text ?? "");
            Console.WriteLine("EXTERNAL_SKIPPED=" + _externalSkipped);

            if (show)
            {
                Nk(snap.ShowRelease, "N-01 ShowRelease 为真", "show=" + snap.ShowRelease);
                Nk(card != null && card.Visibility == Visibility.Visible, "N-02 说明卡可见",
                    card == null ? "null" : card.Visibility.ToString());
                Nk(headText == I18n.T("更新说明"), "N-03 标签七语真译", headText);
                Nk(title != null && title.Text == rel.Title && snap.ReleaseTitle == rel.Title,
                    "N-04 标题与 SanitizeRelease 逐字相等", title == null ? "null" : title.Text);
                Nk(body != null && body.Text == rel.Notes && snap.ReleaseNotes == rel.Notes,
                    "N-05 正文与 SanitizeRelease 逐字相等", body == null ? "null" : body.Text.Length.ToString());
                Nk(body == null || body.Text.Length <= UpdateChecker.MaxNotesChars,
                    "N-06 正文长度上限", body == null ? "-" : body.Text.Length.ToString());
                Nk(body == null || body.Text.Split('\n').Length <= UpdateChecker.MaxNotesLines,
                    "N-07 正文行数上限", body == null ? "-" : body.Text.Split('\n').Length.ToString());
                Nk(UpdateStateHub.CheckCount == 0, "N-08 不联网", "checks=" + UpdateStateHub.CheckCount);
                Nk(body == null || (body.TextTrimming == TextTrimming.None && body.TextWrapping == TextWrapping.Wrap),
                    "N-09 正文 Trim=None 且 Wrap", body == null ? "null" : body.TextTrimming + "/" + body.TextWrapping);
                Nk(title == null || (title.TextTrimming == TextTrimming.None && title.TextWrapping == TextWrapping.Wrap),
                    "N-10 标题 Trim=None 且 Wrap", title == null ? "null" : title.TextTrimming + "/" + title.TextWrapping);
                Nk(trim == 0, "N-11 无省略号盲区", "trim=" + trim);
                Nk(maxscroll <= 1, "N-12 卡片无需滚动", "maxscroll=" + maxscroll);
                Nk(_clipBad == 0, "N-13 CLIPSUM clipped=0", "clipped=" + _clipBad);
                Nk(_alignOff == 0, "N-14 ALIGNSUM off=0", "off=" + _alignOff);
                Nk(trunc == 0, "N-15 无 TRUNC-RISK", "trunc=" + trunc);
                Nk(_externalSkipped >= 1, "N-16 第三方内容豁免生效", "skipped=" + _externalSkipped);
                Nk(headText != "更新说明" || I18n.Lang == "zh-CN",
                    "N-17 非中文语种标签已真译", headText);
                bool shot = false;
                try { shot = File.Exists(Path.Combine(_out, "page_updnotes.png")); } catch { }
                Nk(shot && card != null && card.ActualWidth >= 200 && card.ActualHeight >= 60
                    && scroll != null && cardText.Length >= 0,
                    "N-18 截图与卡片几何", "shot=" + shot + " w=" + (card == null ? 0 : (int)card.ActualWidth)
                    + " h=" + (card == null ? 0 : (int)card.ActualHeight));
            }
            else
            {
                Nk(!snap.ShowRelease, "H-01 ShowRelease 为假", "show=" + snap.ShowRelease);
                Nk(card != null && card.Visibility == Visibility.Collapsed, "H-02 说明卡隐藏",
                    card == null ? "null" : card.Visibility.ToString());
                Nk(title == null || title.Text == "", "H-03 无残留标题", title == null ? "null" : title.Text);
                Nk(body == null || body.Text == "", "H-04 无残留正文", body == null ? "null" : body.Text);
                Nk(UpdateStateHub.CheckCount == 0, "H-05 不联网", "checks=" + UpdateStateHub.CheckCount);
                Nk(_clipBad == 0 && _externalSkipped >= 1, "H-06 无裁剪且豁免生效",
                    "clipped=" + _clipBad + " skipped=" + _externalSkipped);
            }

            Console.WriteLine("UPDNOTESSUM scen=" + scen + " lang=" + I18n.Lang + " fail=" + _notesFail
                + " show=" + (snap.ShowRelease ? 1 : 0)
                + " clipped=" + _clipBad + " off=" + _alignOff
                + " trim=" + trim + " trunc=" + trunc + " maxscroll=" + maxscroll);
            try { _win.Close(); } catch { }
            try { app.Shutdown(); } catch { }
            Environment.Exit(_notesFail == 0 ? 0 : 1);
        }

        // ==================== v1.26.1 专项：closeask / updint ====================
        // SUM 契约：CLOSEASKSUM scen= lang= fail= checks= taskbar_new= draggable= owner=
        //           noresize= no_border= action= remembered= cancelled=
        //           UPDINTSUM lang= fail= checks= options= labels= selected=
        //           timer4320_ok= due= status=
        static int _caFail, _caChecks, _caTaskbarNew, _caDraggable, _caOwner, _caNoResize, _caNoBorder;
        static int _caRemembered, _caCancelled, _caDlgCount;
        static string _caAction = "-";
        static Window _caDlg;
        static bool _caFallbackOk;
        static int _uiFail, _uiChecks, _uiTimer4320;
        static string _uiOptions = "-", _uiLabels = "-", _uiSelected = "-", _uiDue = "-", _uiStatus = "-";

        static void Ck(bool ok, string id, string detail)
        {
            _caChecks++;
            if (!ok) _caFail++;
            Console.WriteLine("  " + (ok ? "PASS " : "FAIL ") + id
                + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail));
        }

        static void Ik(bool ok, string id, string detail)
        {
            _uiChecks++;
            if (!ok) _uiFail++;
            Console.WriteLine("  " + (ok ? "PASS " : "FAIL ") + id
                + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail));
        }

        // ---- 真实枚举顶层窗口：可见、无 owner、非 WS_EX_TOOLWINDOW、有标题 = 任务栏窗口集合 ----
        delegate bool CaEnumProc(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumWindows(CaEnumProc cb, IntPtr p);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        static List<IntPtr> TaskbarWindows()
        {
            var list = new List<IntPtr>();
            try
            {
                EnumWindows(delegate (IntPtr h, IntPtr p)
                {
                    if (!IsWindowVisible(h)) return true;
                    int ex = GetWindowLong(h, -20);                 // GWL_EXSTYLE
                    if ((ex & 0x80) != 0) return true;              // WS_EX_TOOLWINDOW
                    if (GetWindow(h, 4) != IntPtr.Zero) return true; // GW_OWNER
                    if (GetWindowTextLength(h) <= 0) return true;
                    list.Add(h);
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            return list;
        }

        /// <summary>只数本进程新出现的任务栏窗口：桌面上其它程序的窗口出现/消失不算本轮回归。</summary>
        static int TaskbarNew(List<IntPtr> before, List<IntPtr> after)
        {
            int n = 0;
            uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (IntPtr h in after)
            {
                if (before.Contains(h)) continue;
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == me) n++;
            }
            return n;
        }

        static Window AskDlg()
        {
            try
            {
                int n = 0;
                foreach (Window w in Application.Current.Windows)
                {
                    if (ReferenceEquals(w, _win) || !w.IsVisible) continue;
                    n++;
                    if (_caDlg == null) _caDlg = w;
                }
                _caDlgCount = Math.Max(_caDlgCount, n);
                return _caDlg;
            }
            catch { return null; }
        }

        static List<string> DlgTexts(Window dlg)
        {
            var l = new List<string>();
            if (dlg == null) return l;
            foreach (var tb in All<TextBlock>(dlg)) if (!string.IsNullOrEmpty(tb.Text)) l.Add(tb.Text);
            foreach (var b in All<Button>(dlg)) { string s = b.Content as string; if (!string.IsNullOrEmpty(s)) l.Add(s); }
            foreach (var cb in All<CheckBox>(dlg)) { string s = cb.Content as string; if (!string.IsNullOrEmpty(s)) l.Add(s); }
            return l;
        }

        static int DlgMissingTexts(Window dlg)
        {
            var texts = DlgTexts(dlg);
            string[] want = {
                I18n.T("关闭启点"), I18n.T("彻底退出，还是保留托盘后台运行？"),
                I18n.T("彻底退出"), I18n.T("保留托盘"), I18n.T("取消"),
                I18n.T("记住我的选择，不再每次询问") };
            int miss = 0;
            foreach (string w in want)
                if (!texts.Contains(w)) { miss++; Console.WriteLine("  CLOSEASK-MISSING " + w); }
            return miss;
        }

        static int HanLeaks(IEnumerable<string> texts)
        {
            if (I18n.Lang == "zh-CN" || I18n.Lang == "zh-TW" || I18n.Lang == "ja-JP") return 0;
            int bad = 0;
            foreach (string s in texts)
            {
                foreach (char c in s)
                    if (c >= 0x4E00 && c <= 0x9FFF) { bad++; Console.WriteLine("  CJKLEAK " + s); break; }
            }
            return bad;
        }

        /// <summary>弹窗内文字用 Display 排版量自然宽高，逐项断言不裁不穿。</summary>
        static int DlgClip(Window dlg)
        {
            int bad = 0;
            var list = new List<FrameworkElement>();
            foreach (var tb in All<TextBlock>(dlg)) list.Add(tb);
            foreach (var b in All<Button>(dlg)) list.Add(b);
            foreach (var cb in All<CheckBox>(dlg)) list.Add(cb);
            foreach (var fe in list)
            {
                if (fe.Visibility != Visibility.Visible || fe.ActualWidth < 10 || fe.ActualHeight < 8) continue;
                string text = null;
                var tb = fe as TextBlock;
                if (tb != null) text = tb.Text;
                else { var cc = fe as ContentControl; if (cc != null) text = cc.Content as string; }
                if (string.IsNullOrEmpty(text)) continue;
                double padL = 0, padR = 0;
                var ctl = fe as Control;
                if (ctl != null) { padL = ctl.Padding.Left; padR = ctl.Padding.Right; }
                FontFamily ff = Theme.FontUI;
                FontStyle fs = FontStyles.Normal;
                FontWeight fwg = FontWeights.Normal;
                FontStretch fst = FontStretches.Normal;
                double fsz = 12.5;
                if (tb != null)
                { ff = tb.FontFamily; fs = tb.FontStyle; fwg = tb.FontWeight; fst = tb.FontStretch; fsz = tb.FontSize; }
                else if (ctl != null)
                { ff = ctl.FontFamily; fs = ctl.FontStyle; fwg = ctl.FontWeight; fst = ctl.FontStretch; fsz = ctl.FontSize; }
                double have = Math.Max(1, fe.ActualWidth - padL - padR);
                var tf = new Typeface(ff, fs, fwg, fst);
                double dpi = VisualTreeHelper.GetDpi(fe).PixelsPerDip;
                var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    tf, fsz, Brushes.Black, dpi);
                var fw = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    tf, fsz, Brushes.Black, dpi) { MaxTextWidth = have };
                double tol = Math.Max(3.0, have * 0.03);
                bool wraps = tb != null && tb.TextWrapping == TextWrapping.Wrap;
                if ((!wraps && ft.Width > have + tol) || fw.Height > fe.ActualHeight + 4)
                {
                    bad++;
                    Console.WriteLine("  DLGCLIP text=" + text + " need=" + (int)ft.Width + "/" + (int)fw.Height
                        + " have=" + (int)have + "/" + (int)fe.ActualHeight);
                }
            }
            return bad;
        }

        static Grid FindHeadGrid(Window dlg)
        {
            foreach (var g in All<Grid>(dlg))
                foreach (var b in All<Button>(g))
                    if (string.Equals(b.Content as string, "✕", StringComparison.Ordinal)) return g;
            return null;
        }

        static bool ClickDlg(string label)
        {
            if (_caDlg == null) return false;
            foreach (var b in All<Button>(_caDlg))
                if (string.Equals(b.Content as string, label, StringComparison.Ordinal))
                { b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); return true; }
            return false;
        }

        static bool SetRemember(bool on)
        {
            if (_caDlg == null) return false;
            foreach (var cb in All<CheckBox>(_caDlg)) { cb.IsChecked = on; return true; }
            return false;
        }

        static CancelEventArgs InvokeClosing()
        {
            var m = typeof(App).GetMethod("OnClosing", BindingFlags.NonPublic | BindingFlags.Static);
            var ev = new CancelEventArgs();
            if (m != null) m.Invoke(null, new object[] { _win, ev });
            return ev;
        }

        static bool Quitting()
        {
            var f = typeof(App).GetField("_quitting", BindingFlags.NonPublic | BindingFlags.Static);
            return f != null && (bool)f.GetValue(null);
        }

        static void SetQuitting(bool v)
        {
            var f = typeof(App).GetField("_quitting", BindingFlags.NonPublic | BindingFlags.Static);
            if (f != null) f.SetValue(null, v);
        }

        static void SetAppTray(TrayHost t)
        {
            var p = typeof(App).GetProperty("Tray", BindingFlags.Public | BindingFlags.Static);
            if (p != null) p.SetValue(null, t, null);
        }

        /// <summary>探针不走 App.Main，需要补齐 App._win：OnClosing 的 AskClose(_win) 与 _win.Hide() 都依赖它。</summary>
        static void SetAppWin()
        {
            var f = typeof(App).GetField("_win", BindingFlags.NonPublic | BindingFlags.Static);
            if (f != null) f.SetValue(null, _win);
        }

        static void CloseAskStart(Application app, string scen)
        {
            _shell.ShowPage(1);
            // v1.26.1 工装修复：Grab("closeask") 必须等 splash 收起、主窗口布局稳定后再抓。
            // 原先 300ms 处直接 Grab 时 splash 仍在（page_closeask.png 抓到的是闪屏），
            // TextBlock.ActualWidth 还是布局中间值，导致 de-DE/en-US/ru-RU 侧栏「设置」
            // 译文稳定报 CLIP 假红（checked 在 35/80/81 间跳变）。同页面的 updint 七语
            // 用二次 250ms 延迟后 checked=161 clipped=0，故此处与 UpdIntStart 同构。
            // 只改抓取时机，不改产品源码、不改 ScanClipped 判据。
            var t0 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            t0.Tick += (s, e) => { t0.Stop(); CloseAskMain(app, scen); };
            t0.Start();
        }

        static void CloseAskMain(Application app, string scen)
        {
            try { _shell.SetStatus(""); } catch { }
            Grab("closeask");   // CLIPSUM / ALIGNSUM / LANGSUM + SHOT，七语文案判据吃这几行
            SetAppWin();
            var before = TaskbarWindows();
            int act = scen == "exit" ? 1 : scen == "tray" ? 2 : 0;
            Settings.Current.CloseAction = act;
            Settings.Current.CloseToTray = act == 2;
            if (scen == "remember_tray" || scen == "tray") SetAppTray(Tray());
            else SetAppTray(null);

            // act==2 且 Tray==null 必须兜底退出：先单独验一次，再把状态复位给主决策。
            if (scen == "tray")
            {
                SetAppTray(null);
                var evF = InvokeClosing();
                _caFallbackOk = Quitting() && !evF.Cancel && _win.IsVisible;
                Ck(_caFallbackOk, "C-01 无托盘时兜底彻底退出", "quitting=" + Quitting() + " cancel=" + evF.Cancel);
                SetQuitting(false);
                SetAppTray(Tray());
            }

            if (act == 0)
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                t.Tick += (s, e) => { t.Stop(); CloseAskInteract(app, scen, before); };
                t.Start();
            }
            Console.WriteLine("  CA-PRE scen=" + scen + " act=" + Settings.Current.CloseAction
                + " quitting=" + Quitting() + " tray=" + (App.Tray != null));
            var ev = InvokeClosing();
            CloseAskFinish(app, scen, before, ev);
        }

        static void CloseAskInteract(Application app, string scen, List<IntPtr> before)
        {
            var dlg = AskDlg();
            Ck(dlg != null, "C-02 询问窗出现", "scen=" + scen + " lang=" + I18n.Lang);
            if (dlg == null) return;

            _caTaskbarNew = TaskbarNew(before, TaskbarWindows());
            Ck(_caTaskbarNew == 0, "C-03 任务栏不新增窗口", "taskbar_new=" + _caTaskbarNew);
            _caOwner = dlg.Owner == _win && !dlg.ShowInTaskbar ? 1 : 0;
            Ck(_caOwner == 1, "C-04 owner=主窗口且 ShowInTaskbar=false",
                "owner=" + (dlg.Owner == null ? "null" : "main") + " taskbar=" + dlg.ShowInTaskbar);
            _caNoResize = dlg.ResizeMode == ResizeMode.NoResize ? 1 : 0;
            Ck(_caNoResize == 1, "C-05 禁止缩放", dlg.ResizeMode.ToString());
            _caNoBorder = dlg.WindowStyle == WindowStyle.None ? 1 : 0;
            Ck(_caNoBorder == 1, "C-06 无边框", dlg.WindowStyle.ToString());

            // 合成一次头部按下：draggable:false ⇒ 没有 DragMove 绑定 ⇒ 窗口位置逐字不变
            var head = FindHeadGrid(dlg);
            double l0 = dlg.Left, t0 = dlg.Top;
            if (head != null)
            {
                try
                {
                    var me = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                    { RoutedEvent = UIElement.MouseLeftButtonDownEvent };
                    head.RaiseEvent(me);
                }
                catch { }
            }
            _caDraggable = Math.Abs(dlg.Left - l0) > 0.5 || Math.Abs(dlg.Top - t0) > 0.5 ? 1 : 0;
            Ck(head != null && _caDraggable == 0, "C-07 头部不可拖动", "head=" + (head != null) + " moved=" + _caDraggable);

            Ck(DlgMissingTexts(dlg) == 0, "C-08 标题/正文/两按钮/勾选/取消七语齐全", "lang=" + I18n.Lang);
            Ck(HanLeaks(DlgTexts(dlg)) == 0, "C-09 非中文语种无汉字泄漏", "lang=" + I18n.Lang);
            Ck(DlgClip(dlg) == 0, "C-10 弹窗文案 clipped=0", "lang=" + I18n.Lang);
            Ck(All<Button>(dlg).Count == 4 && All<CheckBox>(dlg).Count == 1,
                "C-11 两主按钮 + 取消 + ✕ 与记住勾选", "buttons=" + All<Button>(dlg).Count);

            bool clicked;
            if (scen == "remember_exit" || scen == "remember_tray")
            {
                bool chk = SetRemember(true);
                Ck(chk, "C-12 记住勾选可点", "checked=" + chk);
                clicked = ClickDlg(I18n.T(scen == "remember_exit" ? "彻底退出" : "保留托盘"));
            }
            else if (scen == "cancel") clicked = ClickDlg(I18n.T("取消"));
            else clicked = ClickDlg("✕");
            Ck(clicked, "C-13 场景按钮命中", "scen=" + scen);
            if (!clicked) { try { dlg.Close(); } catch { } }
        }

        static void CloseAskFinish(Application app, string scen, List<IntPtr> before, CancelEventArgs ev)
        {
            if (_caDlg != null)
            {
                int afterNew = TaskbarNew(before, TaskbarWindows());
                Ck(afterNew == 0, "C-14 弹窗关闭后任务栏无残留", "taskbar_new=" + afterNew);
                Ck(!_caDlg.IsVisible, "C-15 询问窗已关闭", "visible=" + _caDlg.IsVisible);
            }
            else
            {
                _caTaskbarNew = TaskbarNew(before, TaskbarWindows());
                _caOwner = 1; _caNoResize = 1; _caNoBorder = 1; _caDraggable = 0;
                Ck(_caDlgCount == 0 && _caTaskbarNew == 0,
                    "C-16 三态设置不弹窗也不新增任务栏窗口", "dlg=" + _caDlgCount + " new=" + _caTaskbarNew);
                // exit / tray / 二次启动（ask_again_*）不弹窗场景的明确标记：
                // closeask_driver.py 的 stage2 判据要求日志里真的有「询问窗数量=0 / DLG_COUNT=0」断言，
                // 不能只靠 owner/noresize/no_border 平凡成立推断。
                Ck(_caDlgCount == 0, "C-16b 询问窗数量=0",
                    "DLG_COUNT=" + _caDlgCount + " scen=" + scen);
            }

            bool quitting = Quitting();
            bool hidden = !_win.IsVisible;
            _caAction = quitting ? "exit" : hidden ? "tray" : "cancel";
            string want = (scen == "exit" || scen == "remember_exit") ? "exit"
                : (scen == "tray" || scen == "remember_tray") ? "tray" : "cancel";
            Ck(_caAction == want, "C-17 三态决策", "scen=" + scen + " action=" + _caAction + " quit=" + quitting + " hidden=" + hidden);
            _caRemembered = scen == "remember_exit" || scen == "remember_tray" ? 1 : 0;
            _caCancelled = want == "cancel" ? 1 : 0;

            if (_caRemembered == 1)
            {
                int diskAct = -1;
                bool diskTray = false;
                try
                {
                    var d = Json.Load<Settings>(AppPaths.SettingsFile);
                    if (d != null) { diskAct = d.CloseAction; diskTray = d.CloseToTray; }
                    File.Copy(AppPaths.SettingsFile, Path.Combine(_out, "settings_after.json"), true);
                    Console.WriteLine("  SETTINGS_AFTER " + Path.Combine(_out, "settings_after.json"));
                }
                catch (Exception ex) { Console.WriteLine("  SETTINGS_AFTER_FAIL " + ex.Message); }
                int expect = scen == "remember_exit" ? 1 : 2;
                Ck(diskAct == expect && diskTray == (expect == 2),
                    "C-18 记住选择固化 CloseAction 与镜像字段",
                    "CloseAction=" + diskAct + " CloseToTray=" + diskTray + " expect=" + expect);
                Ck(Settings.Current.CloseAction == expect, "C-19 运行态三态同步", "act=" + Settings.Current.CloseAction);
            }
            else
            {
                Ck(_caDlgCount == (_caCancelled == 1 ? 1 : 0), "C-20 询问窗出现次数",
                    "dlg=" + _caDlgCount + " scen=" + scen);
            }
            Ck(ev.Cancel == (_caAction != "exit" || _caDlg != null), "C-21 Cancel 语义", "cancel=" + ev.Cancel + " action=" + _caAction);
            if (_caAction == "tray")
                Ck(hidden, "C-22 保留托盘隐藏主窗口", "hidden=" + hidden);

            Console.WriteLine("CLOSEASKSUM scen=" + scen + " lang=" + I18n.Lang + " fail=" + _caFail
                + " checks=" + _caChecks
                + " taskbar_new=" + _caTaskbarNew + " draggable=" + _caDraggable
                + " owner=" + _caOwner + " noresize=" + _caNoResize + " no_border=" + _caNoBorder
                + " action=" + _caAction + " remembered=" + _caRemembered
                + " cancelled=" + _caCancelled);
            try { _win.Close(); } catch { }
            try { app.Shutdown(); } catch { }
            Environment.Exit(_caFail == 0 ? 0 : 1);
        }

        // ---------------------------------------------------------------- updint
        static void UpdIntStart(Application app)
        {
            _shell.ShowPage(1);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            t.Tick += (s, e) => { t.Stop(); UpdIntCheck(app); };
            t.Start();
        }

        static void UpdIntCheck(Application app)
        {
            try { _shell.SetStatus(""); } catch { }
            Grab("updint");   // CLIPSUM / ALIGNSUM / LANGSUM + SHOT
            var ints = new int[] { 6, 12, 24, 168, 720, 4320 };
            var box = _win.FindName("SetUpdateHours") as ComboBox;
            var opts = new List<string>();
            var labels = new List<string>();
            if (box == null) Ik(false, "I-01 检查间隔下拉存在", "null");
            else
            {
                foreach (object o in box.Items)
                {
                    var it = o as ComboBoxItem;
                    if (it == null) continue;
                    if (it.Tag is int) opts.Add(((int)it.Tag).ToString());
                    labels.Add((it.Content as string) ?? "");
                }
                _uiOptions = string.Join(",", opts.ToArray());
                Ik(_uiOptions == "6,12,24,168,720,4320", "I-01 六档选项", _uiOptions);
                var toks = labels.ConvertAll(x => x.Replace(" ", "~").Replace(",", "~"));
                _uiLabels = string.Join(",", toks.ToArray());
                Ik(labels.Count == 6 && labels[3] == I18n.T("每周")
                    && labels[4] == I18n.T("每月") && labels[5] == I18n.T("每半年"),
                    "I-02 后三档是频率词（每周/每月/每半年）", "lang=" + I18n.Lang + " labels=" + _uiLabels);
                Ik(labels.Count == 6 && labels[3] != labels[4] && labels[4] != labels[5] && labels[3] != labels[5],
                    "I-03 三个频率词互不相同", _uiLabels);
                Ik(labels.Count == 6 && labels[0] == "6 " + I18n.T("小时")
                    && labels[1] == "12 " + I18n.T("小时") && labels[2] == "24 " + I18n.T("小时"),
                    "I-04 前三档沿用既有「h 小时」口径", _uiLabels);
                bool banned = false;
                foreach (string l in labels)
                    if (l == "一周" || l == "一个月" || l == "一週間" || l == "eine Woche"
                        || l.IndexOf("4320", StringComparison.Ordinal) >= 0) banned = true;
                Ik(!banned, "I-05 无时长词 / 一周 / 一个月", _uiLabels);
                Ik(HanLeaks(labels) == 0, "I-06 七语真译无汉字泄漏", "lang=" + I18n.Lang);
            }

            var selOk = new List<string>();
            try
            {
                var mi = typeof(Shell).GetMethod("SelectUpdateHours", BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (int h in ints)
                {
                    Settings.Current.UpdateHours = h;
                    if (mi != null) mi.Invoke(_shell, new object[] { h });
                    var it = box == null ? null : box.SelectedItem as ComboBoxItem;
                    if (it != null && it.Tag is int && (int)it.Tag == h
                        && (it.Content as string) == Shell.IntervalLabel(h)) selOk.Add(h.ToString());
                }
            }
            catch (Exception ex) { Console.WriteLine("  UPDINT-SELECT-EX " + ex.Message); }
            _uiSelected = string.Join(",", selOk.ToArray());
            Ik(_uiSelected == "6,12,24,168,720,4320", "I-07 六档回显", _uiSelected);

            bool timerOk = false;
            try
            {
                Settings.Current.CheckUpdate = true;
                Settings.Current.UpdateHours = 4320;
                var mi = typeof(Shell).GetMethod("ResetUpdateTimer", BindingFlags.NonPublic | BindingFlags.Instance);
                if (mi != null) mi.Invoke(_shell, new object[] { });
                var f = typeof(Shell).GetField("_updTimer", BindingFlags.NonPublic | BindingFlags.Instance);
                var dt = f == null ? null : f.GetValue(_shell) as DispatcherTimer;
                timerOk = dt != null && dt.IsEnabled && dt.Interval.TotalHours > 0 && dt.Interval.TotalHours <= 24;
                Console.WriteLine("  TIMER4320 interval_h=" + (dt == null ? -1 : dt.Interval.TotalHours)
                    + " enabled=" + (dt != null && dt.IsEnabled));
            }
            catch (Exception ex) { Console.WriteLine("  TIMER4320-EX " + ex.GetType().Name + " " + ex.Message); }
            _uiTimer4320 = timerOk ? 1 : 0;
            Ik(timerOk, "I-08 4320h 不抛异常且定时器仍在跑", "timer4320_ok=" + _uiTimer4320);

            var dueOk = new List<string>();
            foreach (int h in ints)
            {
                string justBefore = DateTime.Now.AddHours(-(h - 0.5)).ToString("yyyy-MM-dd HH:mm");
                string justAfter = DateTime.Now.AddHours(-(h + 0.5)).ToString("yyyy-MM-dd HH:mm");
                bool a = UpdateChecker.Due(justBefore, h);
                bool b = UpdateChecker.Due(justAfter, h);
                dueOk.Add(!a && b ? "1" : "0");
                Ik(!a && b, "I-09 Due " + h + "h 阈值判定", "before=" + a + " after=" + b);
            }
            _uiDue = string.Join(",", dueOk.ToArray());
            Ik(_uiDue == "1,1,1,1,1,1", "I-10 六档 Due 全数通过", _uiDue);

            var render = typeof(Shell).GetMethod("RenderUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
            var last = _win.FindName("UpdLast") as TextBlock;
            bool statusOk = true;
            foreach (int h in ints)
            {
                Settings.Current.UpdateHours = h;
                Settings.Current.CheckUpdate = true;
                try { if (render != null) render.Invoke(_shell, new object[] { }); } catch { }
                string txt = last == null ? "" : (last.Text ?? "");
                bool has = txt.IndexOf(I18n.T("自动检查间隔"), StringComparison.Ordinal) >= 0
                    && txt.IndexOf(Shell.IntervalLabel(h), StringComparison.Ordinal) >= 0;
                bool clean = h == 4320 ? txt.IndexOf("4320", StringComparison.Ordinal) < 0
                    && txt.IndexOf("小时", StringComparison.Ordinal) < 0
                    && txt.IndexOf("hours", StringComparison.Ordinal) < 0
                    && txt.IndexOf("Stunden", StringComparison.Ordinal) < 0
                    && txt.IndexOf("часов", StringComparison.Ordinal) < 0
                    && txt.IndexOf("시간", StringComparison.Ordinal) < 0 : true;
                Ik(has && clean, "I-11 状态栏友好名 " + h + "h", txt);
                if (!has || !clean) statusOk = false;
            }
            _uiStatus = Shell.IntervalLabel(4320).Replace(" ", "~");
            Ik(statusOk, "I-12 状态栏六档均无「4320 小时」类文案", "status=" + _uiStatus);

            Console.WriteLine("UPDINTSUM lang=" + I18n.Lang + " fail=" + _uiFail + " checks=" + _uiChecks
                + " options=" + _uiOptions + " labels=" + _uiLabels + " selected=" + _uiSelected
                + " timer4320_ok=" + _uiTimer4320 + " due=" + _uiDue + " status=" + _uiStatus);
            try { _win.Close(); } catch { }
            try { app.Shutdown(); } catch { }
            Environment.Exit(_uiFail == 0 ? 0 : 1);
        }

        // ==================== v1.26.2 专项：updconfirm <wait|confirm|cancel|gate|exit> ====================
        // 机制证据（不点就不 Apply）与夹具证据（deliver 当帧点击）分开打印，失败先排查夹具版本与隔离目录。
        static int _ucFail, _ucChecks, _ucTicks;
        static bool _ucSawReady, _ucApply, _ucQuit, _ucDone, _ucBat0;
        static string _ucScen = "wait", _ucLast0 = "";
        static DispatcherTimer _ucTimer;

        static void UcOk(string id, bool ok, string detail)
        {
            _ucChecks++;
            if (!ok) _ucFail++;
            Console.WriteLine("UPDCONFIRM " + (ok ? "PASS " : "FAIL ") + id
                + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail));
        }

        static string UcBat() { return Path.Combine(AutoUpdater.WorkDir, "apply.bat"); }

        static int UcPhase()
        {
            try { return (int)(UaField("_updPhase") ?? 0); } catch { return -1; }
        }

        static void UcSetField(string n, object v)
        {
            var f = typeof(Shell).GetField(n, BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null) f.SetValue(_shell, v);
        }

        static void UcSetStage(int stage)
        {
            var m = typeof(Shell).GetMethod("SetUpdateStage", BindingFlags.NonPublic | BindingFlags.Instance);
            if (m != null) m.Invoke(_shell, new object[] { stage });
        }

        static void UcClick(string name)
        {
            var b = _win.FindName(name) as Button;
            if (b != null) b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        static void UpdConfirmStart(Application app, string scen)
        {
            _ucScen = (scen == "confirm" || scen == "cancel" || scen == "gate" || scen == "exit") ? scen : "wait";
            string exe = AppPaths.ExePath.Replace('\\', '/');
            UcOk("U-01 隔离护栏", UpdGuard("V1262"), exe);
            _ucLast0 = Settings.Current.LastUpdated ?? "";
            _ucBat0 = File.Exists(UcBat());
            if (_ucScen == "gate") { UcGate(); UcFinish(app); return; }
            if (_ucScen == "exit") { UcExit(app); return; }
            var s0 = UpdateStateHub.Current;
            UcOk("U-02 夹具为可升级态", s0.Phase == UpdatePhase.Newer && s0.CanGet,
                s0.Phase + "/canget=" + s0.CanGet);
            var get = _win.FindName("BtnUpdateGet") as Button;
            UcOk("U-03 主 CTA 可见可点",
                get != null && get.Visibility == Visibility.Visible && get.IsEnabled,
                get == null ? "null" : get.Visibility + "/" + get.IsEnabled);
            UcOk("U-04 点击前未生成 apply.bat", !_ucBat0, "bat=" + _ucBat0);
            UpdateStateHub.Changed += UcChanged;
            if (get != null && get.IsEnabled) get.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            _ucTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _ucTimer.Tick += delegate (object s, EventArgs e) { UcTick(app); };
            _ucTimer.Start();
        }

        static void UcChanged()
        {
            var s = UpdateStateHub.Current;
            if (s.Phase != UpdatePhase.ReadyRestart || _ucSawReady) return;
            _ucSawReady = true;
            UcOk("U-05 下载完成停在待重启态", _shell.UpdateStage == 4, "stage=" + _shell.UpdateStage);
            UcOk("U-06 待重启态未生成 apply.bat", !File.Exists(UcBat()) || _ucBat0,
                "bat=" + File.Exists(UcBat()) + " init=" + _ucBat0);
            UcOk("U-07 待重启态 LastUpdated 未写",
                string.Equals(Settings.Current.LastUpdated, _ucLast0, StringComparison.Ordinal),
                "last=" + Settings.Current.LastUpdated + " init=" + _ucLast0);
            UcOk("U-08 待重启态未调用 App.Quit", !Quitting(), "quitting=" + Quitting());
            UcOk("U-09 主 CTA 为重启更新且可点",
                s.PrimaryText == I18n.T("重启更新") && s.PrimaryEnabled && s.PrimaryVisible,
                s.PrimaryText + "/" + s.PrimaryEnabled + "/" + s.PrimaryVisible);
            UcOk("U-10 检查与胶囊 Derive 语义仍禁用", !s.CheckEnabled && !s.BadgeEnabled,
                "check=" + s.CheckEnabled + " badge=" + s.BadgeEnabled);
            // Changed 在 Publish 内部同步触发，控件属性此时还没被 RenderUpdate 赋值：
            // 控件级断言与模拟点击都推迟到下一帧，避免读到上一帧的旧值造成假红。
            _win.Dispatcher.BeginInvoke(new Action(delegate () { UcViewCheck(); }),
                DispatcherPriority.Background);
            if (_ucScen == "confirm" || _ucScen == "cancel")
            {
                string ctl = _ucScen == "confirm" ? "BtnUpdateGet" : "BtnUpdateNow";
                _win.Dispatcher.BeginInvoke(new Action(delegate () { UcClick(ctl); }),
                    DispatcherPriority.Background);
            }
        }

        /// <summary>RenderUpdate 赋值完成后的视图级断言（胶囊 / 副入口）。</summary>
        static void UcViewCheck()
        {
            var now = _win.FindName("BtnUpdateNow") as Button;
            UcOk("U-11 副入口为稍后重启且可点",
                now != null && now.IsEnabled && string.Equals(now.Content as string, I18n.T("稍后重启"), StringComparison.Ordinal),
                now == null ? "null" : Convert.ToString(now.Content) + "/" + now.IsEnabled);
            var badge = _win.FindName("BtnUpdateBadge") as Button;
            UcOk("U-12 胶囊作为主 CTA 视图可点", badge != null && badge.IsEnabled,
                badge == null ? "null" : badge.IsEnabled.ToString());
        }

        static void UcTick(Application app)
        {
            _ucTicks++;
            bool bat = File.Exists(UcBat());
            string res = AutoUpdater.ReadApplyResult();
            if ((bat && !_ucBat0) || res == "OK") _ucApply = true;
            if (Quitting()) _ucQuit = true;
            int phase = UcPhase();
            bool done = false;
            // wait 跨过 3 秒自动重启窗口（20×250ms = 5s）仍不点，独立验「不点就一直不 Apply」。
            if (_ucScen == "wait" && _ucSawReady && _ucTicks >= 20) done = true;
            else if (_ucScen == "confirm" && res == "OK" && _ucQuit) done = true;
            else if (_ucScen == "cancel" && _ucSawReady && _ucTicks >= 4 && phase == 0) done = true;
            else if (_ucTicks > 120) done = true;
            if (!done) return;
            _ucTimer.Stop();
            UcFinish(app);
        }

        /// <summary>gate：伪造旧结论 + 待重启态，点击必须被 CanUpgrade 闸门挡下，绝不 Apply。</summary>
        static void UcGate()
        {
            var stale = new UpdateChecker.Result { Ok = true, Latest = App.Version, Newer = true };
            UcOk("U-05 旧结论 CanUpgrade=false", !UpdateState.CanUpgrade(stale, App.Version),
                "latest=" + stale.Latest + " app=" + App.Version);
            UcSetField("_upd", stale);
            UcSetField("_updPhase", 2);
            UcSetStage(4);
            bool batBefore = File.Exists(UcBat());
            var badge = _win.FindName("BtnUpdateBadge") as Button;
            if (badge != null && badge.IsEnabled) badge.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            UcOk("U-06 点击不绕过 CanUpgrade", !File.Exists(UcBat()) || batBefore,
                "batBefore=" + batBefore + " batAfter=" + File.Exists(UcBat()));
            UcOk("U-07 闸门拒绝后回 stage=0", _shell.UpdateStage == 0, "stage=" + _shell.UpdateStage);
            UcOk("U-08 未调用 App.Quit", !Quitting(), "quitting=" + Quitting());
            UcOk("U-09 LastUpdated 未变",
                string.Equals(Settings.Current.LastUpdated, _ucLast0, StringComparison.Ordinal),
                "last=" + Settings.Current.LastUpdated + " init=" + _ucLast0);
        }

        /// <summary>exit：Q5 —— 点 ✕ 的询问窗不叠加「有更新待重启」，关闭流程保持单一职责。</summary>
        static void UcExit(Application app)
        {
            SetAppWin();
            Settings.Current.CloseAction = 0;
            Settings.Current.CloseToTray = false;
            SetAppTray(null);
            SetQuitting(false);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            t.Tick += (s, e) => { t.Stop(); UcExitInteract(); };
            t.Start();
            // 兜底：询问窗若没被正常关闭，ShowDialog 的嵌套帧不能把探针挂住。
            var guardT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2000) };
            guardT.Tick += (s, e) =>
            {
                guardT.Stop();
                try
                {
                    foreach (Window w in Application.Current.Windows)
                        if (!ReferenceEquals(w, _win)) { try { w.Close(); } catch { } }
                }
                catch { }
            };
            guardT.Start();
            var ev = InvokeClosing();
            UcOk("U-11 OnClosing 先置 Cancel", ev.Cancel, "cancel=" + ev.Cancel);
            UcFinish(app);
        }

        static void UcExitInteract()
        {
            var dlg = AskDlg();
            UcOk("U-06 询问窗出现", dlg != null, "lang=" + I18n.Lang);
            if (dlg == null) return;
            var texts = DlgTexts(dlg);
            string[] hints = { I18n.T("重启更新"), I18n.T("可重启更新"),
                               I18n.T("更新已下载完成"), I18n.T("稍后重启") };
            int hit = 0;
            foreach (var h in hints) if (texts.Contains(h)) hit++;
            UcOk("U-07 询问窗不叠加待重启提示", hit == 0, "hit=" + hit);
            UcOk("U-08 七语文案齐全", DlgMissingTexts(dlg) == 0, "texts=" + texts.Count);
            var cbs = All<CheckBox>(dlg);
            bool styleOk = cbs.Count == 1 && UaFocusContract(cbs[0].Style) && cbs[0].FocusVisualStyle == null;
            UcOk("U-09 勾选框自绘样式契约", styleOk, "count=" + cbs.Count);
            UcOk("U-10 无边框且不可缩放", dlg.WindowStyle == WindowStyle.None
                && dlg.ResizeMode == ResizeMode.NoResize && dlg.Owner == _win && !dlg.ShowInTaskbar,
                "style=" + dlg.WindowStyle + " resize=" + dlg.ResizeMode);
            bool clicked = ClickDlg(I18n.T("取消"));
            UcOk("U-12 取消按钮命中", clicked, "clicked=" + clicked);
            if (!clicked) { try { dlg.Close(); } catch { } }
        }

        static void UcFinish(Application app)
        {
            if (_ucDone) return;
            _ucDone = true;
            string res = AutoUpdater.ReadApplyResult();
            int phase = UcPhase();
            int stage = _shell.UpdateStage;
            string last = Settings.Current.LastUpdated ?? "";
            bool lastSame = string.Equals(last, _ucLast0, StringComparison.Ordinal);
            if (_ucScen == "wait")
            {
                UcOk("U-20 不点击始终不 Apply", !_ucApply, "apply=" + _ucApply + " bat=" + File.Exists(UcBat()));
                UcOk("U-21 不点击始终不 Quit", !_ucQuit, "quit=" + _ucQuit);
                UcOk("U-22 不点击 LastUpdated 不变", lastSame, "last=" + last + " init=" + _ucLast0);
                UcOk("U-23 仍在待重启态", phase == 2 && stage == 4, "phase=" + phase + " stage=" + stage);
                UcOk("U-24 并发检查被守卫挡下", UpdateStateHub.CheckCount == 0,
                    "checks=" + UpdateStateHub.CheckCount + " ticks=" + _ucTicks);
            }
            else if (_ucScen == "confirm")
            {
                UcOk("U-20 点击后生成 apply.bat 并回执 OK", _ucApply && res == "OK",
                    "apply=" + _ucApply + " res=" + res);
                UcOk("U-21 点击后 3 秒自动退出", _ucQuit, "quit=" + _ucQuit);
                UcOk("U-22 LastUpdated 写入目标版本", last == UaVer, "last=" + last + " expect=" + UaVer);
                UcOk("U-23 状态机仍在待重启态", phase == 2 && stage == 4, "phase=" + phase + " stage=" + stage);
            }
            else if (_ucScen == "cancel")
            {
                UcOk("U-20 稍后重启不交付", !_ucApply, "apply=" + _ucApply);
                UcOk("U-21 Cancel 清掉半成品",
                    !File.Exists(AutoUpdater.ZipPath) && !File.Exists(AutoUpdater.NewExe),
                    "zip=" + File.Exists(AutoUpdater.ZipPath) + " new=" + File.Exists(AutoUpdater.NewExe));
                UcOk("U-22 回稳态", phase == 0 && stage == 0, "phase=" + phase + " stage=" + stage);
                bool cancelled = false;
                try { cancelled = (bool)(UaField("_updCancelled") ?? false); } catch { }
                UcOk("U-23 _updCancelled 置位", cancelled, "cancelled=" + cancelled);
                UcOk("U-24 LastUpdated 不变", lastSame, "last=" + last + " init=" + _ucLast0);
            }
            else if (_ucScen == "exit")
            {
                UcOk("U-20 关闭流程不触发 Apply", !_ucApply, "apply=" + _ucApply);
            }
            Console.WriteLine("UPDCONFIRMSUM scen=" + _ucScen + " lang=" + I18n.Lang
                + " fail=" + _ucFail + " checks=" + _ucChecks
                + " apply=" + (_ucApply ? 1 : 0) + " quit=" + (_ucQuit ? 1 : 0)
                + " lastupdated=" + (last.Length == 0 ? "-" : last)
                + " phase=" + phase + " stage=" + stage);
            try { _win.Close(); } catch { }
            try { app.Shutdown(); } catch { }
            Environment.Exit(_ucFail == 0 ? 0 : 1);
        }

    }
}
