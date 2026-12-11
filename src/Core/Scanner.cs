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

            if (status != null) status("正在读取系统服务…");
            try { res.Items.AddRange(ServiceSource.Scan()); }
            catch (Exception ex) { res.Warnings.Add("服务：" + ex.Message); AppPaths.Log(ex, "扫描服务"); }

            if (status != null) status("正在解析文件信息…");
            EnrichAll(res.Items, status, true);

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
                    case SourceKind.Service: res.Summary.Service++; break;
                    case SourceKind.Hosted: res.Summary.Hosted++; break;
                }
            }
            res.ElapsedMs = sw.ElapsedMilliseconds;
            res.Items.Sort(delegate (StartupEntry a, StartupEntry b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
            return res;
        }

        /// <summary>
        /// 第一阶段：注册表 + 启动文件夹 + 托管，先不校验签名。
        /// 这三类都是一次性读注册表/目录，几十毫秒就够，拿到先让界面亮出来。
        /// </summary>
        public static ScanResult ScanFast(Action<string> status)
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

            if (status != null) status("正在读取软件托管…");
            try { res.Items.AddRange(HostedSource.Scan()); }
            catch (Exception ex) { res.Warnings.Add("托管：" + ex.Message); AppPaths.Log(ex, "扫描托管"); }

            // 服务是纯注册表读取，几十毫秒，放进首屏第一阶段
            if (status != null) status("正在读取系统服务…");
            try { res.Items.AddRange(ServiceSource.Scan()); }
            catch (Exception ex) { res.Warnings.Add("服务：" + ex.Message); AppPaths.Log(ex, "扫描服务"); }

            if (status != null) status("正在解析文件信息…");
            EnrichAll(res.Items, status, false);

            res.ElapsedMs = sw.ElapsedMilliseconds;
            Sort(res.Items);
            return res;
        }

        /// <summary>
        /// 第二阶段：任务计划。每个任务要起一个 schtasks.exe 拿 XML，是最慢的一段，
        /// 单独跑，扫完并进列表，不阻塞首屏。
        /// </summary>
        public static ScanResult ScanTasks(Action<string> status)
        {
            var sw = Stopwatch.StartNew();
            var res = new ScanResult();
            res.Elevated = OsInfo.IsAdmin;

            if (status != null) status("正在读取任务计划…");
            try
            {
                var tasks = TaskSource.Scan(delegate (int d, int n)
                {
                    if (status != null && (d % 2 == 0 || d == n)) status("正在读取任务计划 " + d + "/" + n + "…");
                });
                res.Items.AddRange(tasks);
                if (!string.IsNullOrEmpty(TaskSource.LastError)) res.Warnings.Add(TaskSource.LastError);
            }
            catch (Exception ex) { res.Warnings.Add("任务计划：" + ex.Message); AppPaths.Log(ex, "扫描任务计划"); }

            EnrichAll(res.Items, status, false);
            res.ElapsedMs = sw.ElapsedMilliseconds;
            Sort(res.Items);
            return res;
        }

        /// <summary>第三阶段：只补签名。命中缓存几乎不花时间，补完属性通知会让列表行自己刷新。</summary>
        public static void EnrichSignatures(List<StartupEntry> items)
        {
            int total = items.Count;
            if (total == 0) return;
            int cursor = -1;
            int workers = Math.Max(2, Math.Min(3, Environment.ProcessorCount));
            var threads = new List<Thread>();
            for (int i = 0; i < workers; i++)
            {
                var t = new Thread(delegate ()
                {
                    while (true)
                    {
                        int idx = Interlocked.Increment(ref cursor);
                        if (idx >= total) break;
                        try { Enricher.EnrichSignature(items[idx]); }
                        catch (Exception ex) { AppPaths.Log(ex, "补签名 " + items[idx].Name); }
                    }
                });
                t.IsBackground = true;
                t.Priority = ThreadPriority.BelowNormal;
                threads.Add(t);
            }
            foreach (var t in threads) t.Start();
            foreach (var t in threads) t.Join(15000);
            FileMeta.FlushSignatureCache();
        }

        private static void Sort(List<StartupEntry> items)
        {
            items.Sort(delegate (StartupEntry a, StartupEntry b) { return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
        }

        /// <summary>并行补全图标/签名/版本信息。签名校验较慢，单独限流。</summary>
        private static void EnrichAll(List<StartupEntry> items, Action<string> status, bool withSignature)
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
                        try { Enricher.Enrich(items[idx], withSignature); }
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
