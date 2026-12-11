using System;
using System.Collections.Generic;
using System.IO;

namespace QiDian
{
    /// <summary>用户偏好，存 %AppData%\QiDian\settings.json。</summary>
    public class Settings
    {
        public bool Dark = true;
        public bool AutoScanOnStart = true;
        public bool ConfirmDelete = true;
        public bool MinimizeToTray = true;
        public bool CloseToTray = true;
        public bool Animate = true;
        public bool Notify = true;           // 托盘气泡通知总开关（后台驻留、最小化到托盘等）
        public bool AutoBroker = true;          // 启动时自己把提权代理拉起来（登录任务优先，不行才 UAC）
        public bool AdminAutostart;          // 以管理员身份常驻（登录计划任务）
        public bool AutoStartHidden = true;  // 开机自启时不弹窗口，直接驻留托盘
        public bool AdvancedMenu = true;     // 右键菜单里的高级功能
        public bool FollowSystemTheme;       // 深浅色跟随系统
        public bool LogAutoScroll = true;    // 日志页自动滚到最新
        public bool ShowAllServices;         // 服务来源显示全量（含手动 / 触发启动 / 已禁用），默认只看开机自启
        public int UptimeMode;               // 「系统已运行」卡的样式：0 精确时分秒 HH:MM:SS，1 天数；点卡片切换
        // P1-3 托管项阈值触发的默认值：单项没填时用它，等不到就放行，绝不无限期阻塞开机
        public int ThresholdCpuBelow = 30;   // CPU 低于该百分比
        public int ThresholdMemAbove = 500;  // 可用物理内存大于该 MB 数
        public int ThresholdTimeout = 60;    // 最长等待秒数
        public bool CheckUpdate = true;      // 启动时静默检查一次新版本
        public int UpdateHours = 6;          // 自动检查间隔（小时）：6 / 12 / 24
        public string LastUpdateCheck = "";  // 上次检查的时刻 yyyy-MM-dd HH:mm
        // 上一次检查的结论也存下来：标题栏那枚胶囊在没有联网检查的启动里也能显示「已是最新」
        public string UpdLatest = "";        // 服务器返回的最新版本号
        public bool UpdOk;                   // 上次检查是否成功
        public bool UpdNewer;                // 上次结论是不是「有新版本」
        public string UpdError = "";         // 失败原因（中文词条键）
        public int SortMode;                 // 0 来源+名称（默认）1 名称 2 启动影响 3 状态
        public string GroupFilter = "";      // "" 全部；"\u0001" 未分组；其他为组名
        public string Language = "zh-CN";
        public double WindowW = 1300;
        public double WindowH = 860;
        public bool Maximized;

        private static Settings _cur;

        public static Settings Current
        {
            get { if (_cur == null) _cur = Load(); return _cur; }
        }

        public static Settings Load()
        {
            try
            {
                var s = Json.Load<Settings>(AppPaths.SettingsFile);
                if (s != null) return s;
            }
            catch { }
            return new Settings();
        }

        /// <summary>恢复出厂偏好并落盘。</summary>
        public static void Reset()
        {
            _cur = new Settings();
            _cur.Save();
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
