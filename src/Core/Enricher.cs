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
                // 脚本常被 cmd /c、wscript、powershell -File 包一层，抽出的 exe 只是宿主：
                // 元信息、缺失判定、图标都得对着参数里那个真目标做，否则 cmd.exe 永远存在，脚本丢了也看不出来
                string exe = Cmd.ResolveSubject(e.Command);
                e.FilePath = exe;
                e.ScriptKind = FileMeta.ScriptKindOf(exe);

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
                        try { e.Icon = PickIcon(e, exe); } catch { }
                    }
                }
                else
                {
                    e.FileExists = false;
                    e.Missing = true;
                }

                // .bat / .cmd / .ps1 这类脚本本身没有图标资源，交给宿主或它自己的图标位置
                if (e.Icon == null && !string.IsNullOrEmpty(exe) && File.Exists(exe))
                    e.Icon = PickIcon(e, exe);

                try { e.IconFlat = FileMeta.IsOpaqueTile(e.Icon); } catch { }

                // 系统服务由服务控制管理器加载，ImagePath 可能为空或不是普通可执行路径，
                // 这属于正常形态，不该在列表上标「文件缺失」。
                if (e.Kind == SourceKind.Service) e.Missing = false;

                EvaluateRisk(e);
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "Enricher.Enrich " + e.Name);
            }
        }

        /// <summary>快捷方式自己写了图标位置就用它，其次才按类型找宿主（bat→cmd、vbs→wscript、ps1→powershell…）。</summary>
        static System.Windows.Media.ImageSource PickIcon(StartupEntry e, string subject)
        {
            string icon = e.IconPath ?? "";
            int comma = icon.LastIndexOf(',');
            if (comma > 2 && icon.Substring(comma + 1).Trim().Length <= 3) icon = icon.Substring(0, comma);
            icon = Environment.ExpandEnvironmentVariables(icon.Trim().Trim('"'));
            if (!string.IsNullOrEmpty(icon) && File.Exists(icon))
            {
                var img = FileMeta.GetIcon(icon, FileMeta.IconSize);
                if (img != null) return img;
            }
            return FileMeta.GetIconSmart(subject, FileMeta.IconSize);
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

        /// <summary>只读风险判定；对自检公开，便于用构造出来的条目验证启发式规则。</summary>
        public static void EvaluateRisk(StartupEntry e)
        {
            string exe = e.FilePath ?? "";
            string lower = exe.ToLowerInvariant();

            bool pathLike = lower.IndexOf(':') > 0 || lower.StartsWith("\\\\") || lower.IndexOf('\\') > 0 || lower.EndsWith(".exe");
            if (!pathLike)
            {
                // 服务的 ImagePath 为空时由 SCM 以其它方式加载，不是损坏的启动项，
                // 更不能给出「建议删除」这种对系统服务有害的误导。
                if (e.Kind == SourceKind.Service)
                {
                    e.Missing = false;
                    e.RiskLevel = "none";
                    e.RiskNote = "";
                    return;
                }
                // 少数第三方更新器会把任务定义写坏，Command 里塞进一段文字而不是路径
                e.Missing = false;
                e.RiskLevel = "medium";
                e.RiskNote = I18n.T("启动命令不是有效路径，定义可能已损坏，建议删除该启动项");
                return;
            }

            // v1.15.0 服务体检：只读启发式。系统目录与已签名程序不算风险，
            // 也不给「建议删除」这类对系统服务有害的误导。
            if (e.Kind == SourceKind.Service && e.Service != null)
            {
                var d = e.Service;
                if (!string.IsNullOrEmpty(d.ServiceDll) && ServiceInfo.InUserWritableDir(d.ServiceDll))
                {
                    e.RiskLevel = "high";
                    e.RiskNote = I18n.T("服务宿主 DLL 可被普通用户写入");
                    return;
                }
                if (ServiceInfo.HasUnquotedPathRisk(d.ImagePath)
                    && !ServiceInfo.InSystemDir(d.ImagePath)
                    && !(e.SignedKnown && e.Signed))
                {
                    e.RiskLevel = "medium";
                    e.RiskNote = I18n.T("未加引号的服务路径");
                    return;
                }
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
