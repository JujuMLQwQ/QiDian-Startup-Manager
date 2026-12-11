using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace QiDian
{
    /// <summary>
    /// 第五类来源：开机自动启动的 Windows 服务。
    ///
    /// 兼容性：全程直接读写 HKLM\SYSTEM\CurrentControlSet\Services\&lt;name&gt; 下的注册表值，
    /// 不用 System.ServiceProcess.ServiceController —— 它的 StartType 属性是 .NET Framework 4.6.1
    /// 才新增的，而启点承诺 Windows 7 SP1 + .NET 4.x；这样 build.sh 也无需增加程序集引用。
    /// Start: 2=自动 3=手动(demand) 4=禁用；Type 的 0x10/0x20 才是 Win32 服务，驱动一律排除。
    ///
    /// 安全边界：只把「自动」改成「手动」（服务不会被删除，系统仍可按需拉起，下次开机不再自启），
    /// 关键系统服务白名单在主程序、Shell.Toggle 与提权代理三处各拦一次，且禁用前必须二次确认。
    /// </summary>
    public static class ServiceSource
    {
        public const string ServicesKey = @"SYSTEM\CurrentControlSet\Services";

        /// <summary>
        /// 停掉会拖垮系统、断网、无法登录或关掉安全中心的关键服务。宁可多锁，也不冒停错服务的风险。
        /// 命中即 Locked（界面禁停），SetEnabled 与提权代理里再各校验一次，防止主进程被绕过。
        /// 这份名单只限制「在启点里停用」，不影响显示，也不影响用户用系统自带的服务管理器操作。
        /// </summary>
        static readonly HashSet<string> Critical = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "RpcSs", "DcomLaunch", "PlugPlay", "Power", "EventLog", "EventSystem", "Winmgmt",
            "LanmanWorkstation", "LanmanServer", "SamSs", "Netlogon", "LSM", "LsmSvc",
            "NlaSvc", "Dnscache", "Dhcp", "nsiproxy", "iphlpsvc", "Wcmsvc", "WlanSvc", "WwanSvc",
            "BFE", "MpsSvc", "SharedAccess", "WinDefend", "wscsvc", "SecurityHealthService",
            "Schedule", "ProfSvc", "UserManager", "Themes", "Audiosrv", "AudioEndpointBuilder",
            "CryptSvc", "SENS", "ShellHWDetection", "TermService", "gpsvc", "seclogon",
            "KeyIso", "VaultSvc", "TrustedInstaller", "AppXSvc", "ClipSVC", "StateRepository",
            "CoreMessagingRegistrar", "DeviceAssociationService", "TimeBrokerSvc", "SystemEventsBroker"
        };

        public static bool IsCritical(string name)
        {
            return !string.IsNullOrEmpty(name) && Critical.Contains(name);
        }

        /// <summary>服务键名合法性：只允许字母数字与 _ - . 空格，挡住路径穿越与命令注入。</summary>
        public static bool ValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 256) return false;
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' || c == ' ') continue;
                return false;
            }
            return true;
        }

        // ───────────────── 被启点改过的服务（独立状态文件，不进 settings.json） ─────────────────
        // v1.12.1 的教训：settings.json 被主窗口、托盘驻留、提权代理各自持有一份快照，
        // 谁后保存谁覆盖。服务状态单独放一个小文本文件，只在主进程 Toggle 路径里写。
        static readonly object _stateLock = new object();
        static string StateFile { get { return Path.Combine(AppPaths.DataDir, "services.txt"); } }

        static Dictionary<string, int> LoadState()
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(StateFile)) return d;
                foreach (string line in File.ReadAllLines(StateFile, Encoding.UTF8))
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    string[] p = line.Split('|');
                    int v;
                    if (p.Length >= 2 && ValidName(p[0]) && int.TryParse(p[1], out v)) d[p[0]] = v;
                }
            }
            catch { }
            return d;
        }

        static void SetState(string name, int originalStart, bool tracked)
        {
            lock (_stateLock)
            {
                try
                {
                    var d = LoadState();
                    if (tracked) d[name] = originalStart; else d.Remove(name);
                    var lines = new List<string>();
                    foreach (var kv in d) lines.Add(kv.Key + "|" + kv.Value);
                    File.WriteAllLines(StateFile, lines.ToArray(), new UTF8Encoding(false));
                }
                catch (Exception ex) { AppPaths.Log(ex, "记录服务启动类型"); }
            }
        }

        // ───────────────── 只读扫描 ─────────────────

        public static List<StartupEntry> Scan()
        {
            var list = new List<StartupEntry>();
            var tracked = LoadState();
            try
            {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var services = root.OpenSubKey(ServicesKey, false))
                {
                    if (services == null) return list;
                    foreach (string name in services.GetSubKeyNames())
                    {
                        if (!ValidName(name)) continue;
                        try
                        {
                            using (var k = services.OpenSubKey(name, false))
                            {
                                if (k == null) continue;
                                int start = ReadDword(k, "Start", -1);
                                bool ours = tracked.ContainsKey(name);
                                // 只收「自动启动」的服务，以及被启点改成手动、仍需要显示在列表里供恢复的
                                if (start != 2 && !(start == 3 && ours)) continue;
                                int type = ReadDword(k, "Type", 0x10);
                                if ((type & 0x30) == 0 || (type & 0x0F) != 0) continue; // 驱动 / 文件系统驱动

                                string display = k.GetValue("DisplayName", null) as string;
                                // "@%SystemRoot%\system32\xxx.dll,-100" 是间接字符串，直接显示很难看
                                if (string.IsNullOrEmpty(display) || display[0] == '@') display = name;
                                string command = CleanImage(k.GetValue("ImagePath", null) as string);
                                bool delayed = ReadDword(k, "DelayedAutoStart", 0) == 1;

                                list.Add(new StartupEntry
                                {
                                    Id = "svc|" + name,
                                    Name = display,
                                    Command = command,
                                    Location = @"HKLM\" + ServicesKey + @"\" + name,
                                    Kind = SourceKind.Service,
                                    Scope = "系统",
                                    NeedsAdmin = true,
                                    ItemPath = name,
                                    WorkDir = "",
                                    Disabled = (start == 3 && ours),
                                    Locked = IsCritical(name),
                                    TaskTrigger = delayed ? "延迟自动启动" : null
                                });
                            }
                        }
                        // 个别服务键（多为第三方安全/虚拟化产品）ACL 拒绝读取，属预期情况：
                        // 跳过即可，不要写成 [EX] 未处理异常，也不带堆栈刷屏。
                        catch (Exception ex) { AppPaths.Log("跳过不可读的服务键 " + name + "：" + ex.Message); }
                    }
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "ServiceSource.Scan"); }
            return list;
        }

        static int ReadDword(RegistryKey k, string name, int def)
        {
            try
            {
                object v = k.GetValue(name, null);
                if (v is int) return (int)v;
                if (v == null) return def;
                return Convert.ToInt32(v);
            }
            catch { return def; }
        }

        /// <summary>ImagePath 常见 \??\C:\... 前缀与 %SystemRoot% 变量，先清干净再交给 Cmd 解析。</summary>
        static string CleanImage(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Trim();
            if (s.StartsWith("\\??\\", StringComparison.OrdinalIgnoreCase)) s = s.Substring(4);
            try { s = Environment.ExpandEnvironmentVariables(s); } catch { }
            return s.Trim();
        }

        // ───────────────── 启停（写） ─────────────────

        /// <summary>启用=恢复自动(2)，禁用=改为手动(3)。关键服务直接拒绝，绝不删除服务。</summary>
        public static bool SetEnabled(StartupEntry e, bool enable)
        {
            string name = e == null ? "" : e.ItemPath;
            if (!ValidName(name) || IsCritical(name))
            {
                AppPaths.Log("拒绝调整关键或非法服务：" + name);
                return false;
            }
            var a = new Dictionary<string, object>();
            a["name"] = name;
            a["start"] = enable ? 2 : 3;
            bool ok;
            if (Priv.CanLocal) ok = ApplySet(a);
            else
            {
                string err;
                ok = Priv.ExecBool("svc.start", a, out err);
                if (err != null) AppPaths.Log("调整服务启动类型失败：" + err);
            }
            if (ok) SetState(name, 2, !enable);
            return ok;
        }

        /// <summary>真正写注册表的实现：本地调用与提权代理共用，代理侧同样过白名单与名称校验。</summary>
        internal static bool ApplySet(Dictionary<string, object> a)
        {
            string name = Priv.Str(a, "name", "");
            int start = Priv.Int(a, "start", -1);
            if (!ValidName(name) || IsCritical(name)) return false;
            if (start != 2 && start != 3) return false;   // 只许自动 / 手动，不许设成禁用或删除
            try
            {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = root.OpenSubKey(ServicesKey + "\\" + name, true))
                {
                    if (k == null) return false;
                    k.SetValue("Start", start, RegistryValueKind.DWord);
                }
                AppPaths.Log("服务启动类型 " + name + " → " + (start == 2 ? "自动" : "手动"));
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "ServiceSource.ApplySet"); return false; }
        }
    }
}
