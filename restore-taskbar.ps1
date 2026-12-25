# Recommended: Use the built-in native command `Kora.exe --restore-taskbar` instead
# (no PowerShell ExecutionPolicy Bypass needed). This script remains available as a
# standalone emergency fallback if Kora.exe has already been deleted.

$ErrorActionPreference = "Stop"

# Stop any running/hung Kora processes first so their Shell_TrayWnd proxy cannot deadlock
# SHAppBarMessage and their 50ms timer cannot re-hide the taskbar during verification.
$koraProcs = @(Get-Process -Name "Kora" -ErrorAction SilentlyContinue)
if ($koraProcs.Count -gt 0) {
    Write-Host "Stopping $($koraProcs.Count) running Kora process(es) before restoring taskbar..."
    foreach ($p in $koraProcs) {
        try { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } catch { }
    }
    Start-Sleep -Milliseconds 300
}

Add-Type @"
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
public class TaskbarRestore {
    private static readonly HashSet<IntPtr> _restoringSecondaries = new HashSet<IntPtr>();
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public IntPtr lParam;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);
    [DllImport("user32.dll")]
    public static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool IsWindowEnabled(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool EnableWindow(IntPtr hWnd, bool bEnable);
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint dwFlags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref RECT pvParam, uint fWinIni);
    [DllImport("shell32.dll")]
    public static extern UIntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private const uint SPI_GETWORKAREA = 0x0030;
    private const uint SPI_SETWORKAREA = 0x002F;
    private const uint MONITOR_DEFAULTTOPRIMARY = 1;
    private const int ABS_AUTOHIDE = 1;

    private static void RestoreBottomWorkAreaIfNeeded(IntPtr tb) {
        if (tb == IntPtr.Zero) return;
        APPBARDATA abd = new APPBARDATA();
        abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
        abd.hWnd = tb;
        int curState = (int)SHAppBarMessage(0x04, ref abd).ToUInt64(); // ABM_GETSTATE
        if ((curState & ABS_AUTOHIDE) != 0) return;

        IntPtr hMon = MonitorFromWindow(tb, MONITOR_DEFAULTTOPRIMARY);
        if (hMon == IntPtr.Zero) return;
        MONITORINFO mi = new MONITORINFO();
        mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
        if (!GetMonitorInfo(hMon, ref mi)) return;

        RECT tbRect;
        if (!GetWindowRect(tb, out tbRect)) return;

        RECT monBounds = mi.rcMonitor;
        int monW = monBounds.right - monBounds.left;
        int tbW = tbRect.right - tbRect.left;
        int tbH = monBounds.bottom - tbRect.top;
        bool isBottomDocked =
            tbRect.bottom == monBounds.bottom &&
            tbRect.top > monBounds.top &&
            tbH >= 1 && tbH <= 160 &&
            monW > 0 && tbW > (monW / 2);
        if (!isBottomDocked) return;

        RECT workArea = new RECT();
        if (!SystemParametersInfo(SPI_GETWORKAREA, 0, ref workArea, 0)) return;
        if (workArea.bottom > tbRect.top) {
            workArea.bottom = tbRect.top; // preserve left/top/right (e.g. top AppBar)
            SystemParametersInfo(SPI_SETWORKAREA, 0, ref workArea, 0);
        }
    }

    public static uint GetExplorerPid() {
        uint shellPid;
        if (GetWindowThreadProcessId(GetShellWindow(), out shellPid) != 0 && shellPid != 0)
            return shellPid;
        return 0;
    }

    private static bool IsExplorerProcess(uint pid) {
        if (pid == 0) return false;
        try {
            using (Process p = Process.GetProcessById((int)pid)) {
                return string.Equals(p.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase);
            }
        } catch {
            return false;
        }
    }

    public static void DemoteNonExplorerTrayProxies() {
        uint shellPid = GetExplorerPid();
        IntPtr h = IntPtr.Zero;
        while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero) {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            bool isExplorer = shellPid != 0 ? (pid == shellPid) : IsExplorerProcess(pid);
            if (!isExplorer) {
                SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, 0x0013); // HWND_BOTTOM | SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE
            }
        }
    }

    public static IntPtr FindExplorerTaskbar() {
        uint shellPid = GetExplorerPid();
        IntPtr h = IntPtr.Zero;
        while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero) {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (shellPid != 0) {
                if (pid == shellPid) return h;
            } else if (IsExplorerProcess(pid)) {
                return h;
            }
        }
        return IntPtr.Zero;
    }

    public static int GetState() {
        DemoteNonExplorerTrayProxies();
        IntPtr tb = FindExplorerTaskbar();
        if (tb == IntPtr.Zero) return -1;
        APPBARDATA abd = new APPBARDATA();
        abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
        abd.hWnd = tb;
        return (int)SHAppBarMessage(0x04, ref abd).ToUInt64(); // ABM_GETSTATE
    }

    public static bool RestoreVisibilityOnly(bool restoreSecondaries) {
        DemoteNonExplorerTrayProxies();
        uint shellPid = GetExplorerPid();
        IntPtr tb = FindExplorerTaskbar();
        if (tb == IntPtr.Zero) {
            return false;
        }
        if (shellPid == 0) {
            GetWindowThreadProcessId(tb, out shellPid);
        }
        EnableWindow(tb, true);
        ShowWindow(tb, 5); // SW_SHOW (Zero ABM_SETSTATE / StuckRects3 writes)
        RestoreBottomWorkAreaIfNeeded(tb);

        bool secondaryReady = true;
        IntPtr sec = IntPtr.Zero;
        while ((sec = FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) {
            uint secPid;
            GetWindowThreadProcessId(sec, out secPid);
            if (shellPid != 0 && secPid != shellPid) continue;
            bool wasDisabled = !IsWindowEnabled(sec);
            if (wasDisabled) _restoringSecondaries.Add(sec);
            bool shouldShow = restoreSecondaries || wasDisabled || _restoringSecondaries.Contains(sec);
            EnableWindow(sec, true);
            if (shouldShow) {
                ShowWindow(sec, 5);
                secondaryReady &= IsWindowVisible(sec) && IsWindowEnabled(sec);
            } else {
                secondaryReady &= IsWindowEnabled(sec);
            }
        }
        bool restored = secondaryReady && FindExplorerTaskbar() == tb
            && IsWindowVisible(tb) && IsWindowEnabled(tb);
        if (restored) {
            _restoringSecondaries.Clear();
        }
        return restored;
    }

    public static bool Restore(int state) {
        DemoteNonExplorerTrayProxies();
        uint shellPid = GetExplorerPid();
        IntPtr tb = FindExplorerTaskbar();
        if (tb == IntPtr.Zero) {
            return false;
        }
        if (shellPid == 0) {
            GetWindowThreadProcessId(tb, out shellPid);
        }
        EnableWindow(tb, true);
        APPBARDATA abd = new APPBARDATA();
        abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
        abd.hWnd = tb;
        abd.lParam = new IntPtr(state);
        SHAppBarMessage(0x0A, ref abd); // ABM_SETSTATE
        ShowWindow(tb, 5); // SW_SHOW
        RestoreBottomWorkAreaIfNeeded(tb);

        bool secondaryReady = true;
        IntPtr sec = IntPtr.Zero;
        while ((sec = FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) {
            uint secPid;
            GetWindowThreadProcessId(sec, out secPid);
            if (shellPid != 0 && secPid != shellPid) continue;
            bool wasDisabled = !IsWindowEnabled(sec);
            if (wasDisabled) _restoringSecondaries.Add(sec);
            bool shouldShow = wasDisabled || _restoringSecondaries.Contains(sec);
            EnableWindow(sec, true);
            if (shouldShow) {
                ShowWindow(sec, 5);
                secondaryReady &= IsWindowVisible(sec) && IsWindowEnabled(sec);
            } else {
                // Leave Windows-hidden secondary taskbars ("Show taskbar on all displays = Off") untouched
                secondaryReady &= IsWindowEnabled(sec);
            }
        }
        int actual = (int)SHAppBarMessage(0x04, ref abd).ToUInt64();
        bool restored = secondaryReady && FindExplorerTaskbar() == tb
            && IsWindowVisible(tb) && IsWindowEnabled(tb)
            && (actual & 1) == (state & 1);
        if (restored) {
            _restoringSecondaries.Clear();
        }
        return restored;
    }
}
"@

$koraDir = Join-Path $env:LOCALAPPDATA "Kora"
$stateFile = Join-Path $koraDir "original-taskbar-state.txt"
$journalFile = Join-Path $koraDir "session-journal.json"
$hasSaved = $false
$hasJournal = $false
$ephemeralOnly = $false
$restoreSecondaries = $false
$targetState = -1

if (Test-Path $stateFile) {
    $raw = [System.IO.File]::ReadAllText($stateFile).Trim()
    if (-not [int]::TryParse($raw, [ref]$targetState) -or $targetState -lt 0 -or $targetState -gt 3) {
        throw "Invalid taskbar backup. No changes made. Check $stateFile"
    }
    $hasSaved = $true
} elseif (Test-Path $journalFile) {
    try {
        $journal = [System.IO.File]::ReadAllText($journalFile) | ConvertFrom-Json
        if ($null -ne $journal) {
            if ($journal.HidSecondaryTaskbars -eq $true) {
                $restoreSecondaries = $true
            }
            if ($journal.MutatedAutoHide -eq $false) {
                $ephemeralOnly = $true
            } elseif ($null -ne $journal.OriginalTaskbarState) {
                $parsedState = [int]$journal.OriginalTaskbarState
                if ($parsedState -ge 0 -and $parsedState -le 3) {
                    $targetState = $parsedState
                    $hasJournal = $true
                }
            }
        }
    } catch {
        Write-Warning "Could not parse $journalFile; falling back to live Explorer state."
    }
}

$restored = $false
for ($attempt = 1; $attempt -le 5; $attempt++) {
    if ($ephemeralOnly) {
        if ([TaskbarRestore]::RestoreVisibilityOnly($restoreSecondaries)) {
            $restored = $true
            break
        }
    } else {
        if (-not $hasSaved -and -not $hasJournal) {
            # Query live Explorer inside retry loop so an offline Explorer does not default to state=0
            $current = [TaskbarRestore]::GetState()
            if ($current -lt 0) {
                if ($attempt -lt 5) { Start-Sleep -Milliseconds 400 }
                continue
            }
            $targetState = $current -band (-bnot 1)
        }

        if ([TaskbarRestore]::Restore($targetState)) {
            $restored = $true
            break
        }
    }
    if ($attempt -lt 5) {
        Start-Sleep -Milliseconds 400
    }
}

if ($restored) {
    if (Test-Path $stateFile) {
        Remove-Item -LiteralPath $stateFile -Force
    }
    if (Test-Path $journalFile) {
        Remove-Item -LiteralPath $journalFile -Force
    }
    if ($ephemeralOnly) {
        Write-Host "Taskbar visibility restored (zero registry writes; preserved native Auto-Hide setting)."
    } else {
        Write-Host "Taskbar restored to state=$targetState (from backup: $($hasSaved -or $hasJournal))."
    }
} else {
    throw "Explorer taskbar visibility, enabled state or auto-hide could not be verified. Any existing backup/journal was retained under $koraDir"
}
