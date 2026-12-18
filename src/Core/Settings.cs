using System;
using System.Collections.Generic;
using System.IO;

namespace QiDian
{
    /// <summary>用户偏好，存软件目录 QiDianData\settings.json（安装版与便携版一致）。</summary>
    public class Settings
    {
        public bool Dark = true;
        public bool AutoScanOnStart = true;
        public bool ConfirmDelete = true;
        public bool MinimizeToTray;          // 默认关：最小化走系统标准行为（任务栏图标保留），只有点关闭才隐藏到托盘
        public bool CloseToTray = true;
        // v1.26.1：关闭主窗口的三态决策。0=每次询问（默认，老配置升级后也弹窗）/ 1=彻底退出 / 2=保留托盘。
        // 与 CloseToTray 互为镜像：任何写 CloseAction 的地方都同步 CloseToTray = (act == 2)。
        public int CloseAction = 0;
        public bool Animate = true;
        public bool Notify = true;           // 托盘气泡通知总开关（后台驻留、最小化到托盘等）
        public bool AutoBroker = true;          // 启动时自己把提权代理拉起来（登录任务优先，不行才 UAC）
        public bool AdminAutostart;          // 以管理员身份常驻（登录计划任务）
        public bool AutoStartHidden = true;  // 开机自启时不弹窗口，直接驻留托盘
        public bool AdvancedMenu = true;     // 右键菜单里的高级功能
        public bool FollowSystemTheme;       // 深浅色跟随系统
        public int LogKeepCount = 5;      // 保留的历史日志份数（当前会话 + N 份归档），可设为 1/3/5/10/20
        public bool AnimateMigrated;      // 一次性矫正：旧配置里 Animate 被自检模式写成了 false
        public bool LogAutoScroll = true;   // 日志页自动滚到最新
        public bool ShowAllServices;         // 服务来源显示全量（含手动 / 触发启动 / 已禁用），默认只看开机自启
        public bool ServiceProtection = true; // 服务保护总开关：默认开启；关闭需过警告与七语文字验证
        public int UptimeMode;               // 「系统已运行」卡的样式：0 精确时分秒 HH:MM:SS，1 天数；点卡片切换
        // P1-3 托管项阈值触发的默认值：单项没填时用它，等不到就放行，绝不无限期阻塞开机
        public int ThresholdCpuBelow = 30;   // CPU 低于该百分比
        public int ThresholdMemAbove = 500;  // 可用物理内存大于该 MB 数
        public int ThresholdTimeout = 60;    // 最长等待秒数
        public bool CheckUpdate = true;      // 启动时静默检查一次新版本
        public bool AutoUpdate = true;       // 发现新版后自行下载并升级（关掉则只检查、点按钮打开发布页）
        public string LastUpdated = "";      // 上次成功交付升级的版本号，避免同一版本反复升级
        public int UpdateHours = 6;          // 自动检查间隔（小时）：6 / 12 / 24 / 168 / 720 / 4320（每周 / 每月 / 每半年）
        public string LastUpdateCheck = "";  // 上次检查的时刻 yyyy-MM-dd HH:mm
        // 上一次检查的结论也存下来：标题栏那枚胶囊在没有联网检查的启动里也能显示「已是最新」
        public string UpdLatest = "";        // 服务器返回的最新版本号
        public bool UpdOk;                   // 上次检查是否成功
        public bool UpdNewer;                // 上次结论是不是「有新版本」
        public string UpdError = "";         // 失败原因（中文词条键）
        // v1.26.0：Release 的 name / body 与结论同源落盘，恢复态不联网也能显示更新说明。
        // 两者都是 GitHub 第三方内容，进出 settings.json 一律过 UpdateChecker.SanitizeRelease。
        public string UpdTitle = "";
        public string UpdNotes = "";
        // v1.26.0 I-6：只记住最后一次「交付结论」是否已播报过，避免 FAILED 回执每次启动重现提示。
        // 不删 update-result.txt、不重试升级，只在结论与上次记录不同时写状态栏并落盘。
        public string LastApplyResult = "";
        // v1.25.9：上次检查的 Release 资产清单也一并持久化，否则「未联网检查、只恢复结论」的
        // 启动里 _upd.Assets 为空，点「立即更新」必然误报「新版本还没有可用的便携版资产」。
        // 旧配置缺此字段时为 null；恢复前一律过 UpdateChecker.SanitizeAssets 白名单。
        public List<AutoUpdater.Asset> UpdAssets = new List<AutoUpdater.Asset>();
        public int SortMode;                 // 0 来源+名称（默认）1 名称 2 启动影响 3 状态
        public string GroupFilter = "";      // "" 全部；"\u0001" 未分组；其他为组名
        public string Language = "zh-CN";
        public bool LanguageAuto = true;      // 跟随系统界面语言（首次启动自动识别；手动选语言后自动关掉）
        public bool LanguageAutoMigrated;    // 一次性迁移：老配置尊重既有语言选择，不自动改
        public double WindowW = 1360;
        public double WindowH = 860;
        public bool Maximized;
        // 一次性迁移标记：旧配置里 MinimizeToTray 默认 true，会把最小化的窗口直接 Hide，
        // 任务栏与托盘同时看不见。升级到 1.16.3 时纠正一次，之后用户自己怎么设都保留。
        public bool TrayBehaviorMigrated;

