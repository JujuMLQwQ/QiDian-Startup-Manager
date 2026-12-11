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

        public static BitmapSource FromHIcon(IntPtr hIcon)
        {
            try
            {
                var bs = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                bs.Freeze();
                return bs;
            }
            catch { return null; }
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
                    uint n = PrivateExtractIcons(path, 0, size, size, h, id, 1, 0);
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
