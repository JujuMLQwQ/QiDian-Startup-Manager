using System;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Xml;

namespace QiDian
{
    /// <summary>
    /// 上次开机花了多久。数据来自系统自带的「诊断-性能」日志事件 100（Windows 自己算好的 BootTime，
    /// 单位毫秒）。普通权限读不到这条日志，所以由提权代理读出来后落到数据目录的 boottime.txt，
    /// 主程序下次启动直接读缓存；缓存没有时再尝试直读日志（管理员权限下有效），都没有就显示「—」。
    /// </summary>
    public static class BootStats
    {
        public const string Channel = "Microsoft-Windows-Diagnostics-Performance/Operational";

        static bool _loaded;
        static double _seconds = -1;
        static DateTime? _when;

        static string CacheFile { get { return Path.Combine(AppPaths.DataDir, "boottime.txt"); } }

        public static double LastBootSeconds
        {
            get { if (!_loaded) Load(); return _seconds; }
        }

        public static DateTime? LastBootAt
        {
            get { if (!_loaded) Load(); return _when; }
        }

        /// <summary>界面直接用的文本：12.4 秒 / —</summary>
        public static string Text
        {
            get
            {
                double s = LastBootSeconds;
                if (s <= 0) return "—";
                return s.ToString(s < 10 ? "0.0" : "0", CultureInfo.CurrentCulture) + " " + I18n.T("秒");
            }
        }

        /// <summary>系统是否留下了开机耗时的记录；没有就只能显示本次已运行时长。</summary>
        public static bool HasBootTime { get { return LastBootSeconds > 0; } }

        /// <summary>兜底显示：这次开机到现在运行了多久（默认按精确时分秒）。</summary>
        public static string UptimeText
        {
            get { return FormatUptime(UptimeSeconds(), 0); }
        }

