using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace QiDian
{
    /// <summary>自检：对四种来源分别做 创建 → 扫描 → 禁用 → 启用 → 删除 的闭环验证。</summary>
    public static class SelfTest
    {
        const string Tag = "QiDianSelfTest";
        static readonly List<string> Lines = new List<string>();
        static int _pass, _fail, _skip;

        static void Ok(string what) { _pass++; Line("  [PASS] " + what); }
        static void Bad(string what, string why) { _fail++; Line("  [FAIL] " + what + "  <- " + why); }
        static void Skip(string what, string why) { _skip++; Line("  [SKIP] " + what + "  (" + why + ")"); }
        static void Line(string s) { Lines.Add(s); }
        static void Check(bool cond, string what, string why) { if (cond) Ok(what); else Bad(what, why); }

        /// <summary>CI 用：只跑不碰系统的纯函数用例（不写注册表、不建任务、不动文件）。</summary>
        public static int RunPure()
        {
            Line("启点自检（纯函数）v" + App.Version + "  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            Line("系统: " + OsInfo.Name);
            Line("");
            try { PureCase(); } catch (Exception ex) { Bad("纯函数用例异常", ex.Message); }
            Line("");
            Line("结果: 通过 " + _pass + " / 失败 " + _fail + " / 跳过 " + _skip);
            string body = string.Join("\r\n", Lines.ToArray());
            foreach (string p in new string[] {
                Path.Combine(AppPaths.DataDir, "selftest-pure.log"),
                Path.Combine(AppPaths.ExeDir, "selftest-pure.log") })
            {
                try { File.WriteAllText(p, body, System.Text.Encoding.UTF8); } catch { }
            }
            return _fail == 0 ? 0 : 1;
        }

        public static int Run()
        {
            Line("启点自检 v" + App.Version + "  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            Line("系统: " + OsInfo.Name + "    管理员: " + (OsInfo.IsAdmin ? "是" : "否"));
            Line("数据目录: " + AppPaths.DataDir);
            Line("");
            try { RegistryCase(); } catch (Exception ex) { Bad("注册表用例异常", ex.Message); }
            try { FolderCase(); } catch (Exception ex) { Bad("启动文件夹用例异常", ex.Message); }
            try { HostedCase(); } catch (Exception ex) { Bad("软件托管用例异常", ex.Message); }
            try { TaskCase(); } catch (Exception ex) { Bad("任务计划用例异常", ex.Message); }
            try { EnricherCase(); } catch (Exception ex) { Bad("文件解析用例异常", ex.Message); }
            try { ScriptCase(); } catch (Exception ex) { Bad("脚本用例异常", ex.Message); }
            try { PureCase(); } catch (Exception ex) { Bad("纯函数用例异常", ex.Message); }
            try { MetaCase(); } catch (Exception ex) { Bad("分组用例异常", ex.Message); }

            Line("");
            Line("结果: 通过 " + _pass + " / 失败 " + _fail + " / 跳过 " + _skip);
            string body = string.Join("\r\n", Lines.ToArray());
            foreach (string p in new string[] {
                Path.Combine(AppPaths.DataDir, "selftest.log"),
                Path.Combine(AppPaths.ExeDir, "selftest.log") })
            {
                try { File.WriteAllText(p, body, System.Text.Encoding.UTF8); } catch { }
            }
            return _fail == 0 ? 0 : 1;
        }

        // ---------- 0. 纯函数 ----------
        static void PureCase()
        {
            Line("[0] 纯函数（版本比较 / 多实例枚举 / 每日一次）");
            Check(UpdateChecker.Compare("1.10.0", "1.9.2") > 0, "版本比较 1.10.0 > 1.9.2", "点分数字比较把 1.10 当成小于 1.9");
            Check(UpdateChecker.Compare("1.10", "1.10.0") == 0, "缺省的补零相等 1.10 == 1.10.0", "补零逻辑不一致");
            Check(UpdateChecker.Compare("1.10.1", "1.10.0") > 0, "补丁号更大的判为新版", "补丁号没比较");
            Check(TaskSource.TaskOptions.InstanceValues.Length == 4, "多实例策略四个取值", "取值数量变了，界面下拉会错位");
            Check(I18n.T(TaskSource.TaskOptions.InstanceLabel("Queue")).Length > 0, "多实例策略有可读标签", "InstanceLabel 返回空");
            Check(UpdateChecker.DueToday(DateTime.Now.ToString("yyyy-MM-dd")) == false, "今天已经查过就不再查", "DueToday 对今天返回 true");
            Check(UpdateChecker.DueToday("") == true, "从未查过时会查一次", "DueToday 对空值返回 false");
            Check(UpdateChecker.Due("", 6) == true, "按间隔判断时没查过也该查", "Due 对空值返回 false");

            // P0-1：启动影响估算（体积 + 签名 + 慢启动目录），纯内存计算，不碰系统
            var impact = new StartupEntry { FileExists = true, FileSize = 2L * 1024 * 1024 };
            int plain = impact.ImpactScore;
            impact.SignedKnown = true; impact.Signed = false;
            Check(impact.ImpactScore > plain, "未签名抬高启动影响估算", "签名加权没生效");
            impact.Signed = true;
            Check(impact.ImpactScore < plain, "已签名略降启动影响估算", "签名加权没生效");
            var slow = new StartupEntry { FileExists = true, FileSize = 2L * 1024 * 1024,
                                         FilePath = @"C:\Users\x\Downloads\a.exe" };
            Check(slow.ImpactScore > plain, "下载目录抬高启动影响估算", "慢启动目录判定没生效");

            // P0-2：服务名校验与关键服务白名单（纯内存，不读注册表、不碰真实服务）
            Check(ServiceSource.ValidName("RpcSs"), "合法服务名通过校验", "ValidName 误拒合法服务名");
            Check(!ServiceSource.ValidName(@"svc\sub"), "服务名含反斜杠被拒绝", "路径分隔符未拦截，可能拼出非预期的注册表键");
            Check(!ServiceSource.ValidName(""), "空服务名被拒绝", "ValidName 接受空串");
            Check(!ServiceSource.ValidName(new string('a', 257)), "超长服务名被拒绝", "ValidName 未限制长度");
            Check(ServiceSource.IsCritical("RpcSs") && ServiceSource.IsCritical("rpcss"), "关键服务白名单大小写不敏感", "白名单比较区分大小写");
            Check(!ServiceSource.IsCritical("QiDianNotAService"), "普通服务不在关键白名单", "非关键服务被误锁");
            var svcEntry = new StartupEntry { Kind = SourceKind.Service };
            Check(svcEntry.KindText == I18n.T("服务"), "服务分类有独立类型文本", "KindText 未分流 Service");
            Check(object.ReferenceEquals(svcEntry.KindBrush, Theme.Accent4), "服务分类使用第五种分类色", "KindBrush 未指向 Accent4");
        }

        // ---------- 0.5 分组 ----------
        static void MetaCase()
        {
            Line("[0.5] 自定义分组（entries.json 往返）");
            string id = "__selftest_group_" + Guid.NewGuid().ToString("N");
            EntryMeta.Save(id, "", "", false, "工作");
            string g = EntryMeta.Get(id).Group;
            Check(g == "工作", "分组写入后能读回", "读到的是 " + (g ?? "(空)"));
            EntryMeta.Save(id, "", "", false, "");
            string g2 = EntryMeta.Get(id).Group;
            Check(string.IsNullOrEmpty(g2), "清空分组后条目自动抹掉", "清空后还剩分组 " + g2);
        }

        // ---------- 1. 注册表 ----------
        static void RegistryCase()
        {
            Line("[1] 注册表 HKCU Run");
            const string key = @"Software\Microsoft\Windows\CurrentVersion\Run";
            const string exe = @"C:\Windows\System32\notepad.exe";
            CleanupReg(key);

            Check(RegistrySource.Write("HKCU", key, Tag, "\"" + exe + "\" --selftest"), "写入测试启动项", "Write 返回 false");
            var e = Find(RegistrySource.Scan(), SourceKind.Registry, Tag);
            Check(e != null, "扫描能读到新启动项", "扫描结果里找不到 " + Tag);
            if (e == null) { return; }
            Check(!e.Disabled, "新项状态为启用", "Disabled 标记异常");

            bool soft = RegistrySource.CanSoftToggle(e);
            Check(RegistrySource.SetEnabled(e, false), soft ? "禁用（只写标记，值留在原地）" : "禁用（移入隔离区）", "SetEnabled(false) 返回 false");
            if (soft)
            {
                Check(RegValue(key, Tag) != null, "原位置注册表值仍在", "值被移除了 " + key);
                Check(Approved.IsDisabled("HKCU", Approved.RunKeyOf("HKCU"), Tag), "StartupApproved 标记为禁用", "标记没写进 StartupApproved");
            }
            else
            {
                Check(RegValue(key, Tag) == null, "原位置注册表值已移除", "值仍在 " + key);
                Check(!string.IsNullOrEmpty(QuarantineOf(Tag)), "隔离区留有备份", "隔离区没有该项");
            }
            var off = Find(RegistrySource.Scan(), SourceKind.Registry, Tag);
            Check(off != null && off.Disabled, "扫描结果中标记为已禁用", "未标记为禁用");

            if (off != null)
            {
                Check(RegistrySource.SetEnabled(off, true), soft ? "启用（清除标记）" : "启用（从隔离区写回原位）", "SetEnabled(true) 返回 false");
                Check(RegValue(key, Tag) != null, "注册表值在原位可用", "值未就绪");
                if (soft) Check(!Approved.IsDisabled("HKCU", Approved.RunKeyOf("HKCU"), Tag), "标记已清除", "标记仍为禁用");
                var on = Find(RegistrySource.Scan(), SourceKind.Registry, Tag);
                Check(on != null && !on.Disabled, "扫描结果状态恢复为启用", "状态仍为禁用");
                if (on != null)
                {
                    Check(RegistrySource.Delete(on), "删除启动项", "Delete 返回 false");
                    Check(RegValue(key, Tag) == null, "注册表值已彻底删除", "值仍存在");
                    Check(Find(RegistrySource.Scan(), SourceKind.Registry, Tag) == null, "扫描结果不再出现", "仍能扫描到");
                }
            }
            CleanupReg(key);
            Line("");
        }

        // ---------- 2. 启动文件夹 ----------
        static void FolderCase()
        {
            Line("[2] 启动文件夹");
            CleanupFolder();
            const string target = @"C:\Windows\System32\notepad.exe";
            Check(FolderSource.Create(false, Tag, target, "", ""), "创建 .lnk 快捷方式", "Create 返回 false");
            var e = Find(FolderSource.Scan(), SourceKind.Folder, Tag);
            Check(e != null, "扫描能读到快捷方式", "扫描结果里找不到 " + Tag);
            if (e == null) { CleanupFolder(); return; }
            string path = e.ItemPath;
            Check(File.Exists(path), "快捷方式文件存在", path);

            bool soft = FolderSource.CanSoftToggle(e);
            Check(FolderSource.SetEnabled(e, false), soft ? "禁用（只写标记，文件留在原地）" : "禁用（移入隔离目录）", "SetEnabled(false) 返回 false");
            if (soft)
            {
                Check(File.Exists(path), "快捷方式仍在启动文件夹", "文件被移走了 " + path);
                Check(Approved.IsDisabled("HKCU", Approved.FolderKey, Path.GetFileName(path)), "StartupApproved 标记为禁用", "标记没写进 StartupApproved");
            }
            else Check(!File.Exists(path), "原快捷方式已移走", "文件仍在 " + path);
            var off = Find(FolderSource.Scan(), SourceKind.Folder, Tag);
            Check(off != null && off.Disabled, "扫描结果中标记为已禁用", "未标记为禁用");
            if (off != null)
            {
                Check(FolderSource.SetEnabled(off, true), soft ? "启用（清除标记）" : "启用（移回启动文件夹）", "SetEnabled(true) 返回 false");
                Check(File.Exists(path), "快捷方式在原位可用", "文件缺失");
                if (soft) Check(!Approved.IsDisabled("HKCU", Approved.FolderKey, Path.GetFileName(path)), "标记已清除", "标记仍为禁用");
                var on = Find(FolderSource.Scan(), SourceKind.Folder, Tag);
                if (on != null)
                {
                    Check(FolderSource.Delete(on), "删除快捷方式", "Delete 返回 false");
                    Check(!File.Exists(path), "文件已彻底删除", "文件仍存在");
                }
            }
            CleanupFolder();
            Line("");
        }

        // ---------- 3. 软件托管 ----------
        static void HostedCase()
        {
            Line("[3] 软件托管");
            CleanupHosted();
            Check(HostedSource.Add(Tag, @"C:\Windows\System32\notepad.exe", "", "", 0, false, false, true) != null, "添加托管项", "Add 返回 null");
            var e = Find(HostedSource.Scan(), SourceKind.Hosted, Tag);
            Check(e != null, "扫描能读到托管项", "扫描结果里找不到 " + Tag);
            if (e != null)
            {
                Check(HostedSource.SetEnabled(e, false), "禁用托管项", "SetEnabled(false) 返回 false");
                Check(HostedEnabled(Tag) == false, "存储中标记为不启用", "Enabled 仍为 true");
                var off = Find(HostedSource.Scan(), SourceKind.Hosted, Tag);
                Check(off != null && off.Disabled, "扫描结果中标记为已禁用", "未标记为禁用");
                if (off != null) Check(HostedSource.SetEnabled(off, true), "重新启用托管项", "SetEnabled(true) 返回 false");
                Check(HostedEnabled(Tag) == true, "存储中标记为启用", "Enabled 仍为 false");
                var on = Find(HostedSource.Scan(), SourceKind.Hosted, Tag);
                if (on != null)
                {
                    Check(HostedSource.Delete(on), "删除托管项", "Delete 返回 false");
                    Check(HostedEnabled(Tag) == null, "存储中已移除该项", "记录仍存在");
                }
            }
            CleanupHosted();
            Line("");
        }

        // ---------- 4. 任务计划 ----------
        static void TaskCase()
        {
            Line("[4] 任务计划");
            try { TaskSource.Delete(Tag); } catch { }
            var r = TaskSource.Create(Tag, @"C:\Windows\System32\notepad.exe", "", "", true, false);
            if (r == null || r.ExitCode != 0)
            {
                string why = (r == null) ? "无返回" : ("schtasks exit=" + r.ExitCode + " " + (r.Out + r.Err).Trim().Replace("\r\n", " "));
                if (!OsInfo.IsAdmin)
                {
                    // 非管理员无法在 \Windows\System32\Tasks 下创建任务，退化为只读校验
                    var names = TaskSource.ListTaskNames();
                    Check(names.Count > 0, "枚举系统计划任务（只读校验）", "任务列表为空");
                    if (names.Count > 0)
                    {
                        string probe = null;
                        foreach (var n in names) { if (n.IndexOf("QiDian", StringComparison.OrdinalIgnoreCase) < 0) { probe = n; break; } }
                        Check(!string.IsNullOrEmpty(probe), "取到可用样本任务", "没有可读任务");
                        if (!string.IsNullOrEmpty(probe))
                        {
                            string xml = TaskSource.QueryXml(probe);
                            Check(!string.IsNullOrEmpty(xml) && xml.IndexOf("<Task", StringComparison.OrdinalIgnoreCase) >= 0, "读取任务 XML 定义", "XML 为空或不含 <Task");
                        }
                    }
                    Skip("任务创建/禁用/删除（需要管理员）", why);
                }
                else Skip("创建计划任务", why);
                try { TaskSource.Delete(Tag); } catch { }
                Line("");
                return;
            }
            Ok("创建计划任务（登录触发）");
            var e = Find(TaskSource.Scan(null), SourceKind.Task, Tag);
            Check(e != null, "扫描能读到计划任务", "扫描结果里找不到 " + Tag);
            if (e != null)
            {
                Check(TaskSource.SetEnabled(Tag, false), "禁用计划任务", "schtasks /change /disable 失败");
                Check(!string.IsNullOrEmpty(TaskSource.QueryXml(Tag)), "禁用后任务仍存在", "任务被误删");
                Check(TaskSource.SetEnabled(Tag, true), "启用计划任务", "schtasks /change /enable 失败");
            }
            Check(TaskSource.Delete(Tag), "删除计划任务", "schtasks /delete 失败");
            Line("");
        }

        // ---------- 5. 文件解析 / 风险评估 ----------
        static void EnricherCase()
        {
            Line("[5] 文件解析与风险评估");
            var e = new StartupEntry();
            e.Name = "自检记事本";
            e.Command = "\"C:\\Windows\\System32\\notepad.exe\"";
            e.Kind = SourceKind.Registry;
            e.Location = "注册表 · 用户";
            Enricher.Enrich(e);
            Check(e.FileExists, "识别到目标文件存在", "FileExists=false");
            Check(!string.IsNullOrEmpty(e.Publisher), "读取到发布者信息", "Publisher 为空");
            Check(e.FileSize > 0, "读取到文件大小", "FileSize=0");
            Check(e.Icon != null, "提取到程序图标", "Icon=null");
            Line("");
        }

        // ---------- 6. 脚本：宿主识别与启动方式 ----------
        static void ScriptCase()
        {
            Line("[6] 脚本宿主与图标");
            string dir = Path.Combine(Path.GetTempPath(), "qidian-selftest");
            try { Directory.CreateDirectory(dir); } catch { }
            string bat = Path.Combine(dir, "hello.bat");
            string ps1 = Path.Combine(dir, "hello.ps1");
            try
            {
                File.WriteAllText(bat, "@echo off\r\necho hi\r\n");
                File.WriteAllText(ps1, "Write-Output hi\r\n");
            }
            catch (Exception ex) { Skip("脚本用例（写测试文件失败）", ex.Message); Line(""); return; }

            string cmdLine = "cmd.exe /c \"" + bat + "\"";
            string subject = Cmd.ResolveSubject(cmdLine);
            Check(string.Equals(subject, bat, StringComparison.OrdinalIgnoreCase), "从 cmd /c 里认出真正的批处理", "ResolveSubject=" + subject);
            Check(FileMeta.ScriptKindOf(bat) == "批处理", "识别批处理类型", "ScriptKind=" + FileMeta.ScriptKindOf(bat));
            Check(FileMeta.GlyphFor(bat).EndsWith("cmd.exe", StringComparison.OrdinalIgnoreCase), "批处理图标取 cmd 的", "GlyphFor=" + FileMeta.GlyphFor(bat));

            string host, hostArgs;
            bool isHost = Cmd.TryScriptHost(ps1, "", out host, out hostArgs);
            Check(isHost && host != null && host.IndexOf("powershell", StringComparison.OrdinalIgnoreCase) >= 0, "PowerShell 脚本交给 powershell 宿主", "host=" + host);
            Check(isHost && hostArgs != null && hostArgs.IndexOf("-File", StringComparison.OrdinalIgnoreCase) >= 0, "宿主参数带 -File", "args=" + hostArgs);

            var e = new StartupEntry();
            e.Name = "自检脚本项";
            e.Kind = SourceKind.Registry;
            e.Location = "注册表 · 用户";
            e.Command = cmdLine;
            Enricher.Enrich(e);
            Check(e.FileExists, "按脚本本身判定文件存在", "FileExists=false（可能还在看 cmd.exe）");
            Check(e.ScriptKind == "批处理", "条目记下脚本类型", "ScriptKind=" + (e.ScriptKind ?? "null"));
            Check(!string.IsNullOrEmpty(e.LaunchLine), "详情页有启动方式一行", "LaunchLine 为空");
            Check(e.Icon != null, "脚本项有图标", "Icon=null");

            try { File.Delete(bat); } catch { }
            var gone = new StartupEntry();
            gone.Name = "自检脚本项-已删除";
            gone.Kind = SourceKind.Registry;
            gone.Location = "注册表 · 用户";
            gone.Command = cmdLine;
            Enricher.Enrich(gone);
            Check(!gone.FileExists && gone.Missing, "脚本被删后如实报缺失", "仍然认为文件存在（宿主还在）");

            try { File.Delete(ps1); Directory.Delete(dir, true); } catch { }
            Line("");
        }

        // ---------- 工具 ----------
        static StartupEntry Find(List<StartupEntry> list, SourceKind kind, string name)
        {
            if (list == null) return null;
            foreach (var e in list)
            {
                if (e.Kind != kind) continue;
                if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)) return e;
                if (e.Id != null && e.Id.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return e;
            }
            return null;
        }

        static object RegValue(string key, string name)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(key, false))
            {
                if (k == null) return null;
                return k.GetValue(name);
            }
        }

        static string QuarantineOf(string name)
        {
            try
            {
                using (var q = Registry.CurrentUser.OpenSubKey(@"Software\QiDian\Quarantine", false))
                {
                    if (q == null) return null;
                    foreach (var vn in q.GetValueNames())
                        if (vn.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return vn;
                    foreach (var vn in q.GetValueNames())
                    {
                        object v = q.GetValue(vn);
                        if (v != null && v.ToString().IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return vn;
                    }
                }
            }
            catch { }
            return null;
        }

        static bool? HostedEnabled(string name)
        {
            foreach (var it in HostedSource.Load())
                if (string.Equals(it.Name, name, StringComparison.OrdinalIgnoreCase)) return it.Enabled;
            return null;
        }

        static void CleanupReg(string key)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(key, true))
                    if (k != null && k.GetValue(Tag) != null) k.DeleteValue(Tag, false);
            }
            catch { }
            try
            {
                using (var m = Registry.CurrentUser.OpenSubKey(Approved.RunKeyOf("HKCU"), true))
                    if (m != null && m.GetValue(Tag) != null) m.DeleteValue(Tag, false);
            }
            catch { }
            try
            {
                using (var q = Registry.CurrentUser.OpenSubKey(@"Software\QiDian\Quarantine", true))
                {
                    if (q == null) return;
                    foreach (var sub in q.GetSubKeyNames())
                        if (sub.IndexOf(Tag, StringComparison.OrdinalIgnoreCase) >= 0) q.DeleteSubKeyTree(sub, false);
                }
            }
            catch { }
        }

        static void CleanupFolder()
        {
            try
            {
                using (var m = Registry.CurrentUser.OpenSubKey(Approved.FolderKey, true))
                {
                    if (m != null)
                        foreach (var vn in m.GetValueNames())
                            if (vn.IndexOf(Tag, StringComparison.OrdinalIgnoreCase) >= 0) m.DeleteValue(vn, false);
                }
            }
            catch { }
            try
            {
                foreach (var f in Directory.GetFiles(FolderSource.UserStartup))
                    if (Path.GetFileName(f).IndexOf(Tag, StringComparison.OrdinalIgnoreCase) >= 0) File.Delete(f);
            }
            catch { }
            try
            {
                string root = FolderSource.QuarantineRoot;
                if (Directory.Exists(root))
                    foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                        if (Path.GetFileName(f).IndexOf(Tag, StringComparison.OrdinalIgnoreCase) >= 0) File.Delete(f);
            }
            catch { }
        }

        static void CleanupHosted()
        {
            var all = HostedSource.Load();
            var keep = new List<HostedItem>();
            foreach (var it in all) if (!(it.Name == Tag)) keep.Add(it);
            HostedSource.Save(keep);
        }
    }
}
