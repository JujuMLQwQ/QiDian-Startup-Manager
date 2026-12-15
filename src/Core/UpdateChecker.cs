using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace QiDian
{
    /// <summary>
    /// 从 GitHub Releases 读最新版本号：只做「检查」和「打开下载页」，不自动下载、不静默安装。
    /// 网络访问全程带 8 秒超时，失败只记日志，不打扰用户。
    /// </summary>
    public static class UpdateChecker
    {
        public const string Repo = "JujuMLQwQ/QiDian-Startup-Manager";
        public const string ApiLatest = "https://api.github.com/repos/" + Repo + "/releases/latest";
        public const string ReleasesPage = "https://github.com/" + Repo + "/releases";

        public class Result
        {
            public bool Ok;
            public string Latest = "";
            public bool Newer;
            public string Page = ReleasesPage;
            public string Title = "";
            public string Notes = "";
            public string Error = "";
            public DateTime At = DateTime.Now;
            /// <summary>Release 的资产清单，自动升级靠它拿便携版压缩包的下载地址。</summary>
            public List<AutoUpdater.Asset> Assets = new List<AutoUpdater.Asset>();

            public string StateText()
            {
                if (!Ok) return "检查失败：" + (Error.Length > 0 ? Error : "未知原因");
                if (!Newer) return "已是最新版本 v" + App.Version;
                return "发现新版本 v" + Latest + "，可以自动升级";
            }
        }

        /// <summary>同步检查。调用方负责放到后台线程，别在 UI 线程上直连。</summary>
        public static Result Check(int timeoutMs)
        {
            var r = new Result();
            try
            {
                // GitHub 只认 TLS 1.2 以上；.NET Framework 默认可能还是 1.0
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
                var req = (HttpWebRequest)WebRequest.Create(ApiLatest);
                req.UserAgent = "QiDian-Startup-Manager/" + App.Version;
                req.Accept = "application/vnd.github+json";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    var json = sr.ReadToEnd();
                    var d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                    if (d == null) { r.Error = "返回内容无法解析"; return r; }
                    r.Latest = Str(d, "tag_name").TrimStart('v', 'V').Trim();
                    r.Page = Str(d, "html_url");
                    r.Title = Str(d, "name");
                    r.Notes = Str(d, "body");
                    object arr;
                    if (d.TryGetValue("assets", out arr))
                    {
                        var items = arr as object[];
                        if (items != null)
                            foreach (object it in items)
                            {
                                var ad = it as Dictionary<string, object>;
                                if (ad == null) continue;
                                var a = new AutoUpdater.Asset();
                                a.Name = Str(ad, "name");
                                a.Url = Str(ad, "browser_download_url");
                                object sz;
                                if (ad.TryGetValue("size", out sz) && sz != null)
                                {
                                    long n;
                                    long.TryParse(Convert.ToString(sz), out n);
                                    a.Size = n;
                                }
                                if (a.Name.Length > 0 && a.Url.Length > 0) r.Assets.Add(a);
                            }
                    }
                    if (r.Page.Length == 0) r.Page = ReleasesPage;
                    if (r.Latest.Length == 0) { r.Error = "返回内容里没有版本号"; return r; }
                    r.Ok = true;
                    r.Newer = Compare(r.Latest, App.Version) > 0;
                }
            }
            catch (WebException ex)
            {
                if (ex.Status == WebExceptionStatus.Timeout) r.Error = "网络超时，稍后再试";
                else
                {
                    var hr = ex.Response as HttpWebResponse;
                    r.Error = hr != null ? "服务器返回 " + (int)hr.StatusCode : "连不上 GitHub";
                }
                AppPaths.Log("检查更新失败：" + ex.Message);
            }
            catch (Exception ex)
            {
                r.Error = "检查更新失败";
                AppPaths.Log(ex, "检查更新");
            }
            return r;
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v != null ? Convert.ToString(v) : "";
        }

        /// <summary>本仓库 Release 资产的下载前缀；从磁盘恢复清单时只认这个域，避免配置被改成任意 URL。</summary>
        public static string AssetUrlPrefix
        {
            get { return "https://github.com/" + Repo + "/releases/download/"; }
        }

        /// <summary>
        /// v1.25.9：资产清单进出 settings.json 的唯一关口（纯函数，可白盒断言）。
        /// 从磁盘读回的清单只认本仓库 GitHub Release 的下载地址、名字不含路径分隔符，
        /// 避免配置被改成任意 URL 后「立即更新」去下载别的东西；坏项直接跳过，不抛异常。
        /// </summary>
        public static List<AutoUpdater.Asset> SanitizeAssets(List<AutoUpdater.Asset> list)
        {
            var safe = new List<AutoUpdater.Asset>();
            if (list == null) return safe;
            foreach (var a in list)
            {
                if (a == null || string.IsNullOrEmpty(a.Name) || string.IsNullOrEmpty(a.Url)) continue;
                if (a.Name.IndexOfAny(new[] { '/', '\\', '\t', '\r', '\n' }) >= 0) continue;
                if (a.Url.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0) continue;
                // 生产路径只认本仓库 Release 资产；回环地址是隔离回归探针的注入口
                // （与 QIDIAN_EXE_OVERRIDE 同性质），不向任意远程主机开口。
                bool allowed = a.Url.StartsWith(AssetUrlPrefix, StringComparison.OrdinalIgnoreCase)
                    || IsLoopbackProbeUrl(a.Url);
                if (!allowed) continue;
                safe.Add(new AutoUpdater.Asset { Name = a.Name, Url = a.Url, Size = a.Size });
            }
            return safe;
        }

        static bool IsLoopbackProbeUrl(string url)
        {
            return url.StartsWith("http://127.0.0.1:", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("https://127.0.0.1:", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("http://localhost:", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("https://localhost:", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>按点分数字比较，1.10.0 &gt; 1.9.9；预发布后缀（-beta）只看主版本。</summary>
        public static int Compare(string a, string b)
        {
            int[] x = Parts(a), y = Parts(b);
            int n = Math.Max(x.Length, y.Length);
            for (int i = 0; i < n; i++)
            {
                int l = i < x.Length ? x[i] : 0;
                int rr = i < y.Length ? y[i] : 0;
                if (l != rr) return l < rr ? -1 : 1;
            }
            return 0;
        }

        static int[] Parts(string v)
        {
            if (v == null) return new int[0];
            int cut = v.IndexOfAny(new[] { '-', '+', ' ' });
            if (cut > 0) v = v.Substring(0, cut);
            var bits = v.Split('.');
            var list = new List<int>();
            foreach (var s in bits)
            {
                int n;
                list.Add(int.TryParse(s.Trim(), out n) ? n : 0);
            }
            return list.ToArray();
        }

        /// <summary>最近一次检查是否早于今天（保留给旧调用方，等价于 Due(stamp, 24)）。</summary>
        public static bool DueToday(string stamp)
        {
            return Due(stamp, 24);
        }

        /// <summary>距上次检查是否已经过去 hours 小时；从没查过、或时间戳读不出来都算「该查了」。</summary>
        public static bool Due(string stamp, int hours)
        {
            if (string.IsNullOrEmpty(stamp)) return true;
            if (hours < 1) hours = 1;
            DateTime at;
            if (!DateTime.TryParse(stamp, out at)) return true;
            return (DateTime.Now - at).TotalHours >= hours;
        }
    }
}
