using System;
using System.IO;
using System.Reflection;
class P {
  static void Main() {
    Console.WriteLine("64bit=" + (IntPtr.Size == 8) + " cwd=" + Environment.CurrentDirectory);
    string[] ps = {
      @"C:\Program Files\AntiCheatExpert\ACE-Tray.exe",
      @"C:\Users\32707\AppData\Local\Programs\DockerDesktop\Docker Desktop.exe",
      @"C:\Windows\system32\notepad.exe",
      @"C:\Program Files (x86)\Canon\Quick Menu\CNQMMAIN.EXE"
    };
    foreach (var p in ps) {
      string info;
      try { var fi = new FileInfo(p); info = "len=" + fi.Length; } catch (Exception e) { info = e.GetType().Name + ":" + e.Message; }
      Console.WriteLine(File.Exists(p) + " | Dir=" + Directory.Exists(p) + " | " + info + " | " + p);
    }
  }
}