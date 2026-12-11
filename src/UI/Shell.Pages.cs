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
            input.HorizontalAlignment = HorizontalAlignment.Stretch;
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
            var g = new Grid { Margin = new Thickness(0, 0, 0, last ? 0 : 14) };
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
                    BuildEditorBody();
                    SyncEditorChrome();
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
                var back = SmallButton("更换启动方式", () => { _editStep = 0; BuildEditorBody(); SyncEditorChrome(); }, false);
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
                bd.MouseLeftButtonUp += (s2, e2) => { _editKind = baseKind + idx; BuildEditorBody(); };
                wrap.Children.Add(bd);
            }
            return wrap;
        }

        // ================= 编辑页 =================
        StartupEntry _editEntry;
        int _editKind;
        int _editStep;                 // 0 = 先选启动方式，1 = 填这一类自己的字段
        TextBox _edName, _edTarget, _edArgs, _edWorkdir, _edDelay;
        CheckBox _edAdmin, _edMin, _edEnable, _edBoot, _edShell;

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
                    BuildEditorBody();
                    SyncEditorChrome();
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
            _editEntry = existing;
            _editStep = existing == null ? 0 : 1;   // 新建先选启动方式，编辑直接进字段页
            _edShell = null;
            if (existing == null) _editKind = 0;
            else if (existing.Kind == SourceKind.Registry) _editKind = existing.Scope == "系统" ? 1 : 0;
            else if (existing.Kind == SourceKind.Folder) _editKind = existing.Scope == "系统" ? 3 : 2;
            else if (existing.Kind == SourceKind.Task) _editKind = 4;
            else _editKind = 5;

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

        void BuildEditorBody()
        {
            // 先把已经输入的内容存下来，重建时不丢
            string name = EdText("name"), target = EdText("target"), args = EdText("args"),
                   workdir = EdText("workdir"), delay = EdText("delay");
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
                    shBox.Click += (s2, e2) => BuildEditorBody();
                    more.Children.Add(ToggleRow("按命令行启动（cmd /c）", "把目标当成一整条命令：批处理、管道、环境变量都能用；不再校验文件是否存在", shBox, false));
                }
                _edWorkdir = Field(workdir, false);
                _edWorkdir.MinWidth = 460;
                more.Children.Add(FieldBlock("工作目录", _edWorkdir, "留空则用程序所在目录"));

                if (_editKind == 4)
                {
                    more.Children.Add(FieldLabel("触发时机"));
                    var trig = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
                    var r1 = new RadioButton { Content = I18n.T("登录时"), GroupName = "trig", IsChecked = !boot, Margin = new Thickness(0, 0, 16, 0), Foreground = Theme.TextSub };
                    var r2 = new RadioButton { Content = I18n.T("开机时"), GroupName = "trig", IsChecked = boot, Foreground = Theme.TextSub };
                    _edBootOn = boot;
                    r1.Checked += (s2, e2) => _edBootOn = false;
                    r2.Checked += (s2, e2) => _edBootOn = true;
                    trig.Children.Add(r1); trig.Children.Add(r2);
                    more.Children.Add(trig);
                }

                if (_editKind == 5)
                {
                    _edDelay = Field(delay, true);
                    more.Children.Add(FieldBlock("延迟启动（秒）", _edDelay, "登录后按延迟依次拉起，0 表示立即"));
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
            bool shell = _editKind == 5 && EdFlag("shell");
            if (shell) args = "";

            if (name.Length == 0) { ShowMessage(I18n.T("保存失败"), I18n.T("请填写名称"), true); return; }
            if (target.Length == 0) { ShowMessage(I18n.T("保存失败"), I18n.T("请填写目标程序"), true); return; }

            try
            {
                if (_editEntry != null) Dialogs.ApplyEdit(_editEntry, _editKind, name, target, args, workdir, dl, admin, min, _edBootOn, shell);
                else Dialogs.ApplyCreate(_editKind, name, target, args, workdir, dl, admin, enable, min, _edBootOn, shell);
            }
            catch (Exception ex)
            {
                AppPaths.Log(ex, "保存启动项");
                ShowMessage(I18n.T("保存失败"), ex.Message, true);
                return;
            }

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
                head.Children.Add(DetailRow("位置", string.IsNullOrEmpty(e.Location) ? e.ItemPath : e.Location));
                body.Children.Add(Card(head));

                var file = new StackPanel();
                file.Children.Add(CardTitle("程序信息"));
                file.Children.Add(DetailRow("路径", e.FilePath));
                file.Children.Add(DetailRow("发布者", e.PublisherText));
                file.Children.Add(DetailRow("签名", I18n.T(e.Signed ? "已签名，来源可校验" : "未签名或无法校验")));
                file.Children.Add(DetailRow("文件大小", e.SizeText));
                file.Children.Add(DetailRow("修改时间", e.TimeText));
                if (e.Kind == SourceKind.Hosted) file.Children.Add(DetailRow("延迟", e.Delay + " 秒"));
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

        /// <summary>右键菜单去掉以后，管理员运行/复制/哈希/导出/属性这些零散动作集中放到详情页，一处就能找齐。</summary>
        UIElement ActionsCard(StartupEntry e)
        {
            var sp = new StackPanel();
            sp.Children.Add(CardTitle("更多操作"));
            var wrap = new WrapPanel();
            var items = new Button[]
            {
                SmallButton("以管理员身份运行", delegate { RunAs(e); }, false),
                SmallButton("复制命令", delegate { Copy(e.Command); }, false),
                SmallButton("复制文件路径", delegate { Copy(string.IsNullOrEmpty(e.FilePath) ? e.ItemPath : e.FilePath); }, false),
                SmallButton("计算文件哈希", delegate { HashFile(e); }, false),
                SmallButton("导出备份", delegate { ExportEntry(e); }, false),
                SmallButton("文件属性", delegate { ShowProps(e); }, false)
            };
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
            var box = Switch();
            box.IsChecked = e.Locked;
            card.Children.Add(ToggleRow("保护这一项", "上锁后不能在这里启用、禁用或删除，防误操作", box, false));
            card.Children.Add(SmallButton("保存属性", delegate
            {
                string n = (note.Text == null ? "" : note.Text).Trim();
                string t = (tag.Text == null ? "" : tag.Text).Trim();
                bool lk = box.IsChecked == true;
                EntryMeta.Save(e.Id, n, t, lk);
                e.Note = n;
                e.Tag = t;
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
            for (int i = lines.Count - 1; i >= 0; i--) all.Add(ParseLog(lines[i]));   // 新的在上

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
                if (e.Kind == 1)
                {
                    string raw = e.Raw;
                    line.Cursor = Cursors.Hand;
                    line.MouseLeftButtonUp += (s, ev) =>
                    {
                        try { Clipboard.SetText(raw); SetStatus(I18n.T("已复制到剪贴板")); }
                        catch { }
                    };
                }
                host.Children.Add(line);
            }

            if (Settings.Current.LogAutoScroll)
            {
                var sv = Find<ScrollViewer>("LogScroll");
                if (sv != null) sv.Dispatcher.BeginInvoke(new Action(() => sv.ScrollToTop()), System.Windows.Threading.DispatcherPriority.Background);
            }
        }
    }
}
