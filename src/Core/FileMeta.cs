using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Drawing.Color;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using CompositingMode = System.Drawing.Drawing2D.CompositingMode;
using Rectangle = System.Drawing.Rectangle;

namespace QiDian
{
    public static class FileMeta
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint PrivateExtractIcons(string lpszFile, int nIconIndex, int cxIcon, int cyIcon,
            IntPtr[] phicon, uint[] piconid, uint nIcons, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static readonly Dictionary<string, ImageSource> Cache =
            new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly object Lock = new object();

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        /// <summary>
        /// HICON → BitmapSource。老图标只有 AND 掩码、没有 alpha 通道，直接 CreateBitmapSourceFromHIcon 会得到一整块
        /// 不透明底色（深色界面上就是黑方块，也就是「背景没删、直接穿模」）。这里走 GDI+ 转一遍保住 alpha，
        /// 再按四角同色把残留底色抠掉，最后裁掉四周空白并补成正方形，图标才能真正占满那一格。
        /// </summary>
        public static BitmapSource FromHIcon(IntPtr hIcon)
        {
            try
            {
                using (var ico = Icon.FromHandle(hIcon))
                using (var raw = ico.ToBitmap())
                {
                    using (var bmp = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppArgb))
                    {
                        using (var g = Graphics.FromImage(bmp))
                        {
                            g.Clear(Color.Transparent);
                            g.CompositingMode = CompositingMode.SourceCopy;
                            g.DrawImage(raw, new Rectangle(0, 0, raw.Width, raw.Height));
                        }
                        KnockOutMask(bmp);
                        var src = ToSource(bmp);
                        if (src == null) return null;
                        return Square(Crop(src));
                    }
                }
            }
            catch { return null; }
        }

        static BitmapSource ToSource(Bitmap bmp)
        {
            try
            {
                IntPtr h = bmp.GetHbitmap(Color.FromArgb(0));
                try
                {
                    var bs = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    bs.Freeze();
                    return bs;
                }
                finally { DeleteObject(h); }
            }
            catch { return null; }
        }

        /// <summary>
        /// 没有 alpha 通道的老图标：四角同色、整张不透明时，那个颜色多半是掩码底色。
        /// 但如果这个颜色铺满了大半张图（自带底图的整块图标），就当成图标本身，别抠。
        /// </summary>
        static void KnockOutMask(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            if (w < 8 || h < 8) return;
            Color c0 = bmp.GetPixel(0, 0);
            if (c0.A < 250) return;
            if (bmp.GetPixel(w - 1, 0) != c0 || bmp.GetPixel(0, h - 1) != c0 || bmp.GetPixel(w - 1, h - 1) != c0) return;

            int hit = 0, total = 0;
            bool hasAlpha = false;
            for (int y = 0; y < h; y += 2)
            {
                for (int x = 0; x < w; x += 2)
                {
                    Color c = bmp.GetPixel(x, y);
                    total++;
                    if (c.A < 250) hasAlpha = true;
                    if (c.A < 250 || c == c0) hit++;
                }
            }
            if (hasAlpha) return;                 // 已经有透明像素，不需要动手
            if (total == 0 || hit > total * 55 / 100) return;   // 底色占了大半，说明它本身就是图标
            bmp.MakeTransparent(c0);
        }

        static byte[] Pixels(BitmapSource src, out int w, out int h, out int stride)
        {
            w = src.PixelWidth; h = src.PixelHeight; stride = w * 4;
            var conv = src.Format == PixelFormats.Bgra32
                ? (BitmapSource)src
                : new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
            var buf = new byte[stride * h];
            conv.CopyPixels(buf, stride, 0);
            return buf;
        }

        /// <summary>按 alpha 裁掉四周空白：带留白的图标原来在 30px 格子里显得又小又糊。</summary>
        public static BitmapSource Crop(BitmapSource src)
        {
            if (src == null) return null;
            try
            {
                int w, h, stride;
                var px = Pixels(src, out w, out h, out stride);
                int minX = w, minY = h, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < w; x++)
                    {
                        if (px[row + x * 4 + 3] <= 12) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
                if (maxX < minX || maxY < minY) return src;
                if (minX == 0 && minY == 0 && maxX == w - 1 && maxY == h - 1) return src;
                var r = new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
                var c = new CroppedBitmap(src, r);
                c.Freeze();
                return c;
            }
            catch { return src; }
        }

