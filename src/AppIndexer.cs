using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Media;
using Microsoft.Win32;

namespace Kora
{
    internal class AppEntry
    {
        internal readonly object IconSync = new object();
        private ImageSource _icon;
        internal int _iconAttempted;

        public string Name { get; set; }
        public string Subtitle { get; set; }
        public string Path { get; set; }
        public string ResolvedTarget { get; set; }
        public string Aumid { get; set; }
        public string ShellParsingName { get; set; }
        public string Keywords { get; set; }
        public string Arguments { get; set; }
        public string ProcessName { get; set; }
        public ImageSource Icon
        {
            get { return Volatile.Read(ref _icon); }
            set { Volatile.Write(ref _icon, value); }
        }
        public bool IconAttempted
        {
            get { return Volatile.Read(ref _iconAttempted) != 0; }
            set { Volatile.Write(ref _iconAttempted, value ? 1 : 0); }
        }
        public string Glyph { get; set; }
        public string AccentHex { get; set; }
        public bool IsSpecial { get; set; }
        public string ActionLabel { get; set; }
        public Action CustomAction { get; set; }

        /// <summary>
        /// Reads IconAttempted (acquire) before Icon (acquire) so a concurrent StaWorkQueue
        /// write (Icon then IconAttempted) can never be observed as null + attempted.
        /// </summary>
        internal bool GetIconState(out ImageSource icon)
        {
            bool attempted = Volatile.Read(ref _iconAttempted) != 0;
            icon = Volatile.Read(ref _icon);
            return attempted;
        }
    }

    internal static class AppIndexer
    {
        private const uint SHGFI_DISPLAYNAME = 0x000000200;
        private const uint STGM_READ = 0x00000000u;
        private const uint SLGP_RAWPATH = 0x00000004u;
        private const uint SIGDN_NORMALDISPLAY = 0x00000000u;
        private const uint SIGDN_PARENTRELATIVEPARSING = 0x80018001u;
        private const uint SIGDN_DESKTOPABSOLUTEPARSING = 0x80028000u;
        private const uint AO_NONE = 0x00000000u;
        private const string AppsFolderClsidPrefix = "::{4234d49b-0245-4df3-b780-3893943456e1}\\";

