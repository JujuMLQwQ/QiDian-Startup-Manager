using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace QiDian
{
    public static class Dialogs
    {
        static string Hex(Brush b)
        {
            var s = b as SolidColorBrush;
            return s == null ? "#FF2B2B2B" : s.Color.ToString();
        }

        static Style Cached(string key, Func<Style> make)
        {
            var d = _cache;
            Style v;
            if (d.TryGetValue(key, out v)) return v;
            v = make();
            d[key] = v;
            return v;
        }
        static readonly Dictionary<string, Style> _cache = new Dictionary<string, Style>();
        public static void ResetStyles() { _cache.Clear(); }

        /// <summary>已打开的 Dlg 登记列表：Dlg.Show() 的 finally 里注销，主题切换时可逐个刷新画刷。</summary>
        static readonly List<Dlg> _open = new List<Dlg>();

        /// <summary>
        /// 由 Shell.SwapTheme() 在 Theme.Apply() 之后、Dialogs.ResetStyles() 同处调用。
        /// 复用 olds→news 画刷 map：Dlg 是独立 Window，不在 Shell._all 里，仅靠 ResetStyles()
        /// 重解析样式缓存不会更新已打开窗口里持有的旧 Theme.* 引用。
        /// </summary>
        public static void RefreshOpen(Dictionary<Brush, Brush> map)
        {
            if (map == null || map.Count == 0) return;
            Dlg[] snapshot;
            lock (_open) { snapshot = _open.ToArray(); }
            foreach (var d in snapshot)
            {
                try { d.ApplyBrushMap(map); }
                catch (Exception ex) { AppPaths.Log(ex, "弹窗主题刷新"); }
            }
        }

        static readonly DependencyProperty[] BrushProps = new DependencyProperty[]
        {
            Control.BackgroundProperty, Control.ForegroundProperty, Control.BorderBrushProperty,
            TextBlock.BackgroundProperty, TextBlock.ForegroundProperty,
            Panel.BackgroundProperty, Border.BackgroundProperty, Border.BorderBrushProperty,
            Shape.FillProperty, Shape.StrokeProperty
        };

        /// <summary>只替换本窗口视觉树里本地持有的旧画刷引用，不碰几何 / Effect / ScrollViewer。</summary>
        static void Retint(DependencyObject node, Dictionary<Brush, Brush> map)
        {
            if (node == null || !(node is Visual || node is System.Windows.Media.Media3D.Visual3D)) return;
            int n = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < n; i++) Retint(VisualTreeHelper.GetChild(node, i), map);
            foreach (var dp in BrushProps)
            {
                object v = node.ReadLocalValue(dp);
                if (v == DependencyProperty.UnsetValue) continue;
                var br = v as SolidColorBrush;
                if (br == null) continue;
                Brush nb;
                if (!map.TryGetValue(br, out nb)) continue;
                try { node.SetValue(dp, nb); } catch { }
            }
        }

        static Style BtnStyle(string bg, string fg, string bd, string padding)
        {
            string key = "b|" + bg + fg + bd + padding;
            return Cached(key, () =>
            {
                string x = @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
<Setter Property='Background' Value='" + bg + @"'/><Setter Property='Foreground' Value='" + fg + @"'/>
<Setter Property='FontSize' Value='13'/><Setter Property='Padding' Value='" + padding + @"'/><Setter Property='Cursor' Value='Hand'/>
<Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
<Border x:Name='bd' Background='{TemplateBinding Background}' CornerRadius='8' BorderBrush='" + bd + @"' BorderThickness='1' Padding='{TemplateBinding Padding}'>
<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
<ControlTemplate.Triggers>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.86'/></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.66'/></Trigger>
<Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Opacity' Value='0.4'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='" + Hex(Theme.Accent) + @"'/><Setter TargetName='bd' Property='BorderThickness' Value='1.5'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";
                return (Style)XamlReader.Parse(x);
            });
        }

        static Style InputStyle()
        {
            return Cached("input", () =>
            {
                string x = @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
<Setter Property='Background' Value='" + Hex(Theme.Card) + @"'/><Setter Property='Foreground' Value='" + Hex(Theme.TextMain) + @"'/>
<Setter Property='CaretBrush' Value='" + Hex(Theme.Accent) + @"'/><Setter Property='BorderThickness' Value='1'/>
<Setter Property='BorderBrush' Value='" + Hex(Theme.Border) + @"'/><Setter Property='Padding' Value='10,4'/><Setter Property='FontSize' Value='12.5'/>
<Setter Property='VerticalContentAlignment' Value='Center'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
<Border x:Name='bd' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8'>
<ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center'/></Border>
<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'>
<Setter TargetName='bd' Property='BorderBrush' Value='" + Hex(Theme.Accent) + @"'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate></Setter.Value></Setter></Style>";
                return (Style)XamlReader.Parse(x);
            });
        }

        /// <summary>
        /// v1.26.2：关闭询问窗勾选框的自绘样式（与 BtnStyle / 主窗口 Switch 同族）。
        /// 16×16 圆角 5 方框 + 勾选标记，颜色全部经 Hex(Theme.*)，切换主题靠 ResetStyles() 重解析。
        /// FocusVisualStyle={x:Null} + 模板内 IsKeyboardFocused 同圆角描边，杜绝系统直角虚线穿模。
        /// </summary>
        static Style CheckStyle()
        {
            return Cached("check", () =>
            {
                string x = @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
<Setter Property='Foreground' Value='" + Hex(Theme.TextSub) + @"'/><Setter Property='FontSize' Value='11.5'/>
<Setter Property='Cursor' Value='Hand'/><Setter Property='VerticalContentAlignment' Value='Center'/>
<Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
<Grid Background='Transparent'>
<Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>
<Border x:Name='box' Grid.Column='0' Width='16' Height='16' CornerRadius='5'
        Background='" + Hex(Theme.Card) + @"' BorderBrush='" + Hex(Theme.Border) + @"' BorderThickness='1'
        VerticalAlignment='Center' HorizontalAlignment='Left'>
<Path x:Name='mark' Data='M 3,8 L 6.5,11.5 L 13,4.5' Stroke='" + Hex(Theme.TextMain) + @"'
      StrokeThickness='1.8' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round'
      Visibility='Collapsed' HorizontalAlignment='Center' VerticalAlignment='Center'/>
</Border>
<ContentPresenter Grid.Column='1' Margin='8,0,0,0' VerticalAlignment='Center'
                  HorizontalAlignment='Left' RecognizesAccessKey='True'/>
</Grid>
<ControlTemplate.Triggers>
<Trigger Property='IsChecked' Value='True'>
<Setter TargetName='box' Property='Background' Value='" + Hex(Theme.Accent) + @"'/>
<Setter TargetName='box' Property='BorderBrush' Value='" + Hex(Theme.Accent) + @"'/>
<Setter TargetName='mark' Property='Visibility' Value='Visible'/>
</Trigger>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='Opacity' Value='0.86'/></Trigger>
<Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'>
<Setter TargetName='box' Property='BorderBrush' Value='" + Hex(Theme.Accent) + @"'/>
<Setter TargetName='box' Property='BorderThickness' Value='1.5'/>
</Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";
                return (Style)XamlReader.Parse(x);
            });
        }

        public static Button Btn(string text, Action click, int kind)
        {
            var b = new Button();
            b.Content = text;
            // 与主窗口的 PrimaryBtn / GhostBtn 保持同一套字号与内边距：主操作 16,8、次要 12,7
            if (kind == 0) b.Style = BtnStyle(Hex(Theme.Accent), "#FFFFFF", Hex(Theme.Accent), "16,8");
            else if (kind == 2) b.Style = BtnStyle(Hex(Theme.CardHover), Hex(Theme.RiskHigh), Hex(Theme.CardHover), "16,8");
            else b.Style = BtnStyle("Transparent", Hex(Theme.TextSub), Hex(Theme.Border), "12,7");
            b.Margin = new Thickness(8, 0, 0, 0);
            if (click != null) b.Click += (s, e) => { try { click(); } catch (Exception ex) { AppPaths.Log(ex, "对话框"); } };
            return b;
        }

        static TextBlock Lbl(string text, double size, Brush fg, bool bold)
        {
            var t = new TextBlock();
            t.Text = text; t.FontSize = size; t.Foreground = fg;
            t.FontFamily = Theme.FontUI;
            if (bold) t.FontWeight = FontWeights.SemiBold;
            t.TextWrapping = TextWrapping.Wrap;
            return t;
        }

        // ================= 窗口骨架 =================
        sealed class Dlg
        {
            public Window W;
            public StackPanel Body;
            public StackPanel Bar;
            public bool Result;
            Border _shadow;   // 外层：只承载圆角投影，不承载内容
            Border _root;     // 内层：圆角背景 + 1px 描边 + 按圆角裁剪的内容

            public Dlg(Window owner, string title, double w, double h, bool footer, bool draggable = true, bool compact = false)
            {
                W = new Window();
                W.WindowStyle = WindowStyle.None;
                W.AllowsTransparency = true;
                W.Background = Brushes.Transparent;
                W.Width = w; W.Height = h;
                double maxH = SystemParameters.WorkArea.Height - 80;
                if (W.Height > maxH) W.Height = maxH;
                W.WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
                if (owner != null) { W.Owner = owner; W.ShowInTaskbar = false; }
                W.FontFamily = Theme.FontUI;
                W.ResizeMode = ResizeMode.NoResize;

                // 011 共用地基：投影挂到独立外层 Border，内层 _root 只做背景 / 描边 / 裁剪。
                // 原先 Effect 直接挂在 _root 上，且带 CornerRadius 的 Border 不裁剪子内容：
                // 浅色高对比下头尾两行的矩形内容会从圆角外露出方角，投影又把整个矩形子树
                // 栅格化成暗边，深色下与背景融合看不出来。9 个 new Dlg(...) 调用点逐字不动。
                _shadow = new Border();
                _shadow.CornerRadius = new CornerRadius(12);
                _shadow.Background = Theme.Panel;
                _shadow.Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.45, Color = Colors.Black };
                W.Content = _shadow;

                _root = new Border();
                _root.CornerRadius = new CornerRadius(12);
                _root.Background = Theme.Panel;
                _root.BorderBrush = Theme.Border;
                _root.BorderThickness = new Thickness(1);
                _root.SizeChanged += (s, e) => UpdateClip();
                _root.Loaded += (s, e) => UpdateClip();
                _shadow.Child = _root;

                var g = new Grid();
                // v1.26.2：compact=true 只有关闭询问窗使用（标题栏 36 / footer 48），其余弹窗逐字保持原值。
                g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(compact ? 36 : 44) });
                g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                if (footer) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(compact ? 48 : 58) });
                _root.Child = g;

                var head = new Grid();
                head.Margin = new Thickness(18, 0, 10, 0);
                var ttl = Lbl(title, 13.5, Theme.TextMain, true);
                ttl.VerticalAlignment = VerticalAlignment.Center;
                head.Children.Add(ttl);
                var x = Btn("✕", () => { W.DialogResult = false; W.Close(); }, 1);
                x.HorizontalAlignment = HorizontalAlignment.Right;
                x.VerticalAlignment = VerticalAlignment.Center;
                x.Padding = new Thickness(8, 2, 8, 2);
                head.Children.Add(x);
                // v1.26.1：关闭询问窗不允许拖动（draggable: false），避免它在任务栏/桌面上被误拖走。
                if (draggable)
                    head.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) { try { W.DragMove(); } catch { } } };
                Grid.SetRow(head, 0);
                g.Children.Add(head);

                var sv = new ScrollViewer();
                sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
                sv.Padding = compact ? new Thickness(16, 0, 16, 0) : new Thickness(18, 0, 26, 0);
                Body = new StackPanel();
                Body.Margin = compact ? new Thickness(0, 0, 0, 6) : new Thickness(0, 2, 6, 10);
                sv.Content = Body;
                Grid.SetRow(sv, 1);
                g.Children.Add(sv);

                if (footer)
                {
                    Bar = new StackPanel();
                    Bar.Orientation = Orientation.Horizontal;
                    Bar.HorizontalAlignment = HorizontalAlignment.Right;
                    Bar.Margin = new Thickness(0, 0, 18, 0);
                    Bar.VerticalAlignment = VerticalAlignment.Center;
                    Grid.SetRow(Bar, 2);
                    g.Children.Add(Bar);
                }
            }

            /// <summary>把内层子内容裁到与 CornerRadius 一致的圆角矩形，杜绝矩形内容从圆角外露出。</summary>
            void UpdateClip()
            {
                double w = _root.ActualWidth, h = _root.ActualHeight;
                if (w <= 0 || h <= 0) return;
                _root.Clip = new RectangleGeometry(new Rect(0, 0, w, h), 12, 12);
            }

            /// <summary>主题切换时只做画刷映射：不碰 CornerRadius / Effect / ScrollViewer / ResizeMode。</summary>
            public void ApplyBrushMap(Dictionary<Brush, Brush> map)
            {
                if (map == null) return;
                var content = W.Content as DependencyObject;
                if (content != null) Retint(content, map);
                UpdateClip();
            }

            public void Gap(double h) { Body.Children.Add(new Border { Height = h }); }

            public TextBlock Section(string s)
            {
                var t = Lbl(s, 11.5, Theme.TextMuted, false);
                t.Margin = new Thickness(2, 10, 0, 6);
                Body.Children.Add(t);
                return t;
            }

            public TextBox Input(string label, string value, string hint)
            {
                if (label != null) Section(label);
                var tb = new TextBox();
                tb.Text = value ?? "";
                tb.Style = InputStyle();
                tb.Height = 36;
                tb.FontSize = 12.5;
                Body.Children.Add(tb);
                return tb;
            }

            public void Note(string text, Brush color)
            {
                var t = Lbl(text, 11, color ?? Theme.TextMuted, false);
                t.Margin = new Thickness(2, 6, 0, 0);
                Body.Children.Add(t);
            }

            public void Add(FrameworkElement e) { Body.Children.Add(e); }

            public bool Show()
            {
                if (Shell.Anim())
                {
                    W.Opacity = 0;
                    var sc = new ScaleTransform(0.96, 0.96);
                    _shadow.RenderTransformOrigin = new Point(0.5, 0.5);
                    _shadow.RenderTransform = sc;
                    W.Loaded += (s, e) =>
                    {
                        var dur = TimeSpan.FromMilliseconds(220);
                        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                        W.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
                        sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, dur) { EasingFunction = ease });
                        sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, dur) { EasingFunction = ease });
                    };
                }
                lock (_open) _open.Add(this);
                try { W.ShowDialog(); }
                finally { lock (_open) _open.Remove(this); }
                return Result;
            }
        }

        // ================= 信息 / 确认 =================
        public static void Info(Window owner, string title, string msg, bool error)
        {
            var d = new Dlg(owner, (error ? "⚠  " : "") + title, 460, 230, true);
            d.Body.Children.Add(Lbl(msg, 12.5, error ? Theme.RiskHigh : Theme.TextSub, false));
            d.Body.Children.Add(new Border { Height = 8 });
            d.Body.Children.Add(Lbl("路径：" + AppPaths.DataDir, 10.5, Theme.TextMuted, false));
            var ok = Btn("好", () => { d.Result = true; d.W.Close(); }, 0);
            d.Bar.Children.Add(ok);
            d.Show();
        }

        public static bool Confirm(Window owner, string title, string msg)
        {
            var d = new Dlg(owner, title, 460, 220, true);
            d.Body.Children.Add(Lbl(msg, 12.5, Theme.TextSub, false));
            d.Body.Children.Add(new Border { Height = 10 });
            var ok = Btn("确定", () => { d.Result = true; d.W.Close(); }, 0);
            var no = Btn(I18n.T("取消"), () => { d.Result = false; d.W.Close(); }, 1);
            d.Bar.Children.Add(no); d.Bar.Children.Add(ok);
            return d.Show();
        }

        /// <summary>v1.26.1 关闭询问窗的三态选择结果；Cancelled 表示点 ✕ 或「取消」，既不退出也不隐藏。</summary>
        public sealed class CloseChoice
        {
            public bool Cancelled;
            public bool KeepTray;
            public bool Remember;
        }

        /// <summary>
        /// 关闭主窗口时询问：彻底退出 / 保留托盘 / 取消，可勾选「记住我的选择」。
        /// 必须传 owner（Dlg 只在 owner != null 时设 ShowInTaskbar=false），否则任务栏会多出一个窗口任务。
        /// 该窗口不挂 DragMove，且沿用 Dlg 的无边框、禁止缩放骨架。
        /// </summary>
        public static CloseChoice AskClose(Window owner)
        {
            var choice = new CloseChoice();
            var d = new Dlg(owner, I18n.T("关闭启点"), 460, 196, true, false, true);
            d.Body.Children.Add(Lbl(I18n.T("彻底退出，还是保留托盘后台运行？"), 12.5, Theme.TextSub, false));
            d.Body.Children.Add(new Border { Height = 8 });
            var remember = new CheckBox();
            remember.Content = I18n.T("记住我的选择，不再每次询问");
            remember.Style = CheckStyle();
            remember.FontFamily = Theme.FontUI;
            remember.FontSize = 11.5;
            remember.VerticalContentAlignment = VerticalAlignment.Center;
            remember.Margin = new Thickness(2, 2, 0, 0);
            d.Add(remember);

            var quit = Btn(I18n.T("彻底退出"), () =>
            {
                choice.KeepTray = false;
                choice.Remember = remember.IsChecked == true;
                d.Result = true;
                d.W.Close();
            }, 0);
            var tray = Btn(I18n.T("保留托盘"), () =>
            {
                choice.KeepTray = true;
                choice.Remember = remember.IsChecked == true;
                d.Result = true;
                d.W.Close();
            }, 1);
            var cancel = Btn(I18n.T("取消"), () =>
            {
                choice.Cancelled = true;
                d.Result = false;
                d.W.Close();
            }, 1);
            d.Bar.Children.Add(cancel);
            d.Bar.Children.Add(tray);
            d.Bar.Children.Add(quit);

            // ✕ 走 Dlg 骨架里的 W.DialogResult = false; W.Close();，Result 仍是 false：
            // 与「取消」同样映射成 Cancelled=true，两套状态在这里收敛为一套。
            bool confirmed = d.Show();
            if (!confirmed)
            {
                choice.Cancelled = true;
                choice.KeepTray = false;
                choice.Remember = false;
            }
            return choice;
        }

        /// <summary>
        /// 关闭服务保护时的警告 + 七语文字验证。严格逐字匹配（Ordinal）、禁止粘贴；
        /// 只有输入与当前界面语言的短语完全一致才返回 true，否则窗口不关闭。
        /// </summary>
        public static bool VerifyProtection(Window owner)
        {
            var d = new Dlg(owner, I18n.T("关闭服务保护"), 500, 400, true);
            var head = Lbl(I18n.T("关闭保护前请确认"), 13.5, Theme.RiskHigh, true);
            d.Body.Children.Add(head);
            d.Gap(10);
            d.Body.Children.Add(Lbl(I18n.T("关闭后，可停用、停止、重启任意系统服务，把启动类型设为禁用，并让系统服务参与批量操作。误操作可能导致网络、登录、防火墙、Defender 或系统更新失效，且本程序无法自动恢复。"), 12, Theme.TextSub, false));
            d.Gap(16);
            d.Section(I18n.T("请输入下方文字以确认"));
            var phrase = Lbl(I18n.ProtectionPhrase(), 14, Theme.Accent, true);
            phrase.Margin = new Thickness(2, 2, 0, 8);
            d.Body.Children.Add(phrase);
            var tb = d.Input(null, "", "");
            // 必须手动逐字输入：同时挡住 Ctrl+V / Shift+Insert 与路由的 Paste 命令
            DataObject.AddPastingHandler(tb, (s, e) => { e.CancelCommand(); });
            tb.PreviewKeyDown += (s, e) =>
            {
                if ((e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control) ||
                    (e.Key == Key.Insert && (Keyboard.Modifiers & ModifierKeys.Shift) != 0))
                    e.Handled = true;
            };
            var hint = Lbl("", 11, Theme.RiskHigh, false);
            d.Add(hint);
            var ok = Btn(I18n.T("确定"), () =>
            {
                if (string.Equals(tb.Text, I18n.ProtectionPhrase(), StringComparison.Ordinal))
                { d.Result = true; d.W.Close(); }
                else hint.Text = I18n.T("输入不匹配，服务保护保持开启");
            }, 0);
            var no = Btn(I18n.T("取消"), () => { d.Result = false; d.W.Close(); }, 1);
            d.Bar.Children.Add(no); d.Bar.Children.Add(ok);
            return d.Show();
        }

        /// <summary>批量扩展动作的选择结果。0 取消 / 1 分组 / 2 标签 / 3 上锁 / 4 解锁 / 5 复制命令 / 6 导出清单。</summary>
        public sealed class BatchAction
        {
            public int Mode;
            public string Value = "";
        }

        /// <summary>批量条上的「批量操作」对话框：只收集动作与参数，实际写入由 Shell 完成。</summary>
        public static BatchAction ShowBatchActions(Window owner, int count)
        {
            var d = new Dlg(owner, I18n.T("批量操作"), 470, 420, true);
            d.Body.Children.Add(Lbl(I18n.T("已选") + " " + count + " " + I18n.T("项"), 12, Theme.TextSub, false));
            d.Gap(4);
            d.Section(I18n.T("选择操作"));
            string[] labels = {
                I18n.T("设置分组"), I18n.T("设置标签"), I18n.T("上锁"), I18n.T("解锁"),
                I18n.T("复制选中项命令"), I18n.T("导出选中项清单") };
            var radios = new RadioButton[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                var rb = new RadioButton();
                rb.GroupName = "batchact";
                rb.Content = labels[i];
                rb.Foreground = Theme.TextSub;
                rb.FontSize = 12.5;
                rb.FontFamily = Theme.FontUI;
                rb.Margin = new Thickness(2, 5, 0, 5);
                rb.IsChecked = i == 0;
                d.Add(rb);
                radios[i] = rb;
            }
            var val = d.Input(I18n.T("分组或标签名"), "", "");
            var hint = Lbl(I18n.T("留空表示清除"), 11, Theme.TextMuted, false);
            hint.Margin = new Thickness(2, 4, 0, 0);
            d.Add(hint);
            var act = new BatchAction();
            var bOk = Btn(I18n.T("确定"), () =>
            {
                int mode = 0;
                for (int i = 0; i < radios.Length; i++) if (radios[i].IsChecked == true) { mode = i + 1; break; }
                act.Mode = mode;
                act.Value = (val.Text ?? "").Trim();
                d.Result = true; d.W.Close();
            }, 0);
            var bNo = Btn(I18n.T("取消"), () => { d.Result = false; d.W.Close(); }, 1);
            d.Bar.Children.Add(bNo); d.Bar.Children.Add(bOk);
            if (!d.Show()) return null;
            return act.Mode == 0 ? null : act;
        }

        // ================= 详情 =================
        public static void ShowDetails(Window owner, StartupEntry e)
        {
            var d = new Dlg(owner, "详情 · " + e.Name, 580, 640, true);
            Row(d, I18n.T("名称"), e.Name);
            Row(d, "来源", e.KindText + "（" + e.Scope + "）");
            Row(d, "位置", e.Location);
            Row(d, "命令", e.Command);
            if (!string.IsNullOrEmpty(e.Args)) Row(d, "参数", e.Args);
            if (!string.IsNullOrEmpty(e.WorkDir)) Row(d, "工作目录", e.WorkDir);
            if (!string.IsNullOrEmpty(e.TaskTrigger)) Row(d, "触发方式", e.TaskTrigger);
            Row(d, "状态", e.StateText);
            if (e.Delay > 0) Row(d, "延迟", e.Delay + " 秒");
            Row(d, "需要管理员", e.NeedsAdmin || e.RunAsAdmin ? "是" : "否");
            d.Gap(6);
            if (!string.IsNullOrEmpty(e.FilePath))
            {
                Row(d, "目标文件", e.FilePath);
                Row(d, "文件大小", e.SizeText);
                Row(d, "修改时间", e.TimeText);
                Row(d, "发布者", e.PublisherText);
                Row(d, "数字签名", e.Signed ? "有效" : "无 / 无效");
                if (!string.IsNullOrEmpty(e.RiskNote)) Row(d, "风险", e.RiskNote);
            }
            var btn = Btn("关闭", () => { d.Result = true; d.W.Close(); }, 0);
            d.Bar.Children.Add(btn);
            d.Show();
        }

        static void Row(Dlg d, string k, string v)
        {
            var g = new Grid();
            g.Margin = new Thickness(0, 0, 0, 8);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var a = Lbl(k, 11.5, Theme.TextMuted, false);
            a.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(a, 0); g.Children.Add(a);
            var b = Lbl(v ?? "", 12, Theme.TextMain, false);
            Grid.SetColumn(b, 1); g.Children.Add(b);
            d.Add(g);
        }

        // ================= 开关 =================
        public class Toggle
        {
            public bool Value;
            public Border Track;
            public Ellipse Knob;
            public FrameworkElement UI;
            public Action Changed;
            public void Apply()
            {
                Track.Background = Value ? Theme.Accent : Theme.CardHover;
                Knob.HorizontalAlignment = Value ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                Knob.Margin = new Thickness(3);
            }
        }

        static Toggle MakeToggle(string label, string hint, bool value, Action changed)
        {
            var t = new Toggle();
            t.Value = value;
            t.Changed = changed;

            var g = new Grid();
            g.Margin = new Thickness(0, 0, 0, 6);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(Lbl(label, 12.5, Theme.TextMain, false));
            if (!string.IsNullOrEmpty(hint)) sp.Children.Add(Lbl(hint, 10.5, Theme.TextMuted, false));
            Grid.SetColumn(sp, 0); g.Children.Add(sp);

            var track = new Border();
            track.Width = 40; track.Height = 22; track.CornerRadius = new CornerRadius(11);
            track.Background = Theme.CardHover;
            track.Cursor = Cursors.Hand;
            var knob = new Ellipse();
            knob.Width = 16; knob.Height = 16;
            knob.Fill = Brushes.White;
            knob.Margin = new Thickness(3);
            track.Child = knob;
            Grid.SetColumn(track, 1); g.Children.Add(track);

            t.Track = track; t.Knob = knob; t.UI = g;
            t.Apply();
            track.MouseLeftButtonUp += (s, e) =>
            {
                t.Value = !t.Value;
                t.Apply();
                if (t.Changed != null) t.Changed();
            };
            return t;
        }

        // ================= 新增 / 编辑 =================
        public static void ShowEditor(Window owner, StartupEntry existing, Action onSaved)
        {
            bool isEdit = existing != null;
            bool hostedEdit = isEdit && existing.Kind == SourceKind.Hosted;
            bool fixedKind = isEdit;

            var d = new Dlg(owner, isEdit ? I18n.T("编辑启动项") + " · " + existing.Name : I18n.T("添加启动项"), 600, 690, true);

            int kind = 0;   // 0 注册表-用户 1 注册表-系统 2 文件夹-用户 3 文件夹-系统 4 任务计划 5 托管
            if (isEdit)
            {
                if (existing.Kind == SourceKind.Registry) kind = existing.Scope == "系统" ? 1 : 0;
                else if (existing.Kind == SourceKind.Folder) kind = existing.Scope == "系统" ? 3 : 2;
                else if (existing.Kind == SourceKind.Task) kind = 4;
                else kind = 5;
            }

            d.Section(I18n.T("启动方式"));
            var kinds = new[] { I18n.T("注册表 · 当前用户"), I18n.T("注册表 · 所有用户"), I18n.T("启动文件夹 · 当前用户"), I18n.T("启动文件夹 · 所有用户"), I18n.T("任务计划 · 登录时"), I18n.T("起点托管（启点）") };
            var wrap = new WrapPanel();
            var chips = new List<Border>();
            Action sync = null;
            for (int i = 0; i < kinds.Length; i++)
            {
                int idx = i;
                var bd = new Border();
                bd.CornerRadius = new CornerRadius(14);
                bd.Padding = new Thickness(12, 6, 12, 6);
                bd.Margin = new Thickness(0, 0, 8, 8);
                bd.BorderThickness = new Thickness(1);
                var tb = Lbl(kinds[i], 11.5, Theme.TextSub, false);
                bd.Child = tb;
                bool can = !fixedKind || idx == kind;
                bd.Cursor = can ? Cursors.Hand : Cursors.Arrow;
                bd.Opacity = can ? 1.0 : 0.35;
                if (can)
                {
                    bd.MouseLeftButtonUp += (s, e) => { kind = idx; if (sync != null) sync(); };
                }
                chips.Add(bd);
                wrap.Children.Add(bd);
            }
            sync = () =>
            {
                for (int i = 0; i < chips.Count; i++)
                {
                    bool on = i == kind;
                    chips[i].Background = on ? Theme.Accent : Brushes.Transparent;
                    chips[i].BorderBrush = on ? Theme.Accent : Theme.Border;
                    ((TextBlock)chips[i].Child).Foreground = on ? Brushes.White : Theme.TextSub;
                }
            };
            sync();
            d.Add(wrap);

            var name = d.Input(I18n.T("名称"), isEdit ? existing.Name : "", "");
            var target = d.Input(I18n.T("目标程序"), isEdit ? (existing.Kind == SourceKind.Task || existing.Kind == SourceKind.Hosted ? Cmd.ExtractExe(existing.Command) : Cmd.ExtractExe(existing.Command)) : "", "");
            var browse = new StackPanel();
            browse.Orientation = Orientation.Horizontal;
            browse.Margin = new Thickness(0, 6, 0, 0);
            var b1 = Btn(I18n.T("选择程序…"), () =>
            {
                var ofd = new System.Windows.Forms.OpenFileDialog();
                ofd.Filter = "程序 (*.exe;*.bat;*.cmd;*.lnk)|*.exe;*.bat;*.cmd;*.lnk|所有文件 (*.*)|*.*";
                if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    target.Text = ofd.FileName;
                    if (string.IsNullOrWhiteSpace(name.Text)) name.Text = System.IO.Path.GetFileNameWithoutExtension(ofd.FileName);
                }
            }, 1);
            b1.Margin = new Thickness(0);
            browse.Children.Add(b1);
            d.Add(browse);

            var args = d.Input(I18n.T("启动参数"), isEdit ? Cmd.ExtractArgs(existing.Command, Cmd.ExtractExe(existing.Command)) : "", "");
            var workdir = d.Input(I18n.T("工作目录（可留空）"), isEdit ? existing.WorkDir : "", "");
            var delay = d.Input(I18n.T("延迟启动（秒，0 表示立即）"), isEdit ? existing.Delay.ToString() : "0", "");

            d.Section(I18n.T("选项"));
            var togAdmin = MakeToggle(I18n.T("以管理员身份运行"), I18n.T("需要 UAC 提权，任务计划会写入最高权限"), isEdit && (existing.RunAsAdmin || existing.NeedsAdmin), null);
            var togEnable = MakeToggle(I18n.T("立即启用"), hostedEdit ? I18n.T("关闭后仍保留在托管列表中") : I18n.T("创建后写入系统启动项"), !isEdit || !existing.Disabled, null);
            d.Add(togAdmin.UI);
            d.Add(togEnable.UI);
            if (kind == 5 || hostedEdit)
            {
                var togMin = MakeToggle(I18n.T("最小化启动"), I18n.T("托管进程以最小化窗口方式拉起程序"), false, null);
                d.Add(togMin.UI);
            }

            d.Note("提示：写入「所有用户」位置或任务计划需要管理员权限。", Theme.TextMuted);
            d.Gap(6);

            var save = Btn(isEdit ? I18n.T("保存修改") : I18n.T("创建启动项"), () =>
            {
                string err = null;
                try
                {
                    string nm = (name.Text ?? "").Trim();
                    string tgt = (target.Text ?? "").Trim().Trim('"');
                    string ar = (args.Text ?? "").Trim();
                    string wd = (workdir.Text ?? "").Trim();
                    int dl = 0; int.TryParse((delay.Text ?? "0").Trim(), out dl);
                    if (dl < 0) dl = 0;
                    if (dl > 3600) dl = 3600;
                    if (nm.Length == 0) throw new Exception("请填写名称");
                    if (tgt.Length == 0) throw new Exception("请填写目标程序");

                    if (isEdit) ApplyEdit(existing, kind, nm, tgt, ar, wd, dl, togAdmin.Value);
                    else ApplyCreate(kind, nm, tgt, ar, wd, dl, togAdmin.Value, togEnable.Value);
                }
                catch (Exception ex) { err = ex.Message; AppPaths.Log(ex, "保存启动项"); }
                if (err != null) { Info(d.W, "保存失败", err, true); return; }
                d.Result = true;
                d.W.Close();
                if (onSaved != null) onSaved();
            }, 0);
            var cancel = Btn(I18n.T("取消"), () => { d.Result = false; d.W.Close(); }, 1);
            d.Bar.Children.Add(cancel);
            d.Bar.Children.Add(save);

            d.W.ShowDialog();
        }

        /// <summary>保存启动项时要写进系统的一组属性。默认值就是最简形态，只有用到的字段才需要赋值。</summary>
        public class EditSpec
        {
            public int Kind;
            public string Name = "";
            public string Target = "";
            public string Args = "";
            public string WorkDir = "";
            public int Delay;
            public bool Admin;
            public bool Enabled = true;
            public bool Minimized;
            public bool AtStartup;
            public bool Shell;
            public bool Hidden;                 // 托管：完全隐藏窗口
            public int RetryCount;              // 托管：失败重试次数
            public int RetrySeconds = 30;       // 托管：重试间隔
            public bool Network;                // 托管：仅在联网时启动
            public int DelayMode;               // P1-3 托管：0 固定秒数 / 1 CPU 阈值 / 2 内存阈值
            public int CpuBelow;                // P1-3 托管：CPU 低于该百分比才拉起（0 用默认值）
            public int MemAbove;                // P1-3 托管：可用内存大于该 MB 才拉起（0 用默认值）
            public string Icon = "";            // 启动文件夹：图标位置
            public int WindowStyle = 1;         // 启动文件夹：1 正常 / 3 最大化 / 7 最小化
            public TaskSource.TaskOptions Task = new TaskSource.TaskOptions();
        }

        public static void ApplyCreate(int kind, string name, string target, string args, string workdir, int delay, bool admin, bool enabled, bool minimized = false, bool atStartup = false, bool shell = false)
        {
            var sp = new EditSpec();
            sp.Kind = kind; sp.Name = name; sp.Target = target; sp.Args = args; sp.WorkDir = workdir;
            sp.Delay = delay; sp.Admin = admin; sp.Enabled = enabled; sp.Minimized = minimized;
            sp.AtStartup = atStartup; sp.Shell = shell;
            sp.Task.Trigger = atStartup ? "boot" : "logon";
            sp.Task.Highest = admin;
            ApplyCreate(sp);
        }

        public static void ApplyCreate(EditSpec sp)
        {
            int kind = sp.Kind;
            string name = sp.Name, target = sp.Target, args = sp.Args, workdir = sp.WorkDir;
            int style = sp.WindowStyle > 1 ? sp.WindowStyle : (sp.Minimized ? 7 : 1);
            if (sp.Minimized && style == 3) style = 7;
            name = (name ?? "").Trim();
            target = (target ?? "").Trim();
            args = args ?? "";
            workdir = workdir ?? "";
            string data = Cmd.Build(target, args);
            switch (kind)
            {
                case 0:
                    RegistrySource.Write("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Run", name, data);
                    break;
                case 1:
                    if (!Priv.CanLocal && !Priv.Ensure(true)) throw new Exception("写入「所有用户」的注册表需要管理员权限，请在 UAC 提示里点「是」启用提权代理。");
                    RegistrySource.Write("HKLM", @"Software\Microsoft\Windows\CurrentVersion\Run", name, data);
                    break;
                case 2:
                    if (!FolderSource.Create(false, name, target, args, workdir, style, sp.Icon)) throw new Exception("创建启动文件夹快捷方式失败");
                    break;
                case 3:
                    if (!Priv.CanLocal && !Priv.Ensure(true)) throw new Exception("写入「所有用户」的启动文件夹需要管理员权限，请在 UAC 提示里点「是」启用提权代理。");
                    if (!FolderSource.Create(true, name, target, args, workdir, style, sp.Icon)) throw new Exception("创建启动文件夹快捷方式失败");
                    break;
                case 4:
                    var o = sp.Task ?? new TaskSource.TaskOptions();
                    o.Highest = sp.Admin;
                    var r = TaskSource.Create(name, target, args, workdir, o);
                    if (r == null || r.ExitCode != 0) throw new Exception("创建任务计划失败：" + (r == null ? "无返回" : r.Err));
                    break;
                default:
                    HostedSource.Add(name, target, args, workdir, sp.Delay, sp.Admin, sp.Minimized, sp.Enabled, sp.Shell, sp.Hidden, sp.RetryCount, sp.RetrySeconds, sp.Network, sp.DelayMode, sp.CpuBelow, sp.MemAbove);
                    break;
            }
        }

        public static void ApplyCreateOld(int kind, string name, string target, string args, string workdir, int delay, bool admin, bool enabled, bool minimized = false, bool atStartup = false, bool shell = false)
        {
            string data = Cmd.Build(target, args);
            switch (kind)
            {
                case 0:
                    RegistrySource.Write("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Run", name, data);
                    break;
                case 1:
                    if (!Priv.CanLocal && !Priv.Ensure(true)) throw new Exception("写入「所有用户」的注册表需要管理员权限，请在 UAC 提示里点「是」启用提权代理。");
                    RegistrySource.Write("HKLM", @"Software\Microsoft\Windows\CurrentVersion\Run", name, data);
                    break;
                case 2:
                    if (!FolderSource.Create(false, name, target, args, workdir, minimized ? 7 : 1)) throw new Exception("创建启动文件夹快捷方式失败");
                    break;
                case 3:
                    if (!Priv.CanLocal && !Priv.Ensure(true)) throw new Exception("写入「所有用户」的启动文件夹需要管理员权限，请在 UAC 提示里点「是」启用提权代理。");
                    if (!FolderSource.Create(true, name, target, args, workdir, minimized ? 7 : 1)) throw new Exception("创建启动文件夹快捷方式失败");
                    break;
                case 4:
                    var r = TaskSource.Create(name, target, args, workdir, atStartup, admin);
                    if (r == null || r.ExitCode != 0) throw new Exception("创建任务计划失败：" + (r == null ? "无返回" : r.Err));
                    break;
                default:
                    HostedSource.Add(name, target, args, workdir, delay, admin, minimized, enabled, shell);
                    break;
            }
        }

        public static void ApplyEdit(StartupEntry e, int kind, string name, string target, string args, string workdir, int delay, bool admin, bool minimized = false, bool atStartup = false, bool shell = false)
        {
            var sp = new EditSpec();
            sp.Kind = kind; sp.Name = name; sp.Target = target; sp.Args = args; sp.WorkDir = workdir;
            sp.Delay = delay; sp.Admin = admin; sp.Minimized = minimized; sp.Shell = shell;
            sp.Task.Trigger = atStartup ? "boot" : "logon";
            sp.Task.Highest = admin;
            ApplyEdit(e, sp);
        }

        public static void ApplyEdit(StartupEntry e, EditSpec sp)
        {
            string name = (sp.Name ?? "").Trim(), target = (sp.Target ?? "").Trim();
            string args = sp.Args ?? "", workdir = sp.WorkDir ?? "";
            int style = sp.WindowStyle > 1 ? sp.WindowStyle : (sp.Minimized ? 7 : 1);
            if (sp.Minimized && style == 3) style = 7;
            string icon = string.IsNullOrEmpty(sp.Icon) ? (e.IconPath ?? "") : sp.Icon;
            string data = Cmd.Build(target, args);
            switch (e.Kind)
            {
                case SourceKind.Registry:
                    if (name != e.RegValue) RegistrySource.Delete(e);
                    RegistrySource.Write(e.Hive, e.RegKey, name, data);
                    break;
                case SourceKind.Folder:
                    FolderSource.Delete(e);
                    FolderSource.Create(e.Scope == "系统", name, target, args, workdir, style, icon);
                    break;
                case SourceKind.Task:
                    TaskSource.Delete(e.ItemPath);
                    var o = sp.Task ?? new TaskSource.TaskOptions();
                    o.Highest = sp.Admin;
                    var r = TaskSource.Create(name, target, args, workdir, o);
                    if (r == null || r.ExitCode != 0) throw new Exception("改写任务计划失败：" + (r == null ? "无返回" : r.Err));
                    break;
                case SourceKind.Service:
                    throw new Exception(I18n.T("系统服务不支持编辑，只能调整启动类型"));
                case SourceKind.Hosted:
                    var it = HostedSource.Get(e.ItemPath);
                    if (it == null) throw new Exception("托管项不存在");
                    it.Name = name; it.Path = target; it.Args = args; it.WorkDir = workdir;
                    it.Delay = sp.Delay; it.RunAsAdmin = sp.Admin; it.Minimized = sp.Minimized; it.Shell = sp.Shell;
                    it.Hidden = sp.Hidden; it.RetryCount = sp.RetryCount; it.RetrySeconds = sp.RetrySeconds > 0 ? sp.RetrySeconds : 30;
                    it.Network = sp.Network;
                    it.DelayMode = sp.DelayMode; it.CpuBelow = sp.CpuBelow; it.MemAbove = sp.MemAbove;
                    HostedSource.Update(e.ItemPath, it);
                    break;
            }
        }

        public static void ApplyEditOld(StartupEntry e, int kind, string name, string target, string args, string workdir, int delay, bool admin, bool minimized = false, bool atStartup = false, bool shell = false)
        {
            string data = Cmd.Build(target, args);
            switch (e.Kind)
            {
                case SourceKind.Registry:
                    if (name != e.RegValue) RegistrySource.Delete(e);
                    RegistrySource.Write(e.Hive, e.RegKey, name, data);
                    break;
                case SourceKind.Folder:
                    FolderSource.Delete(e);
                    FolderSource.Create(e.Scope == "系统", name, target, args, workdir, minimized ? 7 : 1);
                    break;
                case SourceKind.Task:
                    TaskSource.Delete(e.ItemPath);
                    var r = TaskSource.Create(name, target, args, workdir, atStartup, admin);
                    if (r == null || r.ExitCode != 0) throw new Exception("改写任务计划失败：" + (r == null ? "无返回" : r.Err));
                    break;
                case SourceKind.Service:
                    throw new Exception(I18n.T("系统服务不支持编辑，只能调整启动类型"));
                case SourceKind.Hosted:
                    var it = HostedSource.Get(e.ItemPath);
                    if (it == null) throw new Exception("托管项不存在");
                    it.Name = name; it.Path = target; it.Args = args; it.WorkDir = workdir;
                    it.Delay = delay; it.RunAsAdmin = admin; it.Minimized = minimized; it.Shell = shell;
                    HostedSource.Update(e.ItemPath, it);
                    break;
            }
        }

        // ================= 设置 =================
        // 旧版设置页（保留作对照，不再调用）
        public static void ShowSettingsLegacy(Window owner, Action onSaved)
        {
            var d = new Dlg(owner, "设置", 560, 620, true);
            var st = Settings.Current;

            d.Section("外观");
            var tDark = MakeToggle("深色主题", "关闭后切换为浅色主题", st.Dark, () => { });
            d.Add(tDark.UI);

            d.Section("行为");
            var tScan = MakeToggle("启动时自动扫描", null, st.AutoScanOnStart, null);
            var tConfirm = MakeToggle("删除前确认", null, st.ConfirmDelete, null);
            d.Add(tScan.UI); d.Add(tConfirm.UI);

            d.Section("第四类起点 · 起点托管");
            var tSelf = MakeToggle("开机自动拉起托管项", "把启点自身注册为系统启动项，登录后由它按延迟顺序启动托管程序", HostedSource.IsSelfRegistered(), null);
            d.Add(tSelf.UI);
            d.Note("托管可以给每个程序单独设置延迟秒数，替代系统启动项里一堆抢资源的程序。", Theme.TextMuted);

            d.Section("数据与日志");
            var row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            var bOpen = Btn("打开数据目录", () => { try { Process.Start("explorer.exe", AppPaths.DataDir); } catch { } }, 1);
            bOpen.Margin = new Thickness(0, 0, 8, 0);
            var bLog = Btn("查看日志", () => { try { if (File.Exists(AppPaths.LogFile)) Process.Start("notepad.exe", AppPaths.LogFile); else Info(d.W, "日志", "还没有日志文件。", false); } catch { } }, 1);
            bLog.Margin = new Thickness(0, 0, 8, 0);
            var bBak = Btn("备份目录", () => { try { if (!Directory.Exists(AppPaths.BackupDir)) Directory.CreateDirectory(AppPaths.BackupDir); Process.Start("explorer.exe", AppPaths.BackupDir); } catch { } }, 1);
            bBak.Margin = new Thickness(0);
            row.Children.Add(bOpen); row.Children.Add(bLog); row.Children.Add(bBak);
            d.Add(row);

            d.Section("关于");
            d.Note("启点 · 启动管理器 " + "v" + App.Version + " · " + I18n.T(AppPaths.Portable ? "便携版" : "安装版") + " · " + OsInfo.FullName, Theme.TextMuted);
            d.Note("支持注册表 / 启动文件夹 / 任务计划 / 起点托管四类启动位置，运行于 .NET Framework 4.0 及以上（Win7 自带）。", Theme.TextMuted);

            var save = Btn("保存", () =>
            {
                st.Dark = tDark.Value;
                st.AutoScanOnStart = tScan.Value;
                st.ConfirmDelete = tConfirm.Value;
                st.Save();
                Theme.Apply(st.Dark);
                bool now = HostedSource.IsSelfRegistered();
                if (tSelf.Value && !now) HostedSource.RegisterSelf();
                else if (!tSelf.Value && now) HostedSource.UnregisterSelf();
                d.Result = true;
                d.W.Close();
                if (onSaved != null) onSaved();
            }, 0);
            d.Bar.Children.Add(Btn("关闭", () => { d.Result = false; d.W.Close(); }, 1));
            d.Bar.Children.Add(save);
            d.Show();
        }

        // ================= 设置（v1.0.3 新版） =================
        public static void ShowSettings(Window owner, Action onSaved)
        {
            var d = new Dlg(owner, I18n.T("设置"), 590, 740, true);
            var st = Settings.Current;

            d.Section(I18n.T("外观"));
            var tDark = MakeToggle(I18n.T("深色主题"), I18n.T("关闭后切换为浅色主题"), st.Dark, null);
            d.Add(tDark.UI);

            var langPanel = new WrapPanel();
            langPanel.Margin = new Thickness(0, 4, 0, 2);
            string picked = st.Language;
            Action render = null;
            render = () =>
            {
                langPanel.Children.Clear();
                for (int i = 0; i < I18n.Codes.Length; i++)
                {
                    string code = I18n.Codes[i];
                    bool on = string.Equals(code, picked, StringComparison.OrdinalIgnoreCase);
                    var b = Btn(I18n.Names[i], () => { picked = code; render(); }, on ? 0 : 1);
                    b.Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0);
                    b.Padding = new Thickness(13, 5, 13, 5);
                    b.FontSize = 12;
                    langPanel.Children.Add(b);
                }
            };
            d.Section(I18n.T("界面语言"));
            render();
            d.Add(langPanel);
            d.Note(I18n.T("切换语言后启点会自动重启"), Theme.TextMuted);

            d.Section(I18n.T("行为"));
            var tScan = MakeToggle(I18n.T("启动时自动扫描"), null, st.AutoScanOnStart, null);
            var tConfirm = MakeToggle(I18n.T("删除前确认"), null, st.ConfirmDelete, null);
            var tMin = MakeToggle(I18n.T("最小化时隐藏到托盘"), I18n.T("双击托盘图标恢复窗口"), st.MinimizeToTray, null);
            var tAnim = MakeToggle(I18n.T("界面动画"), I18n.T("列表进场、主题过渡与数字滚动，老机器可以关掉"), st.Animate, null);
            d.Add(tScan.UI); d.Add(tConfirm.UI); d.Add(tMin.UI); d.Add(tAnim.UI);

            d.Section(I18n.T("开机自启"));
            var tSelfStart = MakeToggle(I18n.T("开机自动启动启点"), I18n.T("登录后静默驻留托盘，托管项按时拉起"), SelfStart.IsEnabled(), null);
            d.Add(tSelfStart.UI);

            d.Section(I18n.T("第四类起点 · 起点托管"));
            var tSelf = MakeToggle(I18n.T("开机自动拉起托管项"), I18n.T("把启点自身注册为系统启动项，登录后由它按延迟顺序启动托管程序"), HostedSource.IsSelfRegistered(), null);
            d.Add(tSelf.UI);
            d.Note(I18n.T("托管可以给每个程序单独设置延迟秒数，替代系统启动项里一堆抢资源的程序。"), Theme.TextMuted);

            d.Section(I18n.T("数据与日志"));
            var row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            var bOpen = Btn(I18n.T("打开数据目录"), () => { try { Process.Start("explorer.exe", AppPaths.DataDir); } catch { } }, 1);
            bOpen.Margin = new Thickness(0, 0, 8, 0);
            var bLog = Btn(I18n.T("查看日志"), () => { try { if (File.Exists(AppPaths.LogFile)) Process.Start("notepad.exe", AppPaths.LogFile); else Info(d.W, I18n.T("查看日志"), "还没有日志文件。", false); } catch { } }, 1);
            bLog.Margin = new Thickness(0, 0, 8, 0);
            var bBak = Btn(I18n.T("备份目录"), () => { try { if (!Directory.Exists(AppPaths.BackupDir)) Directory.CreateDirectory(AppPaths.BackupDir); Process.Start("explorer.exe", AppPaths.BackupDir); } catch { } }, 1);
            bBak.Margin = new Thickness(0);
            row.Children.Add(bOpen); row.Children.Add(bLog); row.Children.Add(bBak);
            d.Add(row);

            d.Section(I18n.T("关于"));
            d.Note("QiDian · Startup Manager " + "v" + App.Version + " · " + OsInfo.FullName + " · " + I18n.T(AppPaths.Portable ? "便携版" : "安装版"), Theme.TextMuted);
            d.Note(I18n.T("注册表 / 启动文件夹 / 任务计划 / 软件托管 四类启动位置统一管理，运行于 .NET Framework 4.0 及以上（Win7 自带）。"), Theme.TextMuted);

            var save = Btn(I18n.T("保存"), () =>
            {
                bool langChanged = !string.Equals(picked, st.Language, StringComparison.OrdinalIgnoreCase);
                st.Dark = tDark.Value;
                st.AutoScanOnStart = tScan.Value;
                st.ConfirmDelete = tConfirm.Value;
                st.MinimizeToTray = tMin.Value;
                st.Animate = tAnim.Value;
                st.Language = picked;
                st.Save();

                bool reg = HostedSource.IsSelfRegistered();
                if (tSelf.Value && !reg) HostedSource.RegisterSelf();
                else if (!tSelf.Value && reg) HostedSource.UnregisterSelf();
                if (tSelfStart.Value != SelfStart.IsEnabled()) SelfStart.SetEnabled(tSelfStart.Value);
                if (App.Tray != null) App.Tray.SyncAutoStart();

                d.Result = true;
                d.W.Close();
                if (langChanged) { App.Restart(); return; }
                if (onSaved != null) onSaved();
            }, 0);

            d.Bar.Children.Add(Btn(I18n.T("退出启点"), () => { d.W.Close(); App.Quit(); }, 2));
            d.Bar.Children.Add(Btn(I18n.T("关闭"), () => { d.Result = false; d.W.Close(); }, 1));
            d.Bar.Children.Add(save);
            d.Show();
        }
    }
}