        /// <summary>裁完补成正方形，Uniform 拉伸时图标不会被长宽比压小。</summary>
        public static BitmapSource Square(BitmapSource src)
        {
            if (src == null) return null;
            try
            {
                int w, h, stride;
                var px = Pixels(src, out w, out h, out stride);
                if (w == h) return src;
                int side = Math.Max(w, h);
                var dst = new byte[side * side * 4];
                int ox = (side - w) / 2, oy = (side - h) / 2;
                for (int y = 0; y < h; y++)
                    Array.Copy(px, y * stride, dst, ((y + oy) * side + ox) * 4, stride);
                var wb = new WriteableBitmap(side, side, 96, 96, PixelFormats.Bgra32, null);
                wb.WritePixels(new Int32Rect(0, 0, side, side), dst, side * 4, 0);
                wb.Freeze();
                return wb;
            }
            catch { return src; }
        }

        /// <summary>图标自带整块底图（四角都不透明）时，行里就不该再垫一层灰色底板，否则两块背景叠着看。</summary>
        public static bool IsOpaqueTile(ImageSource src)
        {
            var bs = src as BitmapSource;
            if (bs == null) return false;
            try
            {
                int w, h, stride;
                var px = Pixels(bs, out w, out h, out stride);
                int[] xs = { 0, w - 1, 0, w - 1, w / 2, w / 2, 0, w - 1 };
                int[] ys = { 0, 0, h - 1, h - 1, 0, h - 1, h / 2, h / 2 };
                for (int i = 0; i < xs.Length; i++)
                    if (px[ys[i] * stride + xs[i] * 4 + 3] < 250) return false;
                return true;
            }
            catch { return false; }
        }

        // ---------------- 图标主体 ----------------

        static string FirstExisting(params string[] paths)
        {
            foreach (var p in paths)
            {
                try { if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p; } catch { }
            }
            return null;
        }

