using System;
using System.Collections.Generic;
using QiDian;
class SP {
  static void Main(string[] a) {
    AppPaths.Init();
    var r = Scanner.Scan(null);
    Console.WriteLine("items=" + r.Items.Count);
    foreach (var e in r.Items) {
      string cmd = (e.Command ?? "").Replace("\r", " ").Replace("\n", " ");
      if (cmd.Length > 90) cmd = cmd.Substring(0, 90);
      Console.WriteLine(string.Join(" | ", new string[] {
        e.Kind.ToString(), e.Name ?? "", e.FileExists ? "EXISTS" : "MISS", e.Missing ? "missing" : "",
        e.FilePath ?? "", cmd }));
    }
  }
}