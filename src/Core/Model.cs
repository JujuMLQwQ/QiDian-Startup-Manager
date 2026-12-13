using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;
using System.Windows.Media;

namespace QiDian
{
    public enum SourceKind { Registry = 0, Folder = 1, Task = 2, Hosted = 3, Service = 4 }

    public class RelayCommand : ICommand
    {
        private readonly Action<object> _exec;
        private readonly Func<object, bool> _can;
        public RelayCommand(Action<object> exec, Func<object, bool> can) { _exec = exec; _can = can; }
        public bool CanExecute(object parameter) { return _can == null || _can(parameter); }
        public void Execute(object parameter) { _exec(parameter); }
        public event EventHandler CanExecuteChanged { add { } remove { } }
    }

    /// <summary>一条启动项。四类来源共用同一模型，UI 只认这个。</summary>
    public class StartupEntry : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(string n)
        {
            var h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(n));
        }

        // ---- 身份 ----
        public string Id { get; set; }

        // ---- 自定义属性：存在 entries.json，扫描后由 Shell 回填 ----
        string _note, _tag;
        bool _locked;
        public string Note
        {
            get { return _note; }
            set { if (_note == value) return; _note = value; Notify("Note"); }
        }
        public string Tag
        {
            get { return _tag; }
            set { if (_tag == value) return; _tag = value; Notify("Tag"); Notify("TagText"); Notify("TagVisibility"); Notify("DetailLine"); }
        }
        public bool Locked
        {
            get { return _locked; }
            set { if (_locked == value) return; _locked = value; Notify("Locked"); Notify("LockText"); Notify("DetailLine"); }
        }
        string _group;
        public string Group
        {
            get { return _group; }
            set { if (_group == value) return; _group = value; Notify("Group"); Notify("GroupText"); Notify("GroupVisibility"); }
        }
        public string GroupText { get { return string.IsNullOrEmpty(_group) ? "" : _group; } }
        public System.Windows.Visibility GroupVisibility { get { return string.IsNullOrEmpty(_group) ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible; } }
        /// <summary>托管项的实测启动耗时（毫秒）；其他来源没有实测，靠文件体积估一个影响分。</summary>
        public int ImpactMs { get; set; }
        public string ImpactText
        {
            get
            {
                if (ImpactMs > 0) return ImpactMs + " ms";
                if (!FileExists || FileSize <= 0) return "";
                double mb = FileSize / 1024.0 / 1024.0;
                if (mb < 1) return I18n.T("轻");
                if (mb < 20) return I18n.T("中");
                return I18n.T("重");
            }
        }
        public int ImpactScore
        {
            get
            {
                if (ImpactMs > 0) return ImpactMs;
                double mb = FileSize <= 0 ? 0 : FileSize / 1024.0 / 1024.0;
                double score;
                if (mb < 1) score = 150;
                else if (mb < 5) score = 400;
                else if (mb < 20) score = 900;
                else if (mb < 80) score = 1600;
                else score = 2600;
                // 估算增强：体积之外，再看签名与所在目录。签名是后台补的，
                // 没校验出来时不加权，免得首屏把一堆「未知」算成慢启动。
                if (SignedKnown) score *= Signed ? 0.9 : 1.15;
                if (IsSlowStartPath(FilePath)) score *= 1.2;
                return (int)Math.Round(score);
            }
        }

        /// <summary>临时目录 / 下载目录里的程序，冷启动通常更慢（也更容易是释放后残留的副本）。</summary>
        static bool IsSlowStartPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string s = path.ToLowerInvariant();
            return s.Contains(@"\temp\") || s.Contains(@"\tmp\") || s.Contains(@"\downloads\");
        }
        public string TagText { get { return string.IsNullOrEmpty(_tag) ? "" : "#" + _tag; } }
        public System.Windows.Visibility TagVisibility { get { return string.IsNullOrEmpty(_tag) ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible; } }
        public string LockText { get { return I18n.T("已保护"); } }
        public string Name { get; set; }
        public string Command { get; set; }
        public string Location { get; set; }
        public SourceKind Kind { get; set; }
        public string Scope { get; set; }          // 用户 / 系统
        public bool NeedsAdmin { get; set; }

        // ---- 来源句柄（用于回写） ----
        public string Hive { get; set; }           // HKCU / HKLM / HKLM32
        public string RegKey { get; set; }
        public string RegValue { get; set; }
        public string ItemPath { get; set; }       // 启动文件夹文件路径 / 任务名 / 托管 id
        public string WorkDir { get; set; }
        public int Delay { get; set; }
        public bool RunAsAdmin { get; set; }
        public string Args { get; set; }
        public string TaskTrigger { get; set; }
        public string TaskXml { get; set; }       // 任务计划原始 XML，编辑任务时用来回填
        public TaskSource.TaskOptions TaskOpt { get; set; }   // 任务计划的触发与条件，编辑上述任务时回填
        public string IconPath { get; set; }       // 快捷方式图标位置（启动文件夹项）
        public int WindowStyle { get; set; }      // 快捷方式窗口样式：1 正常 / 3 最大化 / 7 最小化

        // ---- 状态 ----
        private bool _disabled;
        public bool Disabled
        {
            get { return _disabled; }
            set { if (_disabled == value) return; _disabled = value; Notify("Disabled"); Notify("Enabled"); Notify("StateText"); Notify("StateBrush"); Notify("RowOpacity"); Notify("ToggleText"); Notify("DetailLine"); }
        }
        public bool Enabled { get { return !_disabled; } }

        private bool _missing;
        public bool Missing
        {
            get { return _missing; }
            set { if (_missing == value) return; _missing = value; Notify("Missing"); Notify("StateText"); Notify("StateBrush"); Notify("MissingText"); Notify("MissingVisibility"); }
        }

        private bool _busy;
        public bool Busy { get { return _busy; } set { if (_busy == value) return; _busy = value; Notify("Busy"); } }

        // ---- P1-5 重复检测（纯展示标记，不改任何启动项） ----
        private bool _isDuplicate;
        public bool IsDuplicate
        {
            get { return _isDuplicate; }
            set
            {
                if (_isDuplicate == value) return;
                _isDuplicate = value;
                Notify("IsDuplicate"); Notify("DuplicateVisibility"); Notify("DuplicateText"); Notify("DuplicateTip");
            }
        }
        string _duplicateOf;
        /// <summary>与之指向同一程序的另一条启动项名称，用于行内徽章的 ToolTip。</summary>
        public string DuplicateOf
        {
            get { return _duplicateOf; }
            set { if (_duplicateOf == value) return; _duplicateOf = value; Notify("DuplicateTip"); }
        }
        public System.Windows.Visibility DuplicateVisibility
        {
            get { return _isDuplicate ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed; }
        }
        public string DuplicateText { get { return _isDuplicate ? I18n.T("重复") : ""; } }
        public string DuplicateTip
        {
            get
            {
                if (!_isDuplicate) return "";
                if (string.IsNullOrEmpty(_duplicateOf)) return I18n.T("重复");
                try { return string.Format(I18n.T("与 {0} 指向同一程序"), _duplicateOf); }
                catch { return I18n.T("重复"); }
            }
        }

        // ---- 文件元信息 ----
        private string _publisher;
        public string Publisher
        {
            get { return _publisher; }
            set { if (_publisher == value) return; _publisher = value; Notify("Publisher"); Notify("PublisherText"); Notify("MetaLine"); }
        }

        private bool _signed;
        public bool Signed
        {
            get { return _signed; }
            set { if (_signed == value) return; _signed = value; Notify("Signed"); Notify("PublisherText"); }
        }

        /// <summary>签名是否已校验。首屏先不算签名，第二阶段补上后再显示「未签名」判断，避免启动时被 26 个文件的 WinVerifyTrust 拖住。</summary>
        private bool _signedKnown;
        public bool SignedKnown
        {
            get { return _signedKnown; }
            set { if (_signedKnown == value) return; _signedKnown = value; Notify("PublisherText"); Notify("RiskNote"); }
        }
        public bool FileExists { get; set; }
        public string FilePath { get; set; }
        public long FileSize { get; set; }
        public DateTime FileTime { get; set; }
        private string _riskLevel;
        public string RiskLevel
        {
            get { return _riskLevel; }
            set { if (_riskLevel == value) return; _riskLevel = value; Notify("RiskLevel"); Notify("RiskVisible"); Notify("RiskVisibility"); Notify("RiskBrush"); }
        }

        private string _riskNote;
        public string RiskNote
        {
            get { return _riskNote; }
            set { if (_riskNote == value) return; _riskNote = value; Notify("RiskNote"); }
        }
        public ImageSource Icon { get; set; }

        private bool _iconFlat;
        /// <summary>图标自带整块不透明底图（不是透明底的小图标），此时行里不该再垫灰底板，图片也可以放宽一点。</summary>
        public bool IconFlat
        {
            get { return _iconFlat; }
            set { if (_iconFlat == value) return; _iconFlat = value; Notify("IconFlat"); }
        }

        public string IconKey { get; set; }

        /// <summary>服务项的只读全貌（启动配置 + SCM 运行状态 + 依赖与宿主）；其它来源为 null。</summary>
        public ServiceDetail Service { get; set; }

        private string _scriptKind;
        /// <summary>脚本类型（批处理 / PowerShell / VBScript …），不是脚本时为 null。</summary>
        public string ScriptKind
        {
            get { return _scriptKind; }
            set { if (_scriptKind == value) return; _scriptKind = value; Notify("ScriptKind"); Notify("LaunchLine"); }
        }

        /// <summary>「脚本 · PowerShell」这一行，详情页用它说明这条启动项其实靠解释器启动。</summary>
        public string LaunchLine
        {
            get
            {
                if (string.IsNullOrEmpty(_scriptKind)) return null;
                return I18n.T("脚本") + " · " + I18n.T(_scriptKind);
            }
        }

        // ---- UI 派生 ----
        public string KindText
        {
            get
            {
                switch (Kind)
                {
                    case SourceKind.Registry: return I18n.T("注册表");
                    case SourceKind.Folder: return I18n.T("启动文件夹");
                    case SourceKind.Task: return I18n.T("任务计划");
                    case SourceKind.Service: return I18n.T("服务");
                    case SourceKind.Hosted: return I18n.T("起点托管");
                    default: return I18n.T("起点托管");
                }
            }
        }

        public string StateText
        {
            get
            {
                if (_missing) return I18n.T("文件缺失");
                // 服务的状态胶囊直接显示启动类型（自动 / 自动延迟 / 手动 / 触发启动 / 已禁用），
                // 比「已启用 / 已禁用」更贴近专业服务工具；当前运行态放在副标题与详情页。
                if (Kind == SourceKind.Service && Service != null) return Service.StartupTypeText;
                return _disabled ? I18n.T("已禁用") : I18n.T("已启用");
            }
        }

        public System.Windows.Media.Brush StateBrush
        {
            get
            {
                if (_missing) return Theme.RiskHigh;
                if (Kind == SourceKind.Service && Service != null)
                {
                    if (Service.StartType == 2) return Theme.Success;
                    if (Service.StartType == 4) return Theme.RiskMed;
                    return Theme.TextMuted;
                }
                return _disabled ? Theme.TextMuted : Theme.Success;
            }
        }

        public void RefreshBrushes() { Notify("StateBrush"); Notify("RiskBrush"); Notify("RowOpacity"); Notify("MetaLine"); }
        public string ToggleText
        {
            get
            {
                if (Kind == SourceKind.Service && Service != null)
                    return I18n.T(Service.AutoStart ? "设为手动" : "设为自动");
                return I18n.T(_disabled ? "启用此项" : "禁用此项");
            }
        }
        public string DetailLine
        {
            get
            {
                string s = KindText + " · " + I18n.T(Scope);
                if (!string.IsNullOrEmpty(TaskTrigger)) s += " · " + I18n.T(TaskTrigger);
                else if (Delay > 0) s += " · " + I18n.T("延迟") + " " + Delay + " " + I18n.T("秒");
                // 服务在这里补一句简短的运行态；PID、依赖、宿主、描述放详情页，避免行内副标题被裁切
                if (Kind == SourceKind.Service && Service != null && Service.StateKnown)
                    s += " · " + Service.StateText;
                if (!string.IsNullOrEmpty(_tag)) s += " · #" + _tag;
                if (_locked) s += " · " + I18n.T("已保护");
                return s;
            }
        }
        public string MetaLine
        {
            get
            {
                string s = PublisherText;
                if (FileSize > 0) s += " · " + SizeText;
                string impact = ImpactText;
                if (impact.Length > 0) s += " · " + I18n.T("启动影响") + " " + impact;
                return s;
            }
        }
        public string Initial
        {
            get
            {
                var n = Name ?? "?";
                return n.Length == 0 ? "?" : n.Substring(0, 1).ToUpperInvariant();
            }
        }
        public System.Windows.Media.Brush KindBrush
        {
            get
            {
                switch (Kind)
                {
                    case SourceKind.Registry: return Theme.Accent;
                    case SourceKind.Folder: return Theme.Accent2;
                    case SourceKind.Task: return Theme.Success;
                    case SourceKind.Hosted: return Theme.Accent3;
                    case SourceKind.Service: return Theme.Accent4;
                    default: return Theme.Warning;
                }
            }
        }
        public string MissingText { get { return _missing ? "目标文件不存在" : ""; } }
        public System.Windows.Visibility MissingVisibility
        {
            get { return _missing ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed; }
        }

        public string SizeText
        {
            get
            {
                if (!FileExists) return "—";
                double v = FileSize;
                if (v < 1024) return ((int)v) + " B";
                if (v < 1024 * 1024) return (v / 1024).ToString("0.0") + " KB";
                if (v < 1024L * 1024 * 1024) return (v / 1024 / 1024).ToString("0.0") + " MB";
                return (v / 1024 / 1024 / 1024).ToString("0.00") + " GB";
            }
        }

        public string TimeText
        {
            get { return FileExists ? FileTime.ToString("yyyy-MM-dd HH:mm") : "—"; }
        }

        public string PublisherText
        {
            get
            {
                if (!FileExists) return "—";
                // 签名还在后台校验时不急着贴「未签名」，否则首屏会有一堆假警告
                if (!SignedKnown) return string.IsNullOrEmpty(Publisher) ? I18n.T("未知发布者") : Publisher;
                if (Signed) return string.IsNullOrEmpty(Publisher) ? I18n.T("已签名") : Publisher;
                return string.IsNullOrEmpty(Publisher) ? I18n.T("未知发布者") : Publisher + I18n.T("（未签名）");
            }
        }

        public bool RiskVisible { get { return !string.IsNullOrEmpty(RiskLevel) && RiskLevel != "none"; } }
        public System.Windows.Visibility RiskVisibility
        {
            get { return RiskVisible ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed; }
        }

        public System.Windows.Media.Brush RiskBrush
        {
            get
            {
                if (RiskLevel == "high") return Theme.RiskHigh;
                if (RiskLevel == "medium") return Theme.RiskMed;
                return Theme.RiskLow;
            }
        }

        public double RowOpacity { get { return _disabled ? 0.55 : 1.0; } }

        public ICommand CmdToggle { get; set; }
        public ICommand CmdRun { get; set; }
        public ICommand CmdDelete { get; set; }
        public ICommand CmdLocate { get; set; }
        public ICommand CmdEdit { get; set; }
        public ICommand CmdDetails { get; set; }   // 行内「详情」按钮：打开详情页（右键菜单已移除）
    }

    /// <summary>一次扫描的汇总。</summary>
    public class ScanSummary
    {
        public int Total, Enabled, Disabled, Missing, Risk;
        public int Registry, Folder, Task, Hosted, Service;
    }
}
