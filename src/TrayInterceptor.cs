using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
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
        public bool Hidden { get; set; }
        public uint CallbackMessage { get; set; }
        public uint Version { get; set; }
        public string Tip { get; set; }
        public ImageSource Icon { get; set; }
        public uint ProcessId { get; set; }
    }

    /// <summary>
    /// Lightweight zero-dependency Shell_TrayWnd + WM_COPYDATA interceptor
    /// modeled after ManagedShell / RetroBar's NotificationArea design.
    /// Zero DLL injection into explorer.exe; forwards all messages to Explorer
    /// and re-broadcasts TaskbarCreated on teardown.
    /// </summary>
    internal class TrayInterceptor : IDisposable
    {
        private const int WM_COPYDATA = 0x004A;
        private const int NIM_ADD = 0;
        private const int NIM_MODIFY = 1;
        private const int NIM_DELETE = 2;
        private const int NIM_SETVERSION = 4;

        private const uint NIF_MESSAGE = 0x01;
        private const uint NIF_ICON = 0x02;
        private const uint NIF_TIP = 0x04;
        private const uint NIF_STATE = 0x08;
        private const uint NIF_GUID = 0x20;
        private const uint NIS_HIDDEN = 0x01;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_CONTEXTMENU = 0x007B;
        private const int NIN_SELECT = 0x0400;
        private const uint NOTIFYICON_VERSION_4 = 4;

        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [StructLayout(LayoutKind.Sequential)]
        private struct COPYDATASTRUCT
        {
            public IntPtr dwData;
            public int cbData;
            public IntPtr lpData;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
            uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;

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

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassExW(ref WNDCLASSEX lpwcx);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(
            int dwExStyle, string lpClassName, string lpWindowName, int dwStyle,
            int x, int y, int nWidth, int nHeight,
            IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string lpModuleName);

        private IntPtr _proxyHwnd = IntPtr.Zero;
        private WndProcDelegate _wndProcDelegate;
        private bool _classRegistered;
        private readonly string _debugLogPath;
        private readonly bool _debugEnabled;

        private readonly Dictionary<string, TrayIconItem> _items = new Dictionary<string, TrayIconItem>();
        private readonly uint _selfPid = (uint)Process.GetCurrentProcess().Id;
        private readonly object _lock = new object();
        private IntPtr _explorerTrayHwnd = IntPtr.Zero;
        private uint _taskbarCreatedMsg;
        private readonly Stopwatch _broadcastCooldown = new Stopwatch();
        private bool _disposed;

        public event Action TrayChanged;

        public TrayInterceptor(bool debugEnabled)
        {
            _debugEnabled = debugEnabled;
            _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
            string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kora");
            _debugLogPath = System.IO.Path.Combine(dir, "tray-debug.log");
            if (_debugEnabled)
            {
                try
                {
                    if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                    System.IO.File.WriteAllText(_debugLogPath, "TrayInterceptor init " + DateTime.Now + "\r\n");
                }
                catch { }
            }
            FindExplorerTrayWindow();
        }

        private void Log(string msg)
        {
            if (!_debugEnabled) return;
            try
            {
                System.IO.File.AppendAllText(_debugLogPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\r\n");
            }
            catch { }
        }

        private void FindExplorerTrayWindow()
        {
            _explorerTrayHwnd = NativeMethods.FindExplorerTaskbar();
        }

        public void Start()
        {
            if (_proxyHwnd != IntPtr.Zero) return;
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
                    return;
                }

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
                if (_disposed || _items.Count != 0 || _taskbarCreatedMsg == 0) return;
                if (_broadcastCooldown.IsRunning && _broadcastCooldown.ElapsedMilliseconds < 15000) return;
                _broadcastCooldown.Restart();
            }
            if (_proxyHwnd != IntPtr.Zero)
            {
                NativeMethods.SetWindowPos(_proxyHwnd, HWND_TOPMOST, -10000, -10000, 1, 1, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
            NativeMethods.PostMessage(HWND_BROADCAST, _taskbarCreatedMsg, IntPtr.Zero, IntPtr.Zero);
            Log("Re-broadcasted TaskbarCreated");
        }

        public void RunWithExplorerPriority(Action action)
        {
            if (action == null) return;
            if (_proxyHwnd == IntPtr.Zero)
            {
                action();
                return;
            }
            NativeMethods.SetWindowPos(_proxyHwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            try
            {
                action();
            }
            finally
            {
                if (_proxyHwnd != IntPtr.Zero)
                {
                    NativeMethods.SetWindowPos(_proxyHwnd, HWND_TOPMOST, -10000, -10000, 1, 1, SWP_NOACTIVATE | SWP_SHOWWINDOW);
                }
            }
        }

        public void SendTrayClick(TrayIconItem item, bool isRightClick)
        {
            if (_disposed || item == null || item.Hidden || !NativeMethods.IsWindow(item.HWnd)) return;
            try
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(item.HWnd, out pid);
                if (pid == 0 || pid != item.ProcessId) return;
                lock (_lock)
                {
                    TrayIconItem current;
                    if (!_items.TryGetValue(item.Key, out current) || current != item) return;
                }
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
                    return;
                }

                NativeMethods.POINT pt;
                NativeMethods.GetCursorPos(out pt);
                IntPtr wParamCoords = new IntPtr(((pt.Y & 0xFFFF) << 16) | (pt.X & 0xFFFF));

                if (item.Version >= NOTIFYICON_VERSION_4)
                {
                    // V4 format: wParam = (y << 16) | x, lParam = (uID << 16) | event
                    if (isRightClick)
                    {
                        IntPtr lpR = new IntPtr((((int)item.UId & 0xFFFF) << 16) | WM_RBUTTONUP);
                        IntPtr lpC = new IntPtr((((int)item.UId & 0xFFFF) << 16) | WM_CONTEXTMENU);
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpR);
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpC);
                    }
                    else
                    {
                        IntPtr lpL = new IntPtr((((int)item.UId & 0xFFFF) << 16) | WM_LBUTTONUP);
                        IntPtr lpS = new IntPtr((((int)item.UId & 0xFFFF) << 16) | NIN_SELECT);
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpL);
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParamCoords, lpS);
                    }
                }
                else
                {
                    IntPtr wParam = new IntPtr((int)item.UId);
                    if (isRightClick)
                    {
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_RBUTTONDOWN));
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_RBUTTONUP));
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_CONTEXTMENU));
                    }
                    else
                    {
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_LBUTTONDOWN));
                        NativeMethods.PostMessage(item.HWnd, item.CallbackMessage, wParam, new IntPtr(WM_LBUTTONUP));
                    }
                }

                Log("Sent click right=" + isRightClick + " key=" + item.Key + " ver=" + item.Version + " cbMsg=" + item.CallbackMessage + " uID=" + item.UId);
            }
            catch (Exception ex)
            {
                Log("SendTrayClick err: " + ex.Message);
            }
        }

        private IntPtr ProxyWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_COPYDATA && lParam != IntPtr.Zero)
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
                        200,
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

            // 64-bit Explorer packs 32-bit HWND/HICON as unsigned 32-bit slots inside NOTIFYICONDATA32:
            //   +0x00: cbSize (uint32)
            //   +0x04: hWnd (uint32)
            //   +0x08: uID (uint32)
            //   +0x0C: uFlags (uint32)
            //   +0x10: uCallbackMessage (uint32)
            //   +0x14: hIcon (uint32)
            //   +0x18: szTip (WCHAR[128])
            //   +0x118: dwState (uint32), +0x11C: dwStateMask (uint32)
            //   +0x120: szInfo (WCHAR[256])
            //   +0x320: uTimeout / uVersion (uint32)
            //   +0x324: szInfoTitle (WCHAR[64])
            //   +0x3A4: dwInfoFlags (uint32)
            //   +0x3A8: guidItem (GUID, 16 bytes)
            IntPtr hWnd = new IntPtr(unchecked((uint)Marshal.ReadInt32(nid, 4)));
            uint uID = unchecked((uint)Marshal.ReadInt32(nid, 8));
            uint uFlags = unchecked((uint)Marshal.ReadInt32(nid, 12));
            uint cbMsg = unchecked((uint)Marshal.ReadInt32(nid, 16));
            IntPtr hIcon = new IntPtr(unchecked((uint)Marshal.ReadInt32(nid, 20)));

            Guid guidItem = Guid.Empty;
            if ((uFlags & NIF_GUID) != 0 && nidSize >= 0x3B8)
            {
                byte[] guidBytes = new byte[16];
                Marshal.Copy(IntPtr.Add(nid, 0x3A8), guidBytes, 0, 16);
                guidItem = new Guid(guidBytes);
            }

            if (hWnd == IntPtr.Zero && guidItem == Guid.Empty) return;
            string key = guidItem != Guid.Empty
                ? "GUID_" + guidItem.ToString("N")
                : hWnd.ToInt64().ToString("X") + "_" + uID.ToString();

            bool changed = false;
            lock (_lock)
            {
                if (dwMessage == NIM_DELETE)
                {
                    changed = _items.Remove(key);
                }
                else if (dwMessage == NIM_SETVERSION)
                {
                    TrayIconItem existing;
                    if (_items.TryGetValue(key, out existing) && nidSize >= 0x324)
                    {
                        uint ver = unchecked((uint)Marshal.ReadInt32(nid, 0x320));
                        existing.Version = ver;
                    }
                }
                else if (dwMessage == NIM_ADD || dwMessage == NIM_MODIFY)
                {
                    TrayIconItem item;
                    _items.TryGetValue(key, out item);
                    if (hWnd == IntPtr.Zero && item != null && dwMessage == NIM_MODIFY)
                        hWnd = item.HWnd;
                    if (hWnd == IntPtr.Zero) return;

                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                    if (pid == 0 || pid == _selfPid) return;

                    // A reused GUID can belong to a new process with a different callback and version.
                    if (item == null || dwMessage == NIM_ADD || item.HWnd != hWnd || item.ProcessId != pid)
                    {
                        item = new TrayIconItem
                        {
                            Key = key,
                            HWnd = hWnd,
                            UId = uID,
                            GuidItem = guidItem,
                            ProcessId = pid
                        };
                        _items[key] = item;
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
                                BitmapSizeOptions.FromWidthAndHeight(32, 32));
                            src.Freeze();
                            item.Icon = src;
                        }
                        catch { }
                    }

                    if (item.Icon == null && item.ProcessId != 0)
                    {
                        try
                        {
                            using (Process p = Process.GetProcessById((int)item.ProcessId))
                            {
                                item.Icon = NativeMethods.ExtractIconSource(p.MainModule.FileName);
                                if (string.IsNullOrEmpty(item.Tip)) item.Tip = p.ProcessName;
                            }
                        }
                        catch { }
                    }

                    if (string.IsNullOrEmpty(item.Tip) && item.ProcessId != 0)
                    {
                        try
                        {
                            using (Process p = Process.GetProcessById((int)item.ProcessId))
                            {
                                item.Tip = p.ProcessName;
                            }
                        }
                        catch { }
                    }

                    Log("Captured item key=" + key + " tip='" + item.Tip + "' hasIcon=" + (item.Icon != null) + " cbMsg=" + item.CallbackMessage);
                    changed = true;
                }
            }

            if (changed && TrayChanged != null)
            {
                try { TrayChanged(); } catch { }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                if (_proxyHwnd != IntPtr.Zero)
                {
                    DestroyWindow(_proxyHwnd);
                    _proxyHwnd = IntPtr.Zero;
                }
                if (_classRegistered)
                {
                    UnregisterClassW("Shell_TrayWnd", GetModuleHandleW(null));
                    _classRegistered = false;
                }
            }
            catch { }
            try
            {
                // Re-broadcast so Explorer owns every tray icon cleanly after exit
                if (_taskbarCreatedMsg != 0)
                    NativeMethods.PostMessage(HWND_BROADCAST, _taskbarCreatedMsg, IntPtr.Zero, IntPtr.Zero);
            }
            catch { }
        }
    }
}
