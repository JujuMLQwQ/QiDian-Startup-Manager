
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()

# 1) window sizes + autoscale
s = s.replace("            ClientSize = new Size(600, uninstallMode ? 350 : 472);",
"""            ClientSize = new Size(600, uninstallMode ? 316 : 456);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);""")

# 2) status / bar vertical anchors
s = s.replace("                statusY = 324;", "                statusY = 300;")
s = s.replace("                statusY = 196;", "                statusY = 152;")
s = s.replace("_bar = new Bar { Location = new Point(PadX, statusY + 24), Width = ContentW, Visible = false };",
              "_bar = new Bar { Location = new Point(PadX, statusY + 26), Width = ContentW, Visible = false };")

# 3) hide form controls while working
s = s.replace("""        void Report(int pct, string text)
        {""",
"""        void HideForProgress()
        {
            if (_hint != null) _hint.Visible = false;
            if (_desktop != null) _desktop.Visible = false;
            if (_startMenu != null) _startMenu.Visible = false;
            if (_autostart != null) _autostart.Visible = false;
            if (_purge != null) _purge.Visible = false;
            _status.Visible = true;
        }

        public void DebugProgress()
        {
            HideForProgress();
            _status.Text = "正在创建快捷方式…";
            _bar.Visible = true;
            _bar.Value = 66;
        }

        void Report(int pct, string text)
        {""")

s = s.replace("""            _ok.Enabled = false;
            _cancel.Text = "请稍候…";""",
"""            HideForProgress();
            _ok.Enabled = false;
            _cancel.Text = "请稍候…";""")

io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("layout tightened")

# 4) shot hook for progress state
P2 = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s2 = io.open(P2, encoding="utf-8").read()
s2 = s2.replace("""                using (SetupForm f = new SetupForm(uninstall, dir))
                {
                    f.Show();
                    Application.DoEvents();""",
"""                using (SetupForm f = new SetupForm(uninstall, dir))
                {
                    f.Show();
                    bool demo = false;
                    foreach (string a in args) if (a.Equals("--progress", StringComparison.OrdinalIgnoreCase)) demo = true;
                    if (demo) f.DebugProgress();
                    Application.DoEvents();""")
io.open(P2, "w", encoding="utf-8", newline="\n").write(s2)
print("shot hook", "--progress" in s2)
