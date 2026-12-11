using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace QiDian
{
    public static class AppPaths
    {
        public static string ExeDir;
        public static string ExePath;
        public static bool Portable;
        public static string DataDir;
        public static string LogFile;
        public static string BackupDir;
        public static string QuarantineDir;
        public static string SettingsFile;
        public static string HostedFile;
        public static string MetaFile;
        public static string IconCacheDir;

        public static void Init()
        {
            // 探针（PageProbe.exe）靠这个变量冒充真实 exe：计划任务指向检查读到的才是产品路径
            string envExe = Environment.GetEnvironmentVariable("QIDIAN_EXE_OVERRIDE");
            // GetFullPath：从相对路径（如 .\build\xx.exe）启动时，Location 会带 ".\" 段，
            // 直接写进计划任务会让命令变得不干净，也可能在某些 shell 里解析失败
            ExePath = Path.GetFullPath(string.IsNullOrEmpty(envExe) ? Assembly.GetExecutingAssembly().Location : envExe);
            ExeDir = Path.GetDirectoryName(ExePath);
            Portable = File.Exists(Path.Combine(ExeDir, "QiDian.portable"));
            if (Portable)
            {
                DataDir = Path.Combine(ExeDir, "QiDianData");
            }
            else
            {
                DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QiDian");
            }
            try { Directory.CreateDirectory(DataDir); } catch { }

            LogFile = Path.Combine(DataDir, "qidian.log");
            BackupDir = Path.Combine(DataDir, "backups");
            QuarantineDir = Path.Combine(DataDir, "quarantine");
            SettingsFile = Path.Combine(DataDir, "settings.json");
            HostedFile = Path.Combine(DataDir, "hosted.json");
        MetaFile = Path.Combine(DataDir, "entries.json");
            IconCacheDir = Path.Combine(DataDir, "icons");
            try { Directory.CreateDirectory(BackupDir); } catch { }
            try { Directory.CreateDirectory(QuarantineDir); } catch { }
            try { Directory.CreateDirectory(IconCacheDir); } catch { }
        }

        private static readonly object _logLock = new object();

        /// <summary>普通信息（兼容旧调用，等同于 level=INFO）。</summary>
        public static void Log(string msg) { Write("INFO", msg); }

        /// <summary>带级别写入。级别：INFO / OP / CMD / CMDX / ERR。</summary>
        public static void Log(string level, string msg) { Write(level, msg); }

        /// <summary>记录一条真正执行过的命令行：命令、退出码与输出摘要都能在日志页看到。</summary>
        public static void LogCmd(string exe, string args, int exit, string output)
        {
            string o = (output ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (o.Length > 320) o = o.Substring(0, 320) + "…";
            string level = exit == 0 ? "CMD " : "CMDX";
            string text = exe + " " + args + "  → 退出码 " + exit + (o.Length > 0 ? "  |  " + o : "");
            Write(level, text);
        }

        static void Write(string level, string msg)
        {
            try
            {
                lock (_logLock)
                {
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  [" + level + "] " + msg + Environment.NewLine;
                    File.AppendAllText(LogFile, line, System.Text.Encoding.UTF8);
                    var fi = new FileInfo(LogFile);
                    if (fi.Exists && fi.Length > 1024 * 512)
                    {
                        string bak = LogFile + ".1";
                        try { if (File.Exists(bak)) File.Delete(bak); File.Move(LogFile, bak); } catch { }
                    }
                }
            }
            catch { }
        }

        public static void Log(Exception ex, string where)
        {
            Log("[EX] " + where + " :: " + ex.GetType().Name + ": " + ex.Message);
            try { Log(ex.StackTrace); } catch { }
        }
    }
}
