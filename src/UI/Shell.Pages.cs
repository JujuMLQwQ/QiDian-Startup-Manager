using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Threading.Tasks;

namespace QiDian
{
    /// <summary>主窗口里的内嵌页面：编辑启动项、查看详情、操作日志。</summary>
    public partial class Shell
    {
        // ================= 通用小控件 =================
        Border Card(params UIElement[] items)
        {
            var sp = new StackPanel();
            foreach (var it in items) if (it != null) sp.Children.Add(it);
            return new Border
            {
                Background = Theme.Card,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 12),
                Child = sp
            };
        }

        TextBlock CardTitle(string text)
        {
            return new TextBlock
            {
                Text = I18n.T(text),
                FontSize = 11,
                Foreground = Theme.TextMuted,
                Margin = new Thickness(0, 0, 0, 12)
            };
        }

        TextBlock FieldLabel(string text)
        {
            return new TextBlock
            {
                Text = I18n.T(text),
                FontSize = 11.5,
                Foreground = Theme.TextSub,
                Margin = new Thickness(0, 0, 0, 6)
            };
        }

        TextBlock Hint(string text)
        {
            return new TextBlock
            {
                Text = I18n.T(text),
                FontSize = 11,
                Foreground = Theme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18
            };
        }

        TextBox Field(string value, bool wide)
        {
            var tb = new TextBox
            {
                Text = value ?? "",
                FontSize = 12.5,
                MinHeight = 34,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var st = _win.TryFindResource("FieldBox") as Style;
            if (st != null) tb.Style = st;                       // 圆角、聚焦描边统一走样式
            else
            {
                tb.Foreground = Theme.TextMain;
                tb.CaretBrush = Theme.Accent;
                tb.Background = Theme.CardHover;
                tb.BorderBrush = Theme.Border;
                tb.BorderThickness = new Thickness(1);
                tb.Padding = new Thickness(9, 7, 9, 7);
            }
            return tb;
        }

        UIElement FieldBlock(string label, FrameworkElement input, string hint = null)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Stretch };
            sp.Children.Add(FieldLabel(label));
            if (double.IsNaN(input.Width)) input.HorizontalAlignment = HorizontalAlignment.Stretch;
            sp.Children.Add(input);
            if (!string.IsNullOrEmpty(hint)) sp.Children.Add(new TextBlock
            {
                Text = I18n.T(hint),
                FontSize = 10.5,
                Foreground = Theme.TextMuted,
                Margin = new Thickness(0, 5, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            return sp;
        }

        CheckBox Switch()
        {
            var st = _win.TryFindResource("Switch") as Style;
            var c = new CheckBox();
            if (st != null) c.Style = st;
            c.VerticalAlignment = VerticalAlignment.Center;
            c.Margin = new Thickness(12, 0, 0, 0);
            return c;
        }

        /// <summary>一行「标题 + 说明 + 右侧开关」。</summary>
        UIElement ToggleRow(string title, string desc, CheckBox box, bool last)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, last ? 0 : 16) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = I18n.T(title), FontSize = 13, Foreground = Theme.TextMain });
            sp.Children.Add(new TextBlock
            {
                Text = I18n.T(desc), FontSize = 11, Foreground = Theme.TextMuted,
                Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap
            });
            g.Children.Add(sp);
            Grid.SetColumn(box, 1);
            g.Children.Add(box);
            return g;
        }

        Button SmallButton(string text, Action click, bool primary)
        {
            var b = new Button
            {
                Content = I18n.T(text),
                Padding = new Thickness(12, 6, 12, 6),
                FontSize = 12,
                Cursor = Cursors.Hand
            };
            var st = _win.TryFindResource(primary ? "PrimaryBtn" : "GhostBtn") as Style;
            if (st != null) b.Style = st;
            else
            {
                b.BorderThickness = new Thickness(1);
                b.Background = primary ? Theme.Accent : Brushes.Transparent;
                b.Foreground = primary ? Brushes.White : Theme.TextSub;
                b.BorderBrush = primary ? Theme.Accent : Theme.Border;
            }
            b.Click += (s, e) => { try { click(); } catch (Exception ex) { AppPaths.Log(ex, "页面操作"); ShowMessage(I18n.T("操作失败"), ex.Message, true); } };
            return b;
        }

        // ================= 启动方式选择（第一步） =================
        static readonly string[] KindGroupIcon = { "IcoBars", "IcoFolder", "IcoRing", "IcoDiamond" };
        static readonly string[] KindGroupTitle = { "注册表", "启动文件夹", "任务计划", "软件托管" };

        /// <summary>把资源里的图标几何做成小图标，颜色跟主题走。</summary>
        FrameworkElement KindIcon(string key)
        {
            var p = new System.Windows.Shapes.Path();
            p.Data = _win.TryFindResource(key) as Geometry;
            p.Fill = Theme.Accent;
            p.Width = 18; p.Height = 18;
            p.Stretch = Stretch.Uniform;
            p.VerticalAlignment = VerticalAlignment.Center;
            p.HorizontalAlignment = HorizontalAlignment.Center;
            return p;
        }

        static int GroupOf(int kind)
        {
            if (kind <= 1) return 0;
            if (kind <= 3) return 1;
            if (kind == 4) return 2;
            return 3;
        }

        /// <summary>四张方式卡：点一张就进这一类的字段页。</summary>
        UIElement KindPicker()
        {
            string[] hints = {
                "写进 Run 键，只需要一条命令；当前用户免权限，所有用户在下一页选",
                "放一个快捷方式，可以带工作目录与窗口状态；所有用户需要管理员",
                "交给系统任务计划，可设触发时机、最高权限与登录延迟",
                "由启点按延迟依次拉起，支持一整条命令行（cmd / powershell）"
            };
            int[] def = { 0, 2, 4, 5 };
            var sp = new StackPanel();
            for (int i = 0; i < 4; i++)
            {
                int group = i;
                var bd = new Border
                {
                    Background = Theme.Card,
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(16, 14, 16, 14),
                    Margin = new Thickness(0, 0, 0, 10),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(1),
                    BorderBrush = Theme.Card
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var iconBox = new Border
                {
                    Width = 38, Height = 38,
                    CornerRadius = new CornerRadius(9),
                    Background = Theme.CardHover,
                    Margin = new Thickness(0, 0, 14, 0),
                    Child = KindIcon(KindGroupIcon[group])
                };
                g.Children.Add(iconBox);

                var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                txt.Children.Add(new TextBlock { Text = I18n.T(KindGroupTitle[group]), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Theme.TextMain });
                txt.Children.Add(new TextBlock { Text = I18n.T(hints[group]), FontSize = 11.5, Foreground = Theme.TextSub, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
                Grid.SetColumn(txt, 1);
                g.Children.Add(txt);

                var arrow = new TextBlock { Text = "›", FontSize = 18, Foreground = Theme.TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
                Grid.SetColumn(arrow, 2);
                g.Children.Add(arrow);

                bd.Child = g;
                bd.MouseEnter += (s2, e2) => { bd.Background = Theme.CardHover; bd.BorderBrush = Theme.Accent; };
                bd.MouseLeave += (s2, e2) => { bd.Background = Theme.Card; bd.BorderBrush = Theme.Card; };
                bd.MouseLeftButtonUp += (s2, e2) =>
                {
                    _editKind = def[group];
                    _editStep = 1;
                    SyncEditorChrome();
                    SwapEditorBody();
                    if (_edName != null) { _edName.Focus(); _edName.CaretIndex = _edName.Text.Length; }
                };
                sp.Children.Add(bd);
            }
            return sp;
        }

        /// <summary>字段页顶部的「已选类型」条，新建时还能返回重选。</summary>
        UIElement KindHeaderRow()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(new Border
            {
                Width = 30, Height = 30,
                CornerRadius = new CornerRadius(8),
                Background = Theme.CardHover,
                Margin = new Thickness(0, 0, 10, 0),
                Child = KindIcon(KindGroupIcon[GroupOf(_editKind)])
            });
            left.Children.Add(new TextBlock
            {
                Text = I18n.T(KindName(_editKind)),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextMain,
                VerticalAlignment = VerticalAlignment.Center
            });
            g.Children.Add(left);

            if (_editEntry == null)
            {
                var back = SmallButton("更换启动方式", () => { _editStep = 0; SyncEditorChrome(); SwapEditorBody(); }, false);
                back.Margin = new Thickness(12, 0, 0, 0);
                back.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(back, 1);
                g.Children.Add(back);
            }
            return g;
        }

        /// <summary>注册表与启动文件夹的作用域：当前用户 / 所有用户。</summary>
        UIElement ScopeChips()
        {
            int baseKind = _editKind <= 1 ? 0 : 2;
            string[] labels = { "当前用户", "所有用户" };
            var wrap = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                bool on = _editKind == baseKind + idx;
                var bd = new Border
                {
                    CornerRadius = new CornerRadius(13),
                    Padding = new Thickness(14, 6, 14, 6),
                    Margin = new Thickness(0, 0, 8, 0),
                    BorderThickness = new Thickness(1),
                    BorderBrush = on ? Theme.Accent : Theme.Border,
                    Background = on ? Theme.Accent : Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Child = new TextBlock { Text = I18n.T(labels[idx]), FontSize = 11.5, Foreground = on ? Brushes.White : Theme.TextSub }
                };
                bd.MouseLeftButtonUp += (s2, e2) => { _editKind = baseKind + idx; SwapEditorBody(); };
                wrap.Children.Add(bd);
            }
            return wrap;
        }

        // ================= 编辑页 =================
        StartupEntry _editEntry;
        int _editKind;
        int _editStep;                 // 0 = 先选启动方式，1 = 填这一类自己的字段
        TextBox _edName, _edTarget, _edArgs, _edWorkdir, _edDelay, _edGroup;
        // 新建项保存时还没有 Id，先把分组记下来，等扫描出这条再按「名称 + 来源」认领
        string _pendingGroup = "", _pendingName = "";
        int _pendingKind = -1;
        CheckBox _edAdmin, _edMin, _edEnable, _edBoot, _edShell;

        // 扩展属性：任务计划的触发与条件、快捷方式图标与窗口状态、托管隐藏与失败重试
        TaskSource.TaskOptions _opt = new TaskSource.TaskOptions();
        ComboBox _edTrig, _edWinStyle, _edInst, _edDelayMode;
        TextBox _edTime, _edDays, _edLimit, _edIcon, _edRestartMin, _edRestartCnt, _edRetryCnt, _edRetrySec, _edCpuBelow, _edMemAbove;
        // P1-3：阈值方式在 SwapEditorBody 重建页面时要保住，跟 _opt 一样靠 CaptureExtra 往返
        int _editDelayMode, _editCpuBelow, _editMemAbove;
        CheckBox _edNet, _edBatt, _edWake, _edHidden, _edRestartOn, _edRetryOn, _edIdle, _edSwa;
        string _iconVal = "";
        int _winStyleVal = 1;
        int _retrySeconds = 30;
        static readonly string[] TrigKeys = { "logon", "boot", "daily", "weekly", "idle", "unlock" };
        static readonly int[] WinStyles = { 1, 3, 7 };
        static string TrigLabel(string k)
        {
            switch (k)
            {
                case "boot": return "开机时";
                case "daily": return "每天";
                case "weekly": return "每周";
                case "idle": return "空闲时";
                case "unlock": return "解锁时";
                default: return "登录时";
            }
        }

        void InitEditorPage()
        {
            var back = Find<Button>("BtnEditorBack");
            if (back != null) back.Click += (s, e) =>
            {
                // 新建是两步：字段页 → 方式选择页 → 列表。返回键一次只退一步，
                // 用户在字段页上点返回是要换启动方式，不是要放弃这次添加。
                if (_editEntry == null && _editStep == 1)
                {
                    _editStep = 0;
                    SyncEditorChrome();
                    SwapEditorBody();
                    return;
                }
                ShowPage(0); Reload();
            };
            var cancel = Find<Button>("BtnEditorCancel");
            if (cancel != null) cancel.Click += (s, e) => { ShowPage(0); };
            var save = Find<Button>("BtnEditorSave");
            if (save != null) save.Click += (s, e) => SaveEditor();
        }

        /// <summary>打开内嵌编辑页；existing 为 null 表示新建。</summary>
        public void ShowEditorPage(StartupEntry existing)
        {
            // 服务不属于「可编辑的启动项」：命令来自 ImagePath，改它等于改系统服务配置，
            // 只允许在列表里逐项调整启动类型（自动 / 手动），不进编辑器。
            if (existing != null && existing.Kind == SourceKind.Service)
            {
                ShowMessage(I18n.T("系统服务不支持编辑"), I18n.T("系统服务不支持编辑，只能调整启动类型"), false);
                return;
            }
            _editEntry = existing;
            _editStep = existing == null ? 0 : 1;   // 新建先选启动方式，编辑直接进字段页
            _edShell = null;
            if (existing == null) _editKind = 0;
            else if (existing.Kind == SourceKind.Registry) _editKind = existing.Scope == "系统" ? 1 : 0;
            else if (existing.Kind == SourceKind.Folder) _editKind = existing.Scope == "系统" ? 3 : 2;
            else if (existing.Kind == SourceKind.Task) _editKind = 4;
            else _editKind = 5;

            // 扩展属性按来源回填：任务用扫描时解析出的选项，托管从托管清单里读
            _opt = existing != null && existing.TaskOpt != null ? existing.TaskOpt : new TaskSource.TaskOptions();
            _iconVal = existing != null ? (existing.IconPath ?? "") : "";
            _winStyleVal = existing != null && existing.WindowStyle > 0 ? existing.WindowStyle : 1;
            _retrySeconds = 30;
            _editDelayMode = 0; _editCpuBelow = 0; _editMemAbove = 0;
            _edDelayMode = null; _edCpuBelow = null; _edMemAbove = null;
            if (existing != null && existing.Kind == SourceKind.Hosted)
            {
                var hi = HostedSource.Get(existing.ItemPath);
                if (hi != null)
                {
                    _opt.Hidden = hi.Hidden;
                    _opt.Network = hi.Network;
                    _editDelayMode = hi.DelayMode;
                    _editCpuBelow = hi.CpuBelow;
                    _editMemAbove = hi.MemAbove;
                    if (hi.RetryCount > 0)
                    {
                        _opt.RestartMinutes = 1;
                        _opt.RestartCount = hi.RetryCount;
                        _retrySeconds = hi.RetrySeconds > 0 ? hi.RetrySeconds : 30;
                    }
                }
            }

            var title = Find<TextBlock>("EditorTitle");
            if (title != null) title.Text = existing == null ? I18n.T("添加启动项") : I18n.T("编辑启动项");
            SyncEditorChrome();
            var saveBtn = Find<Button>("BtnEditorSave");
            if (saveBtn != null) saveBtn.Content = existing == null ? I18n.T("创建启动项") : I18n.T("保存修改");

            BuildEditorBody();
            ShowPage(4);
            var page = Find<Grid>("PageEditor");
            if (page != null) { page.Visibility = Visibility.Visible; AnimateIn(page); }
            if (_edName != null) { _edName.Focus(); _edName.CaretIndex = _edName.Text.Length; }
        }

        /// <summary>同步编辑页头部：副标题跟着步骤走，返回键在两步之间显示「上一步」。</summary>
        void SyncEditorChrome()
        {
            var sub = Find<TextBlock>("EditorSub");
            if (sub != null)
                sub.Text = _editEntry != null ? (_editEntry.Name ?? "")
                    : _editStep == 0 ? I18n.T("先选一种启动方式，作用域与细节都在下一页填")
                    : I18n.T("选择启动方式后，字段会随类型变化——注册表只需要一条命令，任务计划还能设触发时机与最高权限");
            var lbl = Find<TextBlock>("BtnEditorBackLabel");
            if (lbl != null) lbl.Text = _editEntry == null && _editStep == 1 ? I18n.T("上一步") : I18n.T("返回列表");
        }

        string EdText(string key)
        {
            switch (key)
            {
                case "name": return _edName != null ? _edName.Text : "";
                case "target": return _edTarget != null ? _edTarget.Text : "";
                case "args": return _edArgs != null ? _edArgs.Text : "";
                case "workdir": return _edWorkdir != null ? _edWorkdir.Text : "";
                case "delay": return _edDelay != null ? _edDelay.Text : "0";
                case "group": return _edGroup != null ? _edGroup.Text : "";
            }
            return "";
        }

        bool EdFlag(string key)
        {
            switch (key)
            {
                case "admin": return _edAdmin != null && _edAdmin.IsChecked == true;
                case "min": return _edMin != null && _edMin.IsChecked == true;
                case "enable": return _edEnable == null || _edEnable.IsChecked == true;
                case "boot": return _edBoot != null && _edBoot.IsChecked == true;
                case "shell": return _edShell != null && _edShell.IsChecked == true;
            }
            return false;
        }

        /// <summary>
        /// 编辑页内部换页：先让当前内容淡出，再重建，再淡入。
        /// 直接 Children.Clear() 重建会让整页在一帧里跳变，从「选择启动方式」进字段页时看着像卡住。
        /// </summary>
        void SwapEditorBody()
        {
            var body = Find<StackPanel>("EditorBody");
            if (body == null || !Settings.Current.Animate)
            {
                BuildEditorBody();
                AnimateBodyIn(body, false);
                return;
            }
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(90))
            { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
            fade.Completed += delegate
            {
                BuildEditorBody();
                AnimateBodyIn(body, true);
            };
            body.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        /// <summary>重建后的新内容从下方浮上来；只动 EditorBody，不碰整页，换页不闪。</summary>
        void AnimateBodyIn(StackPanel body, bool animate)
        {
            if (body == null) return;
            if (!animate || !Settings.Current.Animate) { body.Opacity = 1; return; }
            var tt = body.RenderTransform as TranslateTransform;
            if (tt == null) { tt = new TranslateTransform(); body.RenderTransform = tt; }
            tt.Y = 10;
            body.Opacity = 0;
            var dur = TimeSpan.FromMilliseconds(200);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            body.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, dur) { EasingFunction = ease });
        }

        void BuildEditorBody()
        {
            // 先把已经输入的内容存下来，重建时不丢
            CaptureExtra();
            // 阈值控件只在托管页创建；重建后先清引用，免得读到上一页的旧控件
            _edDelayMode = null; _edCpuBelow = null; _edMemAbove = null;
            string name = EdText("name"), target = EdText("target"), args = EdText("args"),
                   workdir = EdText("workdir"), delay = EdText("delay");
            string iconVal = _iconVal;
            bool admin = EdFlag("admin"), min = EdFlag("min"), enable = _edEnable == null ? _editEntry == null || !_editEntry.Disabled : EdFlag("enable");
            bool boot = _edBoot != null ? EdFlag("boot") : (_editEntry != null && _editEntry.TaskTrigger == "开机时");
            bool shell = false;
            if (_editKind == 5)
            {
                if (_edShell != null) shell = EdFlag("shell");
                else if (_editEntry != null)
                {
                    var hi = HostedSource.Get(_editEntry.ItemPath);
                    if (hi != null) shell = hi.Shell;
                }
            }

            if (_editEntry == null)
            {
                if (name.Length == 0) name = "";
                if (delay.Length == 0) delay = "0";
            }
            else
            {
                if (target.Length == 0) target = Cmd.ExtractExe(_editEntry.Command);
                if (args.Length == 0) args = Cmd.ExtractArgs(_editEntry.Command, Cmd.ExtractExe(_editEntry.Command));
                if (workdir.Length == 0) workdir = _editEntry.WorkDir;
                if (delay == "" || delay == "0") delay = _editEntry.Delay.ToString();
                if (_edAdmin == null) admin = _editEntry.RunAsAdmin || _editEntry.NeedsAdmin;
            }

            var body = Find<StackPanel>("EditorBody");
            if (body == null) return;
            body.Children.Clear();

            // 第一步：只选启动方式，别把字段堆在一个长页面里
            bool picking = _editEntry == null && _editStep == 0;
            var saveBtn = Find<Button>("BtnEditorSave");
            if (saveBtn != null) { saveBtn.IsEnabled = !picking; saveBtn.Opacity = picking ? 0.45 : 1.0; }
            if (picking)
            {
                body.Children.Add(Card(CardTitle("选择启动方式"),
                    Hint("四种方式写进的位置不同：注册表与启动文件夹由系统直接读取，任务计划与软件托管多一层触发控制。")));
                body.Children.Add(KindPicker());
                return;
            }

            // 启动方式：已选类型 + 作用域（注册表 / 启动文件夹才有）
            var kindCard = new StackPanel();
            kindCard.Children.Add(CardTitle("启动方式"));
            kindCard.Children.Add(KindHeaderRow());
            if (_editKind <= 3) kindCard.Children.Add(ScopeChips());
            kindCard.Children.Add(Hint(KindHint(_editKind)));
            body.Children.Add(Card(kindCard));

            // 基本信息
            var basic = new StackPanel();
            basic.Children.Add(CardTitle("基本信息"));
            _edName = Field(name, false);
            _edName.MinWidth = 260;
            basic.Children.Add(FieldBlock("名称", _edName, "显示在列表里的名字；注册表项会用它作为值名"));
            _edGroup = Field(_editEntry != null ? (_editEntry.Group ?? "") : "", false);
            basic.Children.Add(FieldBlock("分组", _edGroup, "给启动项归个组，例如 工作、游戏、系统；列表上方可按组筛选，还能整组启停"));
            _edTarget = Field(target, false);
            _edTarget.MinWidth = 460;
            if (shell)
            {
                // 命令行模式：一整条命令交给 cmd /c，不再拆程序和参数
                _edTarget.FontFamily = Theme.FontMono;
                _edTarget.FontSize = 12;
                basic.Children.Add(FieldBlock("命令行", _edTarget, "整条命令交给 cmd /c 执行，可带管道、重定向与环境变量；引号自己负责，这里不再加壳"));
                _edArgs = null;
            }
            else
            {
                basic.Children.Add(FieldBlock("目标程序", _edTarget, "建议带完整路径；带空格也没关系，会自动加引号"));
                var browse = SmallButton("选择程序…", () =>
                {
                    var ofd = new System.Windows.Forms.OpenFileDialog();
                    ofd.Filter = "程序 (*.exe;*.bat;*.cmd;*.lnk)|*.exe;*.bat;*.cmd;*.lnk|所有文件 (*.*)|*.*";
                    if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        _edTarget.Text = ofd.FileName;
                        if (string.IsNullOrWhiteSpace(_edName.Text)) _edName.Text = Path.GetFileNameWithoutExtension(ofd.FileName);
                    }
                }, false);
                browse.HorizontalAlignment = HorizontalAlignment.Left;
                browse.Margin = new Thickness(0, -6, 0, 12);
                basic.Children.Add(browse);
                _edArgs = Field(args, false);
                _edArgs.MinWidth = 460;
                basic.Children.Add(FieldBlock("启动参数", _edArgs, "可留空；不需要自己加引号"));
            }
            body.Children.Add(Card(basic));

            // 各类型专有字段
            if (_editKind == 2 || _editKind == 3 || _editKind == 4 || _editKind == 5)
            {
                var more = new StackPanel();
                more.Children.Add(CardTitle("启动细节"));
                if (_editKind == 5)
                {
                    var shBox = Switch();
                    shBox.HorizontalAlignment = HorizontalAlignment.Right;
                    _edShell = shBox;
                    shBox.IsChecked = shell;
                    shBox.Click += (s2, e2) => SwapEditorBody();
                    more.Children.Add(ToggleRow("按命令行启动（cmd /c）", "把目标当成一整条命令：批处理、管道、环境变量都能用；不再校验文件是否存在", shBox, false));
                }
                _edWorkdir = Field(workdir, false);
                _edWorkdir.MinWidth = 460;
                more.Children.Add(FieldBlock("工作目录", _edWorkdir, "留空则用程序所在目录"));

                if (_editKind == 2 || _editKind == 3)
                {
                    // 快捷方式自带的两个属性：图标与窗口状态
                    _edIcon = Field(iconVal, false);
                    _edIcon.MinWidth = 380;
                    more.Children.Add(FieldBlock("图标位置", _edIcon, "留空跟随程序；也可以写 shell32.dll,21 这种「文件,序号」"));

                    more.Children.Add(FieldLabel("窗口状态"));
                    _edWinStyle = new ComboBox();
                    _edWinStyle.Style = _win.TryFindResource("ComboStyle") as Style;
                    _edWinStyle.Items.Add(I18n.T("正常窗口"));
                    _edWinStyle.Items.Add(I18n.T("最大化"));
                    _edWinStyle.Items.Add(I18n.T("最小化"));
                    int ws = Array.IndexOf(WinStyles, _winStyleVal);
                    _edWinStyle.SelectedIndex = ws < 0 ? 0 : ws;
                    _edWinStyle.MinWidth = 160;
                    _edWinStyle.HorizontalAlignment = HorizontalAlignment.Left;
                    _edWinStyle.Margin = new Thickness(0, 0, 0, 12);
                    more.Children.Add(_edWinStyle);
                }

                if (_editKind == 4)
                {
                    // 触发方式：任务计划能做的六种常见触发，选完立刻重建表单显示对应字段
                    more.Children.Add(FieldLabel("触发方式"));
                    _edTrig = new ComboBox();
                    _edTrig.Style = _win.TryFindResource("ComboStyle") as Style;
                    for (int i = 0; i < TrigKeys.Length; i++) _edTrig.Items.Add(TrigLabel(TrigKeys[i]));
                    int ti = Array.IndexOf(TrigKeys, _opt.Trigger);
                    _edTrig.SelectedIndex = ti < 0 ? 0 : ti;
                    _edTrig.MinWidth = 180;
                    _edTrig.HorizontalAlignment = HorizontalAlignment.Left;
                    _edTrig.Margin = new Thickness(0, 0, 0, 12);
                    _edTrig.SelectionChanged += (s2, e2) => { CaptureExtra(); SwapEditorBody(); };
                    more.Children.Add(_edTrig);
                    _edBootOn = _opt.Trigger == "boot";

                    if (_opt.Trigger == "logon" || _opt.Trigger == "boot")
                    {
                        _edDelay = Field(_opt.DelaySeconds.ToString(), true);
                        more.Children.Add(FieldBlock("延迟启动（秒）", _edDelay, "登录（开机）后等这么久再拉起，0 表示立即"));
                    }
                    if (_opt.Trigger == "daily" || _opt.Trigger == "weekly")
                    {
                        _edTime = Field(_opt.Time, false);
                        _edTime.Width = 150;
                        _edTime.HorizontalAlignment = HorizontalAlignment.Left;
                        more.Children.Add(FieldBlock("启动时刻", _edTime, "24 小时制，例如 09:00"));
                    }
                    if (_opt.Trigger == "weekly")
                    {
                        _edDays = Field(_opt.Days, false);
                        _edDays.Width = 220;
                        _edDays.HorizontalAlignment = HorizontalAlignment.Left;
                        more.Children.Add(FieldBlock("星期", _edDays, "1=周一 … 7=周日，多个用逗号分隔，例如 1,3,5"));
                    }

                    var hidT = Switch(); hidT.HorizontalAlignment = HorizontalAlignment.Right;
                    _edHidden = hidT; hidT.IsChecked = _opt.Hidden;
                    more.Children.Add(ToggleRow("隐藏窗口", "任务在后台静默运行，不会闪出命令窗口", hidT, false));

                    var net = Switch(); net.HorizontalAlignment = HorizontalAlignment.Right;
                    _edNet = net; net.IsChecked = _opt.Network;
                    more.Children.Add(ToggleRow("仅在联网时启动", "没有网络时不拉起，等下次联网触发", net, false));

                    var batt = Switch(); batt.HorizontalAlignment = HorizontalAlignment.Right;
                    _edBatt = batt; batt.IsChecked = _opt.Batteries;
                    more.Children.Add(ToggleRow("允许电池供电时启动", "关闭后笔记本没插电就不会启动这一项", batt, false));

                    var idleRow = Switch(); idleRow.HorizontalAlignment = HorizontalAlignment.Right;
                    _edIdle = idleRow; idleRow.IsChecked = _opt.Idle;
                    more.Children.Add(ToggleRow("仅在空闲时启动", "系统连续空闲一段时间后才拉起，忙的时候跳过这一次", idleRow, false));

                    var swa = Switch(); swa.HorizontalAlignment = HorizontalAlignment.Right;
                    _edSwa = swa; swa.IsChecked = _opt.StartWhenAvailable;
                    more.Children.Add(ToggleRow("错过计划后补跑", "到点时机器关机或休眠，开机联网后尽快补上这一次", swa, false));

                    var wake = Switch(); wake.HorizontalAlignment = HorizontalAlignment.Right;
                    _edWake = wake; wake.IsChecked = _opt.Wake;
                    more.Children.Add(ToggleRow("唤醒计算机执行", "到点把电脑从睡眠里叫醒——定时任务才有意义，谨慎打开", wake, false));

                    var restart = Switch(); restart.HorizontalAlignment = HorizontalAlignment.Right;
                    _edRestartOn = restart; restart.IsChecked = _opt.RestartMinutes > 0;
                    restart.Click += (s2, e2) => { CaptureExtra(); SwapEditorBody(); };
                    more.Children.Add(ToggleRow("失败后自动重试", "程序启动失败（非零返回）时隔一段时间再试", restart, false));
                    if (_opt.RestartMinutes > 0)
                    {
                        var rr = new WrapPanel { Margin = new Thickness(0, -8, 0, 12) };
                        _edRestartMin = Field(Math.Max(1, _opt.RestartMinutes).ToString(), true);
                        _edRestartMin.Width = 70;
                        _edRestartCnt = Field(_opt.RestartCount.ToString(), true);
                        _edRestartCnt.Width = 70;
                        rr.Children.Add(_edRestartMin);
                        rr.Children.Add(new TextBlock { Text = I18n.T("分钟后再试，最多"), Margin = new Thickness(8, 6, 8, 0), Foreground = Theme.TextSub, FontSize = 12 });
                        rr.Children.Add(_edRestartCnt);
                        rr.Children.Add(new TextBlock { Text = I18n.T("次"), Margin = new Thickness(8, 6, 0, 0), Foreground = Theme.TextSub, FontSize = 12 });
                        more.Children.Add(rr);
                    }

                    _edLimit = Field(_opt.TimeLimitMinutes.ToString(), true);
                    _edLimit.Width = 90;
                    _edLimit.HorizontalAlignment = HorizontalAlignment.Left;
                    more.Children.Add(FieldBlock("运行时限（分钟）", _edLimit, "超时后任务会被结束；0 表示不限制"));

                    more.Children.Add(FieldLabel("已经在运行时"));
                    _edInst = new ComboBox();
                    _edInst.Style = _win.TryFindResource("ComboStyle") as Style;
                    for (int i = 0; i < TaskSource.TaskOptions.InstanceValues.Length; i++)
                        _edInst.Items.Add(I18n.T(TaskSource.TaskOptions.InstanceLabel(TaskSource.TaskOptions.InstanceValues[i])));
                    int ii = Array.IndexOf(TaskSource.TaskOptions.InstanceValues, _opt.Instances);
                    _edInst.SelectedIndex = ii < 0 ? 0 : ii;
                    _edInst.MinWidth = 220;
                    _edInst.HorizontalAlignment = HorizontalAlignment.Left;
                    _edInst.Margin = new Thickness(0, 0, 0, 12);
                    more.Children.Add(_edInst);
                    more.Children.Add(Hint("只影响「重复触发时怎么办」：多数人用默认的「已在运行时不再启动」就够了。"));
                }

                if (_editKind == 5)
                {
                    _edDelay = Field(delay, true);
                    more.Children.Add(FieldBlock("延迟启动（秒）", _edDelay, "登录后按延迟依次拉起，0 表示立即"));

                    // P1-3：固定秒数之外还能等系统负载降下来再拉起。两个数值框按当前方式启用，不重建页面。
                    more.Children.Add(FieldLabel("延迟方式"));
                    _edDelayMode = new ComboBox();
                    _edDelayMode.Style = _win.TryFindResource("ComboStyle") as Style;
                    _edDelayMode.Items.Add(I18n.T("固定秒数"));
                    _edDelayMode.Items.Add(I18n.T("CPU 低于阈值"));
                    _edDelayMode.Items.Add(I18n.T("可用内存高于阈值"));
                    _edDelayMode.SelectedIndex = _editDelayMode >= 0 && _editDelayMode <= 2 ? _editDelayMode : 0;
                    _edDelayMode.MinWidth = 220;
                    _edDelayMode.HorizontalAlignment = HorizontalAlignment.Left;
                    _edDelayMode.Margin = new Thickness(0, 0, 0, 12);
                    _edDelayMode.SelectionChanged += (s2, e2) => SyncThresholdInputs();
                    more.Children.Add(_edDelayMode);

                    var thr = new WrapPanel { Margin = new Thickness(0, -8, 0, 12) };
                    _edCpuBelow = Field((_editCpuBelow > 0 ? _editCpuBelow : Settings.Current.ThresholdCpuBelow).ToString(), true);
                    _edCpuBelow.Width = 70;
                    _edMemAbove = Field((_editMemAbove > 0 ? _editMemAbove : Settings.Current.ThresholdMemAbove).ToString(), true);
                    _edMemAbove.Width = 70;
                    thr.Children.Add(new TextBlock { Text = I18n.T("CPU 低于"), Margin = new Thickness(0, 6, 8, 0), Foreground = Theme.TextSub, FontSize = 12 });
                    thr.Children.Add(_edCpuBelow);
                    thr.Children.Add(new TextBlock { Text = I18n.T("% · 可用内存大于"), Margin = new Thickness(8, 6, 8, 0), Foreground = Theme.TextSub, FontSize = 12 });
                    thr.Children.Add(_edMemAbove);
                    thr.Children.Add(new TextBlock { Text = "MB", Margin = new Thickness(8, 6, 0, 0), Foreground = Theme.TextSub, FontSize = 12 });
                    more.Children.Add(thr);
                    more.Children.Add(Hint(I18n.T("等系统空闲后再拉起，缓解开机高峰；超过设定秒数仍会放行，不会一直不启动。")));
                    SyncThresholdInputs();

                    var hidH = Switch(); hidH.HorizontalAlignment = HorizontalAlignment.Right;
                    _edHidden = hidH; hidH.IsChecked = _opt.Hidden;
                    more.Children.Add(ToggleRow("完全隐藏窗口", "拉起时连任务栏按钮都不出现，适合后台工具", hidH, false));

                    var netH = Switch(); netH.HorizontalAlignment = HorizontalAlignment.Right;
                    _edNet = netH; netH.IsChecked = _opt.Network;
                    more.Children.Add(ToggleRow("仅在联网时启动", "开机时还没连上网就跳过，等下一轮再拉", netH, false));

                    var retry = Switch(); retry.HorizontalAlignment = HorizontalAlignment.Right;
                    _edRetryOn = retry; retry.IsChecked = _opt.RestartMinutes > 0;
                    retry.Click += (s2, e2) => { CaptureExtra(); SwapEditorBody(); };
                    more.Children.Add(ToggleRow("启动失败时重试", "目标没起来时隔几秒再试几次，不挡界面", retry, false));
                    if (_opt.RestartMinutes > 0)
                    {
                        var rr = new WrapPanel { Margin = new Thickness(0, -8, 0, 12) };
                        _edRetrySec = Field((_opt.RestartMinutes * 60).ToString(), true);
                        _edRetrySec.Width = 70;
                        _edRetryCnt = Field(_opt.RestartCount.ToString(), true);
                        _edRetryCnt.Width = 70;
                        rr.Children.Add(_edRetrySec);
                        rr.Children.Add(new TextBlock { Text = I18n.T("秒后重试，最多"), Margin = new Thickness(8, 6, 8, 0), Foreground = Theme.TextSub, FontSize = 12 });
                        rr.Children.Add(_edRetryCnt);
                        rr.Children.Add(new TextBlock { Text = I18n.T("次"), Margin = new Thickness(8, 6, 0, 0), Foreground = Theme.TextSub, FontSize = 12 });
                        more.Children.Add(rr);
                    }
                }

                _edBoot = null;
                var adminBox = Switch(); adminBox.HorizontalAlignment = HorizontalAlignment.Right;
                _edAdmin = adminBox; adminBox.IsChecked = admin;
                more.Children.Add(ToggleRow("以管理员身份运行", _editKind == 4 ? "任务计划以最高权限运行，登录时不再弹 UAC" : "托管拉起时使用 runas，会请求一次 UAC", adminBox, false));

                if (_editKind == 2 || _editKind == 3 || _editKind == 5)
                {
                    var minBox = Switch(); minBox.HorizontalAlignment = HorizontalAlignment.Right;
                    _edMin = minBox; minBox.IsChecked = min;
                    more.Children.Add(ToggleRow("启动时最小化", "程序以最小化窗口方式拉起", minBox, true));
                }
                body.Children.Add(Card(more));

                // 注册表与启动文件夹只存一条命令行：额外条件系统根本不读，这里说清楚并给一条升级路
                if (_editKind <= 3)
                {
                    var gaps = new StackPanel();
                    gaps.Children.Add(CardTitle("这种方式做不到的事"));
                    gaps.Children.Add(new TextBlock
                    {
                        Text = I18n.T("延迟启动、以管理员身份运行、失败重试、仅在联网——这四样都要任务计划支持，注册表项和启动文件夹只存一条命令行。"),
                        TextWrapping = TextWrapping.Wrap, Foreground = Theme.TextSub, FontSize = 12
                    });
                    var toTask = SmallButton("转成任务计划（保留名称与命令）", delegate
                    {
                        _editKind = 4;
                        _editStep = 1;
                        if (_opt.Trigger != "boot" && _opt.Trigger != "logon") _opt.Trigger = "logon";
                        SwapEditorBody();
                    }, false);
                    toTask.HorizontalAlignment = HorizontalAlignment.Left;
                    toTask.Margin = new Thickness(0, 10, 0, 0);
                    gaps.Children.Add(toTask);
                    body.Children.Add(Card(gaps));
                }
            }
            else
            {
                _edWorkdir = null; _edDelay = null; _edAdmin = null; _edMin = null; _edBoot = null; _edShell = null;
            }

            // 状态
            var state = new StackPanel();
            state.Children.Add(CardTitle("状态"));
            var enBox = Switch(); enBox.HorizontalAlignment = HorizontalAlignment.Right;
            _edEnable = enBox; enBox.IsChecked = enable;
            if (_editEntry == null)
                state.Children.Add(ToggleRow("立即启用", _editKind == 5 ? "关闭则只登记到托管列表，不参与开机拉起" : "创建后立刻写进系统启动位置", enBox, true));
            else
                state.Children.Add(ToggleRow("保存后保持启用", "编辑会重新写入该项，关闭则改写后置为禁用", enBox, true));
            body.Children.Add(Card(state));

            body.Children.Add(Hint(_editKind <= 1
                ? "注册表启动项只有一条命令行，没有工作目录与延迟；需要这些能力请改用任务计划或软件托管。"
                : _editKind == 4
                ? "创建任务计划需要管理员权限，点「创建启动项」时会请求一次 UAC 启用提权代理，界面不会重启。"
                : "提示：写入「所有用户」位置或任务计划需要管理员权限。"));
        }

        /// <summary>把扩展控件里的当前值收回来；重建表单前先调用，输入才不会丢。</summary>
        /// <summary>P1-3：只启用当前延迟方式用到的那个数值框，另一个置灰，避免填了却被忽略。</summary>
        void SyncThresholdInputs()
        {
            int m = _edDelayMode != null ? _edDelayMode.SelectedIndex : _editDelayMode;
            if (_edCpuBelow != null) _edCpuBelow.IsEnabled = m == 1;
            if (_edMemAbove != null) _edMemAbove.IsEnabled = m == 2;
        }

        void CaptureExtra()
        {
            if (_edTrig != null && _edTrig.SelectedIndex >= 0 && _edTrig.SelectedIndex < TrigKeys.Length)
                _opt.Trigger = TrigKeys[_edTrig.SelectedIndex];
            if (_edTime != null) _opt.Time = (_edTime.Text ?? "").Trim();
            if (_edDays != null) _opt.Days = (_edDays.Text ?? "").Trim();
            if (_edLimit != null) _opt.TimeLimitMinutes = Math.Max(0, Num(_edLimit.Text, 0));
            if (_edNet != null) _opt.Network = _edNet.IsChecked == true;
            if (_edBatt != null) _opt.Batteries = _edBatt.IsChecked == true;
            if (_edWake != null) _opt.Wake = _edWake.IsChecked == true;
            if (_edHidden != null) _opt.Hidden = _edHidden.IsChecked == true;
            if (_edIdle != null) _opt.Idle = _edIdle.IsChecked == true;
            if (_edSwa != null) _opt.StartWhenAvailable = _edSwa.IsChecked == true;
            if (_edInst != null && _edInst.SelectedIndex >= 0 && _edInst.SelectedIndex < TaskSource.TaskOptions.InstanceValues.Length)
                _opt.Instances = TaskSource.TaskOptions.InstanceValues[_edInst.SelectedIndex];
            if (_edRestartOn != null)
            {
                if (_edRestartOn.IsChecked == true)
                {
                    _opt.RestartMinutes = Math.Max(1, Num(_edRestartMin != null ? _edRestartMin.Text : "", 5));
                    _opt.RestartCount = Math.Max(1, Num(_edRestartCnt != null ? _edRestartCnt.Text : "", 3));
                }
                else _opt.RestartMinutes = 0;
            }
            if (_edRetryOn != null)
            {
                if (_edRetryOn.IsChecked == true)
                {
                    _retrySeconds = Math.Max(5, Num(_edRetrySec != null ? _edRetrySec.Text : "", 30));
                    _opt.RestartMinutes = 1;
                    _opt.RestartCount = Math.Max(1, Num(_edRetryCnt != null ? _edRetryCnt.Text : "", 3));
                }
                else { _opt.RestartMinutes = 0; _retrySeconds = 30; }
            }
            if (_edDelayMode != null && _edDelayMode.SelectedIndex >= 0 && _edDelayMode.SelectedIndex <= 2)
                _editDelayMode = _edDelayMode.SelectedIndex;
            if (_edCpuBelow != null) _editCpuBelow = Math.Max(1, Math.Min(99, Num(_edCpuBelow.Text, Settings.Current.ThresholdCpuBelow)));
            if (_edMemAbove != null) _editMemAbove = Math.Max(16, Math.Min(65536, Num(_edMemAbove.Text, Settings.Current.ThresholdMemAbove)));
            if (_edIcon != null) _iconVal = (_edIcon.Text ?? "").Trim();
            if (_edWinStyle != null && _edWinStyle.SelectedIndex >= 0 && _edWinStyle.SelectedIndex < WinStyles.Length)
                _winStyleVal = WinStyles[_edWinStyle.SelectedIndex];
        }

        static int Num(string s, int def)
        {
            int v;
            return int.TryParse((s ?? "").Trim(), out v) ? v : def;
        }

        string KindHint(int kind)
        {
            switch (kind)
            {
                case 0: return "写进 HKCU\\…\\Run，只对当前用户生效，最轻量的一种。";
                case 1: return "写进 HKLM\\…\\Run，对本机所有用户生效，需要管理员权限。";
                case 2: return "在「启动」文件夹放一个快捷方式，可以带工作目录和窗口状态。";
                case 3: return "在公共「启动」文件夹放一个快捷方式，需要管理员权限。";
                case 4: return "由任务计划程序托管，能设触发时机、最高权限和登录延迟。";
                default: return "由启点自己托管：登录后按延迟依次拉起，可设管理员与最小化。";
            }
        }

        void SaveEditor()
        {
            string name = EdText("name").Trim();
            string target = EdText("target").Trim().Trim('"');
            string args = EdText("args").Trim();
            string workdir = EdText("workdir").Trim();
            int dl = 0; int.TryParse(EdText("delay").Trim(), out dl);
            if (dl < 0) dl = 0; if (dl > 3600) dl = 3600;
            bool admin = EdFlag("admin"), min = EdFlag("min"), enable = EdFlag("enable");
            string group = EdText("group").Trim();
            bool shell = _editKind == 5 && EdFlag("shell");
            if (shell) args = "";

            if (name.Length == 0) { ShowMessage(I18n.T("保存失败"), I18n.T("请填写名称"), true); return; }
            if (target.Length == 0) { ShowMessage(I18n.T("保存失败"), I18n.T("请填写目标程序"), true); return; }

            CaptureExtra();
            var spec = new Dialogs.EditSpec();
            spec.Kind = _editKind;
            spec.Name = name; spec.Target = target; spec.Args = args; spec.WorkDir = workdir;
            spec.Delay = dl; spec.Admin = admin; spec.Enabled = enable; spec.Minimized = min;
            spec.Shell = shell; spec.AtStartup = _opt.Trigger == "boot";
            spec.Task = _opt;
            spec.Task.Highest = admin;
            if (_editKind == 4) { spec.Task.DelaySeconds = dl; _edBootOn = _opt.Trigger == "boot"; }
            if (_editKind == 2 || _editKind == 3) { spec.Icon = _iconVal; spec.WindowStyle = _winStyleVal; }
            if (_editKind == 5)
            {
                spec.Hidden = _opt.Hidden;
                spec.Network = _opt.Network;
                spec.RetryCount = _opt.RestartMinutes > 0 ? _opt.RestartCount : 0;
                spec.RetrySeconds = _retrySeconds;
                spec.DelayMode = _editDelayMode;
                spec.CpuBelow = _editCpuBelow;
                spec.MemAbove = _editMemAbove;
            }
            try
            {
                if (_editEntry != null) Dialogs.ApplyEdit(_editEntry, spec);
                else Dialogs.ApplyCreate(spec);
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "保存启动项");
                ShowMessage(I18n.T("保存失败"), ex.Message, true);
                return;
            }

            // 分组存在 entries.json：编辑就地写，新建等扫描认领
            if (_editEntry != null)
            {
                EntryMeta.Save(_editEntry.Id, _editEntry.Note, _editEntry.Tag, _editEntry.Locked, group);
                _editEntry.Group = group;
            }
            else if (group.Length > 0) { _pendingGroup = group; _pendingName = name; _pendingKind = _editKind; }

            AppPaths.Log((_editEntry == null ? "添加启动项 " : "修改启动项 ") + name
                + " · " + KindName(_editKind) + " · " + target + (args.Length > 0 ? " " + args : ""));
            SetStatus(I18n.T(_editEntry == null ? "已创建启动项" : "已保存修改") + " · " + name);
            ShowPage(0);
            Reload();
        }

        static string KindName(int kind)
        {
            switch (kind)
            {
                case 0: return "注册表 · 当前用户";
                case 1: return "注册表 · 所有用户";
                case 2: return "启动文件夹 · 当前用户";
                case 3: return "启动文件夹 · 所有用户";
                case 4: return "任务计划";
                default: return "软件托管";
            }
        }

        bool _edBootOn;

        // ================= 详情页 =================
        StartupEntry _detailEntry;

        void InitDetailsPage()
        {
            var back = Find<Button>("BtnDetailBack");
            if (back != null) back.Click += (s, e) => ShowPage(0);
            var close = Find<Button>("BtnDetailClose");
            if (close != null) close.Click += (s, e) => ShowPage(0);
            var run = Find<Button>("BtnDetailRun");
            if (run != null) run.Click += (s, e) => { if (_detailEntry != null && _detailEntry.CmdRun != null) _detailEntry.CmdRun.Execute(null); };
            var loc = Find<Button>("BtnDetailLocate");
            if (loc != null) loc.Click += (s, e) => { if (_detailEntry != null) Locate(_detailEntry); };
            var edit = Find<Button>("BtnDetailEdit");
            if (edit != null) edit.Click += (s, e) => { if (_detailEntry != null) ShowEditorPage(_detailEntry); };
            var del = Find<Button>("BtnDetailDelete");
            if (del != null) del.Click += (s, e) =>
            {
                if (_detailEntry == null) return;
                var ent = _detailEntry;
                Delete(ent, delegate { ShowPage(0); });
            };
        }

        public void ShowDetailsPage(StartupEntry e)
        {
            if (e == null) return;
            _detailEntry = e;
            var title = Find<TextBlock>("DetailTitle");
            if (title != null) title.Text = e.Name;
            var sub = Find<TextBlock>("DetailSub");
            if (sub != null) sub.Text = e.KindText + " · " + ScopeText(e.Scope) + " · " + e.StateText;

            // 服务不提供「立即运行 / 编辑 / 删除」：这里同步按钮可用性，
            // 与 WireCommands 里 CmdRun / CmdDelete 的 CanExecute 保持一致。
            bool svc = e.Kind == SourceKind.Service;
            var runBtn = Find<Button>("BtnDetailRun");
            if (runBtn != null) runBtn.IsEnabled = !svc;
            var editBtn = Find<Button>("BtnDetailEdit");
            if (editBtn != null) editBtn.IsEnabled = !svc;
            var delBtn = Find<Button>("BtnDetailDelete");
            if (delBtn != null) delBtn.IsEnabled = !svc;

            var body = Find<StackPanel>("DetailBody");
            if (body != null)
            {
                body.Children.Clear();

                var head = new StackPanel();
                head.Children.Add(CardTitle("基本信息"));
                head.Children.Add(DetailRow("名称", e.Name));
                head.Children.Add(DetailRow("类型", e.KindText));
                head.Children.Add(DetailRow("作用域", ScopeText(e.Scope)));
                head.Children.Add(DetailRow("状态", e.StateText + (e.Disabled ? "" : " · " + I18n.T("参与开机启动"))));
                head.Children.Add(DetailRow("命令", e.Command));
                // 命令行里包着脚本时说明一句：真正跑的是解释器，不是命令行第一个 exe
                if (!string.IsNullOrEmpty(e.LaunchLine)) head.Children.Add(DetailRow("启动方式", e.LaunchLine));
                head.Children.Add(DetailRow("位置", string.IsNullOrEmpty(e.Location) ? e.ItemPath : e.Location));
                if (svc)
                {
                    head.Children.Add(DetailRow("服务名称", e.ItemPath));
                    head.Children.Add(DetailRow("启动类型", e.Service == null ? "—" : e.Service.StartupTypeText));
                    head.Children.Add(DetailRow("运行状态", e.Service == null ? "—" : e.Service.StateText));
                    head.Children.Add(DetailRow("保护原因", e.Locked
                        ? I18n.T("关键系统服务已锁定，无法停用")
                        : I18n.T("可在列表中逐项调整启动类型")));
                }
                body.Children.Add(Card(head));
                // 服务专属信息卡：描述、进程、账户、宿主 DLL、依赖、触发器、恢复策略与反向依赖
                if (svc && e.Service != null) body.Children.Add(ServiceCard(e));

                var file = new StackPanel();
                file.Children.Add(CardTitle("程序信息"));
                file.Children.Add(DetailRow("路径", e.FilePath));
                file.Children.Add(DetailRow("发布者", e.PublisherText));
                file.Children.Add(DetailRow("签名", I18n.T(e.Signed ? "已签名，来源可校验" : "未签名或无法校验")));
                file.Children.Add(DetailRow("文件大小", e.SizeText));
                file.Children.Add(DetailRow("修改时间", e.TimeText));
                if (e.Kind == SourceKind.Hosted)
                {
                    var hi = HostedSource.Get(e.ItemPath);
                    string mode;
                    if (hi == null || hi.DelayMode == 0) mode = e.Delay + " " + I18n.T("秒");
                    else if (hi.DelayMode == 1) mode = I18n.T("CPU 低于阈值") + " " + HostedSource.ThresholdCpu(hi) + "%";
                    else mode = I18n.T("可用内存高于阈值") + " " + HostedSource.ThresholdMem(hi) + " MB";
                    file.Children.Add(DetailRow("延迟", mode));
                }
                body.Children.Add(Card(file));

                body.Children.Add(MetaCard(e));
                if (e.Kind == SourceKind.Registry || e.Kind == SourceKind.Folder) body.Children.Add(ConvertCard(e));
                body.Children.Add(ActionsCard(e));

                if (!string.IsNullOrEmpty(e.RiskNote) && e.RiskLevel != "none")
                {
                    var risk = new StackPanel();
                    risk.Children.Add(CardTitle("风险提示"));
                    var tb = new TextBlock
                    {
                        Text = e.RiskNote,
                        FontSize = 12,
                        Foreground = e.RiskLevel == "high" ? Theme.RiskHigh : e.RiskLevel == "medium" ? Theme.RiskMed : Theme.TextSub,
                        TextWrapping = TextWrapping.Wrap,
                        LineHeight = 20
                    };
                    risk.Children.Add(tb);
                    body.Children.Add(Card(risk));
                }
            }

            ShowPage(5);
            var page = Find<Grid>("PageDetails");
            if (page != null) { page.Visibility = Visibility.Visible; AnimateIn(page); }
        }

        /// <summary>服务的配置与运行时全貌；反向依赖用本次扫描缓存的快照，不再遍历注册表。</summary>
        UIElement ServiceCard(StartupEntry e)
        {
            var d = e.Service;
            var sp = new StackPanel();
            sp.Children.Add(CardTitle("服务信息"));
            sp.Children.Add(DetailRow("描述", d.Description));
            sp.Children.Add(DetailRow("进程 ID", d.PidText));
            sp.Children.Add(DetailRow("登录账户", d.AccountText));
            sp.Children.Add(DetailRow("宿主 DLL", d.DllText));
            sp.Children.Add(DetailRow("依赖服务", d.DependsText));
            sp.Children.Add(DetailRow("依赖服务组", d.GroupsText));
            sp.Children.Add(DetailRow("触发启动", d.TriggerText));
            sp.Children.Add(DetailRow("失败恢复", d.FailureText));
            string[] rev = ServiceInfo.ReverseDepends(e.ItemPath, ServiceSource.LastSnapshot);
            sp.Children.Add(DetailRow("受影响服务", rev.Length == 0 ? "—" : string.Join("、", rev)));

            // 自动启动的服务可以单独改「延迟自动启动」，走的仍是 svc.start 白名单写入
            if (d.StartType == 2 && !e.Locked)
            {
                var box = Switch();
                box.IsChecked = d.Delayed;
                box.Click += (s2, e2) =>
                {
                    bool on = box.IsChecked == true;
                    if (on == d.Delayed) return;
                    if (!NeedAdmin(e, I18n.T("延迟自动启动开关"))) { box.IsChecked = !on; return; }
                    if (ServiceSource.SetDelayed(e, on))
                    {
                        d.Delayed = on;
                        e.Service = d;
                        SetStatus(I18n.T("延迟自动启动开关") + " · " + I18n.T(on ? "已启用" : "已禁用"));
                        ApplyFilter();
                        ShowDetailsPage(e);
                    }
                    else
                    {
                        box.IsChecked = !on;
                        ShowMessage(I18n.T("操作失败"), I18n.T("延迟启动设置失败"), true);
                    }
                };
                sp.Children.Add(ToggleRow("延迟自动启动开关",
                    "自动启动的服务可延后启动，减轻开机争抢资源", box, true));
            }

            // 运行态控制：关键服务锁定，停止/重启前二次确认并列出反向依赖
            if (!e.Locked)
            {
                sp.Children.Add(CardTitle("服务控制"));
                var wrap = new WrapPanel();
                var btns = new Button[]
                {
                    SmallButton("启动服务", delegate { ControlSvc(e, "start"); }, false),
                    SmallButton("停止服务", delegate { ControlSvc(e, "stop"); }, false),
                    SmallButton("重启服务", delegate { ControlSvc(e, "restart"); }, false)
                };
                foreach (var b in btns) { b.Margin = new Thickness(0, 0, 8, 8); wrap.Children.Add(b); }
                sp.Children.Add(wrap);
            }
            return Card(sp);
        }

        /// <summary>启动 / 停止 / 重启当前运行实例；不改启动类型、不删服务，停止前列出反向依赖。</summary>
        void ControlSvc(StartupEntry e, string action)
        {
            if (e == null || e.Busy || e.Kind != SourceKind.Service) return;
            if (e.Locked)
            {
                ShowMessage(I18n.T("关键系统服务已锁定"), I18n.T("关键系统服务已锁定，无法停用"), false);
                return;
            }
            bool stopping = action != "start";
            string title = I18n.T(stopping ? "停止服务前的确认" : "启动服务");
            string warn = title + "\n\n" + e.Name + "\n\n";
            if (stopping)
            {
                string[] rev = ServiceInfo.ReverseDepends(e.ItemPath, ServiceSource.LastSnapshot);
                if (rev.Length > 0)
                    warn += I18n.T("以下服务依赖它，停止后可能一并受影响") + "：\n"
                          + string.Join("、", rev) + "\n\n";
                warn += I18n.T("这只会停止当前运行的实例，不改启动类型，也不删除服务；下次开机仍按原配置启动。");
            }
            else warn += I18n.T("启动服务不会改变开机启动类型。");
            if (!Confirm(title, warn)) return;
            if (!NeedAdmin(e, I18n.T("服务控制"))) return;
            e.Busy = true;
            SetStatus(I18n.T("服务控制") + " · " + e.Name + "…");
            Task.Run(() =>
            {
                string err;
                bool ok = ServiceControl.Request(action, e.ItemPath, out err);
                Ui(() =>
                {
                    e.Busy = false;
                    if (!ok)
                    {
                        SetStatus(I18n.T("服务控制失败"));
                        ShowMessage(I18n.T("服务控制失败"),
                            string.IsNullOrEmpty(err) ? I18n.T("服务控制失败") : err, true);
                        return;
                    }
                    // 重新读一次 SCM 状态，刷新详情与列表副标题；LastSnapshot 保持不变（只影响反向依赖提示的旧快照）
                    var map = ServiceInfo.Snapshot();
                    ServiceDetail nd;
                    if (map.TryGetValue(e.ItemPath, out nd)) e.Service = nd;
                    SetStatus(I18n.T("服务操作已完成") + " · " + (e.Service == null ? "" : e.Service.StateText));
                    ApplyFilter();
                    ShowDetailsPage(e);
                });
            });
        }

        /// <summary>右键菜单去掉以后，管理员运行/复制/哈希/导出/属性这些零散动作集中放到详情页，一处就能找齐。</summary>
        UIElement ActionsCard(StartupEntry e)
        {
            var sp = new StackPanel();
            sp.Children.Add(CardTitle("更多操作"));
            var wrap = new WrapPanel();
            var items = new List<Button>();
            // 服务的可执行文件由服务控制管理器拉起，手工 runas 一个 ImagePath 并不等于启动服务，
            // 反而可能绕过服务配置，因此不提供「以管理员身份运行」。
            if (e.Kind != SourceKind.Service)
                items.Add(SmallButton("以管理员身份运行", delegate { RunAs(e); }, false));
            items.Add(SmallButton("复制命令", delegate { Copy(e.Command); }, false));
            items.Add(SmallButton("复制文件路径", delegate { Copy(string.IsNullOrEmpty(e.FilePath) ? e.ItemPath : e.FilePath); }, false));
            items.Add(SmallButton("计算文件哈希", delegate { HashFile(e); }, false));
            items.Add(SmallButton("导出备份", delegate { ExportEntry(e); }, false));
            items.Add(SmallButton("文件属性", delegate { ShowProps(e); }, false));
            foreach (var b in items) { b.Margin = new Thickness(0, 0, 8, 8); wrap.Children.Add(b); }
            sp.Children.Add(wrap);
            return Card(sp);
        }

        string ScopeText(string scope)
        {
            if (scope == "系统") return I18n.T("所有用户");
            if (scope == "用户") return I18n.T("当前用户");
            return scope;
        }

        UIElement DetailRow(string label, string value)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(new TextBlock { Text = I18n.T(label), FontSize = 11.5, Foreground = Theme.TextMuted, Margin = new Thickness(0, 0, 10, 0) });
            var v = new TextBlock
            {
                Text = string.IsNullOrEmpty(value) ? "—" : value,
                FontSize = 12,
                Foreground = Theme.TextMain,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(v, 1);
            g.Children.Add(v);
            return g;
        }

        /// <summary>详情页的「自定义属性」：备注、标签、保护锁，存在 entries.json，不动注册表与任务。</summary>
        UIElement MetaCard(StartupEntry e)
        {
            var card = new StackPanel();
            card.Children.Add(CardTitle("自定义属性"));
            var note = Field(e.Note, true);
            note.MinWidth = 420;
            card.Children.Add(FieldBlock("备注", note, "只给自己看；不会写进注册表、计划任务或启动文件夹"));
            var tag = Field(e.Tag, false);
            tag.MinWidth = 200;
            card.Children.Add(FieldBlock("标签", tag, "显示在列表副行，例如 工作、游戏、可关"));
            var grp = Field(e.Group, false);
            grp.MinWidth = 200;
            card.Children.Add(FieldBlock("分组", grp, "列表里单独显示成分组徽章；按组筛选之后可以整组启停"));
            var box = Switch();
            box.IsChecked = e.Locked;
            bool svc = e.Kind == SourceKind.Service;
            // 服务项的锁由关键服务白名单强制，ApplyFilter() 会把 entries.json 的值覆盖回去；
            // 这里禁用开关，避免给用户一个「点了却没生效」的假操作。
            box.IsEnabled = !svc;
            card.Children.Add(ToggleRow("保护这一项", svc
                ? "系统服务的保护状态由启点按关键服务白名单判定，不在这里修改"
                : "上锁后不能在这里启用、禁用或删除，防误操作", box, false));
            card.Children.Add(SmallButton("保存属性", delegate
            {
                string n = (note.Text == null ? "" : note.Text).Trim();
                string t = (tag.Text == null ? "" : tag.Text).Trim();
                string gp = (grp.Text == null ? "" : grp.Text).Trim();
                bool lk = box.IsChecked == true;
                EntryMeta.Save(e.Id, n, t, lk, gp);
                e.Note = n;
                e.Tag = t;
                e.Group = gp;
                e.Locked = lk;
                SetStatus(I18n.T("属性已保存"));
                ApplyFilter();
            }, true));
            return Card(card);
        }

        /// <summary>注册表 / 启动文件夹项没有延迟、管理员运行这些属性，交给托管就能有。</summary>
        UIElement ConvertCard(StartupEntry e)
        {
            var card = new StackPanel();
            card.Children.Add(CardTitle("转换启动方式"));
            card.Children.Add(Hint("注册表与启动文件夹不支持延迟、管理员运行这些附加属性；交给软件托管后就有，命令本身不变。"));
            card.Children.Add(SmallButton("转为软件托管", delegate { ConvertToHosted(e); }, false));
            return Card(card);
        }

        void ConvertToHosted(StartupEntry e)
        {
            string target = !string.IsNullOrEmpty(e.FilePath) && File.Exists(e.FilePath) ? e.FilePath : Cmd.ExtractExe(e.Command);
            if (string.IsNullOrEmpty(target) || !File.Exists(target))
            {
                ShowMessage(I18n.T("转换失败"), I18n.T("这条启动项没有可执行的目标，先手工编辑一次再转换。"), true);
                return;
            }
            if (!Confirm(I18n.T("转为软件托管"), I18n.T("会新建一条托管项并按原命令启动，原来的启动项将被禁用。继续？"))) return;
            string args = Cmd.ExtractArgs(e.Command, target);
            string workdir = e.WorkDir;
            bool admin = e.NeedsAdmin || e.RunAsAdmin;
            SourceKind kind = e.Kind;
            string name = e.Name;
            System.Threading.Tasks.Task.Run(delegate
            {
                string err = null;
                try
                {
                    var it = HostedSource.Add(name, target, args, workdir, 0, admin, false, true);
                    if (it == null) throw new Exception("hosted.json");
                    HostedSource.RegisterSelf();
                    if (kind == SourceKind.Registry) RegistrySource.SetEnabled(e, false);
                    else FolderSource.SetEnabled(e, false);
                }
                catch (Exception ex) { err = ex.Message; AppPaths.Log(ex, "转为软件托管"); }
                Ui(delegate
                {
                    if (err != null) { ShowMessage(I18n.T("转换失败"), err, true); return; }
                    SetStatus(I18n.T("已转为软件托管") + " " + name);
                    StartScan();
                    ShowPage(0);
                });
            });
        }

        // ================= 日志页 =================
        void InitLogPage()
        {
            var rf = Find<Button>("BtnLogRefresh");
            if (rf != null) rf.Click += (s, e) => BuildLogPage();
            var op = Find<Button>("BtnLogOpen");
            if (op != null) op.Click += (s, e) => OpenPath(AppPaths.LogFile);
            var cp = Find<Button>("BtnLogCopy");
            if (cp != null) cp.Click += (s, e) =>
            {
                try { Clipboard.SetText(string.Join(Environment.NewLine, ReadLogLines(2000).ToArray())); SetStatus(I18n.T("日志已复制到剪贴板")); }
                catch (Exception ex) { AppPaths.Log(ex, "复制日志"); }
            };
            var cl = Find<Button>("BtnLogClear");
            if (cl != null) cl.Click += (s, e) =>
            {
                if (!Confirm(I18n.T("清空日志"), I18n.T("确定要清空日志文件吗？"))) return;
                try { if (File.Exists(AppPaths.LogFile)) File.WriteAllText(AppPaths.LogFile, ""); BuildLogPage(); SetStatus(I18n.T("日志已清空")); }
                catch (Exception ex) { ShowMessage(I18n.T("操作失败"), ex.Message, true); }
            };
            var path = Find<TextBlock>("LogPath");
            if (path != null) path.Text = AppPaths.LogFile;

            var follow = Find<Button>("BtnLogFollow");
            if (follow != null)
            {
                UpdateFollowButton();
                follow.Click += (s, e) =>
                {
                    Settings.Current.LogAutoScroll = !Settings.Current.LogAutoScroll;
                    Settings.Current.Save();
                    UpdateFollowButton();
                    BuildLogPage();
                };
            }
        }

        void UpdateFollowButton()
        {
            var b = Find<Button>("BtnLogFollow");
            if (b == null) return;
            bool on = Settings.Current.LogAutoScroll;
            b.Content = on ? I18n.T("跟随最新") : I18n.T("跟随已关");
            b.Opacity = on ? 1.0 : 0.6;
        }

        List<string> ReadLogLines(int max)
        {
            var list = new List<string>();
            try
            {
                if (!File.Exists(AppPaths.LogFile)) return list;
                var lines = File.ReadAllLines(AppPaths.LogFile);
                int start = Math.Max(0, lines.Length - max);
                for (int i = start; i < lines.Length; i++) if (!string.IsNullOrWhiteSpace(lines[i])) list.Add(lines[i]);
            }
            catch (Exception ex) { AppPaths.Log(ex, "读取日志"); }
            return list;
        }

        int _logFilter;              // 0 全部 / 1 命令 / 2 操作 / 3 错误
        string _logQuery = "";
        bool _logWired;

        sealed class LogEntry
        {
            public string Time = "";
            public string Level = "INFO";
            public string Text = "";
            public string Raw = "";
            public int Kind;          // 0 信息 / 1 命令 / 2 操作 / 3 错误
        }

        static LogEntry ParseLog(string raw)
        {
            var e = new LogEntry();
            e.Raw = raw;
            string s = raw;
            if (s.Length > 24 && s[4] == '-' && s[10] == ' ' && s[19] == '.')
            {
                e.Time = s.Substring(11, 12);
                s = s.Substring(24).TrimStart();
            }
            else e.Time = s.Length > 12 ? s.Substring(0, 12) : s;
            if (s.StartsWith("[", StringComparison.Ordinal))
            {
                int close = s.IndexOf(']');
                if (close > 0 && close < 8)
                {
                    e.Level = s.Substring(1, close - 1).Trim();
                    s = s.Substring(close + 1).TrimStart();
                }
            }
            e.Text = s;
            bool err = e.Level.StartsWith("CMDX", StringComparison.Ordinal) || e.Level.StartsWith("ERR", StringComparison.Ordinal)
                || s.IndexOf("失败", StringComparison.Ordinal) >= 0 || s.IndexOf("错误", StringComparison.Ordinal) >= 0
                || s.IndexOf("异常", StringComparison.Ordinal) >= 0 || s.IndexOf("拒绝", StringComparison.Ordinal) >= 0;
            if (err) e.Kind = 3;
            else if (e.Level.StartsWith("CMD", StringComparison.Ordinal)) e.Kind = 1;
            else if (s.IndexOf("启用", StringComparison.Ordinal) >= 0 || s.IndexOf("禁用", StringComparison.Ordinal) >= 0
                || s.IndexOf("删除", StringComparison.Ordinal) >= 0 || s.IndexOf("创建", StringComparison.Ordinal) >= 0
                || s.IndexOf("添加", StringComparison.Ordinal) >= 0 || s.IndexOf("写入", StringComparison.Ordinal) >= 0
                || s.IndexOf("移动", StringComparison.Ordinal) >= 0 || s.IndexOf("恢复", StringComparison.Ordinal) >= 0) e.Kind = 2;
            else e.Kind = 0;
            return e;
        }

        static Brush LogAccent(int kind)
        {
            if (kind == 1) return Theme.Accent2;
            if (kind == 2) return Theme.Success;
            if (kind == 3) return Theme.RiskHigh;
            return Theme.TextMuted;
        }

        /// <summary>控制台里的级别标签：等宽三字母，不随语言变化，方便纵向对齐扫读。</summary>
        static string LogKindText(int kind)
        {
            if (kind == 1) return "CMD";
            if (kind == 2) return "ACT";
            if (kind == 3) return "ERR";
            return "INF";
        }

        void WireLogPage()
        {
            if (_logWired) return;
            _logWired = true;
            var search = Find<TextBox>("LogSearch");
            var hint = Find<TextBlock>("LogSearchHint");
            if (search != null)
            {
                search.TextChanged += (s, e) =>
                {
                    _logQuery = search.Text ?? "";
                    if (hint != null) hint.Visibility = string.IsNullOrEmpty(_logQuery) ? Visibility.Visible : Visibility.Collapsed;
                    BuildLogPage();
                };
            }
            WireLogChip("LogChipAll", 0);
            WireLogChip("LogChipCmd", 1);
            WireLogChip("LogChipOp", 2);
            WireLogChip("LogChipErr", 3);
        }

        void WireLogChip(string name, int kind)
        {
            var rb = Find<RadioButton>(name);
            if (rb != null) rb.Checked += (s, e) => { _logFilter = kind; BuildLogPage(); };
        }

        void BuildLogPage()
        {
            WireLogPage();
            var host = Find<StackPanel>("LogList");
            if (host == null) return;
            host.Children.Clear();
            var lines = ReadLogLines(400);
            var all = new List<LogEntry>();
            for (int i = 0; i < lines.Count; i++) all.Add(ParseLog(lines[i]));   // 旧在上、新在下：打开就停在最新的那几行

            var shown = new List<LogEntry>();
            string q = (_logQuery ?? "").Trim();
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (_logFilter != 0 && e.Kind != _logFilter) continue;
                if (q.Length > 0 && e.Raw.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                shown.Add(e);
            }

            bool filtered = _logFilter != 0 || q.Length > 0;
            var sub = Find<TextBlock>("LogSub");
            if (sub != null) sub.Text = lines.Count == 0
                ? I18n.T("还没有日志。启用、禁用、删除、编辑启动项都会记到这里。")
                : filtered
                    ? string.Format("{0} · {1} {2} / {3} {4} {5}", I18n.T("最近 400 条"), I18n.T("匹配"), shown.Count, I18n.T("共"), lines.Count, I18n.T("条"))
                    : string.Format("{0} · {1} {2} {3}", I18n.T("最近 400 条"), I18n.T("共"), lines.Count, I18n.T("条"));
            var cnt = Find<TextBlock>("LogCount");
            if (cnt != null) cnt.Text = string.Format("{0} {1}", shown.Count, I18n.T("条"));

            if (shown.Count == 0)
            {
                host.Children.Add(new TextBlock
                {
                    Text = "$ " + (lines.Count == 0 ? I18n.T("暂无日志") : I18n.T("没有符合条件的记录")),
                    FontFamily = Theme.FontMono,
                    FontSize = 12,
                    Foreground = Theme.TextMuted,
                    Margin = new Thickness(0, 4, 0, 0)
                });
                return;
            }

            for (int i = 0; i < shown.Count; i++)
            {
                var e = shown[i];
                var accent = LogAccent(e.Kind);
                // 每行一个 TextBlock、内部用 Run 着色：等宽、单行流式换行，不会出现列错位或穿模
                var line = new TextBlock
                {
                    FontFamily = Theme.FontMono,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 2),
                    ToolTip = e.Raw
                };
                line.Inlines.Add(new Run(e.Time + "  ") { Foreground = Theme.TextMuted });
                line.Inlines.Add(new Run(LogKindText(e.Kind) + "  ") { Foreground = accent, FontWeight = FontWeights.SemiBold });
                line.Inlines.Add(new Run(e.Text)
                {
                    Foreground = e.Kind == 3 ? Theme.RiskHigh : e.Kind == 1 ? Theme.TextMain : Theme.TextSub
                });
                // 超长命令行默认只占两行，双击就地展开/收起；单击照旧复制整条
                bool longLine = e.Text != null && e.Text.Length > 160;
                if (longLine)
                {
                    line.MaxHeight = 34;
                    line.TextTrimming = TextTrimming.CharacterEllipsis;
                    line.ToolTip = I18n.T("双击展开或收起这一行") + "\n" + e.Raw;
                }
                if (e.Kind == 1 || longLine)
                {
                    string raw = e.Raw;
                    line.Cursor = Cursors.Hand;
                    line.MouseLeftButtonUp += (s, ev) =>
                    {
                        var mb = ev as MouseButtonEventArgs;
                        if (longLine && mb != null && mb.ClickCount >= 2)
                        {
                            bool open = line.MaxHeight > 0;
                            line.MaxHeight = open ? double.PositiveInfinity : 34;
                            line.TextTrimming = open ? TextTrimming.None : TextTrimming.CharacterEllipsis;
                            ev.Handled = true;
                            return;
                        }
                        if (e.Kind != 1) return;
                        try { Clipboard.SetText(raw); SetStatus(I18n.T("已复制到剪贴板")); }
                        catch { }
                    };
                }
                host.Children.Add(line);
            }

            if (Settings.Current.LogAutoScroll)
            {
                var sv = Find<ScrollViewer>("LogScroll");
                if (sv != null) sv.Dispatcher.BeginInvoke(new Action(() => sv.ScrollToEnd()), System.Windows.Threading.DispatcherPriority.Background);
            }
        }
    }
}
