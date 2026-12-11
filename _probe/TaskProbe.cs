using System;
using System.Collections.Generic;
using QiDian;
class TP {
  static void Main() {
    AppPaths.Init();
    var names = TaskSource.ListTaskNames();
    Console.WriteLine("names=" + names.Count);
    var seen = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    foreach (var n in names) { if (seen.ContainsKey(n)) seen[n]++; else seen[n] = 1; }
    foreach (var kv in seen) if (kv.Value > 1) Console.WriteLine("DUP x" + kv.Value + " " + kv.Key);
    foreach (var n in names) {
      if (n.IndexOf("Quark", StringComparison.OrdinalIgnoreCase) < 0) continue;
      string xml = TaskSource.QueryXml(n);
      Console.WriteLine("NAME=" + n);
      Console.WriteLine("XMLLEN=" + (xml == null ? -1 : xml.Length));
      if (xml != null) {
        int i = xml.IndexOf("<Actions", StringComparison.Ordinal);
        Console.WriteLine(xml.Substring(0, Math.Min(400, xml.Length)).Replace("\n"," ").Replace("\r",""));
        if (i >= 0) Console.WriteLine("ACTIONS: " + xml.Substring(i, Math.Min(600, xml.Length - i)).Replace("\n"," ").Replace("\r",""));
      }
    }
  }
}