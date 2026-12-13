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

        /// <summary>一次导出全部任务的 XML（单个进程，实测 ~170 ms）。失败返回 null。</summary>
        public static string QueryAllXml()
        {
            var r = Run("/query /xml ONE", 60000);
            if (r.Ok && !string.IsNullOrEmpty(r.Out) && r.Out.IndexOf("<Task", StringComparison.Ordinal) >= 0) return r.Out;
            if (LooksLikeAccessDenied(r.Err) || LooksLikeAccessDenied(r.Out))
            {
                NeedsElevation = true;
                LastError = I18n.T("读取任务计划需要管理员权限（当前为普通权限）");
            }
            return null;
        }

        /// <summary>把整体导出的 XML 切成「任务路径 + 单个任务 XML」；路径由 schtasks 写在 Task 前面的注释里。</summary>
        public static List<KeyValuePair<string, string>> SplitTasks(string dump)
        {
            var list = new List<KeyValuePair<string, string>>();
            if (string.IsNullOrEmpty(dump)) return list;
            var re = new System.Text.RegularExpressions.Regex(
                @"<!--\s*(?<p>\\[^>]*?)\s*-->\s*(?<x><Task\b.*?</Task>)",
                System.Text.RegularExpressions.RegexOptions.Singleline);
            foreach (System.Text.RegularExpressions.Match m in re.Matches(dump))
            {
                string path = m.Groups["p"].Value.Trim();
                if (path.Length < 2) continue;
                if (path.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new KeyValuePair<string, string>(path, m.Groups["x"].Value));
            }
            return list;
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
                    LastError = I18n.T("读取任务计划需要管理员权限（当前为普通权限）");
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

        /// <summary>任务计划的可配置项：触发方式、时刻、延迟、隐藏窗口、联网与电池条件、失败重启、运行时限。</summary>
        public class TaskOptions
        {
            public string Trigger = "logon";   // logon / boot / daily / weekly / idle / unlock
            public int DelaySeconds;           // 登录、开机触发时的延迟
            public string Time = "09:00";      // 每天/每周的启动时刻
            public string Days = "1";          // 每周：1=周一 … 7=周日，逗号分隔
            public bool Hidden;                // 隐藏窗口
            public bool Network;               // 仅在联网时启动
            public bool Batteries = true;      // 允许电池供电时启动
            public bool Wake;                  // 唤醒计算机执行
            public int RestartMinutes;         // 失败后重试间隔（0 = 不重试）
            public int RestartCount = 3;
            public int TimeLimitMinutes;       // 运行时限（0 = 不限）
            public bool Highest;               // 以最高权限运行
            public bool Idle;                  // 仅在空闲时启动（触发器不是空闲时也能叠加）
            public bool StartWhenAvailable;    // 错过计划后尽快补跑
            public string Instances = "IgnoreNew"; // 多实例策略：IgnoreNew / Parallel / Queue / StopExisting

            /// <summary>多实例策略的取值，顺序与界面下拉一致。</summary>
            public static readonly string[] InstanceValues = { "IgnoreNew", "Parallel", "Queue", "StopExisting" };

            public static string InstanceLabel(string v)
            {
                switch (v)
                {
                    case "Parallel": return "并行运行新实例";
                    case "Queue": return "排队等前一个结束";
                    case "StopExisting": return "结束旧实例再启动";
                    default: return "已在运行时不再启动";
                }
            }

            public static string Label(string trigger)
            {
                switch (trigger)
                {
                    case "boot": return I18n.T("开机时");
                    case "daily": return I18n.T("每天");
                    case "weekly": return I18n.T("每周");
                    case "idle": return I18n.T("空闲时");
                    case "unlock": return I18n.T("解锁时");
                    default: return I18n.T("登录时");
                }
            }
        }

        public class TaskInfo
        {
            public string Name;
            public string Command;
            public string Arguments;
            public string WorkDir;
            public bool Enabled = true;
            public bool RunAsAdmin;
            public string Trigger;   // 登录时 / 开机时 / 每天 09:00 …（由 TaskOptions 拼出）
            public string Scope;
            public string Author;
            /// <summary>这一条任务的可配置项，编辑任务时用来回填。</summary>
            public TaskOptions Options = new TaskOptions();
            /// <summary>原始 XML，编辑时用来判断能不能原地改。</summary>
            public string Xml;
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

                var info = new TaskInfo();
                info.Xml = xml;
                // 触发方式交给 ReadOptions：登录/开机/每天/每周/空闲/解锁都认，认不出的不列出
                var opt = ReadOptions(doc, ns, info);
                if (opt == null) return null;
                info.Options = opt;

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
                if (info.Options != null) info.Options.Highest = info.RunAsAdmin;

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
            var parsed = new List<KeyValuePair<string, TaskInfo>>();
            var locker = new object();
            int done = 0;
            // 快路径：一次 schtasks 导出全部任务 XML，在内存里逐个解析。
            // 以前是「每个任务起一次 schtasks.exe」，13 个任务要 900 ms；一次导出实测 170 ms。
            var dump = SplitTasks(QueryAllXml());
            if (dump.Count > 0)
            {
                int total = dump.Count;
                foreach (var kv in dump)
                {
                    var info = ParseXml(kv.Value);
                    if (info != null)
                    {
                        info.Name = kv.Key;
                        parsed.Add(new KeyValuePair<string, TaskInfo>(kv.Key, info));
                    }
                    if (progress != null) { try { progress(++done, total); } catch { } }
                }
            }
            else
            {
            // 兜底：导出不可用（老系统 / 被策略限制）时退回逐任务查询
            var names = ListTaskNames();
            if (names.Count == 0) return result;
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
            }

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
                e.TaskXml = info.Xml;
                e.TaskOpt = info.Options;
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

        /// <summary>ISO8601 时长（PT30S / PT5M / PT1H）读成秒或分钟。</summary>
        static int ParseIso(string s, bool wantMinutes)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            s = s.Trim().ToUpperInvariant();
            int total = 0, num = 0;
            bool has = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '0' && c <= '9') { num = num * 10 + (c - '0'); has = true; continue; }
                if (c == 'D') { total += num * 1440; num = 0; has = false; }
                else if (c == 'H') { total += num * 60; num = 0; has = false; }
                else if (c == 'M') { total += num; num = 0; has = false; }
                else if (c == 'S') { total += wantMinutes ? num / 60 : num; num = 0; has = false; }
                else { num = 0; has = false; }
            }
            if (has) total += wantMinutes ? num / 60 : num;
            return total;
        }

        static string IsoMinutes(int m) { return m <= 0 ? "PT0S" : "PT" + m + "M"; }
        static string IsoSeconds(int s) { return s <= 0 ? null : "PT" + s + "S"; }

        /// <summary>把 XML 里的触发方式与 Settings 读回成可编辑的选项。</summary>
        static TaskOptions ReadOptions(XmlDocument doc, XmlNamespaceManager ns, TaskInfo info)
        {
            string kind = null;
            if (doc.SelectSingleNode("/t:Task/t:Triggers/t:LogonTrigger", ns) != null) kind = "logon";
            else if (doc.SelectSingleNode("/t:Task/t:Triggers/t:BootTrigger", ns) != null) kind = "boot";
            else if (doc.SelectSingleNode("/t:Task/t:Triggers/t:CalendarTrigger", ns) != null) kind = "calendar";
            else if (doc.SelectSingleNode("/t:Task/t:Triggers/t:IdleTrigger", ns) != null) kind = "idle";
            else if (doc.SelectSingleNode("/t:Task/t:Triggers/t:SessionStateChangeTrigger", ns) != null) kind = "unlock";
            if (kind == null) return null;

            var o = new TaskOptions();
            string trigPath = kind == "logon" ? "/t:Task/t:Triggers/t:LogonTrigger"
                : kind == "boot" ? "/t:Task/t:Triggers/t:BootTrigger"
                : kind == "calendar" ? "/t:Task/t:Triggers/t:CalendarTrigger"
                : kind == "idle" ? "/t:Task/t:Triggers/t:IdleTrigger"
                : "/t:Task/t:Triggers/t:SessionStateChangeTrigger";

            var delay = doc.SelectSingleNode(trigPath + "/t:Delay", ns);
            if (delay != null) o.DelaySeconds = ParseIso(delay.InnerText, false);

            if (kind == "calendar")
            {
                var weekly = doc.SelectSingleNode(trigPath + "/t:ScheduleByWeek", ns);
                o.Trigger = weekly != null ? "weekly" : "daily";
                if (weekly != null)
                {
                    var days = new List<string>();
                    foreach (XmlNode d in weekly.SelectNodes("t:DaysOfWeek/*", ns))
                    {
                        string n = d.LocalName;
                        if (n == "Monday") days.Add("1");
                        else if (n == "Tuesday") days.Add("2");
                        else if (n == "Wednesday") days.Add("3");
                        else if (n == "Thursday") days.Add("4");
                        else if (n == "Friday") days.Add("5");
                        else if (n == "Saturday") days.Add("6");
                        else if (n == "Sunday") days.Add("7");
                    }
                    if (days.Count > 0) o.Days = string.Join(",", days.ToArray());
                }
                var start = doc.SelectSingleNode(trigPath + "/t:StartBoundary", ns);
                if (start != null)
                {
                    string v = start.InnerText.Trim();
                    int ti = v.IndexOf('T');
                    if (ti >= 0 && v.Length >= ti + 6) o.Time = v.Substring(ti + 1, 5);
                }
            }
            else o.Trigger = kind;

            string st = "/t:Task/t:Settings/";
            o.Hidden = BoolNode(doc, ns, st + "Hidden", false);
            o.Network = BoolNode(doc, ns, st + "RunOnlyIfNetworkAvailable", false);
            o.Wake = BoolNode(doc, ns, st + "WakeToRun", false);
            o.Batteries = !BoolNode(doc, ns, st + "DisallowStartIfOnBatteries", false);
            o.TimeLimitMinutes = ParseIso(TextNode(doc, ns, st + "ExecutionTimeLimit"), true);
            o.Idle = BoolNode(doc, ns, st + "RunOnlyIfIdle", false);
            o.StartWhenAvailable = BoolNode(doc, ns, st + "StartWhenAvailable", false);
            o.Instances = TextNode(doc, ns, st + "MultipleInstancesPolicy");
            if (Array.IndexOf(TaskOptions.InstanceValues, o.Instances) < 0) o.Instances = "IgnoreNew";
            o.RestartMinutes = ParseIso(TextNode(doc, ns, st + "RestartOnFailure/t:Interval"), true);
            int cnt = 0;
            if (int.TryParse(TextNode(doc, ns, st + "RestartOnFailure/t:Count"), out cnt) && cnt > 0) o.RestartCount = cnt;
            o.Highest = info.RunAsAdmin;

            info.Trigger = TriggerLabel(o);
            return o;
        }

        static string TextNode(XmlDocument doc, XmlNamespaceManager ns, string path)
        {
            var n = doc.SelectSingleNode(path, ns);
            return n == null ? "" : n.InnerText.Trim();
        }

        static bool BoolNode(XmlDocument doc, XmlNamespaceManager ns, string path, bool def)
        {
            var n = doc.SelectSingleNode(path, ns);
            if (n == null) return def;
            bool b;
            return bool.TryParse(n.InnerText.Trim(), out b) ? b : def;
        }

        /// <summary>把选项拼成列表里显示的一行，例如「每周 1,3,5 19:00 · 延迟 30 秒」。</summary>
        public static string TriggerLabel(TaskOptions o)
        {
            if (o == null) return I18n.T("登录时");
            string label = TaskOptions.Label(o.Trigger);
            if (o.Trigger == "daily" || o.Trigger == "weekly")
            {
                label += " " + (string.IsNullOrEmpty(o.Time) ? "09:00" : o.Time);
                if (o.Trigger == "weekly" && !string.IsNullOrEmpty(o.Days)) label += " · 周" + o.Days;
            }
            else if (o.DelaySeconds > 0)
                label += " · 延迟 " + (o.DelaySeconds >= 60 ? (o.DelaySeconds / 60) + " 分钟" : o.DelaySeconds + " 秒");
            return label;
        }

        /// <summary>创建一个任务。走 /xml 定义，触发方式、延迟、隐藏窗口、联网与电池条件、失败重启、运行时限都能指定。</summary>
        public static ProcResult Create(string name, string exe, string args, string workDir, bool atStartup, bool highest)
        {
            var o = new TaskOptions();
            o.Trigger = atStartup ? "boot" : "logon";
            o.Highest = highest;
            return Create(name, exe, args, workDir, o);
        }

        public static ProcResult Create(string name, string exe, string args, string workDir, TaskOptions o)
        {
            if (o == null) o = new TaskOptions();
            // 写任务计划必须要管理员：本进程没有就直接把提权代理拉起来，别让 schtasks 甩一句「拒绝访问」
            if (!Priv.CanLocal && !Priv.Ensure(true))
                return new ProcResult { ExitCode = 1, Err = "需要管理员权限：请在 UAC 提示里点「是」启用提权代理。" };
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n");
            sb.Append("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n");
            sb.Append("  <RegistrationInfo><Description>由 启点·启动管理器 创建</Description></RegistrationInfo>\r\n");
            sb.Append("  <Triggers>\r\n");
            string delay = IsoSeconds(o.DelaySeconds);
            if (o.Trigger == "boot")
            {
                sb.Append("    <BootTrigger><Enabled>true</Enabled>");
                if (delay != null) sb.Append("<Delay>").Append(delay).Append("</Delay>");
                sb.Append("</BootTrigger>\r\n");
            }
            else if (o.Trigger == "daily")
            {
                sb.Append("    <CalendarTrigger><StartBoundary>2020-01-01T").Append(TimeOf(o)).Append(":00</StartBoundary><Enabled>true</Enabled>");
                sb.Append("<ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay></CalendarTrigger>\r\n");
            }
            else if (o.Trigger == "weekly")
            {
                sb.Append("    <CalendarTrigger><StartBoundary>2020-01-01T").Append(TimeOf(o)).Append(":00</StartBoundary><Enabled>true</Enabled>");
                sb.Append("<ScheduleByWeek><DaysOfWeek>").Append(DaysXml(o.Days)).Append("</DaysOfWeek><WeeksInterval>1</WeeksInterval></ScheduleByWeek></CalendarTrigger>\r\n");
            }
            else if (o.Trigger == "idle")
            {
                sb.Append("    <IdleTrigger><Enabled>true</Enabled></IdleTrigger>\r\n");
            }
            else if (o.Trigger == "unlock")
            {
                sb.Append("    <SessionStateChangeTrigger><Enabled>true</Enabled><StateChange>SessionUnlock</StateChange></SessionStateChangeTrigger>\r\n");
            }
            else
            {
                sb.Append("    <LogonTrigger><Enabled>true</Enabled>");
                if (delay != null) sb.Append("<Delay>").Append(delay).Append("</Delay>");
                sb.Append("</LogonTrigger>\r\n");
            }
            sb.Append("  </Triggers>\r\n");
            sb.Append("  <Principals><Principal id=\"Author\">\r\n");
            sb.Append(o.Highest ? "    <RunLevel>HighestAvailable</RunLevel>\r\n" : "    <RunLevel>LeastPrivilege</RunLevel>\r\n");
            sb.Append("  </Principal></Principals>\r\n");
            sb.Append("  <Settings>\r\n");
            string inst = o.Instances;
            if (Array.IndexOf(TaskOptions.InstanceValues, inst) < 0) inst = "IgnoreNew";
            sb.Append("    <MultipleInstancesPolicy>").Append(inst).Append("</MultipleInstancesPolicy>\r\n");
            sb.Append(o.Batteries ? "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" : "    <DisallowStartIfOnBatteries>true</DisallowStartIfOnBatteries>\r\n");
            sb.Append(o.Batteries ? "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" : "    <StopIfGoingOnBatteries>true</StopIfGoingOnBatteries>\r\n");
            sb.Append("    <AllowHardTerminate>true</AllowHardTerminate>\r\n");
            sb.Append(o.StartWhenAvailable ? "    <StartWhenAvailable>true</StartWhenAvailable>\r\n" : "    <StartWhenAvailable>false</StartWhenAvailable>\r\n");
            sb.Append(o.Network ? "    <RunOnlyIfNetworkAvailable>true</RunOnlyIfNetworkAvailable>\r\n" : "    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n");
            sb.Append("    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n");
            sb.Append("    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n");
            sb.Append("    <Enabled>true</Enabled>\r\n");
            sb.Append(o.Hidden ? "    <Hidden>true</Hidden>\r\n" : "    <Hidden>false</Hidden>\r\n");
            sb.Append(o.Trigger == "idle" || o.Idle ? "    <RunOnlyIfIdle>true</RunOnlyIfIdle>\r\n" : "    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n");
            sb.Append(o.Wake ? "    <WakeToRun>true</WakeToRun>\r\n" : "    <WakeToRun>false</WakeToRun>\r\n");
            sb.Append("    <ExecutionTimeLimit>").Append(IsoMinutes(o.TimeLimitMinutes)).Append("</ExecutionTimeLimit>\r\n");
            if (o.RestartMinutes > 0)
            {
                sb.Append("    <RestartOnFailure><Interval>PT").Append(o.RestartMinutes).Append("M</Interval><Count>");
                sb.Append(o.RestartCount > 0 ? o.RestartCount : 3).Append("</Count></RestartOnFailure>\r\n");
            }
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
                return Run("/create /tn \"" + name + "\" /xml \"" + tmp + "\" /f", 25000);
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

        /// <summary>
        /// P1-4：用扫描时存下的原始任务 XML 重建计划任务（/f 覆盖同名）。
        /// 写操作经既有 TaskSource.Run → Broker 的 task.cmd 白名单，不新增 UAC 路径。
        /// </summary>
        public static ProcResult CreateFromXml(string name, string xml)
        {
            var r = new ProcResult();
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(xml))
            {
                r.ExitCode = -1; r.Err = "任务名或 XML 为空";
                return r;
            }
            if (!Priv.CanLocal && !Priv.Ensure(true))
            {
                r.ExitCode = 1; r.Err = "需要管理员权限：请在 UAC 提示里点「是」启用提权代理。";
                return r;
            }
            string tmp = Path.Combine(Path.GetTempPath(), "qidian_task_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(tmp, xml, new UnicodeEncoding(false, true));
                return Run("/create /tn \"" + name + "\" /xml \"" + tmp + "\" /f", 25000);
            }
            catch (Exception ex)
            {
                r.ExitCode = -1; r.Err = ex.Message;
                return r;
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        static string TimeOf(TaskOptions o)
        {
            string s = o.Time;
            if (string.IsNullOrEmpty(s)) return "09:00";
            int c = s.IndexOf(':');
            if (c <= 0) return "09:00";
            int h, m;
            if (!int.TryParse(s.Substring(0, c), out h)) return "09:00";
            if (!int.TryParse(s.Substring(c + 1), out m)) m = 0;
            if (h < 0 || h > 23) h = 9;
            if (m < 0 || m > 59) m = 0;
            return h.ToString("00") + ":" + m.ToString("00");
        }

        static string DaysXml(string days)
        {
            string[] names = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
            var used = new bool[7];
            if (!string.IsNullOrEmpty(days))
            {
                foreach (var part in days.Split(','))
                {
                    int n;
                    if (int.TryParse(part.Trim(), out n) && n >= 1 && n <= 7) used[n - 1] = true;
                }
            }
            bool any = false;
            for (int i = 0; i < used.Length; i++) if (used[i]) { any = true; break; }
            if (!any) used[0] = true;
            var sb = new StringBuilder();
            for (int i = 0; i < 7; i++) if (used[i]) sb.Append("<").Append(names[i]).Append("/>");
            return sb.ToString();
        }
    }
}
