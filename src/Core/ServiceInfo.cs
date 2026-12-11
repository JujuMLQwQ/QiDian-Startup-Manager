using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace QiDian
{
    /// <summary>
    /// 一条服务的「全貌」：启动配置（注册表）+ 运行时状态（SCM）+ 依赖与宿主。
    /// 只读数据结构，扫描时一次性填好，不参与 INotifyPropertyChanged 的多进程快照。
    /// </summary>
    public sealed class ServiceDetail
    {
        public string Name;              // 服务键名
        public string DisplayName;       // 已解析间接字符串的显示名
        public string Description;       // 已解析间接字符串的描述
        public string Account;           // ObjectName
        public string ImagePath;         // 清理后的 ImagePath
        public string ServiceDll;        // Parameters\ServiceDll（svchost 共享宿主的真实实现）
        public int StartType;            // Start: 2 自动 / 3 手动 / 4 禁用
        public bool Delayed;             // DelayedAutoStart
        public bool TriggerStart;        // 有 TriggerInfo 子键
        public int TriggerCount;
        public bool HasFailureActions;
        public string[] Depends;         // DependOnService
        public string[] DependGroups;    // DependOnGroup
        public int State;                // SERVICE_STATUS.dwCurrentState
        public int Pid;                  // SERVICE_STATUS_PROCESS.dwProcessId
        public bool StateKnown;          // SCM 是否枚举到（权限不足或驱动为 false）

        public string StateText
        {
            get
            {
                switch (State)
                {
                    case 1: return I18n.T("已停止");
                    case 2: return I18n.T("正在启动");
                    case 3: return I18n.T("正在停止");
                    case 4: return I18n.T("运行中");
                    case 5: return I18n.T("正在继续");
                    case 6: return I18n.T("正在暂停");
                    case 7: return I18n.T("已暂停");
                    default: return I18n.T("状态未知");
                }
            }
        }

        public System.Windows.Media.Brush StateBrush
        {
            get
            {
                switch (State)
                {
                    case 4: return Theme.Success;
                    case 2: case 3: case 5: case 6: return Theme.Warning;
                    case 1: case 7: return Theme.TextMuted;
                    default: return Theme.TextMuted;
                }
            }
        }

        public string StartupTypeText
        {
            get
            {
                if (StartType == 2) return Delayed ? I18n.T("自动（延迟启动）") : I18n.T("自动");
                if (StartType == 3) return TriggerStart ? I18n.T("手动（触发启动）") : I18n.T("手动");
                if (StartType == 4) return I18n.T("已禁用服务");
                return I18n.T("状态未知");
            }
        }

        public string PidText { get { return Pid > 0 ? Pid.ToString() : "—"; } }
        public string AccountText { get { return string.IsNullOrEmpty(Account) ? "—" : Account; } }
        public string DllText { get { return string.IsNullOrEmpty(ServiceDll) ? "—" : ServiceDll; } }
        public string DependsText
        {
            get { return Depends == null || Depends.Length == 0 ? "—" : string.Join("、", Depends); }
        }
        public string GroupsText
        {
            get { return DependGroups == null || DependGroups.Length == 0 ? "—" : string.Join("、", DependGroups); }
        }
        public string TriggerText
        {
            get { return TriggerCount > 0 ? TriggerCount + " " + I18n.T("个触发器") : "—"; }
        }
        public string FailureText
        {
            get { return I18n.T(HasFailureActions ? "已配置" : "未配置"); }
        }
        /// <summary>是否参与开机自动启动（自动或延迟自动）。</summary>
        public bool AutoStart { get { return StartType == 2; } }
    }

    /// <summary>
    /// 服务信息只读层。
    ///
    /// 兼容性：不用 System.ServiceProcess.ServiceController（StartType 属性要 .NET 4.6.1+），
    /// 改用 advapi32.dll 的 OpenSCManager / EnumServicesStatusEx 拿运行时状态；
    /// 间接字符串（@%SystemRoot%\...\dll,-100）用 shlwapi.dll 的 SHLoadIndirectString 解析。
    /// 这些 API 自 Windows 7 SP1 起可用，build.sh 的 -r 引用列表无需改动。
    ///
    /// 只读：不打开可写句柄、不调用 StartService/ControlService；单键 ACL 拒绝读跳过并记 INFO，
    /// 不写成 [EX] 未处理异常（v1.14.0 的 VMAuthdService 教训）。
    /// </summary>
    public static class ServiceInfo
    {
        const int SC_MANAGER_CONNECT = 0x0001;
        const int SC_MANAGER_ENUMERATE_SERVICE = 0x0004;   // EnumServicesStatusEx 必需的只读枚举权
        const int SC_ENUM_PROCESS_INFO = 0;
        const int SERVICE_WIN32 = 0x00000030;
        const int SERVICE_STATE_ALL = 0x00000003;

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr OpenSCManager(string machine, string database, uint access);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool CloseServiceHandle(IntPtr h);

        [StructLayout(LayoutKind.Sequential)]
        struct SERVICE_STATUS_PROCESS
        {
            public int dwServiceType;
            public int dwCurrentState;
            public int dwControlsAccepted;
            public int dwWin32ExitCode;
            public int dwServiceSpecificExitCode;
            public int dwCheckPoint;
            public int dwWaitHint;
            public int dwProcessId;
            public int dwServiceFlags;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ENUM_SERVICE_STATUS_PROCESS
        {
            public IntPtr lpServiceName;
            public IntPtr lpDisplayName;
            public SERVICE_STATUS_PROCESS Status;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool EnumServicesStatusEx(IntPtr sc, int infoLevel, int serviceType, int serviceState,
            IntPtr buffer, int bufSize, out int bytesNeeded, out int servicesReturned,
            ref int resumeHandle, string groupName);

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SHLoadIndirectString")]
        static extern int SHLoadIndirectString(string source, StringBuilder output, uint cch, IntPtr reserved);

        /// <summary>解析 @dll,-id 形式的间接字符串；失败时原样返回，绝不抛异常。</summary>
        public static string Indirect(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Trim();
            if (s.Length == 0 || s[0] != '@') return s;
            try
            {
                var sb = new StringBuilder(1024);
                int hr = SHLoadIndirectString(s, sb, (uint)sb.Capacity, IntPtr.Zero);
                if (hr == 0)
                {
                    string got = sb.ToString().Trim();
                    if (got.Length > 0) return got;
                }
            }
            catch { }
            return "";
        }

        /// <summary>ImagePath 里 \??\ 前缀与环境变量的处理，与 ServiceSource 保持一致。</summary>
        public static string CleanImage(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Trim();
            if (s.StartsWith("\\??\\", StringComparison.OrdinalIgnoreCase)) s = s.Substring(4);
            try { s = Environment.ExpandEnvironmentVariables(s); } catch { }
            return s.Trim();
        }

        /// <summary>
        /// 纯函数：未加引号且含空格的 ImagePath（经典 Unquoted Service Path 风险形态）。
        /// 只判断形态，不判断权限；是否真的构成风险由 Enricher 结合签名与目录再定。
        /// </summary>
        public static bool HasUnquotedPathRisk(string imagePath)
        {
            if (string.IsNullOrEmpty(imagePath)) return false;
            string s = imagePath.Trim();
            if (s.StartsWith("\"")) return false;
            int i = s.ToLowerInvariant().IndexOf(".exe");
            if (i < 0) return false;
            return s.Substring(0, i + 4).IndexOf(' ') >= 0;
        }

        /// <summary>纯函数：路径是否落在系统受保护目录（Windows / Program Files），用于服务体检降噪。</summary>
        public static bool InSystemDir(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string s = path.ToLowerInvariant();
            try
            {
                string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                if (!string.IsNullOrEmpty(win) && s.StartsWith(win.ToLowerInvariant())) return true;
            }
            catch { }
            return s.Contains(@"\windows\") || s.Contains(@"\program files\") || s.Contains(@"\program files (x86)\");
        }

        /// <summary>纯函数：路径是否落在普通用户可写目录（用户目录 / ProgramData / 临时 / 下载）。</summary>
        public static bool InUserWritableDir(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string s = path.ToLowerInvariant();
            try
            {
                string app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string loc = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(app) && s.StartsWith(app.ToLowerInvariant())) return true;
                if (!string.IsNullOrEmpty(loc) && s.StartsWith(loc.ToLowerInvariant())) return true;
            }
            catch { }
            return s.Contains(@"\users\") || s.Contains(@"\programdata\")
                || s.Contains(@"\temp\") || s.Contains(@"\tmp\") || s.Contains(@"\downloads\");
        }

        /// <summary>
        /// 纯函数：反向依赖索引 —— 哪些服务依赖 name（含服务组名匹配）。
        /// 供 C 层停止服务前列出「会受影响的其它服务」。
        /// </summary>
        public static string[] ReverseDepends(string name, Dictionary<string, ServiceDetail> map)
        {
            var hit = new List<string>();
            if (string.IsNullOrEmpty(name) || map == null) return hit.ToArray();
            foreach (var kv in map)
            {
                if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)) continue;
                var d = kv.Value;
                if (d == null) continue;
                if (!ServiceSource.ValidName(kv.Key)) continue;
                bool yes = false;
                if (d.Depends != null)
                {
                    foreach (string x in d.Depends)
                        if (string.Equals(x, name, StringComparison.OrdinalIgnoreCase)) { yes = true; break; }
                }
                if (yes) { hit.Add(kv.Key); continue; }
                if (d.DependGroups != null && d.DependGroups.Length > 0)
                {
                    foreach (string g in d.DependGroups)
                        if (g == "*") { hit.Add(kv.Key); break; }
                }
            }
            hit.Sort(StringComparer.CurrentCultureIgnoreCase);
            return hit.ToArray();
        }

        /// <summary>
        /// 一次性拿全量服务信息：SCM 运行时状态 + 注册表全貌，按服务名索引。
        /// 失败时返回已拿到的部分，绝不让扫描中断。
        /// </summary>
        public static Dictionary<string, ServiceDetail> Snapshot()
        {
            var map = new Dictionary<string, ServiceDetail>(StringComparer.OrdinalIgnoreCase);
            var states = ReadScmStates();
            try
            {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var services = root.OpenSubKey(ServiceSource.ServicesKey, false))
                {
                    if (services == null) return map;
                    foreach (string name in services.GetSubKeyNames())
                    {
                        if (!ServiceSource.ValidName(name)) continue;
                        try
                        {
                            using (var k = services.OpenSubKey(name, false))
                            {
                                if (k == null) continue;
                                int type = Dword(k, "Type", 0x10);
                                if ((type & 0x30) == 0 || (type & 0x0F) != 0) continue; // 驱动 / 文件系统驱动
                                var d = new ServiceDetail();
                                d.Name = name;
                                d.StartType = Dword(k, "Start", -1);
                                d.Delayed = Dword(k, "DelayedAutoStart", 0) == 1 && d.StartType == 2;
                                string disp = k.GetValue("DisplayName", null) as string;
                                d.DisplayName = Resolve(disp, name);
                                string desc = k.GetValue("Description", null) as string;
                                d.Description = Resolve(desc, "");
                                d.Account = k.GetValue("ObjectName", null) as string;
                                d.ImagePath = CleanImage(k.GetValue("ImagePath", null) as string);
                                d.Depends = k.GetValue("DependOnService", null) as string[];
                                d.DependGroups = k.GetValue("DependOnGroup", null) as string[];
                                d.HasFailureActions = k.GetValue("FailureActions", null) != null;
                                try
                                {
                                    using (var p = k.OpenSubKey("Parameters", false))
                                        if (p != null) d.ServiceDll = CleanImage(p.GetValue("ServiceDll", null) as string);
                                }
                                catch { }
                                try
                                {
                                    string[] subs = k.GetSubKeyNames();
                                    foreach (string s in subs)
                                        if (string.Equals(s, "TriggerInfo", StringComparison.OrdinalIgnoreCase))
                                        { d.TriggerStart = true; break; }
                                    if (d.TriggerStart)
                                    {
                                        using (var ti = k.OpenSubKey("TriggerInfo", false))
                                            if (ti != null) d.TriggerCount = ti.GetSubKeyNames().Length;
                                    }
                                }
                                catch { }
                                int st;
                                if (states.TryGetValue(name, out st))
                                {
                                    d.State = st & 0xFF;
                                    d.Pid = (st >> 16) & 0xFFFF;
                                    d.StateKnown = true;
                                }
                                map[name] = d;
                            }
                        }
                        // 个别服务键（第三方安全 / 虚拟化产品）ACL 拒绝读取，属预期情况
                        catch (Exception ex) { AppPaths.Log("跳过不可读的服务键 " + name + "：" + ex.Message); }
                    }
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "ServiceInfo.Snapshot"); }
            return map;
        }

        /// <summary>把 serviceName → (state | pid&lt;&lt;16) 打包，避免为每个服务定义一个托管结构体字典。</summary>
        static Dictionary<string, int> ReadScmStates()
        {
            var states = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            IntPtr sc = IntPtr.Zero;
            IntPtr buf = IntPtr.Zero;
            try
            {
                sc = OpenSCManager(null, null, SC_MANAGER_CONNECT | SC_MANAGER_ENUMERATE_SERVICE);
                if (sc == IntPtr.Zero)
                {
                    AppPaths.Log("服务状态：OpenSCManager 失败 err=" + Marshal.GetLastWin32Error());
                    return states;
                }
                int needed = 0, returned = 0, resume = 0;
                EnumServicesStatusEx(sc, SC_ENUM_PROCESS_INFO, SERVICE_WIN32, SERVICE_STATE_ALL,
                    IntPtr.Zero, 0, out needed, out returned, ref resume, null);
                if (needed <= 0)
                {
                    AppPaths.Log("服务状态：首次枚举无缓冲返回 needed=" + needed + " err=" + Marshal.GetLastWin32Error());
                    return states;
                }
                buf = Marshal.AllocHGlobal(needed);
                int need2 = needed;
                if (!EnumServicesStatusEx(sc, SC_ENUM_PROCESS_INFO, SERVICE_WIN32, SERVICE_STATE_ALL,
                    buf, need2, out needed, out returned, ref resume, null))
                {
                    AppPaths.Log("服务状态：二次枚举失败 err=" + Marshal.GetLastWin32Error() + " needed=" + needed);
                    return states;
                }
                int size = Marshal.SizeOf(typeof(ENUM_SERVICE_STATUS_PROCESS));
                for (int i = 0; i < returned; i++)
                {
                    try
                    {
                        IntPtr p = new IntPtr(buf.ToInt64() + (long)i * size);
                        var e = (ENUM_SERVICE_STATUS_PROCESS)Marshal.PtrToStructure(p, typeof(ENUM_SERVICE_STATUS_PROCESS));
                        string name = Marshal.PtrToStringUni(e.lpServiceName);
                        if (string.IsNullOrEmpty(name)) continue;
                        states[name] = (e.Status.dwCurrentState & 0xFF) | ((e.Status.dwProcessId & 0xFFFF) << 16);
                    }
                    catch { }
                }
            }
            catch (Exception ex) { AppPaths.Log("读取服务运行状态失败：" + ex.Message); }
            finally
            {
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                if (sc != IntPtr.Zero) CloseServiceHandle(sc);
            }
            return states;
        }

        static string Resolve(string raw, string fallback)
        {
            string s = Indirect(raw);
            if (string.IsNullOrEmpty(s))
            {
                // 不是间接字符串时 Indirect 会原样返回；这里只处理「解析失败」与「空」
                if (!string.IsNullOrEmpty(raw) && raw.Trim().Length > 0 && raw.Trim()[0] != '@') return raw.Trim();
                return fallback;
            }
            return s;
        }

        static int Dword(RegistryKey k, string name, int def)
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
    }
}
