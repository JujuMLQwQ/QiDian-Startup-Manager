
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()
s = s.replace("        void Launch(object sender, EventArgs e)", "        void Launch()")
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("fixed", "void Launch()" in s)
