using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Kora
{
    internal static partial class NativeMethods
    {
        private const uint MONITOR_DEFAULTTOPRIMARY = 0x00000001u;
        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002u;
        private const uint MONITORINFOF_PRIMARY = 0x00000001u;
        private const int MDT_EFFECTIVE_DPI = 0;

        internal struct DisplayMonitorInfo
        {
            public IntPtr Handle;
            public RECT BoundsPx;
            public RECT WorkAreaPx;
            public double DpiX;
            public double DpiY;
            public bool IsPrimary;
            public string DeviceName;
            public double LeftDip;
            public double TopDip;
            public double WidthDip;
            public double HeightDip;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEXW
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szDevice;
        }

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFOEXW lpmi);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        internal static DisplayMonitorInfo BuildDisplayMonitorInfo(
            IntPtr handle,
            RECT boundsPx,
            RECT workAreaPx,
            double dpiX,
            double dpiY,
            bool isPrimary,
            string deviceName)
        {
            double safeDpiX = (dpiX > 0.0 && !double.IsNaN(dpiX) && !double.IsInfinity(dpiX)) ? dpiX : 96.0;
            double safeDpiY = (dpiY > 0.0 && !double.IsNaN(dpiY) && !double.IsInfinity(dpiY)) ? dpiY : 96.0;
            double scaleX = safeDpiX / 96.0;
            double scaleY = safeDpiY / 96.0;

            int pxW = Math.Max(0, boundsPx.right - boundsPx.left);
            int pxH = Math.Max(0, boundsPx.bottom - boundsPx.top);

            DisplayMonitorInfo info = new DisplayMonitorInfo();
            info.Handle = handle;
            info.BoundsPx = boundsPx;
            info.WorkAreaPx = workAreaPx;
            info.DpiX = safeDpiX;
            info.DpiY = safeDpiY;
            info.IsPrimary = isPrimary;
            info.DeviceName = deviceName ?? "";
            info.LeftDip = boundsPx.left / scaleX;
            info.TopDip = boundsPx.top / scaleY;
            info.WidthDip = pxW / scaleX;
            info.HeightDip = pxH / scaleY;
            return info;
        }

        /// <summary>
        /// Converts a physical virtual-screen origin into DIPs relative to a reference DPI
        /// (e.g., primary/system DPI before a cross-monitor HWND has received WM_DPICHANGED).
        /// </summary>
        internal static void ComputeOriginDipForDpi(
            RECT boundsPx,
            double referenceDpiX,
            double referenceDpiY,
            out double leftDip,
            out double topDip)
        {
            double safeX = (referenceDpiX > 0.0 && !double.IsNaN(referenceDpiX) && !double.IsInfinity(referenceDpiX)) ? referenceDpiX : 96.0;
            double safeY = (referenceDpiY > 0.0 && !double.IsNaN(referenceDpiY) && !double.IsInfinity(referenceDpiY)) ? referenceDpiY : 96.0;
            leftDip = boundsPx.left / (safeX / 96.0);
            topDip = boundsPx.top / (safeY / 96.0);
        }

        internal static bool PositionWindowPhysical(IntPtr hwnd, int pxLeft, int pxTop, int pxWidth, int pxHeight, bool noZOrder)
        {
            if (hwnd == IntPtr.Zero || pxWidth <= 0 || pxHeight <= 0) return false;
            uint flags = SWP_NOACTIVATE;
            if (noZOrder) flags |= SWP_NOZORDER;
            return SetWindowPos(hwnd, noZOrder ? IntPtr.Zero : HWND_TOPMOST, pxLeft, pxTop, pxWidth, pxHeight, flags);
        }

        internal static bool MoveWindowOriginPhysical(IntPtr hwnd, int pxLeft, int pxTop)
        {
            if (hwnd == IntPtr.Zero) return false;
            return SetWindowPos(hwnd, IntPtr.Zero, pxLeft, pxTop, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private static void QueryMonitorDpiSafe(IntPtr hMonitor, out double dpiX, out double dpiY)
        {
            dpiX = 96.0;
            dpiY = 96.0;
            if (hMonitor == IntPtr.Zero) return;
            try
            {
                uint rawX;
                uint rawY;
                int hr = GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out rawX, out rawY);
                if (hr == 0 && rawX >= 48u && rawX <= 960u && rawY >= 48u && rawY <= 960u)
                {
                    dpiX = rawX;
                    dpiY = rawY;
                }
            }
            catch (DllNotFoundException)
            {
                dpiX = 96.0;
                dpiY = 96.0;
            }
            catch (EntryPointNotFoundException)
            {
                dpiX = 96.0;
                dpiY = 96.0;
            }
            catch
            {
                dpiX = 96.0;
                dpiY = 96.0;
            }
        }

        private static bool TryBuildMonitorInfo(IntPtr hMonitor, out DisplayMonitorInfo info)
        {
            info = new DisplayMonitorInfo();
            if (hMonitor == IntPtr.Zero) return false;
            try
            {
                MONITORINFOEXW mi = new MONITORINFOEXW();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEXW));
                if (!GetMonitorInfoW(hMonitor, ref mi))
                {
                    return false;
                }

                double dpiX;
                double dpiY;
                QueryMonitorDpiSafe(hMonitor, out dpiX, out dpiY);
                bool isPrimary = (mi.dwFlags & MONITORINFOF_PRIMARY) != 0u;
                info = BuildDisplayMonitorInfo(hMonitor, mi.rcMonitor, mi.rcWork, dpiX, dpiY, isPrimary, mi.szDevice);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static DisplayMonitorInfo BuildFallbackPrimaryMonitor()
        {
            int w = 0;
            int h = 0;
            try
            {
                w = GetSystemMetrics(0);
                h = GetSystemMetrics(1);
            }
            catch { }
            if (w <= 0) w = 1920;
            if (h <= 0) h = 1080;

            RECT bounds = new RECT();
            bounds.left = 0;
            bounds.top = 0;
            bounds.right = w;
            bounds.bottom = h;
            return BuildDisplayMonitorInfo(IntPtr.Zero, bounds, bounds, 96.0, 96.0, true, "PRIMARY");
        }

        public static List<DisplayMonitorInfo> GetAllMonitors()
        {
            List<DisplayMonitorInfo> results = new List<DisplayMonitorInfo>();
            try
            {
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr hMon, IntPtr hdc, ref RECT clipRect, IntPtr data)
                {
                    DisplayMonitorInfo info;
                    if (TryBuildMonitorInfo(hMon, out info))
                    {
                        if (info.IsPrimary)
                        {
                            results.Insert(0, info);
                        }
                        else
                        {
                            results.Add(info);
                        }
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception ex)
            {
                LogDebug("Monitors", "GetAllMonitors failed: " + ex.Message);
            }

            if (results.Count == 0)
            {
                results.Add(BuildFallbackPrimaryMonitor());
            }
            return results;
        }

        public static DisplayMonitorInfo GetPrimaryMonitor()
        {
            try
            {
                POINT origin = new POINT();
                origin.X = 0;
                origin.Y = 0;
                IntPtr hMon = MonitorFromPoint(origin, MONITOR_DEFAULTTOPRIMARY);
                DisplayMonitorInfo info;
                if (hMon != IntPtr.Zero && TryBuildMonitorInfo(hMon, out info) && info.IsPrimary)
                {
                    return info;
                }
            }
            catch { }

            List<DisplayMonitorInfo> all = GetAllMonitors();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].IsPrimary) return all[i];
            }
            return all.Count > 0 ? all[0] : BuildFallbackPrimaryMonitor();
        }

        public static DisplayMonitorInfo GetMonitorAtPoint(int pxX, int pxY)
        {
            try
            {
                POINT pt = new POINT();
                pt.X = pxX;
                pt.Y = pxY;
                IntPtr hMon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
                DisplayMonitorInfo info;
                if (hMon != IntPtr.Zero && TryBuildMonitorInfo(hMon, out info))
                {
                    return info;
                }
            }
            catch (Exception ex)
            {
                LogDebug("Monitors", "GetMonitorAtPoint failed: " + ex.Message);
            }
            return GetPrimaryMonitor();
        }

        public static DisplayMonitorInfo GetMonitorFromWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return GetPrimaryMonitor();
            try
            {
                IntPtr hMon = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
                DisplayMonitorInfo info;
                if (hMon != IntPtr.Zero && TryBuildMonitorInfo(hMon, out info))
                {
                    return info;
                }
            }
            catch (Exception ex)
            {
                LogDebug("Monitors", "GetMonitorFromWindow failed: " + ex.Message);
            }
            return GetPrimaryMonitor();
        }
    }
}
