
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()
old = """                Text = "", Font = T.F(8.5f), ForeColor = T.Sub, AutoSize = false,
                Location = new Point(PadX, statusY), Size = new Size(ContentW, 18), BackColor = T.Bg
            };"""
new = """                Text = "", Font = T.F(8.5f), ForeColor = T.Sub, AutoSize = false,
                Location = new Point(PadX, statusY), Size = new Size(ContentW, 18), BackColor = T.Bg,
                Visible = false
            };"""
assert old in s
s = s.replace(old, new)
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("status hidden initially")
