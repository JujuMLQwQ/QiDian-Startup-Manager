using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QiDian
{
    /// <summary>「启点」品牌标识：紫蓝渐变圆角方块 + 3/4 环 + 斜向启动箭头。</summary>
    public static class Logo
    {
        const double Cx = 30.6, Cy = 33.2, R = 12.4;

        static Color Cl(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }

        static Geometry Ring(double r)
        {
            double a1 = -14 * Math.PI / 180, a2 = -76 * Math.PI / 180;
            var p1 = new Point(Cx + r * Math.Cos(a1), Cy + r * Math.Sin(a1));
            var p2 = new Point(Cx + r * Math.Cos(a2), Cy + r * Math.Sin(a2));
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(p1, false, false);
                c.ArcTo(p2, new Size(r, r), 0, true, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            return g;
        }

        static Geometry Shaft(double inner)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(Cx + inner * 0.707, Cy - inner * 0.707), false, false);
                c.LineTo(new Point(46.6, 19.2), true, false);
            }
            g.Freeze();
            return g;
        }

        static Geometry Head(double w)
        {
            var end = new Point(46.6, 19.2);
            var dir = new Point(0.707, -0.707);
            var perp = new Point(0.707, 0.707);
            var tip = new Point(end.X + dir.X * (w + 1.6), end.Y + dir.Y * (w + 1.6));
            var b1 = new Point(end.X + perp.X * w, end.Y + perp.Y * w);
            var b2 = new Point(end.X - perp.X * w, end.Y - perp.Y * w);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(b1, true, true);
                c.LineTo(tip, true, false);
                c.LineTo(b2, true, false);
            }
            g.Freeze();
            return g;
        }

        static DrawingGroup Group(bool compact)
        {
            double ringW = compact ? 6.4 : 5.2;
            double shaftW = compact ? 6.2 : 5.6;
            double headW = compact ? 5.2 : 4.8;

            var dg = new DrawingGroup();
            var bg = new LinearGradientBrush(Cl("#9181FF"), Cl("#4E3ECC"), new Point(0, 0), new Point(1, 1));
            bg.Freeze();
            dg.Children.Add(new GeometryDrawing(bg, null, new RectangleGeometry(new Rect(0, 0, 64, 64), 15, 15)));
            var sheen = new Pen(new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)), 1.6);
            sheen.Freeze();
            dg.Children.Add(new GeometryDrawing(null, sheen, new RectangleGeometry(new Rect(2.2, 2.2, 59.6, 59.6), 13, 13)));

            var white = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            white.Freeze();

            var ringPen = new Pen(white, ringW) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            ringPen.Freeze();
            dg.Children.Add(new GeometryDrawing(null, ringPen, Ring(R)));

            var shaftPen = new Pen(white, shaftW) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            shaftPen.Freeze();
            dg.Children.Add(new GeometryDrawing(null, shaftPen, Shaft(R - ringW / 2 + 0.4)));
            dg.Children.Add(new GeometryDrawing(white, null, Head(headW)));
            return dg;
        }

        /// <summary>矢量标识，可任意缩放。</summary>
        public static ImageSource Vector()
        {
            var img = new DrawingImage(Group(false));
            img.Freeze();
            return img;
        }

        public static FrameworkElement Icon(double size)
        {
            return new Image
            {
                Source = Vector(),
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                SnapsToDevicePixels = true
            };
        }

        /// <summary>离屏渲染，用于生成 .ico 与预览图。</summary>
        public static BitmapSource Render(int size)
        {
            bool compact = size <= 24;
            var dg = Group(compact);
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(size / 64.0, size / 64.0));
                dc.DrawDrawing(dg);
                dc.Pop();
            }
            bmp.Render(dv);
            bmp.Freeze();
            return bmp;
        }

        /// <summary>嵌入的 GitHub 头像；缺失时返回 null。</summary>
        public static ImageSource Avatar()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (var s = asm.GetManifestResourceStream("avatar.png"))
                {
                    if (s == null) return null;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = s;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { return null; }
        }

        /// <summary>嵌入的赞赏二维码；缺失时返回 null。</summary>
        public static ImageSource Reward()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (var s = asm.GetManifestResourceStream("reward.png"))
                {
                    if (s == null) return null;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = s;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch { return null; }
        }
    }
}
