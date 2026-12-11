using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Xml;

namespace QiDian
{
    /// <summary>任务计划源。全部走 schtasks.exe 命令行，避免 TaskScheduler COM 的版本差异与崩溃。</summary>
    public static class TaskSource
    {
        /// <summary>最近一次扫描的诊断信息。空串表示正常。</summary>
        public static string LastError = "";
        public static bool NeedsElevation { get; private set; }

        public class ProcResult
        {
            public int ExitCode;
            public string Out = "";
            public string Err = "";
            public bool Ok { get { return ExitCode == 0; } }
        }

        internal static bool LooksLikeWrite(string args)
        {
            if (string.IsNullOrEmpty(args)) return false;
            string s = args.ToLowerInvariant();
            return s.IndexOf("/create") >= 0 || s.IndexOf("/delete") >= 0 || s.IndexOf("/change") >= 0 || s.IndexOf("/run") >= 0;
        }

        public static ProcResult Run(string args, int timeoutMs)
        {
            var r = new ProcResult();
            // 写任务计划（create/delete/change/run）在普通权限下必然被拒，交给提权代理；
            // 查询仍在本地跑：一次扫描几十条，每条都走管道不划算。
            if (!Priv.CanLocal && LooksLikeWrite(args) && Broker.Ping(300))
            {
                var a = new System.Collections.Generic.Dictionary<string, object>();
                a["args"] = args;
                string err;
                var resp = Broker.Call("task.cmd", a, timeoutMs + 8000, out err);
                if (resp == null)
                {
                    r.ExitCode = -1;
                    r.Err = err == null ? "提权代理不可用" : err;
                }
                else
                {
                    r.ExitCode = Priv.Int(resp, "code", -1);
                    r.Out = Priv.Str(resp, "out", "");
                    if (err != null) r.Err = err;
                }
                AppPaths.LogCmd("schtasks(代理)", args, r.ExitCode, r.ExitCode == 0 ? "" : (r.Err.Trim().Length > 0 ? r.Err : r.Out));
                return r;
            }
            try
            {
                var psi = new ProcessStartInfo();
                psi.FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe");
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                try { psi.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
                catch { }
                try { psi.StandardErrorEncoding = psi.StandardOutputEncoding; }
                catch { }
                using (var p = Process.Start(psi))
                {
                    var sbOut = new StringBuilder();
                    var sbErr = new StringBuilder();
                    var t1 = new Thread(delegate () { try { sbOut.Append(p.StandardOutput.ReadToEnd()); } catch { } });
                    var t2 = new Thread(delegate () { try { sbErr.Append(p.StandardError.ReadToEnd()); } catch { } });
                    t1.IsBackground = true; t2.IsBackground = true; t1.Start(); t2.Start();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        r.ExitCode = -1;
                        r.Err = "超时";
                        return r;
                    }
                    t1.Join(2000); t2.Join(2000);
                    r.ExitCode = p.ExitCode;
                    r.Out = sbOut.ToString();
                    r.Err = sbErr.ToString();
                    // 只读查询成功时不刷日志，避免一次扫描写几十行；失败与写操作全记，日志页能看到真实命令
                    bool query = args.IndexOf("/query", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!query || r.ExitCode != 0) AppPaths.LogCmd("schtasks", args, r.ExitCode, r.ExitCode == 0 ? "" : (r.Err.Trim().Length > 0 ? r.Err : r.Out));
                }
            }
            catch (Exception ex)
            {
                r.ExitCode = -1;
                r.Err = ex.Message;
            }
            return r;
        }

