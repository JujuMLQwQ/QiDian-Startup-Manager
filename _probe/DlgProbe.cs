using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace QiDian
{
    public static class Probe
    {
        static Window _win;
        static List<string> _names = new List<string>();
        static List<Action> _acts = new List<Action>();
        static ScanResult _scan;

        [STAThread]
        public static void Main(string[] args)
        {
            AppPaths.Init();
            I18n.Load(Settings.Current.Language);
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.DispatcherUnhandledException += (s, e) =>
            {
                Console.WriteLine("DISPATCH-UNHANDLED " + e.Exception.GetType().Name + " :: " + e.Exception.Message);
                e.Handled = true;
            };

            string xaml;
            using (var st = typeof(Probe).Assembly.GetManifestResourceStream("MainWindow.xaml"))
            using (var r = new StreamReader(st, Encoding.UTF8))
                xaml = r.ReadToEnd();
            try { _win = (Window)XamlReader.Parse(xaml); }
            catch (Exception ex) { Console.WriteLine("XAMLFAIL " + ex); return; }

            var shell = new Shell(_win);
            _win.Show();
            shell.Init();
            try { _scan = Scanner.Scan(null); } catch (Exception ex) { Console.WriteLine("SCANFAIL " + ex.Message); }
            Console.WriteLine("SCAN items=" + (_scan == null ? -1 : _scan.Items.Count));

            Add("info", () => Dialogs.Info(_win, "出错了", "测试信息框。", false));
            Add("confirm", () => { bool r = Dialogs.Confirm(_win, "删除启动项", "确定要删除吗？"); Console.WriteLine("  confirm result=" + r); });
            Add("settings", () => Dialogs.ShowSettings(_win, null));
            Add("editor", () => Dialogs.ShowEditor(_win, null, null));
            if (_scan != null && _scan.Items.Count > 0)
            {
                var e0 = _scan.Items[0];
                Add("details", () => Dialogs.ShowDetails(_win, e0));
            }

            var start = new DispatcherTimer();
            start.Interval = TimeSpan.FromMilliseconds(600);
            start.Tick += (s, e) => { start.Stop(); Step(0, app); };
            start.Start();
            app.Run();
            Console.WriteLine("EXIT");
        }

        static void Add(string n, Action a) { _names.Add(n); _acts.Add(a); }

        static void Step(int i, Application app)
        {
            if (i >= _acts.Count)
            {
                Console.WriteLine("ALLDONE");
                try { _win.Close(); } catch { }
                app.Shutdown();
                return;
            }
            string name = _names[i];
            var closer = new DispatcherTimer();
            closer.Interval = TimeSpan.FromMilliseconds(900);
            closer.Tick += (s, e) => { closer.Stop(); Grab(name); };
            closer.Start();
            try { _acts[i](); Console.WriteLine("OK " + name); }
            catch (Exception ex) { Console.WriteLine("EX " + name + " :: " + ex.GetType().Name + " :: " + ex.Message); Console.WriteLine("  " + (ex.StackTrace ?? "").Replace("\n", " | ")); }
            Step(i + 1, app);
        }

        static void Grab(string name)
        {
            Window target = null;
            foreach (Window w in Application.Current.Windows) if (w != _win && w.IsVisible) { target = w; break; }
            if (target == null) { Console.WriteLine("  NO-DIALOG for " + name); return; }
            try
            {
                var el = target.Content as FrameworkElement;
                int ww = (int)Math.Ceiling(target.ActualWidth), wh = (int)Math.Ceiling(target.ActualHeight);
                if (el != null && el.ActualWidth > 10) { ww = (int)Math.Ceiling(el.ActualWidth); wh = (int)Math.Ceiling(el.ActualHeight); }
                var rtb = new RenderTargetBitmap(ww, wh, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(el != null ? (Visual)el : (Visual)target);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                string p = Path.Combine(AppPaths.ExeDir, "dlg_" + name + ".png");
                using (var fs = File.Create(p)) enc.Save(fs);
                Console.WriteLine("  SHOT " + p + " " + ww + "x" + wh + " title='" + target.Title + "'");
            }
            catch (Exception ex) { Console.WriteLine("  GRABFAIL " + name + " :: " + ex.Message); }
            try { target.Close(); } catch (Exception ex) { Console.WriteLine("  CLOSEFAIL " + ex.Message); }
        }
    }
}
