using System;
using System.Security.Principal;
using System.Windows;

namespace QiDian
{
    /// <summary>系统版本与能力探测。Win7 / Win8.1 / Win10 / Win11 的差异都收敛到这里。</summary>
    public static class OsInfo
    {
        public static readonly Version Ver = Environment.OSVersion.Version;
        public static readonly bool Is64 = Environment.Is64BitOperatingSystem;
        public static readonly bool Is64Process = Environment.Is64BitProcess;

        /// <summary>Windows 7 / Server 2008 R2 (6.1)</summary>
        public static bool IsWin7 { get { return Ver.Major == 6 && Ver.Minor == 1; } }
        /// <summary>Windows 8 / 8.1 (6.2 / 6.3)</summary>
        public static bool IsWin8 { get { return Ver.Major == 6 && Ver.Minor >= 2; } }
        /// <summary>Windows 10 / 11 内核 (10.0)</summary>
        public static bool IsWin10 { get { return Ver.Major >= 10; } }
        /// <summary>Windows 11 (10.0.22000+)</summary>
        public static bool IsWin11 { get { return Ver.Major >= 10 && Ver.Build >= 22000; } }

        /// <summary>Win8 起才有 StartupApproved（任务管理器启停标记）与 UWP 启动项。</summary>
        public static bool HasStartupApproved { get { return !IsWin7 && Ver.Major >= 6 && (Ver.Major > 6 || Ver.Minor >= 2); } }

        /// <summary>Win8 起 WinVerifyTrust 走 catalog 更稳；这里只用于提示。</summary>
        public static bool HasModernDwm { get { return Ver.Major > 6 || (Ver.Major == 6 && Ver.Minor >= 2); } }

        public static string Name
        {
            get
            {
                if (IsWin11) return "Windows 11";
                if (IsWin10) return "Windows 10";
                if (Ver.Major == 6 && Ver.Minor == 3) return "Windows 8.1";
                if (Ver.Major == 6 && Ver.Minor == 2) return "Windows 8";
                if (Ver.Major == 6 && Ver.Minor == 1) return "Windows 7";
                if (Ver.Major == 6 && Ver.Minor == 0) return "Windows Vista";
                return "Windows " + Ver;
            }
        }

        public static string FullName
        {
            get { return Name + " (" + Ver + (Is64 ? " x64" : " x86") + ")"; }
        }

        static string _edition;
        /// <summary>系统版本名，例如「专业版」「家庭中文版」「Enterprise LTSC」。读注册表 ProductName，失败返回空。</summary>
        public static string Edition
        {
            get
            {
                if (_edition != null) return _edition;
                string v = "";
                try
                {
                    using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    {
                        if (k != null)
                        {
                            object o = k.GetValue("ProductName");
                            if (o != null) v = Convert.ToString(o);
                        }
                    }
                }
                catch { }
                if (!string.IsNullOrEmpty(v))
                {
                    // Win11 的 ProductName 仍是「Windows 10 …」，统一替换成实际大版本
                    int bar = v.IndexOf("Windows 10", StringComparison.OrdinalIgnoreCase);
                    if (bar >= 0 && IsWin11) v = "Windows 11" + v.Substring(bar + 10);
                    v = v.Replace("Windows ", "").Trim();
                    if (I18n.Lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) v = Localize(v);
                }
                _edition = v;
                return v;
            }
        }

        /// <summary>把英文版名换成中文习惯的写法（Pro / Home / Enterprise 等）。</summary>
        static string Localize(string v)
        {
            if (v.IndexOf("Workstation", StringComparison.OrdinalIgnoreCase) >= 0) return "专业工作站版";
            if (v.IndexOf("IoT", StringComparison.OrdinalIgnoreCase) >= 0) return "IoT 企业版";
            if (v.IndexOf("LTSC", StringComparison.OrdinalIgnoreCase) >= 0) return "企业版 LTSC";
            if (v.IndexOf("Education", StringComparison.OrdinalIgnoreCase) >= 0) return "教育版";
            if (v.IndexOf("Enterprise", StringComparison.OrdinalIgnoreCase) >= 0) return "企业版";
            if (v.IndexOf("Single Language", StringComparison.OrdinalIgnoreCase) >= 0) return "家庭单语言版";
            if (v.IndexOf("Home", StringComparison.OrdinalIgnoreCase) >= 0) return "家庭版";
            if (v.IndexOf("Pro", StringComparison.OrdinalIgnoreCase) >= 0) return "专业版";
            return v;
        }

        static string _release;
        /// <summary>发行版本号，例如 24H2 / 23H2；读不到返回空。</summary>
        public static string Release
        {
            get
            {
                if (_release != null) return _release;
                string v = "";
                try
                {
                    using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    {
                        if (k != null)
                        {
                            object o = k.GetValue("DisplayVersion");
                            if (o == null) o = k.GetValue("ReleaseId");
                            if (o != null) v = Convert.ToString(o);
                        }
                    }
                }
                catch { }
                _release = v;
                return v;
            }
        }

        static string _build;
        /// <summary>完整版本号，含 UBR 修订，例如 10.0.22631.4169。</summary>
        public static string BuildText
        {
            get
            {
                if (_build != null) return _build;
                string v = Ver.ToString();
                try
                {
                    using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    {
                        if (k != null)
                        {
                            object ubr = k.GetValue("UBR");
                            int n;
                            if (ubr != null && int.TryParse(Convert.ToString(ubr), out n) && n > 0)
                                v = Ver.Major + "." + Ver.Minor + "." + Ver.Build + "." + n;
                        }
                    }
                }
                catch { }
                _build = v;
                return v;
            }
        }

        /// <summary>状态栏用的一行系统描述：Windows 11 专业版 24H2 · Build 10.0.26300.10248 · x64。</summary>
        public static string Detailed
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                sb.Append(Name);
                if (!string.IsNullOrEmpty(Edition) && Edition.IndexOf(Name, StringComparison.OrdinalIgnoreCase) < 0)
                    sb.Append(' ').Append(Edition);
                if (!string.IsNullOrEmpty(Release)) sb.Append(' ').Append(Release);
                sb.Append(" · Build ").Append(BuildText);
                sb.Append(Is64 ? " · x64" : " · x86");
                return sb.ToString();
            }
        }

        /// <summary>Win11 起窗口用系统圆角；Win10 及更早保持直角。</summary>
        public static CornerRadius WindowCorner
        {
            get { return IsWin11 ? new CornerRadius(10) : new CornerRadius(0); }
        }

        private static bool? _admin;
        /// <summary>当前进程是否已提升。</summary>
        public static bool IsAdmin
        {
            get
            {
                if (_admin.HasValue) return _admin.Value;
                bool v = false;
                try
                {
                    using (var id = WindowsIdentity.GetCurrent())
                    {
                        var p = new WindowsPrincipal(id);
                        v = p.IsInRole(WindowsBuiltInRole.Administrator);
                    }
                }
                catch { v = false; }
                _admin = v;
                return v;
            }
        }

        /// <summary>任务计划类操作（枚举/修改非自建任务、创建系统级任务）需要提升。</summary>
        public static bool TaskApiNeedsAdmin { get { return !IsAdmin; } }
    }
}
