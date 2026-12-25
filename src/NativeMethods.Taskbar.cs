using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Kora
{
    internal static partial class NativeMethods
    {
        private static readonly object _taskbarLock = new object();
        private static readonly HashSet<IntPtr> _hiddenSecondaryTrays = new HashSet<IntPtr>();
        private static IntPtr _lastHiddenPrimaryHwnd = IntPtr.Zero;
        private static uint _lastHiddenShellPid;
        private static int _lastHiddenOriginalState = -1;
        private static bool _lastHiddenAllowModifyAutoHide = true;
        private static bool _lastHiddenIncludeSecondaries;
        private static long _lastRehideAttemptMs;
        private static long _lastWorkAreaReclaimMs;
        private static bool _hasSavedWorkArea;
        private static RECT _savedWorkArea;
        private static RECT _savedWorkAreaBounds;
        private static readonly Stopwatch _taskbarClock = Stopwatch.StartNew();

        private const uint SPI_SETWORKAREA = 0x002F;
        private const uint SPI_GETWORKAREA = 0x0030;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref RECT pvParam, uint fWinIni);

        internal static bool ShouldReclaimBottomGap(int boundsBottomPx, int workAreaBottomPx)
        {
            int gap = boundsBottomPx - workAreaBottomPx;
            return gap >= 1 && gap <= 160;
        }

        internal static bool RectsEqual(RECT a, RECT b)
        {
            return a.left == b.left && a.top == b.top && a.right == b.right && a.bottom == b.bottom;
        }

        internal static bool TryComputeRestoredBottomWorkArea(
            RECT monitorBoundsPx,
            RECT taskbarRectPx,
            RECT currentWorkAreaPx,
            out int restoredBottomPx)
        {
            restoredBottomPx = currentWorkAreaPx.bottom;
            int monW = monitorBoundsPx.right - monitorBoundsPx.left;
            int monH = monitorBoundsPx.bottom - monitorBoundsPx.top;
            if (monW <= 0 || monH <= 0) return false;

            int tbW = taskbarRectPx.right - taskbarRectPx.left;
            int tbH = monitorBoundsPx.bottom - taskbarRectPx.top;
            bool dockedBottom = taskbarRectPx.bottom == monitorBoundsPx.bottom
                && taskbarRectPx.top > monitorBoundsPx.top
                && tbW > monW / 2
                && tbH >= 1
                && tbH <= 160;
            if (!dockedBottom) return false;
            if (currentWorkAreaPx.bottom <= taskbarRectPx.top) return false;

            restoredBottomPx = taskbarRectPx.top;
            return true;
        }

        private static void TryReclaimAutoHideBottomGap()
        {
            try
            {
                DisplayMonitorInfo primary = GetPrimaryMonitor();
                if (primary.BoundsPx.right <= primary.BoundsPx.left || primary.BoundsPx.bottom <= primary.BoundsPx.top)
                    return;

                lock (_taskbarLock)
                {
                    if (_hasSavedWorkArea && !RectsEqual(_savedWorkAreaBounds, primary.BoundsPx))
                    {
                        _hasSavedWorkArea = false;
                    }
                }

                RECT cur = new RECT();
                if (!SystemParametersInfo(SPI_GETWORKAREA, 0, ref cur, 0))
                    return;

                if (!ShouldReclaimBottomGap(primary.BoundsPx.bottom, cur.bottom))
                    return;

                RECT original = cur;
                // Only update bottom edge so MenuBarWindow's top ABE_TOP AppBar inset is preserved.
                cur.bottom = primary.BoundsPx.bottom;
                if (SystemParametersInfo(SPI_SETWORKAREA, 0, ref cur, 0))
                {
                    lock (_taskbarLock)
                    {
                        if (!_hasSavedWorkArea || !RectsEqual(_savedWorkAreaBounds, primary.BoundsPx))
                        {
                            _savedWorkArea = original;
                            _savedWorkAreaBounds = primary.BoundsPx;
                            _hasSavedWorkArea = true;
                        }
                    }
                    LogDebug("Taskbar", "Reclaimed " + (primary.BoundsPx.bottom - original.bottom) + "px bottom work-area gap (RAM-only).");
                }
            }
            catch (Exception ex)
            {
                LogDebug("Taskbar", "TryReclaimAutoHideBottomGap error: " + ex.Message);
            }
        }

        private static void TryRestoreSavedWorkArea(IntPtr primaryHwnd)
        {
            RECT saved;
            RECT savedBounds;
            bool needRestore;
            lock (_taskbarLock)
            {
                needRestore = _hasSavedWorkArea;
                saved = _savedWorkArea;
                savedBounds = _savedWorkAreaBounds;
                _hasSavedWorkArea = false;
                _lastWorkAreaReclaimMs = 0;
            }
            try
            {
                DisplayMonitorInfo primary = GetPrimaryMonitor();
                RECT cur = new RECT();
                bool hasCur = SystemParametersInfo(SPI_GETWORKAREA, 0, ref cur, 0);

                if (needRestore && RectsEqual(savedBounds, primary.BoundsPx))
                {
                    if (hasCur)
                    {
                        cur.bottom = saved.bottom;
                        SystemParametersInfo(SPI_SETWORKAREA, 0, ref cur, 0);
                    }
                    else
                    {
                        SystemParametersInfo(SPI_SETWORKAREA, 0, ref saved, 0);
                    }
                    return;
                }

                // Fresh process (--watchdog / --restore-taskbar / crash recovery) or monitor bounds changed:
                // if Windows native Auto-Hide is OFF and the visible taskbar is docked along the bottom edge,
                // shrink WorkArea.bottom back to tbRect.top in RAM only (preserving left/top/right).
                if (hasCur && primaryHwnd != IntPtr.Zero && (GetTaskbarState() & ABS_AUTOHIDE) == 0)
                {
                    RECT tbRect = new RECT();
                    int restoredBottom;
                    if (GetWindowRect(primaryHwnd, out tbRect)
                        && TryComputeRestoredBottomWorkArea(primary.BoundsPx, tbRect, cur, out restoredBottom))
                    {
                        cur.bottom = restoredBottom;
                        SystemParametersInfo(SPI_SETWORKAREA, 0, ref cur, 0);
                        LogDebug("Taskbar", "Restored WorkArea.bottom=" + restoredBottom + " from live bottom taskbar.");
                    }
                }
            }
            catch (Exception ex)
            {
                LogDebug("Taskbar", "TryRestoreSavedWorkArea error: " + ex.Message);
            }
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
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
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
                    return (int)SHAppBarMessage(ABM_GETSTATE, ref abd).ToUInt64();
                }
            }
            catch { }
            return -1;
        }

        public static bool IsTaskbarAutoHideEnabled()
        {
            int state = GetTaskbarState();
            return state >= 0 && (state & ABS_AUTOHIDE) != 0;
        }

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

        public static void CancelTrayActivation()
        {
            // No-op kept for clean lifecycle symmetry after eliminating global key synthesis.
        }

        /// <summary>
        /// Safely focuses the native Explorer taskbar without global keyboard synthesis.
        /// </summary>
        public static void OpenSystemTrayOverflow()
        {
            try
            {
                IntPtr tray = FindExplorerTaskbar();
                if (tray == IntPtr.Zero || !IsWindowVisible(tray) || !IsWindowEnabled(tray)) return;
                uint trayPid;
                GetWindowThreadProcessId(tray, out trayPid);
                if (trayPid != 0) AllowSetForegroundWindow((int)trayPid);
                SetForegroundWindow(tray);
            }
            catch (Exception ex)
            {
                LogDebug("Taskbar", "OpenSystemTrayOverflow error: " + ex.Message);
            }
        }

        private static uint GetExplorerShellPid()
        {
            uint shellPid;
            if (GetWindowThreadProcessId(GetShellWindow(), out shellPid) == 0) return 0;
            return shellPid;
        }

        public static IntPtr FindExplorerTaskbar()
        {
            uint shellPid = GetExplorerShellPid();
            string trustedExplorer = shellPid == 0 ? GetSystemExePath("explorer.exe") : null;
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (shellPid != 0)
                {
                    if (pid == shellPid) return h;
                }
                else if (pid != 0)
                {
                    string exePath, aumid;
                    if (TryGetProcessImageAndAumid(pid, out exePath, out aumid)
                        && !string.IsNullOrEmpty(exePath)
                        && string.Equals(exePath, trustedExplorer, StringComparison.OrdinalIgnoreCase))
                    {
                        return h;
                    }
                }
            }
            return IntPtr.Zero;
        }

        /// <summary>
        /// Demotes any non-Explorer Shell_TrayWnd windows (e.g. a leftover proxy) to HWND_BOTTOM
        /// so SHAppBarMessage reaches the real Windows Explorer taskbar.
        /// </summary>
        public static void DemoteNonExplorerTrayProxies()
        {
            try
            {
                uint shellPid = GetExplorerShellPid();
                string trustedExplorer = shellPid == 0 ? GetSystemExePath("explorer.exe") : null;
                IntPtr h = IntPtr.Zero;
                while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
                {
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    bool isExplorer = false;
                    if (shellPid != 0)
                    {
                        isExplorer = (pid == shellPid);
                    }
                    else if (pid != 0)
                    {
                        string exePath, aumid;
                        if (TryGetProcessImageAndAumid(pid, out exePath, out aumid)
                            && !string.IsNullOrEmpty(exePath)
                            && string.Equals(exePath, trustedExplorer, StringComparison.OrdinalIgnoreCase))
                        {
                            isExplorer = true;
                        }
                    }
                    if (!isExplorer)
                    {
                        SetWindowPos(h, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    }
                }
            }
            catch { }
        }

        private static List<IntPtr> FindExplorerSecondaryTaskbars(uint shellPid)
        {
            List<IntPtr> list = new List<IntPtr>();
            if (shellPid == 0) return list;
            IntPtr secondary = IntPtr.Zero;
            while ((secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            {
                uint pid;
                GetWindowThreadProcessId(secondary, out pid);
                if (pid == shellPid) list.Add(secondary);
            }
            return list;
        }

        public static int CountHiddenSecondaryTaskbars()
        {
            lock (_taskbarLock)
            {
                return _hiddenSecondaryTrays.Count;
            }
        }

        public static int CountExplorerSecondaryTaskbars()
        {
            try
            {
                uint shellPid = GetExplorerShellPid();
                if (shellPid == 0)
                {
                    IntPtr primary = FindExplorerTaskbar();
                    if (primary != IntPtr.Zero) GetWindowThreadProcessId(primary, out shellPid);
                }
                return FindExplorerSecondaryTaskbars(shellPid).Count;
            }
            catch
            {
                return 0;
            }
        }

        public static bool RestoreSecondaryTaskbars()
        {
            return RestoreSecondaryTaskbars(false);
        }

        public static bool RestoreSecondaryTaskbars(bool forceShowAll)
        {
            try
            {
                uint shellPid = GetExplorerShellPid();
                if (shellPid == 0)
                {
                    IntPtr primary = FindExplorerTaskbar();
                    if (primary != IntPtr.Zero) GetWindowThreadProcessId(primary, out shellPid);
                }

                HashSet<IntPtr> hiddenSnapshot;
                lock (_taskbarLock)
                {
                    hiddenSnapshot = new HashSet<IntPtr>(_hiddenSecondaryTrays);
                }

                bool secondaryReady = true;
                List<IntPtr> secondaries = FindExplorerSecondaryTaskbars(shellPid);
                for (int i = 0; i < secondaries.Count; i++)
                {
                    IntPtr secondary = secondaries[i];
                    bool wasHiddenByUs = hiddenSnapshot.Contains(secondary);
                    bool wasDisabled = !IsWindowEnabled(secondary);
                    EnableWindow(secondary, true);
                    if (forceShowAll || wasHiddenByUs || wasDisabled)
                    {
                        ShowWindow(secondary, SW_SHOW);
                        secondaryReady &= IsWindowVisible(secondary) && IsWindowEnabled(secondary);
                    }
                    else
                    {
                        secondaryReady &= IsWindowEnabled(secondary);
                    }
                }

                if (secondaryReady)
                {
                    lock (_taskbarLock)
                    {
                        _hiddenSecondaryTrays.Clear();
                        _lastHiddenIncludeSecondaries = false;
                    }
                }
                return secondaryReady;
            }
            catch (Exception ex)
            {
                LogDebug("TaskbarRestore", "RestoreSecondaryTaskbars exception: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// RAM-only restore for ephemeral hiding mode: makes primary (and any Kora-hidden secondary)
        /// taskbars visible and enabled again WITHOUT calling SHAppBarMessage(ABM_SETSTATE).
        /// </summary>
        public static bool RestoreTaskbarVisibilityOnly()
        {
            return RestoreTaskbarVisibilityOnly(false);
        }

        public static bool RestoreTaskbarVisibilityOnly(bool forceShowSecondaries)
        {
            try
            {
                IntPtr primary = FindExplorerTaskbar();
                if (primary == IntPtr.Zero)
                {
                    LogDebug("TaskbarRestore", "Primary Shell_TrayWnd not found for visibility restore.");
                    return false;
                }

                EnableWindow(primary, true);
                ShowWindow(primary, SW_SHOW);
                bool secondaryReady = RestoreSecondaryTaskbars(forceShowSecondaries);
                bool restored = secondaryReady && FindExplorerTaskbar() == primary
                    && IsWindowVisible(primary) && IsWindowEnabled(primary);
                if (restored)
                {
                    TryRestoreSavedWorkArea(primary);
                    lock (_taskbarLock)
                    {
                        _hiddenSecondaryTrays.Clear();
                        _lastHiddenPrimaryHwnd = IntPtr.Zero;
                        _lastHiddenShellPid = 0;
                        _lastHiddenOriginalState = -1;
                        _lastHiddenAllowModifyAutoHide = false;
                        _lastHiddenIncludeSecondaries = false;
                        _lastRehideAttemptMs = 0;
                    }
                }
                return restored;
            }
            catch (Exception ex)
            {
                LogDebug("TaskbarRestore", "RestoreTaskbarVisibilityOnly exception: " + ex.Message);
                return false;
            }
        }

        public static void EnsureTaskbarHidden()
        {
            EnsureTaskbarHidden(null);
        }

        public static void EnsureTaskbarHidden(Action rehideOnExplorerRestart)
        {
            try
            {
                IntPtr primary = FindExplorerTaskbar();
                uint shellPid = GetExplorerShellPid();
                if (shellPid == 0 && primary != IntPtr.Zero)
                {
                    GetWindowThreadProcessId(primary, out shellPid);
                }

                bool allowModifyAutoHide;
                bool includeSecondaries;
                lock (_taskbarLock)
                {
                    allowModifyAutoHide = _lastHiddenAllowModifyAutoHide;
                    includeSecondaries = _lastHiddenIncludeSecondaries;
                }

                if (primary != IntPtr.Zero)
                {
                    IntPtr lastPrimary;
                    uint lastShellPid;
                    int lastOriginalState;
                    bool shouldAttemptRehide = false;
                    lock (_taskbarLock)
                    {
                        lastPrimary = _lastHiddenPrimaryHwnd;
                        lastShellPid = _lastHiddenShellPid;
                        lastOriginalState = _lastHiddenOriginalState;
                        bool explorerRestarted = lastPrimary != IntPtr.Zero
                            && (primary != lastPrimary || (lastShellPid != 0 && shellPid != 0 && shellPid != lastShellPid))
                            && (!allowModifyAutoHide || lastOriginalState >= 0);
                        if (explorerRestarted)
                        {
                            long nowMs = _taskbarClock.ElapsedMilliseconds;
                            if (_lastRehideAttemptMs == 0 || nowMs - _lastRehideAttemptMs >= 500)
                            {
                                _lastRehideAttemptMs = nowMs;
                                shouldAttemptRehide = true;
                            }
                        }
                    }

                    // If Explorer restarted and created a new Shell_TrayWnd, re-apply hide
                    // via the caller's Explorer-priority wrapper so SHAppBarMessage never hits our tray proxy.
                    if (shouldAttemptRehide)
                    {
                        if (rehideOnExplorerRestart != null) rehideOnExplorerRestart();
                        else TryHideTaskbar(lastOriginalState, allowModifyAutoHide, includeSecondaries);
                        return;
                    }
                    if (IsWindowVisible(primary)) ShowWindow(primary, SW_HIDE);
                    // Keep Shell_TrayWnd enabled so Windows 11 Start menu / Win key dispatch keeps working.

                    if (!IsWindowVisible(primary))
                    {
                        bool shouldReclaim = false;
                        lock (_taskbarLock)
                        {
                            long nowMs = _taskbarClock.ElapsedMilliseconds;
                            if (_lastWorkAreaReclaimMs == 0 || nowMs - _lastWorkAreaReclaimMs >= 500)
                            {
                                _lastWorkAreaReclaimMs = nowMs;
                                shouldReclaim = true;
                            }
                        }
                        if (shouldReclaim)
                        {
                            TryReclaimAutoHideBottomGap();
                        }
                    }
                }

                if (includeSecondaries)
                {
                    List<IntPtr> secondaries = FindExplorerSecondaryTaskbars(shellPid);
                    for (int i = 0; i < secondaries.Count; i++)
                    {
                        IntPtr sec = secondaries[i];
                        bool visible = IsWindowVisible(sec);
                        if (visible)
                        {
                            lock (_taskbarLock)
                            {
                                _hiddenSecondaryTrays.Add(sec);
                            }
                            ShowWindow(sec, SW_HIDE);
                        }
                    }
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
                uint shellPid = GetExplorerShellPid();
                if (shellPid == 0) GetWindowThreadProcessId(primary, out shellPid);

                EnableWindow(primary, true);
                APPBARDATA abd = new APPBARDATA();
                abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
                abd.hWnd = primary;
                abd.lParam = new IntPtr(state);
                SHAppBarMessage(ABM_SETSTATE, ref abd);
                ShowWindow(primary, SW_SHOW);

                HashSet<IntPtr> hiddenSnapshot;
                lock (_taskbarLock)
                {
                    hiddenSnapshot = new HashSet<IntPtr>(_hiddenSecondaryTrays);
                }

                bool secondaryReady = true;
                List<IntPtr> secondaries = FindExplorerSecondaryTaskbars(shellPid);
                for (int i = 0; i < secondaries.Count; i++)
                {
                    IntPtr secondary = secondaries[i];
                    bool wasHiddenByUs = hiddenSnapshot.Contains(secondary);
                    bool wasDisabled = !IsWindowEnabled(secondary);
                    if (wasDisabled && !wasHiddenByUs)
                    {
                        lock (_taskbarLock) { _hiddenSecondaryTrays.Add(secondary); }
                    }
                    EnableWindow(secondary, true);
                    // Also restore and verify secondary taskbars disabled by a crashed parent process
                    // (watchdog recovery), while leaving Windows-hidden taskbars ("Show taskbar on all displays = Off") untouched.
                    if (wasHiddenByUs || wasDisabled)
                    {
                        ShowWindow(secondary, SW_SHOW);
                        secondaryReady &= IsWindowVisible(secondary) && IsWindowEnabled(secondary);
                    }
                    else
                    {
                        secondaryReady &= IsWindowEnabled(secondary);
                    }
                }

                int actual = (int)SHAppBarMessage(ABM_GETSTATE, ref abd).ToUInt64();
                bool restored = secondaryReady && FindExplorerTaskbar() == primary
                    && IsWindowVisible(primary) && IsWindowEnabled(primary)
                    && (actual & ABS_AUTOHIDE) == (state & ABS_AUTOHIDE);
                if (restored)
                {
                    TryRestoreSavedWorkArea(primary);
                    lock (_taskbarLock)
                    {
                        _hiddenSecondaryTrays.Clear();
                        _lastHiddenPrimaryHwnd = IntPtr.Zero;
                        _lastHiddenShellPid = 0;
                        _lastHiddenOriginalState = -1;
                        _lastHiddenIncludeSecondaries = false;
                        _lastRehideAttemptMs = 0;
                    }
                }
                else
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
            return TryHideTaskbar(originalState, true, false);
        }

        /// <summary>
        /// Hides the Windows taskbar in one of two explicit modes:
        /// - allowModifyAutoHide == false ("userAutoHideEphemeral"): RAM-only SW_HIDE with ZERO
        ///   SHAppBarMessage(ABM_SETSTATE) / StuckRects3 registry mutation.
        /// - allowModifyAutoHide == true ("koraManagedAutoHide"): SW_HIDE + RAM-only work-area reclaim,
        ///   keeping Shell_TrayWnd enabled for Win key / Start menu dispatch, paired with watchdog &
        ///   SessionJournal recovery.
        /// Secondary monitor taskbars (Shell_SecondaryTrayWnd) are NEVER touched unless hideSecondaries == true.
        /// </summary>
        public static bool TryHideTaskbar(int originalState, bool allowModifyAutoHide, bool hideSecondaries)
        {
            if (allowModifyAutoHide && (originalState < 0 || originalState > 3)) return false;
            if (!allowModifyAutoHide && (originalState < -1 || originalState > 3)) return false;
            try
            {
                IntPtr primary = FindExplorerTaskbar();
                if (primary == IntPtr.Zero) return false;
                uint shellPid = GetExplorerShellPid();
                if (shellPid == 0) GetWindowThreadProcessId(primary, out shellPid);

                // Never set ABS_AUTOHIDE via ABM_SETSTATE (causes a 2px gray seam under maximized
                // Chromium/Electron windows on Windows 11) and never call EnableWindow(false)
                // (Shell_TrayWnd owns Win key / Start menu dispatch). Keep taskbar hidden via
                // SW_HIDE and reclaim bottom WorkArea in RAM only.
                ShowWindow(primary, SW_HIDE);

                HashSet<IntPtr> prevHidden;
                lock (_taskbarLock)
                {
                    prevHidden = new HashSet<IntPtr>(_hiddenSecondaryTrays);
                }

                HashSet<IntPtr> newlyHidden = new HashSet<IntPtr>();
                if (hideSecondaries)
                {
                    List<IntPtr> secondaries = FindExplorerSecondaryTaskbars(shellPid);
                    for (int i = 0; i < secondaries.Count; i++)
                    {
                        IntPtr secondary = secondaries[i];
                        // Track currently visible secondaries, disabled ones from a prior crash,
                        // and secondaries already hidden by Kora (where EnableWindow stays true).
                        if (IsWindowVisible(secondary) || !IsWindowEnabled(secondary) || prevHidden.Contains(secondary))
                        {
                            newlyHidden.Add(secondary);
                            if (IsWindowVisible(secondary)) ShowWindow(secondary, SW_HIDE);
                        }
                    }

                    lock (_taskbarLock)
                    {
                        _hiddenSecondaryTrays.Clear();
                        foreach (IntPtr sec in newlyHidden) _hiddenSecondaryTrays.Add(sec);
                    }
                }

                bool hiddenOk = !IsWindowVisible(primary);
                if (!hiddenOk)
                {
                    LogDebug("Taskbar", (allowModifyAutoHide ? "Hide" : "Ephemeral hide") + " verification failed; visible=" + IsWindowVisible(primary));
                }

                if (hiddenOk)
                {
                    lock (_taskbarLock)
                    {
                        _lastHiddenPrimaryHwnd = primary;
                        _lastHiddenShellPid = shellPid;
                        _lastHiddenOriginalState = originalState;
                        _lastHiddenAllowModifyAutoHide = allowModifyAutoHide;
                        _lastHiddenIncludeSecondaries = hideSecondaries;
                        _lastRehideAttemptMs = 0;
                    }
                    TryReclaimAutoHideBottomGap();
                }
                return hiddenOk;
            }
            catch (Exception ex)
            {
                LogDebug("Taskbar", ex.Message);
                return false;
            }
        }
    }
}
