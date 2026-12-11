using System;
using System.Collections.Generic;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace QiDian
{
    public static class RegistrySource
    {
        public class Target
        {
            public string Hive;     // HKCU / HKLM
            public string Key;
            public string Label;
            public string Scope;    // 用户 / 系统
            public bool RunOnce;
            public override string ToString() { return Label; }
        }

        public static readonly List<Target> Targets = new List<Target>
        {
            new Target { Hive="HKCU", Key=@"Software\Microsoft\Windows\CurrentVersion\Run", Label=@"HKCU\...\CurrentVersion\Run", Scope="用户" },
            new Target { Hive="HKCU", Key=@"Software\Microsoft\Windows\CurrentVersion\RunOnce", Label=@"HKCU\...\RunOnce", Scope="用户", RunOnce=true },
            new Target { Hive="HKLM", Key=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", Label=@"HKLM\...\CurrentVersion\Run", Scope="系统" },
            new Target { Hive="HKLM", Key=@"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce", Label=@"HKLM\...\RunOnce", Scope="系统", RunOnce=true },
            new Target { Hive="HKLM", Key=@"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Run", Label=@"HKLM\Wow6432Node\...\Run", Scope="系统" },
            new Target { Hive="HKLM", Key=@"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\RunOnce", Label=@"HKLM\Wow6432Node\...\RunOnce", Scope="系统", RunOnce=true },
            new Target { Hive="HKCU", Key=@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", Label=@"HKCU\...\Policies\Explorer\Run", Scope="用户" },
            new Target { Hive="HKLM", Key=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", Label=@"HKLM\...\Policies\Explorer\Run", Scope="系统" },
        };

        public const string QuarantineKey = @"Software\QiDian\Quarantine";

        public static bool IsAdmin()
        {
            try
            {
                var id = WindowsIdentity.GetCurrent();
                var p = new WindowsPrincipal(id);
                return p.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        internal static RegistryKey BaseOf(string hive)
        {
            if (hive == "HKLM") return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            return RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        }

        public static List<StartupEntry> Scan()
        {
            var list = new List<StartupEntry>();
            foreach (var t in Targets)
            {
                try
                {
                    using (var root = BaseOf(t.Hive))
                    using (var key = root.OpenSubKey(t.Key, false))
                    {
                        if (key == null) continue;
                        foreach (string name in key.GetValueNames())
                        {
                            if (string.IsNullOrEmpty(name)) continue;
                            string val = null;
                            try { val = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string; } catch { }
                            if (string.IsNullOrEmpty(val)) continue;

                            var entry = new StartupEntry
                            {
                                Id = "reg|" + t.Hive + "|" + t.Key + "|" + name,
                                Name = name,
                                Command = val,
                                Location = t.Hive + @"\" + t.Key,
                                Kind = SourceKind.Registry,
                                Scope = t.Scope,
                                NeedsAdmin = (t.Hive == "HKLM"),
                                Hive = t.Hive,
                                RegKey = t.Key,
                                RegValue = name,
                                TaskTrigger = t.RunOnce ? "仅一次" : null
                            };
                            // 任务管理器里被关掉的项：值还在，只是 StartupApproved 里打了禁用标记
                            if (!t.RunOnce && Approved.IsDisabled(t.Hive, Approved.RunKeyOf(t.Hive), name))
                                entry.Disabled = true;
                            list.Add(entry);
                        }
                    }
                }
                catch (Exception ex) { AppPaths.Log(ex, "RegistrySource.Scan " + t.Label); }
            }

            // 已禁用的条目
            list.AddRange(ScanQuarantine());
            return list;
        }

        public class QItem
        {
            public string id;
            public string hive;
            public string key;
            public string name;
            public string data;
            public string scope;
            public string time;
            public string kind;
        }

        private static List<StartupEntry> ScanQuarantine()
        {
            var list = new List<StartupEntry>();
            try
            {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                using (var q = root.OpenSubKey(QuarantineKey, false))
                {
                    if (q == null) return list;
                    foreach (string vn in q.GetValueNames())
                    {
                        string raw = q.GetValue(vn) as string;
                        if (string.IsNullOrEmpty(raw)) continue;
                        QItem it = null;
                        try { it = Json.LoadFromString<QItem>(raw); } catch { }
                        if (it == null) continue;
                        var e = new StartupEntry
                        {
                            Id = "qreg|" + vn,
                            Name = it.name,
                            Command = it.data,
                            Location = it.hive + @"\" + it.key,
                            Kind = SourceKind.Registry,
                            Scope = it.scope,
                            NeedsAdmin = (it.hive == "HKLM"),
                            Hive = it.hive,
                            RegKey = it.key,
                            RegValue = it.name,
                            Disabled = true,
                            TaskTrigger = "已从系统卸载到隔离区"
                        };
                        list.Add(e);
                    }
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "ScanQuarantine"); }
            return list;
        }

        static Dictionary<string, object> ArgsOf(StartupEntry e, bool enable)
        {
            var a = new Dictionary<string, object>();
            a["enable"] = enable;
            a["id"] = e.Id ?? "";
            a["hive"] = string.IsNullOrEmpty(e.Hive) ? "HKCU" : e.Hive;
            a["key"] = e.RegKey ?? "";
            a["name"] = e.RegValue ?? "";
            a["scope"] = string.IsNullOrEmpty(e.Scope) ? "用户" : e.Scope;
            return a;
        }

        /// <summary>能不能走「软禁用」：Win8 起、且不是隔离区里的历史项。</summary>
        public static bool CanSoftToggle(StartupEntry e)
        {
            if (!OsInfo.HasStartupApproved) return false;
            if ((e.Id ?? "").StartsWith("qreg|")) return false;
            return e.Hive == "HKCU" || e.Hive == "HKLM" || e.Hive == "HKLM32";
        }

        public static bool SetEnabled(StartupEntry e, bool enable)
        {
            // 优先软禁用：只写标记，命令留在原地，任务管理器里看到的状态也一致
            if (CanSoftToggle(e))
            {
                bool soft = Approved.Set(e.Hive, Approved.RunKeyOf(e.Hive), e.RegValue, !enable);
                if (soft)
                {
                    AppPaths.Log((enable ? "启用" : "禁用") + "注册表项（标记）" + e.RegValue);
                    return true;
                }
                AppPaths.Log("写启动项标记失败，退回隔离式禁用：" + e.RegValue);
            }
            var a = ArgsOf(e, enable);
            // 用户级键普通权限就能写，系统级交给提权代理
            if (!e.NeedsAdmin || Priv.CanLocal) return ApplyToggle(a);
            string err;
            bool ok = Priv.ExecBool("reg.toggle", a, out err);
            if (err != null) AppPaths.Log("切换注册表启动项失败：" + err);
            return ok;
        }

        /// <summary>真正干活的实现：本地调用与提权代理共用同一份逻辑。</summary>
        internal static bool ApplyToggle(Dictionary<string, object> a)
        {
            try
            {
                bool enable = Priv.Bool(a, "enable", false);
                string id = Priv.Str(a, "id", "");
                string hive = Priv.Str(a, "hive", "HKCU");
                string key = Priv.Str(a, "key", "");
                string name = Priv.Str(a, "name", "");
                string scope = Priv.Str(a, "scope", "用户");

                if (enable)
                {
                    // 从隔离区还原
                    if (!id.StartsWith("qreg|")) return true;
                    string qname = id.Substring(5);
                    using (var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                    using (var q = root.OpenSubKey(QuarantineKey, true))
                    {
                        if (q == null) return false;
                        string raw = q.GetValue(qname) as string;
                        if (string.IsNullOrEmpty(raw)) return false;
                        var it = Json.LoadFromString<QItem>(raw);
                        if (it == null) return false;
                        using (var dstRoot = BaseOf(it.hive))
                        using (var dst = dstRoot.OpenSubKey(it.key, true))
                        {
                            if (dst == null) return false;
                            dst.SetValue(it.name, it.data, RegistryValueKind.String);
                        }
                        q.DeleteValue(qname, false);
                    }
                    AppPaths.Log("启用注册表项 " + name);
                    return true;
                }

                if (id.StartsWith("qreg|")) return true;
                using (var srcRoot = BaseOf(hive))
                using (var src = srcRoot.OpenSubKey(key, true))
                {
                    if (src == null) return false;
                    object v = src.GetValue(name, null);
                    if (v == null) return false;
                    string data = v as string;
                    if (data == null) data = v.ToString();

                    var item = new QItem
                    {
                        id = Guid.NewGuid().ToString("N"),
                        hive = hive,
                        key = key,
                        name = name,
                        data = data,
                        scope = scope,
                        time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                        kind = "registry"
                    };
                    using (var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                    using (var q = root.CreateSubKey(QuarantineKey))
                    {
                        q.SetValue(item.id, Json.ToText(item), RegistryValueKind.String);
                    }
                    src.DeleteValue(name, false);
                }
                AppPaths.Log("禁用注册表项 " + name);
                return true;
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "RegistrySource.ApplyToggle");
                return false;
            }
        }

        public static bool Delete(StartupEntry e)
        {
            bool q = (e.Id ?? "").StartsWith("qreg|");
            var a = new Dictionary<string, object>();
            a["quarantine"] = q;
            a["qname"] = q ? e.Id.Substring(5) : "";
            a["hive"] = string.IsNullOrEmpty(e.Hive) ? "HKCU" : e.Hive;
            a["key"] = e.RegKey ?? "";
            a["name"] = e.RegValue ?? "";
            if (!e.NeedsAdmin || Priv.CanLocal) return ApplyDelete(a);
            string err;
            bool ok = Priv.ExecBool("reg.remove", a, out err);
            if (err != null) AppPaths.Log("删除注册表启动项失败：" + err);
            return ok;
        }

        internal static bool ApplyDelete(Dictionary<string, object> a)
        {
            try
            {
                bool q = Priv.Bool(a, "quarantine", false);
                string qname = Priv.Str(a, "qname", "");
                string hive = Priv.Str(a, "hive", "HKCU");
                string key = Priv.Str(a, "key", "");
                string name = Priv.Str(a, "name", "");

                if (q)
                {
                    using (var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                    using (var k = root.OpenSubKey(QuarantineKey, true))
                    {
                        if (k != null) k.DeleteValue(qname, false);
                    }
                    return true;
                }
                using (var srcRoot = BaseOf(hive))
                using (var src = srcRoot.OpenSubKey(key, true))
                {
                    if (src == null) return false;
                    src.DeleteValue(name, false);
                }
                AppPaths.Log("删除注册表项 " + name);
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "RegistrySource.ApplyDelete"); return false; }
        }

        public static bool Write(string hive, string key, string name, string data)
        {
            // 系统级键普通权限写不进，交给提权代理
            bool needAdmin = (hive == "HKLM");
            if (needAdmin && !Priv.CanLocal)
            {
                var a = new Dictionary<string, object>();
                a["hive"] = hive;
                a["key"] = key;
                a["name"] = name;
                a["data"] = data;
                string err;
                bool ok = Priv.ExecBool("reg.write", a, out err);
                if (err != null) AppPaths.Log("写入注册表失败：" + err);
                return ok;
            }
            return WriteLocal(hive, key, name, data);
        }

        internal static bool WriteLocal(string hive, string key, string name, string data)
        {
            try
            {
                using (var root = BaseOf(hive))
                using (var k = root.CreateSubKey(key))
                {
                    if (k == null) return false;
                    k.SetValue(name, data, RegistryValueKind.String);
                    return true;
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "RegistrySource.Write"); return false; }
        }

        /// <summary>写 REG_BINARY；提权代理用它给启动项打软禁用标记。</summary>
        internal static bool WriteBytes(string hive, string key, string name, string base64)
        {
            try
            {
                byte[] data = Convert.FromBase64String(base64);
                return Approved.WriteLocal(hive, key, name, data);
            }
            catch (Exception ex) { AppPaths.Log(ex, "RegistrySource.WriteBytes"); return false; }
        }

        internal static bool DeleteValue(string hive, string key, string name)
        {
            try
            {
                using (var root = BaseOf(hive))
                using (var k = root.OpenSubKey(key, true))
                {
                    if (k == null) return false;
                    k.DeleteValue(name, false);
                    return true;
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "RegistrySource.DeleteValue"); return false; }
        }
    }
}
