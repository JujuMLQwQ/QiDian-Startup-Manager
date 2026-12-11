using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace QiDian
{
    /// <summary>命令行拆解：把注册表里的字符串拆成 (可执行文件, 参数)，并展开环境变量。</summary>
    public static class Cmd
    {
        public static string Expand(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            try { return Environment.ExpandEnvironmentVariables(s); } catch { return s; }
        }

        /// <summary>规范化命令行：去掉环境变量、前后空白。</summary>
        public static string Normalize(string command)
        {
            return Expand(command).Trim();
        }

        /// <summary>取出命令行中的可执行文件路径（支持引号、不带引号的长路径、rundll32 等）。</summary>
        public static string ExtractExe(string command)
        {
            if (string.IsNullOrEmpty(command)) return null;
            string s = Expand(command).Trim();
            if (s.Length == 0) return null;

            if (s[0] == '"')
            {
                int e = s.IndexOf('"', 1);
                if (e > 1) return s.Substring(1, e - 1).Trim();
                return s.Trim('"');
            }

            // 未加引号的命令行：从长到短累积前缀试探。
            // 这样 "C:\Program Files\AntiCheatExpert\ACE-Tray.exe" 这种只有一个空格的路径
            // 也能整段命中，不会被误判成 "C:\Program"。
            var prefixes = new List<string>();
            prefixes.Add(s);
            int cut = s.Length;
            while (cut > 0)
            {
                int sp = s.LastIndexOf(' ', cut - 1);
                if (sp <= 0) break;
                prefixes.Add(s.Substring(0, sp).Trim());
                cut = sp;
            }

            for (int i = 0; i < prefixes.Count; i++)
            {
                string cand = prefixes[i];
                if (cand.Length > 3 && File.Exists(cand)) return cand;
            }

            bool hasExe = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!hasExe)
            {
                // 命令行里没有 .exe（脚本、目录、协议处理器），才允许命中目录
                for (int i = 1; i < prefixes.Count; i++)
                {
                    string cand = prefixes[i];
                    if (cand.Length > 3 && Directory.Exists(cand) && !cand.EndsWith(":")) return cand;
                }
            }

            // 目标已不存在时，仍按 Windows 的规则截到第一个 .exe，保证展示与缺失判定正确
            int exePos = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exePos > 0)
            {
                string cand = s.Substring(0, exePos + 4).Trim();
                if (cand.Length > 3) return cand;
            }

            int idx = s.IndexOf(' ');
            return idx > 0 ? s.Substring(0, idx).Trim() : s;
        }

        public static string ExtractArgs(string command, string exe)
        {
            if (string.IsNullOrEmpty(command)) return "";
            string s = Expand(command).Trim();
            if (string.IsNullOrEmpty(exe)) return "";
            int i = s.IndexOf(exe, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return "";
            string rest = s.Substring(i + exe.Length).Trim();
            if (rest.StartsWith("\"")) rest = rest.Substring(1).Trim();
            return rest;
        }

        static readonly string[] ScriptHosts = { "cmd.exe", "wscript.exe", "cscript.exe", "powershell.exe", "pwsh.exe", "mshta.exe" };

        /// <summary>命令行第一个词是不是「脚本宿主」——这类命令真正的目标在参数里。</summary>
        public static bool IsScriptHost(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return false;
            try
            {
                string fn = Path.GetFileName(exe);
                foreach (var h in ScriptHosts)
                    if (string.Equals(fn, h, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        static bool IsPlainProgram(string ext)
        {
            return ext == ".exe" || ext == ".com" || ext == ".scr";
        }

        static bool IsScript(string ext)
        {
            switch (ext)
            {
                case ".bat": case ".cmd": case ".vbs": case ".vbe": case ".js": case ".jse":
                case ".wsf": case ".ps1": case ".py": case ".pyw": case ".jar": case ".hta":
                case ".msi": case ".msp": case ".url": case ".lnk":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 命令行里真正要启动的东西：cmd /c 包一层、wscript 跑脚本、powershell -File 这类，
        /// 第一个词只是宿主。这里把脚本或程序从参数里捞出来，元信息、图标、缺失判定都对着它做，
        /// 不然 cmd.exe 永远存在，脚本丢了也看不出来。
        /// </summary>
        public static string ResolveSubject(string command)
        {
            string exe = ExtractExe(command);
            if (string.IsNullOrEmpty(exe) || !IsScriptHost(exe)) return exe;

            var parts = Split(command);
            for (int i = 1; i < parts.Count; i++)
            {
                string p = (parts[i] ?? "").Trim().Trim('"');
                if (p.Length < 4) continue;
                if (p[0] == '/' || p[0] == '-') continue;
                if (string.Equals(p, "start", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(p, "call", StringComparison.OrdinalIgnoreCase)) continue;

                string ext = "";
                try { ext = (Path.GetExtension(p) ?? "").ToLowerInvariant(); } catch { }
                if (!IsScript(ext) && !IsPlainProgram(ext)) continue;
                try { if (File.Exists(p)) return p; } catch { }
            }
            return exe;
        }

        /// <summary>
        /// 脚本该交给哪个宿主：bat/cmd → cmd /c，vbs/js/wsf → wscript，ps1 → powershell -File，py/jar → 解释器。
        /// 不认识的扩展名返回 false，调用方按普通程序处理。
        /// </summary>
        public static bool TryScriptHost(string path, string args, out string host, out string hostArgs)
        {
            host = null; hostArgs = null;
            string ext = "";
            try { ext = (Path.GetExtension(path) ?? "").ToLowerInvariant(); } catch { }
            if (string.IsNullOrEmpty(ext)) return false;
            string tail = string.IsNullOrEmpty(args) ? "" : " " + args;

            if (ext == ".ps1")
            {
                host = FileMeta.PowerShellPath();
                hostArgs = "-NoProfile -ExecutionPolicy Bypass -File \"" + path + "\"" + tail;
            }
            else if (ext == ".vbs" || ext == ".vbe" || ext == ".js" || ext == ".jse" || ext == ".wsf")
            {
                host = Path.Combine(Environment.SystemDirectory, "wscript.exe");
                hostArgs = "\"" + path + "\"" + tail;
            }
            else if (ext == ".bat" || ext == ".cmd")
            {
                host = Environment.GetEnvironmentVariable("COMSPEC") ?? "cmd.exe";
                hostArgs = "/c \"" + path + "\"" + tail;
            }
            else if (ext == ".py" || ext == ".pyw")
            {
                host = FileMeta.PythonPath();
                hostArgs = "\"" + path + "\"" + tail;
            }
            else if (ext == ".jar")
            {
                host = FileMeta.JavaPath();
                hostArgs = "-jar \"" + path + "\"" + tail;
            }
            if (string.IsNullOrEmpty(host)) { host = null; hostArgs = null; }
            return host != null;
        }

        /// <summary>
        /// 给「立即运行」用的启动信息。.ps1 双击只会进记事本，所以脚本一律交给对应宿主：
        /// bat/cmd → cmd /c，vbs/js/wsf → wscript，ps1 → powershell -File，py/jar → 解释器。
        /// </summary>
        public static ProcessStartInfo LaunchInfo(string command, string workDir, bool asAdmin, string shortcutPath = null)
        {
            string exe = !string.IsNullOrEmpty(shortcutPath) ? shortcutPath : ExtractExe(command);
            string args = shortcutPath != null ? "" : ExtractArgs(command, exe);
            var psi = new ProcessStartInfo();

            string host, hostArgs;
            TryScriptHost(exe, args, out host, out hostArgs);

            if (!string.IsNullOrEmpty(host))
            {
                psi.FileName = host;
                psi.Arguments = hostArgs;
            }
            else
            {
                psi.FileName = exe;
                psi.Arguments = args;
            }
            if (!string.IsNullOrEmpty(workDir) && Directory.Exists(workDir)) psi.WorkingDirectory = workDir;
            psi.UseShellExecute = true;
            if (asAdmin) psi.Verb = "runas";
            return psi;
        }

        /// <summary>把命令行拆成参数数组（遵循 Windows 引号规则，够用版）。</summary>
        public static List<string> Split(string line)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(line)) return list;
            var sb = new StringBuilder();
            bool inQuote = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (inQuote && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; continue; }
                    inQuote = !inQuote;
                    continue;
                }
                if (!inQuote && (c == ' ' || c == '\t'))
                {
                    if (sb.Length > 0) { list.Add(sb.ToString()); sb.Length = 0; }
                    continue;
                }
                sb.Append(c);
            }
            if (sb.Length > 0) list.Add(sb.ToString());
            return list;
        }

        /// <summary>把 exe + 参数拼成规范命令行。</summary>
        public static string Build(string exe, string args)
        {
            if (string.IsNullOrEmpty(exe)) return args ?? "";
            string q = exe.IndexOf(' ') >= 0 ? "\"" + exe + "\"" : exe;
            if (string.IsNullOrEmpty(args)) return q;
            return q + " " + args.Trim();
        }

        /// <summary>截断显示用。</summary>
        public static string Ellipsis(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.Length <= max) return s;
            return s.Substring(0, Math.Max(0, max - 1)) + "…";
        }
    }
}
