using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kora
{
    internal static partial class NativeMethods
    {
        public static bool DebugLoggingEnabled { get; set; }
        private static readonly object _logLock = new object();

        public static void LogDebug(string category, string message)
        {
            if (!DebugLoggingEnabled) return;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kora");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "kora-debug.log");
                lock (_logLock)
                {
                    File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + category + "] " + message + "\r\n");
                }
            }
            catch { }
        }

        // DWM Rounded Corners & Dark Mode
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWCP_ROUND = 2;
        public const int DWMWCP_ROUNDSMALL = 3;

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        // SetWindowCompositionAttribute (Acrylic / BlurBehind — same approach as TranslucentTB)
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
            public int SizeOfData;
        }

        public const int WCA_ACCENT_POLICY = 19;

        [DllImport("user32.dll")]
        public static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        // Extended Window Styles
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        // Hotkeys
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint VK_SPACE = 0x20;

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        // Window management
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT bounds, int size);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr hWnd);

        public static bool TrySampleMaximizedTopBarColor(int barHeightPx, IntPtr selfPid, out byte r, out byte g, out byte b)
        {
            r = 0; g = 0; b = 0;
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;

                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0 || (IntPtr)pid == selfPid) return false;

                StringBuilder cls = new StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd")
                    return false;

                int screenW = GetSystemMetrics(0);
                int screenH = GetSystemMetrics(1);
                if (screenW <= 100 || screenH <= 100) return false;

                RECT rect;
                if (DwmGetWindowAttribute(fg, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf(typeof(RECT))) != 0
                    && !GetWindowRect(fg, out rect)) return false;

                // Adapt when the foreground window spans the top of the primary monitor right below the MenuBar
                bool spansTop = (rect.left <= 12 && rect.right >= screenW - 12 && rect.top <= barHeightPx + 12 && rect.bottom > barHeightPx + 80);
                if (!spansTop && !IsZoomed(fg)) return false;
                if (IsZoomed(fg) && (rect.right <= 0 || rect.left >= screenW)) return false;

                int sampleY = Math.Min(screenH - 1, Math.Max(barHeightPx + 4, rect.top + 4));
                int startX = (int)(screenW * 0.12);
                int stripW = Math.Max(32, (int)(screenW * 0.76));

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
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;

                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0 || (IntPtr)pid == selfPid) return false;

                StringBuilder cls = new StringBuilder(64);
                GetClassName(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd")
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

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        public const int SW_HIDE = 0;

        // AppBar (SHAppBarMessage) — reserves screen work area so desktop icons & maximized windows don't overlap MenuBar
        public const uint ABM_NEW = 0x00000000;
        public const uint ABM_REMOVE = 0x00000001;
        public const uint ABM_QUERYPOS = 0x00000002;
        public const uint ABM_SETPOS = 0x00000003;
        public const uint ABM_GETSTATE = 0x00000004;
        public const uint ABM_SETSTATE = 0x0000000A;
        public const int ABS_AUTOHIDE = 0x0000001;
        public const uint ABE_TOP = 1;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public int lParam;
        }

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint RegisterWindowMessage(string lpString);

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public static void RegisterTopAppBar(IntPtr hwnd, int heightPx, uint callbackMsg)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                APPBARDATA abd = new APPBARDATA();
                abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = hwnd;
                abd.uCallbackMessage = callbackMsg;
                SHAppBarMessage(ABM_NEW, ref abd);

                int screenW = GetSystemMetrics(0); // SM_CXSCREEN
                abd.uEdge = ABE_TOP;
                abd.rc.left = 0;
                abd.rc.top = 0;
                abd.rc.right = screenW;
                abd.rc.bottom = heightPx;

                SHAppBarMessage(ABM_QUERYPOS, ref abd);
                abd.rc.bottom = abd.rc.top + heightPx;
                SHAppBarMessage(ABM_SETPOS, ref abd);

                SetWindowPos(hwnd, HWND_TOPMOST, abd.rc.left, abd.rc.top, abd.rc.right - abd.rc.left, abd.rc.bottom - abd.rc.top, SWP_NOACTIVATE | SWP_SHOWWINDOW);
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

        public static string GetStateFilePath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kora");
            return Path.Combine(dir, "original-taskbar-state.txt");
        }

        internal static int LoadOrCaptureOriginalTaskbarState(string path, Func<int> readState)
        {
            try
            {
                string raw = null;
                try { raw = File.ReadAllText(path); }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
                if (raw != null)
                {
                    int saved;
                    if (int.TryParse(raw.Trim(), out saved) && saved >= 0 && saved <= 3) return saved;
                    LogDebug("Taskbar", "Invalid snapshot; leaving it untouched.");
                    return -1;
                }

                int current = readState();
                if (current < 0 || current > 3) return -1;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.WriteByte((byte)('0' + current));
                    stream.Flush(true);
                }
                return current;
            }
            catch (Exception ex)
            {
                LogDebug("Taskbar", "Could not read or save snapshot: " + ex.Message);
                return -1;
            }
        }

        public static void ClearSavedTaskbarStateFile()
        {
            try
            {
                string path = GetStateFilePath();
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        public static int GetTaskbarState()
        {
            try
            {
                IntPtr primary = FindExplorerTaskbar();
                if (primary != IntPtr.Zero)
                {
                    APPBARDATA abd = new APPBARDATA();
                    abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                    abd.hWnd = primary;
                    return (int)SHAppBarMessage(ABM_GETSTATE, ref abd);
                }
            }
            catch { }
            return -1;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public int cbSize, flags;
            public IntPtr active, focus, capture, menuOwner, moveSize, caret;
            public RECT caretRect;
        }

        public const byte VK_LWIN = 0x5B;
        public const byte VK_B = 0x42;
        public const uint KEYEVENTF_KEYUP = 0x0002;

        public static bool IsCursorOrFocusOnTaskbarArea()
        {
            try
            {
                POINT pt;
                if (GetCursorPos(out pt))
                {
                    int screenH = GetSystemMetrics(1); // SM_CYSCREEN
                    // Keep taskbar open while cursor is near bottom taskbar or tray overflow area
                    if (pt.X >= 0 && pt.X < GetSystemMetrics(0)
                        && pt.Y >= screenH - 160 && pt.Y < screenH) return true;
                }

                IntPtr fg = GetForegroundWindow();
                if (fg != IntPtr.Zero)
                {
                    StringBuilder cls = new StringBuilder(128);
                    GetClassName(fg, cls, cls.Capacity);
                    string c = cls.ToString();
                    if (c == "Shell_TrayWnd"
                        || c == "Shell_SecondaryTrayWnd"
                        || c == "TopLevelWindowForOverflowXamlIsland"
                        || c == "NotifyIconOverflowWindow")
                    {
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static System.Windows.Threading.DispatcherTimer _trayActivation;

        public static void CancelTrayActivation()
        {
            if (_trayActivation == null) return;
            _trayActivation.Stop();
            _trayActivation = null;
        }

        public static void OpenSystemTrayOverflow()
        {
            if (_trayActivation != null) return;
            IntPtr tray = FindExplorerTaskbar();
            if (tray == IntPtr.Zero || !IsWindowVisible(tray) || !IsWindowEnabled(tray)) return;
            keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
            keybd_event(VK_B, 0, 0, UIntPtr.Zero);
            keybd_event(VK_B, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);

            var elapsed = Stopwatch.StartNew();
            _trayActivation = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
            _trayActivation.Tick += delegate
            {
                CancelTrayActivation();
                if (elapsed.ElapsedMilliseconds > 500) return;
                if (FindExplorerTaskbar() != tray || !IsWindowVisible(tray) || !IsWindowEnabled(tray)) return;
                GUITHREADINFO info = new GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(GUITHREADINFO)) };
                if (!GetGUIThreadInfo(0, ref info) || info.active != tray || info.focus == IntPtr.Zero) return;
                if (info.focus != tray && !IsChild(tray, info.focus)) return;
                uint trayPid, focusPid;
                GetWindowThreadProcessId(tray, out trayPid);
                GetWindowThreadProcessId(info.focus, out focusPid);
                if (trayPid == 0 || trayPid != focusPid || GetForegroundWindow() != tray) return;

                // Target the verified HWND so a focus change cannot redirect Enter into another app.
                IntPtr enter = new IntPtr(0x0D);
                if (PostMessage(info.focus, 0x0100, enter, new IntPtr(0x001C0001)))
                    PostMessage(info.focus, 0x0101, enter, new IntPtr(unchecked((int)0xC01C0001)));
            };
            _trayActivation.Start();
        }

        public static IntPtr FindExplorerTaskbar()
        {
            uint shellPid;
            if (GetWindowThreadProcessId(GetShellWindow(), out shellPid) == 0 || shellPid == 0)
                return IntPtr.Zero;
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == shellPid) return h;
            }
            return IntPtr.Zero;
        }

        public static void EnsureTaskbarHidden()
        {
            try
            {
                IntPtr primary = FindExplorerTaskbar();
                if (primary != IntPtr.Zero && IsWindowVisible(primary))
                {
                    ShowWindow(primary, SW_HIDE);
                }
                IntPtr secondary = IntPtr.Zero;
                while ((secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                {
                    if (IsWindowVisible(secondary)) ShowWindow(secondary, SW_HIDE);
                }
            }
            catch { }
        }

        public static bool ForceRestoreTaskbarState(int state)
        {
            if (state < 0 || state > 3) return false;
            try
            {
                IntPtr primary = FindExplorerTaskbar();
                if (primary == IntPtr.Zero)
                {
                    LogDebug("TaskbarRestore", "Primary Shell_TrayWnd not found.");
                    return false;
                }

                EnableWindow(primary, true);
                APPBARDATA abd = new APPBARDATA();
                abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = primary;
                abd.lParam = state;
                SHAppBarMessage(ABM_SETSTATE, ref abd);
                ShowWindow(primary, SW_SHOW);

                bool secondaryReady = true;
                IntPtr secondary = IntPtr.Zero;
                while ((secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                {
                    EnableWindow(secondary, true);
                    ShowWindow(secondary, SW_SHOW);
                    secondaryReady &= IsWindowVisible(secondary) && IsWindowEnabled(secondary);
                }

                int actual = (int)SHAppBarMessage(ABM_GETSTATE, ref abd);
                bool restored = secondaryReady && FindExplorerTaskbar() == primary
                    && IsWindowVisible(primary) && IsWindowEnabled(primary)
                    && (actual & ABS_AUTOHIDE) == (state & ABS_AUTOHIDE);
                if (!restored)
                {
                    LogDebug("TaskbarRestore", "Verification failed. Expected state=" + state + ", actual=" + actual);
                }
                return restored;
            }
            catch (Exception ex)
            {
                LogDebug("TaskbarRestore", "Exception: " + ex.Message);
                return false;
            }
        }

        public static bool ForceRestoreTaskbarStateWithRetry(int state, int maxAttempts, int delayMs)
        {
            if (state < 0 || state > 3) return false;
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                if (ForceRestoreTaskbarState(state)) return true;
                if (attempt < maxAttempts && delayMs > 0)
                {
                    System.Threading.Thread.Sleep(delayMs);
                }
            }
            LogDebug("TaskbarRestore", "Failed after " + maxAttempts + " attempts; preserving state backup file.");
            return false;
        }

        public static bool TryHideTaskbar(int originalState)
        {
            if (originalState < 0 || originalState > 3) return false;
            try
            {
                IntPtr primary = FindExplorerTaskbar();
                if (primary == IntPtr.Zero) return false;
                APPBARDATA abd = new APPBARDATA();
                abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = primary;
                abd.lParam = originalState | ABS_AUTOHIDE;
                SHAppBarMessage(ABM_SETSTATE, ref abd);
                ShowWindow(primary, SW_HIDE);
                EnableWindow(primary, false);

                IntPtr secondary = IntPtr.Zero;
                while ((secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                {
                    ShowWindow(secondary, SW_HIDE);
                    EnableWindow(secondary, false);
                }
                return true;
            }
            catch (Exception ex)
            {
                LogDebug("Taskbar", ex.Message);
                return false;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern int GetWindowTextLength(IntPtr hWnd);

        public const int SW_RESTORE = 9;
        public const int SW_MINIMIZE = 6;
        public const int SW_SHOW = 5;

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

        // Apply Acrylic / Blur glass backdrop + optional rounded corners
        public static void ApplyGlassEffect(Window window, AccentState state, uint abgrTint, bool roundCorners, bool hideFromAltTab)
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            if (hideFromAltTab)
            {
                int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW);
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
                accent.AccentFlags = 2;
                accent.GradientColor = abgrTint;

                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    WindowCompositionAttributeData data = new WindowCompositionAttributeData();
                    data.Attribute = WCA_ACCENT_POLICY;
                    data.SizeOfData = size;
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

        public static string GetActiveProcessFriendlyName(IntPtr excludePid)
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return "Finder";

                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0 || (IntPtr)pid == excludePid) return "Kora";

                string name;
                using (Process proc = Process.GetProcessById((int)pid))
                {
                    name = proc.ProcessName;
                }
                if (string.Equals(name, "explorer", StringComparison.OrdinalIgnoreCase)) return "Finder";
                if (string.Equals(name, "msedge", StringComparison.OrdinalIgnoreCase)) return "Edge";
                if (string.Equals(name, "chrome", StringComparison.OrdinalIgnoreCase)) return "Chrome";
                if (string.Equals(name, "Code", StringComparison.OrdinalIgnoreCase)) return "VS Code";
                if (string.Equals(name, "Weixin", StringComparison.OrdinalIgnoreCase)) return "WeChat";
                if (string.Equals(name, "WindowsTerminal", StringComparison.OrdinalIgnoreCase)) return "Terminal";
                if (string.Equals(name, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                {
                    int len = GetWindowTextLength(fg);
                    if (len > 0)
                    {
                        StringBuilder sb = new StringBuilder(len + 1);
                        GetWindowText(fg, sb, sb.Capacity);
                        string title = sb.ToString();
                        if (!string.IsNullOrEmpty(title)) return title.Length > 24 ? title.Substring(0, 24) + "…" : title;
                    }
                }
                return name;
            }
            catch
            {
                return "Finder";
            }
        }

        public static HashSet<string> GetRunningProcessNames()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Process[] procs = Process.GetProcesses();
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        if (procs[i].MainWindowHandle != IntPtr.Zero)
                        {
                            set.Add(procs[i].ProcessName);
                        }
                    }
                    catch { }
                    finally
                    {
                        try { procs[i].Dispose(); } catch { }
                    }
                }
            }
            catch { }
            return set;
        }

        public static bool FocusOrRestoreProcess(string processName)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName(processName);
                try
                {
                    for (int i = 0; i < procs.Length; i++)
                    {
                        IntPtr hWnd = procs[i].MainWindowHandle;
                        if (hWnd != IntPtr.Zero)
                        {
                            if (IsIconic(hWnd))
                            {
                                ShowWindow(hWnd, SW_RESTORE);
                            }
                            else if (GetForegroundWindow() == hWnd)
                            {
                                ShowWindow(hWnd, SW_MINIMIZE);
                                return true;
                            }
                            SetForegroundWindow(hWnd);
                            return true;
                        }
                    }
                }
                finally
                {
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try { procs[i].Dispose(); } catch { }
                    }
                }
            }
            catch { }
            return false;
        }

        public static ImageSource ExtractIconSource(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                Icon icon = Icon.ExtractAssociatedIcon(path);
                if (icon == null) return null;
                try
                {
                    BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(
                        icon.Handle,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromWidthAndHeight(64, 64));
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
    }

    internal class SystemMonitor
    {
        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private bool _hasPrev;

        public double CpuPercent { get; private set; }
        public uint MemoryPercent { get; private set; }
        public double UsedMemoryGB { get; private set; }
        public double TotalMemoryGB { get; private set; }
        public int BatteryPercent { get; private set; }
        public bool IsCharging { get; private set; }
        public bool HasBattery { get; private set; }

        public void Update()
        {
            // CPU
            NativeMethods.FILETIME idleFt, kernelFt, userFt;
            if (NativeMethods.GetSystemTimes(out idleFt, out kernelFt, out userFt))
            {
                ulong idle = idleFt.ToUInt64();
                ulong kernel = kernelFt.ToUInt64();
                ulong user = userFt.ToUInt64();
                if (_hasPrev)
                {
                    ulong idleDiff = idle - _prevIdle;
                    ulong sysDiff = (kernel - _prevKernel) + (user - _prevUser);
                    if (sysDiff > 0)
                    {
                        double pct = (1.0 - (double)idleDiff / sysDiff) * 100.0;
                        if (pct < 0) pct = 0;
                        if (pct > 100) pct = 100;
                        CpuPercent = pct;
                    }
                }
                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasPrev = true;
            }

            // Memory
            NativeMethods.MEMORYSTATUSEX mem = new NativeMethods.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
            if (NativeMethods.GlobalMemoryStatusEx(ref mem))
            {
                MemoryPercent = mem.dwMemoryLoad;
                TotalMemoryGB = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                UsedMemoryGB = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
            }

            // Battery
            NativeMethods.SYSTEM_POWER_STATUS pwr;
            if (NativeMethods.GetSystemPowerStatus(out pwr))
            {
                HasBattery = (pwr.BatteryFlag & 128) == 0 && pwr.BatteryLifePercent <= 100;
                BatteryPercent = pwr.BatteryLifePercent <= 100 ? pwr.BatteryLifePercent : 100;
                IsCharging = pwr.ACLineStatus == 1;
            }
        }
    }
}
