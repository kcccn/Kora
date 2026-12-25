using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;

namespace Kora
{
    internal static partial class NativeMethods
    {
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        private struct UwpWindowIdentity
        {
            public string Aumid;
            public string ExePath;
            public string ChildProcessName;
        }

        private static readonly Dictionary<IntPtr, UwpWindowIdentity> _uwpIdentityCache = new Dictionary<IntPtr, UwpWindowIdentity>();
        private static readonly object _uwpCacheLock = new object();
        private static readonly Dictionary<string, string> _friendlyAppNames = BuildFriendlyAppNames();

        private static Dictionary<string, string> BuildFriendlyAppNames()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // System & Shells
            map["explorer"] = "Finder";
            map["WindowsTerminal"] = "Terminal";
            map["wt"] = "Terminal";
            map["powershell"] = "PowerShell";
            map["pwsh"] = "PowerShell";
            map["cmd"] = "Command Prompt";
            map["conhost"] = "Terminal";
            map["Taskmgr"] = "Task Manager";
            map["SystemSettings"] = "Settings";
            map["control"] = "Control Panel";
            map["regedit"] = "Registry Editor";
            map["mstsc"] = "Remote Desktop";
            map["notepad"] = "Notepad";
            map["mspaint"] = "Paint";
            map["SnippingTool"] = "Snipping Tool";
            map["ScreenClippingHost"] = "Snipping Tool";
            map["CalculatorApp"] = "Calculator";
            map["WinStore.App"] = "Microsoft Store";
            map["Photos"] = "Photos";
            map["Microsoft.Photos"] = "Photos";
            // Browsers
            map["msedge"] = "Edge";
            map["chrome"] = "Chrome";
            map["firefox"] = "Firefox";
            map["brave"] = "Brave";
            map["arc"] = "Arc";
            map["vivaldi"] = "Vivaldi";
            map["opera"] = "Opera";
            map["zen"] = "Zen";
            // Editors & IDEs
            map["Code"] = "VS Code";
            map["Code - Insiders"] = "VS Code";
            map["Cursor"] = "Cursor";
            map["Windsurf"] = "Windsurf";
            map["Antigravity"] = "Antigravity";
            map["devenv"] = "Visual Studio";
            map["idea64"] = "IntelliJ IDEA";
            map["pycharm64"] = "PyCharm";
            map["webstorm64"] = "WebStorm";
            map["rider64"] = "Rider";
            map["clion64"] = "CLion";
            map["goland64"] = "GoLand";
            map["datagrip64"] = "DataGrip";
            map["studio64"] = "Android Studio";
            map["sublime_text"] = "Sublime Text";
            map["notepad++"] = "Notepad++";
            map["Zed"] = "Zed";
            map["GitHubDesktop"] = "GitHub Desktop";
            map["Docker Desktop"] = "Docker";
            map["Postman"] = "Postman";
            map["Apifox"] = "Apifox";
            map["dbeaver"] = "DBeaver";
            // AI, Notes & Knowledge
            map["ChatGPT"] = "ChatGPT";
            map["Claude"] = "Claude";
            map["Notion"] = "Notion";
            map["Obsidian"] = "Obsidian";
            map["Typora"] = "Typora";
            map["Logseq"] = "Logseq";
            map["XMind"] = "XMind";
            map["Zotero"] = "Zotero";
            // Communication & Meetings
            map["Weixin"] = "WeChat";
            map["WeChat"] = "WeChat";
            map["WXWork"] = "WeCom";
            map["Feishu"] = "Feishu";
            map["Lark"] = "Feishu";
            map["DingTalk"] = "DingTalk";
            map["QQ"] = "QQ";
            map["QQScLauncher"] = "QQ";
            map["TIM"] = "TIM";
            map["wemeetapp"] = "Tencent Meeting";
            map["Telegram"] = "Telegram";
            map["Discord"] = "Discord";
            map["Slack"] = "Slack";
            map["Zoom"] = "Zoom";
            map["ms-teams"] = "Teams";
            map["Teams"] = "Teams";
            // Office & PDF
            map["WINWORD"] = "Word";
            map["EXCEL"] = "Excel";
            map["POWERPNT"] = "PowerPoint";
            map["OUTLOOK"] = "Outlook";
            map["olk"] = "Outlook";
            map["ONENOTE"] = "OneNote";
            map["wps"] = "WPS Office";
            map["et"] = "WPS Spreadsheets";
            map["wpp"] = "WPS Presentation";
            map["wpspdf"] = "WPS PDF";
            map["Acrobat"] = "Acrobat";
            map["AcroRd32"] = "Acrobat";
            map["SumatraPDF"] = "SumatraPDF";
            // Media, Design & Gaming
            map["Steam"] = "Steam";
            map["steamwebhelper"] = "Steam";
            map["Spotify"] = "Spotify";
            map["cloudmusic"] = "NetEase Music";
            map["QQMusic"] = "QQ Music";
            map["vlc"] = "VLC";
            map["PotPlayerMini64"] = "PotPlayer";
            map["PotPlayerMini"] = "PotPlayer";
            map["mpv"] = "mpv";
            map["Photoshop"] = "Photoshop";
            map["Illustrator"] = "Illustrator";
            map["Figma"] = "Figma";
            map["blender"] = "Blender";
            // Utilities
            map["BaiduNetdisk"] = "Baidu Netdisk";
            map["YoudaoDict"] = "Youdao Dict";
            map["Snipaste"] = "Snipaste";
            map["PixPin"] = "PixPin";
            map["Everything"] = "Everything";
            map["7zFM"] = "7-Zip";
            map["WinRAR"] = "WinRAR";
            map["clash-verge"] = "Clash Verge";
            map["v2rayN"] = "v2rayN";
            map["FlClash"] = "FlClash";
            return map;
        }

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageName(
            IntPtr hProcess,
            uint dwFlags,
            StringBuilder lpExeName,
            ref uint lpdwSize);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetApplicationUserModelId(
            IntPtr hProcess,
            ref uint applicationUserModelIdLength,
            StringBuilder applicationUserModelId);

