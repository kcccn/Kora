$ErrorActionPreference = "Stop"
Add-Type @"
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
public class TaskbarRestore {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public int lParam;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool IsWindowEnabled(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool EnableWindow(IntPtr hWnd, bool bEnable);
    [DllImport("shell32.dll")]
    public static extern uint SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

    public static IntPtr FindExplorerTaskbar() {
        IntPtr h = IntPtr.Zero;
        while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero) {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            try {
                using (Process p = Process.GetProcessById((int)pid)) {
                    if (string.Equals(p.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase)) {
                        return h;
                    }
                }
            } catch { }
        }
        return IntPtr.Zero;
    }

    public static int GetState() {
        IntPtr tb = FindExplorerTaskbar();
        if (tb == IntPtr.Zero) return 0;
        APPBARDATA abd = new APPBARDATA();
        abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
        abd.hWnd = tb;
        return (int)SHAppBarMessage(0x04, ref abd); // ABM_GETSTATE
    }

    public static bool Restore(int state) {
        IntPtr tb = FindExplorerTaskbar();
        if (tb == IntPtr.Zero) {
            return false;
        }
        EnableWindow(tb, true);
        APPBARDATA abd = new APPBARDATA();
        abd.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
        abd.hWnd = tb;
        abd.lParam = state;
        SHAppBarMessage(0x0A, ref abd); // ABM_SETSTATE
        ShowWindow(tb, 5); // SW_SHOW

        bool secondaryReady = true;
        IntPtr sec = IntPtr.Zero;
        while ((sec = FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) {
            EnableWindow(sec, true);
            ShowWindow(sec, 5);
            secondaryReady &= IsWindowVisible(sec) && IsWindowEnabled(sec);
        }
        int actual = (int)SHAppBarMessage(0x04, ref abd);
        return secondaryReady && FindExplorerTaskbar() == tb
            && IsWindowVisible(tb) && IsWindowEnabled(tb)
            && (actual & 1) == (state & 1);
    }
}
"@

$stateFile = Join-Path $env:LOCALAPPDATA "Kora\original-taskbar-state.txt"
$hasSaved = $false
$targetState = 0

if (Test-Path $stateFile) {
    $raw = [System.IO.File]::ReadAllText($stateFile).Trim()
    if (-not [int]::TryParse($raw, [ref]$targetState) -or $targetState -lt 0 -or $targetState -gt 3) {
        throw "Invalid taskbar backup. No changes made. Check $stateFile"
    }
    $hasSaved = $true
}

if (-not $hasSaved) {
    # No saved snapshot found: preserve user's existing flags (e.g. ABS_ALWAYSONTOP), only clear ABS_AUTOHIDE
    $current = [TaskbarRestore]::GetState()
    $targetState = $current -band (-bnot 1)
}

$restored = $false
for ($attempt = 1; $attempt -le 5; $attempt++) {
    if ([TaskbarRestore]::Restore($targetState)) {
        $restored = $true
        break
    }
    if ($attempt -lt 5) {
        Start-Sleep -Milliseconds 400
    }
}

if ($restored) {
    if ($hasSaved) {
        Remove-Item -LiteralPath $stateFile -Force
    }
    Write-Host "Taskbar restored to state=$targetState (from backup: $hasSaved)."
} else {
    throw "Explorer taskbar visibility, enabled state or auto-hide could not be verified. Any existing backup was retained at $stateFile"
}
