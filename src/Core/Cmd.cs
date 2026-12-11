using System;
using System.Collections.Generic;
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
