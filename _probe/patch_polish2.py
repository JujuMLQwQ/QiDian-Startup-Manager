
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()

s = s.replace("                statusY = 300;", "                statusY = 278;")
s = s.replace("                statusY = 152;", "                statusY = 146;")

s = s.replace("""        void HideForProgress()
        {
            if (_hint != null) _hint.Visible = false;
            if (_desktop != null) _desktop.Visible = false;
            if (_startMenu != null) _startMenu.Visible = false;
            if (_autostart != null) _autostart.Visible = false;
            if (_purge != null) _purge.Visible = false;
            _status.Visible = true;
        }""",
"""        void HideForProgress()
        {
            if (_hint != null) _hint.Visible = false;
            if (_desktop != null) _desktop.Enabled = false;
            if (_startMenu != null) _startMenu.Enabled = false;
            if (_autostart != null) _autostart.Enabled = false;
            if (_purge != null) _purge.Enabled = false;
            _status.Visible = true;
        }""")

s = s.replace("""            if (_dir != null) { _dir.Visible = true; _dir.Value = _installedExe; _dir.Box.ReadOnly = true; }""",
"""            if (_dir != null && _installedExe != null)
            {
                _dir.Visible = true;
                _dir.Value = Path.GetDirectoryName(_installedExe);
                _dir.Box.ReadOnly = true;
            }""")

# disabled appearance for toggles
s = s.replace("""            using (Font f = T.F(9f))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
                g.DrawString(Text, f, new SolidBrush(Checked ? T.Text : T.Sub), new Rectangle(26, 0, Width - 26, Height), sf);""",
"""            using (Font f = T.F(9f))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
            using (SolidBrush tb = new SolidBrush(!Enabled ? T.Muted : (Checked ? T.Text : T.Sub)))
                g.DrawString(Text, f, tb, new Rectangle(26, 0, Width - 26, Height), sf);""")

s = s.replace("""                if (Checked)
                {
                    using (LinearGradientBrush br = new LinearGradientBrush(box, T.Accent, T.Accent2, 45f)) g.FillPath(br, p);
                }""",
"""                if (Checked)
                {
                    if (Enabled)
                    {
                        using (LinearGradientBrush br = new LinearGradientBrush(box, T.Accent, T.Accent2, 45f)) g.FillPath(br, p);
                    }
                    else
                    {
                        using (SolidBrush br = new SolidBrush(T.Line)) g.FillPath(br, p);
                    }
                }""")

s = s.replace("""            if (Checked)
            {
                using (Pen pen = new Pen(Color.White, 2f)""",
"""            if (Checked)
            {
                using (Pen pen = new Pen(Enabled ? Color.White : T.Muted, 2f)""")

io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("ok", "statusY = 278" in s, "_purge.Enabled = false" in s)
