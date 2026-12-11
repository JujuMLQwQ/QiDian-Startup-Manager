
import io
P = r"H:\Core\自启动管理器\_probe\pack.ps1"
s = io.open(P, encoding="utf-8-sig").read()
s = s.replace("便携版-v1.2.0.zip", "便携版-v1.2.1.zip")
io.open(P, "w", encoding="utf-8-sig", newline="\r\n").write(s)
print("zip name updated")
