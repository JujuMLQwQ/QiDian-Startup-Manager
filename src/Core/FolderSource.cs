using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace QiDian
{
    public static class FolderSource
    {
        public static string UserStartup
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.Startup); }
        }

        public static string CommonStartup
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup); }
        }

        /// <summary>解析 .lnk 快捷方式，返回完整命令行。</summary>
        public static string ResolveLnk(string lnkPath)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return null;
                object sh = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnkPath });
                string target = (string)t.InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null);
                string args = (string)t.InvokeMember("Arguments", BindingFlags.GetProperty, null, sc, null);
                if (string.IsNullOrEmpty(target)) return null;
                return Cmd.Build(target, args);
            }
            catch (Exception ex) { AppPaths.Log(ex, "ResolveLnk " + lnkPath); return null; }
        }

        public static List<StartupEntry> Scan()
        {
            var list = new List<StartupEntry>();
            ScanDir(list, UserStartup, "用户", false);
            ScanDir(list, CommonStartup, "系统", true);
            list.AddRange(ScanQuarantine());
            return list;
        }

        private static void ScanDir(List<StartupEntry> list, string dir, string scope, bool admin)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            try
            {
                foreach (string file in Directory.GetFiles(dir))
                {
                    string fn = Path.GetFileName(file);
                    if (fn.StartsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    if (fn.StartsWith("~$")) continue;

                    string cmd = file;
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext == ".lnk")
                    {
                        string r = ResolveLnk(file);
                        if (!string.IsNullOrEmpty(r)) cmd = r;
                    }
                    else if (ext == ".url")
                    {
                        try
                        {
                            foreach (string line in File.ReadAllLines(file))
                            {
                                if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                                {
                                    cmd = line.Substring(4).Trim();
                                    break;
                                }
                            }
                        }
                        catch { }
                    }

                    list.Add(new StartupEntry
                    {
                        Id = "dir|" + file,
                        Name = Path.GetFileNameWithoutExtension(file),
                        Command = cmd,
                        Location = dir,
                        Kind = SourceKind.Folder,
                        Scope = scope,
                        NeedsAdmin = admin,
                        ItemPath = file
                    });
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "FolderSource.ScanDir " + dir); }
        }

        public static string QuarantineRoot
        {
            get { return Path.Combine(AppPaths.QuarantineDir, "folder"); }
        }

        /// <summary>启动文件夹里的隔离项（以 .qdz.json 后缀标识）。</summary>
        public static List<StartupEntry> ScanQuarantine()
        {
            var list = new List<StartupEntry>();
            try
            {
                string dir = QuarantineRoot;
                if (!Directory.Exists(dir)) return list;
                foreach (string f in Directory.GetFiles(dir, "*.qdz.json"))
                {
                    var meta = Json.LoadDict(f);
                    if (meta == null) continue;
                    var e = new StartupEntry
                    {
                        Id = "qdir|" + f,
                        Kind = SourceKind.Folder,
                        Disabled = true,
                        ItemPath = f,
                        Name = GetStr(meta, "name"),
                        Command = GetStr(meta, "command"),
                        Location = GetStr(meta, "location"),
                        Scope = GetStr(meta, "scope", "用户"),
                        NeedsAdmin = GetStr(meta, "scope") == "系统",
                        TaskTrigger = "已从系统卸载到隔离区"
                    };
                    list.Add(e);
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "FolderSource.ScanQuarantine"); }
            return list;
        }

        private static string GetStr(Dictionary<string, object> d, string k, string def = "")
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) return v.ToString();
            return def;
        }

        public static bool SetEnabled(StartupEntry e, bool enable)
        {
            try
            {
                if (enable)
                {
                    if (!e.Id.StartsWith("qdir|")) return true;
                    var meta = Json.LoadDict(e.ItemPath);
                    if (meta == null) return false;
                    string orig = GetStr(meta, "location");
                    string fileName = GetStr(meta, "file");
                    string qfile = GetStr(meta, "quarantined");
                    if (!File.Exists(qfile)) return false;
                    string dst = Path.Combine(orig, fileName);
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(qfile, dst);
                    try { File.Delete(e.ItemPath); } catch { }
                    AppPaths.Log("启用启动文件夹项 " + fileName);
                    return true;
                }
                else
                {
                    if (e.Id.StartsWith("qdir|")) return true;
                    string src = e.ItemPath;
                    if (!File.Exists(src)) return false;
                    Directory.CreateDirectory(QuarantineRoot);
                    string qname = Guid.NewGuid().ToString("N") + "_" + Path.GetFileName(src);
                    string qpath = Path.Combine(QuarantineRoot, qname);
                    File.Move(src, qpath);

                    var meta = new Dictionary<string, object>();
                    meta["name"] = e.Name;
                    meta["command"] = e.Command;
                    meta["location"] = Path.GetDirectoryName(src);
                    meta["file"] = Path.GetFileName(src);
                    meta["quarantined"] = qpath;
                    meta["scope"] = e.Scope;
                    meta["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    Json.Save(qpath + ".qdz.json", meta);
                    AppPaths.Log("禁用启动文件夹项 " + e.Name);
                    return true;
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "FolderSource.SetEnabled"); return false; }
        }

        public static bool Delete(StartupEntry e)
        {
            try
            {
                if (e.Id.StartsWith("qdir|"))
                {
                    var meta = Json.LoadDict(e.ItemPath);
                    if (meta != null)
                    {
                        string qfile = GetStr(meta, "quarantined");
                        if (File.Exists(qfile)) File.Delete(qfile);
                    }
                    if (File.Exists(e.ItemPath)) File.Delete(e.ItemPath);
                    return true;
                }
                if (File.Exists(e.ItemPath)) { File.Delete(e.ItemPath); return true; }
                return false;
            }
            catch (Exception ex) { AppPaths.Log(ex, "FolderSource.Delete"); return false; }
        }

        /// <param name="windowStyle">1 正常窗口，7 最小化（写进 .lnk 的 WindowStyle）。</param>
        public static bool Create(bool machine, string name, string target, string args, string workdir, int windowStyle = 1)
        {
            try
            {
                string dir = machine ? CommonStartup : UserStartup;
                Directory.CreateDirectory(dir);
                string lnk = Path.Combine(dir, name + ".lnk");
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
                if (!string.IsNullOrEmpty(args)) t.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args });
                if (!string.IsNullOrEmpty(workdir)) t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workdir });
                else t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(target) });
                if (windowStyle == 7) t.InvokeMember("WindowStyle", BindingFlags.SetProperty, null, sc, new object[] { 7 });
                t.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "FolderSource.Create"); return false; }
        }
    }
}
