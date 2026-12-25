using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace Kora
{
    internal static partial class NativeMethods
    {
        public const long MaxLogFileBytes = 2 * 1024 * 1024;
        private static volatile bool _redactTrayTooltips = true;

        public static bool DebugLoggingEnabled { get; set; }
        public static bool RedactTrayTooltips
        {
            get { return _redactTrayTooltips; }
            set { _redactTrayTooltips = value; }
        }
        private static readonly object _logLock = new object();

        internal static void AppendLogLineWithRotation(string path, string line, object syncLock, long maxBytes)
        {
            if (string.IsNullOrEmpty(path) || line == null) return;
            long limit = maxBytes > 0 ? maxBytes : MaxLogFileBytes;
            object gate = syncLock ?? _logLock;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                lock (gate)
                {
                    FileInfo info = new FileInfo(path);
                    if (info.Exists && info.Length >= limit)
                    {
                        string backup = path + ".1";
                        if (File.Exists(backup)) File.Delete(backup);
                        File.Move(path, backup);
                    }
                    File.AppendAllText(path, line, Encoding.UTF8);
                }
            }
            catch { }
        }

        public static void LogDebug(string category, string message)
        {
            if (!DebugLoggingEnabled) return;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kora");
                string path = Path.Combine(dir, "kora-debug.log");
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + category + "] " + message + "\r\n";
                AppendLogLineWithRotation(path, line, _logLock, MaxLogFileBytes);
            }
            catch { }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHEmptyRecycleBinW(IntPtr hwnd, string pszRootPath, uint dwFlags);

        /// <summary>
        /// Opens the native Windows Recycle Bin confirmation dialog to empty the Recycle Bin.
        /// Never passes SHERB_NOCONFIRMATION so user files are never silently deleted.
        /// </summary>
        public static bool EmptyRecycleBin(IntPtr ownerHwnd)
        {
            try
            {
                return SHEmptyRecycleBinW(ownerHwnd, null, 0u) == 0;
            }
            catch (Exception ex)
            {
                LogDebug("RecycleBin", ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Resolves a Windows system executable to its full trusted path under System32 or Windows
        /// to prevent untrusted search path hijacking (CWE-426).
        /// </summary>
        public static string GetSystemExePath(string exeName)
        {
            if (string.IsNullOrWhiteSpace(exeName)) return exeName;
            try
            {
                string sysCandidate = Path.Combine(Environment.SystemDirectory, exeName);
                if (File.Exists(sysCandidate)) return sysCandidate;
                string winCandidate = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), exeName);
                if (File.Exists(winCandidate)) return winCandidate;
            }
            catch { }
            return exeName;
        }

        // DWM Rounded Corners & Dark Mode
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWCP_ROUND = 2;
        public const int DWMWCP_ROUNDSMALL = 3;

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        // SetWindowCompositionAttribute (Acrylic / BlurBehind)
        [StructLayout(LayoutKind.Sequential)]
        public struct AccentPolicy
        {
            public AccentState AccentState;
            public uint AccentFlags;
            public uint GradientColor; // ABGR
            public uint AnimationId;
        }

        public enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_GRADIENT = 1,
            ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4,
            ACCENT_INVALID_STATE = 5
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public IntPtr SizeOfData;
        }

        public const int WCA_ACCENT_POLICY = 19;

        [DllImport("user32.dll")]
        public static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        // Extended Window Styles & Messages
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_APPWINDOW = 0x00040000;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        public const int DWMWA_CLOAKED = 14;
        public const uint GW_HWNDNEXT = 2;
        public const uint GW_OWNER = 4;
        public const uint WM_CLOSE = 0x0010;
        public const uint WM_GETICON = 0x007F;
        public const int WM_DPICHANGED = 0x02E0;
        public const uint WM_APPCOMMAND = 0x0319;
        public const int APPCOMMAND_MEDIA_NEXTTRACK = 11;
        public const int APPCOMMAND_MEDIA_PREVIOUSTRACK = 12;
        public const int APPCOMMAND_MEDIA_PLAY_PAUSE = 14;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        public const int SW_HIDE = 0;
        public const int SW_SHOW = 5;
        public const int SW_MINIMIZE = 6;
        public const int SW_RESTORE = 9;

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT bounds, int size);

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
            uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
        private static extern IntPtr GetClassLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        // Hotkeys
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint VK_SPACE = 0x20;
        public const uint VK_R = 0x52;

        public static string FormatHotkeyDisplay(uint modifiers, uint vk)
        {
            if (vk == 0) return "";
            System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
            if ((modifiers & MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((modifiers & MOD_ALT) != 0) parts.Add("Alt");
            if ((modifiers & MOD_SHIFT) != 0) parts.Add("Shift");
            if ((modifiers & MOD_WIN) != 0) parts.Add("Win");

            string keyName;
            if (vk == 0x20) keyName = "Space";
            else if (vk == 0x09) keyName = "Tab";
            else if (vk == 0x0D) keyName = "Enter";
            else if (vk == 0x1B) keyName = "Esc";
            else if (vk == 0x08) keyName = "Backspace";
            else if (vk == 0x2E) keyName = "Delete";
            else if (vk == 0xC0) keyName = "`";
            else if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A)) keyName = ((char)vk).ToString();
            else if (vk >= 0x70 && vk <= 0x87) keyName = "F" + (vk - 0x70 + 1);
            else keyName = ((System.Windows.Forms.Keys)vk).ToString();

            parts.Add(keyName);
            return string.Join("+", parts.ToArray());
        }

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        // Window geometry & input
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint RegisterWindowMessage(string lpString);

        // AppBar (SHAppBarMessage)
        public const uint ABM_NEW = 0x00000000;
        public const uint ABM_REMOVE = 0x00000001;
        public const uint ABM_QUERYPOS = 0x00000002;
        public const uint ABM_SETPOS = 0x00000003;
        public const uint ABM_GETSTATE = 0x00000004;
        public const uint ABM_SETSTATE = 0x0000000A;
        public const int ABS_AUTOHIDE = 0x0000001;
        public const uint ABE_TOP = 1;
        public const int ABN_POSCHANGED = 1;
        public const int ABN_FULLSCREENAPP = 2;

        [StructLayout(LayoutKind.Sequential)]
        public struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        private static RECT GetPrimaryMonitorBoundsPx()
        {
            RECT bounds = new RECT();
            bounds.left = 0;
            bounds.top = 0;
            bounds.right = GetSystemMetrics(0); // SM_CXSCREEN
            bounds.bottom = GetSystemMetrics(1); // SM_CYSCREEN
            return bounds;
        }

        public static bool RegisterTopAppBar(IntPtr hwnd, int heightPx, uint callbackMsg)
        {
            return RegisterTopAppBar(hwnd, heightPx, callbackMsg, true);
        }

        public static bool RegisterTopAppBar(IntPtr hwnd, int heightPx, uint callbackMsg, bool forceTopmost)
        {
            return RegisterTopAppBarForMonitor(hwnd, GetPrimaryMonitorBoundsPx(), heightPx, callbackMsg, forceTopmost);
        }

        public static bool RegisterTopAppBarForMonitor(IntPtr hwnd, RECT monitorBoundsPx, int heightPx, uint callbackMsg, bool forceTopmost)
        {
            if (hwnd == IntPtr.Zero) return false;
            try
            {
                APPBARDATA abd = new APPBARDATA();
                abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = hwnd;
                abd.uCallbackMessage = callbackMsg;
                if (SHAppBarMessage(ABM_NEW, ref abd) == UIntPtr.Zero)
                    return false;

                PositionTopAppBarForMonitor(hwnd, monitorBoundsPx, heightPx, forceTopmost);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void PositionTopAppBar(IntPtr hwnd, int heightPx)
        {
            if (hwnd == IntPtr.Zero) return;
            bool keepTopmost = (GetWindowLong(hwnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
            PositionTopAppBarForMonitor(hwnd, GetPrimaryMonitorBoundsPx(), heightPx, keepTopmost);
        }

        public static void PositionTopAppBarForMonitor(IntPtr hwnd, RECT monitorBoundsPx, int heightPx, bool forceTopmost)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int safeHeight = Math.Max(1, heightPx);
                int monitorW = monitorBoundsPx.right - monitorBoundsPx.left;
                if (monitorW <= 0) return;

                APPBARDATA abd = new APPBARDATA();
                abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = hwnd;
                abd.uEdge = ABE_TOP;
                abd.rc.left = monitorBoundsPx.left;
                abd.rc.top = monitorBoundsPx.top;
                abd.rc.right = monitorBoundsPx.right;
                abd.rc.bottom = monitorBoundsPx.top + safeHeight;

                SHAppBarMessage(ABM_QUERYPOS, ref abd);
                abd.rc.bottom = abd.rc.top + safeHeight;
                SHAppBarMessage(ABM_SETPOS, ref abd);

                int w = abd.rc.right - abd.rc.left;
                int h = abd.rc.bottom - abd.rc.top;
                if (w <= 0 || h <= 0) return;

                uint flags = SWP_NOACTIVATE | SWP_SHOWWINDOW;
                if (!forceTopmost) flags |= SWP_NOZORDER;
                SetWindowPos(hwnd, forceTopmost ? HWND_TOPMOST : IntPtr.Zero, abd.rc.left, abd.rc.top, w, h, flags);
            }
            catch { }
        }

        public static void UnregisterAppBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                APPBARDATA abd = new APPBARDATA();
                abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = hwnd;
                SHAppBarMessage(ABM_REMOVE, ref abd);
            }
            catch { }
        }

        /// <summary>
        /// Dispatches a WM_APPCOMMAND media control message directly via SendMessageTimeout
        /// without synthesizing virtual keyboard events (never HWND_BROADCAST).
        /// </summary>
        public static bool SendAppCommand(int appCommand)
        {
            if (appCommand <= 0) return false;
            try
            {
                IntPtr target = IntPtr.Zero;
                try
                {
                    using (System.Diagnostics.Process self = System.Diagnostics.Process.GetCurrentProcess())
                    {
                        target = FindEffectiveForegroundWindow((IntPtr)self.Id);
                    }
                }
                catch { }

                if (target == IntPtr.Zero)
                {
                    target = GetForegroundWindow();
                }
                if (target == IntPtr.Zero)
                {
                    target = GetShellWindow();
                }
                if (target == IntPtr.Zero) return false;

                IntPtr lParam = new IntPtr((appCommand & 0x0FFF) << 16);
                IntPtr result;
                IntPtr sent = SendMessageTimeout(
                    target,
                    WM_APPCOMMAND,
                    target,
                    lParam,
                    SMTO_ABORTIFHUNG,
                    400u,
                    out result);

                if (sent == IntPtr.Zero)
                {
                    IntPtr shell = GetShellWindow();
                    if (shell != IntPtr.Zero && shell != target)
                    {
                        sent = SendMessageTimeout(
                            shell,
                            WM_APPCOMMAND,
                            shell,
                            lParam,
                            SMTO_ABORTIFHUNG,
                            400u,
                            out result);
                    }
                }
                return sent != IntPtr.Zero;
            }
            catch (Exception ex)
            {
                LogDebug("AppCommand", ex.Message);
                return false;
            }
        }

        // System metrics: Power / Memory / CPU
        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll")]
        public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [StructLayout(LayoutKind.Sequential)]
        public struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
            public ulong ToUInt64()
            {
                return ((ulong)dwHighDateTime << 32) | dwLowDateTime;
            }
        }

        [DllImport("kernel32.dll")]
        public static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

        internal static bool ShouldAdaptTopBar(RECT rect, bool isZoomed, int barHeightPx, int screenW, int screenH)
        {
            if (screenW <= 100 || screenH <= 100) return false;
            if (rect.right <= 0 || rect.left >= screenW || rect.bottom <= 0 || rect.top >= screenH) return false;

            int horizOverlap = Math.Min(rect.right, screenW) - Math.Max(rect.left, 0);
            if (horizOverlap <= screenW / 2) return false;

            // Adapt when the foreground window covers the top edge of the primary monitor below the MenuBar
            bool spansTop = (rect.left <= 12 && rect.right >= screenW - 12
                && rect.top <= barHeightPx + 12 && rect.bottom > barHeightPx + 80);
            if (spansTop) return true;

            if (isZoomed && rect.top <= barHeightPx + 16 && rect.bottom > barHeightPx + 80)
                return true;

            return false;
        }

        internal static bool IsShellOverlayClass(string cls)
        {
            if (string.IsNullOrEmpty(cls)) return false;
            return cls == "Shell_TrayWnd"
                || cls == "Shell_SecondaryTrayWnd"
                || cls == "Windows.UI.Core.CoreWindow"
                || cls == "PopupHost"
                || cls == "Xaml_WindowedPopupClass"
                || cls == "ForegroundStaging"
                || cls == "EdgeUiInputTopWndClass"
                || cls == "TopLevelWindowForOverflowXamlIsland"
                || cls == "NotifyIconOverflowWindow"
                || cls == "Shell_InputSwitchTopLevelWindow"
                || cls == "ApplicationManager_DesktopShellWindow"
                || cls == "DummyDWMListenerWindow";
        }

        internal static bool IsDesktopShellClass(string cls)
        {
            return cls == "Progman" || cls == "WorkerW";
        }

        /// <summary>
        /// Returns the foreground window, or if Kora itself is foreground (e.g. Spotlight / Control Center open),
        /// walks down the Z-order to find the topmost visible non-Kora application window underneath.
        /// </summary>
        internal static IntPtr FindEffectiveForegroundWindow(IntPtr selfPid)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return IntPtr.Zero;

            uint selfPidVal = unchecked((uint)selfPid.ToInt64());
            uint pid;
            GetWindowThreadProcessId(fg, out pid);
            if (pid != 0 && pid != selfPidVal) return fg;

            // Walk down Z-order below Kora's own windows to keep underlying app state stable
            IntPtr cur = GetWindow(fg, GW_HWNDNEXT);
            StringBuilder cls = new StringBuilder(64);
            int guard = 0;
            while (cur != IntPtr.Zero && guard++ < 200)
            {
                if (IsWindowVisible(cur) && !IsIconic(cur))
                {
                    uint cpid;
                    GetWindowThreadProcessId(cur, out cpid);
                    if (cpid != 0 && cpid != selfPidVal)
                    {
                        int exStyle = GetWindowLong(cur, GWL_EXSTYLE);
                        bool hasAppWindow = (exStyle & WS_EX_APPWINDOW) != 0;
                        bool eligibleStyle = hasAppWindow
                            || ((exStyle & WS_EX_TOOLWINDOW) == 0 && (exStyle & WS_EX_NOACTIVATE) == 0);
                        if (eligibleStyle)
                        {
                            int cloaked = 0;
                            if (DwmGetWindowAttribute(cur, DWMWA_CLOAKED, out cloaked, sizeof(int)) != 0 || cloaked == 0)
                            {
                                cls.Length = 0;
                                GetClassName(cur, cls, cls.Capacity);
                                if (!IsShellOverlayClass(cls.ToString()))
                                {
                                    RECT bounds;
                                    bool hasBounds = DwmGetWindowAttribute(cur, DWMWA_EXTENDED_FRAME_BOUNDS, out bounds, Marshal.SizeOf(typeof(RECT))) == 0
                                        || GetWindowRect(cur, out bounds);
                                    if (!hasBounds || (bounds.right - bounds.left > 10 && bounds.bottom - bounds.top > 10))
                                    {
                                        return cur;
                                    }
                                }
                            }
                        }
                    }
                }
                cur = GetWindow(cur, GW_HWNDNEXT);
            }
            return IntPtr.Zero;
        }

        public static bool TrySampleMaximizedTopBarColor(int barHeightPx, IntPtr selfPid, out byte r, out byte g, out byte b)
        {
            r = 0; g = 0; b = 0;
            try
            {
                IntPtr fg = FindEffectiveForegroundWindow(selfPid);
                if (fg == IntPtr.Zero) return false;

                StringBuilder cls = new StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (IsDesktopShellClass(c) || IsShellOverlayClass(c))
                    return false;

                int screenW = GetSystemMetrics(0);
                int screenH = GetSystemMetrics(1);

                RECT rect;
                if (DwmGetWindowAttribute(fg, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf(typeof(RECT))) != 0
                    && !GetWindowRect(fg, out rect)) return false;

                if (!ShouldAdaptTopBar(rect, IsZoomed(fg), barHeightPx, screenW, screenH))
                    return false;

                int sampleY = Math.Min(screenH - 1, Math.Max(barHeightPx + 4, rect.top + 4));
                int startX = (int)(screenW * 0.12);
                int stripW = Math.Min(screenW - startX, Math.Max(32, (int)(screenW * 0.76)));
                if (stripW <= 0) return false;

                using (Bitmap strip = new Bitmap(stripW, 1, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (Graphics gr = Graphics.FromImage(strip))
                    {
                        gr.CopyFromScreen(startX, sampleY, 0, 0, new System.Drawing.Size(stripW, 1), CopyPixelOperation.SourceCopy);
                    }

                    const int count = 15;
                    byte[] rs = new byte[count];
                    byte[] gs = new byte[count];
                    byte[] bs = new byte[count];
                    for (int i = 0; i < count; i++)
                    {
                        int x = (int)((stripW - 1) * (i / (double)(count - 1)));
                        System.Drawing.Color px = strip.GetPixel(x, 0);
                        rs[i] = px.R;
                        gs[i] = px.G;
                        bs[i] = px.B;
                    }
                    Array.Sort(rs);
                    Array.Sort(gs);
                    Array.Sort(bs);
                    r = rs[count / 2];
                    g = gs[count / 2];
                    b = bs[count / 2];
                    return true;
                }
            }
            catch (Exception ex)
            {
                LogDebug("AdaptiveColor", ex.Message);
                return false;
            }
        }

        internal static bool OverlapsDock(RECT window, RECT dock)
        {
            return window.right - window.left > 10 && window.bottom - window.top > 10
                && window.left < dock.right && window.right > dock.left
                && window.top < dock.bottom && window.bottom > dock.top;
        }

        public static bool IsForegroundOverlappingDock(RECT dock, IntPtr selfPid)
        {
            try
            {
                IntPtr fg = FindEffectiveForegroundWindow(selfPid);
                if (fg == IntPtr.Zero) return false;

                StringBuilder cls = new StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (IsDesktopShellClass(c) || IsShellOverlayClass(c))
                    return false;

                RECT r;
                if (DwmGetWindowAttribute(fg, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) != 0
                    && !GetWindowRect(fg, out r)) return false;
                return OverlapsDock(r, dock);
            }
            catch (Exception ex)
            {
                LogDebug("DockOverlap", ex.Message);
            }
            return false;
        }

        public static void ApplyGlassEffect(Window window, AccentState state, uint abgrTint, bool roundCorners, bool hideFromAltTab)
        {
            ApplyGlassEffect(window, state, abgrTint, roundCorners, hideFromAltTab, false);
        }

        // Apply Acrylic / Blur glass backdrop + optional rounded corners + WS_EX_TOOLWINDOW / WS_EX_NOACTIVATE
        public static void ApplyGlassEffect(Window window, AccentState state, uint abgrTint, bool roundCorners, bool hideFromAltTab, bool noActivate)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            if (hideFromAltTab || noActivate)
            {
                int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                int newStyle = exStyle;
                if (hideFromAltTab) newStyle = (newStyle | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
                if (noActivate) newStyle |= WS_EX_NOACTIVATE;
                if (newStyle != exStyle) SetWindowLong(hwnd, GWL_EXSTYLE, newStyle);
            }

            try
            {
                int dark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
            }
            catch { }

            if (roundCorners)
            {
                try
                {
                    int pref = DWMWCP_ROUND;
                    DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
                }
                catch { }
            }

            try
            {
                AccentPolicy accent = new AccentPolicy();
                accent.AccentState = state;
                accent.AccentFlags = state == AccentState.ACCENT_DISABLED ? 0u : 2u;
                accent.GradientColor = abgrTint;

                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    WindowCompositionAttributeData data = new WindowCompositionAttributeData();
                    data.Attribute = WCA_ACCENT_POLICY;
                    data.SizeOfData = new IntPtr(size);
                    data.Data = ptr;
                    SetWindowCompositionAttribute(hwnd, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch { }
        }

        public static uint PackABGR(byte a, byte r, byte g, byte b)
        {
            return ((uint)a << 24) | ((uint)b << 16) | ((uint)g << 8) | r;
        }
    }
}
