using System;
using System.Diagnostics;
using System.IO;

namespace QiDian
{
    public static class Enricher
    {
        /// <summary>补齐文件元信息、图标、签名与风险标记（可后台线程调用，属性写入需回 UI 线程）。</summary>
        public static void Enrich(StartupEntry e)
        {
            Enrich(e, true);
        }

        /// <summary>withSignature=false 时跳过 Authenticode 校验：首屏先用它，签名留到第三阶段补，免得开界面要等所有文件算签名。</summary>
        public static void Enrich(StartupEntry e, bool withSignature)
        {
            try
            {
                string exe = Cmd.ExtractExe(e.Command);
                e.FilePath = exe;

                if (!string.IsNullOrEmpty(exe) && (File.Exists(exe) || Directory.Exists(exe)))
                {
                    e.FileExists = true;
                    if (File.Exists(exe))
                    {
                        try
                        {
                            var fi = new FileInfo(exe);
                            e.FileSize = fi.Length;
                            e.FileTime = fi.LastWriteTime;
                        }
                        catch { }

                        try
                        {
                            var vi = FileVersionInfo.GetVersionInfo(exe);
                            if (!string.IsNullOrEmpty(vi.CompanyName)) e.Publisher = vi.CompanyName.Trim();
                            else if (!string.IsNullOrEmpty(vi.FileDescription)) e.Publisher = vi.FileDescription.Trim();
                        }
                        catch { }

                        if (withSignature)
                        {
                            try { e.Signed = FileMeta.VerifySignature(exe); } catch { }
                            e.SignedKnown = true;
                        }
                        try { e.Icon = FileMeta.GetIcon(exe, FileMeta.IconSize); } catch { }
                    }
                }
                else
                {
                    e.FileExists = false;
                    e.Missing = true;
                }

                // .bat / .cmd / .ps1 之类的脚本图标
                if (e.Icon == null && !string.IsNullOrEmpty(exe) && File.Exists(exe))
                    e.Icon = FileMeta.GetIcon(exe, FileMeta.IconSize);

                EvaluateRisk(e);
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "Enricher.Enrich " + e.Name);
            }
        }

        /// <summary>第三阶段：只补签名（命中缓存时几乎不花时间），补完重算风险；属性会通知，列表行自己刷新，不用重建列表。</summary>
        public static void EnrichSignature(StartupEntry e)
        {
            try
            {
                if (e.FileExists && !string.IsNullOrEmpty(e.FilePath))
                {
                    try { e.Signed = FileMeta.VerifySignature(e.FilePath); } catch { }
                }
                e.SignedKnown = true;
                EvaluateRisk(e);
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "Enricher.EnrichSignature " + e.Name);
            }
        }

        private static void EvaluateRisk(StartupEntry e)
        {
            string exe = e.FilePath ?? "";
            string lower = exe.ToLowerInvariant();

            bool pathLike = lower.IndexOf(':') > 0 || lower.StartsWith("\\\\") || lower.IndexOf('\\') > 0 || lower.EndsWith(".exe");
            if (!pathLike)
            {
                // 少数第三方更新器会把任务定义写坏，Command 里塞进一段文字而不是路径
                e.Missing = false;
                e.RiskLevel = "medium";
                e.RiskNote = I18n.T("启动命令不是有效路径，定义可能已损坏，建议删除该启动项");
                return;
            }

            if (!e.FileExists)
            {
                e.RiskLevel = "high";
                e.RiskNote = I18n.T("启动目标已不存在，可能已被卸载或移动");
                return;
            }

            string temp = Path.GetTempPath().TrimEnd('\\').ToLowerInvariant();
            if (lower.StartsWith(temp) || lower.Contains(@"\temp\") || lower.Contains(@"\tmp\"))
            {
                e.RiskLevel = "medium";
                e.RiskNote = I18n.T("从临时目录启动，通常是解压即用或被释放的临时程序");
                return;
            }

            if (lower.Contains(@"\downloads\"))
            {
                e.RiskLevel = "medium";
                e.RiskNote = I18n.T("从下载目录启动");
                return;
            }

            // 签名还没校验出来时先不下「未签名」的结论，免得首屏一堆假警告
            if (e.SignedKnown && !e.Signed && e.FileExists && lower.EndsWith(".exe"))
            {
                e.RiskLevel = "low";
                e.RiskNote = I18n.T("未签名程序，无法校验来源");
                return;
            }

            e.RiskLevel = "none";
            e.RiskNote = "";
        }
    }
}
