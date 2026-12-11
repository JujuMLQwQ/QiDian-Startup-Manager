
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()
s = s.replace("""            base.OnLayout(e);
            int h = Box.PreferredHeight;""",
"""            base.OnLayout(e);
            if (Box == null) return;
            int h = Box.PreferredHeight;""")
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("guard", "if (Box == null) return;" in s)
