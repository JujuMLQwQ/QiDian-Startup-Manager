using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace QiDian
{
    public class ScanResult
    {
        public List<StartupEntry> Items = new List<StartupEntry>();
        public ScanSummary Summary = new ScanSummary();
        public long ElapsedMs;
        public List<string> Warnings = new List<string>();
        public bool Elevated;
    }

    /// <summary>四类起点统一扫描。</summary>
    public static class Scanner
    {
        /// <summary>同步全量扫描。status 回调用于界面进度提示。</summary>
        public static ScanResult Scan(Action<string> status)
        {
            var sw = Stopwatch.StartNew();
            var res = new ScanResult();
            res.Elevated = OsInfo.IsAdmin;

            if (status != null) status("正在读取注册表启动项…");
            try { res.Items.AddRange(RegistrySource.Scan()); }
            catch (Exception ex) { res.Warnings.Add("注册表：" + ex.Message); AppPaths.Log(ex, "扫描注册表"); }

            if (status != null) status("正在读取启动文件夹…");
            try { res.Items.AddRange(FolderSource.Scan()); }
            catch (Exception ex) { res.Warnings.Add("启动文件夹：" + ex.Message); AppPaths.Log(ex, "扫描启动文件夹"); }

            if (status != null) status("正在读取任务计划…");
            try
            {
                var tasks = TaskSource.Scan(delegate (int d, int n)
                {
                    if (status != null && (d % 4 == 0 || d == n)) status("正在读取任务计划 " + d + "/" + n + "…");
                });
                res.Items.AddRange(tasks);
                if (!string.IsNullOrEmpty(TaskSource.LastError)) res.Warnings.Add(TaskSource.LastError);
            }
            catch (Exception ex) { res.Warnings.Add("任务计划：" + ex.Message); AppPaths.Log(ex, "扫描任务计划"); }

            if (status != null) status("正在读取软件托管…");
            try { res.Items.AddRange(HostedSource.Scan()); }
            catch (Exception ex) { res.Warnings.Add("托管：" + ex.Message); AppPaths.Log(ex, "扫描托管"); }

            if (status != null) status("正在解析文件信息…");
            EnrichAll(res.Items, status);

            res.Summary.Total = res.Items.Count;
            foreach (var e in res.Items)
            {
                if (e.Disabled) res.Summary.Disabled++; else res.Summary.Enabled++;
                if (e.Missing) res.Summary.Missing++;
                if (e.RiskVisible) res.Summary.Risk++;
                switch (e.Kind)
                {
                    case SourceKind.Registry: res.Summary.Registry++; break;
                    case SourceKind.Folder: res.Summary.Folder++; break;
                    case SourceKind.Task: res.Summary.Task++; break;
                    default: res.Summary.Hosted++; break;
                }
            }
            res.ElapsedMs = sw.ElapsedMilliseconds;
            res.Items.Sort(delegate (StartupEntry a, StartupEntry b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            return res;
        }

        /// <summary>并行补全图标/签名/版本信息。签名校验较慢，单独限流。</summary>
        private static void EnrichAll(List<StartupEntry> items, Action<string> status)
        {
            int total = items.Count;
            if (total == 0) return;
            int done = 0;
            int cursor = -1;
            int workers = Math.Max(2, Math.Min(6, Environment.ProcessorCount));
            var threads = new List<Thread>();
            for (int i = 0; i < workers; i++)
            {
                var t = new Thread(delegate ()
                {
                    while (true)
                    {
                        int idx = Interlocked.Increment(ref cursor);
                        if (idx >= total) break;
                        try { Enricher.Enrich(items[idx]); }
                        catch (Exception ex) { AppPaths.Log(ex, "补全信息 " + items[idx].Name); }
                        int d = Interlocked.Increment(ref done);
                        if (status != null && (d % 3 == 0 || d == total)) status("正在解析文件信息 " + d + "/" + total + "…");
                    }
                });
                t.IsBackground = true;
                t.Priority = ThreadPriority.BelowNormal;
                threads.Add(t);
            }
            foreach (var t in threads) t.Start();
            foreach (var t in threads) t.Join(30000);
        }
    }
}