        private static readonly Guid FOLDERID_AppsFolder = new Guid("1e87508d-89c2-42f0-8a7e-645a0f50ca58");
        private static readonly Guid BHID_EnumItems = new Guid("94f60519-2850-4924-aa5a-d15e84868039");
        private static readonly PROPERTYKEY PKEY_AppUserModel_ID = new PROPERTYKEY
        {
            fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
            pid = 5u
        };

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        [ComImport]
        [Guid("0000010b-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPersistFile
        {
            [PreserveSig]
            int GetClassID(out Guid pClassID);
            [PreserveSig]
            int IsDirty();
            [PreserveSig]
            int Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
            [PreserveSig]
            int Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
            [PreserveSig]
            int SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
            [PreserveSig]
            int GetCurFile(out IntPtr ppszFileName);
        }

        [ComImport]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            [PreserveSig]
            int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
            [PreserveSig]
            int GetIDList(out IntPtr ppidl);
            [PreserveSig]
            int SetIDList(IntPtr pidl);
            [PreserveSig]
            int GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
            [PreserveSig]
            int SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            [PreserveSig]
            int GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
            [PreserveSig]
            int SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
            [PreserveSig]
            int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
            [PreserveSig]
            int SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
            [PreserveSig]
            int GetHotkey(out short pwHotkey);
            [PreserveSig]
            int SetHotkey(short wHotkey);
            [PreserveSig]
            int GetShowCmd(out int piShowCmd);
            [PreserveSig]
            int SetShowCmd(int iShowCmd);
            [PreserveSig]
            int GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
            [PreserveSig]
            int SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
            [PreserveSig]
            int SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
            [PreserveSig]
            int Resolve(IntPtr hwnd, uint fFlags);
            [PreserveSig]
            int SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
        }

        [ComImport]
        [Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            [PreserveSig]
            int BindToHandler(IntPtr pbc, [In] ref Guid bhid, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
            [PreserveSig]
            int GetParent([MarshalAs(UnmanagedType.Interface)] out IShellItem ppsi);
            [PreserveSig]
            int GetDisplayName(uint sigdnName, out IntPtr ppszName);
            [PreserveSig]
            int GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            [PreserveSig]
            int Compare([MarshalAs(UnmanagedType.Interface)] IShellItem psi, uint hint, out int piOrder);
        }

        [ComImport]
        [Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem2
        {
            // Inherited IShellItem vtable slots
            [PreserveSig]
            int BindToHandler(IntPtr pbc, [In] ref Guid bhid, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
            [PreserveSig]
            int GetParent([MarshalAs(UnmanagedType.Interface)] out IShellItem ppsi);
            [PreserveSig]
            int GetDisplayName(uint sigdnName, out IntPtr ppszName);
            [PreserveSig]
            int GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            [PreserveSig]
            int Compare([MarshalAs(UnmanagedType.Interface)] IShellItem psi, uint hint, out int piOrder);

            // IShellItem2 vtable slots
            [PreserveSig]
            int GetPropertyStore(int flags, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
            [PreserveSig]
            int GetPropertyStoreWithCreateObject(int flags, [MarshalAs(UnmanagedType.IUnknown)] object punkCreateObject, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
            [PreserveSig]
            int GetPropertyStoreForKeys(IntPtr rgKeys, uint cKeys, int flags, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
            [PreserveSig]
            int GetPropertyDescriptionList([In] ref PROPERTYKEY keyType, [In] ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
            [PreserveSig]
            int Update(IntPtr pbc);
            [PreserveSig]
            int GetProperty([In] ref PROPERTYKEY key, IntPtr ppropvar);
            [PreserveSig]
            int GetCLSID([In] ref PROPERTYKEY key, out Guid pclsid);
            [PreserveSig]
            int GetFileTime([In] ref PROPERTYKEY key, out long pft);
            [PreserveSig]
            int GetInt32([In] ref PROPERTYKEY key, out int pi);
            [PreserveSig]
            int GetString([In] ref PROPERTYKEY key, out IntPtr ppsz);
            [PreserveSig]
            int GetUInt32([In] ref PROPERTYKEY key, out uint pui);
            [PreserveSig]
            int GetUInt64([In] ref PROPERTYKEY key, out ulong pull);
            [PreserveSig]
            int GetBool([In] ref PROPERTYKEY key, [MarshalAs(UnmanagedType.Bool)] out bool pf);
        }

        [ComImport]
        [Guid("70629033-e363-4a28-a567-0db78006e6d7")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEnumShellItems
        {
            [PreserveSig]
            int Next(uint celt, [MarshalAs(UnmanagedType.Interface)] out IShellItem rgelt, out uint pceltFetched);
            [PreserveSig]
            int Skip(uint celt);
            [PreserveSig]
            int Reset();
            [PreserveSig]
            int Clone([MarshalAs(UnmanagedType.Interface)] out IEnumShellItems ppenum);
        }

        [ComImport]
        [Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
        private class ApplicationActivationManager { }

        [ComImport]
        [Guid("2e941141-7f97-4756-899f-9dd0c2865ecf")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IApplicationActivationManager
        {
            [PreserveSig]
            int ActivateApplication(
                [In, MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                [In, MarshalAs(UnmanagedType.LPWStr)] string arguments,
                uint options,
                out uint processId);
            [PreserveSig]
            int ActivateForFile(
                [In, MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                IntPtr itemArray,
                [In, MarshalAs(UnmanagedType.LPWStr)] string verb,
                out uint processId);
            [PreserveSig]
            int ActivateForProtocol(
                [In, MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
                IntPtr itemArray,
                out uint processId);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);

        [DllImport("shell32.dll", PreserveSig = true)]
        private static extern int SHGetKnownFolderItem(
            [In] ref Guid rfid,
            uint dwFlags,
            IntPtr hToken,
            [In] ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        internal static string NormalizePathKey(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                string trimmed = path.Trim().Trim('"').Trim();
                if (trimmed.IndexOf(":\\", StringComparison.Ordinal) == 1)
                {
                    return Path.GetFullPath(trimmed).TrimEnd('\\').ToLowerInvariant();
                }
                return trimmed.ToLowerInvariant();
            }
            catch
            {
                return path.Trim().Trim('"').Trim().ToLowerInvariant();
            }
        }

        internal static string GetEntryKey(AppEntry entry)
        {
            if (entry == null) return "";
            if (!string.IsNullOrWhiteSpace(entry.Aumid))
                return "aumid:" + entry.Aumid.Trim().ToLowerInvariant();
            string args = string.IsNullOrWhiteSpace(entry.Arguments) ? "" : entry.Arguments.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(entry.ResolvedTarget))
                return "target:" + NormalizePathKey(entry.ResolvedTarget) + "|" + args;
            if (!string.IsNullOrWhiteSpace(entry.Path))
                return "path:" + NormalizePathKey(entry.Path) + "|" + args;
            return "name:" + (entry.Name ?? "").Trim().ToLowerInvariant();
        }

        private static string BuildTargetSignature(string resolvedTarget, string args)
        {
            string normTarget = NormalizePathKey(resolvedTarget);
            if (string.IsNullOrEmpty(normTarget)) return "";
            string normArgs = string.IsNullOrWhiteSpace(args) ? "" : args.Trim().ToLowerInvariant();
            return normTarget + "|" + normArgs;
        }

        internal static string TryResolveKnownFolderPath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw) || raw[0] != '{') return null;
            int close = raw.IndexOf('}');
            if (close < 36) return null;
            Guid folderId;
            if (!Guid.TryParse(raw.Substring(0, close + 1), out folderId)) return null;

            IntPtr pPath = IntPtr.Zero;
            try
            {
                if (SHGetKnownFolderPath(ref folderId, 0, IntPtr.Zero, out pPath) != 0 || pPath == IntPtr.Zero)
                    return null;
                string baseDir = Marshal.PtrToStringUni(pPath);
                if (string.IsNullOrEmpty(baseDir)) return null;
                string rest = raw.Substring(close + 1).TrimStart('\\');
                return string.IsNullOrEmpty(rest) ? baseDir : Path.Combine(baseDir, rest);
            }
            catch
            {
                return null;
            }
            finally
            {
                if (pPath != IntPtr.Zero) Marshal.FreeCoTaskMem(pPath);
            }
        }

        private static string TryGetShellDisplayName(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return null;
            try
            {
                SHFILEINFO fi = new SHFILEINFO();
                IntPtr res = SHGetFileInfo(filePath, 0, ref fi, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), SHGFI_DISPLAYNAME);
                if (res == IntPtr.Zero || string.IsNullOrWhiteSpace(fi.szDisplayName)) return null;
                string display = fi.szDisplayName.Trim();
                if (display.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                    || display.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                {
                    display = display.Substring(0, display.Length - 4).Trim();
                }
                return string.IsNullOrWhiteSpace(display) ? null : display;
            }
            catch
            {
                return null;
            }
        }

        internal static string TryReadUrlShortcutTarget(string urlFilePath)
        {
            if (string.IsNullOrWhiteSpace(urlFilePath) || !File.Exists(urlFilePath)) return null;
            try
            {
                using (StreamReader sr = new StreamReader(urlFilePath))
                {
                    for (int i = 0; i < 32; i++)
                    {
                        string line = sr.ReadLine();
                        if (line == null) break;
                        string trimmed = line.Trim();
                        if (trimmed.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                        {
                            string target = trimmed.Substring(4).Trim();
                            return string.IsNullOrEmpty(target) ? null : target;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        internal static bool IsEligibleRegistryAppPath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return false;
            if (rawPath.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (rawPath.IndexOf(@"\Common Files\microsoft shared\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (rawPath.IndexOf(@"\Windows\System32\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (rawPath.IndexOf(@"\Windows\SysWOW64\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            try
            {
                string ext = Path.GetExtension(rawPath);
                return string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(ext, ".com", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(ext, ".bat", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(ext, ".cmd", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static List<AppEntry> BuildBuiltinApps()
        {
            List<AppEntry> list = new List<AppEntry>();
            Dictionary<string, AppEntry> byName = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, AppEntry> builtinAliases = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenBareTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenAnyTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            PopulateBuiltins(list, byName, builtinAliases, seenBareTargets, seenAnyTargets);
            return list;
        }

        private static void PopulateBuiltins(
            List<AppEntry> list,
            Dictionary<string, AppEntry> byName,
            Dictionary<string, AppEntry> builtinAliases,
            HashSet<string> seenBareTargets,
            HashSet<string> seenAnyTargets)
        {
            // Built-in quick apps with bilingual search keywords and localized Start Menu dedup aliases
            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "文件资源管理器 (Finder)", "系统工具", "explorer.exe", "explorer",
                "finder explorer file manager wenjian ziyuan 文件资源管理器 资源管理器", "\uE8B7", "#38BDF8",
                new string[] { "文件资源管理器", "File Explorer", "Windows Explorer" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "系统设置", "Windows 设置", "ms-settings:", "SystemSettings",
                "settings shezhi control system 设置 系统设置 偏好设置", "\uE713", "#94A3B8",
                new string[] { "设置", "Settings" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "任务管理器", "查看 CPU / 内存占用", "taskmgr.exe", "Taskmgr",
                "taskmgr task manager renwu guanliqi 任务管理器 进程", "\uE9D9", "#34D399",
                new string[] { "任务管理器", "Task Manager" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "终端 (Terminal)", "命令行工具", "wt.exe", "WindowsTerminal",
                "terminal wt cmd shell zhongduan windows terminal 终端 命令行", "\uE756", "#1E293B",
                new string[] { "终端", "Terminal", "Windows Terminal" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "控制面板", "Windows 控制面板", "control.exe", "control",
                "control panel kongzhi mianban 控制面板", "\uE713", "#64748B",
                new string[] { "控制面板", "Control Panel" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "命令提示符 (CMD)", "命令行", "cmd.exe", "cmd",
                "cmd command prompt mingling 命令提示符", "\uE756", "#334155",
                new string[] { "命令提示符", "Command Prompt" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "Windows PowerShell", "Windows 命令行", "powershell.exe", "powershell",
                "powershell ps pwsh shell 终端", "\uE756", "#2563EB",
                new string[] { "Windows PowerShell" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "计算器", "Windows 计算器", "calc.exe", "CalculatorApp",
                "calc calculator jisuanqi 计算器", "\uE8EF", "#F59E0B",
                new string[] { "计算器", "Calculator" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "记事本", "文本编辑器", "notepad.exe", "Notepad",
                "notepad jishiben text editor 记事本 文本", "\uE70B", "#60A5FA",
                new string[] { "记事本", "Notepad" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "截图工具", "屏幕截图", "ms-screenclip:", "SnippingTool",
                "snip snipping screenshot jietu 截图 截屏", "\uE7A8", "#0EA5E9",
                new string[] { "截图工具", "Snipping Tool" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "画图", "图像编辑", "mspaint.exe", "mspaint",
                "paint mspaint huatu draw 画图 绘图", "\uE790", "#EC4899",
                new string[] { "画图", "Paint" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "远程桌面连接", "远程桌面 (MSTSC)", "mstsc.exe", "mstsc",
                "mstsc rdp remote desktop yuancheng 远程桌面", "\uE7F4", "#0284C7",
                new string[] { "远程桌面连接", "Remote Desktop Connection" });

            AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "注册表编辑器", "系统工具", "regedit.exe", "regedit",
                "regedit registry zhucebiao 注册表", "\uE74C", "#64748B",
                new string[] { "注册表编辑器", "Registry Editor" });

            AppEntry trash = AddBuiltin(list, byName, builtinAliases, seenBareTargets, seenAnyTargets,
                "回收站", "查看已删除的文件", "shell:RecycleBinFolder", "explorer",
                "trash recycle bin huishouzhan feizhilou 废纸篓 回收站", "\uE74D", "#64748B",
                new string[] { "回收站", "废纸篓", "Recycle Bin" });
            if (trash != null)
            {
                trash.ShellParsingName = "shell:RecycleBinFolder";
            }
        }

        private static bool ContainsWholeWord(string text, string word)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(word)) return false;
            int pos = 0;
            while (pos < text.Length)
            {
                int idx = text.IndexOf(word, pos, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) return false;
                bool startOk = (idx == 0) || !char.IsLetterOrDigit(text[idx - 1]);
                int end = idx + word.Length;
                bool endOk = (end >= text.Length) || !char.IsLetterOrDigit(text[end]);
                if (startOk && endOk) return true;
                pos = idx + 1;
            }
            return false;
        }

        internal static bool IsNoiseEntry(string name, string target)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;
            string trimmedName = name.Trim();

            // Uninstallers, deactivators, redistributables, and driver/settings reset utilities
            if (trimmedName.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("卸载", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("反激活", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("redistributable", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("install drivers for", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("install additional tools", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.StartsWith("reset ", StringComparison.OrdinalIgnoreCase)
                && trimmedName.IndexOf("settings", StringComparison.OrdinalIgnoreCase) >= 0) return true;

            // Documentation, manuals, help files, FAQs, and website links
            if (trimmedName.IndexOf("readme", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("release notes", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("releasenotes", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("changelog", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("documentation", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("dokumentation", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("module docs", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("guidebook", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("user's guide", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("user\u2019s guide", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("users guide", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("migration guide", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("quick start guide", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (ContainsWholeWord(trimmedName, "manual") || ContainsWholeWord(trimmedName, "manuals")) return true;
            if (ContainsWholeWord(trimmedName, "faq") || ContainsWholeWord(trimmedName, "faqs")) return true;
            if (trimmedName.IndexOf("website", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("web site", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("homepage", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("home page", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("on the web", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("support center", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("帮助页面", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("帮助文档", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("使用说明", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("软件教程", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.IndexOf("用户手册", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (trimmedName.EndsWith("官网", StringComparison.OrdinalIgnoreCase)) return true;
            if (trimmedName.EndsWith("主页", StringComparison.OrdinalIgnoreCase)) return true;

            if (!string.Equals(trimmedName, "Get Help", StringComparison.OrdinalIgnoreCase)
                && (trimmedName.EndsWith(" help", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(trimmedName, "help", StringComparison.OrdinalIgnoreCase)
                    || (trimmedName.IndexOf("help", StringComparison.OrdinalIgnoreCase) >= 0 && trimmedName.Length > 18)))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(target))
            {
                string t = target.Trim();
                if (t.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    || t.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                    || t.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                if (t.IndexOf("uninst", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (t.IndexOf("dpinst-", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (t.IndexOf("deactivate_", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (t.IndexOf("shellext", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (t.IndexOf("nativemessagehost", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (t.IndexOf("skypeserver", StringComparison.OrdinalIgnoreCase) >= 0) return true;

                try
                {
                    string ext = Path.GetExtension(t);
                    if (string.Equals(ext, ".html", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".htm", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".chm", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".hlp", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".txt", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".md", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".rtf", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".doc", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".docx", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".msi", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".inf", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".reg", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ext, ".log", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private static bool ContainsAny(string haystack, string a, string b)
        {
            if (string.IsNullOrEmpty(haystack)) return false;
            if (!string.IsNullOrEmpty(a) && haystack.IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrEmpty(b) && haystack.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        internal static string InferExtraKeywords(string name, string procName)
        {
            string combined = (name ?? "") + " " + (procName ?? "");
            if (string.IsNullOrWhiteSpace(combined)) return "";

            // Order matters for overlapping substrings (e.g., Visual Studio Code before Visual Studio; 企业微信 before 微信)
            if (combined.IndexOf("Visual Studio Code", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(procName, "Code", StringComparison.OrdinalIgnoreCase))
                return "vscode vsc code editor 代码 编辑器";
            if (combined.IndexOf("Visual Studio", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(procName, "devenv", StringComparison.OrdinalIgnoreCase))
                return "vs visualstudio ide devenv 开发";

            if (ContainsAny(combined, "企业微信", "WXWork") || combined.IndexOf("WeCom", StringComparison.OrdinalIgnoreCase) >= 0)
                return "wecom wxwork qiye wechat 企业微信 微信";
            if (ContainsAny(combined, "微信", "Weixin") || combined.IndexOf("WeChat", StringComparison.OrdinalIgnoreCase) >= 0)
                return "wechat weixin wx 微信 聊天";
            if (ContainsAny(combined, "飞书", "Feishu") || ContainsWholeWord(combined, "Lark"))
                return "feishu lark bytedance 飞书 字节 办公";
            if (ContainsAny(combined, "钉钉", "DingTalk"))
                return "dingtalk dingding alibaba 钉钉 办公";
            if (ContainsAny(combined, "腾讯会议", "WeMeet") || combined.IndexOf("WeMeeting", StringComparison.OrdinalIgnoreCase) >= 0)
                return "wemeet wemeeting meeting tencent huiyi 腾讯会议 会议";
            if (ContainsAny(combined, "腾讯文档", "tdappdesktop"))
                return "tencent docs wendang 腾讯文档 文档";
            if (ContainsAny(combined, "腾讯元宝", "Yuanbao"))
                return "yuanbao tencent ai 元宝";
            if (string.Equals(name, "TIM", StringComparison.OrdinalIgnoreCase)
                || ((ContainsWholeWord(combined, "QQ")
                    || combined.IndexOf("QQScLauncher", StringComparison.OrdinalIgnoreCase) >= 0
                    || combined.IndexOf("腾讯QQ", StringComparison.OrdinalIgnoreCase) >= 0)
                    && combined.IndexOf("QQ音乐", StringComparison.OrdinalIgnoreCase) < 0
                    && combined.IndexOf("QQMusic", StringComparison.OrdinalIgnoreCase) < 0))
                return "qq tim tencent 腾讯 聊天";

            if (ContainsAny(combined, "ChatGPT", "OpenAI"))
                return "chatgpt openai gpt ai codex 聊天";
            if (combined.IndexOf("Claude", StringComparison.OrdinalIgnoreCase) >= 0)
                return "claude anthropic ai";
            if (combined.IndexOf("Gemini", StringComparison.OrdinalIgnoreCase) >= 0)
                return "gemini google ai";
            if (combined.IndexOf("DeepSeek", StringComparison.OrdinalIgnoreCase) >= 0)
                return "deepseek ai 深度求索";

            if (combined.IndexOf("Notion", StringComparison.OrdinalIgnoreCase) >= 0)
                return "notion notes biji 笔记 文档";
            if (combined.IndexOf("Obsidian", StringComparison.OrdinalIgnoreCase) >= 0)
                return "obsidian notes markdown md biji 笔记";
            if (combined.IndexOf("Typora", StringComparison.OrdinalIgnoreCase) >= 0)
                return "typora markdown md 笔记 编辑器";

            if (ContainsWholeWord(combined, "WPS") || combined.IndexOf("Kingsoft", StringComparison.OrdinalIgnoreCase) >= 0)
                return "wps office word excel ppt wendang 金山 文档 办公";
            if (string.Equals(name, "Word", StringComparison.OrdinalIgnoreCase)
                || combined.IndexOf("Microsoft Word", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(procName, "WINWORD", StringComparison.OrdinalIgnoreCase))
                return "word doc docx office wendang 文档";
            if (string.Equals(name, "Excel", StringComparison.OrdinalIgnoreCase)
                || combined.IndexOf("Microsoft Excel", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(procName, "EXCEL", StringComparison.OrdinalIgnoreCase))
                return "excel xls xlsx sheet office biaoge 表格";
            if (string.Equals(name, "PowerPoint", StringComparison.OrdinalIgnoreCase)
                || combined.IndexOf("Microsoft PowerPoint", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(procName, "POWERPNT", StringComparison.OrdinalIgnoreCase))
                return "ppt pptx powerpoint slides office yanshi 演示 幻灯片";
            if (ContainsAny(combined, "OneNote", "ONENOTE"))
                return "onenote notes office biji 笔记";
            if (combined.IndexOf("Outlook", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(procName, "olk", StringComparison.OrdinalIgnoreCase))
                return "outlook mail email office youjian 邮件";

            if (ContainsAny(combined, "Microsoft Edge", "msedge"))
                return "edge msedge browser liulanqi 浏览器";
            if (combined.IndexOf("Google Chrome", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(procName, "chrome", StringComparison.OrdinalIgnoreCase))
                return "chrome google browser liulanqi 浏览器";
            if (ContainsAny(combined, "Firefox", "火狐"))
                return "firefox mozilla huohu browser liulanqi 火狐 浏览器";
            if (ContainsWholeWord(combined, "Quark") || combined.IndexOf("夸克", StringComparison.OrdinalIgnoreCase) >= 0)
                return "quark kuake browser liulanqi pan 夸克 浏览器 网盘";
            if (ContainsWholeWord(combined, "Brave") || string.Equals(name, "Arc", StringComparison.OrdinalIgnoreCase)
                || ContainsWholeWord(combined, "Vivaldi") || ContainsWholeWord(combined, "Opera"))
                return "browser liulanqi 浏览器";

            if (ContainsAny(combined, "Microsoft Store", "应用商店"))
                return "store msstore shangdian appstore 应用商店 商店";
            if (ContainsAny(combined, "Windows Terminal", "终端"))
                return "terminal wt shell zhongduan 终端";
            if (ContainsAny(combined, "PowerShell", "pwsh"))
                return "powershell pwsh ps shell terminal 终端";

            if (ContainsAny(combined, "网易云音乐", "CloudMusic"))
                return "netease cloudmusic music wangyiyun yinyue 网易云 音乐";
            if (ContainsAny(combined, "QQ音乐", "QQMusic"))
                return "qqmusic music yinyue 音乐";
            if (combined.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0)
                return "spotify music yinyue 音乐";
            if (ContainsAny(combined, "网易有道", "YoudaoDict"))
                return "youdao dict translate fanyi 有道 翻译 词典";
            if (ContainsAny(combined, "百度网盘", "BaiduNetdisk"))
                return "baidu netdisk pan wangpan yunpan 百度网盘 网盘";
            if (ContainsAny(combined, "阿里云盘", "aDrive"))
                return "aliyun drive pan wangpan yunpan 阿里云盘 网盘";
            if (ContainsAny(combined, "天翼云盘", "eCloud"))
                return "ecloud tianyi pan wangpan yunpan 天翼云盘 网盘";
            if (combined.IndexOf("OneDrive", StringComparison.OrdinalIgnoreCase) >= 0)
                return "onedrive cloud drive pan 网盘 云盘";

            if (combined.IndexOf("Photoshop", StringComparison.OrdinalIgnoreCase) >= 0)
                return "ps adobe photo image tupian 修图 图片";
            if (combined.IndexOf("Premiere Pro", StringComparison.OrdinalIgnoreCase) >= 0)
                return "pr adobe premiere video shipin 视频 剪辑";
            if (ContainsAny(combined, "After Effects", "AfterFX"))
                return "ae adobe aftereffects texiao 特效";
            if (combined.IndexOf("Illustrator", StringComparison.OrdinalIgnoreCase) >= 0)
                return "ai adobe illustrator vector 矢量";
            if (ContainsAny(combined, "必剪", "BCUT"))
                return "bcut bijian bilibili video edit 必剪 视频 剪辑";
            if (ContainsAny(combined, "哔哩哔哩", "livehime"))
                return "bilibili b站 live zhibo 直播 视频";
            if (ContainsAny(combined, "剪映", "JianyingPro") || combined.IndexOf("CapCut", StringComparison.OrdinalIgnoreCase) >= 0)
                return "jianying capcut video edit 剪映 视频 剪辑";

            if (ContainsAny(combined, "Watt Toolkit", "Steam++"))
                return "watt steam++ accelerator jiasu 加速";
            if (ContainsWholeWord(combined, "Steam"))
                return "steam game youxi 游戏";
            if (combined.IndexOf("Discord", StringComparison.OrdinalIgnoreCase) >= 0)
                return "discord chat voice 聊天 语音";
            if (combined.IndexOf("Telegram", StringComparison.OrdinalIgnoreCase) >= 0)
                return "telegram tg chat 聊天";
            if (ContainsWholeWord(combined, "Slack"))
                return "slack chat work 聊天 办公";
            if (ContainsWholeWord(combined, "Zoom"))
                return "zoom meeting huiyi 会议";
            if (ContainsAny(combined, "OBS Studio", "obs64"))
                return "obs record stream luping zhibo 录屏 直播";
            if (combined.IndexOf("PotPlayer", StringComparison.OrdinalIgnoreCase) >= 0 || ContainsWholeWord(combined, "VLC"))
                return "player video media bofangqi 播放器 视频";
            if (ContainsAny(combined, "Clash", "v2ray") || combined.IndexOf("Mihomo", StringComparison.OrdinalIgnoreCase) >= 0)
                return "clash proxy vpn daili 代理";
            if (combined.IndexOf("Docker", StringComparison.OrdinalIgnoreCase) >= 0)
                return "docker container rongqi 容器";
            if (ContainsAny(combined, "Sublime Text", "sublime_text"))
                return "sublime subl editor 编辑器";
            if (ContainsAny(combined, "Antigravity", "Cursor") || combined.IndexOf("Windsurf", StringComparison.OrdinalIgnoreCase) >= 0)
                return "ide editor code ai 编辑器";

            if (ContainsAny(combined, "360压缩", "7-Zip") || ContainsAny(combined, "WinRAR", "Bandizip"))
                return "zip rar 7z archive yasuo 压缩 解压";
            if (ContainsAny(combined, "福昕", "Foxit") || ContainsAny(combined, "Acrobat", "CAJViewer"))
                return "pdf caj reader editor yuedu 阅读 文档";
            if (ContainsAny(combined, "火绒", "Huorong"))
                return "huorong security antivirus anquan 火绒 安全 杀毒";
            if (ContainsAny(combined, "电脑管家", "MicrosoftPCManager"))
                return "pcmanager guanjia cleanup 电脑管家 清理";
            if (ContainsAny(combined, "手机连接", "YourPhone"))
                return "phone link shouji 手机连接";
            if (ContainsAny(combined, "Windows 安全中心", "SecHealthUI"))
                return "security defender antivirus anquan 安全 杀毒";
            if (string.Equals(name, "照片", StringComparison.OrdinalIgnoreCase))
                return "photos photo image zhaopian tupian 相册 图片";
            if (string.Equals(name, "相机", StringComparison.OrdinalIgnoreCase))
                return "camera xiangji 相机 拍照";
            if (string.Equals(name, "时钟", StringComparison.OrdinalIgnoreCase))
                return "clock alarm timer shizhong naozhong 时钟 闹钟 计时器";
            if (string.Equals(name, "天气", StringComparison.OrdinalIgnoreCase))
                return "weather tianqi 天气";
            if (string.Equals(name, "日历", StringComparison.OrdinalIgnoreCase))
                return "calendar rili 日历";
            if (string.Equals(name, "邮件", StringComparison.OrdinalIgnoreCase))
                return "mail email youjian 邮件";
            if (ContainsAny(combined, "便笺", "Sticky Notes"))
                return "sticky notes bianqian 便签 便笺";
            if (ContainsAny(combined, "录音机", "SoundRecorder"))
                return "recorder audio luyin 录音";
            if (ContainsAny(combined, "媒体播放器", "ZuneMusic"))
                return "media player music video meiti bofangqi 媒体 播放器";
            if (ContainsAny(combined, "事件查看器", "Event Viewer"))
                return "event viewer eventvwr shijian 日志";
            if (ContainsAny(combined, "任务计划程序", "Task Scheduler"))
                return "task scheduler taskschd renwu jihua";
            if (ContainsAny(combined, "资源监视器", "Resource Monitor"))
                return "resource monitor resmon ziyuan";
            if (ContainsAny(combined, "性能监视器", "Performance Monitor"))
                return "performance monitor perfmon xingneng";
            if (string.Equals(name, "服务", StringComparison.OrdinalIgnoreCase) || string.Equals(procName, "services", StringComparison.OrdinalIgnoreCase))
                return "services msc fuwu 服务";
            if (ContainsAny(combined, "磁盘清理", "cleanmgr"))
                return "disk cleanup cleanmgr cipan qingli";
            if (ContainsAny(combined, "系统信息", "msinfo32"))
                return "system info msinfo32 xitong xinxi";
            if (ContainsAny(combined, "系统配置", "msconfig"))
                return "system configuration msconfig startup xitong peizhi";
            if (ContainsAny(combined, "计算机管理", "Computer Management"))
                return "computer management compmgmt jisuanji guanli";
            if (ContainsAny(combined, "放大镜", "Magnify"))
                return "magnifier magnify fangdajing 放大镜";
            if (ContainsAny(combined, "屏幕键盘", "On-Screen Keyboard"))
                return "osk keyboard pingmu jianpan 键盘";

            return "";
        }

        private static string CombineKeywords(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a)) return b ?? "";
            if (string.IsNullOrWhiteSpace(b)) return a;
            if (a.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0) return a;
            return a + " " + b;
        }

        internal static string FormatAppSubtitle(string targetPath, bool isUrl, string urlTarget)
        {
            if (isUrl)
            {
                if (!string.IsNullOrEmpty(urlTarget) && urlTarget.StartsWith("steam://", StringComparison.OrdinalIgnoreCase))
                    return "Steam 游戏";
                return "快捷方式";
            }
            if (string.IsNullOrWhiteSpace(targetPath)) return "应用程序";

            try
            {
                string dir = Path.GetDirectoryName(targetPath);
                if (string.IsNullOrWhiteSpace(dir)) return "应用程序";

                string sysDir = Environment.SystemDirectory ?? "";
                string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows) ?? "";
                if ((!string.IsNullOrEmpty(sysDir) && dir.StartsWith(sysDir, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(winDir) && dir.StartsWith(Path.Combine(winDir, "SysWOW64"), StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(winDir) && string.Equals(dir.TrimEnd('\\'), winDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
                {
                    return "Windows 系统工具";
                }

                string localPrograms = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string roamingApp = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string pfx86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

                string rel = StripPrefix(dir, localPrograms);
                if (rel == null) rel = StripPrefix(dir, pf);
                if (rel == null) rel = StripPrefix(dir, pfx86);
                if (rel == null) rel = StripPrefix(dir, localApp);
                if (rel == null) rel = StripPrefix(dir, roamingApp);
                if (rel == null) rel = dir;

                string[] segs = rel.Split(new char[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
                if (segs.Length == 0) return "应用程序";
                if (segs.Length == 1) return segs[0];
                if (segs.Length == 2) return segs[0] + " \u203A " + segs[1];
                return segs[0] + " \u203A " + segs[segs.Length - 1];
            }
            catch
            {
                return "应用程序";
            }
        }

        private static string StripPrefix(string path, string prefix)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(prefix)) return null;
            string cleanPrefix = prefix.TrimEnd('\\') + "\\";
            if (path.StartsWith(cleanPrefix, StringComparison.OrdinalIgnoreCase) && path.Length > cleanPrefix.Length)
            {
                return path.Substring(cleanPrefix.Length);
            }
            return null;
        }

        private static AppEntry FindMatchingBuiltinForAumid(
            Dictionary<string, AppEntry> byName,
            Dictionary<string, AppEntry> builtinAliases,
            string name,
            string aumid)
        {
            AppEntry direct;
            if (!string.IsNullOrEmpty(name))
            {
                if (byName.TryGetValue(name, out direct))
                {
                    // Keep PowerShell 7 MSIX distinct from Windows PowerShell 5.1 builtin
                    if (string.Equals(direct.Name, "Windows PowerShell", StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrEmpty(aumid)
                        && aumid.IndexOf("PowerShell", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return null;
                    }
                    return direct;
                }
                if (builtinAliases.TryGetValue(name, out direct))
                {
                    return direct;
                }
            }
            if (string.IsNullOrEmpty(aumid)) return null;
            if (aumid.IndexOf("immersivecontrolpanel", StringComparison.OrdinalIgnoreCase) >= 0)
                return byName.TryGetValue("系统设置", out direct) ? direct : null;
            if (aumid.IndexOf("Microsoft.WindowsTerminal", StringComparison.OrdinalIgnoreCase) >= 0)
                return byName.TryGetValue("终端 (Terminal)", out direct) ? direct : null;
            if (aumid.IndexOf("Microsoft.WindowsCalculator", StringComparison.OrdinalIgnoreCase) >= 0)
                return byName.TryGetValue("计算器", out direct) ? direct : null;
            if (aumid.IndexOf("Microsoft.WindowsNotepad", StringComparison.OrdinalIgnoreCase) >= 0)
                return byName.TryGetValue("记事本", out direct) ? direct : null;
            if (aumid.IndexOf("Microsoft.Paint", StringComparison.OrdinalIgnoreCase) >= 0)
                return byName.TryGetValue("画图", out direct) ? direct : null;
            if (aumid.IndexOf("Microsoft.ScreenSketch", StringComparison.OrdinalIgnoreCase) >= 0)
                return byName.TryGetValue("截图工具", out direct) ? direct : null;
            if (string.Equals(aumid, "Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase))
                return byName.TryGetValue("文件资源管理器 (Finder)", out direct) ? direct : null;
            if (string.Equals(aumid, "Microsoft.Windows.ControlPanel", StringComparison.OrdinalIgnoreCase))
                return byName.TryGetValue("控制面板", out direct) ? direct : null;
            if (string.Equals(aumid, "Microsoft.Windows.RemoteDesktop", StringComparison.OrdinalIgnoreCase))
                return byName.TryGetValue("远程桌面连接", out direct) ? direct : null;
            if (aumid.IndexOf("Microsoft.Windows.Shell.RunDialog", StringComparison.OrdinalIgnoreCase) >= 0)
                return null;
            return null;
        }

        public static List<AppEntry> BuildAppIndex()
        {
            List<AppEntry> list = new List<AppEntry>();
            Dictionary<string, AppEntry> byName = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, AppEntry> builtinAliases = new Dictionary<string, AppEntry>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenShortcutSigs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenBareTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenAnyTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenAumids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 0. Curated built-ins with bilingual aliases
            PopulateBuiltins(list, byName, builtinAliases, seenBareTargets, seenAnyTargets);

            // 1. Start Menu & Desktop shortcuts (.lnk / .url) first so custom shortcut arguments are preserved
            string[] scanRoots = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };

            HashSet<string> excludedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string userStartup = NormalizePathKey(Environment.GetFolderPath(Environment.SpecialFolder.Startup));
            string commonStartup = NormalizePathKey(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
            if (!string.IsNullOrEmpty(userStartup)) excludedDirs.Add(userStartup);
            if (!string.IsNullOrEmpty(commonStartup)) excludedDirs.Add(commonStartup);

            try
            {
                for (int r = 0; r < scanRoots.Length; r++)
                {
                    string root = scanRoots[r];
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    List<string> files = new List<string>();
                    CollectShortcutFilesSafe(root, excludedDirs, files);
                    for (int i = 0; i < files.Count; i++)
                    {
                        try
                        {
                            string file = files[i];
                            string fileBaseName = Path.GetFileNameWithoutExtension(file);
                            if (string.IsNullOrWhiteSpace(fileBaseName)) continue;

                            bool isUrl = file.EndsWith(".url", StringComparison.OrdinalIgnoreCase);
                            string displayName = TryGetShellDisplayName(file);
                            if (string.IsNullOrWhiteSpace(displayName)) displayName = fileBaseName;

                            string target = file;
                            string shortcutArgs = "";
                            string urlTarget = null;
                            if (isUrl)
                            {
                                urlTarget = TryReadUrlShortcutTarget(file);
                            }
                            else
                            {
                                ResolveShortcutInfoWithShellLink(file, out target, out shortcutArgs);
                            }

                            bool targetIsExplicitDiskPath = !isUrl
                                && !string.Equals(target, file, StringComparison.OrdinalIgnoreCase)
                                && target.IndexOf(":\\", StringComparison.Ordinal) == 1;
                            bool targetExists = !isUrl && File.Exists(target);
                            string normTarget = targetExists ? NormalizePathKey(target) : "";

                            string noiseTarget = isUrl ? urlTarget : (targetIsExplicitDiskPath ? target : null);
                            if (IsNoiseEntry(displayName, noiseTarget) || IsNoiseEntry(fileBaseName, noiseTarget))
                                continue;

                            // Skip broken/dead shortcuts, directory shortcuts, and raw WindowsApps exe links
                            if (targetIsExplicitDiskPath)
                            {
                                if (Directory.Exists(target)) continue;
                                if (!targetExists) continue;
                                if (target.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            }

                            // Deduplicate localized Start Menu system shortcuts against curated builtins and prior shortcuts.
                            // Record normTarget only after filtering out noise/dead shortcuts so they never block Registry App Paths.
                            if (builtinAliases.ContainsKey(displayName)
                                || builtinAliases.ContainsKey(fileBaseName)
                                || byName.ContainsKey(displayName))
                            {
                                if (!string.IsNullOrEmpty(normTarget)) seenAnyTargets.Add(normTarget);
                                continue;
                            }

                            bool hasCustomArgs = !string.IsNullOrWhiteSpace(shortcutArgs);
                            if (!string.IsNullOrEmpty(normTarget))
                            {
                                string sig = BuildTargetSignature(target, shortcutArgs);
                                if (seenShortcutSigs.Contains(sig)) continue;
                                if (!hasCustomArgs && seenBareTargets.Contains(normTarget)) continue;
                                seenShortcutSigs.Add(sig);
                                seenAnyTargets.Add(normTarget);
                                if (!hasCustomArgs) seenBareTargets.Add(normTarget);
                            }

                            string proc = targetExists ? Path.GetFileNameWithoutExtension(target) : displayName;
                            string keywords = InferExtraKeywords(displayName, proc);
                            if (!string.Equals(fileBaseName, displayName, StringComparison.OrdinalIgnoreCase))
                            {
                                keywords = CombineKeywords(keywords, fileBaseName);
                            }

                            AppEntry entry = new AppEntry();
                            entry.Name = displayName;
                            entry.Subtitle = FormatAppSubtitle(targetExists ? target : null, isUrl, urlTarget);
                            entry.Path = file;
                            entry.ResolvedTarget = targetExists ? target : file;
                            entry.ProcessName = proc;
                            entry.Keywords = keywords;
                            entry.AccentHex = "#3B82F6";
                            entry.Glyph = "\uE737";
                            byName[displayName] = entry;
                            list.Add(entry);
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("AppIndexer", "Shortcut scan error: " + ex.Message);
            }

            // 2. Windows Start Menu / UWP / MSIX / Win32 catalog (direct SHGetKnownFolderItem + IEnumShellItems)
            IndexShellAppsFolder(list, byName, builtinAliases, seenBareTargets, seenAnyTargets, seenAumids);

            // 3. Registry App Paths (HKLM + HKCU) for registered Win32 apps not covered above
            IndexRegistryAppPaths(list, byName, builtinAliases, seenAnyTargets, Registry.LocalMachine);
            IndexRegistryAppPaths(list, byName, builtinAliases, seenAnyTargets, Registry.CurrentUser);

            return list;
        }

        private static string TryGetShellItemDisplayName(IShellItem item, uint sigdn)
        {
            if (item == null) return null;
            IntPtr ppsz = IntPtr.Zero;
            try
            {
                if (item.GetDisplayName(sigdn, out ppsz) == 0 && ppsz != IntPtr.Zero)
                {
                    return Marshal.PtrToStringUni(ppsz);
                }
            }
            catch { }
            finally
            {
                if (ppsz != IntPtr.Zero) Marshal.FreeCoTaskMem(ppsz);
            }
            return null;
        }

        private static string TryGetShellItem2String(IShellItem2 item2, PROPERTYKEY key)
        {
            if (item2 == null) return null;
            IntPtr ppsz = IntPtr.Zero;
            try
            {
                if (item2.GetString(ref key, out ppsz) == 0 && ppsz != IntPtr.Zero)
                {
                    return Marshal.PtrToStringUni(ppsz);
                }
            }
            catch { }
            finally
            {
                if (ppsz != IntPtr.Zero) Marshal.FreeCoTaskMem(ppsz);
            }
            return null;
        }

        private static void IndexShellAppsFolder(
            List<AppEntry> list,
            Dictionary<string, AppEntry> byName,
            Dictionary<string, AppEntry> builtinAliases,
            HashSet<string> seenBareTargets,
            HashSet<string> seenAnyTargets,
            HashSet<string> seenAumids)
        {
            IShellItem appsFolder = null;
            object enumObj = null;
            try
            {
                Guid folderId = FOLDERID_AppsFolder;
                Guid iidShellItem = typeof(IShellItem).GUID;
                if (SHGetKnownFolderItem(ref folderId, 0u, IntPtr.Zero, ref iidShellItem, out appsFolder) != 0 || appsFolder == null)
                {
                    return;
                }

                Guid bhidEnum = BHID_EnumItems;
                Guid iidEnum = typeof(IEnumShellItems).GUID;
                if (appsFolder.BindToHandler(IntPtr.Zero, ref bhidEnum, ref iidEnum, out enumObj) != 0 || enumObj == null)
                {
                    return;
                }

                IEnumShellItems enumItems = enumObj as IEnumShellItems;
                if (enumItems == null) return;

                while (true)
                {
                    IShellItem item = null;
                    uint fetched = 0;
                    int hr = enumItems.Next(1u, out item, out fetched);
                    if (hr != 0 || fetched == 0 || item == null)
                    {
                        if (item != null && Marshal.IsComObject(item))
                        {
                            try { Marshal.ReleaseComObject(item); } catch { }
                        }
                        break;
                    }

                    try
                    {
                        string name = TryGetShellItemDisplayName(item, SIGDN_NORMALDISPLAY);
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        IShellItem2 item2 = item as IShellItem2;
                        string rawPath = TryGetShellItem2String(item2, PKEY_AppUserModel_ID);
                        if (string.IsNullOrWhiteSpace(rawPath))
                        {
                            rawPath = TryGetShellItemDisplayName(item, SIGDN_PARENTRELATIVEPARSING);
                        }
                        if (string.IsNullOrWhiteSpace(rawPath))
                        {
                            string absParsing = TryGetShellItemDisplayName(item, SIGDN_DESKTOPABSOLUTEPARSING);
                            if (!string.IsNullOrWhiteSpace(absParsing))
                            {
                                if (absParsing.StartsWith(AppsFolderClsidPrefix, StringComparison.OrdinalIgnoreCase))
                                {
                                    rawPath = absParsing.Substring(AppsFolderClsidPrefix.Length);
                                }
                                else
                                {
                                    rawPath = absParsing;
                                }
                            }
                        }
                        if (string.IsNullOrWhiteSpace(rawPath)) continue;

                        string safeAumidOrPath = rawPath.Replace("\"", "").Trim();
                        string resolvedKnown = TryResolveKnownFolderPath(safeAumidOrPath);
                        string candidateDisk = !string.IsNullOrEmpty(resolvedKnown) ? resolvedKnown : safeAumidOrPath;

                        bool looksLikeDiskPath = candidateDisk.IndexOf(":\\", StringComparison.Ordinal) == 1;
                        if (looksLikeDiskPath && Directory.Exists(candidateDisk)) continue;

                        bool isWindowsApps = looksLikeDiskPath
                            && candidateDisk.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isDiskFile = looksLikeDiskPath && !isWindowsApps && File.Exists(candidateDisk);

                        bool isDiskUrl = isDiskFile && candidateDisk.EndsWith(".url", StringComparison.OrdinalIgnoreCase);
                        string urlTarget = isDiskUrl ? TryReadUrlShortcutTarget(candidateDisk) : null;
                        string noiseTarget = isDiskUrl ? urlTarget : (isDiskFile ? candidateDisk : safeAumidOrPath);
                        if (IsNoiseEntry(name, noiseTarget)) continue;

                        AppEntry existingMatch = FindMatchingBuiltinForAumid(byName, builtinAliases, name, isDiskFile ? null : safeAumidOrPath);
                        if (existingMatch != null)
                        {
                            // Upgrade matching builtin / shortcut with official ShellParsingName so crisp 64px icons load
                            if (!isDiskFile && string.IsNullOrEmpty(existingMatch.ShellParsingName))
                            {
                                existingMatch.ShellParsingName = "shell:AppsFolder\\" + safeAumidOrPath;
                                existingMatch.Aumid = safeAumidOrPath;
                                existingMatch.Icon = null;
                                existingMatch.IconAttempted = false;
                            }
                            if (isDiskFile)
                            {
                                string existingNorm = NormalizePathKey(candidateDisk);
                                if (!string.IsNullOrEmpty(existingNorm))
                                {
                                    seenBareTargets.Add(existingNorm);
                                    seenAnyTargets.Add(existingNorm);
                                }
                            }
                            continue;
                        }

                        if (isDiskFile)
                        {
                            string norm = NormalizePathKey(candidateDisk);
                            if (!string.IsNullOrEmpty(norm) && seenBareTargets.Contains(norm)) continue;
                            if (!string.IsNullOrEmpty(norm))
                            {
                                seenBareTargets.Add(norm);
                                seenAnyTargets.Add(norm);
                            }
                        }
                        else
                        {
                            // Skip dead disk paths that were not real AUMIDs
                            if (looksLikeDiskPath && !isWindowsApps) continue;
                            if (seenAumids.Contains(safeAumidOrPath)) continue;
                            seenAumids.Add(safeAumidOrPath);
                        }

                        string proc = isDiskFile ? Path.GetFileNameWithoutExtension(candidateDisk) : name;
                        AppEntry entry = new AppEntry();
                        entry.Name = name;
                        entry.Subtitle = isDiskFile
                            ? FormatAppSubtitle(candidateDisk, isDiskUrl, urlTarget)
                            : Strings.T("Windows 应用", "Windows App");
                        if (isDiskFile)
                        {
                            entry.Path = candidateDisk;
                            entry.ResolvedTarget = candidateDisk;
                        }
                        else
                        {
                            entry.Aumid = safeAumidOrPath;
                            entry.ShellParsingName = "shell:AppsFolder\\" + safeAumidOrPath;
                        }
                        entry.ProcessName = proc;
                        entry.Keywords = InferExtraKeywords(name, proc);
                        entry.AccentHex = "#3B82F6";
                        entry.Glyph = "\uE737";
                        byName[name] = entry;
                        list.Add(entry);
                    }
                    catch { }
                    finally
                    {
                        if (item != null && Marshal.IsComObject(item))
                        {
                            try { Marshal.ReleaseComObject(item); } catch { }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("AppIndexer", "AppsFolder enum error: " + ex.Message);
            }
            finally
            {
                if (enumObj != null && Marshal.IsComObject(enumObj)) { try { Marshal.ReleaseComObject(enumObj); } catch { } }
                if (appsFolder != null && Marshal.IsComObject(appsFolder)) { try { Marshal.ReleaseComObject(appsFolder); } catch { } }
            }
        }

        private static void CollectShortcutFilesSafe(string dir, HashSet<string> excludedDirs, List<string> results)
        {
            string normDir = NormalizePathKey(dir);
            if (!string.IsNullOrEmpty(normDir) && excludedDirs.Contains(normDir)) return;

            try
            {
                string[] lnks = Directory.GetFiles(dir, "*.lnk");
                for (int i = 0; i < lnks.Length; i++) results.Add(lnks[i]);
                string[] urls = Directory.GetFiles(dir, "*.url");
                for (int i = 0; i < urls.Length; i++) results.Add(urls[i]);
            }
            catch { }

            try
            {
                string[] subdirs = Directory.GetDirectories(dir);
                for (int i = 0; i < subdirs.Length; i++)
                {
                    string leaf = Path.GetFileName(subdirs[i]);
                    if (string.Equals(leaf, "Startup", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(leaf, "启动", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    CollectShortcutFilesSafe(subdirs[i], excludedDirs, results);
                }
            }
            catch { }
        }

        private static void IndexRegistryAppPaths(
            List<AppEntry> list,
            Dictionary<string, AppEntry> byName,
            Dictionary<string, AppEntry> builtinAliases,
            HashSet<string> seenAnyTargets,
            RegistryKey hive)
        {
            try
            {
                using (RegistryKey key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths"))
                {
                    if (key == null) return;
                    string[] subNames = key.GetSubKeyNames();
                    for (int i = 0; i < subNames.Length; i++)
                    {
                        try
                        {
                            using (RegistryKey sub = key.OpenSubKey(subNames[i]))
                            {
                                if (sub == null) continue;
                                string rawPath = sub.GetValue(null) as string;
                                if (string.IsNullOrWhiteSpace(rawPath)) continue;
                                rawPath = Environment.ExpandEnvironmentVariables(rawPath.Trim().Trim('"').Trim());
                                if (!IsEligibleRegistryAppPath(rawPath) || !File.Exists(rawPath)) continue;

                                string normTarget = NormalizePathKey(rawPath);
                                if (!string.IsNullOrEmpty(normTarget) && seenAnyTargets.Contains(normTarget)) continue;

                                string baseName = Path.GetFileNameWithoutExtension(subNames[i]);
                                if (string.IsNullOrWhiteSpace(baseName)) continue;
                                if (byName.ContainsKey(baseName) || builtinAliases.ContainsKey(baseName)) continue;
                                if (IsNoiseEntry(baseName, rawPath)) continue;

                                if (!string.IsNullOrEmpty(normTarget)) seenAnyTargets.Add(normTarget);
                                AppEntry entry = new AppEntry();
                                entry.Name = baseName;
                                entry.Subtitle = FormatAppSubtitle(rawPath, false, null);
                                entry.Path = rawPath;
                                entry.ResolvedTarget = rawPath;
                                entry.ProcessName = Path.GetFileNameWithoutExtension(rawPath);
                                entry.Keywords = InferExtraKeywords(baseName, entry.ProcessName);
                                entry.AccentHex = "#3B82F6";
                                entry.Glyph = "\uE737";
                                byName[baseName] = entry;
                                list.Add(entry);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private static AppEntry AddBuiltin(
            List<AppEntry> list,
            Dictionary<string, AppEntry> byName,
            Dictionary<string, AppEntry> builtinAliases,
            HashSet<string> seenBareTargets,
            HashSet<string> seenAnyTargets,
            string name,
            string sub,
            string path,
            string proc,
            string keywords,
            string glyph,
            string hex,
            string[] aliases)
        {
            AppEntry e = new AppEntry();
            e.Name = name;
            e.Subtitle = sub;
            e.Path = path;
            e.ProcessName = proc;
            e.Keywords = keywords;
            e.Glyph = glyph;
            e.AccentHex = hex;

            string resolved = ResolveSystemBinaryPath(path);
            if (!string.IsNullOrEmpty(resolved))
            {
                e.ResolvedTarget = resolved;
                e.Icon = ExtractHighResIcon(resolved);
                string norm = NormalizePathKey(resolved);
                if (!string.IsNullOrEmpty(norm))
                {
                    seenBareTargets.Add(norm);
                    seenAnyTargets.Add(norm);
                }
            }
            byName[name] = e;
            builtinAliases[name] = e;
            if (aliases != null)
            {
                for (int i = 0; i < aliases.Length; i++)
                {
                    if (!string.IsNullOrWhiteSpace(aliases[i]))
                    {
                        builtinAliases[aliases[i]] = e;
                    }
                }
            }
            list.Add(e);
            return e;
        }

        private static string ResolveSystemBinaryPath(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || fileName.IndexOf(':') >= 0) return null;
            string sysCandidate = Path.Combine(Environment.SystemDirectory, fileName);
            if (File.Exists(sysCandidate)) return sysCandidate;
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string winCandidate = Path.Combine(winDir, fileName);
            if (File.Exists(winCandidate)) return winCandidate;
            string psCandidate = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0", fileName);
            if (File.Exists(psCandidate)) return psCandidate;
            return null;
        }

        internal static void ResolveShortcutInfoWithShellLink(string lnkPath, out string targetPath, out string arguments)
        {
            targetPath = lnkPath;
            arguments = "";
            if (string.IsNullOrWhiteSpace(lnkPath) || !File.Exists(lnkPath)) return;

            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLink();
                IPersistFile persist = link as IPersistFile;
                if (persist == null || persist.Load(lnkPath, STGM_READ) != 0)
                {
                    return;
                }

                StringBuilder pathBuf = new StringBuilder(1024);
                int hrPath = link.GetPath(pathBuf, pathBuf.Capacity, IntPtr.Zero, 0u);
                if ((hrPath != 0 || pathBuf.Length == 0))
                {
                    pathBuf.Length = 0;
                    hrPath = link.GetPath(pathBuf, pathBuf.Capacity, IntPtr.Zero, SLGP_RAWPATH);
                }
                if (hrPath == 0 && pathBuf.Length > 0)
                {
                    string rawTarget = pathBuf.ToString().Trim();
                    if (!string.IsNullOrEmpty(rawTarget))
                    {
                        targetPath = Environment.ExpandEnvironmentVariables(rawTarget);
                    }
                }

                StringBuilder argBuf = new StringBuilder(2048);
                if (link.GetArguments(argBuf, argBuf.Capacity) == 0 && argBuf.Length > 0)
                {
                    string rawArgs = argBuf.ToString().Trim();
                    if (!string.IsNullOrEmpty(rawArgs))
                    {
                        arguments = rawArgs;
                    }
                }
            }
            catch { }
            finally
            {
                if (link != null && Marshal.IsComObject(link))
                {
                    try { Marshal.ReleaseComObject(link); } catch { }
                }
            }
        }

        public static string ResolveShortcutTarget(string lnkPath)
        {
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            {
                return StaWorkQueue.RunSync(delegate { return ResolveShortcutTargetOnSta(lnkPath); }, 1500) ?? lnkPath;
            }
            return ResolveShortcutTargetOnSta(lnkPath);
        }

        private static string ResolveShortcutTargetOnSta(string lnkPath)
        {
            string target, args;
            ResolveShortcutInfoWithShellLink(lnkPath, out target, out args);
            return target;
        }

        internal static ImageSource ExtractHighResIcon(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            ImageSource hiRes = NativeMethods.ExtractShellItemIcon(path, 64);
            if (hiRes != null) return hiRes;
            return NativeMethods.ExtractIconSource(path);
        }

        public static ImageSource GetIconLazy(AppEntry entry)
        {
            if (entry == null) return null;
            lock (entry.IconSync)
            {
                ImageSource existing = entry.Icon;
                if (existing != null || entry.IconAttempted) return existing;
                ImageSource loaded = null;
                try
                {
                    if (!string.IsNullOrEmpty(entry.ShellParsingName))
                    {
                        loaded = NativeMethods.ExtractShellItemIcon(entry.ShellParsingName, 64);
                    }
                    // Preserve custom .lnk / .url icons (PWAs, Steam games, developer prompts)
                    if (loaded == null && !string.IsNullOrEmpty(entry.Path)
                        && (entry.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                            || entry.Path.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                        && File.Exists(entry.Path))
                    {
                        loaded = NativeMethods.ExtractShellItemIcon(entry.Path, 64);
                    }
                    if (loaded == null)
                    {
                        string target = !string.IsNullOrEmpty(entry.ResolvedTarget)
                            ? entry.ResolvedTarget
                            : (!string.IsNullOrEmpty(entry.Path) && entry.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                                ? ResolveShortcutTarget(entry.Path)
                                : entry.Path);
                        if (!string.IsNullOrEmpty(target) && File.Exists(target))
                        {
                            loaded = ExtractHighResIcon(target);
                        }
                    }
                    entry.Icon = loaded;
                }
                finally
                {
                    // Set IconAttempted AFTER Icon is assigned so concurrent readers never observe null+attempted mid-load
                    entry.IconAttempted = true;
                }
                return loaded;
            }
        }

        private static AppEntry TryBuildDefaultBrowserEntry(string pf, string pfx86, string localApp)
        {
            string edgeX86 = Path.Combine(pfx86, @"Microsoft\Edge\Application\msedge.exe");
            string edgeX64 = Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe");
            string chromePf = Path.Combine(pf, @"Google\Chrome\Application\chrome.exe");
            string chromeX86 = Path.Combine(pfx86, @"Google\Chrome\Application\chrome.exe");
            string chromeLocal = Path.Combine(localApp, @"Google\Chrome\Application\chrome.exe");
            string firefoxPf = Path.Combine(pf, @"Mozilla Firefox\firefox.exe");
            string firefoxX86 = Path.Combine(pfx86, @"Mozilla Firefox\firefox.exe");

            string edgePath = File.Exists(edgeX86) ? edgeX86 : (File.Exists(edgeX64) ? edgeX64 : null);
            string chromePath = File.Exists(chromePf) ? chromePf : (File.Exists(chromeX86) ? chromeX86 : (File.Exists(chromeLocal) ? chromeLocal : null));
            string firefoxPath = File.Exists(firefoxPf) ? firefoxPf : (File.Exists(firefoxX86) ? firefoxX86 : null);

            string preferredProgId = null;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice", false))
                {
                    if (key != null) preferredProgId = key.GetValue("ProgId") as string;
                }
            }
            catch { }

            string chosenName = null;
            string chosenPath = null;
            string chosenProc = null;
            string chosenHex = "#0EA5E9";

            if (!string.IsNullOrEmpty(preferredProgId))
            {
                if (preferredProgId.IndexOf("Chrome", StringComparison.OrdinalIgnoreCase) >= 0 && chromePath != null)
                {
                    chosenName = "Chrome"; chosenPath = chromePath; chosenProc = "chrome"; chosenHex = "#16A34A";
                }
                else if (preferredProgId.IndexOf("Firefox", StringComparison.OrdinalIgnoreCase) >= 0 && firefoxPath != null)
                {
                    chosenName = "Firefox"; chosenPath = firefoxPath; chosenProc = "firefox"; chosenHex = "#F97316";
                }
                else if (preferredProgId.IndexOf("Edge", StringComparison.OrdinalIgnoreCase) >= 0 && edgePath != null)
                {
                    chosenName = "Edge"; chosenPath = edgePath; chosenProc = "msedge"; chosenHex = "#0EA5E9";
                }
            }

            if (chosenPath == null)
            {
                if (edgePath != null)
                {
                    chosenName = "Edge"; chosenPath = edgePath; chosenProc = "msedge"; chosenHex = "#0EA5E9";
                }
                else if (chromePath != null)
                {
                    chosenName = "Chrome"; chosenPath = chromePath; chosenProc = "chrome"; chosenHex = "#16A34A";
                }
                else if (firefoxPath != null)
                {
                    chosenName = "Firefox"; chosenPath = firefoxPath; chosenProc = "firefox"; chosenHex = "#F97316";
                }
            }

            if (chosenPath == null) return null;
            return new AppEntry
            {
                Name = chosenName,
                Path = chosenPath,
                ResolvedTarget = chosenPath,
                ProcessName = chosenProc,
                Icon = ExtractHighResIcon(chosenPath),
                Glyph = "\uE774",
                AccentHex = chosenHex
            };
        }

        public static List<AppEntry> GetDefaultDockItems(Action openSpotlight)
        {
            List<AppEntry> dock = new List<AppEntry>();

            // 1. Finder (use full trusted path so context menu "New Window" works and CWE-426 is avoided)
            string explorerPath = NativeMethods.GetSystemExePath("explorer.exe");
            dock.Add(new AppEntry
            {
                Name = "Finder",
                Subtitle = Strings.T("文件资源管理器", "File Explorer"),
                Path = explorerPath,
                ResolvedTarget = explorerPath,
                ProcessName = "explorer",
                Icon = ExtractHighResIcon(explorerPath),
                Glyph = "\uE8B7",
                AccentHex = "#2563EB"
            });

            // 2. Spotlight
            dock.Add(new AppEntry
            {
                Name = Strings.T("聚焦搜索", "Spotlight"),
                Subtitle = "Alt + Space",
                ProcessName = "__spotlight__",
                Glyph = "\uE721",
                AccentHex = "#7C3AED",
                IsSpecial = true,
                CustomAction = openSpotlight
            });

            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pfx86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string sysDir = Environment.SystemDirectory;

            // 3. Neutral default/popular browser (Edge / Chrome / Firefox)
            AppEntry browser = TryBuildDefaultBrowserEntry(pf, pfx86, localApp);
            if (browser != null)
            {
                dock.Add(browser);
            }

            // 4. Windows Terminal (if installed)
            string wtAliasPath = Path.Combine(localApp, @"Microsoft\WindowsApps\wt.exe");
            if (File.Exists(wtAliasPath))
            {
                const string wtAumid = "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App";
                const string wtParsingName = "shell:AppsFolder\\" + wtAumid;
                ImageSource wtIcon = NativeMethods.ExtractShellItemIcon(wtParsingName, 64);
                AppEntry terminal = new AppEntry
                {
                    Name = Strings.T("终端", "Terminal"),
                    Path = wtAliasPath,
                    ResolvedTarget = wtAliasPath,
                    ProcessName = "WindowsTerminal",
                    Icon = wtIcon ?? ExtractHighResIcon(wtAliasPath),
                    Glyph = "\uE756",
                    AccentHex = "#1E293B"
                };
                if (wtIcon != null)
                {
                    terminal.Aumid = wtAumid;
                    terminal.ShellParsingName = wtParsingName;
                }
                dock.Add(terminal);
            }

            // 5. Task Manager
            string taskmgrPath = Path.Combine(sysDir, "Taskmgr.exe");
            if (File.Exists(taskmgrPath))
            {
                dock.Add(new AppEntry
                {
                    Name = Strings.T("任务管理器", "Task Manager"),
                    Path = taskmgrPath,
                    ResolvedTarget = taskmgrPath,
                    ProcessName = "Taskmgr",
                    Icon = ExtractHighResIcon(taskmgrPath),
                    Glyph = "\uE9D9",
                    AccentHex = "#10B981"
                });
            }

            // 6. System Settings
            const string settingsParsingName = "shell:AppsFolder\\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
            dock.Add(new AppEntry
            {
                Name = Strings.T("系统设置", "Settings"),
                Path = "ms-settings:",
                ShellParsingName = settingsParsingName,
                ProcessName = "SystemSettings",
                Icon = NativeMethods.ExtractShellItemIcon(settingsParsingName, 64),
                Glyph = "\uE713",
                AccentHex = "#64748B"
            });

            // 7. Trash
            const string trashParsingName = "shell:RecycleBinFolder";
            dock.Add(new AppEntry
            {
                Name = Strings.T("废纸篓", "Trash"),
                Path = trashParsingName,
                ShellParsingName = trashParsingName,
                ProcessName = "__trash__",
                Icon = NativeMethods.ExtractShellItemIcon(trashParsingName, 64),
                Glyph = "\uE74D",
                AccentHex = "#475569"
            });

            return dock;
        }

        public static List<AppEntry> BuildDockItemsFromConfig(AppConfig cfg, Action openSpotlight)
        {
            if (cfg == null || cfg.PinnedDockItems == null || cfg.PinnedDockItems.Count == 0)
            {
                return GetDefaultDockItems(openSpotlight);
            }

            List<AppEntry> result = new List<AppEntry>(cfg.PinnedDockItems.Count);
            for (int i = 0; i < cfg.PinnedDockItems.Count; i++)
            {
                PinnedDockItem item = cfg.PinnedDockItems[i];
                if (item == null) continue;
                if (string.IsNullOrWhiteSpace(item.Name)
                    && string.IsNullOrWhiteSpace(item.Path)
                    && string.IsNullOrWhiteSpace(item.Aumid)
                    && string.IsNullOrWhiteSpace(item.ShellParsingName))
                {
                    continue;
                }

                AppEntry entry = new AppEntry
                {
                    Name = item.Name ?? "",
                    Path = item.Path,
                    Aumid = item.Aumid,
                    ShellParsingName = item.ShellParsingName,
                    ProcessName = item.ProcessName,
                    Glyph = string.IsNullOrEmpty(item.Glyph) ? "\uE737" : item.Glyph,
                    AccentHex = string.IsNullOrEmpty(item.AccentHex) ? "#3B82F6" : item.AccentHex,
                    IsSpecial = item.IsSpecial
                };

                if (entry.IsSpecial
                    && (string.Equals(entry.ProcessName, "__spotlight__", StringComparison.OrdinalIgnoreCase)
                        || string.IsNullOrEmpty(entry.Path)))
                {
                    entry.ProcessName = "__spotlight__";
                    entry.CustomAction = openSpotlight;
                }

                if (!string.IsNullOrEmpty(entry.Path) && File.Exists(entry.Path))
                {
                    entry.ResolvedTarget = entry.Path;
                }

                if (!entry.IsSpecial)
                {
                    ImageSource icon = null;
                    try
                    {
                        if (!string.IsNullOrEmpty(entry.ShellParsingName))
                        {
                            icon = NativeMethods.ExtractShellItemIcon(entry.ShellParsingName, 64);
                        }
                        if (icon == null && !string.IsNullOrEmpty(entry.Aumid))
                        {
                            icon = NativeMethods.ExtractShellItemIcon("shell:AppsFolder\\" + entry.Aumid, 64);
                        }
                        if (icon == null && !string.IsNullOrEmpty(entry.Path) && File.Exists(entry.Path))
                        {
                            icon = ExtractHighResIcon(entry.Path);
                        }
                    }
                    catch { }
                    entry.Icon = icon;
                }

                result.Add(entry);
            }

            return result.Count > 0 ? result : GetDefaultDockItems(openSpotlight);
        }

        public static List<PinnedDockItem> ToPinnedDockItems(List<AppEntry> entries)
        {
            List<PinnedDockItem> list = new List<PinnedDockItem>();
            if (entries == null) return list;
            for (int i = 0; i < entries.Count; i++)
            {
                AppEntry e = entries[i];
                if (e == null) continue;
                list.Add(new PinnedDockItem
                {
                    Name = e.Name,
                    Path = e.Path,
                    Aumid = e.Aumid,
                    ShellParsingName = e.ShellParsingName,
                    ProcessName = e.ProcessName,
                    Glyph = e.Glyph,
                    AccentHex = e.AccentHex,
                    IsSpecial = e.IsSpecial
                });
            }
            return list;
        }

        internal static ProcessStartInfo BuildLaunchStartInfo(AppEntry entry)
        {
            if (entry == null) return null;
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.UseShellExecute = true;

            string explorerExe = NativeMethods.GetSystemExePath("explorer.exe");

            // Launch File Explorer directly when upgraded with Microsoft.Windows.Explorer AUMID
            if (string.Equals(entry.Aumid, "Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(entry.ResolvedTarget)
                && File.Exists(entry.ResolvedTarget))
            {
                psi.FileName = entry.ResolvedTarget;
                return psi;
            }

            bool isBareUnresolvedName = !string.IsNullOrEmpty(entry.Path)
                && entry.Path.IndexOf('\\') < 0
                && entry.Path.IndexOf(':') < 0
                && string.IsNullOrEmpty(entry.ResolvedTarget);

            if (!string.IsNullOrEmpty(entry.Aumid)
                && (string.IsNullOrEmpty(entry.Path)
                    || string.Equals(entry.Path, "explorer.exe", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(entry.Path, explorerExe, StringComparison.OrdinalIgnoreCase)
                    || entry.Path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0
                    || isBareUnresolvedName))
            {
                string safeAumid = entry.Aumid.Replace("\"", "");
                psi.FileName = explorerExe;
                psi.Arguments = "\"shell:AppsFolder\\" + safeAumid + "\"";
                return psi;
            }

            if (string.IsNullOrEmpty(entry.Path)) return null;

            // Keep .lnk / .url intact to preserve shortcut arguments/working dir; prefer full ResolvedTarget for bare system executables
            bool isShortcut = entry.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                || entry.Path.EndsWith(".url", StringComparison.OrdinalIgnoreCase);
            if (!isShortcut
                && !string.IsNullOrEmpty(entry.ResolvedTarget)
                && entry.Path.IndexOf('\\') < 0
                && File.Exists(entry.ResolvedTarget))
            {
                psi.FileName = entry.ResolvedTarget;
            }
            else if (isBareUnresolvedName)
            {
                string sysResolved = ResolveSystemBinaryPath(entry.Path);
                if (!string.IsNullOrEmpty(sysResolved))
                {
                    psi.FileName = sysResolved;
                }
                else
                {
                    string aliasCandidate = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"Microsoft\WindowsApps",
                        entry.Path);
                    psi.FileName = File.Exists(aliasCandidate) ? aliasCandidate : entry.Path;
                }
            }
            else
            {
                psi.FileName = entry.Path;
            }
            if (!string.IsNullOrEmpty(entry.Arguments)) psi.Arguments = entry.Arguments;
            return psi;
        }

        private static bool IsGenericInterpreterPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                string name = Path.GetFileName(path);
                return string.Equals(name, "cmd.exe", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, "powershell.exe", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, "explorer.exe", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, "mmc.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static string ResolveRevealTargetPath(AppEntry entry)
        {
            if (entry == null || entry.IsSpecial) return null;

            bool isShortcut = !string.IsNullOrEmpty(entry.Path)
                && (entry.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                    || entry.Path.EndsWith(".url", StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrEmpty(entry.ResolvedTarget)
                && entry.ResolvedTarget.IndexOf(":\\", StringComparison.Ordinal) == 1
                && entry.ResolvedTarget.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0
                && File.Exists(entry.ResolvedTarget)
                && (!isShortcut || !IsGenericInterpreterPath(entry.ResolvedTarget)))
            {
                return entry.ResolvedTarget;
            }

            if (!string.IsNullOrEmpty(entry.Path)
                && entry.Path.IndexOf(":\\", StringComparison.Ordinal) == 1
                && entry.Path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0
                && !string.Equals(entry.Path, NativeMethods.GetSystemExePath("explorer.exe"), StringComparison.OrdinalIgnoreCase)
                && File.Exists(entry.Path))
            {
                return entry.Path;
            }

            return null;
        }

        internal static bool CanRevealInExplorer(AppEntry entry)
        {
            return !string.IsNullOrEmpty(ResolveRevealTargetPath(entry));
        }

        internal static ProcessStartInfo BuildRevealStartInfo(AppEntry entry)
        {
            string target = ResolveRevealTargetPath(entry);
            if (string.IsNullOrEmpty(target)) return null;

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.UseShellExecute = true;
            psi.FileName = NativeMethods.GetSystemExePath("explorer.exe");
            psi.Arguments = "/select,\"" + target.Replace("\"", "") + "\"";
            return psi;
        }

        public static bool RevealInExplorer(AppEntry entry)
        {
            ProcessStartInfo psi = BuildRevealStartInfo(entry);
            if (psi == null) return false;
            try
            {
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Reveal", "Failed to reveal '" + entry.Name + "': " + ex.Message);
                return false;
            }
        }

        private static bool ShouldActivateViaAumid(AppEntry entry)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Aumid)) return false;

            if (string.Equals(entry.Aumid, "Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(entry.ResolvedTarget)
                && File.Exists(entry.ResolvedTarget))
            {
                return false;
            }

            string explorerExe = NativeMethods.GetSystemExePath("explorer.exe");
            bool isBareUnresolvedName = !string.IsNullOrEmpty(entry.Path)
                && entry.Path.IndexOf('\\') < 0
                && entry.Path.IndexOf(':') < 0
                && string.IsNullOrEmpty(entry.ResolvedTarget);

            return string.IsNullOrEmpty(entry.Path)
                || string.Equals(entry.Path, "explorer.exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(entry.Path, explorerExe, StringComparison.OrdinalIgnoreCase)
                || entry.Path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0
                || isBareUnresolvedName;
        }

        private static bool TryActivateApplicationByAumid(string aumid)
        {
            if (string.IsNullOrWhiteSpace(aumid)) return false;
            string cleanAumid = aumid.Replace("\"", "").Trim();
            if (string.IsNullOrEmpty(cleanAumid)) return false;

            IApplicationActivationManager manager = null;
            try
            {
                manager = (IApplicationActivationManager)new ApplicationActivationManager();
                uint pid;
                int hr = manager.ActivateApplication(cleanAumid, null, AO_NONE, out pid);
                return hr == 0;
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Launch", "IApplicationActivationManager failed for '" + cleanAumid + "': " + ex.Message);
                return false;
            }
            finally
            {
                if (manager != null && Marshal.IsComObject(manager))
                {
                    try { Marshal.ReleaseComObject(manager); } catch { }
                }
            }
        }

        public static void Launch(AppEntry entry, bool preferFocusExisting)
        {
            if (entry == null) return;
            if (entry.CustomAction != null)
            {
                entry.CustomAction();
                return;
            }

            // Dock icons prefer focusing/toggling an already-running app; Spotlight launches shortcuts directly
            if (preferFocusExisting
                && !string.IsNullOrEmpty(entry.ProcessName)
                && entry.ProcessName != "explorer"
                && entry.ProcessName != "__trash__"
                && NativeMethods.FocusOrRestoreProcess(entry.ProcessName))
            {
                return;
            }

            if (ShouldActivateViaAumid(entry) && TryActivateApplicationByAumid(entry.Aumid))
            {
                return;
            }

            try
            {
                ProcessStartInfo psi = BuildLaunchStartInfo(entry);
                if (psi != null) Process.Start(psi);
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Launch", "Failed to launch '" + entry.Path + "': " + ex.Message);
            }
        }
    }
}
