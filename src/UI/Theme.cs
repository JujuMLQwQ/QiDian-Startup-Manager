using System;
using System.Windows.Media;

namespace QiDian
{
    /// <summary>全局配色。切换主题时直接改 Color，引用同一 Brush 的控件会即时刷新。</summary>
    public static class Theme
    {
        public static bool IsDark = true;

        public static SolidColorBrush Bg = new SolidColorBrush();
        public static SolidColorBrush Panel = new SolidColorBrush();
        public static SolidColorBrush Card = new SolidColorBrush();
        public static SolidColorBrush CardHover = new SolidColorBrush();
        public static SolidColorBrush Border = new SolidColorBrush();
        public static SolidColorBrush TextMain = new SolidColorBrush();
        public static SolidColorBrush TextSub = new SolidColorBrush();
        public static SolidColorBrush TextMuted = new SolidColorBrush();
        public static SolidColorBrush Accent = new SolidColorBrush();
        public static SolidColorBrush Accent2 = new SolidColorBrush();
        /// <summary>第四种来源（软件托管）的分类色：以前借的是警示橙，看起来像在报错。</summary>
        public static SolidColorBrush Accent3 = new SolidColorBrush();
        /// <summary>第五种来源（系统服务）的分类色，青绿，与紫 / 蓝 / 绿 / 粉紫都拉开距离。</summary>
        public static SolidColorBrush Accent4 = new SolidColorBrush();
        public static SolidColorBrush Success = new SolidColorBrush();
        public static SolidColorBrush Warning = new SolidColorBrush();
        public static SolidColorBrush RiskHigh = new SolidColorBrush();
        public static SolidColorBrush RiskMed = new SolidColorBrush();
        public static SolidColorBrush RiskLow = new SolidColorBrush();
        public static SolidColorBrush Track = new SolidColorBrush();
        public static SolidColorBrush ConsoleBg = new SolidColorBrush();
        public static SolidColorBrush ConsoleHead = new SolidColorBrush();

        public static readonly FontFamily FontUI =
            new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI, 微软雅黑, SimSun");

        /// <summary>等宽字体：日志控制台、命令、路径一类的场景。</summary>
        public static readonly FontFamily FontMono =
            new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI, Courier New");

        private static Color C(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        static SolidColorBrush B(string hex) { return new SolidColorBrush(C(hex)); }

        /// <summary>读系统的「应用主题」是否为深色（Win10 1809+ / Win11 都写这个键）。</summary>
        public static bool SystemDark()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("AppsUseLightTheme");
                        if (v != null) return Convert.ToInt32(v) == 0;
                    }
                }
            }
            catch { }
            return true;
        }

        public static void Apply(bool dark)
        {
            IsDark = dark;
            if (dark)
            {
                Bg = B("#0E1015"); Panel = B("#14171E"); Card = B("#1A1E27"); CardHover = B("#232837");
                Border = B("#262C3A"); TextMain = B("#EDF1F8"); TextSub = B("#98A4B8"); TextMuted = B("#5F6B80");
                Accent = B("#7C6BFF"); Accent2 = B("#4F9CFF"); Accent3 = B("#C77BFF"); Accent4 = B("#34D8C0"); Success = B("#2ED47A"); Warning = B("#FFB020");
                RiskHigh = B("#FF5C5C"); RiskMed = B("#FFA726"); RiskLow = B("#64B5F6"); Track = B("#1F2431");
                ConsoleBg = B("#0A0C12"); ConsoleHead = B("#12151E");
            }
            else
            {
                Bg = B("#ECEEF4"); Panel = B("#F7F8FB"); Card = B("#FBFCFE"); CardHover = B("#E9EDF5");
                Border = B("#DFE4ED"); TextMain = B("#2C3444"); TextSub = B("#626D7F"); TextMuted = B("#97A1B0");
                Accent = B("#6A5AE0"); Accent2 = B("#4A87E8"); Accent3 = B("#9B51D6"); Accent4 = B("#1E9E90"); Success = B("#1F9C68"); Warning = B("#C08033");
                RiskHigh = B("#D05750"); RiskMed = B("#C08033"); RiskLow = B("#4A87E8"); Track = B("#DCE1EA");
                ConsoleBg = B("#FFFFFF"); ConsoleHead = B("#E8EDF5");
            }
        }

        public static Color WithAlpha(Color c, double a)
        {
            return Color.FromArgb((byte)Math.Max(0, Math.Min(255, a * 255)), c.R, c.G, c.B);
        }
    }
}
