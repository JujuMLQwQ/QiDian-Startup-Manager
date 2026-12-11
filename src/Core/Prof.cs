using System;
using System.Diagnostics;

namespace QiDian
{
    /// <summary>
    /// 启动耗时观测：一律写进 qidian.log（前缀 [T]），出问题时按时间轴看哪一段慢。
    /// 只在启动与扫描路径上用，热路径不要调用——AppPaths.Log 会开文件。
    /// </summary>
    public static class Prof
    {
        static readonly Stopwatch _sw = Stopwatch.StartNew();

        /// <summary>进程启动至今的毫秒数。</summary>
        public static long Now { get { return _sw.ElapsedMilliseconds; } }

        /// <summary>记一个绝对时间点。</summary>
        public static void Mark(string tag)
        {
            AppPaths.Log("[T] " + tag + " @" + Now + " ms");
        }

        /// <summary>记一段耗时，并返回新的起点。</summary>
        public static long Span(string tag, long from)
        {
            long now = Now;
            AppPaths.Log("[T] " + tag + " " + (now - from) + " ms (到 @" + now + ")");
            return now;
        }
    }
}
