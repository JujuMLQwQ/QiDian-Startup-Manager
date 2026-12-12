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
        /// <summary>软件目录不可写时退回的用户目录；DataDir 与它相同说明发生了回退。</summary>
        public static string FallbackDir;

        public static void Init()
        {
            // 探针（PageProbe.exe）靠这个变量冒充真实 exe：计划任务指向检查读到的才是产品路径
            string envExe = Environment.GetEnvironmentVariable("QIDIAN_EXE_OVERRIDE");
            // GetFullPath：从相对路径（如 .\build\xx.exe）启动时，Location 会带 ".\" 段，
            // 直接写进计划任务会让命令变得不干净，也可能在某些 shell 里解析失败
            ExePath = Path.GetFullPath(string.IsNullOrEmpty(envExe) ? Assembly.GetExecutingAssembly().Location : envExe);
            ExeDir = Path.GetDirectoryName(ExePath);
            Portable = File.Exists(Path.Combine(ExeDir, "QiDian.portable"));

            // 数据一律跟着软件走：安装版与便携版都是 exe 同目录的 QiDianData。
            // 只有软件目录确实不可写（例如被自定义装到 Program Files）才回退到用户目录。
            string preferred = Path.Combine(ExeDir, "QiDianData");
            FallbackDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QiDian");
            DataDir = Writable(preferred) ? preferred : FallbackDir;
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

            if (DataDir != preferred)
                Log("软件目录不可写，数据目录回退到 " + DataDir + "（建议把软件装到用户目录）");
            else
                MigrateLegacy(FallbackDir);
        }

        /// <summary>能不能在这个目录里真正落盘：只建目录不够，ACL 可能只读。</summary>
        static bool Writable(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".writetest");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// 安装版旧配置一次性搬进软件目录：只复制、不删旧目录，留作回退。
        /// 用标记文件保证只搬一次，避免用户手动往回拷旧文件时被反复覆盖。
        /// </summary>
        static void MigrateLegacy(string legacy)
        {
            try
            {
                if (string.Equals(Path.GetFullPath(legacy), Path.GetFullPath(DataDir), StringComparison.OrdinalIgnoreCase)) return;
                if (!Directory.Exists(legacy)) return;
                string marker = Path.Combine(DataDir, ".migrated");
                if (File.Exists(marker)) return;
                int n = 0;
                CopyTree(legacy, DataDir, ref n);
                File.WriteAllText(marker, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                Log("数据目录已统一到软件目录：从 " + legacy + " 迁入 " + n + " 个文件，旧目录保留不删");
            }
            catch (Exception ex) { Log(ex, "数据目录迁移"); }
        }

        static void CopyTree(string src, string dst, ref int n)
        {
            try { Directory.CreateDirectory(dst); } catch { return; }
            foreach (string f in Directory.GetFiles(src))
            {
                string t = Path.Combine(dst, Path.GetFileName(f));
                try { if (!File.Exists(t)) { File.Copy(f, t); n++; } } catch { }
            }
            foreach (string d in Directory.GetDirectories(src))
                CopyTree(d, Path.Combine(dst, Path.GetFileName(d)), ref n);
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
