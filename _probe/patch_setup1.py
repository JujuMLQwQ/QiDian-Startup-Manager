
# -*- coding: utf-8 -*-
import io, re, sys

P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
src = io.open(P, encoding="utf-8").read()
lines = src.split("\n")

def idx(pred, start=0):
    for i in range(start, len(lines)):
        if pred(lines[i].strip()):
            return i
    raise SystemExit("marker not found: " + repr(pred))

def replace_between(start_pred, end_pred, newtext, start_off=0, end_off=0):
    global lines
    a = idx(start_pred, start_off) + 0
    b = idx(end_pred, a + 1) + end_off
    lines[a:b] = newtext.split("\n")

# ---------- 1) ctor + fields ----------
CTOR = r'''        const int PadX = 32;
        const int ContentW = 536;

        readonly bool _uninstallMode;
        readonly PathField _dir;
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
            ClientSize = new Size(600, uninstallMode ? 350 : 472);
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

                FlatBtn browse = new FlatBtn("浏览…", false)
                {
                    Location = new Point(PadX + ContentW - 92, 122),
                    Width = 92,
                    Height = 34
                };
                browse.Click += delegate { Browse(); };
                _body.Controls.Add(browse);

                _desktop = new Toggle("创建桌面快捷方式", true) { Location = new Point(PadX, 176), Width = ContentW };
                _startMenu = new Toggle("创建开始菜单快捷方式（含卸载入口）", true) { Location = new Point(PadX, 206), Width = ContentW };
                _autostart = new Toggle("开机自动启动托管守护（推荐）", true) { Location = new Point(PadX, 236), Width = ContentW };
                _body.Controls.Add(_desktop);
                _body.Controls.Add(_startMenu);
                _body.Controls.Add(_autostart);

                _hint = new Label
                {
                    Text = "安装到当前用户目录，无需管理员权限；程序基于 .NET Framework 4.x，Windows 7 SP1 及以上系统自带，无需额外运行库。",
                    Font = T.F(8.5f), ForeColor = T.Muted, AutoSize = false,
                    Location = new Point(PadX, 278), Size = new Size(ContentW, 44), BackColor = T.Bg
                };
                _body.Controls.Add(_hint);
                statusY = 324;
            }
            else
            {
                _purge = new Toggle("同时删除配置、备份与隔离区数据", false) { Location = new Point(PadX, 106), Width = ContentW };
                _body.Controls.Add(_purge);
                _hint = new Label
                {
                    Text = "程序文件、快捷方式与开机启动项会被移除。勾选上一项会连同配置、备份与隔离区一并删除，之后无法再从启点还原被禁用的启动项。",
                    Font = T.F(8.5f), ForeColor = T.Muted, AutoSize = false,
                    Location = new Point(PadX, 146), Size = new Size(ContentW, 44), BackColor = T.Bg
                };
                _body.Controls.Add(_hint);
                statusY = 196;
            }

            _status = new Label
            {
                Text = "", Font = T.F(8.5f), ForeColor = T.Sub, AutoSize = false,
                Location = new Point(PadX, statusY), Size = new Size(ContentW, 18), BackColor = T.Bg
            };
            _bar = new Bar { Location = new Point(PadX, statusY + 24), Width = ContentW, Visible = false };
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
'''

replace_between(lambda s: s == "readonly bool _uninstallMode;",
                lambda s: s.startswith("void PlaceButtons()"), CTOR, end_off=-1)

# ---------- 2) PlaceButtons ----------
PB = r'''        void PlaceButtons()
        {
            int w = _footer.ClientSize.Width;
            int y = (_footer.ClientSize.Height - 36) / 2;
            _cancel.Location = new Point(w - PadX - 92, y);
            _ok.Location = new Point(w - PadX - 92 - 12 - 118, y);
        }
'''
replace_between(lambda s: s.startswith("void PlaceButtons()"),
                lambda s: s.startswith("void Browse()"), PB, end_off=-1)

# ---------- 3) ShowDone ----------
SD = r'''        void ShowDone()
        {
            _installed = true;
            _status.Text = "安装完成，可立即启动程序。";
            _bar.Visible = true;
            _bar.Value = 100;

            if (_desktop != null) _desktop.Visible = false;
            if (_startMenu != null) _startMenu.Visible = false;
            if (_autostart != null) _autostart.Visible = false;
            if (_pathLabel != null) _pathLabel.Visible = false;
            if (_hint != null) _hint.Visible = false;
            if (_dir != null) { _dir.Visible = true; _dir.Value = _installedExe; _dir.Box.ReadOnly = true; }

            _done.Text = "✔  " + Program.AppName + " 已安装";
            _done.Visible = true;

            _ok.Text = "立即运行";
            _ok.Enabled = true;
            _cancel.Text = "完成";
            _cancel.Enabled = true;
        }
'''
replace_between(lambda s: s.startswith("void ShowDone()"),
                lambda s: s.startswith("void Launch(object sender"), SD, end_off=-1)

# ---------- 4) dir text accessors ----------
src2 = "\n".join(lines)
src2 = src2.replace('string dir = _uninstallMode ? null : _dir.Text.Trim();',
                    'string dir = _uninstallMode ? null : _dir.Value.Trim();')
src2 = src2.replace('d.SelectedPath = _dir.Text;', 'd.SelectedPath = _dir.Value;')
src2 = src2.replace('if (d.ShowDialog(this) == DialogResult.OK) _dir.Text = d.SelectedPath;',
                    'if (d.ShowDialog(this) == DialogResult.OK) _dir.Value = d.SelectedPath;')

io.open(P, "w", encoding="utf-8", newline="\n").write(src2)
print("PATCH-CTOR-OK", len(src2))