        static string Which(params string[] names)
        {
            try
            {
                var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';');
                foreach (var d in dirs)
                {
                    if (string.IsNullOrEmpty(d)) continue;
                    foreach (var n in names)
                    {
                        try
                        {
                            string p = Path.Combine(d.Trim(), n);
                            if (File.Exists(p)) return p;
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return null;
        }

        public static string PowerShellPath()
        {
            return FirstExisting(
                Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
                ?? Which("powershell.exe", "pwsh.exe");
        }

        public static string PythonPath()
        {
            return Which("pythonw.exe", "python.exe", "py.exe");
        }

        public static string JavaPath()
        {
            return Which("javaw.exe", "java.exe");
        }

        /// <summary>.url 里的 IconFile=（可能带「,序号」与 %SystemRoot%）。</summary>
        static string UrlIcon(string urlPath)
        {
            try
            {
                foreach (var line in File.ReadAllLines(urlPath))
                {
                    string s = line.Trim();
                    if (!s.StartsWith("IconFile", StringComparison.OrdinalIgnoreCase)) continue;
                    int eq = s.IndexOf('=');
                    if (eq < 0) continue;
                    string v = Environment.ExpandEnvironmentVariables(s.Substring(eq + 1).Trim().Trim('"'));
                    int comma = v.LastIndexOf(',');
                    if (comma > 2 && v.Substring(comma + 1).Trim().Length <= 3) v = v.Substring(0, comma);
                    if (File.Exists(v)) return v;
                }
            }
            catch { }
            return null;
        }

        /// <summary>.lnk 的 IconLocation 或目标程序——快捷方式自己的图标常常来自别处。</summary>
        static string LnkGlyph(string lnkPath)
        {
            try
            {
                var info = FolderSource.ResolveLnkInfo(lnkPath);
                if (info == null) return null;
                string ic = info.Icon ?? "";
                int comma = ic.LastIndexOf(',');
                if (comma > 2 && ic.Substring(comma + 1).Trim().Length <= 3) ic = ic.Substring(0, comma);
                ic = Environment.ExpandEnvironmentVariables(ic.Trim().Trim('"'));
                if (!string.IsNullOrEmpty(ic) && File.Exists(ic)) return ic;
                if (!string.IsNullOrEmpty(info.Target) && File.Exists(info.Target)) return info.Target;
            }
            catch { }
            return null;
        }

        /// <summary>
        /// 真正该拿来取图标的路径：脚本换成它的宿主（bat → cmd、vbs → wscript、ps1 → powershell、jar → java），
        /// 快捷方式跟 .url 按里面写的图标走，msi 用 msiexec。原来直接对 .bat 取图标只能拿到白纸一张。
        /// </summary>
        public static string GlyphFor(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            string ext = "";
            try { ext = (Path.GetExtension(path) ?? "").ToLowerInvariant(); } catch { }
            switch (ext)
            {
                case ".url":
                    { string ic = UrlIcon(path); return string.IsNullOrEmpty(ic) ? path : ic; }
                case ".lnk":
                    { string t = LnkGlyph(path); return string.IsNullOrEmpty(t) ? path : t; }
                case ".bat": case ".cmd":
                    return Environment.GetEnvironmentVariable("COMSPEC") ?? Path.Combine(Environment.SystemDirectory, "cmd.exe");
                case ".vbs": case ".vbe": case ".js": case ".jse": case ".wsf":
                    return Path.Combine(Environment.SystemDirectory, "wscript.exe");
                case ".ps1":
                    return PowerShellPath() ?? path;
                case ".py": case ".pyw":
                    return PythonPath() ?? path;
                case ".jar":
                    return JavaPath() ?? path;
                case ".msi": case ".msp":
                    return Path.Combine(Environment.SystemDirectory, "msiexec.exe");
                case ".hta":
                    return Path.Combine(Environment.SystemDirectory, "mshta.exe");
                default:
                    return path;
            }
        }

        /// <summary>脚本类型的中文键（给界面翻译用），不是脚本就返回 null。</summary>
        public static string ScriptKindOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string ext = "";
            try { ext = (Path.GetExtension(path) ?? "").ToLowerInvariant(); } catch { }
            switch (ext)
            {
                case ".bat": case ".cmd": return "批处理";
                case ".ps1": return "PowerShell";
                case ".vbs": case ".vbe": return "VBScript";
                case ".js": case ".jse": case ".wsf": return "JScript";
                case ".py": case ".pyw": return "Python";
                case ".jar": return "Java";
                case ".msi": case ".msp": return "MSI 安装包";
                case ".lnk": return "快捷方式";
                case ".url": return "网址";
                case ".hta": return "HTA 应用";
                default: return null;
            }
        }

        public static ImageSource GetIconSmart(string path, int size)
        {
            string glyph = GlyphFor(path);
            return GetIcon(string.IsNullOrEmpty(glyph) ? path : glyph, size);
        }

        public static ImageSource GetIcon(string path, int size)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string key = path.ToLowerInvariant() + "|" + size;
            lock (Lock)
            {
                ImageSource c;
                if (Cache.TryGetValue(key, out c)) return c;
            }

            ImageSource result = null;
            try
            {
                bool exist = File.Exists(path) || Directory.Exists(path);
                if (exist)
                {
                    var h = new IntPtr[1];
                    var id = new uint[1];
                    // 先按 64px 取，再由 WPF 缩到 30：直接用 40px 取会被 Windows 拿 32px 的图硬拉，边缘发毛
                    int want = Math.Max(size, 64);
                    uint n = PrivateExtractIcons(path, 0, want, want, h, id, 1, 0);
                    if (n > 0 && h[0] != IntPtr.Zero)
                    {
                        result = FromHIcon(h[0]);
                        DestroyIcon(h[0]);
                    }
                }
            }
            catch { }

            if (result == null)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        using (var ico = System.Drawing.Icon.ExtractAssociatedIcon(path))
                        {
                            if (ico != null) result = FromHIcon(ico.Handle);
                        }
                    }
                }
                catch { }
            }

