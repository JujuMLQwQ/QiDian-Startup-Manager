using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Markup;

namespace QiDian
{
    public static class Probe
    {
        [STAThread]
        public static void Main()
        {
            var app = new Application();
            Theme.Apply(true);
            Console.WriteLine("step1 apply-only  Bg.Frozen=" + Theme.Bg.IsFrozen);
            Theme.Apply(false);
            Console.WriteLine("step2 apply-twice Bg.Frozen=" + Theme.Bg.IsFrozen);
            Theme.Apply(true);

            var asm = typeof(Probe).Assembly;
            string xaml;
            using (var s = asm.GetManifestResourceStream("MainWindow.xaml"))
            using (var r = new StreamReader(s, Encoding.UTF8)) xaml = r.ReadToEnd();
            var win = (Window)XamlReader.Parse(xaml);
            Console.WriteLine("step3 parsed     Bg.Frozen=" + Theme.Bg.IsFrozen);

            var d = win.Resources;
            d["BgBrush"] = Theme.Bg; d["PanelBrush"] = Theme.Panel; d["CardBrush"] = Theme.Card;
            d["HoverBrush"] = Theme.CardHover; d["LineBrush"] = Theme.Border;
            d["TextBrush"] = Theme.TextMain; d["SubBrush"] = Theme.TextSub; d["MutedBrush"] = Theme.TextMuted;
            d["AccentBrush"] = Theme.Accent; d["Accent2Brush"] = Theme.Accent2;
            d["OkBrush"] = Theme.Success; d["WarnBrush"] = Theme.Warning; d["RiskBrush"] = Theme.RiskHigh;
            d["TrackBrush"] = Theme.Track;
            Console.WriteLine("step4 bound      Bg.Frozen=" + Theme.Bg.IsFrozen);

            win.Width = 900; win.Height = 600;
            win.Show();
            win.UpdateLayout();
            Console.WriteLine("step5 shown");
            var sb = new StringBuilder();
            Action<string, System.Windows.Media.SolidColorBrush> chk = (n, b) => { if (b.IsFrozen) sb.Append(n + " "); };
            chk("Bg", Theme.Bg); chk("Panel", Theme.Panel); chk("Card", Theme.Card); chk("CardHover", Theme.CardHover);
            chk("Border", Theme.Border); chk("TextMain", Theme.TextMain); chk("TextSub", Theme.TextSub); chk("TextMuted", Theme.TextMuted);
            chk("Accent", Theme.Accent); chk("Accent2", Theme.Accent2); chk("Success", Theme.Success);
            chk("Warning", Theme.Warning); chk("RiskHigh", Theme.RiskHigh); chk("RiskMed", Theme.RiskMed);
            chk("RiskLow", Theme.RiskLow); chk("Track", Theme.Track);
            Console.WriteLine("FROZEN: [" + sb.ToString() + "]");
            win.Close();
        }
    }
}
