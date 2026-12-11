
# -*- coding: utf-8 -*-
import io

P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
src = io.open(P, encoding="utf-8").read()

PATHFIELD = r'''    class PathField : Control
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

'''

TITLEBAR = r'''    class TitleBar : Control
    {
        readonly Form _form;
        readonly string _kind;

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

            Rectangle logo = new Rectangle(16, 13, 20, 20);
            using (GraphicsPath p = T.Round(logo, 6))
            using (LinearGradientBrush br = new LinearGradientBrush(logo, T.Accent, T.Accent2, 90f))
            { g.FillPath(br, p); }
            using (Font f = T.F(7.5f, true))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("启", f, Brushes.White, logo, sf);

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

            using (Font f = T.F(10f))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush b = new SolidBrush(T.Sub))
                g.DrawString("✕", f, b, new Rectangle(Width - 46, 0, 46, Height), sf);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.X > Width - 46) _form.Close();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = (e.X > Width - 46) ? Cursors.Hand : Cursors.Default;
        }
    }

'''

# 1) replace TitleBar class (from '    class TitleBar : Control' to '    class FlatBtn : Control')
a = src.index("    class TitleBar : Control")
b = src.index("    class FlatBtn : Control")
src = src[:a] + TITLEBAR + src[b:]

# 2) insert PathField before the main-window banner
marker = "    // ───────────────────────── 主窗口 ─────────────────────────\n"
assert marker in src
src = src.replace(marker, PATHFIELD + marker, 1)

# 3) version bump
src = src.replace('public const string Version = "1.2.0";', 'public const string Version = "1.2.1";')

io.open(P, "w", encoding="utf-8", newline="\n").write(src)
print("OK installer", len(src))

P2 = r"H:\Core\自启动管理器\src\Program.cs"
s2 = io.open(P2, encoding="utf-8").read()
s2 = s2.replace('public const string Version = "1.2.0";', 'public const string Version = "1.2.1";')
io.open(P2, "w", encoding="utf-8", newline="\n").write(s2)
print("OK app", s2.count('1.2.1'))
