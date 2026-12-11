using System;
using System.Collections.Generic;
using System.Threading;

namespace QiDian
{
    static class DumpTest
    {
        static void Main(string[] args)
        {
            AppPaths.Init();
            Theme.Apply(true);
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("portable=" + AppPaths.Portable + " data=" + AppPaths.DataDir);

            var all = new List<StartupEntry>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var reg = RegistrySource.Scan();
            Console.WriteLine("registry: " + reg.Count + "  " + sw.ElapsedMilliseconds + "ms");
            all.AddRange(reg);

            sw.Restart();
            var fld = FolderSource.Scan();
            Console.WriteLine("folder: " + fld.Count + "  " + sw.ElapsedMilliseconds + "ms");
            all.AddRange(fld);

            sw.Restart();
            var tsk = TaskSource.Scan((i, n) => { if (i == n) Console.WriteLine("  task scan " + i + "/" + n + " " + sw.ElapsedMilliseconds + "ms"); });
            Console.WriteLine("task: " + tsk.Count + "  " + sw.ElapsedMilliseconds + "ms");
            all.AddRange(tsk);

            var hst = HostedSource.Scan();
            Console.WriteLine("hosted: " + hst.Count);
            all.AddRange(hst);

            Console.WriteLine("---- total " + all.Count + " ----");
            foreach (var e in all)
            {
                Enricher.Enrich(e);
                Console.WriteLine(string.Format("[{0}] {1} | {2} | {3} | signed={4} pub={5} risk={6}",
                    e.KindText, e.Name, Cmd.Ellipsis(e.Command, 70), e.Scope, e.Signed, Cmd.Ellipsis(e.Publisher, 22), e.RiskLevel));
            }
        }
    }
}
