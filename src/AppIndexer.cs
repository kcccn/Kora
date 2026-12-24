using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;

namespace Kora
{
    internal class AppEntry
    {
        public string Name { get; set; }
        public string Subtitle { get; set; }
        public string Path { get; set; }
        public string ResolvedTarget { get; set; }
        public string Arguments { get; set; }
        public string ProcessName { get; set; }
        public ImageSource Icon { get; set; }
        public string Glyph { get; set; }
        public string AccentHex { get; set; }
        public bool IsSpecial { get; set; }
        public Action CustomAction { get; set; }
    }

    internal static class AppIndexer
    {
        public static List<AppEntry> BuildBuiltinApps()
        {
            List<AppEntry> list = new List<AppEntry>();
            HashSet<string> seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            PopulateBuiltins(list, seenNames);
            return list;
        }

        private static void PopulateBuiltins(List<AppEntry> list, HashSet<string> seenNames)
        {
            // Built-in quick apps
            AddBuiltin(list, seenNames, "文件资源管理器 (Finder)", "系统工具", "explorer.exe", "explorer", "\uE8B7", "#38BDF8");
            AddBuiltin(list, seenNames, "系统设置", "Windows 设置", "ms-settings:", "SystemSettings", "\uE713", "#94A3B8");
            AddBuiltin(list, seenNames, "任务管理器", "查看 CPU / 内存占用", "taskmgr.exe", "Taskmgr", "\uE9D9", "#34D399");
            AddBuiltin(list, seenNames, "终端 (Terminal)", "命令行工具", "wt.exe", "WindowsTerminal", "\uE756", "#1E293B");
            AddBuiltin(list, seenNames, "回收站", "查看已删除的文件", "shell:RecycleBinFolder", "explorer", "\uE74D", "#64748B");
            AddBuiltin(list, seenNames, "计算器", "Windows 计算器", "calc.exe", "CalculatorApp", "\uE8EF", "#F59E0B");
            AddBuiltin(list, seenNames, "记事本", "文本编辑器", "notepad.exe", "Notepad", "\uE70B", "#60A5FA");
        }

        public static List<AppEntry> BuildAppIndex()
        {
            List<AppEntry> list = new List<AppEntry>();
            HashSet<string> seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            PopulateBuiltins(list, seenNames);

            string[] scanRoots = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };

            object shellObj = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType != null) shellObj = Activator.CreateInstance(shellType);