        private static bool LooksLikeAccessDenied(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            if (s.IndexOf("Access is denied", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf("拒绝访问", StringComparison.Ordinal) >= 0) return true;
            if (s.IndexOf("0x80070005", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>列出所有非 Microsoft 内置任务的完整路径名。</summary>
        public static List<string> ListTaskNames()
        {
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // 说明：schtasks 对同一任务偶尔会输出多行（同一个任务两种状态），必须去重
            var r = Run("/query /fo CSV /nh", 20000);
            if (!r.Ok)
            {
                if (LooksLikeAccessDenied(r.Err) || LooksLikeAccessDenied(r.Out))
                {
                    NeedsElevation = true;
                    LastError = "读取任务计划需要管理员权限（当前为普通权限）";
                }
                else
                {
                    LastError = "schtasks 调用失败：" + (r.Err.Trim().Length > 0 ? r.Err.Trim() : ("退出码 " + r.ExitCode));
                }
                return list;
            }
            foreach (var raw in r.Out.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("Folder:", StringComparison.OrdinalIgnoreCase)) continue;
                if (line.StartsWith("文件夹", StringComparison.Ordinal)) continue;
                if (line[0] != '"') continue;
                int end = line.IndexOf('"', 1);
                if (end <= 1) continue;
                string name = line.Substring(1, end - 1).Trim();
                if (name.Length == 0) continue;
                if (name.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase)) continue;
                if (!seen.Add(name)) continue;
                list.Add(name);
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        /// <summary>读取单个任务的 XML 定义。失败返回 null。</summary>
        public static string QueryXml(string name)
        {
            var r = Run("/query /tn \"" + name + "\" /xml ONE", 15000);
            if (!r.Ok || string.IsNullOrEmpty(r.Out)) return null;
            int i = r.Out.IndexOf("<Task", StringComparison.Ordinal);
            if (i < 0) return null;
            return r.Out.Substring(i);
        }

        private const string NS = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        public class TaskInfo
        {
            public string Name;
            public string Command;
            public string Arguments;
            public string WorkDir;
            public bool Enabled = true;
            public bool RunAsAdmin;
            public string Trigger;   // "登录时" / "开机时"
            public string Scope;
            public string Author;
        }

        /// <summary>把任务 XML 解析成结构化信息。没有登录/开机触发器返回 null。</summary>
        public static TaskInfo ParseXml(string xml)
        {
            if (string.IsNullOrEmpty(xml)) return null;
            try
            {
                var doc = new XmlDocument();
                doc.XmlResolver = null;
                doc.LoadXml(xml);
                var ns = new XmlNamespaceManager(doc.NameTable);
                ns.AddNamespace("t", NS);

                string trigger = null;
                if (doc.SelectSingleNode("/t:Task/t:Triggers/t:LogonTrigger", ns) != null) trigger = "登录时";
                else if (doc.SelectSingleNode("/t:Task/t:Triggers/t:BootTrigger", ns) != null) trigger = "开机时";
                if (trigger == null) return null;

                var info = new TaskInfo();
                info.Trigger = trigger;

                var en = doc.SelectSingleNode("/t:Task/t:Settings/t:Enabled", ns);
                if (en != null)
                {
                    bool b;
                    if (bool.TryParse(en.InnerText.Trim(), out b)) info.Enabled = b;
                }

                var cmd = doc.SelectSingleNode("/t:Task/t:Actions/t:Exec/t:Command", ns);
                var arg = doc.SelectSingleNode("/t:Task/t:Actions/t:Exec/t:Arguments", ns);
                var wd = doc.SelectSingleNode("/t:Task/t:Actions/t:Exec/t:WorkingDirectory", ns);
                if (cmd == null)
                {
                    // 非 Exec 动作（COM 处理器）也要列出来，避免漏掉
                    var anyAct = doc.SelectSingleNode("/t:Task/t:Actions/*", ns);
                    if (anyAct == null) return null;
                    info.Command = "（" + anyAct.LocalName + " 动作）";
                }
                else info.Command = cmd.InnerText.Trim();
                if (arg != null) info.Arguments = arg.InnerText.Trim();
                if (wd != null) info.WorkDir = wd.InnerText.Trim();

                var run = doc.SelectSingleNode("/t:Task/t:Principals/t:Principal/t:RunLevel", ns);
                if (run != null && run.InnerText.IndexOf("Highest", StringComparison.OrdinalIgnoreCase) >= 0) info.RunAsAdmin = true;

                var au = doc.SelectSingleNode("/t:Task/t:RegistrationInfo/t:Author", ns);
                if (au != null) info.Author = au.InnerText.Trim();
                return info;
            }
            catch { return null; }
        }

        /// <summary>扫描登录/开机触发的任务。</summary>
        public static List<StartupEntry> Scan(Action<int, int> progress)
        {
            LastError = "";
            NeedsElevation = false;
            var result = new List<StartupEntry>();
            var names = ListTaskNames();
            if (names.Count == 0) return result;

            var parsed = new List<KeyValuePair<string, TaskInfo>>();
            var locker = new object();
            int done = 0;
            // 以前是 8 个并发，等于同时拉起 8 个 schtasks.exe：杀软要逐个扫进程，首启肉眼可见地卡。
            // 3 个足够快（每个任务 20~40ms），进程风暴小得多。
            int threads = Math.Max(2, Math.Min(3, Environment.ProcessorCount));
            int cursor = -1;

            var workers = new List<Thread>();
            for (int w = 0; w < threads; w++)
            {
                var t = new Thread(delegate ()
                {
                    while (true)
                    {
                        int idx = Interlocked.Increment(ref cursor);
                        if (idx >= names.Count) break;
                        var name = names[idx];
                        var info = ParseXml(QueryXml(name));
                        if (info != null)
                        {
                            info.Name = name;
                            lock (locker) parsed.Add(new KeyValuePair<string, TaskInfo>(name, info));
                        }
                        int d = Interlocked.Increment(ref done);
                        if (progress != null) { try { progress(d, names.Count); } catch { } }
                    }
                });
                t.IsBackground = true;
                t.Priority = ThreadPriority.BelowNormal;
                workers.Add(t);
            }
            foreach (var t in workers) t.Start();
            foreach (var t in workers) t.Join(60000);

            foreach (var kv in parsed)
            {
                var info = kv.Value;
                string exe = Cmd.ExtractExe(info.Command);
                var e = new StartupEntry();
                e.Id = "task|" + kv.Key;
                e.Kind = SourceKind.Task;
                e.Name = ShortName(kv.Key);
                e.Command = info.Command + (string.IsNullOrEmpty(info.Arguments) ? "" : " " + info.Arguments);
                e.Location = "任务计划" + (string.IsNullOrEmpty(info.Trigger) ? "" : " · " + info.Trigger);
                e.ItemPath = kv.Key;
                e.TaskTrigger = info.Trigger;
                e.WorkDir = info.WorkDir;
                e.Args = info.Arguments;
                e.RunAsAdmin = info.RunAsAdmin;
                e.Disabled = !info.Enabled;
                e.Scope = "系统";
                e.NeedsAdmin = true;
                e.Publisher = info.Author;
                if (!string.IsNullOrEmpty(exe))
                {
                    e.FilePath = exe;
                }
                result.Add(e);
            }
            result.Sort(delegate (StartupEntry a, StartupEntry b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            return result;
        }

        private static string ShortName(string full)
        {
            if (string.IsNullOrEmpty(full)) return "";
            int i = full.LastIndexOf('\\');
            return i >= 0 && i < full.Length - 1 ? full.Substring(i + 1) : full;
        }

        public static bool SetEnabled(string name, bool enable)
        {
            var r = Run("/change /tn \"" + name + "\" " + (enable ? "/enable" : "/disable"), 15000);
            return r.Ok;
        }

        public static bool Delete(string name)
        {
            var r = Run("/delete /tn \"" + name + "\" /f", 15000);
            return r.Ok;
        }

        private static string XmlEscape(string s)
        {
            if (s == null) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        /// <summary>创建一个登录时/开机时触发的任务。走 /xml 定义，能精确控制工作目录与提权级别，Win7 同样支持。</summary>
        public static ProcResult Create(string name, string exe, string args, string workDir, bool atStartup, bool highest)
        {
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n");
            sb.Append("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n");
            sb.Append("  <RegistrationInfo><Description>由 启点·启动管理器 创建</Description></RegistrationInfo>\r\n");
            sb.Append("  <Triggers>\r\n");
            sb.Append(atStartup
                ? "    <BootTrigger><Enabled>true</Enabled></BootTrigger>\r\n"
                : "    <LogonTrigger><Enabled>true</Enabled></LogonTrigger>\r\n");
            sb.Append("  </Triggers>\r\n");
            sb.Append("  <Principals><Principal id=\"Author\">\r\n");
            sb.Append(highest ? "    <RunLevel>HighestAvailable</RunLevel>\r\n" : "    <RunLevel>LeastPrivilege</RunLevel>\r\n");
            sb.Append("  </Principal></Principals>\r\n");
            sb.Append("  <Settings>\r\n");
            sb.Append("    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n");
            sb.Append("    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n");
            sb.Append("    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n");
            sb.Append("    <AllowHardTerminate>true</AllowHardTerminate>\r\n");
            sb.Append("    <StartWhenAvailable>false</StartWhenAvailable>\r\n");
            sb.Append("    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n");
            sb.Append("    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n");
            sb.Append("    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n");
            sb.Append("    <Enabled>true</Enabled>\r\n");
            sb.Append("    <Hidden>false</Hidden>\r\n");
            sb.Append("    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n");
            sb.Append("    <WakeToRun>false</WakeToRun>\r\n");
            sb.Append("    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n");
            sb.Append("    <Priority>7</Priority>\r\n");
            sb.Append("  </Settings>\r\n");
            sb.Append("  <Actions Context=\"Author\">\r\n");
            sb.Append("    <Exec>\r\n");
            sb.Append("      <Command>").Append(XmlEscape(exe)).Append("</Command>\r\n");
            if (!string.IsNullOrEmpty(args)) sb.Append("      <Arguments>").Append(XmlEscape(args)).Append("</Arguments>\r\n");
            if (!string.IsNullOrEmpty(workDir)) sb.Append("      <WorkingDirectory>").Append(XmlEscape(workDir)).Append("</WorkingDirectory>\r\n");
            sb.Append("    </Exec>\r\n");
            sb.Append("  </Actions>\r\n");
            sb.Append("</Task>");

            string tmp = Path.Combine(Path.GetTempPath(), "qidian_task_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(tmp, sb.ToString(), new UnicodeEncoding(false, true));
                var r = Run("/create /tn \"" + name + "\" /xml \"" + tmp + "\" /f", 25000);
                return r;
            }
            catch (Exception ex)
            {
                var r = new ProcResult();
                r.ExitCode = -1;
                r.Err = ex.Message;
                return r;
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }
    }
}