        /// <summary>
        /// Reads executable path and MSIX/UWP AUMID using PROCESS_QUERY_LIMITED_INFORMATION
        /// so even elevated processes (e.g. Task Manager, Admin Terminal) can be queried without UAC.
        /// </summary>
        public static bool TryGetProcessImageAndAumid(uint pid, out string exePath, out string aumid)
        {
            exePath = null;
            aumid = null;
            if (pid == 0) return false;
            IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero) return false;
            try
            {
                uint pathLen = 1024;
                StringBuilder pathSb = new StringBuilder((int)pathLen);
                if (QueryFullProcessImageName(hProc, 0, pathSb, ref pathLen) && pathLen > 0)
                {
                    exePath = pathSb.ToString();
                }

                uint aumidLen = 256;
                StringBuilder aumidSb = new StringBuilder((int)aumidLen);
                if (GetApplicationUserModelId(hProc, ref aumidLen, aumidSb) == 0 && aumidSb.Length > 0)
                {
                    aumid = aumidSb.ToString();
                }
                return exePath != null || aumid != null;
            }
            catch
            {
                return false;
            }
            finally
            {
                CloseHandle(hProc);
            }
        }

        private static string GetProcessNameFast(uint pid, string exePath)
        {
            if (!string.IsNullOrEmpty(exePath))
            {
                try { return Path.GetFileNameWithoutExtension(exePath); } catch { }
            }
            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName;
                }
            }
            catch
            {
                return null;
            }
        }

        private static string TryMapKnownFriendlyName(string processName, string aumid)
        {
            if (!string.IsNullOrEmpty(aumid))
            {
                if (aumid.IndexOf("immersivecontrolpanel", StringComparison.OrdinalIgnoreCase) >= 0) return "Settings";
                if (aumid.IndexOf("OpenAI.ChatGPT", StringComparison.OrdinalIgnoreCase) >= 0) return "ChatGPT";
                if (aumid.IndexOf("Microsoft.WindowsTerminal", StringComparison.OrdinalIgnoreCase) >= 0) return "Terminal";
                if (aumid.IndexOf("Microsoft.WindowsCalculator", StringComparison.OrdinalIgnoreCase) >= 0) return "Calculator";
                if (aumid.IndexOf("Microsoft.WindowsNotepad", StringComparison.OrdinalIgnoreCase) >= 0) return "Notepad";
                if (aumid.IndexOf("Microsoft.Paint", StringComparison.OrdinalIgnoreCase) >= 0) return "Paint";
                if (aumid.IndexOf("Microsoft.ScreenSketch", StringComparison.OrdinalIgnoreCase) >= 0) return "Snipping Tool";
                if (aumid.IndexOf("Microsoft.WindowsStore", StringComparison.OrdinalIgnoreCase) >= 0) return "Microsoft Store";
                if (aumid.IndexOf("Microsoft.Windows.Photos", StringComparison.OrdinalIgnoreCase) >= 0) return "Photos";
            }

            if (!string.IsNullOrEmpty(processName))
            {
                string mapped;
                if (_friendlyAppNames.TryGetValue(processName, out mapped))
                {
                    return mapped;
                }
            }
            return null;
        }

        internal static string MapFriendlyAppName(string processName, string windowTitle, string aumid)
        {
            string known = TryMapKnownFriendlyName(processName, aumid);
            if (known != null) return known;

            if (string.Equals(processName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrEmpty(processName))
            {
                if (!string.IsNullOrWhiteSpace(windowTitle))
                {
                    string clean = windowTitle.Trim();
                    int sep = clean.LastIndexOf(" - ", StringComparison.Ordinal);
                    if (sep > 0 && clean.Length - sep <= 28)
                    {
                        clean = clean.Substring(sep + 3).Trim();
                    }
                    return clean.Length > 24 ? clean.Substring(0, 24) + "…" : clean;
                }
                return "Finder";
            }

            return processName.Length > 24 ? processName.Substring(0, 24) + "…" : processName;
        }

        internal static string ResolveDockDisplayName(string processName, string childProcessName, string windowTitle, string aumid, bool isUwpHost)
        {
            string primaryProc = !string.IsNullOrEmpty(childProcessName) ? childProcessName : processName;
            string known = TryMapKnownFriendlyName(primaryProc, aumid);
            if (known == null && !string.IsNullOrEmpty(childProcessName))
            {
                known = TryMapKnownFriendlyName(processName, null);
            }
            if (known != null) return known;

            string displayName = (windowTitle ?? "").Trim();
            if (!isUwpHost)
            {
                int sep = displayName.LastIndexOf(" - ", StringComparison.Ordinal);
                if (sep > 0 && displayName.Length - sep <= 28)
                    displayName = displayName.Substring(sep + 3).Trim();
            }
            if (displayName.Length > 24)
                displayName = displayName.Substring(0, 24) + "…";
            return displayName;
        }

        public static string GetActiveProcessFriendlyName(IntPtr excludePid)
        {
            try
            {
                IntPtr fg = FindEffectiveForegroundWindow(excludePid);
                if (fg == IntPtr.Zero) return "Finder";

                uint excludePidVal = unchecked((uint)excludePid.ToInt64());
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0 || pid == excludePidVal) return "Finder";

                string exePath, aumid;
                TryGetProcessImageAndAumid(pid, out exePath, out aumid);
                string name = GetProcessNameFast(pid, exePath);
                if (string.IsNullOrEmpty(name)) return "Finder";

                string effectiveProc = name;
                string effectiveAumid = aumid;
                string title = null;
                if (string.Equals(name, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                {
                    UwpWindowIdentity uwpId = ResolveUwpWindowIdentity(fg, pid);
                    if (!string.IsNullOrEmpty(uwpId.ChildProcessName) && _friendlyAppNames.ContainsKey(uwpId.ChildProcessName))
                        effectiveProc = uwpId.ChildProcessName;
                    if (!string.IsNullOrEmpty(uwpId.Aumid))
                        effectiveAumid = uwpId.Aumid;

                    int len = GetWindowTextLength(fg);
                    if (len > 0)
                    {
                        StringBuilder sb = new StringBuilder(len + 1);
                        GetWindowText(fg, sb, sb.Capacity);
                        title = sb.ToString();
                    }
                }

                return MapFriendlyAppName(effectiveProc, title, effectiveAumid);
            }
            catch
            {
                return "Finder";
            }
        }

        public const uint DWM_TNP_RECTDESTINATION = 0x00000001u;
        public const uint DWM_TNP_RECTSOURCE = 0x00000002u;
        public const uint DWM_TNP_OPACITY = 0x00000004u;
        public const uint DWM_TNP_VISIBLE = 0x00000008u;
        public const uint DWM_TNP_SOURCECLIENTAREAONLY = 0x00000010u;

        private const int MaxWindowsPerApp = 12;

        [StructLayout(LayoutKind.Sequential)]
        public struct PSIZE
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct DWM_THUMBNAIL_PROPERTIES
        {
            public uint dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fSourceClientAreaOnly;
        }

        [DllImport("dwmapi.dll")]
        public static extern int DwmRegisterThumbnail(IntPtr hwndDestination, IntPtr hwndSource, out IntPtr phThumbnailId);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUnregisterThumbnail(IntPtr hThumbnailId);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUpdateThumbnailProperties(IntPtr hThumbnailId, ref DWM_THUMBNAIL_PROPERTIES ptnProperties);

        [DllImport("dwmapi.dll")]
        public static extern int DwmQueryThumbnailSourceSize(IntPtr hThumbnail, out PSIZE pSize);

        internal class WindowEntry
        {
            public IntPtr HWnd { get; set; }
            public string Title { get; set; }
            public bool IsMinimized { get; set; }
        }

        internal class OpenWindowApp
        {
            public OpenWindowApp()
            {
                Windows = new List<WindowEntry>();
            }

            public string Key { get; set; }
            public string Name { get; set; }
            public string ProcessName { get; set; }
            public string ChildProcessName { get; set; }
            public string ExePath { get; set; }
            public string Aumid { get; set; }
            public IntPtr HWnd { get; set; }
            public ImageSource Icon { get; set; }
            public List<WindowEntry> Windows { get; set; }
        }

        private static UwpWindowIdentity ResolveUwpWindowIdentity(IntPtr frameHwnd, uint hostPid)
        {
            UwpWindowIdentity id = new UwpWindowIdentity();
            EnumChildWindows(frameHwnd, delegate(IntPtr child, IntPtr lp)
            {
                uint childPid;
                GetWindowThreadProcessId(child, out childPid);
                if (childPid != 0 && childPid != hostPid)
                {
                    string e, a;
                    if (TryGetProcessImageAndAumid(childPid, out e, out a))
                    {
                        id.ExePath = e;
                        id.Aumid = a;
                        id.ChildProcessName = GetProcessNameFast(childPid, e);
                        if (!string.IsNullOrEmpty(id.Aumid)) return false;
                    }
                }
                return true;
            }, IntPtr.Zero);

            lock (_uwpCacheLock)
            {
                if (!string.IsNullOrEmpty(id.Aumid) || !string.IsNullOrEmpty(id.ChildProcessName))
                {
                    if (_uwpIdentityCache.Count > 128)
                    {
                        List<IntPtr> stale = new List<IntPtr>();
                        foreach (IntPtr h in _uwpIdentityCache.Keys)
                        {
                            if (!IsWindow(h)) stale.Add(h);
                        }
                        for (int i = 0; i < stale.Count; i++) _uwpIdentityCache.Remove(stale[i]);
                    }
                    _uwpIdentityCache[frameHwnd] = id;
                    return id;
                }

                // Minimized UWP windows often detach their CoreWindow child; reuse last known identity for this HWND
                UwpWindowIdentity cached;
                if (_uwpIdentityCache.TryGetValue(frameHwnd, out cached))
                {
                    return cached;
                }
            }
            return id;
        }

        public static List<OpenWindowApp> GetVisibleTaskbarApps(IntPtr selfPid, out HashSet<string> visibleProcessNames)
        {
            List<OpenWindowApp> results = new List<OpenWindowApp>();
            HashSet<string> running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, OpenWindowApp> byKey = new Dictionary<string, OpenWindowApp>(StringComparer.OrdinalIgnoreCase);

            uint selfPidVal = unchecked((uint)selfPid.ToInt64());
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                try
                {
                    if (!IsWindowVisible(hWnd)) return true;

                    int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
                    bool hasAppWindow = (exStyle & WS_EX_APPWINDOW) != 0;
                    if (!hasAppWindow)
                    {
                        if (GetWindow(hWnd, GW_OWNER) != IntPtr.Zero) return true;
                        if ((exStyle & WS_EX_TOOLWINDOW) != 0) return true;
                        if ((exStyle & WS_EX_NOACTIVATE) != 0) return true;
                    }

                    uint pid;
                    GetWindowThreadProcessId(hWnd, out pid);
                    if (pid == 0 || pid == selfPidVal) return true;

                    StringBuilder cls = new StringBuilder(64);
                    GetClassName(hWnd, cls, cls.Capacity);
                    string clsName = cls.ToString();
                    if (IsDesktopShellClass(clsName) || IsShellOverlayClass(clsName))
                        return true;

                    int cloaked = 0;
                    if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                        return true;

                    int titleLen = GetWindowTextLength(hWnd);
                    if (titleLen <= 0) return true;

                    string exePath, aumid;
                    TryGetProcessImageAndAumid(pid, out exePath, out aumid);
                    string procName = GetProcessNameFast(pid, exePath);
                    if (string.IsNullOrEmpty(procName)) return true;

                    if (string.Equals(procName, "TextInputHost", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(procName, "SearchHost", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(procName, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(procName, "ShellExperienceHost", StringComparison.OrdinalIgnoreCase))
                        return true;

                    StringBuilder titleSb = new StringBuilder(titleLen + 1);
                    GetWindowText(hWnd, titleSb, titleSb.Capacity);
                    string title = titleSb.ToString().Trim();
                    if (string.IsNullOrEmpty(title)) return true;

                    running.Add(procName);

                    bool isUwpHost = string.Equals(procName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase);
                    string resolvedAumid = aumid;
                    string resolvedExe = isUwpHost ? null : exePath;
                    string childProcName = null;
                    string key;
                    if (isUwpHost)
                    {
                        UwpWindowIdentity uwpId = ResolveUwpWindowIdentity(hWnd, pid);
                        childProcName = uwpId.ChildProcessName;
                        if (!string.IsNullOrEmpty(childProcName)) running.Add(childProcName);
                        if (!string.IsNullOrEmpty(uwpId.Aumid))
                        {
                            resolvedAumid = uwpId.Aumid;
                            if (resolvedAumid.IndexOf("immersivecontrolpanel", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                running.Add("SystemSettings");
                            }
                            key = "uwp:" + uwpId.Aumid;
                        }
                        else
                        {
                            key = "uwp:hwnd:" + hWnd.ToInt64().ToString("X");
                        }
                    }
                    else
                    {
                        key = "proc:" + procName;
                    }

                    WindowEntry entry = new WindowEntry();
                    entry.HWnd = hWnd;
                    entry.Title = title;
                    entry.IsMinimized = IsIconic(hWnd);

                    OpenWindowApp existing;
                    if (byKey.TryGetValue(key, out existing))
                    {
                        if (existing.Windows.Count < MaxWindowsPerApp)
                        {
                            existing.Windows.Add(entry);
                        }
                        return true;
                    }

                    string displayName = ResolveDockDisplayName(procName, childProcName, title, resolvedAumid, isUwpHost);

                    OpenWindowApp app = new OpenWindowApp();
                    app.Key = key;
                    app.Name = displayName;
                    app.ProcessName = procName;
                    app.ChildProcessName = childProcName;
                    app.ExePath = resolvedExe;
                    app.Aumid = resolvedAumid;
                    app.HWnd = hWnd;
                    app.Icon = GetWindowIconCached(key, hWnd, app.ExePath, app.Aumid);
                    app.Windows.Add(entry);
                    byKey[key] = app;
                    results.Add(app);
                }
                catch { }
                return true;
            }, IntPtr.Zero);

            visibleProcessNames = running;
            return results;
        }

        private static readonly IntPtr HWND_TOP = IntPtr.Zero;

        private static void ActivateWindowReliably(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return;

            uint targetPid;
            uint targetThread = GetWindowThreadProcessId(hWnd, out targetPid);
            if (targetPid != 0) AllowSetForegroundWindow((int)targetPid);

            // Fast path when Kora already owns foreground rights
            if (SetForegroundWindow(hWnd) && GetForegroundWindow() == hWnd)
            {
                BringWindowToTop(hWnd);
                return;
            }

            // From a WS_EX_NOACTIVATE Dock over a maximized/fullscreen window, Windows
            // ForegroundLockTimeout blocks plain SetForegroundWindow. Temporarily attach
            // input queues to the current foreground thread (and target thread) to transfer
            // foreground & Z-order cleanly without any keybd_event synthesis.
            IntPtr fg = GetForegroundWindow();
            uint fgPid;
            uint fgThread = (fg != IntPtr.Zero) ? GetWindowThreadProcessId(fg, out fgPid) : 0u;
            uint curThread = GetCurrentThreadId();

            bool attachedFg = false;
            bool attachedTarget = false;
            try
            {
                if (fgThread != 0 && fgThread != curThread)
                {
                    attachedFg = AttachThreadInput(curThread, fgThread, true);
                }
                if (targetThread != 0 && targetThread != curThread && targetThread != fgThread)
                {
                    attachedTarget = AttachThreadInput(curThread, targetThread, true);
                }

                BringWindowToTop(hWnd);
                SetWindowPos(hWnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                SetForegroundWindow(hWnd);
            }
            catch { }
            finally
            {
                if (attachedTarget) { try { AttachThreadInput(curThread, targetThread, false); } catch { } }
                if (attachedFg) { try { AttachThreadInput(curThread, fgThread, false); } catch { } }
            }

            if (GetForegroundWindow() != hWnd)
            {
                // Last-resort Z-order raise for windows buried beneath a fullscreen window
                bool wasTopmost = (GetWindowLong(hWnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
                if (!wasTopmost)
                {
                    SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                    SetWindowPos(hWnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                }
                SwitchToThisWindow(hWnd, true);
                SetForegroundWindow(hWnd);
            }
        }

        public static bool ActivateWindowOnly(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return false;
            try
            {
                if (IsIconic(hWnd))
                {
                    ShowWindow(hWnd, SW_RESTORE);
                }
                ActivateWindowReliably(hWnd);
                return true;
            }
            catch { return false; }
        }

        public static bool FocusOrToggleWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return false;
            try
            {
                if (IsIconic(hWnd))
                {
                    ShowWindow(hWnd, SW_RESTORE);
                    ActivateWindowReliably(hWnd);
                    return true;
                }
                if (GetForegroundWindow() == hWnd)
                {
                    ShowWindow(hWnd, SW_MINIMIZE);
                    return true;
                }
                ActivateWindowReliably(hWnd);
                return true;
            }
            catch { return false; }
        }

        public static void CloseWindowAsync(IntPtr hWnd)
        {
            if (hWnd != IntPtr.Zero && IsWindow(hWnd))
            {
                PostMessage(hWnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
        }

        private static IntPtr FindPrimaryProcessWindow(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return IntPtr.Zero;
            try
            {
                HashSet<uint> targetPids = new HashSet<uint>();
                Process[] procs = Process.GetProcessesByName(processName);
                try
                {
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try { targetPids.Add((uint)procs[i].Id); } catch { }
                    }
                }
                finally
                {
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try { procs[i].Dispose(); } catch { }
                    }
                }
                if (targetPids.Count == 0) return IntPtr.Zero;

                // Walk Z-order to locate a real visible top-level application window (avoids hitting
                // Shell_TrayWnd / Progman on explorer.exe or hidden helper HWNDs in Electron/Chromium).
                IntPtr found = IntPtr.Zero;
                StringBuilder cls = new StringBuilder(64);
                EnumWindows(delegate(IntPtr hWnd, IntPtr lp)
                {
                    if (!IsWindowVisible(hWnd)) return true;
                    uint pid;
                    GetWindowThreadProcessId(hWnd, out pid);
                    if (!targetPids.Contains(pid)) return true;

                    int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
                    bool hasAppWindow = (exStyle & WS_EX_APPWINDOW) != 0;
                    if (!hasAppWindow)
                    {
                        if (GetWindow(hWnd, GW_OWNER) != IntPtr.Zero) return true;
                        if ((exStyle & WS_EX_TOOLWINDOW) != 0) return true;
                        if ((exStyle & WS_EX_NOACTIVATE) != 0) return true;
                    }

                    cls.Length = 0;
                    GetClassName(hWnd, cls, cls.Capacity);
                    string clsName = cls.ToString();
                    if (IsDesktopShellClass(clsName) || IsShellOverlayClass(clsName)) return true;

                    int cloaked = 0;
                    if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                        return true;

                    if (GetWindowTextLength(hWnd) <= 0) return true;
                    found = hWnd;
                    return false;
                }, IntPtr.Zero);

                return found;
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        public static bool ActivateProcessOnly(string processName)
        {
            IntPtr found = FindPrimaryProcessWindow(processName);
            return found != IntPtr.Zero && ActivateWindowOnly(found);
        }

        public static bool FocusOrRestoreProcess(string processName)
        {
            IntPtr found = FindPrimaryProcessWindow(processName);
            return found != IntPtr.Zero && FocusOrToggleWindow(found);
        }
    }
}
