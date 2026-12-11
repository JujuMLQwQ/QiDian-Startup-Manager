using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QiDian
{
    /// <summary>让启点自己随 Windows 登录启动（--minimized 静默驻留托盘）。</summary>
    public static class SelfStart
    {
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string ValueName = "QiDianStartupManager";
        public const string TaskName = "QiDian Startup Manager";

        /// <summary>普通的登录自启（HKCU Run 键）。</summary>
        public static bool IsEnabled()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k == null) return false;
                    var v = k.GetValue(ValueName) as string;
                    return !string.IsNullOrEmpty(v);
                }
            }
            catch { return false; }
        }

        /// <summary>自启参数：按「开机后隐藏到托盘」决定是否带 --minimized。</summary>
        public static string Args
        {
            get { return Settings.Current.AutoStartHidden ? "--minimized" : ""; }
        }

        public static bool SetEnabled(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return false;
                    if (on) k.SetValue(ValueName, ("\"" + AppPaths.ExePath + "\" " + Args).TrimEnd());
                    else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName, false);
                }
                AppPaths.Log("自启动 " + (on ? "开启" : "关闭"));
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "自启动"); return false; }
        }

        // ── 计划任务：登录时以最高权限启动（管理员账户下静默提权，不弹 UAC） ──

        public static bool IsTaskInstalled()
        {
            string output;
            return Run("schtasks.exe", "/query /tn \"" + TaskName + "\"", out output) == 0;
        }

        /// <summary>计划任务固定带 --minimized：管理员常驻就是登录后静默进托盘。</summary>
        public const string TaskArgs = "--minimized";

        public static bool CreateTask()
        {
            string tr = "\"" + AppPaths.ExePath + "\" " + TaskArgs;
            string output;
            int code = Run("schtasks.exe",
                "/create /tn \"" + TaskName + "\" /tr \"" + tr + "\" /sc onlogon /rl HIGHEST /f", out output);
            if (code == 0)
            {
                SetEnabled(false);   // 计划任务已经负责自启，避免 Run 键重复拉起
                AppPaths.Log("管理员自启任务已创建");
            }
            else AppPaths.Log("创建管理员自启任务失败: " + output);
            return code == 0;
        }

        public static bool DeleteTask()
        {
            string output;
            int code = Run("schtasks.exe", "/delete /tn \"" + TaskName + "\" /f", out output);
            if (code != 0) AppPaths.Log("删除管理员自启任务失败: " + output);
            return code == 0;
        }

        /// <summary>读计划任务里的启动命令；任务不存在或读不到时返回 null。</summary>
        public static string TaskCommand()
        {
            string xml;
            if (Run("schtasks.exe", "/query /tn \"" + TaskName + "\" /xml", out xml) != 0) return null;
            int a = xml.IndexOf("<Command>", StringComparison.OrdinalIgnoreCase);
            if (a < 0) return null;
            int b = xml.IndexOf("</Command>", a, StringComparison.OrdinalIgnoreCase);
            if (b < a) return null;
            string v = xml.Substring(a + 9, b - a - 9).Trim();
            v = v.Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">")
                 .Replace("&quot;", "\"").Replace("&apos;", "'");
            return v.Length == 0 ? null : v;
        }

        /// <summary>任务里的启动命令是否就是当前这份 exe。</summary>
        public static bool TaskMatchesExe(string command)
        {
            if (string.IsNullOrEmpty(command)) return true;
            return string.Equals(command.Trim().Trim('"'), AppPaths.ExePath, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 任务指向的不是当前 exe（换过安装目录、装版与便携版互换）时重建任务。
        /// 重建要管理员，非管理员直接返回 false，由界面提示。
        /// </summary>
        public static bool EnsureTaskTarget()
        {
            if (!IsTaskInstalled()) return false;
            string cmd = TaskCommand();
            if (TaskMatchesExe(cmd)) return false;
            if (!OsInfo.IsAdmin) return false;
            bool ok = CreateTask();
            AppPaths.Log((ok ? "管理员自启任务已改指向 " : "管理员自启任务改指向失败 ") + AppPaths.ExePath + "（原为 " + cmd + "）");
            return ok;
        }

        static int Run(string exe, string args, out string output)
        {
            output = "";
            try
            {
                var psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                try { psi.StandardOutputEncoding = System.Text.Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
                catch { }
                try { psi.StandardErrorEncoding = psi.StandardOutputEncoding; } catch { }
                using (var p = Process.Start(psi))
                {
                    string so = p.StandardOutput.ReadToEnd();
                    string se = p.StandardError.ReadToEnd();
                    p.WaitForExit(15000);
                    output = (so + " " + se).Trim();
                    return p.HasExited ? p.ExitCode : -1;
                }
            }
            catch (Exception ex) { output = ex.Message; return -1; }
        }
    }
}