                for (int r = 0; r < scanRoots.Length; r++)
                {
                    string root = scanRoots[r];
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    try
                    {
                        string[] files = Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories);
                        for (int i = 0; i < files.Length; i++)
                        {
                            string lnk = files[i];
                            string name = Path.GetFileNameWithoutExtension(lnk);
                            if (string.IsNullOrEmpty(name)) continue;
                            if (name.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            if (name.IndexOf("卸载", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            if (name.IndexOf("help", StringComparison.OrdinalIgnoreCase) >= 0 && name.Length > 20) continue;
                            if (seenNames.Contains(name)) continue;

                            seenNames.Add(name);
                            string target = ResolveShortcutTargetWithShell(shellObj, lnk);
                            if (string.IsNullOrEmpty(target) || target.IndexOf("uninst", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                            AppEntry entry = new AppEntry();
                            entry.Name = name;
                            entry.Subtitle = File.Exists(target) ? Path.GetDirectoryName(target) : "快捷方式";
                            entry.Path = lnk;
                            entry.ResolvedTarget = target;
                            entry.ProcessName = File.Exists(target) ? Path.GetFileNameWithoutExtension(target) : name;
                            entry.AccentHex = "#3B82F6";
                            entry.Glyph = "\uE737";
                            list.Add(entry);
                        }
                    }
                    catch { }
                }
            }
            catch { }
            finally
            {
                if (shellObj != null && Marshal.IsComObject(shellObj))
                {
                    try { Marshal.ReleaseComObject(shellObj); } catch { }
                }
            }

            return list;
        }

        private static void AddBuiltin(List<AppEntry> list, HashSet<string> seen, string name, string sub, string path, string proc, string glyph, string hex)
        {
            seen.Add(name);
            AppEntry e = new AppEntry();
            e.Name = name;
            e.Subtitle = sub;
            e.Path = path;
            e.ProcessName = proc;
            e.Glyph = glyph;
            e.AccentHex = hex;
            if (File.Exists(Path.Combine(Environment.SystemDirectory, path)))
            {
                e.Icon = NativeMethods.ExtractIconSource(Path.Combine(Environment.SystemDirectory, path));
            }
            list.Add(e);
        }

        private static string ResolveShortcutTargetWithShell(object shellObj, string lnkPath)
        {
            if (shellObj == null) return lnkPath;
            object shortcutObj = null;
            try
            {
                dynamic shell = shellObj;
                shortcutObj = shell.CreateShortcut(lnkPath);
                dynamic shortcut = shortcutObj;
                string target = shortcut.TargetPath;
                return string.IsNullOrEmpty(target) ? lnkPath : target;
            }
            catch
            {
                return lnkPath;
            }
            finally
            {
                if (shortcutObj != null && Marshal.IsComObject(shortcutObj))
                {
                    try { Marshal.ReleaseComObject(shortcutObj); } catch { }
                }
            }
        }

        public static string ResolveShortcutTarget(string lnkPath)
        {
            object shellObj = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return lnkPath;
                shellObj = Activator.CreateInstance(t);
                return ResolveShortcutTargetWithShell(shellObj, lnkPath);
            }
            catch
            {
                return lnkPath;
            }
            finally
            {
                if (shellObj != null && Marshal.IsComObject(shellObj))
                {
                    try { Marshal.ReleaseComObject(shellObj); } catch { }
                }
            }
        }

        public static ImageSource GetIconLazy(AppEntry entry)
        {
            if (entry == null || entry.Icon != null) return entry != null ? entry.Icon : null;
            string target = !string.IsNullOrEmpty(entry.ResolvedTarget)
                ? entry.ResolvedTarget
                : (!string.IsNullOrEmpty(entry.Path) && entry.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                    ? ResolveShortcutTarget(entry.Path)
                    : entry.Path);
            if (!string.IsNullOrEmpty(target) && File.Exists(target))
            {
                entry.Icon = NativeMethods.ExtractIconSource(target);
            }
            return entry.Icon;
        }

        public static List<AppEntry> GetDefaultDockItems(Action openSpotlight)
        {
            List<AppEntry> dock = new List<AppEntry>();

            // Finder
            dock.Add(new AppEntry
            {
                Name = "Finder",
                Subtitle = "文件资源管理器",
                Path = "explorer.exe",
                ProcessName = "explorer",
                Icon = NativeMethods.ExtractIconSource(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")),
                Glyph = "\uE8B7",
                AccentHex = "#2563EB"
            });

            // Launchpad / Spotlight
            dock.Add(new AppEntry
            {
                Name = "聚焦搜索",
                Subtitle = "Alt + Space",
                Glyph = "\uE721",
                AccentHex = "#7C3AED",
                IsSpecial = true,
                CustomAction = openSpotlight
            });

            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pfx86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string sysDir = Environment.SystemDirectory;
            string vscodeFromPath = FindExecutableInPath("code.cmd", "..\\Code.exe");

            // Detect popular installed apps dynamically for any user
            List<string> candidates = new List<string>
            {
                Path.Combine(pfx86, @"Microsoft\Edge\Application\msedge.exe") + "|Edge|msedge|#0EA5E9",
                Path.Combine(pf, @"Google\Chrome\Application\chrome.exe") + "|Chrome|chrome|#16A34A",
                Path.Combine(localApp, @"Programs\Microsoft VS Code\Code.exe") + "|VS Code|Code|#0284C7",
                Path.Combine(pf, @"Microsoft VS Code\Code.exe") + "|VS Code|Code|#0284C7",
                Path.Combine(pf, @"Tencent\Weixin\Weixin.exe") + "|WeChat|Weixin|#22C55E",
                Path.Combine(pf, @"Typora\Typora.exe") + "|Typora|Typora|#475569",
                Path.Combine(localApp, @"Programs\antigravity\Antigravity.exe") + "|Antigravity|Antigravity|#6366F1",
                Path.Combine(sysDir, "Taskmgr.exe") + "|任务管理器|Taskmgr|#10B981"
            };
            if (!string.IsNullOrEmpty(vscodeFromPath))
            {
                candidates.Insert(2, vscodeFromPath + "|VS Code|Code|#0284C7");
            }

            HashSet<string> addedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < candidates.Count; i++)
            {
                string[] parts = candidates[i].Split('|');
                if (!addedNames.Contains(parts[1]) && File.Exists(parts[0]))
                {
                    addedNames.Add(parts[1]);
                    dock.Add(new AppEntry
                    {
                        Name = parts[1],
                        Path = parts[0],
                        ProcessName = parts[2],
                        Icon = NativeMethods.ExtractIconSource(parts[0]),
                        Glyph = "\uE737",
                        AccentHex = parts[3]
                    });
                }
            }

            // System Settings
            dock.Add(new AppEntry
            {
                Name = "系统设置",
                Path = "ms-settings:",
                ProcessName = "SystemSettings",
                Glyph = "\uE713",
                AccentHex = "#64748B"
            });

            // Trash
            dock.Add(new AppEntry
            {
                Name = "废纸篓",
                Path = "shell:RecycleBinFolder",
                ProcessName = "__trash__",
                Glyph = "\uE74D",
                AccentHex = "#475569"
            });

            return dock;
        }

        private static string FindExecutableInPath(string markerFile, string relativeExe)
        {
            try
            {
                string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] dirs = pathEnv.Split(';');
                for (int i = 0; i < dirs.Length; i++)
                {
                    string d = dirs[i].Trim();
                    if (string.IsNullOrEmpty(d)) continue;
                    string marker = Path.Combine(d, markerFile);
                    if (File.Exists(marker))
                    {
                        string full = Path.GetFullPath(Path.Combine(d, relativeExe));
                        if (File.Exists(full)) return full;
                    }
                }
            }
            catch { }
            return null;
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

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = entry.Path;
                if (!string.IsNullOrEmpty(entry.Arguments)) psi.Arguments = entry.Arguments;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Launch", "Failed to launch '" + entry.Path + "': " + ex.Message);
            }
        }
    }
}
