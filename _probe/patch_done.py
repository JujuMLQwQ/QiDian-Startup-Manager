
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()
a = s.index("        void ShowDone()")
b = s.index("        void Launch()")
NEW = '''        void ShowDone()
        {
            _installed = true;

            if (_desktop != null) _desktop.Visible = false;
            if (_startMenu != null) _startMenu.Visible = false;
            if (_autostart != null) _autostart.Visible = false;
            if (_hint != null) _hint.Visible = false;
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

'''
s = s[:a] + NEW + s[b:]
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("done page rewritten")
