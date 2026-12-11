
import io
P = r"H:\Core\自启动管理器\src\UI\Shell.cs"
s = io.open(P, encoding="utf-8").read()

# 1) InitSettingsPage: add toggle
old = '''            Chk("SetHosted", HostedSource.IsSelfRegistered(), v =>'''
new = '''            Chk("SetAdminStart", Settings.Current.AdminAutostart && SelfStart.IsTaskInstalled(), v => ToggleAdminStart(v));
            Chk("SetHosted", HostedSource.IsSelfRegistered(), v =>'''
assert old in s
s = s.replace(old, new, 1)

# 2) SyncSettingsPage
old2 = '''            SetChk("SetHosted", HostedSource.IsSelfRegistered());'''
new2 = '''            SetChk("SetHosted", HostedSource.IsSelfRegistered());
            SetChk("SetAdminStart", SelfStart.IsTaskInstalled());'''
assert old2 in s
s = s.replace(old2, new2, 1)

# 3) methods before SwitchLanguage
old3 = '''        void SwitchLanguage(int idx)'''
new3 = '''        void ToggleAdminStart(bool on)
        {
            bool current = SelfStart.IsTaskInstalled();
            if (on == current) { SetChk("SetAdminStart", current); return; }

            if (!OsInfo.IsAdmin)
            {
                SetStatus(I18n.T("正在请求管理员权限…"));
                if (!App.RelaunchElevated("--admin-task=" + (on ? "on" : "off")))
                {
                    SetChk("SetAdminStart", current);
                    SetStatus(I18n.T("已取消提权（仍以普通权限运行）"));
                    return;
                }
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
                t.Tick += (s2, e2) =>
                {
                    t.Stop();
                    bool now = SelfStart.IsTaskInstalled();
                    Settings.Current.AdminAutostart = now;
                    Settings.Current.Save();
                    SetChk("SetAdminStart", now);
                    RefreshAdminCard();
                    SetStatus(now ? I18n.T("已启用管理员常驻") : I18n.T("已关闭管理员常驻"));
                };
                t.Start();
                return;
            }

            bool ok = on ? SelfStart.CreateTask() : SelfStart.DeleteTask();
            Settings.Current.AdminAutostart = ok && on;
            Settings.Current.Save();
            SetChk("SetAdminStart", SelfStart.IsTaskInstalled());
            RefreshAdminCard();
            SetStatus(ok ? (on ? I18n.T("已启用管理员常驻") : I18n.T("已关闭管理员常驻"))
                         : I18n.T("无法创建管理员启动任务，请确认当前账户属于管理员组。"));
        }

        void RefreshAdminCard()
        {
            var title = Find<TextBlock>("AdminTitle");
            var hint = Find<TextBlock>("AdminHint");
            var dot = Find<Ellipse>("AdminDot");
            if (title == null) return;
            bool task = SelfStart.IsTaskInstalled();
            if (OsInfo.IsAdmin)
            {
                title.Text = I18n.T("管理员权限");
                if (hint != null) hint.Text = task ? I18n.T("管理员常驻已启用") : I18n.T("全部来源均可读写");
                if (dot != null) dot.Fill = Theme.Success;
            }
            else
            {
                title.Text = I18n.T("普通权限");
                if (hint != null) hint.Text = task ? I18n.T("管理员常驻已启用") : I18n.T("点击以管理员身份重启");
                if (dot != null) dot.Fill = task ? Theme.Success : Theme.Warning;
            }
        }

        void SwitchLanguage(int idx)'''
assert old3 in s
s = s.replace(old3, new3, 1)
io.open(P, "w", encoding="utf-8", newline="\n").write(s)

# ---- I18n ----
P = r"H:\Core\自启动管理器\src\Core\I18n.cs"
t = io.open(P, encoding="utf-8").read()
entries = [
 ("以管理员身份常驻", "Always run as administrator", "管理者として常駐", "관리자 권한으로 상주", "Постоянный запуск от администратора"),
 ("创建登录计划任务，随系统静默提权启动；需要管理员账户，开启时会请求一次 UAC",
  "Creates a logon task that starts elevated and silently; needs an admin account and one UAC prompt when enabling",
  "ログオン時に管理者として静かに起動するタスクを作成します（管理者アカウントが必要、有効化時に UAC を 1 回確認）",
  "로그온 시 관리자 권한으로 조용히 시작하는 작업을 만듭니다(관리자 계정 필요, 켤 때 UAC 1회)",
  "Создаёт задачу входа с повышенными правами (нужен администратор; при включении один запрос UAC)"),
 ("正在请求管理员权限…", "Requesting administrator rights…", "管理者権限を要求しています…", "관리자 권한을 요청하는 중…", "Запрос прав администратора…"),
 ("已取消提权（仍以普通权限运行）", "Elevation cancelled — still running as standard user", "昇格をキャンセルしました（標準権限のまま）", "권한 상승을 취소했습니다(일반 권한 유지)", "Повышение отменено — работа от обычного пользователя"),
 ("已启用管理员常驻", "Administrator autostart enabled", "管理者常駐を有効にしました", "관리자 상주를 켰습니다", "Автозапуск от администратора включён"),
 ("已关闭管理员常驻", "Administrator autostart disabled", "管理者常駐を無効にしました", "관리자 상주를 껐습니다", "Автозапуск от администратора выключен"),
 ("管理员常驻已启用", "Administrator autostart is on", "管理者常駐は有効です", "관리자 상주가 켜져 있습니다", "Автозапуск от администратора включён"),
 ("无法创建管理员启动任务，请确认当前账户属于管理员组。",
  "Cannot create the elevated logon task — make sure this account belongs to the Administrators group.",
  "管理者タスクを作成できません。このアカウントが Administrators グループに属しているか確認してください。",
  "관리자 작업을 만들 수 없습니다. 이 계정이 Administrators 그룹인지 확인하세요.",
  "Не удалось создать задачу: убедитесь, что учётная запись входит в группу администраторов."),
]
def q(x): return '"' + x.replace('\\','\\\\').replace('"','\\"') + '"'
block = "".join("            A(%s);\n" % ", ".join(q(x) for x in e) for e in entries)
i = t.rindex("        }\n")   # last brace of ctor
# insert before the closing of static ctor: find the line with the final table entry
marker = '        }\n    }\n}'
j = t.index(marker)
t = t[:j] + block + t[j:]
io.open(P, "w", encoding="utf-8", newline="\n").write(t)
print("i18n added:", t.count("以管理员身份常驻"))
