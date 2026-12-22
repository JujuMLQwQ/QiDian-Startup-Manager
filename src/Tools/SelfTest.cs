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
            try { AutoDetectCase(); } catch (Exception ex) { Bad("自动识别用例异常", ex.Message); }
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
            try { HostedCase(); } catch (Exception ex) { Bad("起点托管用例异常", ex.Message); }
            try { TaskCase(); } catch (Exception ex) { Bad("任务计划用例异常", ex.Message); }
            try { EnricherCase(); } catch (Exception ex) { Bad("文件解析用例异常", ex.Message); }
            try { ScriptCase(); } catch (Exception ex) { Bad("脚本用例异常", ex.Message); }
            try { PureCase(); } catch (Exception ex) { Bad("纯函数用例异常", ex.Message); }
            try { MetaCase(); } catch (Exception ex) { Bad("分组用例异常", ex.Message); }
            try { ServiceCase(); } catch (Exception ex) { Bad("服务只读快照用例异常", ex.Message); }
            try { SnapshotCase(); } catch (Exception ex) { Bad("启动项快照用例异常", ex.Message); }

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
            Check(Settings.Current.ServiceProtection, "服务保护默认开启", "服务保护默认值不是开启");
            Check(ServiceSource.Guarded("RpcSs") && !ServiceSource.Guarded("QiDianNotAService"), "保护开启时关键服务被锁", "Guarded 未按开关判定");
            Check(I18n.ProtectionPhrases.Length == I18n.Codes.Length, "七语确认短语数量与语言数一致", "确认短语数不等于七");
            bool phraseOk = true, phraseDiff = true;
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < I18n.Codes.Length; i++)
            {
                string p = I18n.ProtectionPhrases[i];
                if (string.IsNullOrEmpty(p)) phraseOk = false;
                if (!seen.Add(p)) phraseDiff = false;
            }
            Check(phraseOk, "七语确认短语均非空", "存在空的确认短语");
            Check(phraseDiff, "七语确认短语互不相同", "不同语言共用了同一句确认短语");
            var svcEntry = new StartupEntry { Kind = SourceKind.Service };
            Check(svcEntry.KindText == I18n.T("服务"), "服务分类有独立类型文本", "KindText 未分流 Service");
            Check(object.ReferenceEquals(svcEntry.KindBrush, Theme.Accent4), "服务分类使用第五种分类色", "KindBrush 未指向 Accent4");

            // v1.25.0 系统设置入口：纯函数覆盖 Win7 / Win8+ / Win10 1607+ 三条分支
            var v7 = new Version(6, 1, 7601);
            var v8 = new Version(6, 2, 9200);
            var v10 = new Version(10, 0, 10240);
            var v1607 = new Version(10, 0, 14393);
            Check(Shell.SystemEntryTarget(0, v7) == "msconfig.exe", "Win7 注册表入口走 msconfig", "Win7 分支未命中");
            Check(Shell.SystemEntryTarget(0, v8) == "taskmgr.exe" && Shell.SystemEntryArgs(0, v8) == "/0 /startup", "Win8 注册表入口走任务管理器启动页", "Win8 分支或参数不对");
            Check(Shell.SystemEntryTarget(0, v10) == "taskmgr.exe", "早期 Win10 仍走任务管理器启动页", "Build 号阈值判错");
            Check(Shell.SystemEntryTarget(0, v1607) == "ms-settings:startup-apps" && Shell.SystemEntryArgs(0, v1607) == "", "Win10 1607+ 走设置里的启动应用页", "设置页分支或参数不对");
            Check(Shell.SystemEntryTarget(1, v1607) == "explorer.exe" && Shell.SystemEntryArgs(1, v1607) == "shell:startup", "启动文件夹入口指向 shell:startup", "启动文件夹参数不对");
            Check(Shell.SystemEntryTarget(2, v7) == "taskschd.msc" && Shell.SystemEntryTarget(4, v7) == "services.msc", "任务计划与服务入口 Win7 也可用", "Win7 下缺少 msc 入口");
            Check(Shell.SystemEntryTarget(3, v1607) == null && Shell.SystemEntryTarget(-1, v1607) == null, "起点托管与总览页没有系统设置入口", "不该出现的入口被放行");
            Check(Shell.SystemEntryArgs(2, v1607) == "" && Shell.SystemEntryArgs(4, v1607) == "", "msc 入口不带额外参数", "msc 入口被拼了参数");
            Line("OSVersion=" + OsInfo.Ver + " 当前注册表入口=" + Shell.SystemEntryTarget(0) + " 参数=" + Shell.SystemEntryArgs(0));

            // v1.25.5 R10：卸载键版本校准的纯判定边界。只算布尔值，绝不读/写注册表。
            string r10OtherDir = Path.Combine(Path.GetTempPath(), "QiDianR10NeverExists");
            Check(InstallMetadata.DefaultUninstallKey == @"Software\Microsoft\Windows\CurrentVersion\Uninstall\QiDianStartupManager",
                "默认卸载键路径与安装器常量一致", "InstallMetadata.DefaultUninstallKey 与 Installer.cs 的 UninstallKey 不一致");
            Check(!InstallMetadata.NeedsSync("1.25.4", AppPaths.ExeDir, true), "便携版不校准卸载键", "便携版竟然会写卸载键");
            Check(!InstallMetadata.NeedsSync("", AppPaths.ExeDir, false), "键版本为空不校准", "空 DisplayVersion 被放行");
            Check(!InstallMetadata.NeedsSync("1.25.4", "", false), "安装目录为空不校准", "空 InstallLocation 被放行");
            Check(!InstallMetadata.NeedsSync("1.25.4", r10OtherDir, false), "安装目录与 exe 目录不同不校准", "目录不匹配竟然会写别人的卸载键");
            Check(!InstallMetadata.NeedsSync(App.Version, AppPaths.ExeDir, false), "同版本不校准", "同版本被重复写入");
            Check(!InstallMetadata.NeedsSync("99.0.0", AppPaths.ExeDir, false), "更高版本不校准", "更高版本可能被写低");
            Check(InstallMetadata.NeedsSync("1.25.4", AppPaths.ExeDir, false), "旧版本且目录一致时校准", "真正需要校准的场景被漏掉");
            Check(InstallMetadata.NeedsSync("1.25.4", AppPaths.ExeDir.ToUpperInvariant(), false), "安装目录大小写不敏感归一", "目录比较区分了大小写");

            // v1.25.2 桌面快捷方式：只测纯函数与失败边界，绝不在真实桌面创建文件
            Check(DesktopShortcut.LnkName == App.AppName, "桌面快捷方式名与 AppName 一致", "与安装器生成的图标不同名");
            Check(Path.GetFileName(DesktopShortcut.LnkPath) == App.AppName + ".lnk", "桌面快捷方式文件名正确", "LnkPath 拼错");
            Check(!string.IsNullOrEmpty(DesktopShortcut.DesktopDir) && Path.IsPathRooted(DesktopShortcut.DesktopDir), "能解析到真实桌面目录", "DesktopDirectory 为空或相对路径");
            Check(DesktopShortcut.ReadTarget(Path.Combine(AppPaths.DataDir, "no-such-file.lnk")) == null, "读不存在的快捷方式返回 null", "ReadTarget 对缺失文件未返回 null");
            DesktopShortcut.TestDir = Path.Combine(AppPaths.DataDir, "desk-never-exists");
            string dsDetail;
            Check(DesktopShortcut.Create(out dsDetail) == "failed", "目录不可用时创建失败且不写文件", "无效目录竟然返回成功");
            DesktopShortcut.TestDir = null;
            Check(DesktopShortcut.TestDir == null, "测试注入已复位", "TestDir 未复位会污染真实桌面路径");

            // v1.15.0 服务深化：全为纯内存计算，不读注册表、不碰真实服务
            Check(ServiceInfo.HasUnquotedPathRisk(@"C:\Program Files\foo\a.exe"), "识别未加引号且含空格的服务路径", "Unquoted Service Path 形态没认出来");
            Check(!ServiceInfo.HasUnquotedPathRisk("\"C:\\Program Files\\foo\\a.exe\""), "加了引号的服务路径不算风险", "已加引号却被误报");
            Check(!ServiceInfo.HasUnquotedPathRisk(@"C:\Windows\System32\svchost.exe -k netsvcs"), "svchost 常规命令行不算风险", "参数里的空格被误判成路径空格");
            Check(ServiceInfo.Indirect("普通文本") == "普通文本", "非间接字符串原样返回", "Indirect 改写了普通文本");
            Check(ServiceInfo.CleanImage(@"\??\C:\Windows\a.exe") == @"C:\Windows\a.exe", "清掉 ImagePath 的 \\??\\ 前缀", "CleanImage 没处理 NT 路径前缀");

            var d = new ServiceDetail { StartType = 2, Delayed = true, State = 4, Pid = 1234 };
            Check(d.StartupTypeText == I18n.T("自动（延迟启动）"), "启动类型区分自动延迟", "StartupTypeText 未区分 Delayed");
            Check(d.StateText == I18n.T("运行中"), "SCM 状态 4 显示为运行中", "StateText 映射错了");
            Check(d.PidText == "1234", "进程 ID 正常显示", "PidText 映射错了");
            Check(new ServiceDetail { StartType = 3, TriggerStart = true }.StartupTypeText == I18n.T("手动（触发启动）"), "启动类型区分触发启动", "TriggerStart 没体现在启动类型里");
            Check(new ServiceDetail { StartType = 4 }.StartupTypeText == I18n.T("已禁用服务"), "启动类型区分已禁用", "Start=4 没显示为已禁用");
            var se = new StartupEntry { Kind = SourceKind.Service, Service = new ServiceDetail { StartType = 2 } };
            Check(se.StateText == I18n.T("自动"), "服务状态胶囊显示启动类型", "StateText 未走服务分支");
            Check(se.ToggleText == I18n.T("设为手动"), "服务开关文案改为设为手动", "ToggleText 未走服务分支");

            var map = new Dictionary<string, ServiceDetail>(StringComparer.OrdinalIgnoreCase);
            map["A"] = new ServiceDetail { Name = "A", Depends = new string[] { "RpcSs" } };
            map["B"] = new ServiceDetail { Name = "B", Depends = new string[] { "A" } };
            string[] rev = ServiceInfo.ReverseDepends("A", map);
            Check(rev.Length == 1 && rev[0] == "B", "反向依赖索引能找出依赖它的服务", "ReverseDepends 结果=" + string.Join(",", rev));
            Check(ServiceInfo.ReverseDepends("NoSuchService", map).Length == 0, "不存在的服务没有反向依赖", "凭空返回了依赖项");
            Check(ServiceInfo.InSystemDir(@"C:\Windows\System32\a.exe"), "系统目录识别", "Windows 目录被判成非系统目录");
            Check(ServiceInfo.InSystemDir(@"C:\Program Files\Foo\a.exe"), "Program Files 识别为系统目录", "Program Files 被判成可写目录");
            Check(!ServiceInfo.InSystemDir(@"C:\Users\x\AppData\Local\a.exe"), "用户目录不算系统目录", "用户目录被误判为系统目录");
            Check(ServiceInfo.InUserWritableDir(@"C:\Users\x\AppData\Local\a.exe"), "用户可写目录识别", "用户目录没被识别为可写");
            Check(!ServiceInfo.InUserWritableDir(@"C:\Windows\System32\a.exe"), "系统目录不算用户可写", "Windows 目录被误判为可写");

            // 服务体检：系统目录 + 已签名的未加引号路径不该被误报
            var health = new StartupEntry { Kind = SourceKind.Service, FileExists = true,
                FilePath = @"C:\Windows\System32\svchost.exe",
                Service = new ServiceDetail { StartType = 2, ImagePath = @"C:\Windows\System32\svchost.exe -k netsvcs",
                                              ServiceDll = @"C:\Windows\System32\netsvcs.dll" } };
            health.SignedKnown = true; health.Signed = true;
            Enricher.EvaluateRisk(health);
            Check(!health.RiskVisible, "系统目录的已签名服务不误报风险", "体检误报：" + health.RiskNote);
            var bad = new StartupEntry { Kind = SourceKind.Service, FileExists = true,
                FilePath = @"C:\Users\x\AppData\Local\bad\svc.exe",
                Service = new ServiceDetail { StartType = 2, ImagePath = @"C:\Users\x\AppData\Local\bad\svc.exe",
                                              ServiceDll = @"C:\Users\x\AppData\Local\bad\host.dll" } };
            bad.SignedKnown = true; bad.Signed = false;
            Enricher.EvaluateRisk(bad);
            Check(bad.RiskLevel == "high", "用户可写的宿主 DLL 判为高风险", "ServiceDll 可写性没被识别");

            // 服务控制动作白名单：不接收任意命令
            Check(ServiceControl.ValidAction("start") && ServiceControl.ValidAction("stop")
                  && ServiceControl.ValidAction("restart"), "三种服务控制动作通过白名单", "合法动作被拒绝");
            Check(!ServiceControl.ValidAction("delete") && !ServiceControl.ValidAction("sc config")
                  && !ServiceControl.ValidAction(""), "任意命令被动作白名单拒绝", "白名单放进了非预期动作");

            // —— v1.16.0 P1-5 重复 / 失效条目检测 ——
            Check(Enricher.NormalizeTarget("\"C:\\Program Files\\A\\B.EXE\"") == @"c:\program files\a\b.exe",
                "重复检测的目标路径规范化（引号 / 大小写 / 分隔符）", "NormalizeTarget 结果=" + Enricher.NormalizeTarget("\"C:\\Program Files\\A\\B.EXE\""));
            var ra = new StartupEntry { Name = "A", Kind = SourceKind.Registry, Scope = "用户", FilePath = @"C:\Tools\same.exe", FileExists = true };
            var rb = new StartupEntry { Name = "B", Kind = SourceKind.Registry, Scope = "用户", FilePath = @"C:\Tools\SAME.exe", FileExists = true };
            var svcDup = new StartupEntry { Name = "S", Kind = SourceKind.Service, Scope = "系统", FilePath = @"C:\Tools\same.exe" };
            Enricher.MarkDuplicates(new[] { ra, rb, svcDup });
            Check(ra.IsDuplicate && rb.IsDuplicate, "同一作用域内指向同一程序被标重复", "重复标记没打上");
            Check(!svcDup.IsDuplicate, "服务项不参与重复检测", "svchost 宿主会被大量误报");
            Check(ra.DuplicateOf == "B" && rb.DuplicateOf == "A", "重复项记住对方名称", "DuplicateOf 回填不对");

            var hkcu = new StartupEntry { Name = "HKCU", Kind = SourceKind.Registry, Scope = "用户", FilePath = @"C:\Tools\same.exe", FileExists = true };
            var hklm = new StartupEntry { Name = "HKLM", Kind = SourceKind.Registry, Scope = "系统", FilePath = @"C:\Tools\same.exe", FileExists = true };
            Enricher.MarkDuplicates(new[] { hkcu, hklm });
            Check(!hkcu.IsDuplicate && !hklm.IsDuplicate, "HKCU / HKLM 双份不算重复", "用户与系统各一份被误报为重复");

            var reg = new StartupEntry { Name = "R", Kind = SourceKind.Registry, Scope = "用户", FilePath = @"C:\Tools\same.exe", FileExists = true };
            var folder = new StartupEntry { Name = "F", Kind = SourceKind.Folder, Scope = "用户", FilePath = @"C:\Tools\same.exe", FileExists = true };
            Enricher.MarkDuplicates(new[] { reg, folder });
            Check(reg.IsDuplicate && folder.IsDuplicate, "注册表与启动文件夹指向同一程序算重复", "跨来源重复没被识别");

            // —— v1.16.0 P1-3 延迟启动阈值 ——
            Check(HostedSource.ThresholdCpu(new HostedItem { CpuBelow = 45 }) == 45, "CPU 阈值按单项取值", "ThresholdCpu 没读单项值");
            Check(HostedSource.ThresholdCpu(new HostedItem { CpuBelow = 500 }) == 99, "CPU 阈值钳到 99", "超范围阈值没被钳制");
            Check(HostedSource.ThresholdMem(new HostedItem { MemAbove = 2048 }) == 2048, "内存阈值按单项取值", "ThresholdMem 没读单项值");
            Check(HostedSource.HostedLocation(new HostedItem { DelayMode = 1, CpuBelow = 25 }).Contains("CPU<25%"),
                "托管项位置显示 CPU 阈值", "HostedLocation 没反映阈值方式");
            Check(HostedSource.WaitForThreshold(new HostedItem { DelayMode = 0 }), "固定秒数模式不做阈值等待", "固定模式被阈值逻辑拦住");
            Check(HostedSource.AvailableMemoryMB() > 0, "能读到可用物理内存", "GlobalMemoryStatusEx 读不到内存");
            Check(HostedSource.WaitForThreshold(new HostedItem { Name = "__selftest_threshold", DelayMode = 2, MemAbove = 16 }),
                "内存阈值满足时立即放行", "内存阈值路径没有放行");

            // —— v1.16.0 P1-4 全量备份 / 还原（只读断言，绝不真的还原） ——
            Check(Snapshot.ValidId("20261211_233500") && !Snapshot.ValidId("../evil")
                  && !Snapshot.ValidId("") && !Snapshot.ValidId("a/b"), "快照 id 校验拒绝路径穿越", "ValidId 放进了危险字符");
            var snapData = new SnapshotData { Id = "__selftest", Created = "2026-12-11 23:35:00", Version = "1.16.0" };
            snapData.Items.Add(new SnapshotItem { Kind = "registry", Name = "A", Command = @"C:\a.exe" });
            snapData.Items.Add(new SnapshotItem { Kind = "hosted", Name = "B", Command = @"C:\b.exe", DelayMode = 1 });
            var snapBack = Json.LoadFromString<SnapshotData>(Json.ToText(snapData));
            Check(snapBack != null && snapBack.Total == 2 && snapBack.Items[0].Command == @"C:\a.exe"
                  && snapBack.Items[1].DelayMode == 1, "快照 JSON 序列化往返（含阈值字段）", "反序列化丢了字段");
            Check(Snapshot.ExportText(snapBack).Contains("A"), "快照能导出可读清单", "清单里没有条目");
            var guard = new StartupEntry { Kind = SourceKind.Registry, Hive = "HKCU",
                RegKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RegValue = "QiDian" };
            Check(Snapshot.IsSelfGuard(guard), "还原不删除启点自身守护", "守护 Run 值会被还原流程删掉");
            Check(Snapshot.Key(new StartupEntry { Kind = SourceKind.Service }) == "", "服务项没有还原键", "服务被纳入还原范围");
            var sk1 = new StartupEntry { Kind = SourceKind.Registry, Hive = "HKCU", RegKey = "K", RegValue = "N" };
            var sk2 = new StartupEntry { Kind = SourceKind.Registry, Hive = "HKLM", RegKey = "K", RegValue = "N" };
            Check(Snapshot.Key(sk1) != Snapshot.Key(sk2), "HKCU / HKLM 同名项还原键不混淆", "两种作用域被当成同一项");

            // —— 「系统已运行」卡：时分秒 / 天数两种样式 ——
            Check(BootStats.FormatUptime(0, 0) == "00:00:00", "运行时长零值显示 00:00:00", "FormatUptime 零值=" + BootStats.FormatUptime(0, 0));
            Check(BootStats.FormatUptime(3661, 0) == "01:01:01", "运行时长精确到时分秒", "FormatUptime(3661)=" + BootStats.FormatUptime(3661, 0));
            Check(BootStats.FormatUptime(90061, 0) == "25:01:01", "超过一天小时数不回绕", "FormatUptime(90061)=" + BootStats.FormatUptime(90061, 0));
            Check(BootStats.FormatUptime(-5, 0) == "00:00:00", "负数运行时长钳到零", "FormatUptime 接受了负数");
            string dayText = BootStats.FormatUptime(172800, 1);
            Check(dayText.StartsWith("2") && dayText.EndsWith(I18n.T("天")), "天数样式带单位且按天取整", "天数样式=" + dayText);

            // v1.25.4 统一更新状态机：Derive 纯函数 8 态逐态断言（不碰 UI / Dispatcher / 网络）
            string stamp = "2026-12-14 09:30";
            UpdateChecker.Result okSame = new UpdateChecker.Result { Ok = true, Latest = "1.25.4", Newer = false };
            UpdateChecker.Result okNew = new UpdateChecker.Result { Ok = true, Latest = "1.25.5", Newer = true };
            UpdateChecker.Result badResult = new UpdateChecker.Result { Ok = false, Error = "网络超时，稍后再试" };
            var sIdle = UpdateState.Derive(false, 0, 0, "", null, stamp, true, "1.25.4");
            var sChecking = UpdateState.Derive(true, 0, 0, "", null, stamp, true, "1.25.4");
            var sUptoDate = UpdateState.Derive(false, 0, 0, "", okSame, stamp, true, "1.25.4");
            var sNewer = UpdateState.Derive(false, 0, 0, "", okNew, stamp, true, "1.25.4");
            var sDownloading = UpdateState.Derive(false, 1, 45, "", okNew, stamp, true, "1.25.4");
            var sReady = UpdateState.Derive(false, 2, 100, "", okNew, stamp, true, "1.25.4");
            var sCheckFailed = UpdateState.Derive(false, 0, 0, "", badResult, stamp, true, "1.25.4");
            var sUpdateFailed = UpdateState.Derive(false, 0, 0, "无法启动升级脚本", okNew, stamp, true, "1.25.4");
            Check(sIdle.Phase == UpdatePhase.Idle && sIdle.ShortText == "" && sIdle.Tone == UpdateTone.Muted,
                "状态机 Idle：状态列留空且为 Muted", "Idle 态=" + sIdle.Phase + "/" + sIdle.ShortText);
            Check(sChecking.Phase == UpdatePhase.Checking && sChecking.Busy && sChecking.ShortText == I18n.T("检查中…"),
                "状态机 Checking：状态列显示检查中", "Checking 态=" + sChecking.Phase);
            Check(sUptoDate.Phase == UpdatePhase.UpToDate && sUptoDate.Tone == UpdateTone.Success
                && sUptoDate.ShortText == I18n.T("已是最新") + " v1.25.4",
                "状态机 UpToDate：短文案带版本号且为 Success", "UpToDate 态=" + sUptoDate.ShortText);
            Check(sNewer.Phase == UpdatePhase.Newer && sNewer.ShortText == I18n.T("有新版") + " v1.25.5" && sNewer.CanGet,
                "状态机 Newer：短文案带服务器版本且可升级", "Newer 态=" + sNewer.ShortText);
            Check(sDownloading.Phase == UpdatePhase.Downloading && sDownloading.Pct == 45
                && sDownloading.ShortText == I18n.T("下载中") + " 45%",
                "状态机 Downloading：短文案带下载百分比", "Downloading 态=" + sDownloading.ShortText);
            Check(sReady.Phase == UpdatePhase.ReadyRestart && sReady.ShortText == I18n.T("可重启更新"),
                "状态机 ReadyRestart：短文案为可重启更新", "ReadyRestart 态=" + sReady.ShortText);
            Check(sCheckFailed.Phase == UpdatePhase.CheckFailed && sCheckFailed.Tone == UpdateTone.RiskMed
                && sCheckFailed.Title == I18n.T("检查失败") && sCheckFailed.Detail.Length > 0,
                "状态机 CheckFailed：原因只进 Detail 不进 ShortText", "CheckFailed 态=" + sCheckFailed.ShortText);
            Check(sUpdateFailed.Phase == UpdatePhase.UpdateFailed && sUpdateFailed.Tone == UpdateTone.RiskMed,
                "状态机 UpdateFailed：错误优先于检查结论", "UpdateFailed 态=" + sUpdateFailed.Phase);
            Check(sDownloading.Busy == false && sChecking.Busy == true, "Busy 只等于 Checking 态", "Busy 语义不符");
            Check(sIdle.Latest == "" && sNewer.Latest == "1.25.5" && sNewer.LastCheck == stamp,
                "快照附带 Latest 与 LastCheck 原文", "快照字段缺失");
            var sSilent = UpdateState.Derive(false, 0, 0, "", okSame, stamp, true, "1.25.4", true);
            Check(sSilent.StatusText.StartsWith(I18n.T("已自动检查更新") + " · "),
                "静默结论带轻量回执前缀", "silent StatusText=" + sSilent.StatusText);
            Check(!sUptoDate.StatusText.StartsWith(I18n.T("已自动检查更新")),
                "手动结论不带静默前缀", "manual StatusText=" + sUptoDate.StatusText);
            int rev0 = UpdateStateHub.Current.Revision;
            UpdateStateHub.Publish(sNewer);
            Check(UpdateStateHub.Current.Revision > rev0 && UpdateStateHub.Current.ShortText == sNewer.ShortText,
                "静态桥 Publish 单调递增 Revision 且只读副本正确", "Revision=" + UpdateStateHub.Current.Revision);
            int cnt = UpdateStateHub.CheckCount;
            UpdateStateHub.NoteCheck(true);
            Check(UpdateStateHub.CheckCount == cnt + 1, "NoteCheck 只计数不改变状态", "CheckCount 未递增");

            // R1：Pick 硬编码资产名与 Release 实际资产命名一致
            var assets = new List<AutoUpdater.Asset>();
            assets.Add(new AutoUpdater.Asset { Name = "QiDian-1.25.5-portable.zip", Url = "https://example.invalid/p.zip", Size = 700000 });
            assets.Add(new AutoUpdater.Asset { Name = "QiDian-1.25.5-setup.exe", Url = "https://example.invalid/s.exe", Size = 1600000 });
            var picked = AutoUpdater.Pick(assets, "1.25.5");
            Check(picked != null && picked.Name == "QiDian-1.25.5-portable.zip",
                "R1 资产名 QiDian-<ver>-portable.zip 可命中", "Pick 未找到便携版资产");
            Check(AutoUpdater.Pick(assets, "1.25.6") == null, "R1 版本不匹配时 Pick 返回 null", "Pick 误命中别的版本");
            Check(AutoUpdater.Pick(null, "1.25.5") == null, "R1 空资产清单安全返回 null", "Pick 对 null 抛错");

            // v1.25.9：恢复态资产清单白名单（settings.json 是外部可控输入，只认本仓库 Release 与回环探针口）
            Check(UpdateChecker.SanitizeAssets(null).Count == 0,
                "SanitizeAssets(null) 返回空清单不抛异常", "null 输入未安全处理");
            var mixed = new List<AutoUpdater.Asset>();
            mixed.Add(new AutoUpdater.Asset { Name = "QiDian-1.25.9-portable.zip",
                Url = UpdateChecker.AssetUrlPrefix + "v1.25.9/QiDian-1.25.9-portable.zip", Size = 727180 });
            mixed.Add(new AutoUpdater.Asset { Name = "evil.zip", Url = "http://evil.example/x.zip", Size = 1 });
            mixed.Add(new AutoUpdater.Asset { Name = "sub/dir.zip", Url = UpdateChecker.AssetUrlPrefix + "v1.25.9/dir.zip", Size = 1 });
            mixed.Add(new AutoUpdater.Asset { Name = "", Url = UpdateChecker.AssetUrlPrefix + "v1.25.9/e.zip", Size = 1 });
            mixed.Add(null);
            mixed.Add(new AutoUpdater.Asset { Name = "QiDian-1.25.9-probe.zip",
                Url = "http://127.0.0.1:8765/QiDian-1.25.9-probe.zip", Size = 1 });
            var safe = UpdateChecker.SanitizeAssets(mixed);
            Check(safe.Count == 2, "SanitizeAssets 只保留 Release 与回环探针两类", "保留数=" + safe.Count);
            Check(safe.Count > 0 && safe[0].Url.StartsWith(UpdateChecker.AssetUrlPrefix, StringComparison.OrdinalIgnoreCase),
                "SanitizeAssets 保留本仓库 Release 资产", "首项 URL 不符");
            Check(safe.Count > 1 && safe[1].Url.StartsWith("http://127.0.0.1:", StringComparison.OrdinalIgnoreCase),
                "SanitizeAssets 保留回环探针注入口", "回环项丢失");
            bool noBad = true;
            foreach (var a in safe)
                if (a.Name.IndexOfAny(new[] { '/', '\\' }) >= 0 || a.Name.Length == 0) noBad = false;
            Check(noBad, "SanitizeAssets 剔除路径分隔符与空名", "坏项残留");
            Check(AutoUpdater.Pick(safe, "1.25.9") != null,
                "SanitizeAssets 输出可直接被 Pick 命中（恢复态等价）", "恢复态清单不可用");
        }

        // ---------- 0.7 启动项快照（只读闭环，绝不真的还原） ----------
        static void SnapshotCase()
        {
            Line("[0.7] 启动项快照（创建 / 列举 / 还原计划 / 删除）");
            var d = Snapshot.Capture("自检只读闭环");
            Check(!string.IsNullOrEmpty(d.Id), "能创建快照", "Capture 没返回快照 id");
            bool found = false;
            foreach (var x in Snapshot.List()) if (x.Id == d.Id) found = true;
            Check(found, "快照能被列举出来", "List 里找不到刚创建的快照");
            var p = Snapshot.Plan(d.Id);
            Check(p.Snapshot != null && p.ToRestore.Count == d.Total, "还原计划列出全部待恢复项", "计划项数对不上");
            bool hasService = false;
            foreach (var it in p.ToRestore) if (it.Kind != "registry" && it.Kind != "folder" && it.Kind != "task" && it.Kind != "hosted") hasService = true;
            Check(!hasService, "还原计划里只有四类来源、没有系统服务", "服务或其它来源混进了快照");
            // 只检查计划，绝不调用 Restore：真机上的还原由用户在设置页二次确认后触发
            Check(Snapshot.Delete(d.Id), "能删除测试快照", "Delete 返回 false");
            Check(Snapshot.Load(d.Id) == null, "删除后快照不再可读", "快照文件还在");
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

        // ---------- 0.6 服务只读快照 ----------
        static void ServiceCase()
        {
            Line("[0.6] 服务只读快照（SCM 状态 / 宿主 / 依赖）");
            var map = ServiceInfo.Snapshot();
            Check(map.Count > 0, "能枚举到 Win32 服务", "Snapshot 返回空");
            int running = 0, dll = 0, depends = 0, descriptions = 0, triggers = 0;
            foreach (var kv in map)
            {
                var d = kv.Value;
                if (d.StateKnown && d.State == 4) running++;
                if (!string.IsNullOrEmpty(d.ServiceDll)) dll++;
                if (d.Depends != null && d.Depends.Length > 0) depends++;
                if (!string.IsNullOrEmpty(d.Description)) descriptions++;
                if (d.TriggerStart) triggers++;
            }
            Line("       服务 " + map.Count + " · 运行中 " + running + " · 宿主 DLL " + dll
                 + " · 有依赖 " + depends + " · 有描述 " + descriptions + " · 触发启动 " + triggers);
            Check(running > 0, "SCM 返回至少一项运行状态", "EnumServicesStatusEx 没拿到状态（权限或结构体布局有误）");
            Check(dll > 0, "至少解析到一个 svchost 宿主 DLL", "ServiceDll 一个都没读到");
            Check(depends > 0, "至少读到一组服务依赖", "DependOnService 一个都没读到");
            string[] rev = ServiceInfo.ReverseDepends("RpcSs", map);
            Check(rev != null, "反向依赖索引可用", "ReverseDepends 抛异常");

            // 可选钩子：显式设置 QIDIAN_SVC_PROBE 时验证 SCM 控制链路。
            // 只做「停止一个本就停止的服务」这类幂等动作，绝不改变任何服务状态。
            string probe = Environment.GetEnvironmentVariable("QIDIAN_SVC_PROBE");
            if (!string.IsNullOrEmpty(probe))
            {
                var before = ServiceInfo.Snapshot();
                string why;
                var bad1 = new Dictionary<string, object>(); bad1["name"] = "RpcSs"; bad1["action"] = "stop";
                Check(!ServiceControl.Apply(bad1, out why) && why.IndexOf("关键") >= 0,
                    "关键服务被 svc.control 白名单拒绝", "RpcSs 竟通过校验，why=" + why);
                var bad2 = new Dictionary<string, object>(); bad2["name"] = probe; bad2["action"] = "delete";
                Check(!ServiceControl.Apply(bad2, out why), "任意动作被 svc.control 拒绝", "delete 竟通过校验");
                var idem = new Dictionary<string, object>(); idem["name"] = probe; idem["action"] = "stop";
                bool ok = ServiceControl.Apply(idem, out why);
                if (ok) Ok("SCM 控制链路可打开服务并幂等处理已停止状态：" + probe);
                else Skip("SCM 控制链路", "当前权限不足或该服务不存在：" + why);
                var after = ServiceInfo.Snapshot();
                bool unchanged = true;
                foreach (var kv in before)
                {
                    ServiceDetail b;
                    if (!after.TryGetValue(kv.Key, out b) || b.State != kv.Value.State) { unchanged = false; break; }
                }
                Check(unchanged, "控制验证前后所有服务运行状态不变", "有服务状态被改变");
            }
            Line("");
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

        // ---------- 3. 起点托管 ----------
        static void HostedCase()
        {
            Line("[3] 起点托管");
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
                    // 这条断言是环境探针：安全软件或运行沙箱禁止程序直接启动 schtasks.exe 时，
                    // /query 会返回空，日志里要写清原因，别让人误以为是任务计划代码坏了。
                    Check(names.Count > 0, "枚举系统计划任务（只读校验）",
                        "任务列表为空（" + why + "；若安全软件 / 运行沙箱禁止 schtasks.exe，属环境限制，非程序缺陷）");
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
            Check(e != null, "扫描能读到计划任务",
                "扫描结果里找不到 " + Tag + "（若 schtasks /query 被安全软件 / 运行沙箱拦截，属环境限制）");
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

        /// <summary>系统语言 / 主题自动识别：把线程 UI 文化临时切到各地区，验证映射结果。</summary>
        static void AutoDetectCase()
        {
            Line("[0.8] 系统语言与主题自动识别");
            var ui0 = System.Threading.Thread.CurrentThread.CurrentUICulture;
            try
            {
                string[,] cases = {
                    { "zh-CN", "zh-CN" }, { "zh-TW", "zh-TW" }, { "zh-HK", "zh-TW" },
                    { "en-US", "en-US" }, { "en-GB", "en-US" }, { "ja-JP", "ja-JP" },
                    { "ko-KR", "ko-KR" }, { "ru-RU", "ru-RU" }, { "de-DE", "de-DE" },
                    { "de-AT", "de-DE" }, { "fr-FR", "en-US" } };
                for (int i = 0; i < cases.GetLength(0); i++)
                {
                    string c = cases[i, 0], want = cases[i, 1];
                    System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo(c);
                    string got = I18n.DetectSystemLanguage();
                    Check(got == want, "识别 " + c + " -> " + want, "得到 " + got);
                }
            }
            finally { System.Threading.Thread.CurrentThread.CurrentUICulture = ui0; }
            bool sysDark = Theme.SystemDark();
            Check(sysDark || !sysDark, "读取系统应用主题不抛异常", sysDark.ToString());
        }

        /// <summary>维护开关：拿真实便携版压缩包验证自更新的解压与校验链路，不联网、不替换自身。</summary>
        public static int UpdateCase(string zip)
        {
            try
            {
                if (string.IsNullOrEmpty(zip) || !File.Exists(zip))
                {
                    AppPaths.Log("--selftest-update 找不到文件：" + zip);
                    return 2;
                }
                Directory.CreateDirectory(AutoUpdater.WorkDir);
                File.Copy(zip, AutoUpdater.ZipPath, true);
                string err = AutoUpdater.Extract();
                if (err != null) { AppPaths.Log("更新包解压失败：" + err); return 1; }
                if (!AutoUpdater.LooksValid()) { AppPaths.Log("新主程序校验失败"); return 1; }
                long size = new FileInfo(AutoUpdater.NewExe).Length;
                AppPaths.Log("更新包解压自检通过：取出主程序 " + size + " B，PE 头与体积校验正常");
                return 0;
            }
            catch (Exception ex) { AppPaths.Log(ex, "更新包解压自检"); return 2; }
        }
    }
}
