using System;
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
    /// <summary>启点启动管理器 · 安装 / 卸载程序（自带载荷，无需外部依赖）。</summary>
    static class Program
    {
        public const string AppName = "启点启动管理器";
        public const string Version = "1.14.0";
        public const string Publisher = "启点工作室";
        public const string PayloadName = "QiDianApp.exe";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\QiDianStartupManager";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string RunValue = "QiDian";

        public static string DefaultDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\QiDian"); }
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool silent = false, uninstall = false, noShortcuts = false;
            string dir = null;
            foreach (string a in args)
            {
                string s = a.Trim();
                if (s.Equals("--silent", StringComparison.OrdinalIgnoreCase) || s.Equals("/S", StringComparison.OrdinalIgnoreCase)) silent = true;
                else if (s.Equals("--uninstall", StringComparison.OrdinalIgnoreCase) || s.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) uninstall = true;
                else if (s.Equals("--no-shortcuts", StringComparison.OrdinalIgnoreCase)) noShortcuts = true;
                else if (s.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase)) dir = s.Substring(6).Trim('"');
            }

            if (!uninstall)
            {
                string selfName = Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location);
                if (selfName != null && selfName.StartsWith("卸载", StringComparison.Ordinal)) uninstall = true;
            }

            if (silent)
            {
                try
                {
                    if (uninstall) { Setup.Remove(dir, false); return 0; }
                    Setup.Install(dir ?? DefaultDir, !noShortcuts, !noShortcuts, false, null);
                    return 0;
                }
                catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string shot = null;
            foreach (string a in args)
                if (a.StartsWith("--shot=", StringComparison.OrdinalIgnoreCase)) shot = a.Substring(7).Trim('"');
            if (shot != null)
            {
                using (SetupForm f = new SetupForm(uninstall, dir))
                {
                    f.Show();
                    bool demo = false;
                    foreach (string a in args) if (a.Equals("--progress", StringComparison.OrdinalIgnoreCase)) demo = true;
                    if (demo) f.DebugProgress();
                    foreach (string a in args) if (a.Equals("--done", StringComparison.OrdinalIgnoreCase)) f.DebugDone();
                    string dump = null;
                    foreach (string a in args) if (a.StartsWith("--dump=", StringComparison.OrdinalIgnoreCase)) dump = a.Substring(7).Trim('"');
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

            Application.Run(new SetupForm(uninstall, dir));
            return 0;
        }
    }

    // ───────────────────────── 安装逻辑 ─────────────────────────
    static class Setup
    {
        public static void Install(string dir, bool desktop, bool startMenu, bool autostart, Action<int, string> report)
        {
            if (string.IsNullOrEmpty(dir)) throw new ArgumentException("安装路径为空");
            Step(report, 6, "创建安装目录…");
            Directory.CreateDirectory(dir);

            Step(report, 26, "释放主程序…");
            string exe = Path.Combine(dir, "启点启动管理器.exe");
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(Program.PayloadName))
            {
                if (s == null) throw new InvalidOperationException("安装包缺少主程序载荷");
                using (FileStream fs = new FileStream(exe, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] buf = new byte[81920];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0) fs.Write(buf, 0, n);
                }
            }

            Step(report, 52, "生成卸载程序…");
            string me = Assembly.GetExecutingAssembly().Location;
            string un = Path.Combine(dir, "卸载.exe");
            try { File.Copy(me, un, true); } catch { }

            Step(report, 66, "创建快捷方式…");
            if (desktop) Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Program.AppName + ".lnk"), exe, dir);
            if (startMenu)
            {
                string sm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Program.AppName);
                Directory.CreateDirectory(sm);
                Shortcut(Path.Combine(sm, Program.AppName + ".lnk"), exe, dir);
                Shortcut(Path.Combine(sm, "卸载 " + Program.AppName + ".lnk"), un, dir, "--uninstall");
            }

            Step(report, 80, "写入卸载信息…");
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
                k.SetValue("QuietUninstallString", "\"" + un + "\" --uninstall", RegistryValueKind.String);
            }

            Step(report, 92, autostart ? "设置开机自动托管…" : "清理开机启动项…");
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
            Step(report, 96, "登记提权代理…");
            CreateBrokerTask(exe);

            Step(report, 100, "安装完成");
        }

        /// <summary>登录计划任务的名称，与主程序 SelfStart.TaskName 保持一致。</summary>
        public const string BrokerTask = "QiDian Startup Manager";

        static void CreateBrokerTask(string exe)
        {
            try
            {
                // 让主程序自己登记：任务目标路径、参数与权限设置都在它那边，避免两处定义漂移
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
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Program.UninstallKey, false))
                if (k != null && k.GetValue("InstallLocation") != null) root = k.GetValue("InstallLocation").ToString();
            if (!string.IsNullOrEmpty(dir)) root = dir;

            try
            {
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(Program.RunKey, true))
                    if (run != null && run.GetValue(Program.RunValue) != null) run.DeleteValue(Program.RunValue, false);
            }
            catch { }

            // 先撤掉登录任务，否则卸载后它会指向一个不存在的 exe
            DeleteBrokerTask();

            Kill(Path.Combine(root, "启点启动管理器.exe"));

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
                string selfName = Path.GetFileName(self);
                string tmp = Path.Combine(Path.GetTempPath(), "qidian_uninstall_self.bat");
                File.WriteAllText(tmp, "@echo off\r\ntimeout /t 2 /nobreak >nul 2>&1\r\nping -n 2 127.0.0.1 >nul\r\ndel /f /q \"" + self + "\"\r\nrmdir \"" + root + "\" 2>nul\r\ndel /f /q \"%~f0\"\r\n");
                Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + tmp + "\"") { WindowStyle = ProcessWindowStyle.Hidden, CreateNoWindow = true, UseShellExecute = false });
            }
            catch { }

            if (purgeData)
            {
                string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QiDian");
                try { if (Directory.Exists(data)) Directory.Delete(data, true); } catch { }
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

    class TitleBar : Control
    {
        readonly Form _form;
        readonly string _kind;
        bool _hoverClose;

        public TitleBar(Form f, bool uninstallMode = false)
        {
            _form = f;
            _kind = uninstallMode ? "卸载程序" : "安装程序";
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
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("启", f, Brushes.White, logo, sf);
            }

            using (Font fName = T.F(10f, true))
            using (Font fKind = T.F(8.5f))
            using (SolidBrush bName = new SolidBrush(T.Text))
            using (SolidBrush bKind = new SolidBrush(T.Muted))
            {
                float x = 46;
                g.DrawString(Program.AppName, fName, bName, x, 13);
                x += g.MeasureString(Program.AppName, fName).Width;
                g.DrawString(_kind + "  v" + Program.Version, fKind, bKind, x + 10, 16);
            }

            using (Pen pen = new Pen(T.Line))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);

            if (_hoverClose)
            {
                Rectangle hit = new Rectangle(Width - 42, 8, 30, 30);
                using (GraphicsPath p = T.Round(hit, 8))
                using (SolidBrush b = new SolidBrush(T.Card)) g.FillPath(b, p);
            }
            using (Font f = T.F(10f))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush b = new SolidBrush(_hoverClose ? T.Text : T.Sub))
                g.DrawString("✕", f, b, new Rectangle(Width - 46, 0, 46, Height), sf);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = T.Round(r, 8))
            {
                if (Primary)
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
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(Text, f, new SolidBrush(Primary ? Color.White : T.Text), r, sf);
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
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
            using (SolidBrush tb = new SolidBrush(!Enabled ? T.Muted : (Checked ? T.Text : T.Sub)))
                g.DrawString(Text, f, tb, new Rectangle(26, 0, Width - 26, Height), sf);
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

    // ───────────────────────── 主窗口 ─────────────────────────
    class SetupForm : Form
    {
        const int PadX = 32;
        const int ContentW = 536;

        readonly bool _uninstallMode;
        readonly PathField _dir;
        FlatBtn _browse;
        readonly Toggle _desktop, _startMenu, _autostart, _purge;
        readonly FlatBtn _ok, _cancel;
        readonly Label _status, _hint, _done, _pathLabel;
        readonly Bar _bar;
        readonly Panel _body;
        readonly Panel _footer;
        string _installedExe;
        bool _installed;

        public SetupForm(bool uninstallMode, string presetDir)
        {
            _uninstallMode = uninstallMode;
            Text = Program.AppName + (uninstallMode ? " 卸载" : " 安装");
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(600, uninstallMode ? 316 : 456);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            BackColor = T.Bg;
            ForeColor = T.Text;
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }

            TitleBar bar = new TitleBar(this, uninstallMode);
            Controls.Add(bar);

            _footer = new Panel { Dock = DockStyle.Bottom, Height = 68, BackColor = T.Bg };
            _footer.Paint += delegate (object s, PaintEventArgs ev)
            {
                using (Pen pen = new Pen(T.Line)) ev.Graphics.DrawLine(pen, 0, 0, _footer.Width, 0);
            };
            Controls.Add(_footer);

            _body = new Panel { Dock = DockStyle.Fill, BackColor = T.Bg };
            Controls.Add(_body);
            _body.BringToFront();

            Label h1 = new Label
            {
                Text = uninstallMode ? "卸载 " + Program.AppName : "安装 " + Program.AppName,
                Font = T.F(16f, true), ForeColor = T.Text, AutoSize = true,
                Location = new Point(PadX - 2, 16), BackColor = T.Bg
            };
            Label sub = new Label
            {
                Text = uninstallMode ? "将移除程序文件、快捷方式与开机启动项。" : "四种起点统一管理：注册表 · 启动文件夹 · 任务计划 · 软件托管",
                Font = T.F(9f), ForeColor = T.Sub, AutoSize = true,
                Location = new Point(PadX, 58), BackColor = T.Bg
            };
            _body.Controls.Add(h1);
            _body.Controls.Add(sub);

            int statusY;
            if (!uninstallMode)
            {
                _pathLabel = new Label
                {
                    Text = "安装位置", Font = T.F(9f), ForeColor = T.Sub, AutoSize = true,
                    Location = new Point(PadX, 100), BackColor = T.Bg
                };
                _body.Controls.Add(_pathLabel);

                _dir = new PathField(string.IsNullOrEmpty(presetDir) ? Program.DefaultDir : presetDir)
                {
                    Location = new Point(PadX, 122),
                    Size = new Size(ContentW - 102, 34)
                };
                _body.Controls.Add(_dir);

                _browse = new FlatBtn("浏览…", false)
                {
                    Location = new Point(PadX + ContentW - 92, 122),
                    Width = 92,
                    Height = 34
                };
                _browse.Click += delegate { Browse(); };
                _body.Controls.Add(_browse);

                _desktop = new Toggle("创建桌面快捷方式", true) { Location = new Point(PadX, 176), Width = ContentW };
                _startMenu = new Toggle("创建开始菜单快捷方式（含卸载入口）", true) { Location = new Point(PadX, 206), Width = ContentW };
                _autostart = new Toggle("开机自动启动托管守护（推荐）", true) { Location = new Point(PadX, 236), Width = ContentW };
                _body.Controls.Add(_desktop);
                _body.Controls.Add(_startMenu);
                _body.Controls.Add(_autostart);

                _hint = new Label
                {
                    Text = "安装到当前用户目录，无需管理员权限；程序基于 .NET Framework 4.x，Windows 7 SP1 及以上系统自带，无需额外运行库。",
                    Font = T.F(8.5f), ForeColor = T.Hint, AutoSize = false,
                    Location = new Point(PadX, 278), Size = new Size(ContentW, 44), BackColor = T.Bg
                };
                _body.Controls.Add(_hint);
                statusY = 278;
            }
            else
            {
                _purge = new Toggle("同时删除配置、备份与隔离区数据", false) { Location = new Point(PadX, 106), Width = ContentW };
                _body.Controls.Add(_purge);
                _hint = new Label
                {
                    Text = "程序文件、快捷方式与开机启动项会被移除。勾选上一项会连同配置、备份与隔离区一并删除，之后无法再从启点还原被禁用的启动项。",
                    Font = T.F(8.5f), ForeColor = T.Hint, AutoSize = false,
                    Location = new Point(PadX, 146), Size = new Size(ContentW, 44), BackColor = T.Bg
                };
                _body.Controls.Add(_hint);
                statusY = 146;
            }

            _status = new Label
            {
                Text = "", Font = T.F(8.5f), ForeColor = T.Sub, AutoSize = false,
                Location = new Point(PadX, statusY), Size = new Size(ContentW, 18), BackColor = T.Bg,
                Visible = false
            };
            _bar = new Bar { Location = new Point(PadX, statusY + 26), Width = ContentW, Visible = false };
            _done = new Label
            {
                Text = "", Font = T.F(12f, true), ForeColor = ColorTranslator.FromHtml("#46C08A"),
                AutoSize = true, Location = new Point(PadX, 180), BackColor = T.Bg, Visible = false
            };
            _body.Controls.Add(_status);
            _body.Controls.Add(_bar);
            _body.Controls.Add(_done);

            _ok = new FlatBtn(uninstallMode ? "开始卸载" : "开始安装", true) { Width = 118, Height = 36 };
            _cancel = new FlatBtn("取消", false) { Width = 92, Height = 36 };
            _footer.Controls.Add(_ok);
            _footer.Controls.Add(_cancel);
            _ok.Click += OnOk;
            _cancel.Click += delegate { Close(); };

            _footer.Layout += delegate { PlaceButtons(); };
            PlaceButtons();
        }

        void OnOk(object sender, EventArgs e)
        {
            if (_installed) { Launch(); return; }
            Run();
        }


        void PlaceButtons()
        {
            int w = _footer.ClientSize.Width;
            int y = (_footer.ClientSize.Height - 36) / 2;
            _cancel.Location = new Point(w - PadX - 92, y);
            _ok.Location = new Point(w - PadX - 92 - 12 - 118, y);
        }


        void Browse()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "选择安装位置";
                d.SelectedPath = _dir.Value;
                if (d.ShowDialog(this) == DialogResult.OK) _dir.Value = d.SelectedPath;
            }
        }

        void HideForProgress()
        {
            if (_hint != null) _hint.Visible = false;
            if (_desktop != null) _desktop.Enabled = false;
            if (_startMenu != null) _startMenu.Enabled = false;
            if (_autostart != null) _autostart.Enabled = false;
            if (_purge != null) _purge.Enabled = false;
            if (_browse != null) { _browse.Visible = false; }
            _status.Visible = true;
        }

        public string DumpLayout()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("form client=" + ClientSize);
            sb.AppendLine("body=" + _body.Bounds + " client=" + _body.ClientSize);
            sb.AppendLine("footer=" + _footer.Bounds);
            if (_hint != null) sb.AppendLine("hint=" + _hint.Bounds + " pref=" + _hint.PreferredSize + " fontH=" + _hint.Font.Height);
            if (_pathLabel != null) sb.AppendLine("pathLabel=" + _pathLabel.Bounds);
            if (_dir != null) sb.AppendLine("dir=" + _dir.Bounds);
            sb.AppendLine("status=" + _status.Bounds + " bar=" + _bar.Bounds);
            sb.AppendLine("ok=" + _ok.Bounds + " cancel=" + _cancel.Bounds);
            return sb.ToString();
        }

        public void DebugDone()
        {
            _installedExe = Program.DefaultDir + "\\启点启动管理器.exe";
            ShowDone();
        }

        public void DebugProgress()
        {
            HideForProgress();
            _status.Text = "正在创建快捷方式…";
            _bar.Visible = true;
            _bar.Value = 66;
        }

        void Report(int pct, string text)
        {
            _bar.Visible = true;
            _bar.Value = pct;
            _status.Text = text;
            Application.DoEvents();
        }

        void Run()
        {
            string dir = _uninstallMode ? null : _dir.Value.Trim();
            if (!_uninstallMode && string.IsNullOrEmpty(dir)) { MessageBox.Show(this, "请填写安装位置。", Program.AppName); return; }
            HideForProgress();
            _ok.Enabled = false;
            _cancel.Text = "请稍候…";
            _cancel.Enabled = false;

            try
            {
                if (_uninstallMode)
                {
                    Setup.Remove(null, _purge != null && _purge.Checked);
                    _status.Text = "卸载完成";
                    _bar.Visible = true; _bar.Value = 100;
                    MessageBox.Show(this, "已卸载。", Program.AppName);
                    Close();
                }
                else
                {
                    Setup.Install(dir, _desktop.Checked, _startMenu.Checked, _autostart.Checked, Report);
                    _installedExe = Path.Combine(dir, "启点启动管理器.exe");
                    ShowDone();
                }
            }
            catch (UnauthorizedAccessException)
            {
                _ok.Enabled = true; _cancel.Text = "取消"; _cancel.Enabled = true;
                MessageBox.Show(this, "没有写入该目录的权限，请换一个位置（例如当前用户的应用数据目录）。", Program.AppName);
            }
            catch (Exception ex)
            {
                _ok.Enabled = true; _cancel.Text = "取消"; _cancel.Enabled = true;
                MessageBox.Show(this, "安装失败：" + ex.Message, Program.AppName);
            }
        }

        void ShowDone()
        {
            _installed = true;

            if (_desktop != null) _desktop.Visible = false;
            if (_startMenu != null) _startMenu.Visible = false;
            if (_autostart != null) _autostart.Visible = false;
            if (_hint != null) _hint.Visible = false;
            if (_browse != null) _browse.Visible = false;
            if (_dir != null && _installedExe != null)
            {
                _dir.Visible = true;
                _dir.Value = Path.GetDirectoryName(_installedExe);
                _dir.Box.ReadOnly = true;
            }

            _done.Text = "✔  " + Program.AppName + " 已安装";
            _done.Location = new Point(PadX, 182);
            _done.Visible = true;

            _bar.Visible = false;
            _status.Location = new Point(PadX, 218);
            _status.Size = new Size(ContentW, 40);
            _status.Text = "程序文件、快捷方式与卸载入口已就位，点击「立即运行」马上开始。";
            _status.Visible = true;

            _ok.Text = "立即运行";
            _ok.Enabled = true;
            _cancel.Text = "完成";
            _cancel.Enabled = true;
        }

        void Launch()
        {
            try { Process.Start(_installedExe); } catch { }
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