        private static Settings _cur;

        public static Settings Current
        {
            get { if (_cur == null) _cur = Load(); return _cur; }
        }

        public static Settings Load()
        {
            Settings s = null;
            try { s = Json.Load<Settings>(AppPaths.SettingsFile); }
            catch { }
            if (s == null)
            {
                // 全新安装 / 首次启动：按系统显示语言与系统主题自动初始化，不写死中文 + 深色。
                var n = new Settings { TrayBehaviorMigrated = true, AnimateMigrated = true,
                    LanguageAutoMigrated = true, LanguageAuto = true, FollowSystemTheme = true };
                try { n.Language = I18n.DetectSystemLanguage(); } catch { }
                try { n.Dark = Theme.SystemDark(); } catch { }
                ApplyInstallPrefs(n);
                return n;
            }
            bool dirty = false;
            if (!s.TrayBehaviorMigrated)
            {
                s.TrayBehaviorMigrated = true;
                s.MinimizeToTray = false;
                dirty = true;
            }
            if (!s.LanguageAutoMigrated)
            {
                s.LanguageAutoMigrated = true;
                s.LanguageAuto = false;   // 老配置里用户已经手选过语言，别擅自改
                dirty = true;
            }
            if (!s.AnimateMigrated)
            {
                // 自检截图模式曾把 Animate=false 落盘，真机上过渡动画就整片消失。
                // 只矫正一次并留标记，之后用户自己在设置页怎么关都尊重。
                s.AnimateMigrated = true;
                if (!s.Animate) s.Animate = true;
                dirty = true;
            }
            if (dirty) { try { s.Save(); } catch { } }
            ApplyInstallPrefs(s);
            return s;
        }

        /// <summary>
        /// 安装器在全新安装时留下的首次启动偏好：只应用一次，之后删除标记。
        /// 放在 Load 末尾而不是安装器里直接写 settings.json，是为了避开旧数据迁移的覆盖。
        /// </summary>
        static void ApplyInstallPrefs(Settings s)
        {
            try
            {
                string f = Path.Combine(AppPaths.DataDir, "install-prefs.txt");
                if (!File.Exists(f)) return;
                string lang = "", theme = "";
                foreach (string l in File.ReadAllLines(f, System.Text.Encoding.UTF8))
                {
                    if (l.StartsWith("lang=", StringComparison.OrdinalIgnoreCase)) lang = l.Substring(5).Trim();
                    else if (l.StartsWith("theme=", StringComparison.OrdinalIgnoreCase)) theme = l.Substring(6).Trim();
                }
                bool auto = string.IsNullOrEmpty(lang) || lang == "auto";
                if (auto) s.LanguageAuto = true;
                else { s.Language = lang; s.LanguageAuto = false; }
                s.LanguageAutoMigrated = true;
                bool follow = string.IsNullOrEmpty(theme) || theme == "system";
                s.FollowSystemTheme = follow;
                s.Dark = follow ? Theme.SystemDark() : (theme == "dark");
                s.Save();
                // 确认落盘成功再删标记，避免 Save 内部吞了异常导致偏好永久丢失
                if (!string.IsNullOrEmpty(AppPaths.SettingsFile) && File.Exists(AppPaths.SettingsFile))
                    try { File.Delete(f); } catch { }
            }
            catch { }
        }

