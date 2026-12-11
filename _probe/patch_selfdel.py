
import io
P = r"H:\Core\自启动管理器\src\Setup\Installer.cs"
s = io.open(P, encoding="utf-8").read()
old = """                File.WriteAllText(tmp, "@echo off\\r\\nping -n 2 127.0.0.1 >nul\\r\\ndel /f /q \\"" + self + "\\"\\r\\nrmdir \\"" + root + "\\" 2>nul\\r\\ndel /f /q \\"%~f0\\"\\r\\n");
                Process.Start(new ProcessStartInfo(tmp) { WindowStyle = ProcessWindowStyle.Hidden, CreateNoWindow = true, UseShellExecute = true });"""
new = """                File.WriteAllText(tmp, "@echo off\\r\\ntimeout /t 2 /nobreak >nul 2>&1\\r\\nping -n 2 127.0.0.1 >nul\\r\\ndel /f /q \\"" + self + "\\"\\r\\nrmdir \\"" + root + "\\" 2>nul\\r\\ndel /f /q \\"%~f0\\"\\r\\n");
                Process.Start(new ProcessStartInfo("cmd.exe", "/c \\"" + tmp + "\\"") { WindowStyle = ProcessWindowStyle.Hidden, CreateNoWindow = true, UseShellExecute = false });"""
assert old in s, "pattern not found"
s = s.replace(old, new)
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("patched self-delete")
