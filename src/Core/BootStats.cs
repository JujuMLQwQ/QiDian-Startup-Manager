using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Xml;

namespace QiDian
{
    /// <summary>
    /// 上次开机花了多久。数据来自系统自带的「诊断-性能」日志事件 100（Windows 自己算好的 BootTime，
    /// 单位毫秒），读不到就返回 -1，界面显示「—」。纯读，不改任何设置。
    /// </summary>
    public static class BootStats
    {
        public const string Channel = "Microsoft-Windows-Diagnostics-Performance/Operational";

        static bool _loaded;
        static double _seconds = -1;
        static DateTime? _when;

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

        /// <summary>兜底显示：这次开机到现在运行了多久。</summary>
        public static string UptimeText
        {
            get
            {
                double s = UptimeSeconds();
                if (s < 60) return I18n.T("刚刚");
                if (s < 3600) return Math.Round(s / 60).ToString("0") + " " + I18n.T("分钟");
                if (s < 86400) return (s / 3600).ToString("0.#") + " " + I18n.T("小时");
                return (s / 86400).ToString("0.#") + " " + I18n.T("天");
            }
        }

        static double UptimeSeconds()
        {
            try { return GetTickCount64() / 1000.0; }
            catch { return Environment.TickCount / 1000.0; }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern ulong GetTickCount64();

        public static void Refresh() { _loaded = false; _recent = null; }

        static List<double> _recent;

        /// <summary>最近几次开机的耗时（秒，从旧到新）。系统日志通常留着一二十条，够画一条趋势线。</summary>
        public static List<double> RecentSeconds(int count)
        {
            if (count < 2) count = 2;
            if (_recent == null) LoadRecent(Math.Max(count, 8));
            var list = _recent ?? new List<double>();
            if (list.Count <= count) return new List<double>(list);
            return list.GetRange(list.Count - count, count);
        }

        static void LoadRecent(int count)
        {
            _recent = new List<double>();
            try
            {
                var q = new EventLogQuery(Channel, PathType.LogName, "*[System[(EventID=100)]]");
                q.ReverseDirection = true;   // 从新到旧读，再插到表头还原成旧到新
                using (var reader = new EventLogReader(q))
                {
                    var tmp = new List<double>();
                    for (int i = 0; i < count; i++)
                    {
                        var rec = reader.ReadEvent();
                        if (rec == null) break;
                        try
                        {
                            var doc = new XmlDocument();
                            doc.LoadXml(rec.ToXml());
                            double ms = Pick(doc, "BootTime");
                            if (ms <= 0) ms = Pick(doc, "MainPathBootTime");
                            if (ms > 0) tmp.Insert(0, ms / 1000.0);
                        }
                        finally { rec.Dispose(); }
                    }
                    _recent = tmp;
                }
            }
            catch (Exception ex) { AppPaths.Log("读开机耗时趋势失败：" + ex.Message); }
        }

        static void Load()
        {
            _loaded = true;
            _seconds = -1;
            _when = null;
            try
            {
                var q = new EventLogQuery(Channel, PathType.LogName, "*[System[(EventID=100)]]");
                q.ReverseDirection = true;   // 只看最新一条
                using (var reader = new EventLogReader(q))
                {
                    var rec = reader.ReadEvent();
                    if (rec == null) return;
                    try
                    {
                        _when = rec.TimeCreated;
                        string xml = rec.ToXml();
                        var doc = new XmlDocument();
                        doc.LoadXml(xml);
                        double ms = Pick(doc, "BootTime");
                        if (ms <= 0) ms = Pick(doc, "MainPathBootTime");
                        if (ms > 0) _seconds = ms / 1000.0;
                    }
                    finally { rec.Dispose(); }
                }
            }
            catch (Exception ex) { AppPaths.Log("读开机耗时失败：" + ex.Message); }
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
