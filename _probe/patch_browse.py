
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()
s = s.replace("        readonly PathField _dir;", "        readonly PathField _dir;\n        FlatBtn _browse;")
s = s.replace('                FlatBtn browse = new FlatBtn("浏览…", false)', '                _browse = new FlatBtn("浏览…", false)')
s = s.replace("                browse.Click += delegate { Browse(); };", "                _browse.Click += delegate { Browse(); };")
s = s.replace("                _body.Controls.Add(browse);", "                _body.Controls.Add(_browse);")
s = s.replace("            if (_purge != null) _purge.Enabled = false;", "            if (_purge != null) _purge.Enabled = false;\n            if (_browse != null) { _browse.Visible = false; }")
s = s.replace("            if (_hint != null) _hint.Visible = false;\n            if (_dir != null && _installedExe != null)", "            if (_hint != null) _hint.Visible = false;\n            if (_browse != null) _browse.Visible = false;\n            if (_dir != null && _installedExe != null)")
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("browse field:", "_browse.Visible = false" in s, s.count("_browse"))
