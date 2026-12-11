using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace QiDian
{
    /// <summary>托管项：由启点代管的启动目标，系统里只留一条启点守护。</summary>
    public class HostedItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
        public string Args { get; set; }
        public string WorkDir { get; set; }
        public int Delay { get; set; }
        public bool Enabled { get; set; }
        public bool RunAsAdmin { get; set; }
        public bool Minimized { get; set; }
        /// <summary>目标是一整条命令行（cmd / powershell / 批处理），用 cmd /c 执行。</summary>
        public bool Shell { get; set; }
        /// <summary>完全隐藏窗口，连任务栏都不出现。</summary>
        public bool Hidden { get; set; }
        /// <summary>启动失败后重试几次（默认 0 次）。</summary>
        public int RetryCount { get; set; }
        /// <summary>每次重试前等几秒（默认 30）。</summary>
        public int RetrySeconds { get; set; }
        /// <summary>仅在联网时启动：离线就跳过这一轮，等下次联网再试。</summary>
        public bool Network { get; set; }
        public int LaunchMs { get; set; }   // 最近几次拉起耗时的平均值（毫秒），用来给列表按启动影响排序
        public string Created { get; set; }
        public string LastRun { get; set; }
        public string Note { get; set; }
    }

    public static class HostedSource
    {
        public static readonly string RunValueName = "QiDian";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        // 实测耗时单独存一个 append-only 文件，不并进 hosted.json：
        // 主窗口、守护进程、提权代理各有各的列表快照，写回 json 会互相覆盖（v1.12.0 踩过这个坑）。
        static readonly object _histLock = new object();
        static string HistoryFile { get { return Path.Combine(AppPaths.DataDir, "launchms.txt"); } }

        /// <summary>追加一条实测耗时；文件最多保留 400 行，避免无限增长。</summary>
        static void RecordLaunch(string id, int ms)
        {
            if (string.IsNullOrEmpty(id) || ms <= 0) return;
            try
            {
                lock (_histLock)
                {
                    string f = HistoryFile;
                    var lines = File.Exists(f)
                        ? new List<string>(File.ReadAllLines(f))
                        : new List<string>();
                    lines.Add(id + "," + ms);
                    if (lines.Count > 400) lines.RemoveRange(0, lines.Count - 400);
                    File.WriteAllLines(f, lines.ToArray());
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "记录托管启动耗时"); }
        }

        /// <summary>取某个托管项最近 take 次实测的平均值；没有记录返回 0。</summary>
        public static int AverageLaunchMs(string id, int take)
        {
            if (string.IsNullOrEmpty(id) || take <= 0) return 0;
            try
            {
                lock (_histLock)
                {
                    string f = HistoryFile;
                    if (!File.Exists(f)) return 0;
                    string[] lines = File.ReadAllLines(f);
                    var vals = new List<int>();
                    for (int i = lines.Length - 1; i >= 0 && vals.Count < take; i--)
                    {
                        string[] p = lines[i].Split(',');
                        if (p.Length != 2 || p[0] != id) continue;
                        int v;
                        if (int.TryParse(p[1], out v) && v > 0) vals.Add(v);
                    }
                    if (vals.Count == 0) return 0;
                    long sum = 0;
                    foreach (int v in vals) sum += v;
                    return (int)(sum / vals.Count);
                }
            }
            catch { return 0; }
        }

        public static List<HostedItem> Load()
        {
            var list = Json.Load<List<HostedItem>>(AppPaths.HostedFile);
            if (list == null) list = new List<HostedItem>();
            foreach (var it in list)
            {
                if (string.IsNullOrEmpty(it.Id)) it.Id = Guid.NewGuid().ToString("N");
            }
            return list;
        }

        public static void Save(List<HostedItem> list)
        {
            Json.Save(AppPaths.HostedFile, list);
        }

        public static List<StartupEntry> Scan()
        {
            var res = new List<StartupEntry>();
            foreach (var it in Load())
            {
                res.Add(new StartupEntry
                {
                    Id = "hosted|" + it.Id,
                    Name = it.Name,
                    Command = it.Shell ? "cmd /c " + CommandLine(it) : Cmd.Build(it.Path, it.Args),
                    Location = it.Delay > 0 ? "启点托管 · 延迟 " + it.Delay + " 秒" : "启点托管 · 立即",
                    Kind = SourceKind.Hosted,
                    Scope = "用户",
                    NeedsAdmin = false,
                    ItemPath = it.Id,
                    WorkDir = it.WorkDir,
                    Args = it.Args,
                    Delay = it.Delay,
                    RunAsAdmin = it.RunAsAdmin,
                    Disabled = !it.Enabled,
                    TaskTrigger = it.RunAsAdmin ? "管理员" : null
                });
            }
            return res;
        }

        public static bool SetEnabled(StartupEntry e, bool enable)
        {
            var list = Load();
            string id = e.ItemPath;
            foreach (var it in list)
            {
                if (it.Id == id) { it.Enabled = enable; Save(list); return true; }
            }
            return false;
        }

        public static bool Delete(StartupEntry e)
        {
            var list = Load();
            int n = list.RemoveAll(x => x.Id == e.ItemPath);
            if (n > 0) { Save(list); return true; }
            return false;
        }

        /// <summary>托管项的命令行：Path 是程序或整条命令，Args 追加在后。</summary>
        public static string CommandLine(HostedItem it)
        {
            if (it == null) return "";
            if (string.IsNullOrEmpty(it.Args)) return it.Path ?? "";
            return (it.Path ?? "") + " " + it.Args;
        }

        /// <summary>当前是否有可用的网络连接（系统认定「已连接」就算）。</summary>
        public static bool NetworkUp()
        {
            try { return System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable(); }
            catch { return true; }
        }

        public static HostedItem Add(string name, string path, string args, string workDir, int delay, bool admin, bool minimized, bool enabled, bool shell = false, bool hidden = false, int retryCount = 0, int retrySeconds = 30, bool network = false)
        {
            var list = Load();
            var it = new HostedItem
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(path) : name,
                Path = path,
                Args = args,
                WorkDir = workDir,
                Delay = delay,
                RunAsAdmin = admin,
                Minimized = minimized,
                Shell = shell,
                Hidden = hidden,
                RetryCount = retryCount,
                RetrySeconds = retrySeconds > 0 ? retrySeconds : 30,
                Network = network,
                Enabled = enabled,
                Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };
            list.Add(it);
            Save(list);
            return it;
        }

        public static bool Update(string id, HostedItem newItem)
        {
            var list = Load();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id == id)
                {
                    newItem.Id = id;
                    list[i] = newItem;
                    Save(list);
                    return true;
                }
            }
            return false;
        }

        public static HostedItem Get(string id)
        {
            foreach (var it in Load()) if (it.Id == id) return it;
            return null;
        }

        public static bool Launch(HostedItem it, bool manual)
        {
            try
            {
                if (string.IsNullOrEmpty(it.Path))
                {
                    AppPaths.Log("托管项目标为空: " + it.Name);
                    return false;
                }
                // 离线就跳过（手动点「立即运行」不受这个限制）
                if (it.Network && !manual && !NetworkUp())
                {
                    AppPaths.Log("托管项跳过（当前没有网络）: " + it.Name);
                    return false;
                }
                // 命令行模式（cmd / powershell / 批处理）不校验文件是否存在，交给命令行自己解析
                if (!it.Shell && !File.Exists(it.Path))
                {
                    AppPaths.Log("托管项目标不存在: " + it.Path);
                    return false;
                }

                ProcessStartInfo psi;
                string wd = it.WorkDir;
                if (it.Shell)
                {
                    psi = new ProcessStartInfo("cmd.exe");
                    // /c 后面整条命令原样交给 cmd；引号由命令自己负责，这里不再加壳
                    psi.Arguments = "/c " + CommandLine(it);
                    if (string.IsNullOrEmpty(wd)) wd = null;
                }
                else
                {
                    // 目标本身是脚本时（.ps1/.vbs/.bat/.py…），双击式启动只会进记事本，这里换成对应宿主
                    string host, hostArgs;
                    if (Cmd.TryScriptHost(it.Path, it.Args ?? "", out host, out hostArgs))
                    {
                        psi = new ProcessStartInfo(host);
                        psi.Arguments = hostArgs;
                    }
                    else
                    {
                        psi = new ProcessStartInfo(it.Path);
                        psi.Arguments = it.Args ?? "";
                    }
                    if (string.IsNullOrEmpty(wd)) wd = Path.GetDirectoryName(it.Path);
                }
                if (!string.IsNullOrEmpty(wd) && Directory.Exists(wd)) psi.WorkingDirectory = wd;
                // 提权只能走 shell 执行；普通命令行模式用隐藏窗口，避免每次弹黑框
                psi.UseShellExecute = it.RunAsAdmin || !it.Shell;
                if (it.RunAsAdmin) psi.Verb = "runas";
                else if (it.Shell) psi.CreateNoWindow = true;
                if (it.Hidden) psi.WindowStyle = ProcessWindowStyle.Hidden;
                else if (it.Minimized) psi.WindowStyle = it.Shell && !it.RunAsAdmin ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Minimized;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var proc = Process.Start(psi);
                // 只等一小会儿：GUI 进程等到输入就绪就是真实启动耗时，控制台/脚本等不到就记已用时间
                if (proc != null)
                {
                    try { proc.WaitForInputIdle(1200); } catch { }
                    int spent = (int)watch.ElapsedMilliseconds;
                    if (spent > 0 && spent < 120000)
                    {
                        RecordLaunch(it.Id, spent);
                        // 排序用最近几次的平均，避免某一次卡顿把条目长期顶到最前面
                        it.LaunchMs = AverageLaunchMs(it.Id, 5);
                    }
                }

                it.LastRun = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                var list = Load();
                for (int i = 0; i < list.Count; i++) if (list[i].Id == it.Id) { list[i].LastRun = it.LastRun; list[i].LaunchMs = it.LaunchMs; }
                Save(list);
                AppPaths.Log("托管启动 " + it.Name + " => " + (it.Shell ? "cmd /c " + CommandLine(it) : it.Path));
                return true;
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "HostedSource.Launch " + it.Name);
                return false;
            }
        }

        /// <summary>启动失败按配置重试：每次隔 RetrySeconds 秒，最多 RetryCount 次，后台线程里等，不挡界面。</summary>
        public static void LaunchWithRetry(HostedItem it, bool manual)
        {
            if (it == null) return;
            if (Launch(it, manual)) return;
            int times = it.RetryCount;
            if (times <= 0) return;
            int wait = (it.RetrySeconds > 0 ? it.RetrySeconds : 30) * 1000;
            var t = new Thread(delegate ()
            {
                for (int i = 1; i <= times; i++)
                {
                    Thread.Sleep(wait);
                    AppPaths.Log("托管启动失败，第 " + i + " 次重试：" + it.Name);
                    if (Launch(it, manual)) return;
                }
                AppPaths.Log("托管启动重试用尽，放弃：" + it.Name);
            });
            t.IsBackground = true;
            t.Start();
        }

        // ---------------- 自身注册 ----------------

        public static bool IsSelfRegistered()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k == null) return false;
                    string v = k.GetValue(RunValueName) as string;
                    return !string.IsNullOrEmpty(v);
                }
            }
            catch { return false; }
        }

        public static bool RegisterSelf()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    k.SetValue(RunValueName, "\"" + AppPaths.ExePath + "\" --daemon", Microsoft.Win32.RegistryValueKind.String);
                }
                AppPaths.Log("已注册启点守护到开机启动");
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "RegisterSelf"); return false; }
        }

        public static bool UnregisterSelf()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k != null) k.DeleteValue(RunValueName, false);
                }
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "UnregisterSelf"); return false; }
        }

        // ---------------- 守护 ----------------

        /// <summary>按延迟顺序拉起所有启用项，全部拉起后返回。</summary>
        public static void RunDaemon()
        {
            AppPaths.Log("守护进程启动 pid=" + Process.GetCurrentProcess().Id);
            var list = Load();
            var todo = new List<HostedItem>();
            foreach (var it in list)
            {
                if (!it.Enabled) continue;
                if (string.IsNullOrEmpty(it.Path) || !File.Exists(it.Path)) { AppPaths.Log("跳过缺失项 " + it.Name); continue; }
                todo.Add(it);
            }
            todo.Sort((a, b) => a.Delay.CompareTo(b.Delay));

            var sw = Stopwatch.StartNew();
            foreach (var it in todo)
            {
                long target = (long)it.Delay * 1000L;
                long wait = target - sw.ElapsedMilliseconds;
                if (wait > 0) Thread.Sleep((int)wait);
                LaunchWithRetry(it, false);
            }
            AppPaths.Log("守护进程完成，共拉起 " + todo.Count + " 项，耗时 " + sw.ElapsedMilliseconds + "ms");
        }
    }
}
