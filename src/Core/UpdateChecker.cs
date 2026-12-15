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

        // ───────── v1.26.0：GitHub Release 的 name / body 净化（外部可控输入） ─────────

        /// <summary>净化后的 Release 信息；readonly，纯函数产物。</summary>
        public sealed class ReleaseInfo
        {
            public readonly string Title;
            public readonly string Notes;
            internal ReleaseInfo(string t, string n) { Title = t; Notes = n; }
        }

        public const int MaxTitleChars = 80;
        public const int MaxNotesChars = 360;
        public const int MaxNotesLines = 6;
        public const int MaxLineChars = 120;
        const string Ellipsis = "…";

        /// <summary>
        /// 把 Release name / body 确定性降解成可安全塞进 WPF TextBlock 的短文本。
        /// 顺序：CRLF 归一 → 控制字符/零宽清理 → Markdown 去标记 → 折叠空白/空行/重复行
        /// → 逐行与总长截断 → Title 折叠。无正则、无第三方库、.NET 4.0 / C# 7.3 可用。
        /// 幂等：SanitizeRelease(SanitizeRelease(x)) == SanitizeRelease(x)。
        /// </summary>
        public static ReleaseInfo SanitizeRelease(string name, string body)
        {
            return new ReleaseInfo(CleanReleaseTitle(name), CleanReleaseNotes(body));
        }

        /// <summary>薄包装：只返回正文净化结果（QA 白盒的单字符串契约）。</summary>
        public static string SanitizeNotes(string body)
        {
            return SanitizeRelease("", body).Notes;
        }

        static string CleanReleaseTitle(string name)
        {
            string s = ReleaseNormalize(name).Replace('\n', ' ');
            s = ReleaseStripPrefix(s);
            s = ReleaseStripTags(s);
            s = ReleaseStripLinks(s);
            s = s.Replace("**", "").Replace("__", "").Replace("~~", "").Replace("`", "").Replace('|', ' ');
            return ReleaseCut(CollapseReleaseSpaces(s), MaxTitleChars);
        }

        static string CleanReleaseNotes(string body)
        {
            string s = ReleaseNormalize(body);
            if (s.Length == 0) return "";
            var lines = new List<string>();
            string prev = null;
            foreach (string raw in s.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("```", StringComparison.Ordinal)) continue;
                line = ReleaseStripPrefix(line);
                line = ReleaseStripTags(line);
                line = ReleaseStripLinks(line);
                line = line.Replace("**", "").Replace("__", "").Replace("~~", "").Replace("`", "");
                line = line.Replace('|', ' ');
                line = CollapseReleaseSpaces(line);
                if (line.Length == 0) continue;
                string cut = ReleaseCut(line, MaxLineChars);
                if (prev != null && string.Equals(cut, prev, StringComparison.Ordinal)) continue;
                prev = cut;
                lines.Add(cut);
                if (lines.Count >= MaxNotesLines) break;
            }
            if (lines.Count == 0) return "";
            return ReleaseCut(string.Join("\n", lines.ToArray()), MaxNotesChars);
        }

        /// <summary>CRLF/CR 归一为 \n；删除控制字符、0x7F、零宽字符与 U+2028/U+2029；保留 \n。</summary>
        static string ReleaseNormalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\r')
                {
                    if (i + 1 < s.Length && s[i + 1] == '\n') i++;
                    sb.Append('\n');
                    continue;
                }
                if (c < 0x20 && c != '\n') continue;
                if (c == '\u007F') continue;
                if (c >= '\u200B' && c <= '\u200F') continue;
                if (c == '\u2028' || c == '\u2029') continue;
                // 成对代理项原样保留；孤立的高/低代理项直接丢弃，避免截断后留下半个字符
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                    { sb.Append(c); sb.Append(s[i + 1]); i++; continue; }
                    continue;
                }
                if (char.IsLowSurrogate(c)) continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>去标题 / 引用 / 列表 / 有序列表前缀（只去标记，不去内容）。</summary>
        static string ReleaseStripPrefix(string s)
        {
            int p = 0;
            while (p < s.Length && s[p] == ' ') p++;
            int h = p;
            while (h < s.Length && s[h] == '#' && h - p < 6) h++;
            if (h > p && h < s.Length && s[h] == ' ') return s.Substring(h + 1);
            if (p + 1 < s.Length && s[p] == '>' && s[p + 1] == ' ') return s.Substring(p + 2);
            if (p + 1 < s.Length && (s[p] == '-' || s[p] == '*' || s[p] == '+') && s[p + 1] == ' ')
                return s.Substring(p + 2);
            int d = p;
            while (d < s.Length && s[d] >= '0' && s[d] <= '9') d++;
            if (d > p && d + 1 < s.Length && s[d] == '.' && s[d + 1] == ' ') return s.Substring(d + 2);
            return s;
        }

        /// <summary>去掉 &lt;[^&gt;]{1,200}&gt; 形式的 HTML 标签。</summary>
        static string ReleaseStripTags(string s)
        {
            var sb = new StringBuilder(s.Length);
            int i = 0;
            while (i < s.Length)
            {
                if (s[i] == '<')
                {
                    int end = s.IndexOf('>', i + 1);
                    if (end > i + 1 && end - i - 1 <= 200) { i = end + 1; continue; }
                }
                sb.Append(s[i]);
                i++;
            }
            return sb.ToString();
        }

        /// <summary>![alt](url) → 空；[text](url) → text；其余逐字保留。</summary>
        static string ReleaseStripLinks(string s)
        {
            var sb = new StringBuilder(s.Length);
            int i = 0;
            while (i < s.Length)
            {
                int p = i;
                bool image = false;
                if (s[p] == '!' && p + 1 < s.Length && s[p + 1] == '[') { image = true; p++; }
                if (s[p] == '[')
                {
                    int close = s.IndexOf(']', p + 1);
                    if (close > p && close + 1 < s.Length && s[close + 1] == '(')
                    {
                        int end = s.IndexOf(')', close + 2);
                        if (end > close)
                        {
                            if (!image) sb.Append(s, p + 1, close - p - 1);
                            i = end + 1;
                            continue;
                        }
                    }
                }
                sb.Append(s[i]);
                i++;
            }
            return sb.ToString();
        }

        static string CollapseReleaseSpaces(string s)
        {
            var sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char c in s)
            {
                if (char.IsWhiteSpace(c))
                {
                    if (!space) { sb.Append(' '); space = true; }
                }
                else { sb.Append(c); space = false; }
            }
            return sb.ToString().Trim();
        }

        /// <summary>截断加省略号；避免把代理对劈成孤立项。</summary>
        static string ReleaseCut(string s, int max)
        {
            if (max < 1 || string.IsNullOrEmpty(s)) return "";
            if (s.Length <= max) return s;
            int keep = max - 1;
            while (keep > 0 && char.IsHighSurrogate(s[keep - 1])) keep--;
            return s.Substring(0, keep) + Ellipsis;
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