            lock (Lock) { Cache[key] = result; }
            return result;
        }

        // ---------------- Authenticode ----------------

        [DllImport("wintrust.dll", PreserveSig = true, ExactSpelling = true)]
        private static extern uint WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, IntPtr pWVTData);

        [DllImport("wintrust.dll", PreserveSig = true, ExactSpelling = true)]
        private static extern uint WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, IntPtr pWVTData);

        private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 =
            new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pInfo;
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
        }

        private static bool _sigSupported = true;

        // ---------------- 签名结果缓存 ----------------
        // WinVerifyTrust 每个文件要几毫秒到几十毫秒，二十多个启动项串起来就是几百毫秒；
        // 结果按「路径 + 大小 + 修改时间」缓存，内存一层、磁盘一层，第二次启动直接命中。
        private static readonly System.Collections.Generic.Dictionary<string, bool> SigCache =
            new System.Collections.Generic.Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private static System.Collections.Generic.Dictionary<string, string> _sigDisk;
        private static bool _sigDirty;
        private static readonly object SigLock = new object();

        private static string SigCachePath { get { return Path.Combine(AppPaths.DataDir, "signatures.json"); } }

        private static string SigKey(string path)
        {
            try
            {
                var fi = new FileInfo(path);
                if (!fi.Exists) return null;
                return (path + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks).ToLowerInvariant();
            }
            catch { return null; }
        }

        private static void LoadSigDisk()
        {
            if (_sigDisk != null) return;
            try { _sigDisk = Json.Load<System.Collections.Generic.Dictionary<string, string>>(SigCachePath); }
            catch { }
            if (_sigDisk == null) _sigDisk = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>把签名缓存落盘（扫描结束时调一次，避免每次校验都写盘）。</summary>
        public static void FlushSignatureCache()
        {
            try
            {
                lock (SigLock)
                {
                    if (!_sigDirty || _sigDisk == null) return;
                    Json.Save(SigCachePath, _sigDisk);
                    _sigDirty = false;
                }
            }
            catch (Exception ex) { AppPaths.Log(ex, "保存签名缓存"); }
        }

        /// <summary>返回文件是否具有有效的 Authenticode 签名（带内存 + 磁盘缓存）。</summary>
        public static bool VerifySignature(string path)
        {
            if (!_sigSupported) return false;
            if (string.IsNullOrEmpty(path)) return false;
            string key = SigKey(path);
            if (key == null) return false;

            lock (SigLock)
            {
                bool hit;
                if (SigCache.TryGetValue(key, out hit)) return hit;
                LoadSigDisk();
                string v;
                if (_sigDisk.TryGetValue(key, out v))
                {
                    bool cached = v == "1";
                    SigCache[key] = cached;
                    return cached;
                }
            }

            bool ok = VerifyRaw(path);

            lock (SigLock)
            {
                SigCache[key] = ok;
                LoadSigDisk();
                if (_sigDisk.Count > 1000) _sigDisk.Clear();   // 防止文件无上限增长
                _sigDisk[key] = ok ? "1" : "0";
                _sigDirty = true;
            }
            return ok;
        }

        /// <summary>真正调用 WinVerifyTrust 的实现。</summary>
        private static bool VerifyRaw(string path)
        {
            if (!_sigSupported) return false;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            if (path.StartsWith(@"\\")) return false;
            IntPtr pFile = IntPtr.Zero;
            IntPtr pData = IntPtr.Zero;
            try
            {
                var fi = new WINTRUST_FILE_INFO();
                fi.cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO));
                fi.pcwszFilePath = path;
                pFile = Marshal.AllocHGlobal((int)fi.cbStruct);
                Marshal.StructureToPtr(fi, pFile, false);

                var data = new WINTRUST_DATA();
                data.cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA));
                data.dwUIChoice = 2;          // WTD_UI_NONE
                data.fdwRevocationChecks = 0; // WTD_REVOKE_NONE
                data.dwUnionChoice = 1;       // WTD_CHOICE_FILE
                data.pInfo = pFile;
                data.dwStateAction = 0;       // WTD_STATEACTION_IGNORE
                data.dwProvFlags = 0x10 | 0x1000; // CACHE_ONLY_URL_RETRIEVAL | DISABLE_MD2_MD4 (近似)
                pData = Marshal.AllocHGlobal((int)data.cbStruct);
                Marshal.StructureToPtr(data, pData, false);

                Guid action = WINTRUST_ACTION_GENERIC_VERIFY_V2;
                uint r = WinVerifyTrust(IntPtr.Zero, ref action, pData);
                return r == 0;
            }
            catch (DllNotFoundException) { _sigSupported = false; return false; }
            catch (EntryPointNotFoundException) { _sigSupported = false; return false; }
            catch { return false; }
            finally
            {
                if (pFile != IntPtr.Zero) Marshal.FreeHGlobal(pFile);
                if (pData != IntPtr.Zero) Marshal.FreeHGlobal(pData);
            }
        }

        public const int IconSize = 40;
    }
}
