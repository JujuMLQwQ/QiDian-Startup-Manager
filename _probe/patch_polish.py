
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()

# 1) close-button hover
s = s.replace("""        readonly Form _form;
        readonly string _kind;
""",
"""        readonly Form _form;
        readonly string _kind;
        bool _hoverClose;
""")

s = s.replace("""            using (Font f = T.F(10f))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush b = new SolidBrush(T.Sub))
                g.DrawString("✕", f, b, new Rectangle(Width - 46, 0, 46, Height), sf);""",
"""            if (_hoverClose)
            {
                Rectangle hit = new Rectangle(Width - 42, 8, 30, 30);
                using (GraphicsPath p = T.Round(hit, 8))
                using (SolidBrush b = new SolidBrush(T.Card)) g.FillPath(b, p);
            }
            using (Font f = T.F(10f))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush b = new SolidBrush(_hoverClose ? T.Text : T.Sub))
                g.DrawString("✕", f, b, new Rectangle(Width - 46, 0, 46, Height), sf);""")

s = s.replace("""        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = (e.X > Width - 46) ? Cursors.Hand : Cursors.Default;
        }""",
"""        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool over = e.X > Width - 46;
            Cursor = over ? Cursors.Hand : Cursors.Default;
            if (over != _hoverClose) { _hoverClose = over; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverClose) { _hoverClose = false; Invalidate(); }
        }""")

# 2) unused field cleanup
s = s.replace("        int _pad = 0;\n", "")

# 3) hint colour a touch brighter
s = s.replace("""        public static readonly Color Muted = ColorTranslator.FromHtml("#5F6B80");""",
"""        public static readonly Color Muted = ColorTranslator.FromHtml("#5F6B80");
        public static readonly Color Hint = ColorTranslator.FromHtml("#7A8698");""")
s = s.replace("""Font = T.F(8.5f), ForeColor = T.Muted, AutoSize = false,""",
"""Font = T.F(8.5f), ForeColor = T.Hint, AutoSize = false,""")

# 4) done-state demo
s = s.replace("""        public void DebugProgress()""",
"""        public void DebugDone()
        {
            _installedExe = Program.DefaultDir + "\\\\启点启动管理器.exe";
            ShowDone();
        }

        public void DebugProgress()""")

s = s.replace("""                    if (demo) f.DebugProgress();""",
"""                    if (demo) f.DebugProgress();
                    foreach (string a in args) if (a.Equals("--done", StringComparison.OrdinalIgnoreCase)) f.DebugDone();""")

io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("polish ok", "_hoverClose" in s, "T.Hint" in s, "DebugDone" in s)