        /// <summary>
        /// 运行时长的两种样式，纯函数便于自检：
        /// mode 0 = 精确到秒的 HH:MM:SS（定宽补零，切换语言也不会把统计卡挤歪）；
        /// mode 1 = 只看到天，例如 3.2 d / 3.2 天。
        /// </summary>
        public static string FormatUptime(double seconds, int mode)
        {
            if (seconds < 0) seconds = 0;
            long t = (long)seconds;
            if (mode == 1)
            {
                double d = seconds / 86400.0;
                return d.ToString(d < 10 ? "0.0" : "0.#", CultureInfo.CurrentCulture) + " " + I18n.T("天");
            }
            long hh = t / 3600;
            int mm = (int)((t % 3600) / 60);
            int ss = (int)(t % 60);
            return hh.ToString("00", CultureInfo.InvariantCulture) + ":"
                 + mm.ToString("00", CultureInfo.InvariantCulture) + ":"
                 + ss.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>给悬停提示用的完整口径：X 天 X 小时 X 分 X 秒。</summary>
        public static string UptimeDetail(double seconds)
        {
            if (seconds < 0) seconds = 0;
            long t = (long)seconds;
            long d = t / 86400;
            long hh = (t % 86400) / 3600;
            long mm = (t % 3600) / 60;
            long ss = t % 60;
            string s = "";
            if (d > 0) s += d + " " + I18n.T("天") + " ";
            if (d > 0 || hh > 0) s += hh + " " + I18n.T("小时") + " ";
            if (d > 0 || hh > 0 || mm > 0) s += mm + " " + I18n.T("分钟") + " ";
            return s + ss + " " + I18n.T("秒");
        }

        public static double UptimeSeconds()
        {
            try { return GetTickCount64() / 1000.0; }
            catch { return Environment.TickCount / 1000.0; }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern ulong GetTickCount64();

        public static void Refresh() { _loaded = false; }

        static void Load()
        {
            _loaded = true;
            _seconds = -1;
            _when = null;
            double ms;
            DateTime when;
            if (TryReadCache(out ms, out when))
            {
                _seconds = ms / 1000.0;
                _when = when == DateTime.MinValue ? (DateTime?)null : when;
                return;
            }
            ms = ReadEventLogMs(out when);
            if (ms > 0)
            {
                _seconds = ms / 1000.0;
                _when = when == DateTime.MinValue ? (DateTime?)null : when;
            }
        }

        /// <summary>
        /// 直读「诊断-性能」日志最新一条 EventID=100 的 BootTime（毫秒）。
        /// 需要管理员权限；普通权限会抛未授权异常，返回 -1。broker 的 boot.time 命令复用这个方法。
        /// </summary>
        public static double ReadEventLogMs(out DateTime when)
        {
            when = DateTime.MinValue;
            try
            {
                var q = new EventLogQuery(Channel, PathType.LogName, "*[System[(EventID=100)]]");
                q.ReverseDirection = true;   // 只看最新一条
                using (var reader = new EventLogReader(q))
                {
                    var rec = reader.ReadEvent();
                    if (rec == null) return -1;
                    try
                    {
                        if (rec.TimeCreated.HasValue) when = rec.TimeCreated.Value;
                        string xml = rec.ToXml();
                        var doc = new XmlDocument();
                        doc.LoadXml(xml);
                        double ms = Pick(doc, "BootTime");
                        if (ms <= 0) ms = Pick(doc, "MainPathBootTime");
                        return ms;
                    }
                    finally { rec.Dispose(); }
                }
            }
            catch (Exception ex) { AppPaths.Log("读开机耗时失败：" + ex.Message); return -1; }
        }

        /// <summary>把提权读到的结果写进数据目录（便携版随 exe 走），供普通权限的下一次启动显示。</summary>
        public static void WriteCache(double milliseconds, DateTime when)
        {
            if (milliseconds <= 0) return;
            try
            {
                DateTime at = when == DateTime.MinValue ? DateTime.Now : when;
                string line = ((long)milliseconds).ToString(CultureInfo.InvariantCulture) + "|"
                            + at.Ticks.ToString(CultureInfo.InvariantCulture);
                File.WriteAllText(CacheFile, line, System.Text.Encoding.UTF8);
            }
            catch (Exception ex) { AppPaths.Log("写开机耗时缓存失败：" + ex.Message); }
        }

        static bool TryReadCache(out double ms, out DateTime when)
        {
            ms = -1;
            when = DateTime.MinValue;
            try
            {
                string f = CacheFile;
                if (!File.Exists(f)) return false;
                string[] p = File.ReadAllText(f).Trim().Split('|');
                if (p.Length == 0) return false;
                if (!double.TryParse(p[0], NumberStyles.Any, CultureInfo.InvariantCulture, out ms) || ms <= 0) return false;
                if (p.Length > 1)
                {
                    long ticks;
                    if (long.TryParse(p[1], NumberStyles.Any, CultureInfo.InvariantCulture, out ticks) && ticks > 0)
                        when = new DateTime(ticks, DateTimeKind.Local);
                }
                return true;
            }
            catch { ms = -1; return false; }
        }

        /// <summary>
        /// 后台刷新一次开机耗时：本进程是管理员就直读日志，否则问已经在线的提权代理要。
        /// 只复用现有 Broker 管道，不新开 UAC；代理不在线时静默放弃，界面继续显示兜底值。
        /// onUpdated 在拿到新数据后回调（调用方负责切回 UI 线程）。
        /// </summary>
        public static void RefreshAsync(Action onUpdated)
        {
            var t = new Thread(delegate ()
            {
                try
                {
                    double ms = -1;
                    DateTime when = DateTime.MinValue;
                    if (Priv.CanLocal)
                    {
                        ms = ReadEventLogMs(out when);
                    }
                    else
                    {
                        // 自动提权是异步的，最多等 5 秒让代理上线
                        for (int i = 0; i < 10 && !Priv.BrokerUp(); i++) Thread.Sleep(500);
                        if (Priv.BrokerUp())
                        {
                            string err;
                            var r = Broker.Call("boot.time", null, 8000, out err);
                            if (r != null && err == null)
                            {
                                object o;
                                string s = (r.TryGetValue("out", out o) && o != null) ? o.ToString() : "";
                                string[] p = s.Split('|');
                                if (p.Length == 2)
                                {
                                    double.TryParse(p[0], NumberStyles.Any, CultureInfo.InvariantCulture, out ms);
                                    long ticks;
                                    if (long.TryParse(p[1], NumberStyles.Any, CultureInfo.InvariantCulture, out ticks) && ticks > 0)
                                        when = new DateTime(ticks, DateTimeKind.Local);
                                }
                            }
                        }
                    }
                    if (ms <= 0) return;
                    WriteCache(ms, when);
                    Refresh();
                    if (onUpdated != null) onUpdated();
                }
                catch (Exception ex) { AppPaths.Log(ex, "刷新开机耗时"); }
            });
            t.IsBackground = true;
            t.Start();
        }

        static double Pick(XmlDocument doc, string name)
        {
            try
            {
                foreach (XmlNode n in doc.GetElementsByTagName("Data"))
                {
                    var a = n.Attributes == null ? null : n.Attributes["Name"];
                    if (a == null || a.Value != name) continue;
                    double v;
                    if (double.TryParse(n.InnerText, NumberStyles.Any, CultureInfo.InvariantCulture, out v)) return v;
                }
            }
            catch { }
            return -1;
        }
    }
}
