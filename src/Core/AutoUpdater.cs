using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace QiDian
{
    /// <summary>
    /// 软件自行升级：下载便携版资产 → 取出里面的 exe → 校验 → 交给延时脚本覆盖自身并重启。
    /// 只用 .NET 4.0 就有的 DeflateStream 自己读 zip 目录，不引用 4.5+ 的 Compression 程序集，
    /// 保证 Win7 SP1 + .NET Framework 4.x 也能跑。
    /// </summary>
    public static class AutoUpdater
    {
        public class Asset
        {
            public string Name = "";
            public string Url = "";
            public long Size;
        }

        public static string WorkDir { get { return Path.Combine(AppPaths.DataDir, "updates"); } }
        public static string NewExe { get { return Path.Combine(WorkDir, "QiDian-new.exe"); } }
        public static string ZipPath { get { return Path.Combine(WorkDir, "QiDian-update.zip"); } }

        /// <summary>从 Release 资产里挑与版本匹配的便携版压缩包；找不到给 null。</summary>
        public static Asset Pick(List<Asset> list, string ver)
        {
            string want = "QiDian-" + ver + "-portable.zip";
            if (list != null)
                foreach (var a in list)
                    if (string.Equals(a.Name, want, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(a.Url))
                        return a;
            return null;
        }

        /// <summary>后台下载资产，进度以百分比回调；失败返回错误描述（中文词条键由 UI 翻译）。</summary>
        public static string Download(Asset a, Action<int> progress)
        {
            try
            {
                Directory.CreateDirectory(WorkDir);
                if (File.Exists(ZipPath)) { try { File.Delete(ZipPath); } catch { } }
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
                var req = (HttpWebRequest)WebRequest.Create(a.Url);
                req.UserAgent = "QiDian-Startup-Manager/" + App.Version;
                req.Timeout = 30000;
                req.ReadWriteTimeout = 30000;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var src = resp.GetResponseStream())
                using (var dst = new FileStream(ZipPath, FileMode.Create, FileAccess.Write))
                {
                    long total = a.Size > 0 ? a.Size : 0;
                    long done = 0;
                    var buf = new byte[16384];
                    int last = -1;
                    while (true)
                    {
                        int n = src.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        dst.Write(buf, 0, n);
                        done += n;
                        if (total > 0)
                        {
                            int pct = (int)(done * 100 / total);
                            if (pct != last) { last = pct; if (progress != null) progress(pct); }
                        }
                    }
                }
                if (new FileInfo(ZipPath).Length < 10000) return "下载内容不完整";
                if (a.Size > 0 && new FileInfo(ZipPath).Length != a.Size) return "下载大小与服务器不一致";
                return null;
            }
            catch (WebException ex)
            {
                return ex.Status == WebExceptionStatus.Timeout ? "网络超时，稍后再试" : "下载失败，连不上服务器";
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "自动更新下载");
                return "下载失败";
            }
        }

        /// <summary>从 zip 里取出主程序 exe；支持 stored 与 deflate，按 central directory 定位。</summary>
        public static string Extract()
        {
            try
            {
                if (File.Exists(NewExe)) { try { File.Delete(NewExe); } catch { } }
                byte[] all = File.ReadAllBytes(ZipPath);
                int eocd = FindEocd(all);
                if (eocd < 0) return "更新包格式不正确";
                int count = U16(all, eocd + 10);
                int pos = U32(all, eocd + 16);
                for (int i = 0; i < count && pos + 46 <= all.Length; i++)
                {
                    if (U32(all, pos) != 0x02014b50) break;
                    int method = U16(all, pos + 10);
                    long csize = U32(all, pos + 20);
                    long usize = U32(all, pos + 24);
                    int nameLen = U16(all, pos + 28);
                    int extraLen = U16(all, pos + 30);
                    int commentLen = U16(all, pos + 32);
                    int local = U32(all, pos + 42);
                    string name = Encoding.UTF8.GetString(all, pos + 46, Math.Min(nameLen, all.Length - pos - 46));
                    pos += 46 + nameLen + extraLen + commentLen;
                    if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                    if (name.IndexOf("启点启动管理器.exe", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (local + 30 > all.Length || U32(all, local) != 0x04034b50) return "更新包目录损坏";
                    int ln = U16(all, local + 26), le = U16(all, local + 28);
                    int start = local + 30 + ln + le;
                    if (start + csize > all.Length) return "更新包内容不完整";
                    using (var ms = new MemoryStream(all, start, (int)csize, false))
                    using (var outFs = new FileStream(NewExe, FileMode.Create, FileAccess.Write))
                    {
                        if (method == 0) ms.CopyTo(outFs);
                        else if (method == 8)
                        {
                            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
                                ds.CopyTo(outFs);
                        }
                        else return "更新包使用了不支持的压缩方式";
                    }
                    if (usize > 0 && new FileInfo(NewExe).Length != usize) return "解压结果大小不一致";
                    return LooksValid() ? null : "更新包里的主程序不可用";
                }
                return "更新包里没有找到主程序";
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "自动更新解压");
                return "更新包解析失败";
            }
        }

        /// <summary>PE 头 + 体积双重校验，避免把半个文件或网页写进程序目录。</summary>
        public static bool LooksValid()
        {
            try
            {
                var fi = new FileInfo(NewExe);
                if (!fi.Exists || fi.Length < 200000) return false;
                using (var fs = new FileStream(NewExe, FileMode.Open, FileAccess.Read))
                {
                    if (fs.ReadByte() != 'M' || fs.ReadByte() != 'Z') return false;
                }
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// 交付给延时脚本：等本进程退出、exe 句柄释放后覆盖自身再重启。
        /// 脚本用系统默认代码页写（中文路径不会乱码），失败最多重试约 60 秒，不删旧版本文件。
        /// </summary>
        public static string Apply()
        {
            try
            {
                // v1.25.4 R5 前置校验：解出的主程序不可用时别启动注定失败的延时脚本，
                // 否则 LastUpdated 会先写进去，30 次 copy 全失败后静默卡在旧版本。
                if (!LooksValid()) return "更新包里的主程序不可用";
                string bat = Path.Combine(WorkDir, "apply.bat");
                string old = AppPaths.ExePath;
                string neu = NewExe;
                string resultPath = Path.Combine(WorkDir, "update-result.txt");
                var sb = new StringBuilder();
                sb.AppendLine("@echo off");
                sb.AppendLine("set /a N=0");
                sb.AppendLine(":wait");
                sb.AppendLine("set /a N+=1");
                sb.AppendLine("if %N% GEQ 30 goto end");
                sb.AppendLine("ping 127.0.0.1 -n 2 >nul");
                sb.AppendLine("copy /Y \"" + neu + "\" \"" + old + "\" >nul");
                sb.AppendLine("if errorlevel 1 goto wait");
                // v1.25.4 R9 回执：只新增写结果文件，不改 :wait 重试、不改 del /F /Q、不新增删除。
                sb.AppendLine("echo OK > \"" + resultPath + "\"");
                sb.AppendLine("start \"\" \"" + old + "\"");
                sb.AppendLine("del /F /Q \"" + neu + "\" >nul");
                sb.AppendLine(":end");
                sb.AppendLine("if %N% GEQ 30 echo FAILED >> \"" + resultPath + "\"");
                File.WriteAllText(bat, sb.ToString(), Encoding.Default);
                var psi = new System.Diagnostics.ProcessStartInfo(bat);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden;
                System.Diagnostics.Process.Start(psi);
                AppPaths.Log("自动更新已交付延时脚本，等待重启到新版本；源=" + neu +
                    " 目标=" + old + " 最多重试=30 结果回执=" + resultPath);
                return null;
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "自动更新应用");
                return "无法启动升级脚本";
            }
        }

        /// <summary>
        /// 解析延时脚本的回执正文，返回最后一行结论（纯函数、不碰磁盘、供白盒断言）。
        /// 逐行语义与 File.ReadAllLines 一致：末尾换行不产生空行，中间空行保留为 ""。
        /// </summary>
        public static string ParseApplyResult(string body)
        {
            if (body == null) return "";
            var lines = new List<string>();
            int start = 0;
            for (int i = 0; i < body.Length; i++)
            {
                char c = body[i];
                if (c != '\r' && c != '\n') continue;
                lines.Add(body.Substring(start, i - start));
                if (c == '\r' && i + 1 < body.Length && body[i + 1] == '\n') i++;
                start = i + 1;
            }
            if (start < body.Length) lines.Add(body.Substring(start));
            return lines.Count == 0 ? "" : lines[lines.Count - 1].Trim();
        }

        /// <summary>读上次延时脚本的交付结论（最后一行 OK / FAILED）；只读，不删文件、不改状态。</summary>
        public static string ReadApplyResult()
        {
            try
            {
                string p = Path.Combine(WorkDir, "update-result.txt");
                if (!File.Exists(p)) return "";
                return ParseApplyResult(File.ReadAllText(p, Encoding.Default));
            }
            catch { return ""; }
        }

        /// <summary>暂不更新：清掉半成品，不动当前正在运行的 exe。</summary>
        public static void Cancel()
        {
            try { if (File.Exists(ZipPath)) File.Delete(ZipPath); } catch { }
            try { if (File.Exists(NewExe)) File.Delete(NewExe); } catch { }
        }

        static int FindEocd(byte[] b)
        {
            int from = Math.Max(0, b.Length - 65557);
            for (int i = b.Length - 22; i >= from; i--)
                if (i >= 0 && U32(b, i) == 0x06054b50) return i;
            return -1;
        }
        static int U16(byte[] b, int p) { return p + 2 <= b.Length ? b[p] | (b[p + 1] << 8) : 0; }
        static int U32(byte[] b, int p)
        {
            if (p + 4 > b.Length) return 0;
            return b[p] | (b[p + 1] << 8) | (b[p + 2] << 16) | (b[p + 3] << 24);
        }
    }
}
