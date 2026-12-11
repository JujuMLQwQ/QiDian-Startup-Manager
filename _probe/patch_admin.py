
import io, re

# ---- Settings.cs ----
P = r"H:\Core\自启动管理器\src\Core\Settings.cs"
s = io.open(P, encoding="utf-8").read()
if "AdminAutostart" not in s:
    s = s.replace("    public bool Animate = true;",
                  "    public bool Animate = true;\n    public bool AdminAutostart;          // 以管理员身份常驻（登录计划任务）")
io.open(P, "w", encoding="utf-8", newline="\n").write(s)

# ---- Program.cs ----
P = r"H:\Core\自启动管理器\src\Program.cs"
s = io.open(P, encoding="utf-8").read()
s = s.replace('public const string Version = "1.2.1";', 'public const string Version = "1.2.2";')
anchor = '''            if (Has(args, "--selftest"))'''
admin = '''            if (Has(args, "--admin-task"))
            {
                bool on = Value(args, "--admin-task") != "off";
                bool ok;
                try { ok = on ? SelfStart.CreateTask() : SelfStart.DeleteTask(); }
                catch (Exception ex) { AppPaths.Log(ex, "管理员自启任务"); ok = false; }
                try
                {
                    Settings.Current.AdminAutostart = ok && on;
                    Settings.Current.Save();
                }
                catch (Exception ex) { AppPaths.Log(ex, "写入管理员自启设置"); }
                if (!ok)
                    MessageBox.Show(I18n.T("无法创建管理员启动任务，请确认当前账户属于管理员组。"),
                        "QiDian", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
'''
assert anchor in s
s = s.replace(anchor, admin + anchor, 1)

relaunch = '''        /// <summary>以管理员身份重新拉起自己；成功返回 true（调用方随后退出当前实例）。</summary>
        public static bool RelaunchElevated(string extraArgs)
        {
            try
            {
                var psi = new ProcessStartInfo(AppPaths.ExePath);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WorkingDirectory = AppPaths.ExeDir;
                if (!string.IsNullOrEmpty(extraArgs)) psi.Arguments = extraArgs;
                Process.Start(psi);
                AppPaths.Log("提权启动 " + extraArgs);
                return true;
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode != 1223) AppPaths.Log(ex, "提权启动");
                return false;
            }
            catch (Exception ex) { AppPaths.Log(ex, "提权启动"); return false; }
        }

        /// <summary>改语言后原地重启（释放单实例锁再拉起新进程）。</summary>'''
s = s.replace('''        /// <summary>改语言后原地重启（释放单实例锁再拉起新进程）。</summary>''', relaunch, 1)
io.open(P, "w", encoding="utf-8", newline="\n").write(s)

# ---- Shell.cs ----
P = r"H:\Core\自启动管理器\src\UI\Shell.cs"
s = io.open(P, encoding="utf-8").read()
old = '''        void RelaunchAsAdmin()
        {
            try
            {
                var psi = new ProcessStartInfo(AppPaths.ExePath);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                _win.Close();
            }
            catch (Exception ex) { ShowMessage(I18n.T("无法以管理员身份启动"), ex.Message, true); }
        }'''
new = '''        void RelaunchAsAdmin()
        {
            SetStatus(I18n.T("正在请求管理员权限…"));
            if (App.RelaunchElevated(null)) App.Quit();
            else SetStatus(I18n.T("已取消提权（仍以普通权限运行）"));
        }'''
assert old in s
s = s.replace(old, new)
io.open(P, "w", encoding="utf-8", newline="\n").write(s)

# ---- MainWindow.xaml: 设置页加「以管理员身份常驻」 ----
P = r"H:\Core\自启动管理器\src\UI\MainWindow.xaml"
s = io.open(P, encoding="utf-8").read()
old = '''                    <CheckBox x:Name="SetSelfStart" Grid.Column="1" Style="{StaticResource Switch}" VerticalAlignment="Center" Margin="12,0,0,0"/>
                  </Grid>'''
new = '''                    <CheckBox x:Name="SetSelfStart" Grid.Column="1" Style="{StaticResource Switch}" VerticalAlignment="Center" Margin="12,0,0,0"/>
                  </Grid>
                  <Grid Margin="0,0,0,14">
                    <Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
                    <StackPanel>
                      <TextBlock Text="以管理员身份常驻" FontSize="13" Foreground="{DynamicResource TextBrush}"/>
                      <TextBlock Text="创建登录计划任务，随系统静默提权启动；需要管理员账户，开启时会请求一次 UAC" FontSize="11" Foreground="{DynamicResource MutedBrush}" Margin="0,3,0,0" TextWrapping="Wrap"/>
                    </StackPanel>
                    <CheckBox x:Name="SetAdminStart" Grid.Column="1" Style="{StaticResource Switch}" VerticalAlignment="Center" Margin="12,0,0,0"/>
                  </Grid>'''
assert old in s
s = s.replace(old, new, 1)
io.open(P, "w", encoding="utf-8", newline="\n").write(s)
print("patched core + xaml")
