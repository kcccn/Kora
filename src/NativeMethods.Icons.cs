using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kora
{
    /// <summary>
    /// Dedicated single-thread STA queue so Shell COM APIs (IShellItemImageFactory, IShellLinkW)
    /// are never called from MTA ThreadPool threads.
    /// </summary>
    internal static class StaWorkQueue
    {
        private static readonly object _sync = new object();
        private static readonly Queue<Action> _queue = new Queue<Action>();
        private static Thread _thread;
        private static bool _stopping;

        public static void Enqueue(Action work)
        {
            if (work == null) return;
            lock (_sync)
            {
                if (_stopping) return;
                EnsureStartedLocked();
                _queue.Enqueue(work);
                Monitor.Pulse(_sync);
            }
        }

        public static T RunSync<T>(Func<T> work, int timeoutMs)
        {
            if (work == null) return default(T);
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            {
                return work();
            }

            lock (_sync)
            {
                if (_stopping) return default(T);
            }

            object gate = new object();
            bool finished = false;
            int cancelled = 0;
            T result = default(T);

            Enqueue(delegate
            {
                if (Volatile.Read(ref cancelled) != 0) return;
                T local = default(T);
                try { local = work(); }
                catch { }
                lock (gate)
                {
                    result = local;
                    finished = true;
                    Monitor.PulseAll(gate);
                }
            });

            if (timeoutMs <= 0)
            {
                Volatile.Write(ref cancelled, 1);
                return default(T);
            }

            Stopwatch sw = Stopwatch.StartNew();
            lock (gate)
            {
                while (!finished)
                {
                    int remaining = timeoutMs - (int)sw.ElapsedMilliseconds;
                    if (remaining <= 0)
                    {
                        Volatile.Write(ref cancelled, 1);
                        break;
                    }
                    Monitor.Wait(gate, remaining);
                }
                return result;
            }
        }

        internal static void Shutdown()
        {
            lock (_sync)
            {
                _stopping = true;
                _queue.Clear();
                Monitor.PulseAll(_sync);
            }
        }

        private static void EnsureStartedLocked()
        {
            if (_thread != null && _thread.IsAlive) return;
            _thread = new Thread(WorkerLoop);
            _thread.Name = "Kora_ShellSTA";
            _thread.IsBackground = true;
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }

        private static void WorkerLoop()
        {
            while (true)
            {
                Action item;
                lock (_sync)
                {
                    while (_queue.Count == 0 && !_stopping)
                    {
                        Monitor.Wait(_sync);
                    }
                    if (_stopping) return;
                    item = _queue.Dequeue();
                }
                try { item(); }
                catch (Exception ex) { NativeMethods.LogDebug("StaWorkQueue", ex.Message); }
            }
        }
    }

    internal static partial class NativeMethods
    {
        private const int MaxWindowIconCacheSize = 160;
        private static readonly Dictionary<string, LinkedListNode<KeyValuePair<string, ImageSource>>> _windowIconMap =
            new Dictionary<string, LinkedListNode<KeyValuePair<string, ImageSource>>>(StringComparer.OrdinalIgnoreCase);
        private static readonly LinkedList<KeyValuePair<string, ImageSource>> _windowIconLru =
            new LinkedList<KeyValuePair<string, ImageSource>>();
        private static readonly object _windowIconCacheLock = new object();

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP
        {
            public int bmType;
            public int bmWidth;
            public int bmHeight;
            public int bmWidthBytes;
            public ushort bmPlanes;
            public ushort bmBitsPixel;
            public IntPtr bmBits;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [DllImport("gdi32.dll")]
        private static extern int GetObject(IntPtr hgdiobj, int cbBuffer, out BITMAP lpvObject);

        [DllImport("gdi32.dll")]
        private static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint cLines, byte[] lpvBits, ref BITMAPINFOHEADER lpbmi, uint usage);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
            IntPtr pbc,
            ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int cx;
            public int cy;
        }

        [ComImport]
        [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig]
            int GetImage(SIZE size, int flags, out IntPtr phbm);
        }

        /// <summary>
        /// Distinguishes opaque 32bpp (Bgr32), premultiplied alpha (Pbgra32, standard for
        /// IShellItemImageFactory / GDI AlphaBlend), and straight alpha (Bgra32).
        /// </summary>
        internal static PixelFormat Detect32bppPixelFormat(byte[] bgraPixels)
        {
            if (bgraPixels == null || bgraPixels.Length < 4) return PixelFormats.Bgr32;
            bool hasAlpha = false;
            bool hasNonPremultiplied = false;
            for (int i = 0; i + 3 < bgraPixels.Length; i += 4)
            {
                byte b = bgraPixels[i];
                byte g = bgraPixels[i + 1];
                byte r = bgraPixels[i + 2];
                byte a = bgraPixels[i + 3];
                if (a != 0) hasAlpha = true;
                if (b > a || g > a || r > a) hasNonPremultiplied = true;
            }
            if (!hasAlpha) return PixelFormats.Bgr32;
            return hasNonPremultiplied ? PixelFormats.Bgra32 : PixelFormats.Pbgra32;
        }

        /// <summary>
        /// Detects legacy small icons stranded inside a large transparent Shell canvas (e.g. a 32x32
        /// icon centered or top-left-aligned inside a 64x64 or 256x256 IShellItemImageFactory frame)
        /// and returns a centered square crop with optical padding. Normal icons return Int32Rect.Empty.
        /// </summary>
        internal static Int32Rect ComputeTrimmedSquareBounds(byte[] bgraPixels, int width, int height)
        {
            if (bgraPixels == null || width < 64 || height < 64 || bgraPixels.Length < width * height * 4)
                return Int32Rect.Empty;

            int minX = width, minY = height, maxX = -1, maxY = -1;
            int stride = width * 4;
            for (int y = 0; y < height; y++)
            {
                int row = y * stride;
                for (int x = 0; x < width; x++)
                {
                    if (bgraPixels[row + x * 4 + 3] > 8)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX < minX || maxY < minY) return Int32Rect.Empty;

            int boxW = maxX - minX + 1;
            int boxH = maxY - minY + 1;
            if (boxW < 12 || boxH < 12) return Int32Rect.Empty;
            if (boxW * 100 > width * 55 || boxH * 100 > height * 55) return Int32Rect.Empty;

            int maxDim = Math.Max(boxW, boxH);
            int side = Math.Min(Math.Min(width, height), (int)Math.Ceiling(maxDim * 1.12));
            int cx = (minX + maxX + 1) / 2;
            int cy = (minY + maxY + 1) / 2;
            int cropX = Math.Max(0, Math.Min(width - side, cx - side / 2));
            int cropY = Math.Max(0, Math.Min(height - side, cy - side / 2));
            return new Int32Rect(cropX, cropY, side, side);
        }

        private static BitmapSource HBitmapToTransparentBitmapSource(IntPtr hBitmap)
        {
            BITMAP bm;
            if (GetObject(hBitmap, Marshal.SizeOf(typeof(BITMAP)), out bm) == 0
                || bm.bmWidth <= 0 || bm.bmHeight <= 0
                || bm.bmWidth > 1024 || bm.bmHeight > 1024)
                return null;

            int w = bm.bmWidth;
            int h = bm.bmHeight;
            int stride = w * 4;
            byte[] pixels = new byte[stride * h];

            BITMAPINFOHEADER bmi = new BITMAPINFOHEADER();
            bmi.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bmi.biWidth = w;
            bmi.biHeight = -h; // top-down
            bmi.biPlanes = 1;
            bmi.biBitCount = 32;
            bmi.biCompression = 0; // BI_RGB

            IntPtr hdc = GetDC(IntPtr.Zero);
            if (hdc == IntPtr.Zero) return null;
            try
            {
                if (GetDIBits(hdc, hBitmap, 0, (uint)h, pixels, ref bmi, 0) == 0)
                    return null;
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, hdc);
            }

            PixelFormat fmt = Detect32bppPixelFormat(pixels);
            BitmapSource src = BitmapSource.Create(w, h, 96, 96, fmt, null, pixels, stride);
            src.Freeze();
            if (fmt != PixelFormats.Bgr32)
            {
                Int32Rect trim = ComputeTrimmedSquareBounds(pixels, w, h);
                if (!trim.IsEmpty && (trim.Width < w || trim.Height < h))
                {
                    CroppedBitmap cropped = new CroppedBitmap(src, trim);
                    cropped.Freeze();
                    return cropped;
                }
            }
            return src;
        }

        public static ImageSource ExtractShellItemIcon(string parsingName, int size)
        {
            if (string.IsNullOrEmpty(parsingName)) return null;
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            {
                return StaWorkQueue.RunSync(delegate { return ExtractShellItemIconOnSta(parsingName, size); }, 1500);
            }
            return ExtractShellItemIconOnSta(parsingName, size);
        }

        private static ImageSource ExtractShellItemIconOnSta(string parsingName, int size)
        {
            IShellItemImageFactory factory = null;
            IntPtr hBitmap = IntPtr.Zero;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                if (SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref iid, out factory) != 0 || factory == null)
                    return null;

                SIZE sz = new SIZE { cx = size, cy = size };
                // SIIGBF_BIGGERSIZEOK (0x01) | SIIGBF_ICONONLY (0x04)
                if (factory.GetImage(sz, 0x05, out hBitmap) != 0 || hBitmap == IntPtr.Zero)
                {
                    if (factory.GetImage(sz, 0x01, out hBitmap) != 0 || hBitmap == IntPtr.Zero)
                        return null;
                }

                return HBitmapToTransparentBitmapSource(hBitmap);
            }
            catch
            {
                return null;
            }
            finally
            {
                if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                if (factory != null) { try { Marshal.ReleaseComObject(factory); } catch { } }
            }
        }

        public static ImageSource ExtractIconSource(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;

                // 1. Prefer high-DPI native shell icon (64x64+) via IShellItemImageFactory
                string fullPath = Path.GetFullPath(path);
                ImageSource shellIcon = ExtractShellItemIcon(fullPath, 64);
                if (shellIcon != null) return shellIcon;

                // 2. Fallback to Win32 associated HICON (32x32) without double-resampling
                Icon icon = Icon.ExtractAssociatedIcon(fullPath);
                if (icon == null) return null;
                try
                {
                    BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(
                        icon.Handle,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                finally
                {
                    icon.Dispose();
                }
            }
            catch
            {
                return null;
            }
        }

        internal static ImageSource GetWindowIconCached(string cacheKey, IntPtr hWnd, string exePath, string aumid)
        {
            lock (_windowIconCacheLock)
            {
                LinkedListNode<KeyValuePair<string, ImageSource>> node;
                if (_windowIconMap.TryGetValue(cacheKey, out node))
                {
                    _windowIconLru.Remove(node);
                    _windowIconLru.AddFirst(node);
                    return node.Value.Value;
                }
            }

            ImageSource src = null;
            // 1. MSIX / Store apps: fetch high-res official package icon via shell:AppsFolder\<AUMID>
            if (!string.IsNullOrEmpty(aumid))
            {
                src = ExtractShellItemIcon("shell:AppsFolder\\" + aumid, 64);
            }

            // 2. Standard Win32 executable icon
            if (src == null && !string.IsNullOrEmpty(exePath))
            {
                src = ExtractIconSource(exePath);
            }

            // 3. Fallback to window HICON
            if (src == null && hWnd != IntPtr.Zero)
            {
                try
                {
                    IntPtr hIcon = IntPtr.Zero;
                    IntPtr res;
                    if (SendMessageTimeout(hWnd, WM_GETICON, new IntPtr(1), IntPtr.Zero, SMTO_ABORTIFHUNG, 60, out res) != IntPtr.Zero && res != IntPtr.Zero)
                        hIcon = res;
                    else if (SendMessageTimeout(hWnd, WM_GETICON, new IntPtr(2), IntPtr.Zero, SMTO_ABORTIFHUNG, 60, out res) != IntPtr.Zero && res != IntPtr.Zero)
                        hIcon = res;
                    else if (SendMessageTimeout(hWnd, WM_GETICON, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, 60, out res) != IntPtr.Zero && res != IntPtr.Zero)
                        hIcon = res;
                    else
                    {
                        hIcon = GetClassLongPtr64(hWnd, -14); // GCLP_HICON
                        if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr64(hWnd, -34); // GCLP_HICONSM
                    }

                    if (hIcon != IntPtr.Zero)
                    {
                        BitmapSource bmp = Imaging.CreateBitmapSourceFromHIcon(
                            hIcon,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        bmp.Freeze();
                        src = bmp;
                    }
                }
                catch { }
            }

            if (src != null)
            {
                lock (_windowIconCacheLock)
                {
                    LinkedListNode<KeyValuePair<string, ImageSource>> existing;
                    if (_windowIconMap.TryGetValue(cacheKey, out existing))
                    {
                        _windowIconLru.Remove(existing);
                    }
                    LinkedListNode<KeyValuePair<string, ImageSource>> added =
                        _windowIconLru.AddFirst(new KeyValuePair<string, ImageSource>(cacheKey, src));
                    _windowIconMap[cacheKey] = added;

                    while (_windowIconLru.Count > MaxWindowIconCacheSize)
                    {
                        LinkedListNode<KeyValuePair<string, ImageSource>> oldest = _windowIconLru.Last;
                        if (oldest == null) break;
                        _windowIconMap.Remove(oldest.Value.Key);
                        _windowIconLru.RemoveLast();
                    }
                }
            }
            return src;
        }
    }
}
