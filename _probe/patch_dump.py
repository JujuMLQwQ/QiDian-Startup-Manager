
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()

s = s.replace("""        public void DebugProgress()""",
"""        public string DumpLayout()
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

        public void DebugProgress()""")

s = s.replace("""                    if (demo) f.DebugProgress();""",
"""                    if (demo) f.DebugProgress();
                    string dump = null;
                    foreach (string a in args) if (a.StartsWith("--dump=", StringComparison.OrdinalIgnoreCase)) dump = a.Substring(7).Trim('"');
                    if (dump != null) File.WriteAllText(dump, f.DumpLayout());""")
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("dump added")
