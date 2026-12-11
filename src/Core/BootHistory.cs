using System;
using System.Collections.Generic;
using System.IO;

namespace QiDian
{
    /// <summary>
    /// 启点自己「进程启动到首屏」的耗时历史，每行一个毫秒数。
    /// 特意存在独立小文件里，不塞进 settings.json —— 主窗口、托盘常驻和提权代理各有各的
    /// Settings 快照，谁后存谁覆盖，趋势数据会被抹掉。
    /// </summary>
    public static class BootHistory
    {
        public const int Keep = 120;

        static string File_ { get { return Path.Combine(AppPaths.DataDir, "boots.txt"); } }

        /// <summary>最近 max 次（旧到新）。</summary>
        public static List<int> Load(int max)
        {
            var list = new List<int>();
            try
            {
                string f = File_;
                if (!File.Exists(f)) return list;
                string[] lines = File.ReadAllLines(f);
                int start = Math.Max(0, lines.Length - max);
                for (int i = start; i < lines.Length; i++)
                {
                    int v;
                    if (int.TryParse(lines[i].Trim(), out v) && v > 0) list.Add(v);
                }
            }
            catch (Exception ex) { AppPaths.Log("读启动耗时历史失败：" + ex.Message); }
            return list;
        }

        public static void Add(int ms)
        {
            if (ms <= 0) return;
            try
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                File.AppendAllText(File_, ms.ToString() + "\r\n");
                Trim();
            }
            catch (Exception ex) { AppPaths.Log("写启动耗时历史失败：" + ex.Message); }
        }

        static void Trim()
        {
            string f = File_;
            string[] lines = File.ReadAllLines(f);
            if (lines.Length <= Keep) return;
            var keep = new string[Keep];
            Array.Copy(lines, lines.Length - Keep, keep, 0, Keep);
            File.WriteAllLines(f, keep);
        }
    }
}
