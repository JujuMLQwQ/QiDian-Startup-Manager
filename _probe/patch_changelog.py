
import io
SH = r"H:\Core\自启动管理器\src\UI\Shell.cs"
I  = r"H:\Core\自启动管理器\src\Core\I18n.cs"

s = io.open(SH, encoding="utf-8").read()
old = '                AddBullet(chg, I18n.T("v1.2.0 · 设置与关于改为内嵌页面，修复更多菜单定位与列表底部留白"));'
new = '                AddBullet(chg, I18n.T("v1.2.1 · 安装器界面重排，内容统一 32px 边距，卸载页不再裁切"));\n' + old
assert old in s
s = s.replace(old, new, 1)
io.open(SH, "w", encoding="utf-8", newline="\n").write(s)

t = io.open(I, encoding="utf-8").read()
anchor = '        A("ⓘ  关于",'
i = t.index(anchor)
entry = (
'        A("v1.2.1 · 安装器界面重排，内容统一 32px 边距，卸载页不再裁切",\n'
'            "v1.2.1 · Installer layout rebuilt: uniform 32px margins, the uninstall page no longer clips",\n'
'            "v1.2.1 · インストーラーのレイアウトを再構築。余白を 32px に統一し、アンインストール画面の見切れを解消",\n'
'            "v1.2.1 · 설치 프로그램 레이아웃 재구성: 여백을 32px로 통일하고 제거 화면의 잘림을 수정",\n'
'            "v1.2.1 · Переработан интерфейс установщика: единые отступы 32 px, экран удаления больше не обрезается"),\n'
)
t = t[:i] + entry + t[i:]
io.open(I, "w", encoding="utf-8", newline="\n").write(t)
print("shell:", "v1.2.1 ·" in s, "| i18n:", t.count("v1.2.1 ·"))
