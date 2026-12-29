using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QiDianSetup
{
    /// <summary>启点启动管理器 · 安装 / 升级 / 修复 / 卸载（自带载荷，无需外部依赖）。</summary>
    static class Program
    {
        public const string AppName = "启点启动管理器";
        public const string Version = "1.26.2";
        public const string Publisher = "启点工作室";
        public const string PayloadName = "QiDianApp.exe";
        public const string ExeName = "启点启动管理器.exe";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\QiDianStartupManager";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string RunValue = "QiDian";
        public static ApplicationContext Context;
        public static string UiLang, AppLang, AppTheme;   // 安装器界面语言 / 软件默认语言 / 主题偏好
        public static bool SilentLaunch;                   // 静默安装显式 --launch 才启动（GUI 由完成页决定）

        public static string DefaultDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\QiDian"); }
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool silent = false, uninstall = false, noShortcuts = false;
            bool forceDir = false, purge = false, demo = false, demoDone = false, animshot = false, probeBtnText = false;
            string dir = null, shot = null, dump = null, switchLang = null, chain = null;
            int debugStep = -1;
            foreach (string a in args)
            {
                string s = a.Trim();
                if (s.Equals("--silent", StringComparison.OrdinalIgnoreCase) || s.Equals("/S", StringComparison.OrdinalIgnoreCase)) silent = true;
                else if (s.Equals("--uninstall", StringComparison.OrdinalIgnoreCase) || s.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) uninstall = true;
                else if (s.Equals("--no-shortcuts", StringComparison.OrdinalIgnoreCase)) noShortcuts = true;
                else if (s.Equals("--force-dir", StringComparison.OrdinalIgnoreCase)) forceDir = true;
                else if (s.Equals("--purge", StringComparison.OrdinalIgnoreCase)) purge = true;
                else if (s.Equals("--progress", StringComparison.OrdinalIgnoreCase)) demo = true;
                else if (s.Equals("--done", StringComparison.OrdinalIgnoreCase)) demoDone = true;
                else if (s.Equals("--animshot", StringComparison.OrdinalIgnoreCase)) animshot = true;
                else if (s.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase)) dir = s.Substring(6).Trim('"');
                else if (s.StartsWith("--ui-lang=", StringComparison.OrdinalIgnoreCase)) UiLang = s.Substring(10).Trim('"');
                else if (s.StartsWith("--switch-lang=", StringComparison.OrdinalIgnoreCase)) switchLang = s.Substring(14).Trim('"');
                else if (s.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase)) AppLang = s.Substring(7).Trim('"');
                else if (s.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase)) AppTheme = s.Substring(8).Trim('"');
                else if (s.Equals("--launch", StringComparison.OrdinalIgnoreCase)) SilentLaunch = true;
                else if (s.Equals("--no-launch", StringComparison.OrdinalIgnoreCase)) SilentLaunch = false;
                else if (s.StartsWith("--shot=", StringComparison.OrdinalIgnoreCase)) shot = a.Substring(7).Trim('"');
                else if (s.StartsWith("--dump=", StringComparison.OrdinalIgnoreCase)) dump = a.Substring(7).Trim('"');
                else if (s.StartsWith("--step=", StringComparison.OrdinalIgnoreCase)) int.TryParse(s.Substring(7), out debugStep);
                else if (s.StartsWith("--chain=", StringComparison.OrdinalIgnoreCase)) chain = s.Substring(8).Trim('"');
                else if (s.Equals("--probe-btntext", StringComparison.OrdinalIgnoreCase)) probeBtnText = true;
            }

            SI18n.Load(string.IsNullOrEmpty(UiLang) ? SI18n.Detect() : UiLang);

            if (!uninstall)
            {
                string selfName = Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location);
                if (selfName != null && selfName.StartsWith("卸载", StringComparison.Ordinal)) uninstall = true;
            }

            if (silent)
            {
                try
                {
                    if (uninstall) { Setup.Remove(dir, purge); return 0; }
                    var info = Setup.Probe();
                    // 已经装过就自动沿用原目录；--force-dir 才允许静默改目录。
                    string target = (info.Installed && !forceDir) ? info.Dir : (string.IsNullOrEmpty(dir) ? Program.DefaultDir : dir);
                    if (info.Installed && !forceDir && Setup.Compare(info.Version, Program.Version) > 0)
                    {
                        Console.Error.WriteLine(SI18n.S("已安装更新版本 ") + info.Version + SI18n.S("，不执行降级安装"));
                        return 2;
                    }
                    Setup.Install(target, !noShortcuts, !noShortcuts, false, null, AppLang, AppTheme);
                    if (SilentLaunch) { try { Process.Start(Path.Combine(target, Program.ExeName)); } catch { } }
                    return 0;
                }
                catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 自绘控件文字刷新专项：真实 WinForms 消息循环里改 Text，观察是否触发重绘。
            // 修复前 Invalidate 计数为 0（屏幕停在「取消」，鼠标移入才变「完成」）。
            if (probeBtnText)
            {
                using (Form host = new Form { StartPosition = FormStartPosition.Manual, Location = new Point(-3000, -3000), Size = new Size(240, 120) })
                {
                    int nb = 0, nt = 0, nm = 0;
                    var b = new FlatBtn("取消", false); b.Invalidated += delegate { nb++; };
                    var t = new Toggle("选项", false); t.Invalidated += delegate { nt++; };
                    var m = new ModeCard("升级到 v1", ""); m.Invalidated += delegate { nm++; };
                    host.Controls.Add(b); host.Controls.Add(t); host.Controls.Add(m);
                    host.Show(); Application.DoEvents();
                    b.Text = "完成"; t.Text = "另一项"; m.Text = "重新安装 v1";
                    Application.DoEvents();
                    Console.WriteLine("BTNTEXT FlatBtn=" + nb + " Toggle=" + nt + " ModeCard=" + nm);
                    Console.WriteLine("BTNTEXT_SUM " + ((nb > 0 && nt > 0 && nm > 0) ? "PASS" : "FAIL"));
                }
                return 0;
            }

            if (shot != null)
            {
                SetupForm f = new SetupForm(uninstall, dir);
                {
                    f.Show();
                    if (debugStep >= 0 && debugStep <= 4) f.DebugStep(debugStep);
                    if (!string.IsNullOrEmpty(chain))
                    {
                        foreach (string part in chain.Split(','))
                        { int cs; if (int.TryParse(part.Trim(), out cs) && cs >= 0 && cs <= 4) f.DebugStep(cs); }
                    }
                    if (demo) f.DebugProgress();
                    if (demoDone) f.DebugDone();
                    if (!animshot) f.FreezeAnim();
                    if (animshot)
                    {
                        // 抓过渡中间帧：让 WinForms 消息循环跑几拍，Timer 才有机会推进动画
                        for (int i = 0; i < 4; i++) { Application.DoEvents(); Thread.Sleep(45); }
                    }
                    if (!string.IsNullOrEmpty(switchLang)) f = f.SwitchLanguageForTest(switchLang);
                    if (dump != null) File.WriteAllText(dump, f.DumpLayout());
                    Application.DoEvents();
                    using (Bitmap bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(shot, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    f.Close();
                }
                return 0;
            }

            Context = new ApplicationContext(new SetupForm(uninstall, dir));
            Application.Run(Context);
            return 0;
        }
    }

    /// <summary>卸载键里读出来的当前安装状态，类比 Inno Setup 的 AppID 检测。</summary>
    sealed class InstallInfo
    {
        public bool Installed;
        public string Version = "";
        public string Dir = "";
        public string UninstallString = "";
        public bool HasExe;
    }

    // ───────────────────────── 安装逻辑 ─────────────────────────
    static class Setup
    {
        /// <summary>登录计划任务的名称，与主程序 SelfStart.TaskName 保持一致。</summary>
        public const string BrokerTask = "QiDian Startup Manager";

        /// <summary>
        /// 检测是否已经安装：以卸载键为主线索，且必须能在 InstallLocation 里找到主程序，
        /// 避免残留的陈旧注册表项把安装器骗进「升级」模式。
        /// </summary>
        public static InstallInfo Probe()
        {
            var r = new InstallInfo();
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Program.UninstallKey, false))
                {
                    if (k == null) return r;
                    object v = k.GetValue("DisplayVersion"), d = k.GetValue("InstallLocation"), u = k.GetValue("UninstallString");
                    r.Version = v == null ? "" : v.ToString();
                    r.Dir = d == null ? "" : d.ToString();
                    r.UninstallString = u == null ? "" : u.ToString();
                }
                if (!string.IsNullOrEmpty(r.Dir))
                {
                    string exe = Path.Combine(r.Dir, Program.ExeName);
                    r.HasExe = File.Exists(exe);
                    r.Installed = r.HasExe;
                }
            }
            catch { }
            return r;
        }

        /// <summary>语义化版本比较：a&gt;b 返回 1，相等 0，小于 -1；非数字段按 0 处理。</summary>
        public static int Compare(string a, string b)
        {
            string[] x = (a ?? "").Split('.'), y = (b ?? "").Split('.');
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                int xi = 0, yi = 0;
                int.TryParse(i < x.Length ? x[i] : "0", out xi);
                int.TryParse(i < y.Length ? y[i] : "0", out yi);
                if (xi > yi) return 1;
                if (xi < yi) return -1;
            }
            return 0;
        }

        /// <summary>当前版本是否可以安装（已装更高版本时禁止降级）。</summary>
        public static bool CanInstall(InstallInfo info)
        {
            return info == null || !info.Installed || Compare(info.Version, Program.Version) <= 0;
        }

        /// <summary>返回 null 表示路径可用，否则返回给用户看的原因。</summary>
        public static string ValidateDir(string dir)
        {
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(dir.Trim())) return SI18n.S("请填写安装位置。");
            dir = dir.Trim();
            if (!Path.IsPathRooted(dir)) return SI18n.S("安装位置必须是完整路径（例如 C:\\Users\\…\\QiDian）。");
            foreach (char c in Path.GetInvalidPathChars())
                if (dir.IndexOf(c) >= 0) return SI18n.S("路径里含有非法字符。");
            string full;
            try { full = Path.GetFullPath(dir); }
            catch { return SI18n.S("路径格式不正确。"); }
            string root = Path.GetPathRoot(full);
            if (string.Equals(full.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                return SI18n.S("不能把安装位置设为磁盘根目录。");
            // 卸载器会清空安装目录里的文件，绝不能指向系统或程序文件的根目录
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            foreach (string bad in new string[] { win, pf, Path.Combine(win, "System32") })
            {
                if (string.IsNullOrEmpty(bad)) continue;
                if (string.Equals(full.TrimEnd('\\'), bad.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return SI18n.S("该目录是系统目录，不能作为安装位置。");
            }
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".writetest");
                using (FileStream fs = new FileStream(probe, FileMode.Create, FileAccess.Write, FileShare.None)) fs.WriteByte(0);
                File.Delete(probe);
            }
            catch { return SI18n.S("没有写入该目录的权限，请换一个位置（例如当前用户的应用数据目录）。"); }
            try
            {
                var di = new DriveInfo(root);
                if (di.IsReady && di.AvailableFreeSpace < PayloadLength() + 8L * 1024 * 1024)
                    return SI18n.S("磁盘可用空间不足，请清理后再安装。");
            }
            catch { }
            return null;
        }

        static long PayloadLength()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Program.PayloadName))
                    return s == null ? 4L * 1024 * 1024 : s.Length;
            }
            catch { return 4L * 1024 * 1024; }
        }

        /// <summary>已安装时静默/向导都自动沿用原目录，除非显式要求改目录。</summary>
        public static string ResolveDir(string preferred, bool forceDir)
        {
            var info = Probe();
            if (info.Installed && !forceDir) return info.Dir;
            return string.IsNullOrEmpty(preferred) ? Program.DefaultDir : preferred.Trim();
        }

        public static void Install(string dir, bool desktop, bool startMenu, bool autostart, Action<int, string> report,
            string appLang = null, string appTheme = null)
        {
            Step(report, 3, SI18n.S("检查安装位置…"));
            string bad = ValidateDir(dir);
            if (bad != null) throw new Exception(bad);
            dir = dir.Trim();

            Step(report, 8, SI18n.S("读取已有安装…"));
            var info = Probe();
            if (info.Installed && Compare(info.Version, Program.Version) > 0)
                throw new Exception(SI18n.S("已安装更新版本 ") + info.Version + SI18n.S("，不能降级安装。"));

            Step(report, 14, SI18n.S("准备程序文件…"));
            string exe = Path.Combine(dir, Program.ExeName);
            Kill(exe);                       // 覆盖安装时先释放被占用的旧主程序
            byte[] payload;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Program.PayloadName))
            {
                if (s == null) throw new InvalidOperationException(SI18n.S("安装包缺少主程序载荷"));
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[81920];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                    payload = ms.ToArray();
                }
            }

            Step(report, 38, SI18n.S("释放主程序…"));
            // 先写临时文件再原子替换：装到一半失败也不会留下半个 exe，旧版本还能用
            string tmp = Path.Combine(dir, Program.ExeName + ".new");
            string bak = Path.Combine(dir, Program.ExeName + ".bak");
            try
            {
                File.WriteAllBytes(tmp, payload);
                if (File.Exists(exe))
                {
                    try { if (File.Exists(bak)) File.Delete(bak); } catch { }
                    File.Replace(tmp, exe, bak);
                }
                else File.Move(tmp, exe);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
            finally
            {
                try { if (File.Exists(bak)) File.Delete(bak); } catch { }
            }

            Step(report, 58, SI18n.S("生成卸载程序…"));
            string me = Assembly.GetExecutingAssembly().Location;
            string un = Path.Combine(dir, "卸载.exe");
            try { File.Copy(me, un, true); } catch { }

            Step(report, 70, SI18n.S("创建快捷方式…"));
            string lnkDesktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Program.AppName + ".lnk");
            string sm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Program.AppName);
            // 尊重选项：取消勾选时把上一版留下的快捷方式一起清掉
            try { if (File.Exists(lnkDesktop)) File.Delete(lnkDesktop); } catch { }
            if (desktop) Shortcut(lnkDesktop, exe, dir);
            try { if (Directory.Exists(sm)) Directory.Delete(sm, true); } catch { }
            if (startMenu)
            {
                Directory.CreateDirectory(sm);
                Shortcut(Path.Combine(sm, Program.AppName + ".lnk"), exe, dir);
                Shortcut(Path.Combine(sm, "卸载 " + Program.AppName + ".lnk"), un, dir, "--uninstall");
            }

            Step(report, 82, SI18n.S("写入卸载信息…"));
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Program.UninstallKey))
            {
                k.SetValue("DisplayName", Program.AppName, RegistryValueKind.String);
                k.SetValue("DisplayVersion", Program.Version, RegistryValueKind.String);
                k.SetValue("Publisher", Program.Publisher, RegistryValueKind.String);
                k.SetValue("DisplayIcon", exe + ",0", RegistryValueKind.String);
                k.SetValue("InstallLocation", dir, RegistryValueKind.String);
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024), RegistryValueKind.DWord);
                k.SetValue("UninstallString", "\"" + un + "\" --uninstall", RegistryValueKind.String);
                k.SetValue("QuietUninstallString", "\"" + un + "\" --silent --uninstall", RegistryValueKind.String);
            }

            // 必须早于 CreateBrokerTask：那里会拉起主程序，主程序一旦先写 settings.json，
            // 安装器选的语言 / 主题偏好就落不了地（File.Exists 会直接跳过）。
            Step(report, 86, SI18n.S("写入默认偏好…"));
            WriteInitialSettings(dir, appLang, appTheme);

            Step(report, 90, autostart ? SI18n.S("设置开机自动托管…") : SI18n.S("清理开机启动项…"));
            using (RegistryKey run = Registry.CurrentUser.OpenSubKey(Program.RunKey, true))
            {
                if (run != null)
                {
                    if (autostart) run.SetValue(Program.RunValue, "\"" + exe + "\" --daemon", RegistryValueKind.String);
                    else if (run.GetValue(Program.RunValue) != null) run.DeleteValue(Program.RunValue, false);
                }
            }

            // 安装器此刻是提权的：顺手把提权代理登记成登录计划任务，
            // 之后软件里的系统级操作都能直接走代理，不必每次弹 UAC
            Step(report, 96, SI18n.S("登记提权代理…"));
            CreateBrokerTask(exe);

            Step(report, 100, SI18n.S("安装完成"));
        }

        /// <summary>
        /// 全新安装时留一份「首次启动偏好」标记，由主程序在 Settings.Load 时最终应用。
        /// 不能直接写 settings.json：主程序启动时的旧数据迁移会灌入历史配置把它盖掉。
        /// 升级 / 修复（已有 settings.json）一律不动。
        /// </summary>
        static void WriteInitialSettings(string dir, string lang, string theme)
        {
            try
            {
                string data = Path.Combine(dir, "QiDianData");
                if (File.Exists(Path.Combine(data, "settings.json"))) return;
                Directory.CreateDirectory(data);
                string marker = Path.Combine(data, "install-prefs.txt");
                string body = "lang=" + (string.IsNullOrEmpty(lang) ? "auto" : lang)
                    + "\r\ntheme=" + (string.IsNullOrEmpty(theme) ? "system" : theme) + "\r\n";
                File.WriteAllText(marker, body, new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        static bool SystemDark()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    if (v != null) return Convert.ToInt32(v) == 0;
                }
            }
            catch { }
            return true;
        }

        static void CreateBrokerTask(string exe)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, "--admin-task=on");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (var p = Process.Start(psi)) { p.WaitForExit(8000); }
            }
            catch { }
        }

        static void DeleteBrokerTask()
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", "/delete /tn \"" + BrokerTask + "\" /f");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (var p = Process.Start(psi)) { p.WaitForExit(6000); }
            }
            catch { }
        }

        public static void Remove(string dir, bool purgeData)
        {
            string root = Program.DefaultDir;
            var info = Probe();
            if (info.Installed && !string.IsNullOrEmpty(info.Dir)) root = info.Dir;
            if (!string.IsNullOrEmpty(dir)) root = dir;

            try
            {
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(Program.RunKey, true))
                    if (run != null && run.GetValue(Program.RunValue) != null) run.DeleteValue(Program.RunValue, false);
            }
            catch { }

            // 先撤掉登录任务，否则卸载后它会指向一个不存在的 exe
            DeleteBrokerTask();

            Kill(Path.Combine(root, Program.ExeName));

            string lnkDesktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Program.AppName + ".lnk");
            string sm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Program.AppName);
            try { if (File.Exists(lnkDesktop)) File.Delete(lnkDesktop); } catch { }
            try { if (Directory.Exists(sm)) Directory.Delete(sm, true); } catch { }

            try { Registry.CurrentUser.DeleteSubKeyTree(Program.UninstallKey, false); } catch { }

            string self = Assembly.GetExecutingAssembly().Location;
            try
            {
                foreach (string f in Directory.GetFiles(root))
                {
                    if (string.Equals(Path.GetFullPath(f), Path.GetFullPath(self), StringComparison.OrdinalIgnoreCase)) continue;
                    try { File.Delete(f); } catch { }
                }
                // 009：原先固定 2~3s 延时后单次 del，卸载器进程仍活着（RunUninstall 先弹「已卸载。」再 Close），
                // 文件占用导致 del 失败、bat 又自删，卸载.exe 与安装目录残留。改成：
                //   ① tasklist 按 PID 轮询等卸载器进程真正退出（60 轮上限）；
                //   ② del 失败重试 30 轮，成功后才往下走；
                //   ③ rmdir 按清理后实际内容决定：目录非空（默认保留的 QiDianData）就原样留着；
                //   ④ 最后才自删 bat。注册表 / 快捷方式 / 登录任务 / purgeData 逻辑逐字不动。
                string tmp = Path.Combine(Path.GetTempPath(), "qidian_uninstall_self.bat");
                string pid = Process.GetCurrentProcess().Id.ToString();
                string bat = "@echo off\r\n"
                    + "setlocal\r\n"
                    + "set \"QDSELF=" + self + "\"\r\n"
                    + "set \"QDROOT=" + root + "\"\r\n"
                    + "set \"QDPID=" + pid + "\"\r\n"
                    + "set /a QDN=0\r\n"
                    + ":qdwait\r\n"
                    + "tasklist /FI \"PID eq %QDPID%\" /NH 2>nul | find /I \"%QDPID% \" >nul\r\n"
                    + "if errorlevel 1 goto qddel\r\n"
                    + "set /a QDN+=1\r\n"
                    + "if %QDN% GEQ 60 goto qddel\r\n"
                    + "ping -n 2 127.0.0.1 >nul\r\n"
                    + "goto qdwait\r\n"
                    + ":qddel\r\n"
                    + "set /a QDD=0\r\n"
                    + ":qdretry\r\n"
                    + "del /f /q \"%QDSELF%\" >nul 2>&1\r\n"
                    + "if not exist \"%QDSELF%\" goto qdclean\r\n"
                    + "set /a QDD+=1\r\n"
                    + "if %QDD% GEQ 30 goto qdclean\r\n"
                    + "ping -n 2 127.0.0.1 >nul\r\n"
                    + "goto qdretry\r\n"
                    + ":qdclean\r\n"
                    + "for /f %%A in ('dir /b /a \"%QDROOT%\" 2^>nul') do goto qdend\r\n"
                    + "rmdir \"%QDROOT%\" 2>nul\r\n"
                    + ":qdend\r\n"
                    + "del /f /q \"%~f0\"\r\n";
                // cmd.exe 按系统 OEM/ANSI 代码页读 bat；中文安装路径必须用它写，不能用 UTF-8。
                File.WriteAllText(tmp, bat, System.Text.Encoding.Default);
                Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + tmp + "\"") { WindowStyle = ProcessWindowStyle.Hidden, CreateNoWindow = true, UseShellExecute = false });
            }
            catch { }

            if (purgeData)
            {
                // v1.17.0 起数据统一放在安装目录的 QiDianData；旧版曾放 %APPDATA%\QiDian
                string[] olds = new string[] {
                    Path.Combine(root, "QiDianData"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QiDian") };
                foreach (string d in olds)
                    try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch { }
            }
        }

        static void Kill(string exe)
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
                {
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                }
            }
            catch { }
        }

        public static void Shortcut(string lnk, string target, string workdir, string args = "")
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
            t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workdir });
            t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
            if (!string.IsNullOrEmpty(args)) t.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args });
            t.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { Program.AppName });
            t.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        static void Step(Action<int, string> report, int pct, string text)
        {
            if (report != null) report(pct, text);
        }
    }

    // ───────────────────────── 主题控件 ─────────────────────────
    static class T
    {
        public static readonly Color Bg = ColorTranslator.FromHtml("#0E1015");
        public static readonly Color Panel = ColorTranslator.FromHtml("#161A22");
        public static readonly Color Card = ColorTranslator.FromHtml("#1A1E27");
        public static readonly Color Line = ColorTranslator.FromHtml("#262C3A");
        public static readonly Color Text = ColorTranslator.FromHtml("#EDF1F8");
        public static readonly Color Sub = ColorTranslator.FromHtml("#98A4B8");
        public static readonly Color Muted = ColorTranslator.FromHtml("#5F6B80");
        public static readonly Color Hint = ColorTranslator.FromHtml("#7A8698");
        public static readonly Color Accent = ColorTranslator.FromHtml("#7C6BFF");
        public static readonly Color Accent2 = ColorTranslator.FromHtml("#4F9CFF");

        public const string FontFamily = "Microsoft YaHei UI";

        public static Font F(float size, bool bold = false)
        {
            try { return new Font(FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point); }
            catch { return new Font("Microsoft YaHei", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point); }
        }

        /// <summary>
        /// 自绘文字统一走这里：TextRenderer(GDI) 按控件几何中心垂直居中。
        /// GDI+ 的 Graphics.DrawString + LineAlignment.Center 按字体 em box 排版，
        /// 视觉中心会比几何中心偏上 1~4px，且各语字号不同时偏差不一致（v1.24.0 实测下拉 -4px）。
        /// </summary>
        public static void DrawText(Graphics g, string s, Font f, Color c, Rectangle r,
            bool hcenter = true, bool ellipsis = false)
        {
            if (string.IsNullOrEmpty(s)) return;
            // NoPrefix：TextRenderer 默认把 & 当助记符前缀（"Location & options" 会被吞成 "Location_options"），
            // 安装器全是自绘控件、没有 Alt 助记符需求，统一按字面绘制 &。
            TextFormatFlags fl = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding
                | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.NoPrefix;
            fl |= hcenter ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;
            if (ellipsis) fl |= TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, s, f, r, c, fl);
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>完全自绘的深色下拉：圆角边框 + 自绘三角箭头 + 深色弹出列表。
    /// 原生 ComboBox 的控件本体由系统绘制，方角边框与右侧白色箭头方块改不掉，
    /// 因此整个控件自己画；对外保持 ComboBox 常用子集（Items / SelectedIndex /
    /// SelectedIndexChanged / Bounds / Visible）兼容，DumpLayout 仍可读取。</summary>
    class ComboField : Control
    {
        readonly List<string> _items = new List<string>();
        int _sel = -1;
        bool _hover, _open;
        ToolStripDropDown _drop;
        ToolStripControlHost _host;
        ListBox _list;

        public ComboField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 26;
            BackColor = T.Card;
            ForeColor = T.Text;
            Font = T.F(9f);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public List<string> Items { get { return _items; } }
        public int SelectedIndex
        {
            get { return _sel; }
            set
            {
                int n = (value >= 0 && value < _items.Count) ? value : -1;
                if (_sel == n) return;
                _sel = n;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }
        public event EventHandler SelectedIndexChanged;

        string Current { get { return _sel >= 0 && _sel < _items.Count ? _items[_sel] : ""; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = T.Round(r, 6))
            {
                using (var bg = new SolidBrush(_hover || _open ? T.Line : T.Card))
                    g.FillPath(bg, path);
                using (var pen = new Pen(_open || _hover ? T.Accent : T.Line, 1))
                    g.DrawPath(pen, path);
            }
            T.DrawText(g, Current, Font, T.Text, new Rectangle(10, 0, Width - 32, Height), false, true);
            int cx = Width - 17, cy = Height / 2;
            using (var b = new SolidBrush(_open ? T.Accent : T.Sub))
                g.FillPolygon(b, new[] {
                    new Point(cx - 4, cy - 3), new Point(cx + 4, cy - 3), new Point(cx, cy + 2) });
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Toggle(); base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!_open && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down))
            { Toggle(); e.Handled = true; return; }
            base.OnKeyDown(e);
        }

        void Toggle()
        {
            if (_open) { Close(); return; }
            if (_items.Count == 0 || IsDisposed) return;
            EnsureDrop();
            _list.Items.Clear();
            foreach (string item in _items) _list.Items.Add(item);
            int rows = Math.Min(_items.Count, 8);
            int h = rows * 24;
            _host.Size = new Size(Width, h);
            _drop.Size = new Size(Width, h);
            if (_sel >= 0 && _sel < _list.Items.Count) _list.SelectedIndex = _sel;
            _drop.Show(this, new Point(0, Height + 2));
            _open = true;
            _list.Focus();
            Invalidate();
        }

        void EnsureDrop()
        {
            if (_drop != null) return;
            _list = new ListBox
            {
                BorderStyle = BorderStyle.None, BackColor = T.Panel, ForeColor = T.Text,
                Font = Font, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 24,
                IntegralHeight = false, Dock = DockStyle.Fill
            };
            _list.DrawItem += ListDraw;
            _list.Click += delegate { Commit(); };
            _list.KeyDown += delegate(object s, KeyEventArgs k)
            {
                if (k.KeyCode == Keys.Enter) Commit();
                else if (k.KeyCode == Keys.Escape) Close();
            };
            _host = new ToolStripControlHost(_list)
            { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty };
            _drop = new ToolStripDropDown
            { AutoSize = false, BackColor = T.Panel, Padding = Padding.Empty };
            _drop.Items.Add(_host);
            _drop.Closed += delegate { if (!IsDisposed) { _open = false; Invalidate(); } };
        }

        void ListDraw(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(sel ? T.Card : T.Panel))
                e.Graphics.FillRectangle(bg, e.Bounds);
            T.DrawText(e.Graphics, _items[e.Index], Font, T.Text,
                new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height), false, true);
        }

        void Commit()
        {
            int idx = _list == null ? -1 : _list.SelectedIndex;
            ReleaseDrop();
            Invalidate();
            // 事件可能触发安装器切语言并销毁旧窗体，所以放在释放下拉之后。
            if (idx >= 0) SelectedIndex = idx;
        }

        void Close()
        {
            ReleaseDrop();
            Invalidate();
        }

        void ReleaseDrop()
        {
            _open = false;
            if (_drop != null)
            {
                var d = _drop;
                _drop = null; _host = null; _list = null;
                try { d.Close(); } catch { }
                try { d.Dispose(); } catch { }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ReleaseDrop();
            base.Dispose(disposing);
        }
    }

    class TitleBar : Control
    {
        readonly Form _form;
        readonly string _kind;
        bool _hoverClose;

        public TitleBar(Form f, bool uninstallMode = false)
        {
            _form = f;
            _kind = uninstallMode ? SI18n.S("卸载程序") : SI18n.S("安装程序");
            Height = 46;
            Dock = DockStyle.Top;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            MouseDown += delegate (object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { Native.ReleaseCapture(); Native.SendMessage(f.Handle, 0xA1, 0x2, 0); }
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(T.Bg);

            // 标题栏图标直接用 exe 自带的应用图标，和主程序、快捷方式保持同一枚 logo
            Rectangle logo = new Rectangle(16, 13, 20, 20);
            bool drewIcon = false;
            try
            {
                using (Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                {
                    if (appIcon != null)
                    {
                        using (Icon small = new Icon(appIcon, new Size(logo.Width, logo.Height)))
                            g.DrawIcon(small, logo);
                        drewIcon = true;
                    }
                }
            }
            catch { drewIcon = false; }
            if (!drewIcon)
            {
                using (GraphicsPath p = T.Round(logo, 6))
                using (LinearGradientBrush br = new LinearGradientBrush(logo, T.Accent, T.Accent2, 90f))
                { g.FillPath(br, p); }
                using (Font f = T.F(7.5f, true))
                    T.DrawText(g, "启", f, Color.White, logo);
            }

            using (Font fName = T.F(10f, true))
            using (Font fKind = T.F(8.5f))
            using (SolidBrush bName = new SolidBrush(T.Text))
            using (SolidBrush bKind = new SolidBrush(T.Muted))
            {
                float x = 46;
                float wName = g.MeasureString(Program.AppName, fName).Width;
                T.DrawText(g, Program.AppName, fName, T.Text,
                    new Rectangle((int)x, 0, (int)wName + 4, Height), false);
                x += wName;
                T.DrawText(g, _kind + "  v" + Program.Version, fKind, T.Muted,
                    new Rectangle((int)x + 10, 0, Width - (int)x - 60, Height), false, true);
            }

            using (Pen pen = new Pen(T.Line))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

            // 关闭按钮：命中区 / 圆角背景 / ✕ 图标共用同一个 46px 矩形算中心，
            // 否则背景中心会比图标中心左偏 4px（v1.25.6 实测背景 Width-27、图标 Width-23）。
            const int hitW = 46;
            Rectangle icon = new Rectangle(Width - hitW, 0, hitW, Height);
            if (_hoverClose)
            {
                Rectangle hit = new Rectangle(icon.X + (icon.Width - 30) / 2, (icon.Height - 30) / 2, 30, 30);
                using (GraphicsPath p = T.Round(hit, 8))
                using (SolidBrush b = new SolidBrush(T.Card)) g.FillPath(b, p);
            }
            using (Font f = T.F(10f))
                T.DrawText(g, "✕", f, _hoverClose ? T.Text : T.Sub, icon);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.X > Width - 46) _form.Close();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool over = e.X > Width - 46;
            Cursor = over ? Cursors.Hand : Cursors.Default;
            if (over != _hoverClose) { _hoverClose = over; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverClose) { _hoverClose = false; Invalidate(); }
        }
    }

    class FlatBtn : Control
    {
        public bool Primary = true;
        bool _hover, _down;
        public FlatBtn(string text, bool primary)
        {
            Text = text; Primary = primary;
            Height = 34; Width = 112;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        /// <summary>自绘控件：Control.Text 变更默认不触发重绘，文字会停在旧值直到鼠标移入。
        /// 显式失效后，切换向导页时按钮 / 卡片文字立刻更新。</summary>
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = T.Round(r, 8))
            {
                if (!Enabled)
                {
                    using (SolidBrush br = new SolidBrush(T.Panel)) g.FillPath(br, p);
                    using (Pen pen = new Pen(T.Line)) g.DrawPath(pen, p);
                }
                else if (Primary)
                {
                    Color a = _down ? ColorTranslator.FromHtml("#6A58F0") : (_hover ? ColorTranslator.FromHtml("#8C7CFF") : T.Accent);
                    Color b = _down ? ColorTranslator.FromHtml("#3F87E8") : T.Accent2;
                    using (LinearGradientBrush br = new LinearGradientBrush(r, a, b, 0f)) g.FillPath(br, p);
                }
                else
                {
                    using (SolidBrush br = new SolidBrush(_hover ? T.Card : T.Panel)) g.FillPath(br, p);
                    using (Pen pen = new Pen(T.Line)) g.DrawPath(pen, p);
                }
            }
            using (Font f = T.F(9f, Primary))
                T.DrawText(g, Text, f, !Enabled ? T.Muted : (Primary ? Color.White : T.Text), r);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); }
    }

    class Toggle : Control
    {
        public bool Checked;
        public Toggle(string text, bool value)
        {
            Text = text; Checked = value;
            Height = 24; Width = 320;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        /// <summary>自绘控件：Control.Text 变更默认不触发重绘，文字会停在旧值直到鼠标移入。
        /// 显式失效后，切换向导页时按钮 / 卡片文字立刻更新。</summary>
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle box = new Rectangle(0, 3, 18, 18);
            using (GraphicsPath p = T.Round(box, 5))
            {
                if (Checked)
                {
                    if (Enabled)
                    {
                        using (LinearGradientBrush br = new LinearGradientBrush(box, T.Accent, T.Accent2, 45f)) g.FillPath(br, p);
                    }
                    else
                    {
                        using (SolidBrush br = new SolidBrush(T.Line)) g.FillPath(br, p);
                    }
                }
                else
                {
                    using (SolidBrush br = new SolidBrush(T.Card)) g.FillPath(br, p);
                    using (Pen pen = new Pen(T.Line)) g.DrawPath(pen, p);
                }
            }
            if (Checked)
            {
                using (Pen pen = new Pen(Enabled ? Color.White : T.Muted, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, new Point[] {
                        new Point(box.X + 4, box.Y + 9),
                        new Point(box.X + 8, box.Y + 13),
                        new Point(box.X + 14, box.Y + 5) });
            }
            using (Font f = T.F(9f))
                T.DrawText(g, Text, f, !Enabled ? T.Muted : (Checked ? T.Text : T.Sub),
                    new Rectangle(26, 0, Width - 26, Height), false, true);
        }

        protected override void OnMouseClick(MouseEventArgs e) { Checked = !Checked; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { Cursor = Cursors.Hand; }
    }

    class Bar : Control
    {
        int _value;
        public int Value { get { return _value; } set { _value = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
        public Bar() { Height = 6; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = T.Round(r, Height / 2))
            using (SolidBrush br = new SolidBrush(T.Line)) g.FillPath(br, p);
            if (_value > 0)
            {
                int w = Math.Max(Height, (int)(Width * (_value / 100.0)));
                Rectangle f = new Rectangle(0, 0, w, Height - 1);
                using (GraphicsPath p = T.Round(f, Height / 2))
                using (LinearGradientBrush br = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(2, Width), Height), T.Accent, T.Accent2, 0f))
                    g.FillPath(br, p);
            }
        }
    }

    static class Native
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern bool ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
    }

    class PathField : Control
    {
        public readonly TextBox Box;
        bool _focus;

        public PathField(string text)
        {
            Height = 34;
            BackColor = T.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Box = new TextBox
            {
                Text = text,
                BorderStyle = BorderStyle.None,
                BackColor = T.Card,
                ForeColor = T.Text,
                Font = T.F(9.5f)
            };
            Box.GotFocus += delegate { _focus = true; Invalidate(); };
            Box.LostFocus += delegate { _focus = false; Invalidate(); };
            Controls.Add(Box);
        }

        public string Value
        {
            get { return Box.Text; }
            set { Box.Text = value; }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Box == null) return;
            int h = Box.PreferredHeight;
            Box.SetBounds(13, Math.Max(1, (Height - h) / 2), Math.Max(10, Width - 26), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = T.Round(r, 8))
            {
                using (SolidBrush br = new SolidBrush(T.Card)) g.FillPath(br, p);
                using (Pen pen = new Pen(_focus ? T.Accent : T.Line, _focus ? 1.6f : 1f)) g.DrawPath(pen, p);
            }
        }
    }

    // ───────────────────────── 向导控件 ─────────────────────────
    /// <summary>大厂安装器常见的「操作选择」卡片：升级 / 修复 / 卸载，整块可点。</summary>
    class ModeCard : Control
    {
        public bool Selected;
        /// <summary>置灰禁用：不能点击、不能选中，整块用弱化色绘制。</summary>
        public bool Dimmed;
        public string Desc = "";
        public event EventHandler Picked;
        public ModeCard(string title, string desc)
        {
            Text = title; Desc = desc; Height = 44;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
        /// <summary>自绘控件：Control.Text 变更默认不触发重绘，文字会停在旧值直到鼠标移入。
        /// 显式失效后，切换向导页时按钮 / 卡片文字立刻更新。</summary>
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(T.Bg);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = T.Round(r, 8))
            {
                using (SolidBrush br = new SolidBrush(Selected && !Dimmed ? T.Card : T.Panel)) g.FillPath(br, p);
                using (Pen pen = new Pen(Selected && !Dimmed ? T.Accent : T.Line, Selected && !Dimmed ? 1.6f : 1f)) g.DrawPath(pen, p);
            }
            // 单选圆点
            Rectangle dot = new Rectangle(14, 15, 14, 14);
            using (SolidBrush br = new SolidBrush(Selected && !Dimmed ? T.Accent : T.Card)) g.FillEllipse(br, dot);
            using (Pen pen = new Pen(Selected && !Dimmed ? T.Accent : T.Line, 1.4f)) g.DrawEllipse(pen, dot);
            if (Selected)
                using (SolidBrush br = new SolidBrush(Color.White)) g.FillEllipse(br, new Rectangle(18, 19, 6, 6));
            using (Font f = T.F(9.5f, true))
                T.DrawText(g, Text, f, Dimmed ? T.Muted : (Selected ? T.Text : T.Sub),
                    new Rectangle(38, 3, Width - 50, 20), false, true);
            using (Font f2 = T.F(8.5f))
                T.DrawText(g, Desc, f2, Dimmed ? T.Muted : (Selected ? T.Sub : T.Hint),
                    new Rectangle(38, 22, Width - 50, 18), false, true);
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (!Dimmed && Picked != null) Picked(this, EventArgs.Empty);
        }
        protected override void OnMouseEnter(EventArgs e) { Cursor = Dimmed ? Cursors.Default : Cursors.Hand; }
    }

    /// <summary>三步进度指示：概览 → 位置与选项 → 完成。</summary>
    class StepBar : Control
    {
        public int Step;
        /// <summary>0..1：步骤推进动画进度，1 为稳定态。连接线与强调色按它生长。</summary>
        public float Anim = 1f;
        readonly string[] _labels = new string[] { SI18n.S("概览"), SI18n.S("位置与选项"), SI18n.S("完成") };
        public StepBar()
        {
            Height = 44;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(T.Bg);
            int cw = (Width - 60) / 3;
            float a = Anim < 0f ? 0f : (Anim > 1f ? 1f : Anim);

            // 连接线先画：只在圆点中心高度连两点之间，标签移到圆点下方，线不会穿到字里。
            for (int i = 0; i < 2; i++)
            {
                int x = 30 + cw * i;
                using (Pen p2 = new Pen(T.Line, 2f)) g.DrawLine(p2, x + 16, 14, x + cw, 14);
                if (i < Step)
                {
                    int end = x + 16 + (int)((cw - 16) * a);
                    if (end > x + 16)
                        using (Pen acc = new Pen(T.Accent, 2f)) g.DrawLine(acc, x + 16, 14, end, 14);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                int x = 30 + cw * i;
                bool on = i <= Step;
                Rectangle dot = new Rectangle(x, 6, 16, 16);
                using (SolidBrush br = new SolidBrush(on ? T.Accent : T.Line)) g.FillEllipse(br, dot);
                using (Font f = T.F(8.5f, true))
                using (SolidBrush tb = new SolidBrush(Color.White))
                T.DrawText(g, (i + 1).ToString(), f, i == Step ? Color.White : T.Sub, dot);
                using (Font f2 = T.F(9f, i == Step))
                using (SolidBrush lb = new SolidBrush(i == Step ? T.Text : T.Muted))
                T.DrawText(g, _labels[i], f2, i == Step ? T.Text : T.Muted,
                    new Rectangle(x + 8 - 80, 25, 160, 17));
            }
            // 底部分隔线最后画，压在内容之下、不穿任何文字
            using (Pen pen = new Pen(T.Line)) g.DrawLine(pen, 30, Height - 1, Width - 30, Height - 1);
        }
    }

    // ───────────────────────── 主窗口 ─────────────────────────
    class SetupForm : Form
    {
        const int PadX = 30;
        const int ContentW = 540;

        readonly bool _uninstallMode;
        readonly InstallInfo _info;
        readonly PathField _dir;
        readonly Toggle _desktop, _startMenu, _autostart, _purge;
        readonly ComboField _appLang, _theme, _uiLang;
        readonly FlatBtn _browse, _ok, _cancel, _back;
        readonly Label _stateTitle, _stateText, _stateDir, _pathInfo, _status, _done, _dirNote, _hint, _uninstInfo;
        readonly Bar _bar;
        readonly Panel _body, _footer;
        readonly StepBar _steps;
        readonly Panel[] _pages;
        readonly ModeCard[] _cards;
        string _installedExe;
        int _step;    // 0 概览 / 1 位置与选项 / 2 进度 / 3 完成 / 4 卸载确认
        int _mode;    // 0 安装或升级 / 1 修复 / 2 卸载
        readonly System.Windows.Forms.Timer _anim;
        float _animT;
        bool _animEnabled = true;

        /// <summary>切换安装器语言时重建窗体，用这份快照把用户已选的选项带过去。</summary>
        internal sealed class UiState
        {
            public int Step = -1, Mode, AppLang, Theme;
            public string Dir;
            public bool Desktop, StartMenu, Autostart, Purge;
        }
        static UiState _pending;

        internal SetupForm(bool uninstallMode, string presetDir, UiState st = null)
        {
            _uninstallMode = uninstallMode;
            _info = Setup.Probe();
            Text = Program.AppName + (uninstallMode ? SI18n.S(" 卸载") : SI18n.S(" 安装"));
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(600, 560);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            BackColor = T.Bg;
            ForeColor = T.Text;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }

            Controls.Add(new TitleBar(this, uninstallMode));

            _steps = new StepBar { Location = new Point(0, 46), Width = 600 };
            Controls.Add(_steps);

            // 切页过渡：连接线按进度生长 + 新页面从右侧轻微滑入。
            _anim = new System.Windows.Forms.Timer { Interval = 16 };
            _anim.Tick += delegate
            {
                _animT += 0.085f;
                if (_animT >= 1f) { FinishAnim(); return; }
                float k = Ease(_animT);
                _steps.Anim = k;
                if (_pages != null && _pages[_step] != null)
                    _pages[_step].Location = new Point((int)(16 * (1 - k)), 0);
                _steps.Invalidate();
            };

            _footer = new Panel { Dock = DockStyle.Bottom, Height = 68, BackColor = T.Bg };
            _footer.Paint += delegate (object s, PaintEventArgs ev)
            {
                using (Pen pen = new Pen(T.Line)) ev.Graphics.DrawLine(pen, 0, 0, _footer.Width, 0);
            };
            Controls.Add(_footer);

            _body = new Panel { Location = new Point(0, 90), Size = new Size(600, 402), BackColor = T.Bg };
            Controls.Add(_body);
            _body.BringToFront();

            _pages = new Panel[5];
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i] = new Panel { Location = new Point(0, 0), Size = _body.Size, BackColor = T.Bg, Visible = false };
                _body.Controls.Add(_pages[i]);
            }

            // ── 页 0：概览 / 状态 / 操作选择 ──
            Panel w = _pages[0];
            w.Controls.Add(new Label
            {
                Text = _info.Installed ? Program.AppName + SI18n.S(" 已安装") : SI18n.S("安装 ") + Program.AppName,
                Font = T.F(16f, true), ForeColor = T.Text, AutoSize = true, Location = new Point(PadX, 10), BackColor = T.Bg
            });
            w.Controls.Add(new Label
            {
                Text = SI18n.S("四种起点统一管理：注册表 · 启动文件夹 · 任务计划 · 起点托管"),
                Font = T.F(9f), ForeColor = T.Sub, AutoSize = true, Location = new Point(PadX, 44), BackColor = T.Bg
            });

            var stateCard = new Panel { Location = new Point(PadX, 76), Size = new Size(ContentW, 76), BackColor = T.Card };
            stateCard.Paint += delegate (object s, PaintEventArgs ev)
            {
                ev.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath p = T.Round(new Rectangle(0, 0, stateCard.Width - 1, stateCard.Height - 1), 8))
                using (Pen pen = new Pen(T.Line)) ev.Graphics.DrawPath(pen, p);
            };
            _stateTitle = new Label
            {
                Text = SI18n.S("当前安装状态"), Font = T.F(8.5f), ForeColor = T.Muted, AutoSize = true,
                Location = new Point(14, 9), BackColor = T.Card
            };
            stateCard.Controls.Add(_stateTitle);
            _stateText = new Label
            {
                Text = "", Font = T.F(10.5f, true), ForeColor = T.Text, AutoSize = false, AutoEllipsis = true,
                Location = new Point(14, 30), Size = new Size(ContentW - 28, 20), BackColor = T.Card
            };
            _stateDir = new Label
            {
                Text = "", Font = T.F(8.5f), ForeColor = T.Sub, AutoSize = false, AutoEllipsis = true,
                Location = new Point(14, 52), Size = new Size(ContentW - 28, 18), BackColor = T.Card
            };
            stateCard.Controls.Add(_stateText);
            stateCard.Controls.Add(_stateDir);
            w.Controls.Add(stateCard);

            w.Controls.Add(new Label
            {
                Text = SI18n.S("选择操作"), Font = T.F(9f), ForeColor = T.Sub, AutoSize = true,
                Location = new Point(PadX, 164), BackColor = T.Bg
            });
            _cards = new ModeCard[3];
            string[] titles = new string[] { SI18n.S("升级到 v") + Program.Version, SI18n.S("修复当前安装"), SI18n.S("卸载已安装版本") };
            string[] descs = new string[] { SI18n.S("保留配置与数据，替换为新版本"), SI18n.S("用本次安装包重新写入当前版本"), SI18n.S("移除程序、快捷方式与开机启动项") };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                _cards[i] = new ModeCard(titles[i], descs[i]) { Location = new Point(PadX, 190 + i * 50), Width = ContentW };
                _cards[i].Picked += delegate { _mode = idx; RefreshCards(); };
                w.Controls.Add(_cards[i]);
            }
            _hint = new Label
            {
                Text = "", Font = T.F(8.5f), ForeColor = T.Hint, AutoSize = false, AutoEllipsis = true,
                Location = new Point(PadX, 344), Size = new Size(ContentW, 18), BackColor = T.Bg
            };
            w.Controls.Add(_hint);

            // ── 页 1：位置与选项 ──
            Panel o = _pages[1];
            o.Controls.Add(new Label
            {
                Text = SI18n.S("安装位置"), Font = T.F(9f), ForeColor = T.Sub, AutoSize = true,
                Location = new Point(PadX, 8), BackColor = T.Bg
            });
            _dirNote = new Label
            {
                Text = "", Font = T.F(8.5f), ForeColor = T.Hint, AutoSize = false, AutoEllipsis = true,
                Location = new Point(PadX, 30), Size = new Size(ContentW, 18), BackColor = T.Bg
            };
            o.Controls.Add(_dirNote);
            _dir = new PathField(Setup.ResolveDir(presetDir, false))
            {
                Location = new Point(PadX, 54), Size = new Size(ContentW - 102, 34)
            };
            o.Controls.Add(_dir);
            _browse = new FlatBtn(SI18n.S("浏览…"), false) { Location = new Point(PadX + ContentW - 92, 54), Width = 92, Height = 34 };
            _browse.Click += delegate { Browse(); };
            o.Controls.Add(_browse);
            _pathInfo = new Label
            {
                Text = "", Font = T.F(8.5f), ForeColor = T.Hint, AutoSize = false, AutoEllipsis = true,
                Location = new Point(PadX, 94), Size = new Size(ContentW, 20), BackColor = T.Bg
            };
            o.Controls.Add(_pathInfo);
            o.Controls.Add(new Label
            {
                Text = SI18n.S("自定义选项"), Font = T.F(9f, true), ForeColor = T.Sub, AutoSize = true,
                Location = new Point(PadX, 120), BackColor = T.Bg
            });
            _desktop = new Toggle(SI18n.S("创建桌面快捷方式"), true) { Location = new Point(PadX, 146), Width = ContentW };
            _startMenu = new Toggle(SI18n.S("创建开始菜单快捷方式（含卸载入口）"), true) { Location = new Point(PadX, 174), Width = ContentW };
            _autostart = new Toggle(SI18n.S("开机自动启动托管守护（推荐）"), true) { Location = new Point(PadX, 202), Width = ContentW };
            o.Controls.Add(_desktop); o.Controls.Add(_startMenu); o.Controls.Add(_autostart);

            o.Controls.Add(new Label
            {
                Text = SI18n.S("软件默认语言"), Font = T.F(9f), ForeColor = T.Text, AutoSize = true,
                Location = new Point(PadX, 236), BackColor = T.Bg
            });
            _appLang = new ComboField
            {
                BackColor = T.Card, ForeColor = T.Text, Font = T.F(9f),
                Location = new Point(PadX + 220, 231), Size = new Size(200, 26)
            };
            _appLang.Items.Add(SI18n.S("跟随系统"));
            foreach (string n in SI18n.Names) _appLang.Items.Add(n);
            _appLang.SelectedIndex = 0;
            if (!string.IsNullOrEmpty(Program.AppLang))
            {
                int li = Array.IndexOf(SI18n.Codes, Program.AppLang);
                if (li >= 0) _appLang.SelectedIndex = li + 1;
            }
            o.Controls.Add(_appLang);

            o.Controls.Add(new Label
            {
                Text = SI18n.S("主题偏好"), Font = T.F(9f), ForeColor = T.Text, AutoSize = true,
                Location = new Point(PadX, 268), BackColor = T.Bg
            });
            _theme = new ComboField
            {
                BackColor = T.Card, ForeColor = T.Text, Font = T.F(9f),
                Location = new Point(PadX + 220, 263), Size = new Size(200, 26)
            };
            _theme.Items.Add(SI18n.S("跟随系统主题"));
            _theme.Items.Add(SI18n.S("深色"));
            _theme.Items.Add(SI18n.S("浅色"));
            _theme.SelectedIndex = Program.AppTheme == "dark" ? 1 : (Program.AppTheme == "light" ? 2 : 0);
            o.Controls.Add(_theme);

            o.Controls.Add(new Label
            {
                Text = SI18n.S("安装器语言"), Font = T.F(9f), ForeColor = T.Text, AutoSize = true,
                Location = new Point(PadX, 300), BackColor = T.Bg
            });
            _uiLang = new ComboField
            {
                BackColor = T.Card, ForeColor = T.Text, Font = T.F(9f),
                Location = new Point(PadX + 220, 295), Size = new Size(200, 26)
            };
            foreach (string n in SI18n.Names) _uiLang.Items.Add(n);
            _uiLang.SelectedIndex = SI18n.Index;
            _uiLang.SelectedIndexChanged += delegate
            {
                if (_uiLang.SelectedIndex >= 0) OnLangChanged(SI18n.Codes[_uiLang.SelectedIndex]);
            };
            o.Controls.Add(_uiLang);

            // 安装完成后是否启动由完成页的「立即运行 / 完成」决定；此处只保留影响安装结果的持久选项。
            o.Controls.Add(new Label
            {
                Text = SI18n.S("升级与修复会保留 QiDianData 里的配置、快照与隔离区；程序基于 .NET Framework 4.x，Windows 7 SP1 及以上自带。"),
                Font = T.F(8.5f), ForeColor = T.Hint, AutoSize = false,
                Location = new Point(PadX, 332), Size = new Size(ContentW, 40), BackColor = T.Bg
            });

            // ── 页 2：进度 ──
            Panel p2 = _pages[2];
            _status = new Label
            {
                Text = "", Font = T.F(9f), ForeColor = T.Sub, AutoSize = false, AutoEllipsis = true,
                Location = new Point(PadX, 130), Size = new Size(ContentW, 24), BackColor = T.Bg
            };
            _bar = new Bar { Location = new Point(PadX, 164), Width = ContentW };
            p2.Controls.Add(new Label
            {
                Text = SI18n.S("正在安装"), Font = T.F(15f, true), ForeColor = T.Text, AutoSize = true,
                Location = new Point(PadX, 96), BackColor = T.Bg
            });
            p2.Controls.Add(_status);
            p2.Controls.Add(_bar);

            // ── 页 3：完成 ──
            Panel d = _pages[3];
            _done = new Label
            {
                Text = "", Font = T.F(14f, true), ForeColor = ColorTranslator.FromHtml("#46C08A"),
                AutoSize = false, AutoEllipsis = true, Location = new Point(PadX, 112), Size = new Size(ContentW, 26), BackColor = T.Bg
            };
            d.Controls.Add(_done);
            d.Controls.Add(new Label
            {
                Text = SI18n.S("程序文件、快捷方式与卸载入口已就位。点击「立即运行」马上开始，或「完成」关闭安装器。"),
                Font = T.F(9f), ForeColor = T.Sub, AutoSize = false,
                Location = new Point(PadX, 152), Size = new Size(ContentW, 40), BackColor = T.Bg
            });

            // ── 页 4：卸载确认 ──
            Panel u = _pages[4];
            u.Controls.Add(new Label
            {
                Text = SI18n.S("卸载 ") + Program.AppName, Font = T.F(16f, true), ForeColor = T.Text,
                AutoSize = true, Location = new Point(PadX, 10), BackColor = T.Bg
            });
            _uninstInfo = new Label
            {
                Text = "", Font = T.F(9.5f), ForeColor = T.Sub, AutoSize = false,
                Location = new Point(PadX, 48), Size = new Size(ContentW, 60), BackColor = T.Bg
            };
            u.Controls.Add(_uninstInfo);
            _purge = new Toggle(SI18n.S("同时删除配置、备份与隔离区数据"), false) { Location = new Point(PadX, 124), Width = ContentW };
            u.Controls.Add(_purge);
            u.Controls.Add(new Label
            {
                Text = SI18n.S("程序文件、快捷方式与开机启动项会被移除。勾选上一项会连同 QiDianData 一并删除，之后无法再从启点还原被禁用的启动项。"),
                Font = T.F(8.5f), ForeColor = T.Hint, AutoSize = false,
                Location = new Point(PadX, 164), Size = new Size(ContentW, 60), BackColor = T.Bg
            });

            // ── 底部按钮 ──
            _back = new FlatBtn(SI18n.S("上一步"), false) { Width = 92, Height = 36, Visible = false };
            _ok = new FlatBtn(SI18n.S("下一步"), true) { Width = 118, Height = 36 };
            _cancel = new FlatBtn(SI18n.S("取消"), false) { Width = 92, Height = 36 };
            _footer.Controls.Add(_back); _footer.Controls.Add(_ok); _footer.Controls.Add(_cancel);
            _ok.Click += OnOk;
            _back.Click += delegate { if (_step == 1) ShowStep(0); else if (_step == 4 && !_uninstallMode) ShowStep(0); };
            _cancel.Click += delegate { Close(); };
            _footer.Layout += delegate { PlaceButtons(); };
            PlaceButtons();

            // 状态与模式初始化
            if (_info.Installed)
            {
                _stateTitle.Text = SI18n.S("当前安装状态");
                int cmp = Setup.Compare(_info.Version, Program.Version);
                _stateText.Text = SI18n.S("已安装 v") + _info.Version + (cmp > 0 ? SI18n.S("（比本安装包更新）") : cmp == 0 ? SI18n.S("（与本安装包相同）") : "");
                if (cmp > 0)
                {
                    _cards[0].Text = SI18n.S("无法降级安装");
                    _cards[0].Desc = SI18n.S("已安装更高版本，请先卸载");
                    _cards[0].Dimmed = true;
                }
                else if (cmp == 0)
                {
                    _cards[0].Text = SI18n.S("重新安装 v") + Program.Version;
                    _cards[0].Desc = SI18n.S("覆盖写入同版本，保留配置与数据");
                }
                else
                {
                    _cards[0].Text = SI18n.S("升级到 v") + Program.Version;
                    _cards[0].Desc = SI18n.S("保留配置与数据，替换为新版本");
                }
                if (!Setup.CanInstall(_info)) _mode = 2;   // 防降级：默认落在卸载
                _hint.Text = cmp > 0
                    ? SI18n.S("已安装更高版本，不能降级；可选择卸载后重新安装。")
                    : cmp == 0
                        ? SI18n.S("已安装相同版本；第一项将覆盖写入同版本，配置与数据保留。")
                        : SI18n.S("已自动读取现有安装目录；升级与修复不需要也不允许更改位置。");
                RefreshCards();
            }
            else
            {
                _stateTitle.Text = SI18n.S("安装状态");
                _stateText.Text = SI18n.S("未检测到已安装版本 · 本次为全新安装");
                _cards[0].Text = SI18n.S("全新安装 v") + Program.Version;
                _cards[0].Desc = SI18n.S("把程序安装到下方选择的目录");
                _cards[1].Visible = false;
                _cards[2].Visible = false;
                // 全新安装只有一张卡：把底部提示移到卡片正下方，不再留 ~100px 空白
                _hint.Location = new Point(PadX, 250);
                _hint.Text = SI18n.S("安装到当前用户目录，无需管理员权限。");
                RefreshCards();
            }
            RefreshStateDir();
            _uninstInfo.Text = _info.Installed
                ? SI18n.S("当前版本：v") + _info.Version + SI18n.S("\r\n安装位置：") + _info.Dir
                : SI18n.S("未检测到已安装版本，无需卸载。");

            if (st != null)
            {
                _mode = st.Mode;
                _dir.Value = st.Dir;
                _desktop.Checked = st.Desktop; _startMenu.Checked = st.StartMenu;
                _autostart.Checked = st.Autostart;
                _purge.Checked = st.Purge;
                _appLang.SelectedIndex = st.AppLang; _theme.SelectedIndex = st.Theme;
                RefreshCards();
            }
            ShowStep(st != null && st.Step >= 0 ? st.Step : (_uninstallMode ? 4 : 0));
        }

        void OnLangChanged(string code) { SwitchLanguageForTest(code); }

        /// <summary>切安装器语言：销毁旧窗体重建，用 UiState 带走全部已选选项。</summary>
        public SetupForm SwitchLanguageForTest(string code)
        {
            if (code == SI18n.Lang) return this;
            var st = new UiState
            {
                Step = _step, Mode = _mode, Dir = _dir.Value,
                Desktop = _desktop.Checked, StartMenu = _startMenu.Checked,
                Autostart = _autostart.Checked, Purge = _purge.Checked,
                AppLang = _appLang.SelectedIndex, Theme = _theme.SelectedIndex
            };
            _pending = st;
            SI18n.Load(code);
            var nf = new SetupForm(_uninstallMode, _dir.Value, st);
            if (Program.Context != null) Program.Context.MainForm = nf;
            nf.Show();
            _pending = null;
            this.Close();
            return nf;
        }

        void RefreshCards()
        {
            for (int i = 0; i < _cards.Length; i++) if (_cards[i] != null) { _cards[i].Selected = (i == _mode); _cards[i].Invalidate(); }
            if (!Setup.CanInstall(_info) && _mode != 2)
                _hint.Text = SI18n.S("已安装更高版本，不能降级；可选择卸载后重新安装。");
        }

        /// <summary>状态卡第二行永远是向导真正会用的目录：
        /// 已安装时是现有目录，全新安装时镜像「位置与选项」页的 _dir.Value
        /// （含 --dir 预置、浏览改目录、切语言恢复）。以前写死 Program.DefaultDir，
        /// 第一页会和实际安装目录不一致，属于「显示不对的信息」。</summary>
        void RefreshStateDir()
        {
            if (_stateDir == null) return;
            _stateDir.Text = _info.Installed ? _info.Dir : SI18n.S("本次安装位置：") + _dir.Value;
        }

        void ShowStep(int s)
        {
            int old = _step;
            _step = s;
            for (int i = 0; i < _pages.Length; i++) _pages[i].Visible = (i == s);
            _steps.Step = s == 4 ? 0 : (s == 2 ? 1 : Math.Min(2, s));
            _back.Visible = (s == 1 || (s == 4 && !_uninstallMode));
            _cancel.Visible = true;
            _cancel.Text = SI18n.S("取消");
            _cancel.Enabled = true;
            _ok.Enabled = true;
            if (s == 0)
            {
                RefreshStateDir();   // 从位置页退回概览时刷新，避免显示上一次的目录
                _ok.Text = _uninstallMode ? SI18n.S("开始卸载") : SI18n.S("下一步");
                if (_mode == 2) _ok.Text = SI18n.S("卸载…");
            }
            else if (s == 1)
            {
                _ok.Text = _mode == 1 ? SI18n.S("开始修复")
                    : (_info.Installed ? (Setup.Compare(_info.Version, Program.Version) == 0
                        ? SI18n.S("开始重装") : SI18n.S("开始升级")) : SI18n.S("开始安装"));
                bool locked = _info.Installed && _mode != 2;
                _dir.Box.ReadOnly = locked;
                _browse.Enabled = !locked;
                _dirNote.Text = locked
                    ? SI18n.S("已自动读取现有安装目录，升级 / 修复时不可更改。")
                    : SI18n.S("可自定义安装目录，需有写入权限与足够磁盘空间。");
                _pathInfo.Text = locked ? SI18n.S("沿用当前安装位置：") + _info.Dir : SI18n.S("所需空间约 ") + (PayloadMb()) + " MB。";
            }
            else if (s == 2) { _ok.Enabled = false; _cancel.Enabled = false; _cancel.Text = SI18n.S("请稍候…"); _ok.Text = SI18n.S("安装中…"); }
            else if (s == 3) { _ok.Text = SI18n.S("立即运行"); _cancel.Text = SI18n.S("完成"); }
            else if (s == 4) { _ok.Text = SI18n.S("开始卸载"); }
            PlaceButtons();
            if (old != s && _animEnabled) StartAnim();
            else FinishAnim();
        }

        static float Ease(float t) { return t * t * (3f - 2f * t); }

        void StartAnim()
        {
            _animT = 0f;
            _steps.Anim = 0f;
            if (_pages[_step] != null) _pages[_step].Location = new Point(16, 0);
            _steps.Invalidate();
            _anim.Start();
        }

        void FinishAnim()
        {
            _anim.Stop();
            _steps.Anim = 1f;
            if (_pages != null && _pages[_step] != null) _pages[_step].Location = new Point(0, 0);
            _steps.Invalidate();
        }

        /// <summary>截图模式下立刻落到终态，避免抓到动画中间帧。</summary>
        public void FreezeAnim()
        {
            _animEnabled = false;
            FinishAnim();
        }

        double PayloadMb()
        {
            try
            {
                using (Stream st = Assembly.GetExecutingAssembly().GetManifestResourceStream(Program.PayloadName))
                    if (st != null) return Math.Round(st.Length / 1024.0 / 1024.0, 1);
            }
            catch { }
            return 1.2;
        }

        void PlaceButtons()
        {
            int w = _footer.ClientSize.Width;
            int y = (_footer.ClientSize.Height - 36) / 2;
            _cancel.Location = new Point(w - PadX - 92, y);
            _ok.Location = new Point(w - PadX - 92 - 12 - 118, y);
            _back.Location = new Point(PadX, y);
        }

        void Browse()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = SI18n.S("选择安装位置");
                d.SelectedPath = _dir.Value;
                if (d.ShowDialog(this) == DialogResult.OK) { _dir.Value = d.SelectedPath; _pathInfo.Text = SI18n.S("目录已更改，点击「下一步」校验。"); RefreshStateDir(); }
            }
        }

        void OnOk(object sender, EventArgs e)
        {
            if (_step == 3) { Launch(); return; }
            if (_step == 2) { if (_ok.Text == SI18n.S("重试")) RunInstall(); return; }
            if (_step == 4) { RunUninstall(); return; }
            if (_step == 0)
            {
                if (_mode == 2) { ShowStep(4); return; }
                if (!Setup.CanInstall(_info))
                {
                    MessageBox.Show(this, SI18n.S("已安装更高版本 v") + _info.Version + SI18n.S("，不能降级安装。可选择卸载后重新安装。"), Program.AppName);
                    return;
                }
                ShowStep(1);
                return;
            }
            if (_step == 1) { RunInstall(); return; }
        }

        void RunInstall()
        {
            string dir = _info.Installed && _mode != 2 ? _info.Dir : _dir.Value.Trim();
            string bad = Setup.ValidateDir(dir);
            if (bad != null) { _pathInfo.Text = "✖ " + bad; _pathInfo.ForeColor = ColorTranslator.FromHtml("#FF7A7A"); return; }
            _status.ForeColor = T.Sub;
            ShowStep(2);
            _bar.Value = 0;
            Action<int, string> report = (pct, text) => { _bar.Value = pct; _status.Text = text; Application.DoEvents(); };
            try
            {
                string lang = "auto";
                if (_appLang != null && _appLang.SelectedIndex > 0) lang = SI18n.Codes[_appLang.SelectedIndex - 1];
                string theme = _theme == null ? "system" :
                    (_theme.SelectedIndex == 1 ? "dark" : _theme.SelectedIndex == 2 ? "light" : "system");
                Setup.Install(dir, _desktop.Checked, _startMenu.Checked, _autostart.Checked, report, lang, theme);
                _installedExe = Path.Combine(dir, Program.ExeName);
                ShowDone();
            }
            catch (Exception ex)
            {
                _status.Text = SI18n.S("安装失败：") + ex.Message;
                _status.ForeColor = ColorTranslator.FromHtml("#FF7A7A");
                _ok.Enabled = true; _ok.Text = SI18n.S("重试");
                _cancel.Enabled = true; _cancel.Text = SI18n.S("取消");
            }
        }

        void RunUninstall()
        {
            _ok.Enabled = false; _cancel.Enabled = false;
            try
            {
                Setup.Remove(null, _purge != null && _purge.Checked);
                MessageBox.Show(this, SI18n.S("已卸载。"), Program.AppName);
                Close();
            }
            catch (Exception ex)
            {
                _ok.Enabled = true; _cancel.Enabled = true;
                MessageBox.Show(this, SI18n.S("卸载失败：") + ex.Message, Program.AppName);
            }
        }

        public string DumpLayout()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("form client=" + ClientSize + " step=" + _step + " mode=" + _mode);
            sb.AppendLine("installed=" + _info.Installed + " ver=" + _info.Version + " dir=" + _info.Dir);
            sb.AppendLine("body=" + _body.Bounds + " footer=" + _footer.Bounds);
            sb.AppendLine("uiLang=" + _uiLang.Bounds + " visible=" + _uiLang.Visible + " draw=OwnerDrawFixed(self)" + " idx=" + _uiLang.SelectedIndex + " parent=" + (_uiLang.Parent == null ? "null" : _uiLang.Parent.GetType().Name));
            sb.AppendLine("dir=" + _dir.Bounds + " value=" + _dir.Value + " readOnly=" + _dir.Box.ReadOnly);
            sb.AppendLine("stateText=" + _stateText.Text);
            // v1.26.0：纯诊断输出，供安装器专项按读卡文案与提示判定，不改变安装行为。
            sb.AppendLine("cards=" + string.Join(" | ", Array.ConvertAll(_cards, delegate (ModeCard c) { return c == null ? "" : c.Text; })));
            sb.AppendLine("hint=" + _hint.Text);
            sb.AppendLine("ok=" + _ok.Bounds + " text=" + _ok.Text + " cancel=" + _cancel.Bounds + " cancelText=" + _cancel.Text);
            return sb.ToString();
        }

        public void DebugDone()
        {
            _installedExe = Path.Combine(Setup.ResolveDir(null, false), Program.ExeName);
            ShowDone();
        }

        public void DebugProgress()
        {
            ShowStep(2);
            _status.Text = SI18n.S("正在创建快捷方式…");
            _bar.Value = 66;
        }

        /// <summary>截图/探针专用：直接切到指定向导页，不执行任何安装动作。</summary>
        public void DebugStep(int s) { ShowStep(s); }

        void ShowDone()
        {
            ShowStep(3);
            _done.Text = "✔  " + Program.AppName + " v" + Program.Version + SI18n.S(" 已就位");
            if (_installedExe != null) _dir.Value = Path.GetDirectoryName(_installedExe);
            _dir.Box.ReadOnly = true;
            _steps.Step = 2;
            if (_animEnabled) StartAnim(); else _steps.Invalidate();
            // 是否启动由完成页的「立即运行」决定，安装流程不自动拉起主程序。
        }

        void StartApp()
        {
            try { if (_installedExe != null) Process.Start(_installedExe); } catch { }
        }

        void Launch()
        {
            StartApp();
            Close();
        }

        // 圆角窗体
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            using (GraphicsPath p = T.Round(new Rectangle(0, 0, Width, Height), 12))
                Region = new Region(p);
        }
    }
}