        /// <summary>恢复出厂偏好并落盘。</summary>
        public static void Reset()
        {
            _cur = new Settings { TrayBehaviorMigrated = true, AnimateMigrated = true, LanguageAutoMigrated = true, LanguageAuto = true, FollowSystemTheme = true };
            try { _cur.Language = I18n.DetectSystemLanguage(); } catch { }
            try { _cur.Dark = Theme.SystemDark(); } catch { }
            _cur.Save();
        }

        /// <summary>
        /// v1.26.0 P0：启动时用「自身真实版本」对账磁盘上的更新结论（纯本地、幂等）。
        /// 只归一代结论相关字段，用户偏好逐项不动；不触网、不碰 UI、不碰注册表。
        /// 返回是否需要 Save()。
        /// </summary>
        public bool ReconcileUpdateConclusion(string appVersion)
        {
            // 探针隔离专项注入口：与 QIDIAN_EXE_OVERRIDE / QIDIAN_UNINSTALL_KEY 同性质，
            // 正式运行默认关闭（恒走对账）。
            try
            {
                string skip = Environment.GetEnvironmentVariable("QIDIAN_SKIP_RECONCILE");
                if (!string.IsNullOrEmpty(skip) && skip != "0") return false;
            }
            catch { }
            if (string.IsNullOrEmpty(appVersion)) return false;
            bool dirty = false;
            // ① 结论已被自身版本追平/反超（真机就是这一条：1.25.8 <= 1.26.0）
            if (UpdOk && !string.IsNullOrEmpty(UpdLatest)
                && UpdateChecker.Compare(UpdLatest, appVersion) <= 0)
            {
                // 已经归一的结论不要每启动都写一次盘（§1.6 幂等要求）
                bool normalized = UpdLatest == appVersion && !UpdNewer && UpdError == ""
                    && UpdTitle == "" && UpdNotes == ""
                    && UpdAssets != null && UpdAssets.Count == 0;
                if (!normalized)
                {
                    UpdOk = true;                 // 保留「检查成功过」→ 显示「已是最新 vApp.Version」
                    UpdLatest = appVersion;       // 归一，不删字段（零删除红线）
                    UpdNewer = false;
                    UpdError = "";
                    UpdTitle = ""; UpdNotes = "";
                    UpdAssets = new List<AutoUpdater.Asset>();
                    dirty = true;
                }
            }
            // ② 防御：即使 UpdOk=false 也不允许残留 Newer=true
            if (UpdNewer && (string.IsNullOrEmpty(UpdLatest)
                || UpdateChecker.Compare(UpdLatest, appVersion) <= 0))
            { UpdNewer = false; dirty = true; }
            // ③ 交付假阳性只向前对齐，绝不把更高版本写低（不动 LastUpdateCheck，不改变 6h 节流）
            if (!string.IsNullOrEmpty(LastUpdated)
                && UpdateChecker.Compare(LastUpdated, appVersion) < 0)
            { LastUpdated = appVersion; dirty = true; }
            return dirty;
        }

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(AppPaths.SettingsFile);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Json.Save(AppPaths.SettingsFile, this);
            }
            catch (Exception ex) { AppPaths.Log(ex, "保存设置"); }
        }
    }
}
