using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QiDian
{
    public static class MakeIcon
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try { Real(args); }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL " + ex.GetType().FullName + ": " + ex.Message);
                Console.WriteLine("STACK " + ex.StackTrace);
            }
        }

        static void Real(string[] args)
        {
            string ico = args.Length > 0 ? args[0] : "icon.ico";
            string preview = args.Length > 1 ? args[1] : null;
            int[] sizes = new int[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

            var blobs = new List<byte[]>();
            var bmps = new List<BitmapSource>();
            foreach (int s in sizes)
            {
                var bmp = Logo.Render(s);
                bmps.Add(bmp);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using (var ms = new MemoryStream()) { enc.Save(ms); blobs.Add(ms.ToArray()); }
            }

            using (var fs = new FileStream(ico, FileMode.Create, FileAccess.Write))
            using (var w = new BinaryWriter(fs))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(blobs[i].Length); w.Write(offset);
                    offset += blobs[i].Length;
                }
                for (int i = 0; i < sizes.Length; i++) w.Write(blobs[i]);
            }
            Console.WriteLine("ICO " + Path.GetFullPath(ico) + " " + new FileInfo(ico).Length + " bytes");

            if (preview != null)
            {
                int W = 900, H = 300;
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x0E, 0x10, 0x15)), null, new Rect(0, 0, W, H / 2.0));
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xEC, 0xEE, 0xF4)), null, new Rect(0, H / 2.0, W, H / 2.0));
                    double x = 24;
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        double d = sizes[i];
                        if (d > 128) continue;
                        double step = Math.Max(d, 40) + 18;
                        if (x + step > W) break;
                        dc.DrawImage(bmps[i], new Rect(x, (H / 2.0 - d) / 2, d, d));
                        dc.DrawImage(bmps[i], new Rect(x, H / 2.0 + (H / 2.0 - d) / 2, d, d));
                        x += step;
                    }
                }
                var rtb = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                var e2 = new PngBitmapEncoder();
                e2.Frames.Add(BitmapFrame.Create(rtb));
                using (var fs2 = new FileStream(preview, FileMode.Create)) e2.Save(fs2);
                Console.WriteLine("PREVIEW " + Path.GetFullPath(preview));
            }
        }
    }
}
