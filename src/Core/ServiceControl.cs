using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace QiDian
{
    /// <summary>
    /// 服务运行态控制：启动 / 停止 / 重启当前实例。
    ///
    /// 边界（v1.15.0 服务深化红线）：只控制运行状态，不改启动类型、不设禁用、不删除服务、
    /// 不执行 sc.exe；动作是白名单，服务名过 ValidName，关键服务白名单一律拒绝。
    /// 提权仍走 Broker.Run() 现有命名管道，新增的 svc.control 命令在代理侧再做一次同样校验。
    ///
    /// 兼容性：advapi32.dll 的 SCM API 自 Windows 7 SP1 起可用，不需要
    /// System.ServiceProcess.dll，build.sh 的 -r 引用列表不变。
    /// </summary>
    public static class ServiceControl
    {
        const uint SC_MANAGER_CONNECT = 0x0001;
        const uint SERVICE_QUERY_STATUS = 0x0004;
        const uint SERVICE_START = 0x0010;
        const uint SERVICE_STOP = 0x0020;
        const int SERVICE_CONTROL_STOP = 0x0001;
        const int SERVICE_STOPPED = 1;
        const int SERVICE_RUNNING = 4;
        const int ERROR_SERVICE_NOT_ACTIVE = 1062;
        const int ERROR_SERVICE_ALREADY_RUNNING = 1056;

        [StructLayout(LayoutKind.Sequential)]
        struct SERVICE_STATUS
        {
            public int dwServiceType;
            public int dwCurrentState;
            public int dwControlsAccepted;
            public int dwWin32ExitCode;
            public int dwServiceSpecificExitCode;
            public int dwCheckPoint;
            public int dwWaitHint;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr OpenSCManager(string machine, string database, uint access);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr OpenService(IntPtr sc, string name, uint access);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool CloseServiceHandle(IntPtr h);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool StartService(IntPtr h, int argc, IntPtr argv);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool ControlService(IntPtr h, int control, out SERVICE_STATUS status);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool QueryServiceStatus(IntPtr h, out SERVICE_STATUS status);

        /// <summary>纯函数：只接受三种固定动作，不接收任意命令。</summary>
        public static bool ValidAction(string action)
        {
            return action == "start" || action == "stop" || action == "restart";
        }

        /// <summary>主程序入口：自己有权限就本地做，否则交给提权代理。</summary>
        public static bool Request(string action, string name, out string err)
        {
            err = null;
            if (!ServiceSource.ValidName(name) || ServiceSource.Guarded(name)) { err = "受保护或非法服务"; return false; }
            if (!ValidAction(action)) { err = "不支持的服务控制动作"; return false; }
            var a = new Dictionary<string, object>();
            a["name"] = name;
            a["action"] = action;
            // 提权代理是独立进程，不依赖它自己的 Settings。
            a["unlocked"] = Settings.Current.ServiceProtection ? 0 : 1;
            if (Priv.CanLocal) return Apply(a, out err);
            bool ok = Priv.ExecBool("svc.control", a, out err);
            if (!ok && string.IsNullOrEmpty(err)) err = "服务控制失败";
            return ok;
        }

        /// <summary>真正操作 SCM 的实现：本地调用与提权代理共用，代理侧同样过白名单。</summary>
        internal static bool Apply(Dictionary<string, object> a, out string reason)
        {
            reason = "";
            string name = Priv.Str(a, "name", "");
            string action = Priv.Str(a, "action", "");
            int unlocked = Priv.Int(a, "unlocked", 0);
            if (!ServiceSource.ValidName(name) || (unlocked == 0 && ServiceSource.IsCritical(name))) { reason = "受保护或非法服务"; return false; }
            if (!ValidAction(action)) { reason = "不支持的服务控制动作"; return false; }

            IntPtr sc = IntPtr.Zero;
            IntPtr svc = IntPtr.Zero;
            try
            {
                sc = OpenSCManager(null, null, SC_MANAGER_CONNECT);
                if (sc == IntPtr.Zero) { reason = "OpenSCManager 失败 " + Marshal.GetLastWin32Error(); return false; }
                // 只申请本次动作需要的最小权限：查询状态 + 启动 + 停止
                svc = OpenService(sc, name, SERVICE_QUERY_STATUS | SERVICE_START | SERVICE_STOP);
                if (svc == IntPtr.Zero) { reason = "OpenService 失败 " + Marshal.GetLastWin32Error(); return false; }

                if (action == "stop" || action == "restart")
                {
                    SERVICE_STATUS st;
                    if (!ControlService(svc, SERVICE_CONTROL_STOP, out st))
                    {
                        int e = Marshal.GetLastWin32Error();
                        // 本来就没在跑：停止 / 重启都视为幂等成功，状态没有变化
                        bool notActiveOk = e == ERROR_SERVICE_NOT_ACTIVE
                                           && (action == "restart" || action == "stop");
                        if (!notActiveOk) { reason = "停止服务失败 " + e; return false; }
                    }
                    else if (!WaitState(svc, SERVICE_STOPPED, 15000))
                    { reason = "等待服务停止超时"; return false; }
                }

                if (action == "start" || action == "restart")
                {
                    if (!StartService(svc, 0, IntPtr.Zero))
                    {
                        int e = Marshal.GetLastWin32Error();
                        // 已经在运行：视为成功，不重复启动
                        if (e != ERROR_SERVICE_ALREADY_RUNNING)
                        { reason = "启动服务失败 " + e; return false; }
                    }
                    else if (!WaitState(svc, SERVICE_RUNNING, 15000))
                    { reason = "等待服务启动超时"; return false; }
                }

                AppPaths.Log("服务控制 " + name + " · " + action + " 完成");
                return true;
            }
            catch (Exception ex) { reason = ex.Message; AppPaths.Log(ex, "ServiceControl.Apply"); return false; }
            finally
            {
                if (svc != IntPtr.Zero) CloseServiceHandle(svc);
                if (sc != IntPtr.Zero) CloseServiceHandle(sc);
            }
        }

        /// <summary>轮询状态直到目标态或超时；不用 Sleep 一次到底，避免服务启动慢时误判。</summary>
        static bool WaitState(IntPtr h, int want, int timeoutMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                SERVICE_STATUS st;
                if (!QueryServiceStatus(h, out st)) return false;
                if (st.dwCurrentState == want) return true;
                Thread.Sleep(180);
            }
            return false;
        }
    }
}
