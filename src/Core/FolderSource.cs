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

        /// <summary>快捷方式里能读到的全部属性，扫描时用来回填编辑页。</summary>
        public class LnkInfo
        {
            public string Target = "";
            public string Args = "";
            public string WorkDir = "";
            public string Icon = "";
            public int WindowStyle = 1;
            public string Command { get { return Cmd.Build(Target, Args); } }
        }

        /// <summary>解析 .lnk 快捷方式，返回完整命令行。</summary>
        public static string ResolveLnk(string lnkPath)
        {
            var info = ResolveLnkInfo(lnkPath);
            return info == null ? null : info.Command;
        }

        public static LnkInfo ResolveLnkInfo(string lnkPath)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return null;
                object sh = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnkPath });
                string target = (string)t.InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null);
                if (string.IsNullOrEmpty(target)) return null;
                var info = new LnkInfo();
                info.Target = target;
                info.Args = ((string)t.InvokeMember("Arguments", BindingFlags.GetProperty, null, sc, null) ?? "").Trim();
                info.WorkDir = ((string)t.InvokeMember("WorkingDirectory", BindingFlags.GetProperty, null, sc, null) ?? "").Trim();
                info.Icon = ((string)t.InvokeMember("IconLocation", BindingFlags.GetProperty, null, sc, null) ?? "").Trim();
                try { info.WindowStyle = Convert.ToInt32(t.InvokeMember("WindowStyle", BindingFlags.GetProperty, null, sc, null)); }
                catch { info.WindowStyle = 1; }
                return info;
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
                    LnkInfo li = null;
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext == ".lnk")
                    {
                        li = ResolveLnkInfo(file);
                        if (li != null && !string.IsNullOrEmpty(li.Command)) cmd = li.Command;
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

                    var entry = new StartupEntry
                    {
                        Id = "dir|" + file,
                        Name = Path.GetFileNameWithoutExtension(file),
                        Command = cmd,
                        Location = dir,
                        Kind = SourceKind.Folder,
                        Scope = scope,
                        NeedsAdmin = admin,
                        ItemPath = file,
                        Args = li == null ? null : li.Args,
                        WorkDir = li == null || li.WorkDir.Length == 0 ? null : li.WorkDir,
                        IconPath = li == null || li.Icon.Length == 0 ? null : li.Icon,
                        WindowStyle = li == null ? 1 : li.WindowStyle
                    };
                    // 任务管理器里关掉的启动文件夹项：快捷方式还在，只是打了禁用标记
                    if (Approved.IsDisabled(Approved.FolderHive(admin), Approved.FolderKey, Path.GetFileName(file)))
                        entry.Disabled = true;
                    list.Add(entry);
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

        /// <summary>启动文件夹项能不能走软禁用（隔离区里的历史项不行）。</summary>
        public static bool CanSoftToggle(StartupEntry e)
        {
            if (!OsInfo.HasStartupApproved) return false;
            if ((e.Id ?? "").StartsWith("qdir|")) return false;
            return !string.IsNullOrEmpty(e.ItemPath) && File.Exists(e.ItemPath);
        }

        public static bool SetEnabled(StartupEntry e, bool enable)
        {
            // 优先软禁用：快捷方式留在原处，只改标记，随时可逆
            if (CanSoftToggle(e))
            {
                bool soft = Approved.Set(Approved.FolderHive(e.NeedsAdmin), Approved.FolderKey,
                    Path.GetFileName(e.ItemPath), !enable);
                if (soft)
                {
                    AppPaths.Log((enable ? "启用" : "禁用") + "启动文件夹项（标记）" + e.Name);
                    return true;
                }
                AppPaths.Log("写启动文件夹标记失败，退回隔离式禁用：" + e.Name);
            }
            var a = ArgsOf(e, enable);
            // 用户启动文件夹普通权限就能动；公共启动文件夹（所有用户）交给提权代理
            if (!e.NeedsAdmin || Priv.CanLocal) return ApplyToggle(a);
            string err;
            bool ok = Priv.ExecBool("folder.toggle", a, out err);
            if (err != null) AppPaths.Log("切换启动文件夹项失败：" + err);
            return ok;
        }

        static Dictionary<string, object> ArgsOf(StartupEntry e, bool enable)
        {
            var a = new Dictionary<string, object>();
            a["enable"] = enable;
            a["id"] = e.Id ?? "";
            a["itemPath"] = e.ItemPath ?? "";
            a["name"] = e.Name ?? "";
            a["command"] = e.Command ?? "";
            a["scope"] = string.IsNullOrEmpty(e.Scope) ? "用户" : e.Scope;
            return a;
        }

        /// <summary>真正干活的实现：本地调用与提权代理共用同一份逻辑。</summary>
        internal static bool ApplyToggle(Dictionary<string, object> a)
        {
            bool enable = Priv.Bool(a, "enable", false);
            string id = Priv.Str(a, "id", "");
            string itemPath = Priv.Str(a, "itemPath", "");
            string name = Priv.Str(a, "name", "");
            string command = Priv.Str(a, "command", "");
            string scope = Priv.Str(a, "scope", "用户");
            try
            {
                if (enable)
                {
                    if (!id.StartsWith("qdir|")) return true;
                    var meta = Json.LoadDict(itemPath);
                    if (meta == null) return false;
                    string orig = GetStr(meta, "location");
                    string fileName = GetStr(meta, "file");
                    string qfile = GetStr(meta, "quarantined");
                    if (!File.Exists(qfile)) return false;
                    string dst = Path.Combine(orig, fileName);
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(qfile, dst);
                    try { File.Delete(itemPath); } catch { }
                    AppPaths.Log("启用启动文件夹项 " + fileName);
                    return true;
                }
                else
                {
                    if (id.StartsWith("qdir|")) return true;
                    string src = itemPath;
                    if (!File.Exists(src)) return false;
                    Directory.CreateDirectory(QuarantineRoot);
                    string qname = Guid.NewGuid().ToString("N") + "_" + Path.GetFileName(src);
                    string qpath = Path.Combine(QuarantineRoot, qname);
                    File.Move(src, qpath);

                    var meta = new Dictionary<string, object>();
                    meta["name"] = name;
                    meta["command"] = command;
                    meta["location"] = Path.GetDirectoryName(src);
                    meta["file"] = Path.GetFileName(src);
                    meta["quarantined"] = qpath;
                    meta["scope"] = scope;
                    meta["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    Json.Save(qpath + ".qdz.json", meta);
                    AppPaths.Log("禁用启动文件夹项 " + name);
                    return true;
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "FolderSource.ApplyToggle"); return false; }
        }

        public static bool Delete(StartupEntry e)
        {
            var a = new Dictionary<string, object>();
            a["id"] = e.Id ?? "";
            a["itemPath"] = e.ItemPath ?? "";
            if (!e.NeedsAdmin || Priv.CanLocal) return ApplyDelete(a);
            string err;
            bool ok = Priv.ExecBool("folder.delete", a, out err);
            if (err != null) AppPaths.Log("删除启动文件夹项失败：" + err);
            return ok;
        }

        internal static bool ApplyDelete(Dictionary<string, object> a)
        {
            string id = Priv.Str(a, "id", "");
            string itemPath = Priv.Str(a, "itemPath", "");
            try
            {
                if (id.StartsWith("qdir|"))
                {
                    var meta = Json.LoadDict(itemPath);
                    if (meta != null)
                    {
                        string qfile = GetStr(meta, "quarantined");
                        if (File.Exists(qfile)) File.Delete(qfile);
                    }
                    if (File.Exists(itemPath)) File.Delete(itemPath);
                    return true;
                }
                if (File.Exists(itemPath)) { File.Delete(itemPath); return true; }
                return false;
            }
            catch (Exception ex) { AppPaths.Log(ex, "FolderSource.ApplyDelete"); return false; }
        }

        /// <param name="windowStyle">1 正常窗口，3 最大化，7 最小化（写进 .lnk 的 WindowStyle）。</param>
        /// <param name="icon">图标位置，形如 C:\a.exe,0 或 %SystemRoot%\system32\shell32.dll,21；空则跟随目标程序。</param>
        public static bool Create(bool machine, string name, string target, string args, string workdir, int windowStyle = 1, string icon = "")
        {
            // 写「所有用户」的启动文件夹要提权，普通权限时交给代理
            if (machine && !Priv.CanLocal)
            {
                var a = new Dictionary<string, object>();
                a["machine"] = true;
                a["name"] = name ?? "";
                a["target"] = target ?? "";
                a["args"] = args ?? "";
                a["workdir"] = workdir ?? "";
                a["windowStyle"] = windowStyle;
                a["icon"] = icon ?? "";
                string err;
                bool ok = Priv.ExecBool("shortcut.create", a, out err);
                if (err != null) AppPaths.Log("创建启动文件夹快捷方式失败：" + err);
                return ok;
            }
            return ApplyCreate(machine, name, target, args, workdir, windowStyle, icon);
        }

        internal static bool ApplyCreate(Dictionary<string, object> a)
        {
            return ApplyCreate(Priv.Bool(a, "machine", true), Priv.Str(a, "name", ""), Priv.Str(a, "target", ""),
                Priv.Str(a, "args", ""), Priv.Str(a, "workdir", ""), Priv.Int(a, "windowStyle", 1), Priv.Str(a, "icon", ""));
        }

        internal static bool ApplyCreate(bool machine, string name, string target, string args, string workdir, int windowStyle, string icon)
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
                if (windowStyle == 7 || windowStyle == 3) t.InvokeMember("WindowStyle", BindingFlags.SetProperty, null, sc, new object[] { windowStyle });
                if (!string.IsNullOrEmpty(icon)) t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { icon });
                // 旧文件同名时会保留原有属性，先删掉再存，避免图标与窗口样式残留
                try { if (File.Exists(lnk)) File.Delete(lnk); } catch { }
                t.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "FolderSource.Create"); return false; }
        }
    }
}
