using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace QiDian
{
    /// <summary>一条启动项在快照里的记录。只覆盖启点能管理的四类来源，绝不记录系统服务。</summary>
    public class SnapshotItem
    {
        public string Id { get; set; }
        public string Kind { get; set; }        // registry / folder / task / hosted
        public string Name { get; set; }
        public string Command { get; set; }
        public string Target { get; set; }
        public string Args { get; set; }
        public string WorkDir { get; set; }
        public string Scope { get; set; }
        public string Hive { get; set; }
        public string RegKey { get; set; }
        public string RegValue { get; set; }
        public string ItemPath { get; set; }
        public string IconPath { get; set; }
        public int WindowStyle { get; set; }
        public string TaskXml { get; set; }
        public bool Disabled { get; set; }
        public bool RunAsAdmin { get; set; }
        public bool Minimized { get; set; }
        public int Delay { get; set; }
        // 托管项扩展属性
        public bool Shell { get; set; }
        public bool Hidden { get; set; }
        public bool Network { get; set; }
        public int RetryCount { get; set; }
        public int RetrySeconds { get; set; }
        public int DelayMode { get; set; }
        public int CpuBelow { get; set; }
        public int MemAbove { get; set; }
        // entries.json 里的自定义属性
        public string Note { get; set; }
        public string Tag { get; set; }
        public bool Locked { get; set; }
        public string Group { get; set; }
    }

    public class SnapshotData
    {
        public string Id { get; set; }
        public string Created { get; set; }
        public string Version { get; set; }
        public string Reason { get; set; }      // 手动创建 / 还原前自动备份
        public List<SnapshotItem> Items = new List<SnapshotItem>();
        public int Total { get { return Items == null ? 0 : Items.Count; } }
    }

    /// <summary>还原前给用户看清「要删什么、要恢复什么」的计划，不落盘、不写系统。</summary>
    public class RestorePlan
    {
        public SnapshotData Snapshot;
        public List<StartupEntry> ToRemove = new List<StartupEntry>();
        public List<SnapshotItem> ToRestore = new List<SnapshotItem>();
        public string Summary = "";
    }

    public class RestoreResult
    {
        public string PreSnapshotId = "";
        public int Removed, Restored;
        public List<string> Failures = new List<string>();
        public bool Ok { get { return Failures.Count == 0; } }
    }

    /// <summary>
    /// P1-4 一键全量备份 / 还原。
    /// 安全边界：只管注册表 Run / 启动文件夹 / 任务计划 / 起点托管四类来源，绝不碰系统服务；
    /// 还原前自动再存一份快照；任务计划只覆盖同名任务、不删除快照之外的任务；
    /// 启点自身的守护 Run 值不删；提权一律走既有 Broker.Run() 的 task.cmd / reg.write 白名单。
    /// </summary>
    public static class Snapshot
    {
        public const string Prefix = "snapshot_";
        static string Dir { get { return Path.Combine(AppPaths.BackupDir, "snapshots"); } }
        public static string SnapshotsDir { get { return Dir; } }

        /// <summary>快照 id 只允许字母数字与下划线、连字符，杜绝路径穿越。</summary>
        public static bool ValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
            foreach (char c in id)
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-')) return false;
            return true;
        }

        static string PathOf(string id) { return Path.Combine(Dir, Prefix + id + ".json"); }

        static string KindText(SourceKind k)
        {
            switch (k)
            {
                case SourceKind.Registry: return "registry";
                case SourceKind.Folder: return "folder";
                case SourceKind.Task: return "task";
                case SourceKind.Hosted: return "hosted";
                default: return "";
            }
        }

        /// <summary>当前四类来源的条目（排除服务与隔离区历史项，供快照与还原计划共用）。</summary>
        public static List<StartupEntry> Current()
        {
            var list = new List<StartupEntry>();
            try { list.AddRange(RegistrySource.Scan()); } catch (Exception ex) { AppPaths.Log(ex, "快照·扫描注册表"); }
            try { list.AddRange(FolderSource.Scan()); } catch (Exception ex) { AppPaths.Log(ex, "快照·扫描启动文件夹"); }
            try { list.AddRange(TaskSource.Scan(null)); } catch (Exception ex) { AppPaths.Log(ex, "快照·扫描任务计划"); }
            try { list.AddRange(HostedSource.Scan()); } catch (Exception ex) { AppPaths.Log(ex, "快照·扫描托管"); }
            list.RemoveAll(delegate (StartupEntry e)
            {
                if (e == null || e.Kind == SourceKind.Service) return true;
                return (e.Id ?? "").StartsWith("qreg|", StringComparison.Ordinal);
            });
            return list;
        }

        static string Key(SourceKind k, string hive, string regKey, string regValue, string itemPath)
        {
            switch (k)
            {
                case SourceKind.Registry: return "registry|" + (hive ?? "") + "|" + (regKey ?? "") + "|" + (regValue ?? "");
                case SourceKind.Folder: return "folder|" + (itemPath ?? "");
                case SourceKind.Task: return "task|" + (itemPath ?? "");
                case SourceKind.Hosted: return "hosted|" + (itemPath ?? "");
                default: return "";
            }
        }

        public static string Key(StartupEntry e)
        {
            return Key(e.Kind, e.Hive, e.RegKey, e.RegValue, e.ItemPath);
        }

        static string Key(SnapshotItem it)
        {
            SourceKind k;
            switch (it.Kind)
            {
                case "registry": k = SourceKind.Registry; break;
                case "folder": k = SourceKind.Folder; break;
                case "task": k = SourceKind.Task; break;
                case "hosted": k = SourceKind.Hosted; break;
                default: return "";
            }
            return Key(k, it.Hive, it.RegKey, it.RegValue, it.ItemPath);
        }

        /// <summary>启点自己的守护（HKCU Run\QiDian）不能被还原流程删掉，否则托管拉起链断了。</summary>
        public static bool IsSelfGuard(StartupEntry e)
        {
            return e.Kind == SourceKind.Registry
                && string.Equals(e.Hive, "HKCU", StringComparison.OrdinalIgnoreCase)
                && (e.RegKey ?? "").EndsWith(@"\Run", StringComparison.OrdinalIgnoreCase)
                && string.Equals(e.RegValue, HostedSource.RunValueName, StringComparison.OrdinalIgnoreCase);
        }

        static SnapshotItem ToItem(StartupEntry e)
        {
            var it = new SnapshotItem();
            it.Id = e.Id; it.Kind = KindText(e.Kind); it.Name = e.Name; it.Command = e.Command;
            it.Target = Cmd.ExtractExe(e.Command);
            it.Args = !string.IsNullOrEmpty(e.Args) ? e.Args : Cmd.ExtractArgs(e.Command, it.Target);
            it.WorkDir = e.WorkDir; it.Scope = e.Scope; it.Hive = e.Hive;
            it.RegKey = e.RegKey; it.RegValue = e.RegValue; it.ItemPath = e.ItemPath;
            it.IconPath = e.IconPath; it.WindowStyle = e.WindowStyle; it.TaskXml = e.TaskXml;
            it.Disabled = e.Disabled; it.RunAsAdmin = e.RunAsAdmin; it.Minimized = e.WindowStyle == 7;
            it.Delay = e.Delay;
            var m = EntryMeta.Get(e.Id);
            it.Note = m.Note; it.Tag = m.Tag; it.Locked = m.Locked; it.Group = m.Group;
            if (e.Kind == SourceKind.Hosted)
            {
                var hi = HostedSource.Get(e.ItemPath);
                if (hi != null)
                {
                    it.Shell = hi.Shell; it.Hidden = hi.Hidden; it.Network = hi.Network;
                    it.RetryCount = hi.RetryCount; it.RetrySeconds = hi.RetrySeconds;
                    it.DelayMode = hi.DelayMode; it.CpuBelow = hi.CpuBelow; it.MemAbove = hi.MemAbove;
                    it.Target = hi.Path; it.Args = hi.Args;
                }
            }
            return it;
        }

        /// <summary>创建一份快照并返回它；reason 会写进文件，方便区分手动与还原前自动备份。</summary>
        public static SnapshotData Capture(string reason)
        {
            var d = new SnapshotData();
            d.Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            d.Id = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            d.Version = App.Version;
            d.Reason = reason ?? "";
            foreach (var e in Current()) d.Items.Add(ToItem(e));

            try
            {
                Directory.CreateDirectory(Dir);
                string path = PathOf(d.Id);
                int n = 2;
                while (File.Exists(path)) { d.Id = DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + n; path = PathOf(d.Id); n++; }
                Json.Save(path, d);
                AppPaths.Log("创建快照 " + d.Id + "（" + d.Items.Count + " 项，" + d.Reason + "）");
            }
            catch (Exception ex) { AppPaths.Log(ex, "保存快照"); }
            return d;
        }

        /// <summary>快照列表（新的在前）。</summary>
        public static List<SnapshotData> List()
        {
            var res = new List<SnapshotData>();
            try
            {
                if (!Directory.Exists(Dir)) return res;
                var files = new List<string>(Directory.GetFiles(Dir, Prefix + "*.json"));
                files.Sort(delegate (string a, string b) { return string.Compare(b, a, StringComparison.OrdinalIgnoreCase); });
                foreach (string f in files)
                {
                    var d = Json.Load<SnapshotData>(f);
                    if (d == null) continue;
                    if (d.Items == null) d.Items = new List<SnapshotItem>();
                    if (string.IsNullOrEmpty(d.Id)) d.Id = Path.GetFileNameWithoutExtension(f).Substring(Prefix.Length);
                    res.Add(d);
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "列举快照"); }
            return res;
        }

        public static SnapshotData Load(string id)
        {
            if (!ValidId(id)) return null;
            return Json.Load<SnapshotData>(PathOf(id));
        }

        public static bool Delete(string id)
        {
            if (!ValidId(id)) return false;
            try
            {
                string p = PathOf(id);
                if (!File.Exists(p)) return false;
                File.Delete(p);
                AppPaths.Log("删除快照 " + id);
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "删除快照"); return false; }
        }

        /// <summary>
        /// 只读地算出还原计划：快照里没有、且属于启点可安全删除范围的当前项会被移除。
        /// 任务计划一律不删（避免误删系统任务），只覆盖同名任务。
        /// </summary>
        public static RestorePlan Plan(string id)
        {
            var p = new RestorePlan();
            p.Snapshot = Load(id);
            if (p.Snapshot == null) { p.Summary = "快照不存在或已损坏"; return p; }
            if (p.Snapshot.Items == null) p.Snapshot.Items = new List<SnapshotItem>();
            p.ToRestore = new List<SnapshotItem>(p.Snapshot.Items);
            var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var it in p.ToRestore) { string k = Key(it); if (k.Length > 0) wanted.Add(k); }
            foreach (var e in Current())
            {
                if (IsSelfGuard(e)) continue;
                // 任务计划只覆盖同名任务，绝不删除快照之外的任务
                if (e.Kind == SourceKind.Task) continue;
                string k = Key(e);
                if (k.Length > 0 && !wanted.Contains(k)) p.ToRemove.Add(e);
            }
            p.Summary = string.Format("{0} {1} · {2} {3} · {4} {5}",
                I18n.T("删除"), p.ToRemove.Count, I18n.T("项"),
                I18n.T("恢复"), p.ToRestore.Count, I18n.T("项"));
            return p;
        }

        /// <summary>执行还原：先自动存还原前快照，再删除 / 重建，返回逐项结果。调用方必须先做二次确认。</summary>
        public static RestoreResult Restore(string id)
        {
            var r = new RestoreResult();
            var p = Plan(id);
            if (p.Snapshot == null) { r.Failures.Add("快照不存在或已损坏"); return r; }

            // 还原前自动再存一份，保证任何一步都能退回来
            var pre = Capture(I18n.T("还原前自动备份"));
            r.PreSnapshotId = pre.Id;
            AppPaths.Log("开始还原快照 " + id + " · " + p.Summary + " · 还原前快照 " + pre.Id);

            foreach (var e in p.ToRemove)
            {
                try
                {
                    bool ok = false;
                    switch (e.Kind)
                    {
                        case SourceKind.Registry: ok = RegistrySource.Delete(e); break;
                        case SourceKind.Folder: ok = FolderSource.Delete(e); break;
                        case SourceKind.Hosted: ok = HostedSource.Delete(e); break;
                    }
                    if (ok) r.Removed++;
                    else r.Failures.Add(I18n.T("删除") + " " + (e.Name ?? "") + " " + I18n.T("失败"));
                }
                catch (Exception ex) { r.Failures.Add("删除 " + e.Name + "：" + ex.Message); }
            }

            foreach (var it in p.ToRestore)
            {
                try
                {
                    bool ok = RestoreOne(it);
                    if (ok) r.Restored++;
                    else r.Failures.Add(I18n.T("恢复") + " " + (it.Name ?? "") + " " + I18n.T("失败"));
                }
                catch (Exception ex) { r.Failures.Add("恢复 " + it.Name + "：" + ex.Message); }
            }

            // 有托管项就确保启点守护还在，否则下次开机没人拉起它们
            try
            {
                foreach (var it in p.ToRestore)
                    if (it.Kind == "hosted") { HostedSource.RegisterSelf(); break; }
            }
            catch (Exception ex) { AppPaths.Log(ex, "还原后注册守护"); }

            AppPaths.Log("还原完成：删除 " + r.Removed + " / 恢复 " + r.Restored + " / 失败 " + r.Failures.Count);
            return r;
        }

        static bool RestoreOne(SnapshotItem it)
        {
            string name = it.Name ?? "";
            string target = it.Target;
            if (string.IsNullOrEmpty(target)) target = Cmd.ExtractExe(it.Command);
            string args = it.Args ?? "";
            string data = !string.IsNullOrEmpty(it.Command) ? it.Command : Cmd.Build(target, args);
            switch (it.Kind)
            {
                case "registry":
                    {
                        if (string.IsNullOrEmpty(it.Hive) || string.IsNullOrEmpty(it.RegKey) || string.IsNullOrEmpty(it.RegValue)) return false;
                        if (!RegistrySource.Write(it.Hive, it.RegKey, it.RegValue, data)) return false;
                        if (it.Disabled) ApplyDisabled(SourceKind.Registry, it);
                        break;
                    }
                case "folder":
                    {
                        bool machine = string.Equals(it.Scope, "系统", StringComparison.Ordinal);
                        int style = it.WindowStyle > 0 ? it.WindowStyle : (it.Minimized ? 7 : 1);
                        if (!FolderSource.Create(machine, name, target, args, it.WorkDir, style, it.IconPath ?? "")) return false;
                        if (it.Disabled) ApplyDisabled(SourceKind.Folder, it);
                        break;
                    }
                case "task":
                    {
                        string taskName = !string.IsNullOrEmpty(it.ItemPath) ? it.ItemPath : name;
                        TaskSource.ProcResult res;
                        if (!string.IsNullOrEmpty(it.TaskXml)) res = TaskSource.CreateFromXml(taskName, it.TaskXml);
                        else res = TaskSource.Create(taskName, target, args, it.WorkDir,
                            new TaskSource.TaskOptions { Trigger = "logon", Highest = it.RunAsAdmin });
                        if (res == null || !res.Ok) return false;
                        if (it.Disabled) { try { TaskSource.SetEnabled(taskName, false); } catch { } }
                        break;
                    }
                case "hosted":
                    {
                        var hi = HostedSource.Add(name, target, args, it.WorkDir, it.Delay, it.RunAsAdmin,
                            it.Minimized, !it.Disabled, it.Shell, it.Hidden, it.RetryCount,
                            it.RetrySeconds > 0 ? it.RetrySeconds : 30, it.Network,
                            it.DelayMode, it.CpuBelow, it.MemAbove);
                        if (hi == null) return false;
                        break;
                    }
                default: return false;
            }
            RestoreMeta(it);
            return true;
        }

        /// <summary>重建出来的项按快照恢复禁用态；走各来源既有的软禁用 / 提权链路，失败不影响重建结果。</summary>
        static void ApplyDisabled(SourceKind kind, SnapshotItem it)
        {
            try
            {
                var e = new StartupEntry
                {
                    Id = it.Id, Name = it.Name, Kind = kind, Scope = it.Scope,
                    Hive = it.Hive, RegKey = it.RegKey, RegValue = it.RegValue,
                    ItemPath = it.ItemPath, Disabled = false
                };
                if (kind == SourceKind.Registry) RegistrySource.SetEnabled(e, false);
                else if (kind == SourceKind.Folder) FolderSource.SetEnabled(e, false);
            }
            catch (Exception ex) { AppPaths.Log(ex, "快照·恢复禁用态"); }
        }

        static void RestoreMeta(SnapshotItem it)
        {
            try
            {
                if (string.IsNullOrEmpty(it.Id)) return;
                if (string.IsNullOrEmpty(it.Note) && string.IsNullOrEmpty(it.Tag) && string.IsNullOrEmpty(it.Group) && !it.Locked) return;
                EntryMeta.Save(it.Id, it.Note, it.Tag, it.Locked, it.Group);
            }
            catch (Exception ex) { AppPaths.Log(ex, "快照·恢复自定义属性"); }
        }

        /// <summary>导出成可读清单（纯文本，不写系统）。</summary>
        public static string ExportText(SnapshotData d)
        {
            if (d == null) return "";
            var sb = new StringBuilder();
            sb.AppendLine(I18n.T("启动项快照") + " " + d.Id + " · " + d.Created + " · " + d.Total + " " + I18n.T("项"));
            foreach (var it in d.Items)
                sb.AppendLine("[" + it.Kind + "] " + it.Name + (it.Disabled ? " (" + I18n.T("已禁用") + ")" : "") + "  " + (it.Command ?? ""));
            return sb.ToString();
        }
    }
}
