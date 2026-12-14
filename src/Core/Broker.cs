using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace QiDian
{
    /// <summary>
    /// 提权代理。用户不需要再「以管理员身份重启启点」：
    /// 一个常驻的高权限实例（--broker）在后台开命名管道，普通权限的主窗口把特权写操作交给它执行。
    ///
    /// 安全边界：
    /// 1) 管道 ACL 只给当前用户，Deny NetworkSid，远端连不上；
    /// 2) 服务端用 GetNamedPipeClientProcessId 取真实客户端 PID，再核对映像名与产品名，
    ///    同机别的程序就算知道管道名也调不动；
    /// 3) 操作是白名单式的，不是「随便跑条命令」：注册表只认启动项那几条键，文件只认启动文件夹与数据目录。
    /// </summary>
    public static class Broker
    {
        public const string PipeName = "QiDianBroker.v1";
        public const string Switch = "--broker";

        static volatile bool _stopping;

        // ───────────────────────── 服务端 ─────────────────────────

        public static void Run()
        {
            Priv.InBroker = true;
            bool created;
            using (var mtx = new Mutex(true, @"Local\QiDianBrokerMutex", out created))
            {
                if (!created)
                {
                    AppPaths.Log("提权代理：已有一个实例在跑，本进程退出");
                    return;
                }
                AppPaths.Log("提权代理启动 pid=" + Process.GetCurrentProcess().Id);
                EnsureLogonTask();
                while (!_stopping)
                {
                    NamedPipeServerStream srv = null;
                    try
                    {
                        srv = CreateServer();
                        srv.WaitForConnection();
                        var t = new Thread(delegate () { Serve(srv); });
                        t.IsBackground = true;
                        t.Start();
                    }
                    catch (Exception ex)
                    {
                        AppPaths.Log(ex, "提权代理 等待连接");
                        try { if (srv != null) srv.Dispose(); } catch { }
                        Thread.Sleep(200);
                    }
                }
                AppPaths.Log("提权代理退出");
            }
        }

        static NamedPipeServerStream CreateServer()
        {
            var sec = new PipeSecurity();
            var me = WindowsIdentity.GetCurrent().User;
            sec.AddAccessRule(new PipeAccessRule(me, PipeAccessRights.FullControl, AccessControlType.Allow));
            try
            {
                var net = new SecurityIdentifier(WellKnownSidType.NetworkSid, null);
                sec.AddAccessRule(new PipeAccessRule(net, PipeAccessRights.FullControl, AccessControlType.Deny));
            }
            catch { }
            return new NamedPipeServerStream(PipeName, PipeDirection.InOut, 4,
                PipeTransmissionMode.Byte, PipeOptions.None, 8192, 8192, sec);
        }

        static void Serve(NamedPipeServerStream srv)
        {
            try
            {
                using (srv)
                using (var rd = new StreamReader(srv, new UTF8Encoding(false)))
                using (var wr = new StreamWriter(srv, new UTF8Encoding(false)))
                {
                    wr.AutoFlush = true;
                    bool verified = false;
                    string line;
                    // 一条连接可以连续发多条请求：客户端每次 Call 都会新开连接，
                    // 这里做成循环也能让「同一进程连续几次提权写」少开几次管道。
                    while ((line = rd.ReadLine()) != null)
                    {
                        if (line.Length == 0) continue;
                        if (!verified)
                        {
                            string why = VerifyClient(srv);
                            if (why != null)
                            {
                                AppPaths.Log("提权代理：拒绝客户端（" + why + "）");
                                wr.WriteLine(Resp(false, why, "", 0));
                                return;
                            }
                            verified = true;
                        }

                        var req = Json.LoadFromString<Dictionary<string, object>>(line);
                        string op = Priv.Str(req, "op", "");
                        Dictionary<string, object> args = null;
                        object raw;
                        if (req != null && req.TryGetValue("args", out raw)) args = raw as Dictionary<string, object>;
                        if (args == null) args = new Dictionary<string, object>();

                        string err = null;
                        string output = "";
                        int code = 0;
                        try
                        {
                            if (op == "quit") _stopping = true;
                            else Dispatch(op, args, ref output, ref code, ref err);
                        }
                        catch (Exception ex)
                        {
                            AppPaths.Log(ex, "提权代理 " + op);
                            err = ex.Message;
                        }
                        wr.WriteLine(Resp(err == null, err, output, code));
                        wr.Flush();
                        if (_stopping)
                        {
                            Thread.Sleep(120);
                            Environment.Exit(0);
                        }
                    }
                }
            }
            // 客户端把请求发完就退出时，管道会以 「管道已中断」 收尾——这是正常断连，不写日志
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex) { AppPaths.Log(ex, "提权代理 会话"); }
        }

        static string Resp(bool ok, string err, string output, int code)
        {
            var d = new Dictionary<string, object>();
            d["ok"] = ok;
            d["err"] = err ?? "";
            d["out"] = output ?? "";
            d["code"] = code;
            return Json.ToText(d);
        }

        // ───────────────────────── 客户端校验 ─────────────────────────

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetNamedPipeClientProcessId(IntPtr pipe, out uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder name, ref uint size);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);

        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        /// <summary>核对连上来的是不是启点自己：映像文件名一致 + 产品名一致。返回 null 表示放行。</summary>
        static string VerifyClient(NamedPipeServerStream srv)
        {
            uint pid;
            try
            {
                if (!GetNamedPipeClientProcessId(srv.SafePipeHandle.DangerousGetHandle(), out pid))
                    return "拿不到客户端 PID";
            }
            catch (Exception ex) { return "取客户端 PID 失败：" + ex.Message; }

            string img = ImagePathOf(pid);
            if (string.IsNullOrEmpty(img)) return "读不到客户端映像路径";

            string mine = AppPaths.ExePath;
            if (!string.Equals(Path.GetFileName(img), Path.GetFileName(mine), StringComparison.OrdinalIgnoreCase))
                return "映像名不符：" + img;

            try
            {
                var a = FileVersionInfo.GetVersionInfo(mine);
                var b = FileVersionInfo.GetVersionInfo(img);
                if (!string.IsNullOrEmpty(a.ProductName)
                    && !string.Equals(a.ProductName, b.ProductName, StringComparison.Ordinal))
                    return "产品名不符：" + img;
            }
            catch { }
            return null;
        }

        static string ImagePathOf(uint pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                uint size = 1024;
                if (!QueryFullProcessImageName(h, 0, sb, ref size)) return null;
                return sb.ToString();
            }
            finally { CloseHandle(h); }
        }

        // ───────────────────────── 操作白名单 ─────────────────────────

        static readonly string[] RegAllow =
        {
            "Software\\Microsoft\\Windows\\CurrentVersion\\Run",
            "Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce",
            "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run",
            "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\RunOnce",
            "SOFTWARE\\Wow6432Node\\Microsoft\\Windows\\CurrentVersion\\Run",
            "SOFTWARE\\Wow6432Node\\Microsoft\\Windows\\CurrentVersion\\RunOnce",
            "Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer\\Run",
            "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer\\Run",
            "Software\\QiDian\\Quarantine",
            "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved",
            "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved"
        };

        static bool RegAllowed(string hive, string key)
        {
            if (hive != "HKCU" && hive != "HKLM") return false;
            if (string.IsNullOrEmpty(key)) return false;
            string k = key.Trim('\\');
            for (int i = 0; i < RegAllow.Length; i++)
            {
                if (string.Equals(k, RegAllow[i], StringComparison.OrdinalIgnoreCase)) return true;
                if (k.StartsWith(RegAllow[i] + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static bool FileAllowed(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string p;
            try { p = Path.GetFullPath(path); } catch { return false; }
            string[] roots = new string[]
            {
                FolderSource.CommonStartup,
                FolderSource.UserStartup,
                AppPaths.DataDir
            };
            for (int i = 0; i < roots.Length; i++)
            {
                if (string.IsNullOrEmpty(roots[i])) continue;
                string r;
                try { r = Path.GetFullPath(roots[i]).TrimEnd('\\'); } catch { continue; }
                if (p.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static void Dispatch(string op, Dictionary<string, object> a,
            ref string output, ref int code, ref string err)
        {
            string hive = Priv.Str(a, "hive", "");
            string key = Priv.Str(a, "key", "");
            string name = Priv.Str(a, "name", "");
            string data = Priv.Str(a, "data", "");

            switch (op)
            {
                case "ping":
                    output = "pong " + AppPaths.ExePath;
                    return;

                // 只读：提权读「诊断-性能」日志的开机耗时，把毫秒数与事件时间回给主程序落盘。
                // 不写任何文件、不改设置，主程序自己写 AppPaths.DataDir，便携版也能用。
                case "boot.time":
                    {
                        DateTime when;
                        double ms = BootStats.ReadEventLogMs(out when);
                        output = ((long)ms).ToString() + "|"
                               + (when == DateTime.MinValue ? 0L : when.Ticks).ToString();
                        code = ms > 0 ? 0 : 1;
                        return;
                    }

                // 服务启动类型：保护开启时只允许自动(2) / 手动(3) 且锁关键服务；关闭保护后按请求里的 unlocked 放行 4=禁用。
                // 不执行 sc.exe、不删除服务，也不接受任意命令名，保持「操作白名单式」的提权边界。
                case "svc.start":
                    if (!ServiceSource.ApplySet(a)) { err = "调整服务启动类型失败（关键服务、名称非法或权限不足）"; return; }
                    return;

                // 服务运行态控制：动作白名单 + ValidName + 受保护服务校验在 ServiceControl.Apply 里按 unlocked 再校验一次。
                // 不改变启动类型、不删除服务，也不执行 sc.exe。
                case "svc.control":
                    {
                        string reason;
                        if (!ServiceControl.Apply(a, out reason)) { err = "服务控制失败：" + reason; return; }
                        return;
                    }

                case "reg.set":
                case "reg.write":
                    if (!RegAllowed(hive, key)) { err = "注册表键不在白名单：" + hive + "\\" + key; return; }
                    if (!RegistrySource.Write(hive, key, name, data)) { err = "写入注册表失败"; return; }
                    return;

                case "reg.bytes":
                    if (!RegAllowed(hive, key)) { err = "注册表键不在白名单：" + hive + "\\" + key; return; }
                    if (!RegistrySource.WriteBytes(hive, key, name, data)) { err = "写入注册表失败"; return; }
                    return;

                case "reg.del":
                    if (!RegAllowed(hive, key)) { err = "注册表键不在白名单：" + hive + "\\" + key; return; }
                    if (!RegistrySource.DeleteValue(hive, key, name)) { err = "删除注册表值失败"; return; }
                    return;

                case "reg.toggle":
                    if (!RegistrySource.ApplyToggle(a)) { err = "切换注册表启动项失败"; return; }
                    return;

                case "reg.remove":
                    if (!RegistrySource.ApplyDelete(a)) { err = "删除注册表启动项失败"; return; }
                    return;

                case "folder.toggle":
                    if (!FolderSource.ApplyToggle(a)) { err = "切换启动文件夹项失败"; return; }
                    return;

                case "folder.delete":
                    if (!FolderSource.ApplyDelete(a)) { err = "删除启动文件夹项失败"; return; }
                    return;

                case "shortcut.create":
                    if (!FolderSource.ApplyCreate(a)) { err = "创建快捷方式失败"; return; }
                    return;

                case "file.move":
                    {
                        string from = Priv.Str(a, "from", "");
                        string to = Priv.Str(a, "to", "");
                        if (!FileAllowed(from) || !FileAllowed(to)) { err = "路径不在白名单"; return; }
                        if (File.Exists(to) && Priv.Bool(a, "overwrite", true)) File.Delete(to);
                        File.Move(from, to);
                        return;
                    }

                case "file.delete":
                    {
                        string path = Priv.Str(a, "path", "");
                        if (!FileAllowed(path)) { err = "路径不在白名单：" + path; return; }
                        if (File.Exists(path)) File.Delete(path);
                        return;
                    }

                case "file.mkdir":
                    {
                        string path = Priv.Str(a, "path", "");
                        if (!FileAllowed(path)) { err = "路径不在白名单：" + path; return; }
                        Directory.CreateDirectory(path);
                        return;
                    }

                case "task.cmd":
                    {
                        string args = Priv.Str(a, "args", "");
                        string low = args.ToLowerInvariant();
                        if (low.IndexOf("/create") < 0 && low.IndexOf("/delete") < 0
                            && low.IndexOf("/change") < 0 && low.IndexOf("/run") < 0)
                        {
                            err = "任务计划只允许 create/delete/change/run：" + args;
                            return;
                        }
                        var r = TaskSource.Run(args, 25000);
                        output = r.Out + r.Err;
                        code = r.ExitCode;
                        if (!r.Ok) err = (r.Err.Trim().Length > 0 ? r.Err.Trim() : ("退出码 " + r.ExitCode));
                        return;
                    }

                default:
                    err = "未知操作：" + op;
                    return;
            }
        }

        // ───────────────────────── 客户端 ─────────────────────────

        public static bool Ping(int timeoutMs)
        {
            string err;
            var r = Call("ping", null, timeoutMs, out err);
            if (r == null) return false;
            object ok;
            return r.TryGetValue("ok", out ok) && Priv.ToBool(ok);
        }

        public static Dictionary<string, object> Call(string op, Dictionary<string, object> args, int timeoutMs, out string err)
        {
            err = null;
            NamedPipeClientStream cli = null;
            try
            {
                cli = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut);
                cli.Connect(Math.Max(300, timeoutMs));

                var req = new Dictionary<string, object>();
                req["op"] = op;
                req["args"] = args ?? new Dictionary<string, object>();
                string line = Json.ToText(req);

                NamedPipeClientStream target = cli;
                var killer = new Thread(delegate ()
                {
                    Thread.Sleep(timeoutMs);
                    try { target.Dispose(); } catch { }
                });
                killer.IsBackground = true;
                killer.Start();

                var wr = new StreamWriter(cli, new UTF8Encoding(false));
                wr.AutoFlush = true;
                wr.WriteLine(line);

                var rd = new StreamReader(cli, new UTF8Encoding(false));
                string resp = rd.ReadLine();
                if (string.IsNullOrEmpty(resp)) { err = "提权代理没有回应"; return null; }
                var d = Json.LoadFromString<Dictionary<string, object>>(resp);
                if (d == null) { err = "提权代理回应无法解析"; return null; }
                object okObj;
                if (d.TryGetValue("ok", out okObj) && !Priv.ToBool(okObj))
                {
                    object e;
                    if (d.TryGetValue("err", out e) && e != null) err = e.ToString();
                    if (string.IsNullOrEmpty(err)) err = "提权操作失败";
                }
                return d;
            }
            catch (Exception ex)
            {
                err = (ex is IOException || ex is TimeoutException) ? "提权代理超时或已退出" : ex.Message;
                return null;
            }
            finally
            {
                try { if (cli != null) cli.Dispose(); } catch { }
            }
        }

        /// <summary>
        /// 把代理拉起来：先看能不能借登录任务（它是 HighestAvailable，普通权限也能触发，
        /// 全程不弹 UAC）；实在没有任务才退回一次 UAC。
        /// </summary>
        public static bool StartElevated()
        {
            if (!CanLocalNow() && SelfStart.IsTaskInstalled() && SelfStart.TriggerTask())
            {
                for (int i = 0; i < 10; i++)
                {
                    Thread.Sleep(250);
                    if (Ping(400)) { AppPaths.Log("提权代理：由登录任务静默拉起"); return true; }
                }
                AppPaths.Log("提权代理：登录任务触发后没等到管道，改用 UAC");
            }
            try
            {
                var psi = new ProcessStartInfo();
                psi.FileName = AppPaths.ExePath;
                psi.Arguments = Switch;
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch (Win32Exception ex)
            {
                AppPaths.Log("拉起提权代理被取消：" + ex.NativeErrorCode);
                return false;
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "拉起提权代理");
                return false;
            }

            for (int i = 0; i < 30; i++)
            {
                Thread.Sleep(300);
                if (Ping(500)) return true;
            }
            AppPaths.Log("提权代理启动超时");
            return false;
        }

        static bool CanLocalNow()
        {
            try { return Priv.CanLocal; } catch { return false; }
        }

        /// <summary>
        /// 代理一起来就把「登录时以最高权限拉起自己」的任务补好：没建过就建，路径换了或参数还是旧的
        /// --minimized 就重写。用户只在第一次给一次 UAC，之后开机就是管理员代理在等了。
        /// </summary>
        static void EnsureLogonTask()
        {
            try
            {
                if (!SelfStart.IsTaskInstalled())
                {
                    AppPaths.Log(SelfStart.CreateTask() ? "提权代理：已登记登录任务" : "提权代理：登记登录任务失败");
                    return;
                }
                string cmd = SelfStart.TaskCommand();
                string args = SelfStart.TaskArgsValue();
                if (SelfStart.TaskMatchesExe(cmd) && SelfStart.TaskMatchesArgs()) return;
                bool done = SelfStart.CreateTask();
                AppPaths.Log("提权代理：登录任务已重写为 " + AppPaths.ExePath + " " + SelfStart.TaskArgs
                    + "（原为 " + cmd + " " + args + "）→ " + done);
            }
            catch (Exception ex) { AppPaths.Log(ex, "提权代理 登记登录任务"); }
        }
    }
}
