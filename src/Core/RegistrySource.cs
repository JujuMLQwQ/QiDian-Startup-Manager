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

        private static RegistryKey BaseOf(string hive)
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

                            list.Add(new StartupEntry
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
                            });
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

        public static bool SetEnabled(StartupEntry e, bool enable)
        {
            try
            {
                if (enable)
                {
                    // 从隔离区还原
                    string qname = e.Id.StartsWith("qreg|") ? e.Id.Substring(5) : null;
                    if (qname == null) return true;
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
                    AppPaths.Log("启用注册表项 " + e.RegValue);
                    return true;
                }
                else
                {
                    if (e.Id.StartsWith("qreg|")) return true;
                    using (var srcRoot = BaseOf(e.Hive))
                    using (var src = srcRoot.OpenSubKey(e.RegKey, true))
                    {
                        if (src == null) return false;
                        object v = src.GetValue(e.RegValue, null);
                        if (v == null) return false;
                        string data = v as string;
                        if (data == null) data = v.ToString();

                        var item = new QItem
                        {
                            id = Guid.NewGuid().ToString("N"),
                            hive = e.Hive,
                            key = e.RegKey,
                            name = e.RegValue,
                            data = data,
                            scope = e.Scope,
                            time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                            kind = "registry"
                        };
                        using (var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                        using (var q = root.CreateSubKey(QuarantineKey))
                        {
                            q.SetValue(item.id, Json.ToText(item), RegistryValueKind.String);
                        }
                        src.DeleteValue(e.RegValue, false);
                    }
                    AppPaths.Log("禁用注册表项 " + e.RegValue);
                    return true;
                }
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "RegistrySource.SetEnabled");
                return false;
            }
        }

        public static bool Delete(StartupEntry e)
        {
            try
            {
                if (e.Id.StartsWith("qreg|"))
                {
                    string qname = e.Id.Substring(5);
                    using (var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                    using (var q = root.OpenSubKey(QuarantineKey, true))
                    {
                        if (q != null) q.DeleteValue(qname, false);
                    }
                    return true;
                }
                using (var srcRoot = BaseOf(e.Hive))
                using (var src = srcRoot.OpenSubKey(e.RegKey, true))
                {
                    if (src == null) return false;
                    src.DeleteValue(e.RegValue, false);
                }
                AppPaths.Log("删除注册表项 " + e.RegValue);
                return true;
            }
            catch (Exception ex) { AppPaths.Log(ex, "RegistrySource.Delete"); return false; }
        }

        public static bool Write(string hive, string key, string name, string data)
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
    }
}
