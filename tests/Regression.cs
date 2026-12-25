using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Shell = Kora.NativeMethods;

namespace Kora
{
    internal static class Regression
    {
        private static int _checks;

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception(name);
            _checks++;
        }

        [STAThread]
        public static int Main()
        {
            try
            {
                Snapshots();
                Recovery();
                Focus();
                TaskbarHideModesAndSecondaries();
                ConfigStoreAndSessionJournal();
                LocalizationStrings();
                LogRotationAndHelpers();
                TrayIcons();
                TrayMultiGuidAndClicks();
                Windows();
                TrustUiAndLifecycle();
                DockBounds();
                DockPhysicsAndLayout();
                AdaptiveTopBarBounds();
                MenuBarAndPopovers();
                SystemControlsAndMonitor();
                FriendlyAppNamesAndTrim();
                Round4CrossModuleContracts();
                SpotlightScoring();
                SpotlightMruAndRanking();
                SpotlightP0Features();
                LaunchInfo();
                AppIndexerFilters();
                AppIndexerP0AndShellLink();
                IconPixelFormat();
                SystemMonitorThrottle();
                StaQueueApartment();
                Wave3MultiMonitorAndConfig();
                Wave3CalendarAndDockPreviews();
                Wave3MediaAndCliArgs();
                Console.WriteLine("PASS: {0} checks", _checks);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

        private static void Snapshots()
        {
            string dir = Path.Combine(Path.GetTempPath(), "Kora-test-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "snapshot.txt");
            try
            {
                Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => -1) == -1 && !File.Exists(path), "No Explorer");
                Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => 1) == 1, "Capture");
                using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => 0) == -1, "Locked snapshot");
                }
                Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => 0) == 1, "Keep original");
                File.WriteAllText(path, "invalid");
                Check(Shell.LoadOrCaptureOriginalTaskbarState(path, () => 0) == -1
                    && File.ReadAllText(path) == "invalid", "Invalid snapshot");
                Check(Shell.LoadOrCaptureOriginalTaskbarState(Path.Combine(path, "child"), () => 0) == -1, "Unwritable path");
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        private static void Pump(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var stop = new DispatcherTimer(DispatcherPriority.Background);
            stop.Interval = TimeSpan.FromMilliseconds(milliseconds);
            stop.Tick += delegate { stop.Stop(); frame.Continue = false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }

        private static bool PumpUntil(Func<bool> predicate, int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (!predicate() && sw.ElapsedMilliseconds < timeoutMs)
            {
                Pump(35);
            }
            return predicate();
        }

        private static void Recovery()
        {
            int hides = 0, attempts = 0;
            bool alive = false;
            var controller = new TaskbarController(() => alive, () => { hides++; return true; },
                () => { throw new Exception("Unexpected re-hide"); },
                () => { attempts++; return Shell.ForceRestoreTaskbarState(0); });
            controller.Toggle();
            Check(hides == 0 && !controller.ModifiedTaskbar, "No watchdog");
            Check(controller.RestoreOnExit(() => { throw new Exception("Should not start recovery when untouched"); }) && attempts == 0,
                "No-op exit restore when taskbar was never hidden");

            controller = new TaskbarController(() => alive, () => { hides++; return true; },
                () => { throw new Exception("Unexpected re-hide"); },
                () => { attempts++; return Shell.ForceRestoreTaskbarState(0); });
            alive = true;
            Check(!controller.IsTaskbarHidden, "IsTaskbarHidden initially false");
            controller.Hide();
            Check(hides == 1 && controller.ModifiedTaskbar && controller.IsTaskbarHidden, "Guarded hide");
            alive = false;
            Shell.Offline = true;
            controller.Check();
            Check(attempts == 1, "Single attempt per tick");
            controller.PeekNativeTray();
            Check(Shell.LastSetForegroundWindow == IntPtr.Zero, "No tray focus during recovery");
            for (int i = 0; i < 8; i++) controller.Check();
            Check(attempts == 10, "Retry beyond old limit");
            Shell.Offline = false;
            Shell.State = 1;
            controller.Check();
            Shell.State = 0;
            Shell.Disabled = true;
            controller.Check();
            Shell.Disabled = false;
            Shell.Hidden = true;
            controller.Check();
            Shell.Hidden = false;
            Check(PumpUntil(() => attempts == 14, 2000), "Automatic recovery after Explorer returns");
            controller.Check();
            Check(attempts == 14 && hides == 1, "Stop after verified restore");
            int restarts = 0;
            Action restart = () => restarts++;
            Check(controller.RestoreOnExit(restart) && restarts == 0, "Clean shutdown");
            Shell.Offline = true;
            alive = true;
            controller = new TaskbarController(() => alive, () => true, delegate { }, () => false);
            controller.Hide();
            Check(!controller.RestoreOnExit(restart) && restarts == 0, "Keep current watchdog");
            controller = new TaskbarController(() => alive, () => true, delegate { }, () => false);
            controller.Hide();
            alive = false;
            controller.Check();
            Check(!controller.RestoreOnExit(restart) && restarts == 1, "Restart watchdog on failed exit");
            Shell.Offline = false;
            Shell.LastSetForegroundWindow = IntPtr.Zero;
            controller.PeekNativeTray();
            Check(Shell.LastSetForegroundWindow == IntPtr.Zero, "No activation after shutdown");
            controller = new TaskbarController(() => false, () => true, delegate { }, () => false);
            Check(controller.RestoreOnExit(null), "RestoreOnExit null callback safe when untouched");
            Check(!Shell.ActivateWindowOnly(IntPtr.Zero), "ActivateWindowOnly rejects IntPtr.Zero");
        }

        private static void Focus()
        {
            Shell.ResetFakeShellState();
            Shell.Offline = true;
            Shell.OpenSystemTrayOverflow();
            Check(Shell.LastSetForegroundWindow == IntPtr.Zero && Shell.Messages.Count == 0, "No shell");

            Shell.Offline = false;
            Shell.Hidden = true;
            Shell.OpenSystemTrayOverflow();
            Check(Shell.LastSetForegroundWindow == IntPtr.Zero && Shell.Messages.Count == 0, "Hidden taskbar ignored");

            Shell.Hidden = false;
            Shell.Disabled = true;
            Shell.OpenSystemTrayOverflow();
            Check(Shell.LastSetForegroundWindow == IntPtr.Zero && Shell.Messages.Count == 0, "Disabled taskbar ignored");

            Shell.Disabled = false;
            Shell.OpenSystemTrayOverflow();
            Check(Shell.LastSetForegroundWindow == Shell.Tray
                && Shell.AllowedForegroundPids.Count == 1
                && Shell.Messages.Count == 0,
                "OpenSystemTrayOverflow safely focuses Explorer taskbar with zero key synthesis");
            Shell.CancelTrayActivation();
            Shell.ResetFakeShellState();
        }

        private static void TaskbarHideModesAndSecondaries()
        {
            Shell.ResetFakeShellState();
            try
            {
                Shell.SimulateWindowState = true;
                Shell.HasSecondaryTray = true;
                Shell.State = 1u; // User already has Windows native Auto-Hide enabled

                // 1. Ephemeral zero-registry hide (primary only)
                Shell.AppBarCalls.Clear();
                Check(Shell.TryHideTaskbar(-1, false, false), "Ephemeral primary-only hide succeeds");
                Check(!Shell.AppBarCalls.Contains(Shell.ABM_SETSTATE), "Ephemeral hide makes ZERO ABM_SETSTATE calls");
                Check(Shell.Hidden && !Shell.Disabled && Shell.State == 1u, "Ephemeral hide hides primary without disabling or mutating State");
                Check(!Shell.SecondaryHidden && !Shell.SecondaryDisabled, "Secondary taskbar untouched when hideSecondaries=false");

                Shell.AppBarCalls.Clear();
                Check(Shell.RestoreTaskbarVisibilityOnly(), "RestoreTaskbarVisibilityOnly succeeds");
                Check(!Shell.AppBarCalls.Contains(Shell.ABM_SETSTATE) && Shell.State == 1u, "Visibility-only restore makes ZERO ABM_SETSTATE calls");
                Check(!Shell.Hidden && !Shell.Disabled && !Shell.SecondaryHidden, "Primary restored cleanly");

                // 2. Ephemeral hide with hideSecondaries=true + repeat hide must preserve secondary tracking
                Shell.AppBarCalls.Clear();
                Check(Shell.TryHideTaskbar(-1, false, true), "Ephemeral hide with secondaries succeeds");
                Check(!Shell.AppBarCalls.Contains(Shell.ABM_SETSTATE), "Ephemeral secondary hide makes ZERO ABM_SETSTATE calls");
                Check(Shell.Hidden && Shell.SecondaryHidden && !Shell.SecondaryDisabled, "Primary and secondary hidden without disabling");
                Check(Shell.CountHiddenSecondaryTaskbars() == 1, "Secondary tray tracked after first ephemeral hide");

                Check(Shell.TryHideTaskbar(-1, false, true), "Repeat ephemeral hide with secondaries succeeds");
                Check(Shell.CountHiddenSecondaryTaskbars() == 1, "Repeat ephemeral hide preserves tracked hidden secondary");
                Check(Shell.RestoreTaskbarVisibilityOnly(), "RestoreTaskbarVisibilityOnly restores primary and secondary");
                Check(!Shell.Hidden && !Shell.SecondaryHidden && Shell.CountHiddenSecondaryTaskbars() == 0,
                    "Both primary and secondary visible after ephemeral restore");

                // 3. Explicit opt-in Kora-managed hide (primary only, secondary untouched; ZERO ABS_AUTOHIDE/ABM_SETSTATE and ZERO EnableWindow(false) so Win key keeps working)
                Shell.State = 0u;
                Shell.AppBarCalls.Clear();
                Check(Shell.TryHideTaskbar(0, true, false), "Managed hide primary-only succeeds");
                Check(!Shell.AppBarCalls.Contains(Shell.ABM_SETSTATE) && Shell.State == 0u,
                    "Managed hide makes ZERO ABM_SETSTATE calls (no 2px Win11 ABS_AUTOHIDE seam)");
                Check(Shell.Hidden && !Shell.Disabled, "Managed hide hides primary while keeping it enabled for Win key/Start");
                Check(!Shell.SecondaryHidden && !Shell.SecondaryDisabled, "Managed hide leaves secondary untouched when hideSecondaries=false");

                Check(Shell.ForceRestoreTaskbarState(0), "ForceRestoreTaskbarState(0) verifies restore");
                Check(!Shell.Hidden && !Shell.Disabled && Shell.State == 0u, "Managed restore reverts State=0 and shows primary");

                // 4. Reject invalid originalState in managed mode
                Check(!Shell.TryHideTaskbar(-1, true, false), "Managed mode rejects negative originalState");
                Check(!Shell.TryHideTaskbar(4, true, false), "Managed mode rejects out-of-range originalState");

                // 5. TryComputeRestoredBottomWorkArea & RectsEqual (crash/watchdog/resolution-change bottom WorkArea recovery)
                Shell.RECT mon1080 = new Shell.RECT { left = 0, top = 0, right = 1920, bottom = 1080 };
                Shell.RECT mon1080Copy = new Shell.RECT { left = 0, top = 0, right = 1920, bottom = 1080 };
                Shell.RECT mon1440 = new Shell.RECT { left = 0, top = 0, right = 2560, bottom = 1440 };
                Check(Shell.RectsEqual(mon1080, mon1080Copy), "RectsEqual matches identical bounds");
                Check(!Shell.RectsEqual(mon1080, mon1440), "RectsEqual detects resolution change");

                Shell.RECT bottomTb = new Shell.RECT { left = 0, top = 1032, right = 1920, bottom = 1080 };
                Shell.RECT reclaimedWa = new Shell.RECT { left = 0, top = 30, right = 1920, bottom = 1080 };
                int restoredBottom;
                Check(Shell.TryComputeRestoredBottomWorkArea(mon1080, bottomTb, reclaimedWa, out restoredBottom)
                    && restoredBottom == 1032,
                    "TryComputeRestoredBottomWorkArea shrinks reclaimed WorkArea to bottom taskbar top");

                Shell.RECT alreadyShrunkWa = new Shell.RECT { left = 0, top = 30, right = 1920, bottom = 1032 };
                Check(!Shell.TryComputeRestoredBottomWorkArea(mon1080, bottomTb, alreadyShrunkWa, out restoredBottom),
                    "TryComputeRestoredBottomWorkArea returns false when WorkArea already matches taskbar top");

                Shell.RECT topTb = new Shell.RECT { left = 0, top = 0, right = 1920, bottom = 48 };
                Check(!Shell.TryComputeRestoredBottomWorkArea(mon1080, topTb, reclaimedWa, out restoredBottom),
                    "TryComputeRestoredBottomWorkArea ignores top-docked taskbar");

                Shell.RECT leftTb = new Shell.RECT { left = 0, top = 0, right = 60, bottom = 1080 };
                Check(!Shell.TryComputeRestoredBottomWorkArea(mon1080, leftTb, reclaimedWa, out restoredBottom),
                    "TryComputeRestoredBottomWorkArea ignores left-docked taskbar");

                Shell.RECT rightTb = new Shell.RECT { left = 1860, top = 0, right = 1920, bottom = 1080 };
                Check(!Shell.TryComputeRestoredBottomWorkArea(mon1080, rightTb, reclaimedWa, out restoredBottom),
                    "TryComputeRestoredBottomWorkArea ignores right-docked taskbar");

                Shell.RECT oversizedTb = new Shell.RECT { left = 0, top = 800, right = 1920, bottom = 1080 };
                Check(!Shell.TryComputeRestoredBottomWorkArea(mon1080, oversizedTb, reclaimedWa, out restoredBottom),
                    "TryComputeRestoredBottomWorkArea rejects oversized taskbar (>160px)");

                Shell.RECT zeroTb = new Shell.RECT { left = 0, top = 1080, right = 1920, bottom = 1080 };
                Check(!Shell.TryComputeRestoredBottomWorkArea(mon1080, zeroTb, reclaimedWa, out restoredBottom),
                    "TryComputeRestoredBottomWorkArea rejects zero-height taskbar");

                // 6. Static invariants: no stale Auto-Hide UI instructions, zero EnableWindow(false), zero banned APIs
                string repoRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
                string srcDir = Path.Combine(repoRoot, "src");
                if (Directory.Exists(srcDir))
                {
                    string onboardingSrc = File.ReadAllText(Path.Combine(srcDir, "OnboardingWindow.cs"));
                    string settingsSrc = File.ReadAllText(Path.Combine(srcDir, "SettingsWindow.cs"));
                    Check(onboardingSrc.IndexOf("enable Auto-Hide", StringComparison.OrdinalIgnoreCase) < 0
                        && onboardingSrc.IndexOf("开启自动隐藏", StringComparison.Ordinal) < 0
                        && onboardingSrc.IndexOf("开启系统自动隐藏", StringComparison.Ordinal) < 0,
                        "OnboardingWindow has no stale enable Auto-Hide instruction");
                    Check(settingsSrc.IndexOf("enable Auto-Hide", StringComparison.OrdinalIgnoreCase) < 0
                        && settingsSrc.IndexOf("开启自动隐藏", StringComparison.Ordinal) < 0
                        && settingsSrc.IndexOf("开启系统自动隐藏", StringComparison.Ordinal) < 0,
                        "SettingsWindow has no stale enable Auto-Hide instruction");

                    string taskbarSrc = File.ReadAllText(Path.Combine(srcDir, "NativeMethods.Taskbar.cs"));
                    Check(taskbarSrc.IndexOf("EnableWindow(", StringComparison.Ordinal) >= 0
                        && !System.Text.RegularExpressions.Regex.IsMatch(taskbarSrc, @"EnableWindow\s*\([^;\r\n]*,\s*false\s*\)"),
                        "NativeMethods.Taskbar.cs has zero EnableWindow(..., false) calls");
                }
            }
            finally
            {
                Shell.ResetFakeShellState();
            }
        }

        private static void ConfigStoreAndSessionJournal()
        {
            string dir = Path.Combine(Path.GetTempPath(), "Kora-cfg-test-" + Guid.NewGuid().ToString("N"));
            string settingsPath = Path.Combine(dir, "settings.json");
            string bakPath = settingsPath + ".bak";
            string journalPath = Path.Combine(dir, "session-journal.json");
            try
            {
                // 1. Safe-by-default v1 contract
                AppConfig def = new AppConfig();
                Check(def.SchemaVersion == 1
                    && !def.OnboardingCompleted
                    && def.Language == "auto"
                    && !def.HidePrimaryTaskbar
                    && def.TaskbarHideMethod == AppConfig.MethodUserAutoHideEphemeral
                    && !def.HideSecondaryTaskbars
                    && !def.TrayProxyEnabled
                    && def.MenuBarEnabled
                    && def.ReserveTopWorkArea
                    && !def.AdaptiveColorSampling
                    && def.DockEnabled
                    && def.DockSmartAutoHide
                    && def.DockMagnification
                    && Math.Abs(def.DockBaseIconSize - 46.0) < 0.01
                    && def.PinnedDockItems != null && def.PinnedDockItems.Count == 0
                    && def.SpotlightEnabled
                    && def.SpotlightHotkeyEnabled
                    && def.SpotlightHotkeyModifiers == AppConfig.DefaultSpotlightModifiers
                    && def.SpotlightHotkeyKey == AppConfig.DefaultSpotlightKey
                    && def.SearchEngine == "bing"
                    && def.SpotlightMruKeys != null && def.SpotlightMruKeys.Count == 0
                    && def.PanicHotkeyEnabled
                    && !def.LaunchAtLogin
                    && !def.DebugLogging
                    && def.RedactTrayTooltips
                    && !def.IsReadOnlySchema,
                    "AppConfig Safe Mode v1 defaults");

                // 2. Normalize clamping & sanitization + Clone deep copy
                AppConfig messy = new AppConfig
                {
                    SchemaVersion = 0,
                    Language = "en_GB",
                    TaskbarHideMethod = "invalid",
                    DockBaseIconSize = 12.0,
                    SearchEngine = "UNKNOWN",
                    SpotlightHotkeyModifiers = 0u,
                    SpotlightHotkeyKey = 0u,
                    PinnedDockItems = new List<PinnedDockItem> { null, new PinnedDockItem { Name = "Finder", ProcessName = "explorer" } },
                    SpotlightMruKeys = new List<string> { "  a  ", "", "A", "b" }
                };
                messy.Normalize();
                Check(messy.SchemaVersion == 1 && messy.Language == "en-US"
                    && messy.TaskbarHideMethod == AppConfig.MethodUserAutoHideEphemeral
                    && Math.Abs(messy.DockBaseIconSize - 36.0) < 0.01
                    && messy.SearchEngine == "bing"
                    && messy.SpotlightHotkeyModifiers == AppConfig.DefaultSpotlightModifiers
                    && messy.SpotlightHotkeyKey == AppConfig.DefaultSpotlightKey
                    && messy.PinnedDockItems.Count == 1
                    && messy.SpotlightMruKeys.Count == 2,
                    "AppConfig.Normalize clamps low Dock size and sanitizes enums/lists");
                messy.DockBaseIconSize = 999.0;
                messy.Normalize();
                Check(Math.Abs(messy.DockBaseIconSize - 56.0) < 0.01, "AppConfig.Normalize clamps high Dock size to 56");

                AppConfig cloned = messy.Clone();
                cloned.PinnedDockItems[0].Name = "Changed";
                cloned.SpotlightMruKeys.Add("c");
                Check(messy.PinnedDockItems[0].Name == "Finder" && messy.SpotlightMruKeys.Count == 2,
                    "AppConfig.Clone performs deep copy");

                // 3. Atomic save, .bak rotation, and round-trip load
                AppConfig v1 = new AppConfig
                {
                    OnboardingCompleted = true,
                    Language = "zh-CN",
                    SearchEngine = "duckduckgo",
                    DockBaseIconSize = 50.0,
                    SpotlightMruKeys = new List<string> { "target:c:\\apps\\code.exe|" }
                };
                Check(ConfigStore.SaveToPath(settingsPath, v1) && File.Exists(settingsPath), "First atomic save creates settings.json");
                v1.SearchEngine = "google";
                Check(ConfigStore.SaveToPath(settingsPath, v1) && File.Exists(bakPath), "Second atomic save creates .bak");

                bool recovered;
                AppConfig loaded = ConfigStore.LoadFromPath(settingsPath, out recovered);
                Check(!recovered && loaded.OnboardingCompleted && loaded.SearchEngine == "google"
                    && Math.Abs(loaded.DockBaseIconSize - 50.0) < 0.01 && loaded.SpotlightMruKeys.Count == 1,
                    "Round-trip load preserves saved AppConfig");

                // 4. Corrupt primary quarantine + .bak recovery
                File.WriteAllText(settingsPath, "{broken json!!!");
                AppConfig fromBak = ConfigStore.LoadFromPath(settingsPath, out recovered);
                string[] quarantined = Directory.GetFiles(dir, "settings.corrupt.*.json");
                Check(recovered && quarantined.Length == 1 && fromBak.SearchEngine == "duckduckgo" && File.Exists(settingsPath),
                    "Corrupt settings.json quarantined and recovered from .bak");

                // 5. Partial JSON preserves v1 defaults via [OnDeserializing]
                File.WriteAllText(settingsPath, "{\"HidePrimaryTaskbar\":true}");
                AppConfig partial = ConfigStore.LoadFromPath(settingsPath, out recovered);
                Check(!recovered && partial.HidePrimaryTaskbar && partial.MenuBarEnabled && partial.DockEnabled
                    && partial.RedactTrayTooltips && partial.SearchEngine == "bing",
                    "Partial JSON preserves Safe Mode v1 defaults");

                // 6. Forward-compat SchemaVersion > 1 runs read-only without clobbering
                const string futureJson = "{\"SchemaVersion\":99,\"Language\":\"en-US\"}";
                File.WriteAllText(settingsPath, futureJson);
                AppConfig future = ConfigStore.LoadFromPath(settingsPath, out recovered);
                Check(!recovered && future.SchemaVersion == 99 && future.IsReadOnlySchema,
                    "Forward SchemaVersion > 1 sets IsReadOnlySchema");
                future.SearchEngine = "baidu";
                Check(!ConfigStore.SaveToPath(settingsPath, future) && File.ReadAllText(settingsPath) == futureJson,
                    "Read-only forward schema refuses to overwrite settings.json");

                // 7. SessionJournal save/replace/load/clear
                SessionJournal j1 = new SessionJournal
                {
                    OwnerPid = 4242,
                    OwnerStartTicksUtc = 123456789L,
                    StartedAtUtc = "2026-12-25T05:30:00Z",
                    MutatedAutoHide = true,
                    OriginalTaskbarState = 0,
                    HidPrimaryTaskbar = true,
                    HidSecondaryTaskbars = false
                };
                Check(ConfigStore.SaveSessionJournalToPath(journalPath, j1), "SessionJournal initial save");
                j1.HidSecondaryTaskbars = true;
                Check(ConfigStore.SaveSessionJournalToPath(journalPath, j1), "SessionJournal atomic overwrite");
                SessionJournal jLoaded = ConfigStore.LoadSessionJournalFromPath(journalPath);
                Check(jLoaded != null && jLoaded.OwnerPid == 4242 && jLoaded.MutatedAutoHide
                    && jLoaded.OriginalTaskbarState == 0 && jLoaded.HidSecondaryTaskbars,
                    "SessionJournal round-trip load");
                Check(ConfigStore.ClearSessionJournalAtPath(journalPath) && !File.Exists(journalPath),
                    "SessionJournal cleared cleanly");

                // 8. PurgeUserDataAtDirectory cleans files & removes empty dir
                File.WriteAllText(Path.Combine(dir, "kora-debug.log"), "log");
                File.WriteAllText(Path.Combine(dir, "original-taskbar-state.txt"), "0");
                Check(ConfigStore.PurgeUserDataAtDirectory(dir) && !Directory.Exists(dir),
                    "PurgeUserDataAtDirectory deletes Kora files and empty directory");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        private static void LocalizationStrings()
        {
            string prev = Strings.CurrentLanguage;
            try
            {
                Strings.SetLanguage("zh-CN");
                Check(Strings.CurrentLanguage == "zh-CN" && !Strings.IsEnglish && Strings.T("中文", "English") == "中文",
                    "Strings zh-CN selects Chinese");
                Check(TrayPopupWindow.FormatTrayTooltip("   ") == "托盘图标", "Tray tooltip fallback zh-CN");

                Strings.SetLanguage("en-US");
                Check(Strings.CurrentLanguage == "en-US" && Strings.IsEnglish && Strings.T("中文", "English") == "English",
                    "Strings en-US selects English");
                Check(TrayPopupWindow.FormatTrayTooltip("   ") == "Tray Icon", "Tray tooltip fallback en-US");
                Check(SystemMonitor.FormatBatteryRemainingLocalized(2 * 3600 + 15 * 60) == "2 hr 15 min",
                    "SystemMonitor localized English battery format");

                Strings.SetLanguage("zh_TW");
                Check(Strings.CurrentLanguage == "zh-CN", "Strings normalizes zh_* to zh-CN");
                Strings.SetLanguage("en-GB");
                Check(Strings.CurrentLanguage == "en-US", "Strings normalizes en-* to en-US");
                Strings.SetLanguage("auto");
                Check(Strings.CurrentLanguage == "auto", "Strings supports auto");
                Strings.SetLanguage("unknown-XX");
                Check(Strings.CurrentLanguage == "auto", "Strings normalizes unknown language to auto");
            }
            finally
            {
                Strings.SetLanguage(prev);
            }
        }

        private static void LogRotationAndHelpers()
        {
            string dir = Path.Combine(Path.GetTempPath(), "Kora-log-test-" + Guid.NewGuid().ToString("N"));
            string logPath = Path.Combine(dir, "test.log");
            string bakPath = logPath + ".1";
            try
            {
                Check(Shell.RedactTrayTooltips, "RedactTrayTooltips enabled by default");

                object sync = new object();
                string chunk = new string('X', 50) + "\r\n";
                Shell.AppendLogLineWithRotation(logPath, chunk, sync, 64);
                Check(File.Exists(logPath) && !File.Exists(bakPath), "Log below cap does not rotate");
                Shell.AppendLogLineWithRotation(logPath, chunk, sync, 64);
                Shell.AppendLogLineWithRotation(logPath, chunk, sync, 64);
                Check(File.Exists(logPath) && File.Exists(bakPath), "Log exceeding cap rotates to .1 backup");

                Check(Shell.FormatHotkeyDisplay(Shell.MOD_ALT, Shell.VK_SPACE) == "Alt+Space", "FormatHotkeyDisplay Alt+Space");
                Check(Shell.FormatHotkeyDisplay(Shell.MOD_CONTROL | Shell.MOD_ALT | Shell.MOD_SHIFT, Shell.VK_R) == "Ctrl+Alt+Shift+R",
                    "FormatHotkeyDisplay Ctrl+Alt+Shift+R");
                Check(Shell.FormatHotkeyDisplay(Shell.MOD_WIN | Shell.MOD_SHIFT, 0x7B) == "Shift+Win+F12", "FormatHotkeyDisplay Shift+Win+F12");
                Check(Shell.FormatHotkeyDisplay(Shell.MOD_ALT, 0u) == "", "FormatHotkeyDisplay rejects vk=0");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        private static void TrayIcons()
        {
            var tray = new TrayInterceptor(false);
            byte[] data = new byte[8 + 0x3BC];
            Action<int, int> put = (offset, value) => BitConverter.GetBytes(value).CopyTo(data, offset);
            put(0, 0x34753423);
            put(8, data.Length - 8);
            put(12, Shell.TrayChild.ToInt32());
            put(16, 100);
            put(20, 0x21);
            put(24, 0x401);
            Guid.NewGuid().ToByteArray().CopyTo(data, 8 + 0x3A8);
            GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                Action<int> send = message =>
                {
                    put(4, message);
                    tray.HandleShellTrayData(pin.AddrOfPinnedObject(), data.Length);
                };
                send(0);
                var old = tray.GetSnapshot()[0];
                put(12, Shell.Other.ToInt32());
                put(16, 101);
                send(0);
                var current = tray.GetSnapshot()[0];
                Check(tray.GetSnapshot().Count == 1 && current.UId == 101 && current.HWnd == Shell.Other
                    && current.ProcessId != old.ProcessId, "GUID registration");
                tray.SendTrayClick(old, false);
                Check(Shell.Messages.Count == 0, "Stale click");

                // NIM_SETVERSION without NIF_GUID still locates GUID-registered icon via (hWnd, uID)
                put(20, 0);
                put(8 + 0x320, 4);
                send(4);
                Check(current.Version == 4, "NIM_SETVERSION fallback without NIF_GUID");

                put(20, 0x28);
                put(8 + 0x118, 1);
                put(8 + 0x11C, 1);
                send(1);
                Check(tray.GetSnapshot().Count == 0, "Hidden icon");
                tray.RefreshIfEmpty();
                Check(Shell.Messages.Count == 0, "Hidden icons do not require re-registration");
                tray.SendTrayClick(current, false);
                Check(Shell.Messages.Count == 0, "Hidden click");
                put(8 + 0x118, 0);
                put(8 + 0x11C, 2);
                send(1);
                Check(tray.GetSnapshot().Count == 0, "Ignore unrelated mask");
                put(8 + 0x11C, 1);
                send(1);
                Check(tray.GetSnapshot()[0] == current, "Restore same icon");

                // NIM_DELETE without NIF_GUID removes GUID-registered icon via (hWnd, uID) fallback
                put(20, 0);
                send(2);
                Check(tray.GetSnapshot().Count == 0, "Remove without NIF_GUID");
                tray.RefreshIfEmpty();
                tray.RefreshIfEmpty();
                Check(Shell.Messages.Count == 1, "Empty tray refresh cooldown");
                tray.Dispose();
                Check(Shell.Messages.Count == 1, "Dispose without proxy does not broadcast TaskbarCreated");

                // 64-bit sign-extension safety for negative monitor coords and high uID bits
                Check(TrayInterceptor.PackCoordsWParam(100, -10).ToInt64() == 0xFFF60064L, "PackCoordsWParam zero-extended on negative Y");
                Check(TrayInterceptor.PackV4EventLParam(0x8001u, 0x0202).ToInt64() == 0x80010202L, "PackV4EventLParam zero-extended on high uID");
            }
            finally { pin.Free(); tray.Dispose(); }
        }

        private static void TrayMultiGuidAndClicks()
        {
            var tray = new TrayInterceptor(false);
            byte[] data = new byte[8 + 0x3BC];
            Action<int, int> put = (offset, value) => BitConverter.GetBytes(value).CopyTo(data, offset);
            Action clearPayload = () => Array.Clear(data, 0, data.Length);
            GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                Action<int> send = message =>
                {
                    put(0, 0x34753423);
                    put(4, message);
                    put(8, data.Length - 8);
                    tray.HandleShellTrayData(pin.AddrOfPinnedObject(), data.Length);
                };

                // 1. Two distinct NIF_GUID icons sharing identical (hWnd, uID=0) must coexist
                Guid g1 = Guid.NewGuid();
                Guid g2 = Guid.NewGuid();
                clearPayload();
                put(12, Shell.TrayChild.ToInt32());
                put(16, 0);
                put(20, 0x21); // NIF_GUID | NIF_MESSAGE
                put(24, 0x450);
                g1.ToByteArray().CopyTo(data, 8 + 0x3A8);
                send(0);

                clearPayload();
                put(12, Shell.TrayChild.ToInt32());
                put(16, 0);
                put(20, 0x21);
                put(24, 0x451);
                g2.ToByteArray().CopyTo(data, 8 + 0x3A8);
                send(0);

                List<TrayIconItem> snap = tray.GetSnapshot();
                Check(snap.Count == 2, "Two distinct NIF_GUID icons on same (hWnd, uID=0) coexist");

                // 2. Non-GUID icon followed by NIF_GUID icon on same (hWnd, uID) must NOT collide
                Guid g3 = Guid.NewGuid();
                clearPayload();
                put(12, Shell.Other.ToInt32());
                put(16, 7);
                put(20, 0x01); // NIF_MESSAGE only (no NIF_GUID)
                put(24, 0x460);
                send(0);

                clearPayload();
                put(12, Shell.Other.ToInt32());
                put(16, 7);
                put(20, 0x21); // NIF_GUID | NIF_MESSAGE
                put(24, 0x461);
                g3.ToByteArray().CopyTo(data, 8 + 0x3A8);
                send(0);

                snap = tray.GetSnapshot();
                Check(snap.Count == 4, "Non-GUID and NIF_GUID icons on same (hWnd, uID) coexist without key collision");

                // GUID-only NIM_MODIFY with hWnd=0 must still locate g3 (proving g3 was stored under GUID key)
                clearPayload();
                put(12, 0);
                put(16, 0);
                put(20, 0x28); // NIF_GUID | NIF_STATE
                put(8 + 0x118, 1); // NIS_HIDDEN
                put(8 + 0x11C, 1);
                g3.ToByteArray().CopyTo(data, 8 + 0x3A8);
                send(1);
                Check(tray.GetSnapshot().Count == 3, "GUID-only NIM_MODIFY with hWnd=0 finds GUID icon");

                // Delete g3 by GUID only; non-GUID icon on (Other, 7) must remain
                clearPayload();
                put(12, 0);
                put(20, 0x20);
                g3.ToByteArray().CopyTo(data, 8 + 0x3A8);
                send(2);
                snap = tray.GetSnapshot();
                Check(snap.Count == 3, "Deleting g3 by GUID preserves non-GUID icon on same (hWnd, uID)");

                // 3. Verify V4 left click emits WM_LBUTTONDOWN + WM_LBUTTONUP + NIN_SELECT
                //    and V4 right click emits WM_RBUTTONDOWN + WM_RBUTTONUP + WM_CONTEXTMENU
                TrayIconItem v4Item = null;
                TrayIconItem v3Item = null;
                for (int i = 0; i < snap.Count; i++)
                {
                    if (snap[i].GuidItem == g1) v4Item = snap[i];
                    if (snap[i].HWnd == Shell.Other && snap[i].UId == 7 && snap[i].GuidItem == Guid.Empty) v3Item = snap[i];
                }
                Check(v4Item != null && v3Item != null, "Located V4 and V3 test tray items");

                clearPayload();
                put(12, Shell.TrayChild.ToInt32());
                put(20, 0x20);
                put(8 + 0x320, 4); // NOTIFYICON_VERSION_4
                g1.ToByteArray().CopyTo(data, 8 + 0x3A8);
                send(4);
                Check(v4Item.Version == 4, "V4 version set via NIF_GUID");

                Shell.Messages.Clear();
                Shell.PostedMessages.Clear();
                Check(tray.SendTrayClick(v4Item, false), "V4 left click succeeds");
                Check(Shell.PostedMessages.Count == 3
                    && (Shell.PostedMessages[0].LParam.ToInt64() & 0xFFFF) == 0x0201
                    && (Shell.PostedMessages[1].LParam.ToInt64() & 0xFFFF) == 0x0202
                    && (Shell.PostedMessages[2].LParam.ToInt64() & 0xFFFF) == 0x0400,
                    "V4 left click sends LBUTTONDOWN, LBUTTONUP, NIN_SELECT");

                Shell.Messages.Clear();
                Shell.PostedMessages.Clear();
                Check(tray.SendTrayClick(v4Item, true), "V4 right click succeeds");
                Check(Shell.PostedMessages.Count == 3
                    && (Shell.PostedMessages[0].LParam.ToInt64() & 0xFFFF) == 0x0204
                    && (Shell.PostedMessages[1].LParam.ToInt64() & 0xFFFF) == 0x0205
                    && (Shell.PostedMessages[2].LParam.ToInt64() & 0xFFFF) == 0x007B,
                    "V4 right click sends RBUTTONDOWN, RBUTTONUP, WM_CONTEXTMENU");

                // 4. Verify V3 right click sends WM_RBUTTONDOWN + WM_RBUTTONUP + WM_CONTEXTMENU with uID in wParam
                Shell.Messages.Clear();
                Shell.PostedMessages.Clear();
                Check(tray.SendTrayClick(v3Item, true), "V3 right click succeeds");
                Check(Shell.PostedMessages.Count == 3
                    && Shell.PostedMessages[0].WParam.ToInt64() == 7L
                    && Shell.PostedMessages[0].LParam.ToInt64() == 0x0204L
                    && Shell.PostedMessages[1].LParam.ToInt64() == 0x0205L
                    && Shell.PostedMessages[2].LParam.ToInt64() == 0x007BL,
                    "V3 right click sends RBUTTONDOWN, RBUTTONUP, WM_CONTEXTMENU with uID");

                Shell.Messages.Clear();
                Shell.PostedMessages.Clear();
            }
            finally { pin.Free(); tray.Dispose(); }
        }

        private static void Windows()
        {
            var monitor = new SystemMonitor();
            var taskbar = new TaskbarController(() => false, () => false, delegate { }, () => true);
            Action noop = delegate { };
            var windows = new ReusableWindow[] {
                new DockWindow(noop, noop, noop),
                new MenuBarWindow(monitor, null, noop, noop, taskbar, noop),
                new SpotlightWindow(AppIndexer.BuildBuiltinApps()),
                new ControlCenterWindow(monitor, noop, noop, noop, noop),
                new TrayPopupWindow(null, noop)
            };
            foreach (var window in windows)
            {
                bool closed = false;
                window.Closed += delegate { closed = true; };
                window.ShowActivated = false;
                window.Topmost = false;
                window.Opacity = 0;
                window.Left = window.Top = -10000;
                window.Show();
                window.Close();
                Check(!closed && !window.IsVisible, "Hide " + window.GetType().Name);
                window.MarkDeactivatedForTest(DateTime.UtcNow);
                Check(window.WasJustDeactivated(250), "Deactivation debounce " + window.GetType().Name);
                window.MarkDeactivatedForTest(DateTime.UtcNow.AddSeconds(5));
                Check(!window.WasJustDeactivated(250), "Backward clock jump rejected " + window.GetType().Name);
                window.MarkDeactivatedForTest(DateTime.UtcNow.AddSeconds(-5));
                Check(!window.WasJustDeactivated(250), "Expired deactivation rejected " + window.GetType().Name);
                window.Show();
                Check(window.IsVisible, "Reopen " + window.GetType().Name);
                int closeCount = 0;
                window.Closed += delegate { closeCount++; };
                window.ForceClose();
                window.ForceClose();
                Check(closed && closeCount == 1, "Idempotent ForceClose " + window.GetType().Name);
            }
        }

        private static void TrustUiAndLifecycle()
        {
            // 1. OnboardingWindow instantiation & Safe Mode config commit
            AppConfig cfg = new AppConfig();
            OnboardingWindow onboarding = new OnboardingWindow(cfg, delegate(uint mods, uint vk) { return true; });
            try
            {
                onboarding.ShowActivated = false;
                onboarding.Opacity = 0;
                onboarding.WindowStartupLocation = WindowStartupLocation.Manual;
                onboarding.Left = onboarding.Top = -10000;
                onboarding.Show();
                Check(!cfg.OnboardingCompleted, "Showing OnboardingWindow does not mutate config before confirm");
                onboarding.ApplySelectionToConfig();
                Check(cfg.OnboardingCompleted
                    && !cfg.HidePrimaryTaskbar
                    && !cfg.HideSecondaryTaskbars
                    && !cfg.TrayProxyEnabled
                    && !cfg.AdaptiveColorSampling
                    && cfg.TaskbarHideMethod == AppConfig.MethodUserAutoHideEphemeral,
                    "OnboardingWindow default confirmation commits Safe Mode");
            }
            finally
            {
                onboarding.Close();
            }

            // 2. SettingsWindow ReusableWindow lifecycle + all 4 tabs + crash banner + SemVer/JSON helpers
            AppConfig liveCfg = new AppConfig();
            KoraRuntimeActions actions = new KoraRuntimeActions
            {
                GetConfig = delegate { return liveCfg.Clone(); },
                GetTrustStatus = delegate
                {
                    return new TrustStatusSnapshot
                    {
                        PrimaryTaskbarStatus = "Untouched",
                        SecondaryTaskbarStatus = "Untouched",
                        AppBarStatus = "Reserved",
                        TrayProxyStatus = "Disabled",
                        SpotlightHotkeyStatus = "Alt+Space (Active)",
                        PanicHotkeyStatus = "Ctrl+Alt+Shift+R (Ready)",
                        WatchdogStatus = "Not running",
                        DataDirectory = ConfigStore.GetDataDirectory(),
                        LocalFilesSummary = "settings.json",
                        HasLeftoverCrashJournal = true,
                        CrashJournalSummary = "Recovered test banner",
                        IsTaskbarModifiedByKora = false,
                        IsWindowsAutoHideEnabled = false,
                        AppVersion = "1.1.0"
                    };
                },
                ApplyConfig = delegate(AppConfig updated) { liveCfg = updated.Clone(); },
                RestoreWindowsDefaultsNow = delegate { return true; },
                TestHotkeyAvailable = delegate(uint m, uint v) { return true; }
            };

            SettingsWindow settings = new SettingsWindow(actions);
            bool settingsClosed = false;
            int settingsCloseCount = 0;
            settings.Closed += delegate { settingsClosed = true; settingsCloseCount++; };
            try
            {
                settings.ShowActivated = false;
                settings.Opacity = 0;
                settings.Left = settings.Top = -10000;
                settings.Show();
                settings.Close();
                Check(!settingsClosed && !settings.IsVisible, "SettingsWindow inherits ReusableWindow Hide-on-Close");
                for (int tab = 0; tab < 4; tab++)
                {
                    settings.ShowOnTab(tab);
                    settings.Left = settings.Top = -10000;
                    Check(settings.IsVisible, "SettingsWindow ShowOnTab(" + tab + ")");
                }
                settings.ReloadLanguage();
            }
            finally
            {
                settings.ForceClose();
                settings.ForceClose();
            }
            Check(settingsClosed && settingsCloseCount == 1, "SettingsWindow idempotent ForceClose");

            // SemVer & GitHub Release JSON parser checks
            string tag, url;
            Check(SettingsWindow.TryParseLatestReleaseJson(
                "{\"tag_name\":\"v1.2.0\",\"html_url\":\"https://github.com/kcccn/Kora/releases/tag/v1.2.0\"}",
                out tag, out url) && tag == "v1.2.0" && url == "https://github.com/kcccn/Kora/releases/tag/v1.2.0",
                "TryParseLatestReleaseJson parses valid Kora release");
            Check(SettingsWindow.TryParseLatestReleaseJson(
                "{\"tag_name\":\"v1.2.0\",\"html_url\":\"https://evil.example/payload\"}",
                out tag, out url) && url == "https://github.com/kcccn/Kora/releases",
                "TryParseLatestReleaseJson rejects non-Kora release URLs");
            Check(SettingsWindow.CompareSemVer("v1.2.0", "1.1.0") > 0, "SemVer 1.2.0 > 1.1.0");
            Check(SettingsWindow.CompareSemVer("v1.1.0", "1.1.0") == 0, "SemVer 1.1.0 == 1.1.0");
            Check(SettingsWindow.CompareSemVer("v1.0.9", "1.1.0") < 0, "SemVer 1.0.9 < 1.1.0");
            Check(SettingsWindow.CompareSemVer("v1.1.0-rc1", "1.1.0") == 0, "SemVer ignores prerelease suffix");

            // 3. TrayPopupWindow Safe Mode (proxy OFF) never broadcasts TaskbarCreated
            Shell.Messages.Clear();
            TrayInterceptor inactiveTray = new TrayInterceptor(false);
            TrayPopupWindow safePopup = new TrayPopupWindow(inactiveTray, delegate { }, delegate { }, delegate { return false; });
            try
            {
                safePopup.ShowActivated = false;
                safePopup.Opacity = 0;
                safePopup.ShowAtTopRight(1600, 30);
                Check(Shell.Messages.Count == 0, "TrayPopupWindow in Safe Mode does not broadcast TaskbarCreated");
            }
            finally
            {
                safePopup.ForceClose();
                inactiveTray.Dispose();
            }
        }

        private static void DockBounds()
        {
            var dock = new Shell.RECT { left = 600, top = 990, right = 1320, bottom = 1066 };
            Func<int, int, int, int, bool> overlaps = (x, y, r, b) => Shell.OverlapsDock(
                new Shell.RECT { left = x, top = y, right = r, bottom = b }, dock);
            Check(overlaps(0, 0, 1920, 1080), "Primary monitor");
            Check(!overlaps(1912, -8, 3848, 1088) && !overlaps(-1928, -8, 8, 1088), "Secondary monitor");
            Check(!overlaps(0, 0, 600, 1070) && !overlaps(900, 0, 1400, 990), "Touching edges");
            Check(overlaps(900, 0, 1400, 991), "One pixel overlap");
        }

        private static void DockPhysicsAndLayout()
        {
            // Cos^2 magnification curve
            Check(Math.Abs(DockWindow.ComputeMagnificationScale(0.0, 110.0, 1.52) - 1.52) < 0.0001, "Magnification peak at dx=0");
            Check(Math.Abs(DockWindow.ComputeMagnificationScale(110.0, 110.0, 1.52) - 1.0) < 0.0001, "Magnification settles to 1.0 at spreadRadius");
            Check(Math.Abs(DockWindow.ComputeMagnificationScale(200.0, 110.0, 1.52) - 1.0) < 0.0001, "Magnification 1.0 beyond spreadRadius");
            Check(Math.Abs(DockWindow.ComputeMagnificationScale(-40.0, 110.0, 1.52) - DockWindow.ComputeMagnificationScale(40.0, 110.0, 1.52)) < 0.0001,
                "Magnification symmetric");
            Check(DockWindow.ComputeMagnificationScale(20.0, 110.0, 1.52) > DockWindow.ComputeMagnificationScale(60.0, 110.0, 1.52),
                "Magnification monotonic decay");
            Check(DockWindow.ComputeMagnificationScale(0.0, 0.0, 1.52) == 1.0, "Magnification safe on zero spreadRadius");

            // 2-hop parabolic launch bounce
            Check(DockWindow.ComputeBounceOffsetY(0.0, 0.82, 16.0) == 0.0, "Bounce starts at 0");
            Check(DockWindow.ComputeBounceOffsetY(0.82, 0.82, 16.0) == 0.0, "Bounce ends at 0");
            double firstPeak = DockWindow.ComputeBounceOffsetY(0.82 * 0.28, 0.82, 16.0);
            double hopSplit = DockWindow.ComputeBounceOffsetY(0.82 * 0.56, 0.82, 16.0);
            double secondPeak = DockWindow.ComputeBounceOffsetY(0.82 * 0.78, 0.82, 16.0);
            Check(Math.Abs(firstPeak - (-16.0)) < 0.01, "First bounce peak reaches -maxHeight");
            Check(Math.Abs(hopSplit) < 0.01, "Bounce touches baseline between hops");
            Check(secondPeak < -6.5 && secondPeak > firstPeak, "Second bounce hop is smaller upward arc");

            // Critically damped spring: monotonic convergence with zero overshoot
            double pos = 104.0, vel = 0.0;
            for (int step = 0; step < 80; step++)
            {
                double prev = pos;
                DockWindow.StepCriticallyDampedSpring(ref pos, ref vel, 0.0, 22.0, 0.016);
                Check(pos <= prev + 1e-9 && pos >= -1e-6, "Spring slides up monotonically without overshoot");
            }
            Check(Math.Abs(pos) < 0.05 && Math.Abs(vel) < 0.5, "Spring settles cleanly at target");

            // Adaptive Dock layout metrics on wide vs narrow/high-DPI screens
            double wideIcon, wideWin;
            DockWindow.ComputeDockLayoutMetrics(1920.0, 12, 2, out wideIcon, out wideWin);
            Check(wideIcon == 46.0 && wideWin <= 1904.0, "Wide screen keeps full 46px icons");

            double narrowIcon, narrowWin;
            DockWindow.ComputeDockLayoutMetrics(1024.0, 18, 2, out narrowIcon, out narrowWin);
            Check(narrowIcon >= 30.0 && narrowIcon < 46.0 && narrowWin <= 1008.0, "Narrow high-DPI screen scales icons cleanly without clipping");

            // Tooltip clamping and pointer arrow alignment
            double left, top, arrow;
            DockWindow.ComputeTooltipPosition(500.0, 70.0, 1000.0, 80.0, 30.0, 10.0, out left, out top, out arrow);
            Check(Math.Abs(left - 460.0) < 0.01 && Math.Abs(top - 32.0) < 0.01 && Math.Abs(arrow - 35.0) < 0.01,
                "Tooltip centered cleanly in middle of canvas");

            DockWindow.ComputeTooltipPosition(20.0, 12.0, 1000.0, 120.0, 30.0, 10.0, out left, out top, out arrow);
            Check(left >= 4.0 && top >= 2.0 && arrow >= 10.0 && arrow <= 100.0, "Tooltip clamps cleanly at left/top edges");

            DockWindow.ComputeTooltipPosition(985.0, 70.0, 1000.0, 120.0, 30.0, 10.0, out left, out top, out arrow);
            Check(left <= 1000.0 - 120.0 - 4.0 + 0.01 && arrow >= 10.0 && arrow <= 100.0, "Tooltip clamps cleanly at right edge");
        }

        private static void AdaptiveTopBarBounds()
        {
            Func<int, int, int, int, bool, bool> adapt = (l, t, r, b, zoomed) =>
                Shell.ShouldAdaptTopBar(new Shell.RECT { left = l, top = t, right = r, bottom = b }, zoomed, 38, 1920, 1080);

            Check(adapt(0, 38, 1920, 1080, true), "Maximized on primary below MenuBar");
            Check(adapt(-8, 0, 1928, 1088, true), "Fullscreen / borderless on primary");
            Check(!adapt(1920, 0, 3840, 1080, true), "Maximized on right monitor");
            Check(!adapt(1912, -8, 3848, 1088, true), "Maximized on right monitor with 8px frame bleed");
            Check(!adapt(-1920, 0, 0, 1080, true), "Maximized on left monitor");
            Check(!adapt(-1928, -8, 8, 1088, true), "Maximized on left monitor with 8px frame bleed");
            Check(!adapt(0, -1080, 1920, 0, true), "Maximized on top stacked monitor");
            Check(!adapt(0, 1080, 1920, 2160, true), "Maximized on bottom stacked monitor");
            Check(!adapt(200, 120, 1400, 900, false), "Normal floating window");
            Check(!adapt(0, 400, 1920, 1080, false), "Bottom-half snapped window");
        }

        private static void MenuBarAndPopovers()
        {
            // Adaptive foreground luminance hysteresis
            Check(!MenuBarWindow.ShouldUseLightForegroundTheme(20, 22, 28, false), "Dark bar uses light foreground");
            Check(MenuBarWindow.ShouldUseLightForegroundTheme(245, 245, 248, false), "Bright bar switches to dark foreground");
            Check(!MenuBarWindow.ShouldUseLightForegroundTheme(145, 145, 145, false), "Hysteresis holds dark theme in mid-gray band");
            Check(MenuBarWindow.ShouldUseLightForegroundTheme(145, 145, 145, true), "Hysteresis holds light theme in mid-gray band");
            Check(!MenuBarWindow.ShouldUseLightForegroundTheme(130, 130, 130, true), "Light theme drops back below lower threshold");

            // MenuBar clock formatting
            DateTime sample = new DateTime(2026, 6, 15, 9, 5, 0);
            string zhClock = MenuBarWindow.FormatMenuBarClock(sample, CultureInfo.GetCultureInfo("zh-CN"));
            string enClock = MenuBarWindow.FormatMenuBarClock(sample, CultureInfo.GetCultureInfo("en-US"));
            Check(zhClock.IndexOf("6月15日", StringComparison.Ordinal) >= 0 && zhClock.IndexOf("09:05", StringComparison.Ordinal) >= 0, "zh-CN clock format");
            Check(enClock.IndexOf("Jun 15", StringComparison.Ordinal) >= 0 && enClock.IndexOf("09:05", StringComparison.Ordinal) >= 0, "en-US clock format");

            // ControlCenter positioning & capsule volume scrubber
            Point ccPos = ControlCenterWindow.ComputeTopRightPosition(1920, 1080, 298, 360, 30);
            Check(Math.Abs(ccPos.X - (1920 - 298 - 4)) < 0.01 && Math.Abs(ccPos.Y - 34) < 0.01, "ControlCenter top-right anchor");
            Point ccClamped = ControlCenterWindow.ComputeTopRightPosition(300, 320, 298, 300, 30);
            Check(ccClamped.X >= 4.0 && ccClamped.Y >= 32.0, "ControlCenter clamps on tiny screen");

            Check(ControlCenterWindow.ComputeCapsuleFillWidth(220, 0, 22.5) == 0.0, "Capsule fill 0 at 0%");
            Check(Math.Abs(ControlCenterWindow.ComputeCapsuleFillWidth(220, 100, 22.5) - 220.0) < 0.01, "Capsule fill full at 100%");
            double fill1 = ControlCenterWindow.ComputeCapsuleFillWidth(220, 1, 22.5);
            double fill50 = ControlCenterWindow.ComputeCapsuleFillWidth(220, 50, 22.5);
            Check(fill1 > 22.5 && fill50 > fill1 && fill50 < 220.0, "Capsule fill reserves thumb clearance and grows monotonically");
            Check(Math.Abs(ControlCenterWindow.ComputeCapsuleFillWidth(20, 50, 22.5) - 10.0) < 0.01, "Capsule fill safe on narrow track");

            // TrayPopup anchor & tooltip formatting
            Point tpMid = TrayPopupWindow.ComputeAnchoredPosition(1920, 1080, 180, 140, 1500, 30);
            Check(Math.Abs(tpMid.X - 1410.0) < 0.01 && Math.Abs(tpMid.Y - 34.0) < 0.01, "TrayPopup centers on anchor");
            Point tpRight = TrayPopupWindow.ComputeAnchoredPosition(1920, 1080, 180, 140, 1900, 30);
            Check(Math.Abs(tpRight.X - (1920 - 180 - 6)) < 0.01, "TrayPopup clamps right edge");
            Point tpLeft = TrayPopupWindow.ComputeAnchoredPosition(1920, 1080, 180, 140, 20, 30);
            Check(Math.Abs(tpLeft.X - 6.0) < 0.01, "TrayPopup clamps left edge");
            string prevLang = Strings.CurrentLanguage;
            try
            {
                Strings.SetLanguage("zh-CN");
                Check(TrayPopupWindow.FormatTrayTooltip("   ") == "托盘图标", "Blank tray tooltip fallback");
            }
            finally { Strings.SetLanguage(prevLang); }
            string longTip = new string('A', 200);
            string formattedTip = TrayPopupWindow.FormatTrayTooltip(longTip);
            Check(formattedTip.Length == 140 && formattedTip.EndsWith("…"), "Long tray tooltip truncated to 140 chars");
        }

        private static void SystemControlsAndMonitor()
        {
            Check(SystemControls.IsVirtualOrNonPrimaryAdapter(NetworkInterfaceType.Loopback, "Loopback", "Loopback"), "Loopback filtered");
            Check(SystemControls.IsVirtualOrNonPrimaryAdapter(NetworkInterfaceType.Tunnel, "Tunnel", "Teredo"), "Tunnel filtered");
            Check(SystemControls.IsVirtualOrNonPrimaryAdapter(NetworkInterfaceType.Ethernet, "vEthernet (WSL)", "Hyper-V Virtual Ethernet Adapter"), "WSL/Hyper-V filtered");
            Check(SystemControls.IsVirtualOrNonPrimaryAdapter(NetworkInterfaceType.Ethernet, "Clash", "Wintun Userspace Tunnel"), "Wintun filtered");
            Check(SystemControls.IsVirtualOrNonPrimaryAdapter(NetworkInterfaceType.Ethernet, "Tailscale", "Tailscale Tunnel"), "Tailscale filtered");
            Check(!SystemControls.IsVirtualOrNonPrimaryAdapter(NetworkInterfaceType.Wireless80211, "WLAN", "Intel(R) Wi-Fi 6E AX211 160MHz"), "Real Wi-Fi accepted");
            Check(!SystemControls.IsVirtualOrNonPrimaryAdapter(NetworkInterfaceType.Ethernet, "以太网", "Realtek PCIe GbE Family Controller"), "Real Ethernet accepted");

            Check(SystemMonitor.FormatBatteryRemaining(-1) == null, "Negative battery remaining -> null");
            Check(SystemMonitor.FormatBatteryRemaining(0) == null, "Zero battery remaining -> null");
            Check(SystemMonitor.FormatBatteryRemaining(int.MaxValue) == null, "int.MaxValue battery remaining -> null without overflow");
            Check(SystemMonitor.FormatBatteryRemaining(20) == "< 1 分钟", "Sub-minute battery remaining");
            Check(SystemMonitor.FormatBatteryRemaining(45 * 60) == "45 分钟", "Minutes-only battery remaining");
            Check(SystemMonitor.FormatBatteryRemaining(2 * 3600) == "2 小时", "Exact-hour battery remaining");
            Check(SystemMonitor.FormatBatteryRemaining(2 * 3600 + 15 * 60) == "2 小时 15 分钟", "Hours+minutes battery remaining");
        }

        private static void FriendlyAppNamesAndTrim()
        {
            Check(Shell.MapFriendlyAppName("ChatGPT", null, null) == "ChatGPT", "Friendly ChatGPT");
            Check(Shell.MapFriendlyAppName("Notion", null, null) == "Notion", "Friendly Notion");
            Check(Shell.MapFriendlyAppName("Feishu", null, null) == "Feishu", "Friendly Feishu");
            Check(Shell.MapFriendlyAppName("Lark", null, null) == "Feishu", "Friendly Lark -> Feishu");
            Check(Shell.MapFriendlyAppName("QQScLauncher", null, null) == "QQ", "Friendly QQ");
            Check(Shell.MapFriendlyAppName("Obsidian", null, null) == "Obsidian", "Friendly Obsidian");
            Check(Shell.MapFriendlyAppName("steamwebhelper", null, null) == "Steam", "Friendly Steam");
            Check(Shell.MapFriendlyAppName("firefox", null, null) == "Firefox", "Friendly Firefox");
            Check(Shell.MapFriendlyAppName("ApplicationFrameHost", "设置", "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel") == "Settings",
                "Friendly UWP Settings via AUMID");
            Check(Shell.MapFriendlyAppName("ApplicationFrameHost", "Photo.png - Custom UWP App", null) == "Custom UWP App",
                "Unmapped UWP strips document title prefix");

            // ComputeTrimmedSquareBounds: stranded 32x32 inside 64x64 gets centered square crop
            byte[] stranded = new byte[64 * 64 * 4];
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    stranded[(y * 64 + x) * 4 + 3] = 255;
                }
            }
            Int32Rect trim = Shell.ComputeTrimmedSquareBounds(stranded, 64, 64);
            Check(!trim.IsEmpty && trim.Width == trim.Height && trim.Width < 64
                && trim.X >= 0 && trim.Y >= 0 && trim.X + trim.Width <= 64 && trim.Y + trim.Height <= 64,
                "Stranded 32x32 in 64x64 trimmed safely in-bounds");

            // Normal full-size icon (48x48 inside 64x64 = 75% > 55%) is NOT trimmed
            byte[] fullIcon = new byte[64 * 64 * 4];
            for (int y = 8; y < 56; y++)
            {
                for (int x = 8; x < 56; x++)
                {
                    fullIcon[(y * 64 + x) * 4 + 3] = 255;
                }
            }
            Check(Shell.ComputeTrimmedSquareBounds(fullIcon, 64, 64).IsEmpty, "Normal icon not trimmed");
            Check(Shell.ComputeTrimmedSquareBounds(new byte[32 * 32 * 4], 32, 32).IsEmpty, "Small 32x32 canvas not trimmed");

            // ResolveDockDisplayName: consistent macOS friendly names for recognized apps + title fallback for unrecognized
            Check(Shell.ResolveDockDisplayName("WindowsTerminal", null, @"C:\Windows\System32\cmd.exe", null, false) == "Terminal",
                "Dock display name maps WindowsTerminal");
            Check(Shell.ResolveDockDisplayName("pwsh", null, @"C:\Program Files\PowerShell\7\pwsh.exe", null, false) == "PowerShell",
                "Dock display name maps pwsh");
            Check(Shell.ResolveDockDisplayName("Discord", null, "#general | Kora Server", null, false) == "Discord",
                "Dock display name maps Discord");
            Check(Shell.ResolveDockDisplayName("ApplicationFrameHost", "CalculatorApp", "计算器", null, true) == "Calculator",
                "Dock display name maps UWP child CalculatorApp");
            Check(Shell.ResolveDockDisplayName("ApplicationFrameHost", null, "Microsoft Store", "Microsoft.WindowsStore_8wekyb3d8bbwe!App", true) == "Microsoft Store",
                "Dock display name maps UWP AUMID Store");
            Check(Shell.ResolveDockDisplayName("CustomEditor", null, "notes.txt - CustomEditor", null, false) == "CustomEditor",
                "Dock display name strips document prefix on unrecognized Win32 app");
            string clamped = Shell.ResolveDockDisplayName("UnknownTool", null, "Very Long Unrecognized Application Title Beyond Twenty Four", null, false);
            Check(clamped.Length == 25 && clamped.EndsWith("…"), "Dock display name clamps long unrecognized titles");
        }

        private static void Round4CrossModuleContracts()
        {
            // 1. RegisterTopAppBar(forceTopmost) Z-order behavior
            Shell.LastWindowPosAfter = IntPtr.Zero;
            Shell.LastWindowPosFlags = 0;
            Check(Shell.RegisterTopAppBar(Shell.Other, 30, 0x8001, true), "RegisterTopAppBar(forceTopmost=true) succeeds");
            Check(Shell.LastWindowPosAfter == Shell.HWND_TOPMOST && (Shell.LastWindowPosFlags & Shell.SWP_NOZORDER) == 0,
                "RegisterTopAppBar(true) asserts HWND_TOPMOST");

            Shell.LastWindowPosAfter = IntPtr.Zero;
            Shell.LastWindowPosFlags = 0;
            Check(Shell.RegisterTopAppBar(Shell.Other, 30, 0x8001, false), "RegisterTopAppBar(forceTopmost=false) succeeds");
            Check(Shell.LastWindowPosAfter != Shell.HWND_TOPMOST && (Shell.LastWindowPosFlags & Shell.SWP_NOZORDER) != 0,
                "RegisterTopAppBar(false) preserves non-topmost Z-order during fullscreen");

            // 2. TrayInterceptor.PrepareForegroundForClick validation (valid vs hidden vs stale vs disposed)
            var tray = new TrayInterceptor(false);
            byte[] data = new byte[8 + 0x3BC];
            Action<int, int> put = (offset, value) => BitConverter.GetBytes(value).CopyTo(data, offset);
            GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                Action<int> send = message =>
                {
                    put(0, 0x34753423);
                    put(4, message);
                    put(8, data.Length - 8);
                    tray.HandleShellTrayData(pin.AddrOfPinnedObject(), data.Length);
                };

                put(12, Shell.Other.ToInt32());
                put(16, 42);
                put(20, 0x01); // NIF_MESSAGE
                put(24, 0x470);
                send(0);

                TrayIconItem active = tray.GetSnapshot()[0];
                Shell.AllowedForegroundPids.Clear();
                Shell.LastSetForegroundWindow = IntPtr.Zero;
                tray.PrepareForegroundForClick(active);
                Check(Shell.AllowedForegroundPids.Count == 1 && Shell.AllowedForegroundPids[0] == (int)active.ProcessId
                    && Shell.LastSetForegroundWindow == Shell.Other,
                    "PrepareForegroundForClick grants foreground to valid tray item");

                // Hidden item must not receive foreground handoff
                put(20, 0x08); // NIF_STATE
                put(8 + 0x118, 1); // NIS_HIDDEN
                put(8 + 0x11C, 1);
                send(1);
                Shell.AllowedForegroundPids.Clear();
                Shell.LastSetForegroundWindow = IntPtr.Zero;
                tray.PrepareForegroundForClick(active);
                Check(Shell.AllowedForegroundPids.Count == 0 && Shell.LastSetForegroundWindow == IntPtr.Zero,
                    "PrepareForegroundForClick skips hidden tray item");

                // Unhide then delete -> stale reference skipped
                put(8 + 0x118, 0);
                send(1);
                put(20, 0);
                send(2);
                Shell.AllowedForegroundPids.Clear();
                Shell.LastSetForegroundWindow = IntPtr.Zero;
                tray.PrepareForegroundForClick(active);
                Check(Shell.AllowedForegroundPids.Count == 0 && Shell.LastSetForegroundWindow == IntPtr.Zero,
                    "PrepareForegroundForClick skips deleted/stale tray item");

                // Re-add then dispose -> disposed interceptor skipped
                put(20, 0x01);
                put(24, 0x470);
                send(0);
                TrayIconItem beforeDispose = tray.GetSnapshot()[0];
                tray.Dispose();
                Shell.AllowedForegroundPids.Clear();
                Shell.LastSetForegroundWindow = IntPtr.Zero;
                tray.PrepareForegroundForClick(beforeDispose);
                Check(Shell.AllowedForegroundPids.Count == 0 && Shell.LastSetForegroundWindow == IntPtr.Zero,
                    "PrepareForegroundForClick skips when TrayInterceptor disposed");
            }
            finally { pin.Free(); tray.Dispose(); }

            // 3. DockWindow.SetFullscreenSuppressed + MenuBarWindow 7-arg fullscreen callback
            Action noop = delegate { };
            DockWindow dock = new DockWindow(noop, noop, noop);
            try
            {
                dock.ShowActivated = false;
                dock.Opacity = 0;
                dock.Left = dock.Top = -10000;
                dock.Show();

                Shell.LastWindowPosAfter = IntPtr.Zero;
                dock.SetFullscreenSuppressed(true);
                Check(dock.IsFullscreenSuppressed && !dock.Topmost && Shell.LastWindowPosAfter == Shell.HWND_BOTTOM,
                    "DockWindow.SetFullscreenSuppressed(true) drops Topmost and sends HWND_BOTTOM");

                Shell.LastWindowPosAfter = IntPtr.Zero;
                dock.SetFullscreenSuppressed(false);
                Check(!dock.IsFullscreenSuppressed && dock.Topmost && Shell.LastWindowPosAfter == Shell.HWND_TOPMOST,
                    "DockWindow.SetFullscreenSuppressed(false) restores Topmost and HWND_TOPMOST");
            }
            finally { dock.ForceClose(); }

            int fsFalseCalls = 0;
            var monitor = new SystemMonitor();
            var taskbar = new TaskbarController(() => false, () => false, delegate { }, () => true);
            MenuBarWindow mb = new MenuBarWindow(monitor, null, noop, noop, taskbar, noop, delegate(bool entering)
            {
                if (!entering) fsFalseCalls++;
            });
            try
            {
                mb.ShowActivated = false;
                mb.Opacity = 0;
                mb.Show();
                mb.Hide();
                Check(fsFalseCalls >= 1, "MenuBarWindow 7-arg ctor resets fullscreen callback on Hide");
            }
            finally { mb.ForceClose(); }

            // 4. SpotlightWindow.ComputeCenteredLayout DPI & compact screen clamping
            double maxH;
            Rect wide = SpotlightWindow.ComputeCenteredLayout(new Rect(0, 0, 1920, 1080), out maxH);
            Check(Math.Abs(wide.Width - 688.0) < 0.01 && Math.Abs(wide.Left - 616.0) < 0.01
                && Math.Abs(wide.Top - (1080.0 * 0.16)) < 0.01 && Math.Abs(maxH - 430.0) < 0.01,
                "Spotlight centered layout on 1920x1080 DIP");

            Rect compact = SpotlightWindow.ComputeCenteredLayout(new Rect(0, 0, 1024, 600), out maxH);
            Check(compact.Left >= 8.0 && compact.Left + compact.Width <= 1016.0
                && compact.Top >= 36.0 && maxH >= 160.0 && maxH <= 430.0,
                "Spotlight centered layout clamps cleanly on 1024x600 high-DPI screen");

            Rect narrow = SpotlightWindow.ComputeCenteredLayout(new Rect(0, 0, 500, 500), out maxH);
            Check(Math.Abs(narrow.Width - 484.0) < 0.01 && Math.Abs(narrow.Left - 8.0) < 0.01
                && narrow.Top >= 36.0 && maxH >= 160.0,
                "Spotlight centered layout clamps cleanly on narrow 500x500 screen");

            // 5. Default Dock items include ShellParsingName for Settings & Trash
            List<AppEntry> defaults = AppIndexer.GetDefaultDockItems(noop);
            AppEntry settingsItem = null, trashItem = null;
            for (int i = 0; i < defaults.Count; i++)
            {
                if (defaults[i].ProcessName == "SystemSettings") settingsItem = defaults[i];
                if (defaults[i].ProcessName == "__trash__") trashItem = defaults[i];
            }
            Check(settingsItem != null && !string.IsNullOrEmpty(settingsItem.ShellParsingName)
                && settingsItem.ShellParsingName.IndexOf("immersivecontrolpanel", StringComparison.OrdinalIgnoreCase) >= 0,
                "Default Dock Settings item has ShellParsingName for 64px native icon");
            Check(trashItem != null && string.Equals(trashItem.ShellParsingName, "shell:RecycleBinFolder", StringComparison.OrdinalIgnoreCase),
                "Default Dock Trash item has ShellParsingName for 64px native icon");
        }

        private static void SpotlightScoring()
        {
            Check(SpotlightWindow.ExtractInitials("Visual Studio Code") == "vsc", "Initials VSC");
            Check(SpotlightWindow.ExtractInitials("PowerShell") == "ps", "CamelCase initials PS");
            Check(SpotlightWindow.ExtractInitials("Valeton USB Audio Device Control Panel") == "vuadcp", "ALL-CAPS USB not split");
            Check(SpotlightWindow.MatchInitialsIndex("Visual Studio Code", "vsc") == 0, "Contiguous VSC match");
            Check(SpotlightWindow.MatchInitialsIndex("NVIDIA GeForce Experience", "gfe") == 1, "Substring initials GFE");
            Check(SpotlightWindow.MatchInitialsIndex("Valeton USB Audio Device Control Panel", "vsc") == -1, "No noisy skip-word VSC match");

            AppEntry vsc = new AppEntry { Name = "Visual Studio Code", ProcessName = "Code", Keywords = "vscode code editor" };
            AppEntry noise = new AppEntry { Name = "Valeton USB Audio Device Control Panel", ProcessName = "Valeton", Keywords = "" };
            AppEntry wemeet = new AppEntry { Name = "腾讯会议", ProcessName = "wemeetapp", Keywords = "wemeet meeting tencent huiyi" };
            Check(SpotlightWindow.ScoreAppMatch(vsc, "vsc") > 0, "Score VSC matches");
            Check(SpotlightWindow.ScoreAppMatch(noise, "vsc") == 0, "Score noise rejected");
            Check(SpotlightWindow.ScoreAppMatch(vsc, "   ") == 0, "Whitespace-only query returns 0");
            Check(SpotlightWindow.ScoreAppMatch(wemeet, "meet") == 74, "Word-start keyword beats earlier mid-word match");
            Check(SpotlightWindow.ScoreAppMatch(vsc, "Visual Studio Code") > SpotlightWindow.ScoreAppMatch(vsc, "code"), "Exact name beats exact process");
            Check(SpotlightWindow.ScoreAppMatch(vsc, "code") > SpotlightWindow.ScoreAppMatch(vsc, "Visual"), "Exact process beats name prefix");
            Check(SpotlightWindow.ScoreAppMatch(vsc, "Visual") > SpotlightWindow.ScoreAppMatch(vsc, "Studio"), "Prefix beats word-start");
            Check(SpotlightWindow.ScoreAppMatch(vsc, "Studio") > SpotlightWindow.ScoreAppMatch(vsc, "vsc"), "Word-start beats initials");

            // Spaced compact keyword and multi-token AND scoring
            AppEntry wechat = new AppEntry { Name = "微信", ProcessName = "Weixin", Keywords = "wechat weixin wx 微信 聊天" };
            Check(SpotlightWindow.ScoreAppMatch(vsc, "vs code") >= 70, "Spaced compact keyword 'vs code' matches vscode");
            Check(SpotlightWindow.ScoreAppMatch(wechat, "we chat") >= 70, "Spaced compact keyword 'we chat' matches wechat");
            Check(SpotlightWindow.ScoreAppMatch(vsc, "visual code") >= 68, "Multi-token AND 'visual code' matches");
            Check(SpotlightWindow.ScoreAppMatch(wemeet, "tencent meet") >= 68, "Multi-token AND 'tencent meet' matches");
            Check(SpotlightWindow.ScoreAppMatch(vsc, "visual photoshop") == 0, "Unmatched multi-token rejected");
        }

        private static void SpotlightMruAndRanking()
        {
            AppEntry exactCode = new AppEntry { Name = "Code", Path = @"C:\Apps\Code\app.exe", ProcessName = "app" };
            AppEntry vsc = new AppEntry { Name = "Visual Studio Code", Path = @"C:\Apps\VSCode\Code.exe", ProcessName = "Code", Keywords = "vscode editor" };
            AppEntry notion = new AppEntry { Name = "Notion", Path = @"C:\Apps\Notion\Notion.exe", ProcessName = "Notion", Keywords = "notes" };
            AppEntry note = new AppEntry { Name = "Notepad", Path = @"C:\Windows\System32\notepad.exe", ProcessName = "Notepad", Keywords = "notes" };

            List<AppEntry> apps = new List<AppEntry> { exactCode, vsc, notion, note };
            SpotlightWindow win = new SpotlightWindow(apps);
            try
            {
                // Empty query before any launches returns default order
                List<AppEntry> empty0 = win.BuildRankedResultsForQuery("");
                Check(empty0.Count == 4 && empty0[0] == exactCode, "Initial empty query preserves default order");

                // Launch Notion, then VS Code repeatedly -> MRU pushes most recent first on empty query
                win.RecordLaunch(notion);
                for (int i = 0; i < 6; i++) win.RecordLaunch(vsc);

                Check(win.GetMruBoost(vsc) == 9, "MRU boost caps at +9");
                List<AppEntry> empty1 = win.BuildRankedResultsForQuery("");
                Check(empty1[0] == vsc && empty1[1] == notion, "Empty query puts most recently launched apps first");

                // Exact app name match (100) must strictly stay #1 over exact process match (95) + max MRU (+9 capped to 99)
                Check(win.ComputeEffectiveScore(exactCode, "code") == 100
                    && win.ComputeEffectiveScore(vsc, "code") == 99,
                    "MRU cap prevents process match (95) from overriding exact app name (100)");
                List<AppEntry> codeResults = win.BuildRankedResultsForQuery("code");
                Check(codeResults[0] == exactCode && codeResults[1] == vsc, "Exact name stays #1 in ranked results");

                // MRU still elevates frequent app when base scores tie ("notes" -> both Notion & Notepad score 74)
                List<AppEntry> notesResults = win.BuildRankedResultsForQuery("notes");
                Check(notesResults[0] == notion, "MRU boosts recently used app on tied search score");

                // Verify NO inline math calculator is injected for arithmetic expressions
                List<AppEntry> mathResults = win.BuildRankedResultsForQuery("2+2");
                string expectedWebPrefix = Strings.T("搜索网页: ", "Search Web: ");
                Check(mathResults.Count == 1 && mathResults[0].IsSpecial && mathResults[0].Name.StartsWith(expectedWebPrefix),
                    "No inline math calculator in Spotlight");

                // Verify AppEntry.GetIconState acquire ordering
                AppEntry iconEntry = new AppEntry { Name = "Test" };
                ImageSource obsIcon;
                Check(!iconEntry.GetIconState(out obsIcon) && obsIcon == null, "Initial AppEntry.GetIconState is unattempted/null");
                iconEntry.IconAttempted = true;
                Check(iconEntry.GetIconState(out obsIcon) && obsIcon == null, "Attempted AppEntry.GetIconState reflects attempted=true");
            }
            finally
            {
                win.ForceClose();
            }
        }

        private static void SpotlightP0Features()
        {
            // 1. BuildWebSearchUrl for all 4 engines + fallback + escaping
            Check(SpotlightWindow.BuildWebSearchUrl("bing", "kora shell") == "https://www.bing.com/search?q=kora%20shell", "Bing search URL");
            Check(SpotlightWindow.BuildWebSearchUrl("google", "c# & wpf") == "https://www.google.com/search?q=c%23%20%26%20wpf", "Google search URL");
            Check(SpotlightWindow.BuildWebSearchUrl("duckduckgo", "privacy") == "https://duckduckgo.com/?q=privacy", "DuckDuckGo search URL");
            Check(SpotlightWindow.BuildWebSearchUrl("baidu", "桌面") == "https://www.baidu.com/s?wd=%E6%A1%8C%E9%9D%A2", "Baidu search URL");
            Check(SpotlightWindow.BuildWebSearchUrl("unknown", "test") == "https://www.bing.com/search?q=test", "Unknown engine defaults to Bing");

            // 2. Direct URL & local drive path detection (no UNC network probing)
            string normUrl;
            Check(SpotlightWindow.TryParseDirectUrl("https://github.com/kcccn/Kora", out normUrl) && normUrl == "https://github.com/kcccn/Kora",
                "TryParseDirectUrl accepts https");
            Check(SpotlightWindow.TryParseDirectUrl("http://localhost:8080/a", out normUrl), "TryParseDirectUrl accepts http");
            Check(!SpotlightWindow.TryParseDirectUrl("ftp://example.com", out normUrl), "TryParseDirectUrl rejects ftp");
            Check(!SpotlightWindow.TryParseDirectUrl("https://has space.com", out normUrl), "TryParseDirectUrl rejects spaces");
            Check(!SpotlightWindow.TryParseDirectUrl("2+2", out normUrl), "TryParseDirectUrl rejects arithmetic");

            string localPath;
            bool isDir;
            Check(SpotlightWindow.TryResolveExistingLocalPath(Environment.SystemDirectory, out localPath, out isDir) && isDir,
                "TryResolveExistingLocalPath detects existing directory");
            Check(SpotlightWindow.TryResolveExistingLocalPath(Shell.GetSystemExePath("cmd.exe"), out localPath, out isDir) && !isDir,
                "TryResolveExistingLocalPath detects existing file");
            Check(!SpotlightWindow.TryResolveExistingLocalPath(@"\\unc-server\share", out localPath, out isDir),
                "TryResolveExistingLocalPath rejects UNC path without SMB probe");
            Check(!SpotlightWindow.TryResolveExistingLocalPath(@"Z:\definitely-nonexistent-kora-path-9999", out localPath, out isDir),
                "TryResolveExistingLocalPath rejects nonexistent path");

            // 3. Built-in Kora & System commands + persisted MRU round-trip + no math calculator
            AppEntry appA = new AppEntry { Name = "AlphaApp", Path = @"C:\Apps\Alpha\alpha.exe", ProcessName = "alpha" };
            AppEntry appB = new AppEntry { Name = "BetaApp", Path = @"C:\Apps\Beta\beta.exe", ProcessName = "beta" };
            AppConfig cfg = new AppConfig();
            cfg.SearchEngine = "duckduckgo";
            cfg.SpotlightMruKeys.Add(AppIndexer.GetEntryKey(appB));

            AppConfig persistedCfg = null;
            KoraRuntimeActions actions = new KoraRuntimeActions
            {
                GetConfig = delegate { return cfg.Clone(); },
                ApplyConfig = delegate(AppConfig next) { persistedCfg = next.Clone(); cfg = next.Clone(); }
            };

            string prevLang = Strings.CurrentLanguage;
            SpotlightWindow win = new SpotlightWindow(new List<AppEntry> { appA, appB });
            try
            {
                Strings.SetLanguage("en-US");
                win.ApplyConfig(cfg, actions);

                // Seeded MRU puts BetaApp ahead of AlphaApp on empty query
                List<AppEntry> seededEmpty = win.BuildRankedResultsForQuery("");
                Check(seededEmpty.Count >= 2 && seededEmpty[0] == appB, "Persisted SpotlightMruKeys seeds MRU order");

                // Direct URL row appears first
                List<AppEntry> urlRes = win.BuildRankedResultsForQuery("https://kcccn.github.io/Kora/");
                Check(urlRes.Count >= 2 && urlRes[0].IsSpecial && urlRes[0].Name.StartsWith("Open URL: "),
                    "Direct URL appears as top Spotlight row");

                // Direct local path row appears first
                List<AppEntry> pathRes = win.BuildRankedResultsForQuery(Environment.SystemDirectory);
                Check(pathRes.Count >= 2 && pathRes[0].IsSpecial && pathRes[0].Name.StartsWith("Open Folder: "),
                    "Existing local folder appears as top Spotlight row");

                // Built-in Kora & System commands searchable
                List<AppEntry> trustCmd = win.BuildRankedResultsForQuery("Restore Windows Taskbar");
                Check(trustCmd.Count >= 2 && trustCmd[0].IsSpecial && trustCmd[0].Name.IndexOf("Trust Center", StringComparison.OrdinalIgnoreCase) >= 0,
                    "Built-in Trust Center / Restore Taskbar command searchable in Spotlight");

                List<AppEntry> lockCmd = win.BuildRankedResultsForQuery("suoping");
                Check(lockCmd.Count >= 2 && lockCmd[0].IsSpecial && lockCmd[0].Name == "Lock Screen",
                    "Built-in Lock Screen command searchable via pinyin keyword");

                List<AppEntry> emptyTrashCmd = win.BuildRankedResultsForQuery("Empty Trash");
                Check(emptyTrashCmd.Count >= 2 && emptyTrashCmd[0].IsSpecial && emptyTrashCmd[0].Name == "Empty Trash",
                    "Built-in Empty Trash command searchable in Spotlight");

                // No math calculator for complex arithmetic either
                List<AppEntry> arith = win.BuildRankedResultsForQuery("12*34+5");
                Check(arith.Count == 1 && arith[0].IsSpecial && arith[0].Name == "Search Web: 12*34+5",
                    "No inline math calculator in Spotlight for arithmetic expression");

                // ExportMruKeys reflects new launches
                win.RecordLaunch(appA);
                List<string> exported = win.ExportMruKeys(10);
                Check(exported.Count == 2 && exported[0] == AppIndexer.GetEntryKey(appA) && exported[1] == AppIndexer.GetEntryKey(appB),
                    "ExportMruKeys orders most recent launch first");
                Check(persistedCfg == null, "RecordLaunch alone does not write config until execution");
            }
            finally
            {
                Strings.SetLanguage(prevLang);
                win.ForceClose();
            }
        }

        private static void LaunchInfo()
        {
            string expectedExplorer = Shell.GetSystemExePath("explorer.exe");
            AppEntry msix = new AppEntry
            {
                Name = "ChatGPT",
                Path = @"C:\Program Files\WindowsApps\OpenAI.ChatGPT-Desktop_1.0\app\ChatGPT.exe",
                Aumid = "OpenAI.ChatGPT-Desktop_2p2nqsd0c76g0!ChatGPT"
            };
            ProcessStartInfo msixPsi = AppIndexer.BuildLaunchStartInfo(msix);
            Check(msixPsi != null && string.Equals(msixPsi.FileName, expectedExplorer, StringComparison.OrdinalIgnoreCase)
                && msixPsi.Arguments == "\"shell:AppsFolder\\OpenAI.ChatGPT-Desktop_2p2nqsd0c76g0!ChatGPT\"",
                "MSIX WindowsApps routes through trusted explorer.exe with quoted shell:AppsFolder");

            AppEntry spacedAumid = new AppEntry { Aumid = "Vendor.My App!Main\"Bad" };
            ProcessStartInfo spacedPsi = AppIndexer.BuildLaunchStartInfo(spacedAumid);
            Check(spacedPsi != null && spacedPsi.Arguments == "\"shell:AppsFolder\\Vendor.My App!MainBad\"",
                "Spaced AUMID quoted and sanitized");

            AppEntry lnk = new AppEntry { Path = @"C:\Users\Test\Chrome Work.lnk", Arguments = "--profile-directory=Work" };
            ProcessStartInfo lnkPsi = AppIndexer.BuildLaunchStartInfo(lnk);
            Check(lnkPsi != null && lnkPsi.FileName == lnk.Path && lnkPsi.Arguments == lnk.Arguments,
                "Regular shortcut preserves path and arguments");

            AppEntry builtinCmd = new AppEntry { Path = "cmd.exe", ResolvedTarget = Shell.GetSystemExePath("cmd.exe") };
            ProcessStartInfo cmdPsi = AppIndexer.BuildLaunchStartInfo(builtinCmd);
            Check(cmdPsi != null && cmdPsi.FileName.IndexOf('\\') > 0, "Bare system builtin launches full trusted path");

            // Bare unresolved wt.exe upgraded with AUMID routes through trusted explorer.exe shell:AppsFolder
            AppEntry wt = new AppEntry { Name = "终端 (Terminal)", Path = "wt.exe", Aumid = "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App" };
            ProcessStartInfo wtPsi = AppIndexer.BuildLaunchStartInfo(wt);
            Check(wtPsi != null && string.Equals(wtPsi.FileName, expectedExplorer, StringComparison.OrdinalIgnoreCase)
                && wtPsi.Arguments == "\"shell:AppsFolder\\Microsoft.WindowsTerminal_8wekyb3d8bbwe!App\"",
                "Bare wt.exe with AUMID launches via trusted explorer.exe");

            // Explorer builtin upgraded with Microsoft.Windows.Explorer launches explorer.exe directly
            AppEntry explorerEntry = new AppEntry { Name = "Finder", Path = "explorer.exe", ResolvedTarget = expectedExplorer, Aumid = "Microsoft.Windows.Explorer" };
            ProcessStartInfo expPsi = AppIndexer.BuildLaunchStartInfo(explorerEntry);
            Check(expPsi != null && string.Equals(expPsi.FileName, expectedExplorer, StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrEmpty(expPsi.Arguments),
                "Microsoft.Windows.Explorer launches explorer.exe directly");

            // CanRevealInExplorer / BuildRevealStartInfo
            Check(AppIndexer.CanRevealInExplorer(builtinCmd), "Existing Win32 exe can be revealed");
            ProcessStartInfo revealCmd = AppIndexer.BuildRevealStartInfo(builtinCmd);
            Check(revealCmd != null && string.Equals(revealCmd.FileName, expectedExplorer, StringComparison.OrdinalIgnoreCase)
                && revealCmd.Arguments.StartsWith("/select,\""), "BuildRevealStartInfo uses trusted explorer.exe /select");
            Check(!AppIndexer.CanRevealInExplorer(msix), "MSIX WindowsApps cannot be revealed");
            Check(!AppIndexer.CanRevealInExplorer(new AppEntry { Name = "Settings", Path = "ms-settings:" }), "URI app cannot be revealed");
            Check(!AppIndexer.CanRevealInExplorer(new AppEntry { Name = "Web", IsSpecial = true, Path = expectedExplorer }), "Special entry cannot be revealed");

            Check(AppIndexer.NormalizePathKey(" \"C:\\Windows\\System32\\cmd.exe\" ") == @"c:\windows\system32\cmd.exe",
                "NormalizePathKey trims quotes and lowers case");
        }

        private static void AppIndexerFilters()
        {
            Check(!AppIndexer.IsEligibleRegistryAppPath(@"C:\Program Files\WindowsApps\Microsoft.Paint\mspaint.exe"), "Reject WindowsApps registry exe");
            Check(!AppIndexer.IsEligibleRegistryAppPath(@"C:\Program Files\App\helper.dll"), "Reject DLL in App Paths");
            Check(AppIndexer.IsEligibleRegistryAppPath(@"C:\Program Files\Google\Chrome\Application\chrome.exe"), "Accept normal Win32 exe");
            Check(AppIndexer.InferExtraKeywords("企业微信", "WXWork").IndexOf("wecom", StringComparison.OrdinalIgnoreCase) >= 0, "WeCom keywords reachable");
            Check(AppIndexer.InferExtraKeywords("微信", "Weixin").IndexOf("wechat", StringComparison.OrdinalIgnoreCase) >= 0, "WeChat keywords reachable");
            Check(AppIndexer.InferExtraKeywords("飞书", "Feishu").IndexOf("lark", StringComparison.OrdinalIgnoreCase) >= 0, "Feishu/Lark keywords reachable");
            Check(AppIndexer.InferExtraKeywords("ChatGPT", "ChatGPT").IndexOf("openai", StringComparison.OrdinalIgnoreCase) >= 0, "ChatGPT keywords reachable");
            Check(AppIndexer.InferExtraKeywords("Archive Manager", "archiver") == "", "Archive does not trigger Arc browser keywords");
            Check(AppIndexer.InferExtraKeywords("QQ音乐", "QQMusic").IndexOf("qqmusic", StringComparison.OrdinalIgnoreCase) >= 0
                && AppIndexer.InferExtraKeywords("QQ音乐", "QQMusic").IndexOf("tim", StringComparison.OrdinalIgnoreCase) < 0,
                "QQMusic gets music keywords, not QQ chat keywords");
            Check(AppIndexer.InferExtraKeywords("Steam++", "Steam++").IndexOf("accelerator", StringComparison.OrdinalIgnoreCase) >= 0,
                "Steam++ gets Watt Toolkit keywords, not game keywords");

            Check(AppIndexer.IsNoiseEntry("Release Notes", @"C:\Program Files\Git\ReleaseNotes.html"), "Filter HTML noise");
            Check(AppIndexer.IsNoiseEntry("Manual", @"{6D809377-6BF0-4440-88A5-1B42}\App\help.chm"), "Filter CHM noise even with GUID prefix");
            Check(AppIndexer.IsNoiseEntry("Help", @"C:\Apps\Foo\foo.exe"), "Filter bare Help noise");
            Check(AppIndexer.IsNoiseEntry("Foo FAQ", @"C:\Apps\Foo\foo.exe"), "Filter FAQ noise");
            Check(AppIndexer.IsNoiseEntry("Project Homepage", @"C:\Apps\Foo\site.url"), "Filter Homepage noise");
            Check(AppIndexer.IsNoiseEntry("Docs", "https://example.com/docs"), "Filter https URL target noise");
            Check(!AppIndexer.IsNoiseEntry("Get Help", @"shell:AppsFolder\Microsoft.GetHelp"), "Preserve Windows Get Help app");
            Check(!AppIndexer.IsNoiseEntry("Hades", "steam://rungameid/1145360"), "Preserve Steam protocol game shortcut");
            Check(!AppIndexer.IsNoiseEntry("Visual Studio Code", @"C:\Users\Me\Code.exe"), "Keep valid app");

            Check(AppIndexer.FormatAppSubtitle(null, true, "steam://rungameid/1145360") == "Steam 游戏", "Format Steam URL subtitle");
            Check(AppIndexer.FormatAppSubtitle(Shell.GetSystemExePath("cmd.exe"), false, null) == "Windows 系统工具", "Format System32 subtitle");
        }

        private static void AppIndexerP0AndShellLink()
        {
            // 1. Neutral Default Dock items: ZERO author-specific Typora or Antigravity
            Action noop = delegate { };
            List<AppEntry> defaults = AppIndexer.GetDefaultDockItems(noop);
            Check(defaults.Count >= 4, "Default Dock contains neutral core items");
            bool hasFinder = false, hasSpotlight = false, hasSettings = false, hasTrash = false;
            for (int i = 0; i < defaults.Count; i++)
            {
                string n = defaults[i].Name ?? "";
                string p = defaults[i].ProcessName ?? "";
                Check(n.IndexOf("Typora", StringComparison.OrdinalIgnoreCase) < 0
                    && p.IndexOf("Typora", StringComparison.OrdinalIgnoreCase) < 0,
                    "Default Dock excludes author-specific Typora");
                Check(n.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) < 0
                    && p.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) < 0,
                    "Default Dock excludes author-specific Antigravity");
                if (string.Equals(p, "explorer", StringComparison.OrdinalIgnoreCase)) hasFinder = true;
                if (string.Equals(p, "__spotlight__", StringComparison.OrdinalIgnoreCase)) hasSpotlight = true;
                if (string.Equals(p, "SystemSettings", StringComparison.OrdinalIgnoreCase)) hasSettings = true;
                if (string.Equals(p, "__trash__", StringComparison.OrdinalIgnoreCase)) hasTrash = true;
            }
            Check(hasFinder && hasSpotlight && hasSettings && hasTrash, "Default Dock includes Finder, Spotlight, Settings, Trash");

            // 2. BuildDockItemsFromConfig & ToPinnedDockItems round-trip
            AppConfig emptyCfg = new AppConfig();
            List<AppEntry> fromEmpty = AppIndexer.BuildDockItemsFromConfig(emptyCfg, noop);
            Check(fromEmpty.Count == defaults.Count, "Empty PinnedDockItems falls back to neutral defaults");

            List<PinnedDockItem> serialized = AppIndexer.ToPinnedDockItems(defaults);
            AppConfig customCfg = new AppConfig { PinnedDockItems = serialized };
            customCfg.PinnedDockItems.Add(new PinnedDockItem
            {
                Name = "Notepad",
                Path = Shell.GetSystemExePath("notepad.exe"),
                ProcessName = "notepad",
                Glyph = "\uE70B",
                AccentHex = "#60A5FA"
            });
            List<AppEntry> hydrated = AppIndexer.BuildDockItemsFromConfig(customCfg, noop);
            Check(hydrated.Count == defaults.Count + 1
                && hydrated[hydrated.Count - 1].Name == "Notepad"
                && !string.IsNullOrEmpty(hydrated[hydrated.Count - 1].ResolvedTarget),
                "BuildDockItemsFromConfig hydrates custom pinned apps cleanly");
            bool spotlightWired = false;
            for (int i = 0; i < hydrated.Count; i++)
            {
                if (hydrated[i].ProcessName == "__spotlight__" && hydrated[i].CustomAction == noop)
                    spotlightWired = true;
            }
            Check(spotlightWired, "BuildDockItemsFromConfig re-wires Spotlight CustomAction");

            // 3. IShellLinkW COM interop safety (missing file + real Start Menu .lnk if present)
            string missingTarget, missingArgs;
            AppIndexer.ResolveShortcutInfoWithShellLink(@"C:\definitely-nonexistent-kora.lnk", out missingTarget, out missingArgs);
            Check(missingTarget == @"C:\definitely-nonexistent-kora.lnk" && missingArgs == "",
                "IShellLinkW handles nonexistent .lnk cleanly");

            string commonPrograms = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
            if (!string.IsNullOrEmpty(commonPrograms) && Directory.Exists(commonPrograms))
            {
                string[] lnks = null;
                try { lnks = Directory.GetFiles(commonPrograms, "*.lnk", SearchOption.AllDirectories); } catch { }
                if (lnks != null && lnks.Length > 0)
                {
                    string resolvedTarget, resolvedArgs;
                    AppIndexer.ResolveShortcutInfoWithShellLink(lnks[0], out resolvedTarget, out resolvedArgs);
                    Check(!string.IsNullOrEmpty(resolvedTarget), "IShellLinkW parses real Windows .lnk without WScript.Shell");
                }
            }
        }

        private static void IconPixelFormat()
        {
            // All zero alpha -> opaque Bgr32
            byte[] opaque = new byte[] { 10, 20, 30, 0, 40, 50, 60, 0 };
            Check(Shell.Detect32bppPixelFormat(opaque) == PixelFormats.Bgr32, "Zero-alpha bitmap -> Bgr32");

            // Premultiplied anti-aliased pixels (RGB <= A) + transparent corner -> Pbgra32
            byte[] premul = new byte[] { 0, 0, 0, 0, 60, 80, 100, 128, 255, 255, 255, 255 };
            Check(Shell.Detect32bppPixelFormat(premul) == PixelFormats.Pbgra32, "Premultiplied bitmap -> Pbgra32");

            // Straight alpha (RGB > A on semi-transparent edge) -> Bgra32
            byte[] straight = new byte[] { 0, 0, 0, 0, 255, 255, 255, 80 };
            Check(Shell.Detect32bppPixelFormat(straight) == PixelFormats.Bgra32, "Straight-alpha bitmap -> Bgra32");
        }

        private static void SystemMonitorThrottle()
        {
            var m = new SystemMonitor();
            Check(!m.UpdateCpuSample(100, 200, 100, 0), "Initial CPU sample sets baseline");
            Check(!m.UpdateCpuSample(100, 250, 150, 50), "Sub-400ms CPU sample ignored to prevent 0/100 spikes");
            Check(m.UpdateCpuSample(150, 300, 100, 500) && Math.Abs(m.CpuPercent - 50.0) < 0.01, "Valid 500ms CPU delta computed accurately");
        }

        private static void StaQueueApartment()
        {
            ApartmentState observed = ApartmentState.Unknown;
            using (ManualResetEventSlim done = new ManualResetEventSlim(false))
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    observed = StaWorkQueue.RunSync(delegate { return Thread.CurrentThread.GetApartmentState(); }, 2000);
                    done.Set();
                });
                Check(done.Wait(3000) && observed == ApartmentState.STA, "StaWorkQueue marshals MTA callers to STA");
            }
        }

        private static void Wave3MultiMonitorAndConfig()
        {
            // 1. NativeMethods.BuildDisplayMonitorInfo across mixed DPIs, negative coords, and edge cases
            Shell.RECT primaryRect = new Shell.RECT { left = 0, top = 0, right = 1920, bottom = 1080 };
            Shell.RECT primaryWork = new Shell.RECT { left = 0, top = 30, right = 1920, bottom = 1040 };
            Shell.DisplayMonitorInfo monPrimary = Shell.BuildDisplayMonitorInfo(
                new IntPtr(1), primaryRect, primaryWork, 96.0, 96.0, true, @"\\.\DISPLAY1");
            Check(monPrimary.IsPrimary && monPrimary.DeviceName == @"\\.\DISPLAY1"
                && Math.Abs(monPrimary.LeftDip - 0.0) < 0.01 && Math.Abs(monPrimary.TopDip - 0.0) < 0.01
                && Math.Abs(monPrimary.WidthDip - 1920.0) < 0.01 && Math.Abs(monPrimary.HeightDip - 1080.0) < 0.01,
                "BuildDisplayMonitorInfo 96 DPI primary");

            Shell.RECT right4k = new Shell.RECT { left = 1920, top = 0, right = 5760, bottom = 2160 };
            Shell.DisplayMonitorInfo monRight = Shell.BuildDisplayMonitorInfo(
                new IntPtr(2), right4k, right4k, 192.0, 192.0, false, @"\\.\DISPLAY2");
            Check(!monRight.IsPrimary
                && Math.Abs(monRight.LeftDip - 960.0) < 0.01 && Math.Abs(monRight.TopDip - 0.0) < 0.01
                && Math.Abs(monRight.WidthDip - 1920.0) < 0.01 && Math.Abs(monRight.HeightDip - 1080.0) < 0.01
                && Math.Abs(monRight.DpiX - 192.0) < 0.01,
                "BuildDisplayMonitorInfo 200% DPI secondary monitor right");

            Shell.RECT leftNeg = new Shell.RECT { left = -1920, top = -144, right = 0, bottom = 936 };
            Shell.DisplayMonitorInfo monLeft = Shell.BuildDisplayMonitorInfo(
                new IntPtr(3), leftNeg, leftNeg, 144.0, 144.0, false, null);
            Check(monLeft.DeviceName == ""
                && Math.Abs(monLeft.LeftDip - (-1280.0)) < 0.01 && Math.Abs(monLeft.TopDip - (-96.0)) < 0.01
                && Math.Abs(monLeft.WidthDip - 1280.0) < 0.01 && Math.Abs(monLeft.HeightDip - 720.0) < 0.01,
                "BuildDisplayMonitorInfo negative-origin 150% DPI secondary");

            Shell.DisplayMonitorInfo monBadDpi = Shell.BuildDisplayMonitorInfo(
                IntPtr.Zero, primaryRect, primaryRect, double.NaN, -10.0, true, "FALLBACK");
            Check(Math.Abs(monBadDpi.DpiX - 96.0) < 0.01 && Math.Abs(monBadDpi.DpiY - 96.0) < 0.01
                && Math.Abs(monBadDpi.WidthDip - 1920.0) < 0.01,
                "BuildDisplayMonitorInfo invalid DPI falls back to 96");

            Shell.RECT inverted = new Shell.RECT { left = 500, top = 500, right = 200, bottom = 100 };
            Shell.DisplayMonitorInfo monEmpty = Shell.BuildDisplayMonitorInfo(
                IntPtr.Zero, inverted, inverted, 96.0, 96.0, false, "EMPTY");
            Check(Math.Abs(monEmpty.WidthDip - 0.0) < 0.01 && Math.Abs(monEmpty.HeightDip - 0.0) < 0.01,
                "BuildDisplayMonitorInfo inverted bounds clamp to zero");

            // 2. AppConfig Wave 3 multi-monitor & Dock preview fields
            AppConfig defCfg = new AppConfig();
            Check(defCfg.MenuBarAllMonitors && defCfg.DockMonitorMode == AppConfig.DockMonitorPrimary && defCfg.DockWindowPreviews,
                "Wave 3 AppConfig P1 defaults");

            AppConfig dirtyCfg = new AppConfig
            {
                MenuBarAllMonitors = false,
                DockMonitorMode = "  FollowCursor  ",
                DockWindowPreviews = false
            };
            dirtyCfg.Normalize();
            Check(dirtyCfg.DockMonitorMode == AppConfig.DockMonitorFollowCursor, "Normalize trims/canonicalizes followCursor");

            AppConfig cloned = dirtyCfg.Clone();
            Check(!cloned.MenuBarAllMonitors && cloned.DockMonitorMode == AppConfig.DockMonitorFollowCursor && !cloned.DockWindowPreviews,
                "Clone preserves Wave 3 P1 fields");
            cloned.DockMonitorMode = "unknown-mode";
            cloned.Normalize();
            Check(cloned.DockMonitorMode == AppConfig.DockMonitorPrimary && dirtyCfg.DockMonitorMode == AppConfig.DockMonitorFollowCursor,
                "Normalize invalid DockMonitorMode -> primary without mutating source");

            string dir = Path.Combine(Path.GetTempPath(), "Kora-w3cfg-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string settingsPath = Path.Combine(dir, "settings.json");
                // Legacy v1 partial JSON lacking the 3 new P1 fields must preserve OnDeserializing defaults
                File.WriteAllText(settingsPath, "{\"SchemaVersion\":1,\"Language\":\"en-US\",\"DockEnabled\":true}");
                bool recovered;
                AppConfig partial = ConfigStore.LoadFromPath(settingsPath, out recovered);
                Check(!recovered && partial.MenuBarAllMonitors && partial.DockMonitorMode == AppConfig.DockMonitorPrimary
                    && partial.DockWindowPreviews && partial.Language == "en-US",
                    "Partial v1 settings.json preserves Wave 3 P1 defaults via OnDeserializing");

                // Round-trip save & load of customized Wave 3 P1 values
                Check(ConfigStore.SaveToPath(settingsPath, dirtyCfg), "Save Wave 3 customized config");
                AppConfig reloaded = ConfigStore.LoadFromPath(settingsPath, out recovered);
                Check(!recovered && !reloaded.MenuBarAllMonitors && reloaded.DockMonitorMode == AppConfig.DockMonitorFollowCursor
                    && !reloaded.DockWindowPreviews,
                    "Round-trip persistence of Wave 3 P1 fields");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void Wave3CalendarAndDockPreviews()
        {
            // 1. CalendarPopupWindow.BuildMonthGrid (42 cells, leap year, Mon vs Sun start, year boundary)
            DateTime[] feb2024Mon = CalendarPopupWindow.BuildMonthGrid(2024, 2, DayOfWeek.Monday);
            Check(feb2024Mon.Length == 42
                && feb2024Mon[0] == new DateTime(2024, 1, 29)
                && feb2024Mon[3] == new DateTime(2024, 2, 1)
                && feb2024Mon[31] == new DateTime(2024, 2, 29)
                && feb2024Mon[32] == new DateTime(2024, 3, 1)
                && feb2024Mon[41] == new DateTime(2024, 3, 10),
                "Calendar BuildMonthGrid leap-year Feb 2024 (Monday start)");

            DateTime[] feb2026Sun = CalendarPopupWindow.BuildMonthGrid(2026, 2, DayOfWeek.Sunday);
            Check(feb2026Sun.Length == 42
                && feb2026Sun[0] == new DateTime(2026, 2, 1)
                && feb2026Sun[27] == new DateTime(2026, 2, 28)
                && feb2026Sun[28] == new DateTime(2026, 3, 1)
                && feb2026Sun[41] == new DateTime(2026, 3, 14),
                "Calendar BuildMonthGrid non-leap Feb 2026 (Sunday start)");

            DateTime[] jan2026Mon = CalendarPopupWindow.BuildMonthGrid(2026, 1, DayOfWeek.Monday);
            Check(jan2026Mon.Length == 42
                && jan2026Mon[0] == new DateTime(2025, 12, 29)
                && jan2026Mon[3] == new DateTime(2026, 1, 1),
                "Calendar BuildMonthGrid year boundary Jan 2026");

            DateTime[] dec2026Sun = CalendarPopupWindow.BuildMonthGrid(2026, 12, DayOfWeek.Sunday);
            Check(dec2026Sun[0] == new DateTime(2026, 11, 29)
                && dec2026Sun[2] == new DateTime(2026, 12, 1)
                && dec2026Sun[26] == new DateTime(2026, 12, 25),
                "Calendar BuildMonthGrid Dec 2026 (Sunday start)");

            Check(CalendarPopupWindow.FormatMonthYearHeader(2026, 12, false) == "2026年12月", "Calendar header zh-CN");
            Check(CalendarPopupWindow.FormatMonthYearHeader(2026, 12, true) == "December 2026", "Calendar header en-US");
            Check(CalendarPopupWindow.FormatFooterDate(new DateTime(2026, 12, 25), false).IndexOf("12月25日", StringComparison.Ordinal) >= 0,
                "Calendar footer date zh-CN");
            Check(CalendarPopupWindow.FormatFooterDate(new DateTime(2026, 12, 25), true) == "Friday, Dec 25",
                "Calendar footer date en-US");

            Shell.DisplayMonitorInfo secMon = Shell.BuildDisplayMonitorInfo(
                new IntPtr(2),
                new Shell.RECT { left = -1920, top = 0, right = 0, bottom = 1080 },
                new Shell.RECT { left = -1920, top = 0, right = 0, bottom = 1080 },
                96.0, 96.0, false, @"\\.\DISPLAY2");
            Point calClampedRight = CalendarPopupWindow.ComputeAnchoredPosition(-10.0, secMon, 296.0, 320.0);
            Check(calClampedRight.X >= -1918.0 && calClampedRight.X + 296.0 <= -2.0 && Math.Abs(calClampedRight.Y - 34.0) < 0.01,
                "Calendar ComputeAnchoredPosition clamps inside negative-coordinate secondary monitor");
            Point calClampedLeft = CalendarPopupWindow.ComputeAnchoredPosition(-1915.0, secMon, 296.0, 320.0);
            Check(Math.Abs(calClampedLeft.X - (-1918.0)) < 0.01, "Calendar ComputeAnchoredPosition clamps left edge");

            // 2. DockPreviewWindow.ComputeThumbnailDestRect & DWM ABI packing
            Check(Marshal.SizeOf(typeof(Shell.DWM_THUMBNAIL_PROPERTIES)) == 45,
                "DWM_THUMBNAIL_PROPERTIES matches 45-byte Win32 Pack=1 ABI");

            Shell.RECT box = new Shell.RECT { left = 10, top = 20, right = 182, bottom = 118 }; // 172 x 98
            Shell.RECT wideFit = DockPreviewWindow.ComputeThumbnailDestRect(box, 1920, 1080);
            int wideW = wideFit.right - wideFit.left;
            int wideH = wideFit.bottom - wideFit.top;
            Check(wideW == 172 && wideH == 97 && wideFit.left == 10 && wideFit.top >= 20 && wideFit.bottom <= 118,
                "ComputeThumbnailDestRect wide 16:9 letterbox fit");

            Shell.RECT tallFit = DockPreviewWindow.ComputeThumbnailDestRect(box, 600, 1200);
            int tallW = tallFit.right - tallFit.left;
            int tallH = tallFit.bottom - tallFit.top;
            Check(tallH == 98 && tallW == 49 && tallFit.top == 20 && tallFit.left == 10 + (172 - 49) / 2,
                "ComputeThumbnailDestRect tall portrait pillarbox fit");

            Shell.RECT sqFit = DockPreviewWindow.ComputeThumbnailDestRect(box, 500, 500);
            Check((sqFit.right - sqFit.left) == 98 && (sqFit.bottom - sqFit.top) == 98 && sqFit.left == 10 + (172 - 98) / 2,
                "ComputeThumbnailDestRect square centered fit");

            Shell.RECT zeroSrc = DockPreviewWindow.ComputeThumbnailDestRect(box, 0, 0);
            Check(zeroSrc.left == box.left && zeroSrc.top == box.top && zeroSrc.right == box.right && zeroSrc.bottom == box.bottom,
                "ComputeThumbnailDestRect zero source falls back to box");

            Shell.RECT zeroBox = DockPreviewWindow.ComputeThumbnailDestRect(new Shell.RECT { left = 10, top = 20, right = 10, bottom = 20 }, 1920, 1080);
            Check(zeroBox.right == zeroBox.left && zeroBox.bottom == zeroBox.top,
                "ComputeThumbnailDestRect zero box returns empty rect");

            // 3. CalendarPopupWindow & DockPreviewWindow ReusableWindow lifecycle safety
            CalendarPopupWindow calWin = new CalendarPopupWindow();
            calWin.ShowInTaskbar = false;
            calWin.Left = -10000;
            calWin.Top = -10000;
            calWin.Show();
            calWin.Close(); // Intercepted by ReusableWindow -> hides instead of closing
            Check(!calWin.IsVisible, "CalendarPopupWindow Close hides instead of permanently closing");
            calWin.ReloadLanguage();
            calWin.ForceClose();

            DockPreviewWindow prevWin = new DockPreviewWindow();
            Check(prevWin.ActiveThumbnailCount == 0, "DockPreviewWindow starts with zero active thumbnails");
            prevWin.ShowInTaskbar = false;
            prevWin.Left = -10000;
            prevWin.Top = -10000;
            prevWin.Show();
            prevWin.Close();
            Check(!prevWin.IsVisible && prevWin.ActiveThumbnailCount == 0,
                "DockPreviewWindow Close hides and keeps zero leaked thumbnails");
            prevWin.HidePreview();
            prevWin.ForceClose();
        }

        private static void Wave3MediaAndCliArgs()
        {
            string prevLang = Strings.IsEnglish ? "en-US" : "zh-CN";
            try
            {
                Strings.SetLanguage("zh-CN");

                // Dedicated players
                ActiveMediaInfo spotTrack = SystemControls.ParseMediaWindowTitle("Spotify", "Bohemian Rhapsody - Queen");
                Check(spotTrack.HasSource && spotTrack.SourceApp == "Spotify" && spotTrack.Title == "Bohemian Rhapsody - Queen",
                    "ParseMediaWindowTitle Spotify active track");

                ActiveMediaInfo spotIdle = SystemControls.ParseMediaWindowTitle("Spotify", "Spotify Free");
                Check(spotIdle.HasSource && spotIdle.SourceApp == "Spotify" && spotIdle.Title == "Spotify",
                    "ParseMediaWindowTitle Spotify idle normalized");

                ActiveMediaInfo netease = SystemControls.ParseMediaWindowTitle("cloudmusic", "晴天 - 周杰伦 - 网易云音乐");
                Check(netease.HasSource && netease.Title == "晴天 - 周杰伦" && netease.SourceApp == "网易云音乐",
                    "ParseMediaWindowTitle NetEase Cloud Music");

                ActiveMediaInfo qq = SystemControls.ParseMediaWindowTitle("QQMusic", "夜曲 - QQ音乐");
                Check(qq.HasSource && qq.Title == "夜曲" && qq.SourceApp == "QQ音乐",
                    "ParseMediaWindowTitle QQMusic");

                ActiveMediaInfo vlc = SystemControls.ParseMediaWindowTitle("vlc", "Interstellar.mkv - VLC media player");
                Check(vlc.HasSource && vlc.SourceApp == "VLC" && vlc.Title == "Interstellar.mkv",
                    "ParseMediaWindowTitle VLC");

                ActiveMediaInfo pot = SystemControls.ParseMediaWindowTitle("PotPlayerMini64", "Demo.mp4 - PotPlayer");
                Check(pot.HasSource && pot.SourceApp == "PotPlayer" && pot.Title == "Demo.mp4",
                    "ParseMediaWindowTitle PotPlayer");

                // Browser tabs (Edge multi-tab + notification count, Chrome Bilibili)
                ActiveMediaInfo ytEdge = SystemControls.ParseMediaWindowTitle(
                    "msedge", "(2) Lo-Fi Beats - YouTube 和另外 3 个页面 - 个人 - Microsoft Edge");
                Check(ytEdge.HasSource && ytEdge.SourceApp == "YouTube" && ytEdge.Title == "Lo-Fi Beats",
                    "ParseMediaWindowTitle Edge YouTube tab with badge and multi-tab suffix");

                ActiveMediaInfo biliChrome = SystemControls.ParseMediaWindowTitle(
                    "chrome", "C# 深入浅出_哔哩哔哩_bilibili - Google Chrome");
                Check(biliChrome.HasSource && biliChrome.SourceApp == "Bilibili" && biliChrome.Title == "C# 深入浅出",
                    "ParseMediaWindowTitle Chrome Bilibili tab");

                // Non-media and ignored titles
                Check(!SystemControls.ParseMediaWindowTitle("notepad", "notes.txt - Notepad").HasSource,
                    "ParseMediaWindowTitle ignores non-media app");
                Check(!SystemControls.ParseMediaWindowTitle("cloudmusic", "桌面歌词").HasSource,
                    "ParseMediaWindowTitle ignores desktop lyrics overlay");
                Check(!SystemControls.ParseMediaWindowTitle("msedge", "GitHub - Microsoft Edge").HasSource,
                    "ParseMediaWindowTitle ignores non-media browser tab");
                Check(!SystemControls.ParseMediaWindowTitle("Spotify", "   ").HasSource,
                    "ParseMediaWindowTitle rejects blank title");

                // CLI restore / silent arg parsing
                Check(!Program.HasArg(null, "--silent") && !Program.HasArg(new string[0], "--silent"),
                    "Program.HasArg handles null/empty args");
                Check(Program.IsRestoreTaskbarArgs(new string[] { "--RESTORE-TASKBAR" })
                    && !Program.IsSilentRestoreArgs(new string[] { "--restore-taskbar" }),
                    "Program.IsRestoreTaskbarArgs vs IsSilentRestoreArgs");
                Check(Program.IsSilentRestoreArgs(new string[] { "--restore-taskbar", "--silent" })
                    && Program.IsSilentRestoreArgs(new string[] { "--SILENT", "--Restore-Taskbar" }),
                    "Program.IsSilentRestoreArgs accepts either order case-insensitively");
                Check(!Program.IsRestoreTaskbarArgs(new string[] { "--silent" })
                    && !Program.IsSilentRestoreArgs(new string[] { "--silent" }),
                    "--silent alone does not trigger restore");

                // Silent uninstall must NEVER clobber Windows native Auto-Hide when Kora never saved state
                Check(Program.ShouldUseVisibilityOnlyRestore(true, false, false),
                    "Silent restore without saved state/journal uses visibility-only (preserves user Auto-Hide)");
                Check(Program.ShouldUseVisibilityOnlyRestore(false, false, true),
                    "Ephemeral journal restore uses visibility-only");
                Check(!Program.ShouldUseVisibilityOnlyRestore(true, true, false),
                    "Silent restore WITH saved Kora Auto-Hide state restores exact saved state");
                Check(!Program.ShouldUseVisibilityOnlyRestore(false, false, false),
                    "Interactive emergency restore without saved state clears Auto-Hide");

                // WM_APPCOMMAND constants & invalid command guard
                Check(Shell.APPCOMMAND_MEDIA_NEXTTRACK == 11
                    && Shell.APPCOMMAND_MEDIA_PREVIOUSTRACK == 12
                    && Shell.APPCOMMAND_MEDIA_PLAY_PAUSE == 14
                    && !Shell.SendAppCommand(0),
                    "WM_APPCOMMAND constants and invalid command guard");
            }
            finally
            {
                Strings.SetLanguage(prevLang);
            }
        }
    }
}
