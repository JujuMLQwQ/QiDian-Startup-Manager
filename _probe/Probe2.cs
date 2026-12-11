using System;
using System.IO;
using Microsoft.Win32;
class P {
  static void T(string tag, Action a) { try { a(); Console.WriteLine(tag + ": OK"); } catch (Exception ex) { Console.WriteLine(tag + ": " + ex.GetType().Name + " " + ex.Message); } }
  static void Main() {
    Console.WriteLine("user=" + Environment.UserName + " admin=" + new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator));
    T("reg", delegate { using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) { k.SetValue("QiDianProbeX", "\"C:\\Windows\\System32\\notepad.exe\""); } });
    T("regclean", delegate { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) { if (k.GetValue("QiDianProbeX") != null) k.DeleteValue("QiDianProbeX"); } });
    T("appdata", delegate { string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QiDian"); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "probe.txt"), "x"); });
    T("startup", delegate { string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Start Menu\Programs\Startup"); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "QiDianProbe.lnk"), "x"); File.Delete(Path.Combine(d, "QiDianProbe.lnk")); });
    T("wsh", delegate { Type t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t); Console.WriteLine("  wsh type=" + (t == null ? "null" : t.FullName)); });
  }
}