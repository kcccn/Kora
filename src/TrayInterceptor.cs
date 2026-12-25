using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kora
{
    internal class TrayIconItem
    {
        public string Key { get; set; }
        public IntPtr HWnd { get; set; }
        public uint UId { get; set; }
        public Guid GuidItem { get; set; }
        public uint ProcessId { get; set; }
        public uint CallbackMessage { get; set; }
        public uint Version { get; set; }
        public bool Hidden { get; set; }
        public string Tip { get; set; }
        public ImageSource Icon { get; set; }
        internal bool FallbackQueued;
    }

    /// <summary>
    /// Lightweight, TranslucentTB/Catime-style pure-C# WM_COPYDATA Shell_TrayWnd proxy.
    /// Captures live Shell_NotifyIcon registrations from running apps and forwards every message
    /// straight to the real Windows Explorer Shell_TrayWnd with a bounded timeout.
    /// Zero DLL injection, zero unsafe code, zero hooks.
    /// </summary>
    internal class TrayInterceptor : IDisposable
    {
        private const uint WM_COPYDATA = 0x004A;
        private const int NIM_ADD = 0;
        private const int NIM_MODIFY = 1;
        private const int NIM_DELETE = 2;
        private const int NIM_SETVERSION = 4;

        private const uint NIF_MESSAGE = 0x00000001;
        private const uint NIF_ICON = 0x00000002;
        private const uint NIF_TIP = 0x00000004;
        private const uint NIF_STATE = 0x00000008;
        private const uint NIF_GUID = 0x00000020;
        private const int NIS_HIDDEN = 0x00000001;

        private const uint NOTIFYICON_VERSION_4 = 4;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_CONTEXTMENU = 0x007B;
        private const int NIN_SELECT = 0x0400;
        private const int LeftClickFallbackDelayMs = 160;

        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const uint MSGFLT_ALLOW = 1;
        private const int ERROR_ACCESS_DENIED = 5;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct COPYDATASTRUCT
        {
            public IntPtr dwData;
            public int cbData;
            public IntPtr lpData;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string lpModuleName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassExW(ref WNDCLASSEX lpwcx);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(
            uint dwExStyle, string lpClassName, string lpWindowName, int dwStyle,
            int x, int y, int nWidth, int nHeight,
            IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
            uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ChangeWindowMessageFilterEx(
            IntPtr hWnd, uint message, uint action, IntPtr pChangeFilterStruct);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessageW(string lpString);

        private readonly object _lock = new object();
        private readonly object _logLock = new object();
        private readonly Dictionary<string, TrayIconItem> _items = new Dictionary<string, TrayIconItem>(StringComparer.OrdinalIgnoreCase);
        private readonly Stopwatch _broadcastCooldown = new Stopwatch();
        private readonly uint _selfPid;
        private volatile bool _debug;
        private readonly string _logPath;
        private readonly uint _taskbarCreatedMsg;

        private WndProcDelegate _wndProcDelegate;
        private IntPtr _proxyHwnd = IntPtr.Zero;
        private IntPtr _explorerTrayHwnd = IntPtr.Zero;
        private bool _classRegistered;
        private int _disposed;
        private int _explorerPriorityDepth;
        private Timer _leftClickFallbackTimer;

        public event Action TrayChanged;

        public bool IsRunning
        {
            get { return Volatile.Read(ref _disposed) == 0 && _proxyHwnd != IntPtr.Zero; }
        }

        public int CapturedCount
        {
            get
            {
                lock (_lock)
                {
                    return _items.Count;
                }
            }
        }

        public bool DebugEnabled
        {
            get { return _debug; }
            set { _debug = value; }
        }

        public TrayInterceptor(bool debug)
        {
            _debug = debug;
            _selfPid = (uint)Process.GetCurrentProcess().Id;
            _taskbarCreatedMsg = RegisterWindowMessageW("TaskbarCreated");
            _logPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Kora",
                "tray-debug.log");
        }

        private void Log(string msg)
        {
            if (!_debug && !NativeMethods.DebugLoggingEnabled) return;
            NativeMethods.AppendLogLineWithRotation(
                _logPath,
                DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n",
                _logLock,
                NativeMethods.MaxLogFileBytes);
        }

        private void FindExplorerTrayWindow()
        {
            IntPtr h = NativeMethods.FindExplorerTaskbar();
            if (h != IntPtr.Zero && h != _proxyHwnd)
            {
                _explorerTrayHwnd = h;
                return;
            }
            _explorerTrayHwnd = IntPtr.Zero;
        }

        public void Start()
        {
            if (Volatile.Read(ref _disposed) != 0 || _proxyHwnd != IntPtr.Zero) return;
            try
            {
                FindExplorerTrayWindow();
                IntPtr hInst = GetModuleHandleW(null);
                _wndProcDelegate = new WndProcDelegate(ProxyWndProc);

                WNDCLASSEX wc = new WNDCLASSEX();
                wc.cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX));
                wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate);
                wc.hInstance = hInst;
                wc.lpszClassName = "Shell_TrayWnd";

                ushort atom = RegisterClassExW(ref wc);
                int regErr = Marshal.GetLastWin32Error();
                if (atom == 0 && regErr != 1410) // 1410 = ERROR_CLASS_ALREADY_EXISTS
                {
                    Log("RegisterClassExW failed err=" + regErr);
                    return;
                }
                _classRegistered = (atom != 0);

                _proxyHwnd = CreateWindowExW(
                    0x00000080 | 0x08000000, // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
                    "Shell_TrayWnd",
                    "Kora_TrayProxy",
                    unchecked((int)0x80000000), // WS_POPUP
                    -10000, -10000, 1, 1,
                    IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

                if (_proxyHwnd == IntPtr.Zero)
                {
                    Log("CreateWindowExW failed err=" + Marshal.GetLastWin32Error());
                    if (_classRegistered)
                    {
                        UnregisterClassW("Shell_TrayWnd", hInst);
                        _classRegistered = false;
                    }
                    return;
                }

                // Allow medium-integrity apps to send WM_COPYDATA / TaskbarCreated even if Kora runs elevated
                try
                {
                    ChangeWindowMessageFilterEx(_proxyHwnd, WM_COPYDATA, MSGFLT_ALLOW, IntPtr.Zero);
                    if (_taskbarCreatedMsg != 0)
                        ChangeWindowMessageFilterEx(_proxyHwnd, _taskbarCreatedMsg, MSGFLT_ALLOW, IntPtr.Zero);
                }
                catch { }

                // Place our Shell_TrayWnd at the top of the Z-order so FindWindow("Shell_TrayWnd") hits us FIRST
                NativeMethods.SetWindowPos(_proxyHwnd, HWND_TOPMOST, -10000, -10000, 1, 1, SWP_NOACTIVATE | SWP_SHOWWINDOW);

                IntPtr found = FindWindow("Shell_TrayWnd", null);
                Log("Created Proxy=" + _proxyHwnd.ToInt64().ToString("X") + " Explorer=" + _explorerTrayHwnd.ToInt64().ToString("X") + " FindWindow=" + found.ToInt64().ToString("X"));

                // Ask running apps to re-register their tray icons
                if (_taskbarCreatedMsg != 0)
                {
                    NativeMethods.PostMessage(HWND_BROADCAST, _taskbarCreatedMsg, IntPtr.Zero, IntPtr.Zero);
                    _broadcastCooldown.Restart();
                    Log("Broadcasted TaskbarCreated msg=" + _taskbarCreatedMsg);
                }
            }
            catch (Exception ex)
            {
                Log("Start exception: " + ex.Message);
            }
        }

        /// <summary>
        /// Cross-thread-safe proxy demotion so crash/ProcessExit handlers on any thread can
        /// let SHAppBarMessage talk directly to Explorer without deadlocking on our own WndProc.
        /// </summary>
        public void DemoteProxy()
        {
            IntPtr h = _proxyHwnd;
            if (h == IntPtr.Zero) return;
            try
            {
                NativeMethods.SetWindowPos(h, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            catch { }
        }

        public List<TrayIconItem> GetSnapshot()
        {
            List<TrayIconItem> list = new List<TrayIconItem>();
            lock (_lock)
            {
                List<string> stale = new List<string>();
                foreach (KeyValuePair<string, TrayIconItem> kv in _items)
                {
                    uint pid;
                    if (NativeMethods.GetWindowThreadProcessId(kv.Value.HWnd, out pid) == 0 || pid != kv.Value.ProcessId)
                    {
                        stale.Add(kv.Key);
                        continue;
                    }
                    if (!kv.Value.Hidden) list.Add(kv.Value);
                }
                for (int i = 0; i < stale.Count; i++) _items.Remove(stale[i]);
            }
            return list;
        }

        public void RefreshIfEmpty()
        {
            lock (_lock)
            {
                if (Volatile.Read(ref _disposed) != 0 || _items.Count != 0 || _taskbarCreatedMsg == 0) return;
                if (_broadcastCooldown.IsRunning && _broadcastCooldown.ElapsedMilliseconds < 15000) return;
                _broadcastCooldown.Restart();
            }
            if (_proxyHwnd != IntPtr.Zero && Volatile.Read(ref _explorerPriorityDepth) == 0)
            {
                NativeMethods.SetWindowPos(_proxyHwnd, HWND_TOPMOST, -10000, -10000, 1, 1, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
            NativeMethods.PostMessage(HWND_BROADCAST, _taskbarCreatedMsg, IntPtr.Zero, IntPtr.Zero);
            Log("Re-broadcasted TaskbarCreated");
        }

        public void RunWithExplorerPriority(Action action)
        {
            if (action == null) return;
            RunWithExplorerPriority<bool>(delegate
            {
                action();
                return true;
            });
        }

        public T RunWithExplorerPriority<T>(Func<T> func)
        {
            if (func == null) return default(T);
            IntPtr h = _proxyHwnd;
            if (Volatile.Read(ref _disposed) != 0 || h == IntPtr.Zero)
            {
                return func();
            }
            int depth = Interlocked.Increment(ref _explorerPriorityDepth);
            if (depth == 1)
            {
                NativeMethods.SetWindowPos(h, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            try
            {
                return func();
            }
            finally
            {
                int remaining = Interlocked.Decrement(ref _explorerPriorityDepth);
                if (remaining == 0 && Volatile.Read(ref _disposed) == 0 && _proxyHwnd != IntPtr.Zero)
                {
                    NativeMethods.SetWindowPos(_proxyHwnd, HWND_TOPMOST, -10000, -10000, 1, 1, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                }
            }
        }

        internal static IntPtr PackCoordsWParam(int x, int y)
        {
            uint packed = (uint)(((y & 0xFFFF) << 16) | (x & 0xFFFF));
            return new IntPtr((long)packed);
        }

        internal static IntPtr PackV4EventLParam(uint uId, int msgEvent)
        {
            uint packed = (uint)((((int)uId & 0xFFFF) << 16) | (msgEvent & 0xFFFF));
            return new IntPtr((long)packed);
        }

        public bool SendTrayClick(TrayIconItem item, bool isRightClick)
        {
            return SendTrayClick(item, isRightClick, null);
        }

        private bool TryValidateItemForClick(TrayIconItem item, out uint pid)
        {
            pid = 0;
            if (Volatile.Read(ref _disposed) != 0 || item == null || item.Hidden || !NativeMethods.IsWindow(item.HWnd))
                return false;
            NativeMethods.GetWindowThreadProcessId(item.HWnd, out pid);
            if (pid == 0 || pid != item.ProcessId) return false;
            lock (_lock)
            {
                TrayIconItem current;
                return _items.TryGetValue(item.Key, out current) && current == item;
            }
        }

        /// <summary>
        /// Grants foreground activation rights and focuses the target tray owner while Kora's popup
        /// still holds foreground, so hiding the popup does not cause subsequent click messages to
        /// lose foreground handoff.
        /// </summary>
        public void PrepareForegroundForClick(TrayIconItem item)
        {
            try
            {
                uint pid;
                if (!TryValidateItemForClick(item, out pid)) return;
                NativeMethods.AllowSetForegroundWindow((int)pid);
                NativeMethods.SetForegroundWindow(item.HWnd);
            }
            catch (Exception ex)
            {
                Log("PrepareForegroundForClick err: " + ex.Message);
            }
        }

        public bool SendTrayClick(TrayIconItem item, bool isRightClick, Action onUipiBlocked)
        {
            try
            {
                uint pid;
                if (!TryValidateItemForClick(item, out pid)) return false;
                bool targetWasHidden = !NativeMethods.IsWindowVisible(item.HWnd) || NativeMethods.IsIconic(item.HWnd);
                NativeMethods.AllowSetForegroundWindow((int)pid);
                NativeMethods.SetForegroundWindow(item.HWnd);

                // If the icon has no callback message, fallback to focusing the process window
                if (item.CallbackMessage == 0)
                {
                    if (pid != 0)
                    {
                        try
                        {
                            using (Process p = Process.GetProcessById((int)pid))
                            {
                                NativeMethods.FocusOrRestoreProcess(p.ProcessName);
                            }
                        }
                        catch { }
                    }
                    Log("Click fallback (cbMsg=0) key=" + item.Key);
                    return true;
                }

                NativeMethods.POINT pt;
                NativeMethods.GetCursorPos(out pt);
                IntPtr wParamCoords = PackCoordsWParam(pt.X, pt.Y);
                bool ok;

                if (item.Version >= NOTIFYICON_VERSION_4)
                {
                    // V4 format: wParam = (y << 16) | x, lParam = (uID << 16) | event
                    if (isRightClick)
                    {
                        IntPtr lpRd = PackV4EventLParam(item.UId, WM_RBUTTONDOWN);
                        IntPtr lpRu = PackV4EventLParam(item.UId, WM_RBUTTONUP);
                        IntPtr lpC = PackV4EventLParam(item.UId, WM_CONTEXTMENU);
                        ok = NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpRd);
                        if (ok) NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpRu);
                        if (ok) NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpC);
                    }
                    else
                    {
                        IntPtr lpD = PackV4EventLParam(item.UId, WM_LBUTTONDOWN);
                        IntPtr lpU = PackV4EventLParam(item.UId, WM_LBUTTONUP);
                        IntPtr lpSel = PackV4EventLParam(item.UId, NIN_SELECT);
                        ok = NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpD);
                        if (ok) NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpU);
                        if (ok) NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpSel);
                    }
                }
                else
                {
                    // Legacy V0-V3 format: wParam = zero-extended uID, lParam = mouse event
                    IntPtr wParam = new IntPtr((long)item.UId);
                    if (isRightClick)
                    {
                        ok = NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_RBUTTONDOWN));
                        if (ok) NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_RBUTTONUP));
                        if (ok) NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_CONTEXTMENU));
                    }
                    else
                    {
                        ok = NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_LBUTTONDOWN));
                        if (ok) NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_LBUTTONUP));
                    }
                }

                if (!ok)
                {
                    int err = Marshal.GetLastWin32Error();
                    Log("PostMessage failed err=" + err + " key=" + item.Key);
                    if (err == ERROR_ACCESS_DENIED && onUipiBlocked != null)
                    {
                        onUipiBlocked();
                    }
                    return false;
                }

                Log("Sent click right=" + isRightClick + " key=" + item.Key + " ver=" + item.Version + " cbMsg=" + item.CallbackMessage + " uID=" + item.UId);
                if (!isRightClick)
                {
                    ScheduleLeftClickFallback(item, pid, targetWasHidden);
                }
                return true;
            }
            catch (Exception ex)
            {
                Log("SendTrayClick err: " + ex.Message);
                return false;
            }
        }

        private void CancelLeftClickFallback()
        {
            Timer old = null;
            lock (_lock)
            {
                old = _leftClickFallbackTimer;
                _leftClickFallbackTimer = null;
            }
            if (old != null)
            {
                try { old.Dispose(); } catch { }
            }
        }

        private void ScheduleLeftClickFallback(TrayIconItem item, uint expectedPid, bool targetWasHidden)
        {
            if (Volatile.Read(ref _disposed) != 0 || item == null || expectedPid == 0) return;

            Timer next = null;
            next = new Timer(delegate(object state)
            {
                try
                {
                    lock (_lock)
                    {
                        if (_leftClickFallbackTimer != next) return;
                        _leftClickFallbackTimer = null;
                    }

                    uint pid;
                    if (!TryValidateItemForClick(item, out pid) || pid != expectedPid) return;

                    // Skip the double-click fallback if the target process already brought a real
                    // visible, non-minimized app window to foreground (including when item.HWnd IS
                    // the main window and it was restored/shown by the first click).
                    IntPtr fg = NativeMethods.GetForegroundWindow();
                    uint fgPid = 0;
                    if (fg != IntPtr.Zero) NativeMethods.GetWindowThreadProcessId(fg, out fgPid);
                    if (fgPid == pid
                        && NativeMethods.IsWindowVisible(fg)
                        && !NativeMethods.IsIconic(fg))
                    {
                        bool isAppWindow = (fg != item.HWnd)
                            || targetWasHidden
                            || (NativeMethods.GetWindowTextLength(fg) > 0
                                && (NativeMethods.GetWindowLong(fg, NativeMethods.GWL_EXSTYLE) & NativeMethods.WS_EX_TOOLWINDOW) == 0);
                        if (isAppWindow) return;
                    }

                    NativeMethods.AllowSetForegroundWindow((int)pid);
                    if (item.Version >= NOTIFYICON_VERSION_4)
                    {
                        NativeMethods.POINT pt;
                        NativeMethods.GetCursorPos(out pt);
                        IntPtr wParamCoords = PackCoordsWParam(pt.X, pt.Y);
                        IntPtr lpDbl = PackV4EventLParam(item.UId, WM_LBUTTONDBLCLK);
                        IntPtr lpUp = PackV4EventLParam(item.UId, WM_LBUTTONUP);
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpDbl);
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpUp);
                    }
                    else
                    {
                        IntPtr wParam = new IntPtr((long)item.UId);
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_LBUTTONDBLCLK));
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_LBUTTONUP));
                    }

                    Log("Sent left-click dblclk fallback key=" + item.Key + " ver=" + item.Version);
                }
                catch (Exception ex)
                {
                    Log("LeftClickFallback err: " + ex.Message);
                }
                finally
                {
                    try { next.Dispose(); } catch { }
                }
            }, null, Timeout.Infinite, Timeout.Infinite);

            Timer previous = null;
            lock (_lock)
            {
                if (Volatile.Read(ref _disposed) != 0)
                {
                    try { next.Dispose(); } catch { }
                    return;
                }
                previous = _leftClickFallbackTimer;
                _leftClickFallbackTimer = next;
            }
            if (previous != null)
            {
                try { previous.Dispose(); } catch { }
            }
            try
            {
                next.Change(LeftClickFallbackDelayMs, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private IntPtr ProxyWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (_taskbarCreatedMsg != 0 && msg == _taskbarCreatedMsg)
            {
                // Detect Explorer restart (new Shell_TrayWnd HWND) and re-claim top Z-order without looping
                IntPtr currentExplorer = NativeMethods.FindExplorerTaskbar();
                if (currentExplorer != IntPtr.Zero && currentExplorer != _proxyHwnd && currentExplorer != _explorerTrayHwnd)
                {
                    _explorerTrayHwnd = currentExplorer;
                    if (Volatile.Read(ref _disposed) == 0 && Volatile.Read(ref _explorerPriorityDepth) == 0)
                    {
                        NativeMethods.SetWindowPos(_proxyHwnd, HWND_TOPMOST, -10000, -10000, 1, 1, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                    }
                    bool shouldRebroadcast = false;
                    lock (_lock)
                    {
                        if (Volatile.Read(ref _disposed) == 0 && (!_broadcastCooldown.IsRunning || _broadcastCooldown.ElapsedMilliseconds >= 3000))
                        {
                            _broadcastCooldown.Restart();
                            shouldRebroadcast = true;
                        }
                    }
                    if (shouldRebroadcast)
                    {
                        NativeMethods.PostMessage(HWND_BROADCAST, _taskbarCreatedMsg, IntPtr.Zero, IntPtr.Zero);
                        Log("Explorer restarted; re-promoted proxy and re-broadcasted TaskbarCreated");
                    }
                }
                return IntPtr.Zero;
            }

            if (msg == WM_COPYDATA && lParam != IntPtr.Zero)
            {
                if (Volatile.Read(ref _disposed) == 0)
                {
                    try
                    {
                        COPYDATASTRUCT cds = (COPYDATASTRUCT)Marshal.PtrToStructure(lParam, typeof(COPYDATASTRUCT));
                        Log("WM_COPYDATA dwData=" + cds.dwData.ToInt64() + " cbData=" + cds.cbData);
                        if (cds.dwData.ToInt64() == 1 && cds.lpData != IntPtr.Zero && cds.cbData >= 48)
                        {
                            HandleShellTrayData(cds.lpData, cds.cbData);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log("WM_COPYDATA err: " + ex.Message);
                    }
                }

                // Forward to real Explorer tray with a bounded timeout so a hung Explorer never freezes Kora
                if (_explorerTrayHwnd == IntPtr.Zero || !NativeMethods.IsWindow(_explorerTrayHwnd))
                {
                    FindExplorerTrayWindow();
                }
                if (_explorerTrayHwnd != IntPtr.Zero && _explorerTrayHwnd != _proxyHwnd && NativeMethods.IsWindow(_explorerTrayHwnd))
                {
                    IntPtr result;
                    IntPtr ok = SendMessageTimeout(
                        _explorerTrayHwnd,
                        msg,
                        wParam,
                        lParam,
                        SMTO_ABORTIFHUNG,
                        2500,
                        out result);
                    if (ok != IntPtr.Zero)
                    {
                        return result;
                    }

                    int err = Marshal.GetLastWin32Error();
                    Log("SendMessageTimeout to Explorer failed/timed out err=" + err);
                    NativeMethods.LogDebug("TrayInterceptor", "SendMessageTimeout to Explorer failed/timed out err=" + err);
                    if (!NativeMethods.IsWindow(_explorerTrayHwnd))
                    {
                        _explorerTrayHwnd = IntPtr.Zero;
                    }
                    return IntPtr.Zero;
                }
            }

            return DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private TrayIconItem FindExistingItemLocked(string primaryKey, IntPtr hWnd, uint uID, bool hasGuid)
        {
            TrayIconItem item;
            if (_items.TryGetValue(primaryKey, out item)) return item;
            // When NIF_GUID is set, identity is strictly the GUID; never collide with a non-GUID
            // or different-GUID icon that happens to share the same (hWnd, uID).
            if (hasGuid || hWnd == IntPtr.Zero) return null;
            // Fallback: some apps register with NIF_GUID on NIM_ADD, then omit NIF_GUID on NIM_SETVERSION / NIM_MODIFY / NIM_DELETE.
            foreach (KeyValuePair<string, TrayIconItem> kv in _items)
            {
                if (kv.Value.HWnd == hWnd && kv.Value.UId == uID)
                    return kv.Value;
            }
            return null;
        }

        internal void HandleShellTrayData(IntPtr ptr, int totalSize)
        {
            if (ptr == IntPtr.Zero || totalSize < 32) return;
            // SHELLTRAYDATA layout (64-bit):
            //   +0x00: DWORD dwHz (0x34753423 signature)
            //   +0x04: DWORD dwMessage (NIM_ADD / NIM_MODIFY / NIM_DELETE / NIM_SETVERSION)
            //   +0x08: NOTIFYICONDATA32/64
            uint sig = unchecked((uint)Marshal.ReadInt32(ptr, 0));
            int dwMessage = Marshal.ReadInt32(ptr, 4);
            Log("TrayData sig=0x" + sig.ToString("X8") + " msg=" + dwMessage + " total=" + totalSize);
            if (sig != 0x34753423) return;
            IntPtr nid = IntPtr.Add(ptr, 8);
            int nidSize = totalSize - 8;
            if (nidSize < 24) return;
            int structSize = Marshal.ReadInt32(nid, 0x00);
            if (structSize >= 24 && structSize < nidSize) nidSize = structSize;

            // 64-bit Explorer packs 32-bit HWND/HICON as unsigned 32-bit slots inside NOTIFYICONDATA32:
            //   +0x00: cbSize (uint32)
            //   +0x04: hWnd (uint32)
            //   +0x08: uID (uint32)
            //   +0x0C: uFlags (uint32)
            //   +0x10: uCallbackMessage (uint32)
            //   +0x14: hIcon (uint32)
            //   +0x18: szTip[128] (256 bytes, UTF-16)
            //   +0x118: dwState (uint32)
            //   +0x11C: dwStateMask (uint32)
            //   +0x120: szInfo[256] (512 bytes, UTF-16)
            //   +0x320: uTimeout / uVersion (uint32)
            //   +0x324: szInfoTitle[64] (128 bytes)
            //   +0x3A4: dwInfoFlags (uint32)
            //   +0x3A8: guidItem (16 bytes)
            uint hWndVal = unchecked((uint)Marshal.ReadInt32(nid, 0x04));
            uint uID = unchecked((uint)Marshal.ReadInt32(nid, 0x08));
            uint uFlags = unchecked((uint)Marshal.ReadInt32(nid, 0x0C));
            uint cbMsg = unchecked((uint)Marshal.ReadInt32(nid, 0x10));
            uint hIconVal = unchecked((uint)Marshal.ReadInt32(nid, 0x14));

            IntPtr hWnd = new IntPtr(hWndVal);
            IntPtr hIcon = new IntPtr(hIconVal);

            // Follow Windows Shell_NotifyIcon identity rules: prefer GUID when NIF_GUID is set
            Guid guidItem = Guid.Empty;
            bool hasGuid = (uFlags & NIF_GUID) != 0 && nidSize >= 0x3B8;
            if (hasGuid)
            {
                byte[] guidBytes = new byte[16];
                Marshal.Copy(IntPtr.Add(nid, 0x3A8), guidBytes, 0, 16);
                guidItem = new Guid(guidBytes);
                hasGuid = (guidItem != Guid.Empty);
            }
            if (hWnd == IntPtr.Zero && !hasGuid) return;

            string key = hasGuid
                ? ("GUID_" + guidItem.ToString("N"))
                : (hWndVal.ToString("X") + "_" + uID);

            bool changed = false;
            TrayIconItem fallbackTarget = null;
            lock (_lock)
            {
                if (dwMessage == NIM_DELETE)
                {
                    TrayIconItem existing = FindExistingItemLocked(key, hWnd, uID, hasGuid);
                    if (existing != null)
                    {
                        _items.Remove(existing.Key);
                        Log("Removed item key=" + existing.Key);
                        changed = true;
                    }
                }
                else if (dwMessage == NIM_SETVERSION)
                {
                    TrayIconItem item = FindExistingItemLocked(key, hWnd, uID, hasGuid);
                    if (item != null && nidSize >= 0x324)
                    {
                        item.Version = unchecked((uint)Marshal.ReadInt32(nid, 0x320));
                        Log("SetVersion key=" + item.Key + " ver=" + item.Version);
                    }
                }
                else if (dwMessage == NIM_ADD || dwMessage == NIM_MODIFY)
                {
                    TrayIconItem item = FindExistingItemLocked(key, hWnd, uID, hasGuid);
                    if (hWnd == IntPtr.Zero && item != null)
                        hWnd = item.HWnd;
                    if (hWnd == IntPtr.Zero) return;

                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                    if (pid == 0 || pid == _selfPid) return;

                    string effectiveKey = item != null ? item.Key : key;

                    // A reused GUID can belong to a new process with a different callback and version.
                    if (item == null || dwMessage == NIM_ADD || item.HWnd != hWnd || item.ProcessId != pid)
                    {
                        item = new TrayIconItem
                        {
                            Key = effectiveKey,
                            HWnd = hWnd,
                            UId = uID,
                            GuidItem = hasGuid ? guidItem : (item != null ? item.GuidItem : Guid.Empty),
                            ProcessId = pid
                        };
                        _items[effectiveKey] = item;
                    }

                    if ((uFlags & NIF_STATE) != 0 && nidSize >= 0x120)
                    {
                        uint mask = unchecked((uint)Marshal.ReadInt32(nid, 0x11C));
                        if ((mask & NIS_HIDDEN) != 0)
                            item.Hidden = (Marshal.ReadInt32(nid, 0x118) & NIS_HIDDEN) != 0;
                    }

                    if ((uFlags & NIF_MESSAGE) != 0 && cbMsg != 0)
                        item.CallbackMessage = cbMsg;

                    if ((uFlags & NIF_TIP) != 0 && nidSize >= 0x18 + 2)
                    {
                        int maxChars = Math.Min(128, (nidSize - 0x18) / 2);
                        string tip = Marshal.PtrToStringUni(IntPtr.Add(nid, 0x18), maxChars);
                        if (tip != null)
                        {
                            int nul = tip.IndexOf('\0');
                            if (nul >= 0) tip = tip.Substring(0, nul);
                            tip = tip.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim();
                            if (!string.IsNullOrWhiteSpace(tip)) item.Tip = tip;
                        }
                    }

                    if ((uFlags & NIF_ICON) != 0 && hIcon != IntPtr.Zero)
                    {
                        try
                        {
                            BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(
                                hIcon,
                                Int32Rect.Empty,
                                BitmapSizeOptions.FromEmptyOptions());
                            src.Freeze();
                            item.Icon = src;
                        }
                        catch { }
                    }

                    // Never run slow Shell COM / disk icon extraction synchronously inside WM_COPYDATA;
                    // offload to StaWorkQueue outside _lock so ProxyWndProc returns immediately.
                    if ((item.Icon == null || string.IsNullOrEmpty(item.Tip)) && item.ProcessId != 0 && !item.FallbackQueued)
                    {
                        item.FallbackQueued = true;
                        fallbackTarget = item;
                    }

                    string tipLog = NativeMethods.RedactTrayTooltips
                        ? ("len=" + (item.Tip != null ? item.Tip.Length : 0))
                        : ("'" + (item.Tip ?? "") + "'");
                    Log("Captured item key=" + effectiveKey + " tip=" + tipLog + " hasIcon=" + (item.Icon != null) + " cbMsg=" + item.CallbackMessage);
                    changed = true;
                }
            }

            if (fallbackTarget != null)
            {
                QueueAsyncFallbackMetadata(fallbackTarget);
            }

            if (changed && TrayChanged != null)
            {
                try { TrayChanged(); } catch { }
            }
        }

        private void QueueAsyncFallbackMetadata(TrayIconItem target)
        {
            uint pid = target.ProcessId;
            StaWorkQueue.Enqueue(delegate
            {
                if (Volatile.Read(ref _disposed) != 0) return;
                ImageSource icon = null;
                string tip = null;
                try
                {
                    string exePath, aumid;
                    NativeMethods.TryGetProcessImageAndAumid(pid, out exePath, out aumid);
                    if (!string.IsNullOrEmpty(aumid))
                    {
                        icon = NativeMethods.ExtractShellItemIcon("shell:AppsFolder\\" + aumid, 48);
                    }
                    if (icon == null && !string.IsNullOrEmpty(exePath))
                    {
                        icon = NativeMethods.ExtractIconSource(exePath);
                    }
                    if (!string.IsNullOrEmpty(exePath))
                    {
                        tip = Path.GetFileNameWithoutExtension(exePath);
                    }
                    else
                    {
                        using (Process p = Process.GetProcessById((int)pid))
                        {
                            tip = p.ProcessName;
                        }
                    }
                }
                catch { }

                bool updated = false;
                lock (_lock)
                {
                    TrayIconItem cur;
                    if (_items.TryGetValue(target.Key, out cur) && cur == target)
                    {
                        if (cur.Icon == null && icon != null) { cur.Icon = icon; updated = true; }
                        if (string.IsNullOrEmpty(cur.Tip) && !string.IsNullOrEmpty(tip)) { cur.Tip = tip; updated = true; }
                    }
                }

                if (updated && Volatile.Read(ref _disposed) == 0 && TrayChanged != null)
                {
                    try { TrayChanged(); } catch { }
                }
            });
        }

        public void Stop()
        {
            if (Volatile.Read(ref _disposed) != 0) return;
            StopCore(true);
        }

        private void StopCore(bool notifyChanged)
        {
            CancelLeftClickFallback();
            IntPtr h = _proxyHwnd;
            bool hadProxy = (h != IntPtr.Zero);
            try
            {
                if (h != IntPtr.Zero)
                {
                    // Demote before DestroyWindow so even a cross-thread Dispose never leaves the proxy on top
                    DemoteProxy();
                    DestroyWindow(h);
                    _proxyHwnd = IntPtr.Zero;
                }
                if (_classRegistered)
                {
                    UnregisterClassW("Shell_TrayWnd", GetModuleHandleW(null));
                    _classRegistered = false;
                }
            }
            catch { }

            lock (_lock)
            {
                _items.Clear();
            }

            try
            {
                // Re-broadcast so Explorer owns every tray icon cleanly after stopping proxy
                if (hadProxy && _taskbarCreatedMsg != 0)
                    NativeMethods.PostMessage(HWND_BROADCAST, _taskbarCreatedMsg, IntPtr.Zero, IntPtr.Zero);
            }
            catch { }

            if (notifyChanged && hadProxy && TrayChanged != null)
            {
                try { TrayChanged(); } catch { }
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            StopCore(false);
        }
    }
}
