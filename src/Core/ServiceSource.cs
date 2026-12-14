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
    /// 兼容性：配置读写走 HKLM\SYSTEM\CurrentControlSet\Services\&lt;name&gt;，运行时状态走
    /// advapi32 的 SCM 枚举（见 ServiceInfo.cs）。不用 System.ServiceProcess.ServiceController ——
    /// 它的 StartType 属性是 .NET Framework 4.6.1 才新增的，而启点承诺 Win7 SP1 + .NET 4.x，
    /// 这样 build.sh 也无需增加程序集引用。
    /// Start: 2=自动 3=手动(demand) 4=禁用；Type 的 0x10/0x20 才是 Win32 服务，驱动一律排除。
    ///
    /// 安全边界：只在 2↔3 之间切换启动类型（服务不会被删除，系统仍可按需拉起），
    /// 关键系统服务白名单在主程序、Shell.Toggle 与提权代理三处各拦一次，禁用前必须二次确认。
    /// 已禁用（Start=4）的服务只做只读展示，启点不把它改成自动，也不提供「设为禁用」。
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

        /// <summary>服务保护总开关开启时，关键服务一律锁；关闭后只保留 ValidName 能力边界。
        /// 仅主进程 UI 侧使用；提权代理从请求参数 unlocked 判定，不读自己的 Settings。</summary>
        public static bool Guarded(string name)
        {
            return Settings.Current.ServiceProtection && IsCritical(name);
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

        /// <summary>本轮扫描拿到的服务全貌快照，供详情页反向依赖与 C 层影响提示复用，不重复遍历注册表。</summary>
        public static Dictionary<string, ServiceDetail> LastSnapshot { get; private set; }

        /// <summary>
        /// 默认视图：开机自动启动的服务，加上被启点改成手动、仍需显示供恢复的。
        /// 设置页打开「显示全部服务」时改为全量视图；所有调用点（主扫描、首屏、导出）自动一致。
        /// </summary>
        public static List<StartupEntry> Scan()
        {
            bool all = false;
            try { all = Settings.Current.ShowAllServices; } catch { }
            return Scan(all);
        }

        /// <summary>
        /// includeAll=true 时把手动 / 触发启动 / 已禁用的 Win32 服务也纳入列表（只读展示），
        /// 便于专业用户看清系统全貌；已禁用服务会锁住，避免被误改成自动。
        /// 运行时状态、间接字符串、依赖与宿主由 ServiceInfo.Snapshot() 一次拿到。
        /// </summary>
        public static List<StartupEntry> Scan(bool includeAll)
        {
            var list = new List<StartupEntry>();
            var tracked = LoadState();
            Dictionary<string, ServiceDetail> info;
            try { info = ServiceInfo.Snapshot(); LastSnapshot = info; }
            catch (Exception ex) { AppPaths.Log(ex, "ServiceSource.Scan 读取服务信息"); return list; }

            foreach (var kv in info)
            {
                var d = kv.Value;
                if (d == null || !ValidName(d.Name)) continue;
                bool ours = tracked.ContainsKey(d.Name);
                // 默认只收「自动启动」+ 被启点改成手动的；全量视图收所有 Win32 服务
                if (!includeAll && d.StartType != 2 && !(d.StartType == 3 && ours)) continue;

                string display = string.IsNullOrEmpty(d.DisplayName) ? d.Name : d.DisplayName;
                bool disabled = d.StartType != 2;   // 启动项语义：不参与开机自启即为「已禁用」
                bool prot = Settings.Current.ServiceProtection;
                bool locked = prot && (IsCritical(d.Name) || (includeAll && d.StartType == 4));

                list.Add(new StartupEntry
                {
                    Id = "svc|" + d.Name,
                    Name = display,
                    Command = d.ImagePath,
                    Location = @"HKLM\" + ServicesKey + @"\" + d.Name,
                    Kind = SourceKind.Service,
                    Scope = "系统",
                    NeedsAdmin = true,
                    ItemPath = d.Name,
                    WorkDir = "",
                    Disabled = disabled,
                    Locked = locked,
                    Service = d
                });
            }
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

        // ───────────────── 启停（写） ─────────────────

        /// <summary>启用=恢复自动(2)，禁用=改为手动(3)。关键服务直接拒绝，绝不删除服务。</summary>
        public static bool SetEnabled(StartupEntry e, bool enable)
        {
            string name = e == null ? "" : e.ItemPath;
            if (!ValidName(name) || Guarded(name))
            {
                AppPaths.Log("拒绝调整受保护或非法服务：" + name);
                return false;
            }
            var a = new Dictionary<string, object>();
            a["name"] = name;
            a["start"] = enable ? 2 : 3;
            bool ok = Send(a);
            if (ok) SetState(name, 2, !enable);
            return ok;
        }

        /// <summary>只改 DelayedAutoStart（0/1），不动 Start；仅自动启动的服务可用。</summary>
        public static bool SetDelayed(StartupEntry e, bool delayed)
        {
            string name = e == null ? "" : e.ItemPath;
            if (!ValidName(name) || Guarded(name)) return false;
            var a = new Dictionary<string, object>();
            a["name"] = name;
            a["delayed"] = delayed ? 1 : 0;
            return Send(a);
        }

        static bool Send(Dictionary<string, object> a)
        {
            // 提权代理是独立进程，不能依赖它自己的 Settings；把开关状态随请求显式传过去。
            a["unlocked"] = Settings.Current.ServiceProtection ? 0 : 1;
            if (Priv.CanLocal) return ApplySet(a);
            string err;
            bool ok = Priv.ExecBool("svc.start", a, out err);
            if (err != null) AppPaths.Log("调整服务启动类型失败：" + err);
            return ok;
        }

        /// <summary>真正写注册表的实现：本地调用与提权代理共用，代理侧同样过白名单与名称校验。</summary>
        internal static bool ApplySet(Dictionary<string, object> a)
        {
            string name = Priv.Str(a, "name", "");
            int start = Priv.Int(a, "start", -1);
            int delayed = Priv.Int(a, "delayed", -1);
            int unlocked = Priv.Int(a, "unlocked", 0);
            if (!ValidName(name) || (unlocked == 0 && IsCritical(name))) return false;
            if (start != -1 && start != 2 && start != 3 && !(unlocked == 1 && start == 4)) return false;
            if (delayed != -1 && delayed != 0 && delayed != 1) return false;
            if (start == -1 && delayed == -1) return false;
            try
            {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = root.OpenSubKey(ServicesKey + "\\" + name, true))
                {
                    if (k == null) return false;
                    int cur = ReadDword(k, "Start", -1);
                    // 保护开启时，已禁用的服务只读展示；关闭保护后允许从 4 恢复
                    if (unlocked == 0 && cur != 2 && cur != 3) return false;
                    if (cur < 2 || cur > 4) return false;
                    if (start >= 0) k.SetValue("Start", start, RegistryValueKind.DWord);
                    if (delayed >= 0) k.SetValue("DelayedAutoStart", delayed, RegistryValueKind.DWord);
                }
                string what = start == 2 ? "自动" : start == 3 ? "手动" : start == 4 ? "禁用" : "";
                if (delayed >= 0) what += (what.Length > 0 ? "，" : "") + (delayed == 1 ? "延迟启动开" : "延迟启动关");
                AppPaths.Log("服务启动类型 " + name + " → " + what);
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "ServiceSource.ApplySet"); return false; }
        }
    }
}
