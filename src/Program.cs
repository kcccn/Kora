using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using Microsoft.Win32;

namespace Kora
{
    internal static class Program
    {
        private const int HOTKEY_ID = 9001;
        private const int PANIC_HOTKEY_ID = 9002;
        private const int TEST_HOTKEY_ID = 9003;
        private const string InstanceMutexName = "Kora_SingleInstance_Mutex";
        private const string ActivateSettingsMessageName = "Kora_ActivateSettingsWindow";
        private const string EmergencyRestoreMessageName = "Kora_EmergencyRestoreNow";

        private static Mutex _mutex;
        private static bool _ownsMutex;
        private static uint _activateSettingsMsg;
        private static uint _emergencyRestoreMsg;

        private static AppConfig _config;
        private static bool _debugFlag;
        private static bool _safeModeFlag;
        private static bool _applyingConfig;

        private static MenuBarWindow _menuBar;
        private static readonly List<MenuBarWindow> _secondaryMenuBars = new List<MenuBarWindow>();
        private static DockWindow _dock;
        private static SpotlightWindow _spotlight;
        private static SettingsWindow _settingsWindow;
        private static TrayInterceptor _trayInterceptor;
        private static SystemMonitor _systemMonitor;
        private static Action _toggleSpotlightAction;
        private static Action _toggleDockAction;
        private static Action _exitAppAction;
        private static bool _displayEventsSubscribed;
        private static NotifyIcon _trayIcon;
        private static ContextMenuStrip _trayMenu;
        private static Icon _ownedTrayIcon;
        private static System.Windows.Application _app;
        private static Process _watchdog;
        private static TaskbarController _taskbar;
        private static KoraRuntimeActions _runtimeActions;

        private static IntPtr _hostHwnd = IntPtr.Zero;
        private static bool _spotlightHotkeyRegistered;
        private static bool _panicHotkeyRegistered;

        private static int _originalTaskbarState = -1;
        private static bool _activeHidePrimary;
        private static bool _activeMutatedAutoHide;
        private static bool _activeHideSecondaries;

        private static bool _hasLeftoverCrashJournal;
        private static SessionJournal _leftoverJournal;
        private static int _leftoverLegacyState = -1;
        private static int _cleanedUp;

        private static bool TryAcquireInstanceMutex(out Mutex mutex)
        {
            mutex = null;
            Mutex m = null;
            try
            {
                m = new Mutex(false, InstanceMutexName);
                bool acquired;
                try
                {
                    acquired = m.WaitOne(0, false);
                }
                catch (AbandonedMutexException)
                {
                    // Previous owner terminated abnormally; we now hold ownership
                    acquired = true;
                }
                if (!acquired)
                {
                    m.Dispose();
                    return false;
                }
                mutex = m;
                return true;
            }
            catch
            {
                if (m != null) { try { m.Dispose(); } catch { } }
                return false;
            }
        }

        internal static bool HasArg(string[] args, string flag)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        internal static bool IsRestoreTaskbarArgs(string[] args)
        {
            return HasArg(args, "--restore-taskbar");
        }

        internal static bool IsSilentRestoreArgs(string[] args)
        {
            return HasArg(args, "--restore-taskbar") && HasArg(args, "--silent");
        }

        internal static bool ShouldUseVisibilityOnlyRestore(bool silent, bool hasSavedState, bool ephemeralOnly)
        {
            if (hasSavedState) return false;
            return ephemeralOnly || silent;
        }

        internal static bool ShouldClearRecoveryFilesAfterCliRestore(bool restored, bool holdsInstanceMutex)
        {
            return restored && holdsInstanceMutex;
        }

        [STAThread]
        public static int Main(string[] args)
        {
            // Watchdog mode: waits for parent Kora PID to exit (even if force-killed!)
            // and immediately restores the native Windows taskbar visibility (or state & visibility).
            if (args != null && args.Length >= 3 && string.Equals(args[0], "--watchdog", StringComparison.OrdinalIgnoreCase))
            {
                long startTicks = 0;
                int debugIdx = 3;
                if (args.Length >= 4 && long.TryParse(args[3], out startTicks))
                {
                    debugIdx = 4;
                }
                if (args.Length > debugIdx && string.Equals(args[debugIdx], "--debug", StringComparison.OrdinalIgnoreCase))
                    NativeMethods.DebugLoggingEnabled = true;
                RunWatchdog(args[1], args[2], startTicks);
                return 0;
            }

            _activateSettingsMsg = NativeMethods.RegisterWindowMessage(ActivateSettingsMessageName);
            _emergencyRestoreMsg = NativeMethods.RegisterWindowMessage(EmergencyRestoreMessageName);

            // Built-in native CLI recovery: Kora.exe --restore-taskbar [--silent] (no PowerShell ExecutionPolicy needed)
            if (IsRestoreTaskbarArgs(args))
            {
                return RunCliRestoreTaskbar(IsSilentRestoreArgs(args));
            }

            if (!TryAcquireInstanceMutex(out _mutex))
            {
                // Activate the existing instance's Settings & Trust Center window instead of silently exiting
                if (_activateSettingsMsg != 0)
                {
                    NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, _activateSettingsMsg, IntPtr.Zero, IntPtr.Zero);
                }
                return 0;
            }
            _ownsMutex = true;

            try
            {
                RunInteractiveSession(args);
                return 0;
            }
            finally
            {
                Cleanup();
            }
        }

        private static void RunInteractiveSession(string[] args)
        {
            _debugFlag = HasArg(args, "--debug");
            _safeModeFlag = HasArg(args, "--safe-mode");

            _config = ConfigStore.Load();
            if (_config == null) _config = new AppConfig();
            _config.Normalize();
            _config.LaunchAtLogin = ConfigStore.IsAutostartEnabled();

            Strings.SetLanguage(_config.Language);
            NativeMethods.DebugLoggingEnabled = _debugFlag || _config.DebugLogging;
            NativeMethods.RedactTrayTooltips = _config.RedactTrayTooltips;

            // Create WPF Application & dark theme BEFORE OnboardingWindow so DPI & dialogs render cleanly
            _app = new System.Windows.Application();
            _app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            ApplyUnifiedDarkMenuTheme(_app);

            // First-run consent gate (Zero T=0ms ambush):
            // Exit immediately without creating files or touching any OS state if not confirmed.
            if (!_config.OnboardingCompleted && !_safeModeFlag)
            {
                OnboardingWindow onboarding = new OnboardingWindow(_config, TestHotkeyAvailable);
                bool? accepted = onboarding.ShowDialog();
                if (accepted != true)
                {
                    return;
                }
                _config.OnboardingCompleted = true;
                _config.Normalize();
                Strings.SetLanguage(_config.Language);
                NativeMethods.DebugLoggingEnabled = _debugFlag || _config.DebugLogging;
                NativeMethods.RedactTrayTooltips = _config.RedactTrayTooltips;
                ConfigStore.Save(_config);
            }

            if (_safeModeFlag)
            {
                // Runtime-only Safe Mode override without mutating persisted settings.json
                _config.HidePrimaryTaskbar = false;
                _config.HideSecondaryTaskbars = false;
                _config.TrayProxyEnabled = false;
                _config.AdaptiveColorSampling = false;
            }

            // Detect leftover crash recovery journal / legacy snapshot from a dead process
            DetectLeftoverCrashJournal();
            bool openTrustCenterOnStart = _hasLeftoverCrashJournal;
            bool autoRestoredOnStart = false;
            if (_hasLeftoverCrashJournal)
            {
                // Stay in Safe Mode (never silently re-hide) and immediately verify/restore the taskbar
                _config.HidePrimaryTaskbar = false;
                _config.HideSecondaryTaskbars = false;
                _config.TrayProxyEnabled = false;
                autoRestoredOnStart = TryAutoRestoreFromCrashJournal();
            }

            RegisterEmergencyHandlers();

            _systemMonitor = new SystemMonitor();
            List<AppEntry> initialApps = AppIndexer.BuildBuiltinApps();

            Action toggleSpotlight = delegate
            {
                if (_spotlight == null || !_config.SpotlightEnabled) return;
                if (_spotlight.IsVisible) _spotlight.Hide();
                else if (!_spotlight.WasJustDeactivated(220)) _spotlight.ShowCentered();
            };

            Action toggleDock = delegate
            {
                if (_dock == null) return;
                if (_dock.IsVisible) _dock.Hide();
                else _dock.Show();
            };

            Action toggleMenuBar = delegate
            {
                if (_menuBar == null) return;
                if (_menuBar.IsVisible)
                {
                    _menuBar.UnregisterTopAppBarSafe();
                    _menuBar.Hide();
                    for (int i = 0; i < _secondaryMenuBars.Count; i++)
                    {
                        try
                        {
                            _secondaryMenuBars[i].UnregisterTopAppBarSafe();
                            _secondaryMenuBars[i].Hide();
                        }
                        catch { }
                    }
                }
                else
                {
                    _menuBar.Show();
                    _menuBar.ApplyConfig(_config, OpenSettingsOnTab);
                    SyncSecondaryMenuBars(false, false);
                }
            };

            Action exitApp = delegate
            {
                Cleanup();
                if (_app != null) _app.Shutdown();
            };

            _toggleSpotlightAction = toggleSpotlight;
            _toggleDockAction = toggleDock;
            _exitAppAction = exitApp;

            _trayInterceptor = new TrayInterceptor(NativeMethods.DebugLoggingEnabled);

            _taskbar = new TaskbarController(
                () => _activeHidePrimary && WatchdogRunning(),
                () => _trayInterceptor.RunWithExplorerPriority(() =>
                    NativeMethods.TryHideTaskbar(
                        _activeMutatedAutoHide ? _originalTaskbarState : -1,
                        _activeMutatedAutoHide,
                        _activeHideSecondaries)),
                () => NativeMethods.EnsureTaskbarHidden(() =>
                    _trayInterceptor.RunWithExplorerPriority(() =>
                        NativeMethods.TryHideTaskbar(
                            _activeMutatedAutoHide ? _originalTaskbarState : -1,
                            _activeMutatedAutoHide,
                            _activeHideSecondaries))),
                () => _trayInterceptor.RunWithExplorerPriority(() =>
                    _activeMutatedAutoHide
                        ? NativeMethods.ForceRestoreTaskbarState(_originalTaskbarState)
                        : NativeMethods.RestoreTaskbarVisibilityOnly()));

            _runtimeActions = BuildRuntimeActions(exitApp);

            Action<bool> onFullscreenChanged = delegate(bool entering)
            {
                if (_dock != null) _dock.SetFullscreenSuppressed(entering);
            };

            _spotlight = new SpotlightWindow(initialApps);
            _menuBar = new MenuBarWindow(_systemMonitor, _trayInterceptor, toggleSpotlight, toggleDock, _taskbar, exitApp, onFullscreenChanged);
            _dock = new DockWindow(toggleSpotlight, toggleMenuBar, exitApp, OnDockConfigChanged, OpenSettingsOnTab);

            // Apply initial config to windows before showing
            _spotlight.ApplyConfig(_config, _runtimeActions);
            _menuBar.ApplyConfig(_config, OpenSettingsOnTab);
            _dock.ApplyConfig(_config);

            // Index AppsFolder (UWP/Store/Win32), Start Menu, Desktop & Registry on an STA background thread
            Thread indexThread = new Thread(delegate()
            {
                try
                {
                    List<AppEntry> indexed = AppIndexer.BuildAppIndex();
                    if (_spotlight != null && Volatile.Read(ref _cleanedUp) == 0)
                    {
                        _spotlight.Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_spotlight != null && Volatile.Read(ref _cleanedUp) == 0)
                                _spotlight.SetApps(indexed);
                        });
                    }
                }
                catch (Exception ex)
                {
                    NativeMethods.LogDebug("IndexThread", ex.Message);
                }
            });
            indexThread.IsBackground = true;
            indexThread.SetApartmentState(ApartmentState.STA);
            indexThread.Start();

            // Ensure top-level MenuBar HWND exists even if MenuBarEnabled == false so WM_HOTKEY
            // and single-instance HWND_BROADCAST messages are always received.
            WindowInteropHelper helper = new WindowInteropHelper(_menuBar);
            _hostHwnd = helper.EnsureHandle();
            HwndSource src = HwndSource.FromHwnd(_hostHwnd);
            if (src != null)
            {
                src.AddHook(delegate(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
                {
                    if (msg == NativeMethods.WM_HOTKEY)
                    {
                        long id = wParam.ToInt64();
                        if (id == HOTKEY_ID)
                        {
                            toggleSpotlight();
                            handled = true;
                        }
                        else if (id == PANIC_HOTKEY_ID)
                        {
                            TriggerPanicRestore(true);
                            handled = true;
                        }
                    }
                    else if (_activateSettingsMsg != 0 && (uint)msg == _activateSettingsMsg)
                    {
                        OpenSettingsOnTab(2);
                        handled = true;
                    }
                    else if (_emergencyRestoreMsg != 0 && (uint)msg == _emergencyRestoreMsg)
                    {
                        TriggerPanicRestore(true);
                        handled = true;
                    }
                    return IntPtr.Zero;
                });
            }

            // Apply taskbar hiding ONLY if explicitly enabled in config (Safe Mode default is false!)
            ApplyTaskbarConfig(_config, true);

            // Show MenuBar first so it registers the top ABE_TOP AppBar cleanly BEFORE any tray proxy starts
            if (_config.MenuBarEnabled)
            {
                _menuBar.Show();
                _menuBar.ApplyConfig(_config, OpenSettingsOnTab);
                SyncSecondaryMenuBars(true, false);
            }
            if (_config.DockEnabled)
            {
                _dock.Show();
            }

            if (!_displayEventsSubscribed)
            {
                SystemEvents.DisplaySettingsChanged += OnProgramDisplaySettingsChanged;
                _displayEventsSubscribed = true;
            }

            // Start TrayInterceptor ONLY when explicitly enabled (0 Shell_TrayWnd proxy spoofing by default!)
            if (_config.TrayProxyEnabled)
            {
                _trayInterceptor.Start();
            }

            ReapplyHotkeys();
            InitializeTrayIcon(toggleSpotlight, toggleMenuBar, toggleDock, exitApp);

            if (_config.SpotlightEnabled && _config.SpotlightHotkeyEnabled && !_spotlightHotkeyRegistered)
            {
                try
                {
                    string hk = NativeMethods.FormatHotkeyDisplay(_config.SpotlightHotkeyModifiers, _config.SpotlightHotkeyKey);
                    _trayIcon.ShowBalloonTip(
                        3500,
                        "Kora",
                        Strings.T(
                            "快捷键 " + hk + " 已被其他程序占用，可在设置与信任中心中修改或通过菜单栏打开聚焦搜索。",
                            "Hotkey " + hk + " is already in use by another app. Change it in Settings & Trust Center or open Spotlight from the Menu Bar."),
                        ToolTipIcon.Info);
                }
                catch { }
            }

            if (autoRestoredOnStart && _trayIcon != null)
            {
                try
                {
                    _trayIcon.ShowBalloonTip(
                        4000,
                        "Kora",
                        Strings.T(
                            "检测到上次异常退出，已自动恢复并校验 Windows 原生任务栏（当前以安全模式运行）。",
                            "Detected an unexpected previous exit. The native Windows taskbar has been automatically restored and verified (running in Safe Mode)."),
                        ToolTipIcon.Info);
                }
                catch { }
            }

            if (openTrustCenterOnStart)
            {
                _app.Dispatcher.BeginInvoke((Action)delegate
                {
                    OpenSettingsOnTab(2);
                });
            }

            _app.Run();
        }

        private static void RegisterEmergencyHandlers()
        {
            AppDomain.CurrentDomain.ProcessExit += delegate
            {
                EmergencyRestoreOnCrash();
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                if (e.IsTerminating) EmergencyRestoreOnCrash();
            };
            _app.SessionEnding += delegate
            {
                Cleanup();
            };
            _app.DispatcherUnhandledException += delegate
            {
                EmergencyRestoreOnCrash();
            };
        }

        private static void EmergencyRestoreOnCrash()
        {
            if (Volatile.Read(ref _cleanedUp) != 0) return;
            if (_trayInterceptor != null) _trayInterceptor.DemoteProxy();
            if (_taskbar != null && (_taskbar.NeedsRestore || _activeHidePrimary || _activeMutatedAutoHide))
            {
                if (_activeMutatedAutoHide && _originalTaskbarState >= 0)
                {
                    NativeMethods.ForceRestoreTaskbarState(_originalTaskbarState);
                }
                else
                {
                    NativeMethods.RestoreTaskbarVisibilityOnly();
                }
            }
        }

        private static KoraRuntimeActions BuildRuntimeActions(Action exitApp)
        {
            return new KoraRuntimeActions
            {
                GetConfig = delegate
                {
                    AppConfig copy = _config != null ? _config.Clone() : new AppConfig();
                    copy.LaunchAtLogin = ConfigStore.IsAutostartEnabled();
                    return copy;
                },
                GetTrustStatus = BuildTrustStatusSnapshot,
                ApplyConfig = ApplyConfigLive,
                RestoreWindowsDefaultsNow = delegate
                {
                    return RestoreWindowsDefaultsNow(true);
                },
                ExitAndRestore = exitApp,
                ResetSettingsAndRestore = ResetSettingsAndRestore,
                PurgeUserDataAndReset = PurgeUserDataAndReset,
                ExportDiagnosticsReport = ExportDiagnosticsReport,
                TestHotkeyAvailable = TestHotkeyAvailable,
                OpenSettingsTab = OpenSettingsOnTab,
                OpenWindowsTaskbarSettings = OpenWindowsTaskbarSettings
            };
        }

        private static void OnDockConfigChanged(AppConfig updated)
        {
            if (updated == null) return;
            ApplyConfigLive(updated);
            if (_settingsWindow != null && _settingsWindow.IsVisible)
            {
                _settingsWindow.RefreshLiveValues();
            }
        }

        private static bool PinnedDockItemsEqual(List<PinnedDockItem> a, List<PinnedDockItem> b)
        {
            int countA = a != null ? a.Count : 0;
            int countB = b != null ? b.Count : 0;
            if (countA != countB) return false;
            for (int i = 0; i < countA; i++)
            {
                PinnedDockItem x = a[i];
                PinnedDockItem y = b[i];
                if (x == null && y == null) continue;
                if (x == null || y == null) return false;
                if (!string.Equals(x.Name, y.Name, StringComparison.Ordinal)
                    || !string.Equals(x.Path, y.Path, StringComparison.Ordinal)
                    || !string.Equals(x.Aumid, y.Aumid, StringComparison.Ordinal)
                    || !string.Equals(x.ShellParsingName, y.ShellParsingName, StringComparison.Ordinal)
                    || !string.Equals(x.ProcessName, y.ProcessName, StringComparison.Ordinal)
                    || !string.Equals(x.Glyph, y.Glyph, StringComparison.Ordinal)
                    || !string.Equals(x.AccentHex, y.AccentHex, StringComparison.Ordinal)
                    || x.IsSpecial != y.IsSpecial)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool StringListsEqual(List<string> a, List<string> b)
        {
            int countA = a != null ? a.Count : 0;
            int countB = b != null ? b.Count : 0;
            if (countA != countB) return false;
            for (int i = 0; i < countA; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
            }
            return true;
        }

        private static bool IsOnlySpotlightMruChange(AppConfig a, AppConfig b)
        {
            if (a == null || b == null) return false;
            return a.OnboardingCompleted == b.OnboardingCompleted
                && string.Equals(a.Language, b.Language, StringComparison.OrdinalIgnoreCase)
                && a.HidePrimaryTaskbar == b.HidePrimaryTaskbar
                && string.Equals(a.TaskbarHideMethod, b.TaskbarHideMethod, StringComparison.OrdinalIgnoreCase)
                && a.HideSecondaryTaskbars == b.HideSecondaryTaskbars
                && a.TrayProxyEnabled == b.TrayProxyEnabled
                && a.MenuBarEnabled == b.MenuBarEnabled
                && a.MenuBarAllMonitors == b.MenuBarAllMonitors
                && a.ReserveTopWorkArea == b.ReserveTopWorkArea
                && a.AdaptiveColorSampling == b.AdaptiveColorSampling
                && a.DockEnabled == b.DockEnabled
                && string.Equals(a.DockMonitorMode, b.DockMonitorMode, StringComparison.OrdinalIgnoreCase)
                && a.DockWindowPreviews == b.DockWindowPreviews
                && a.DockSmartAutoHide == b.DockSmartAutoHide
                && a.DockMagnification == b.DockMagnification
                && Math.Abs(a.DockBaseIconSize - b.DockBaseIconSize) < 0.01
                && a.SpotlightEnabled == b.SpotlightEnabled
                && a.SpotlightHotkeyEnabled == b.SpotlightHotkeyEnabled
                && a.SpotlightHotkeyModifiers == b.SpotlightHotkeyModifiers
                && a.SpotlightHotkeyKey == b.SpotlightHotkeyKey
                && string.Equals(a.SearchEngine, b.SearchEngine, StringComparison.OrdinalIgnoreCase)
                && a.PanicHotkeyEnabled == b.PanicHotkeyEnabled
                && a.LaunchAtLogin == b.LaunchAtLogin
                && a.DebugLogging == b.DebugLogging
                && a.RedactTrayTooltips == b.RedactTrayTooltips
                && PinnedDockItemsEqual(a.PinnedDockItems, b.PinnedDockItems);
        }

        private static void ApplyConfigLive(AppConfig updated)
        {
            if (updated == null || _applyingConfig) return;
            _applyingConfig = true;
            try
            {
                AppConfig prev = _config != null ? _config.Clone() : new AppConfig();
                AppConfig next = updated.Clone();
                next.Normalize();

                bool actualAutostart = ConfigStore.IsAutostartEnabled();
                if (next.LaunchAtLogin == actualAutostart && IsOnlySpotlightMruChange(prev, next))
                {
                    if (!StringListsEqual(prev.SpotlightMruKeys, next.SpotlightMruKeys))
                    {
                        _config = next;
                        if (!_config.IsReadOnlySchema && !_safeModeFlag)
                        {
                            ConfigStore.Save(_config);
                        }
                    }
                    return;
                }

                bool langChanged = !string.Equals(prev.Language, next.Language, StringComparison.OrdinalIgnoreCase);

                // Sync Windows Login autostart only when desired state differs from registry
                if (next.LaunchAtLogin != actualAutostart)
                {
                    string exePath = GetSelfExePath();
                    if (!ConfigStore.SetAutostart(next.LaunchAtLogin, exePath))
                    {
                        next.LaunchAtLogin = ConfigStore.IsAutostartEnabled();
                    }
                }

                Strings.SetLanguage(next.Language);
                NativeMethods.DebugLoggingEnabled = _debugFlag || next.DebugLogging;
                NativeMethods.RedactTrayTooltips = next.RedactTrayTooltips;
                if (_trayInterceptor != null)
                {
                    _trayInterceptor.DebugEnabled = NativeMethods.DebugLoggingEnabled;
                }

                // Live TrayInterceptor toggle (0 Shell_TrayWnd proxy spoofing when disabled!)
                if (_trayInterceptor != null)
                {
                    if (next.TrayProxyEnabled && !_trayInterceptor.IsRunning)
                    {
                        _trayInterceptor.Start();
                    }
                    else if (!next.TrayProxyEnabled && _trayInterceptor.IsRunning)
                    {
                        _trayInterceptor.Stop();
                    }
                }

                // Apply taskbar changes live (Safe Mode <-> Ephemeral <-> Managed Auto-Hide, secondaries)
                ApplyTaskbarConfig(next, false);

                _config = next;
                if (!_config.IsReadOnlySchema)
                {
                    ConfigStore.Save(_config);
                }

                ReapplyHotkeys();

                if (_menuBar != null)
                {
                    _menuBar.ApplyConfig(_config, OpenSettingsOnTab);
                    if (langChanged) _menuBar.ReloadLanguage();
                    if (_config.MenuBarEnabled)
                    {
                        if (!_menuBar.IsVisible) _menuBar.Show();
                    }
                    else
                    {
                        _menuBar.UnregisterTopAppBarSafe();
                        if (_menuBar.IsVisible) _menuBar.Hide();
                    }
                }

                SyncSecondaryMenuBars(false, langChanged);

                if (_dock != null)
                {
                    _dock.ApplyConfig(_config);
                    if (langChanged) _dock.ReloadLanguage();
                    if (_config.DockEnabled)
                    {
                        if (!_dock.IsVisible) _dock.Show();
                    }
                    else
                    {
                        if (_dock.IsVisible) _dock.Hide();
                    }
                }

                if (_spotlight != null)
                {
                    _spotlight.ApplyConfig(_config, _runtimeActions);
                    if (langChanged) _spotlight.ReloadLanguage();
                    if (!_config.SpotlightEnabled && _spotlight.IsVisible)
                    {
                        _spotlight.Hide();
                    }
                }

                RebuildTrayMenu();
            }
            finally
            {
                _applyingConfig = false;
            }
        }

        private static void ApplyTaskbarConfig(AppConfig target, bool notifyOnFallback)
        {
            if (target == null || _taskbar == null) return;

            if (!target.HidePrimaryTaskbar)
            {
                if (_taskbar.IsTaskbarHidden || _taskbar.NeedsRestore || _activeHidePrimary || _activeMutatedAutoHide)
                {
                    RestoreActiveTaskbarAndCleanupWatchdog();
                }
                _activeHidePrimary = false;
                _activeHideSecondaries = false;
                return;
            }

            bool wantManaged = string.Equals(
                target.TaskbarHideMethod,
                AppConfig.MethodKoraManagedAutoHide,
                StringComparison.OrdinalIgnoreCase);
            bool wantSecondaries = target.HideSecondaryTaskbars;

            // Already hidden in the same hiding method: handle secondary monitor toggle live
            if (_activeHidePrimary && _taskbar.IsTaskbarHidden && _activeMutatedAutoHide == wantManaged)
            {
                if (_activeHideSecondaries != wantSecondaries)
                {
                    if (!wantSecondaries)
                    {
                        _trayInterceptor.RunWithExplorerPriority(() => NativeMethods.RestoreSecondaryTaskbars());
                    }
                    _activeHideSecondaries = wantSecondaries;
                    _trayInterceptor.RunWithExplorerPriority(() =>
                        NativeMethods.TryHideTaskbar(
                            _activeMutatedAutoHide ? _originalTaskbarState : -1,
                            _activeMutatedAutoHide,
                            _activeHideSecondaries));
                    WriteActiveSessionJournal(_activeMutatedAutoHide, _activeMutatedAutoHide ? _originalTaskbarState : -1, true, _activeHideSecondaries);
                }
                return;
            }

            // Transitioning between Ephemeral <-> Managed Auto-Hide: restore cleanly first
            if (_taskbar.IsTaskbarHidden || _taskbar.NeedsRestore || _activeHidePrimary || _activeMutatedAutoHide)
            {
                if (!RestoreActiveTaskbarAndCleanupWatchdog())
                {
                    NativeMethods.LogDebug("Taskbar", "Could not restore previous taskbar mode before switching.");
                    return;
                }
            }

            if (wantManaged)
            {
                string stateFile = NativeMethods.GetStateFilePath();
                bool hadExistingBackup = File.Exists(stateFile);
                _originalTaskbarState = NativeMethods.LoadOrCaptureOriginalTaskbarState(
                    stateFile,
                    () => _trayInterceptor.RunWithExplorerPriority(() => NativeMethods.GetTaskbarState()));

                if (_originalTaskbarState < 0 || !StartWatchdog(NativeMethods.DebugLoggingEnabled, _originalTaskbarState))
                {
                    if (!hadExistingBackup && !_hasLeftoverCrashJournal && _originalTaskbarState >= 0)
                    {
                        NativeMethods.ClearSavedTaskbarStateFile();
                    }
                    target.HidePrimaryTaskbar = false;
                    NativeMethods.LogDebug("Watchdog", "Taskbar snapshot or watchdog unavailable; keeping native taskbar visible.");
                    if (notifyOnFallback && _trayIcon != null)
                    {
                        try
                        {
                            _trayIcon.ShowBalloonTip(
                                4000,
                                "Kora",
                                Strings.T("无法读取任务栏状态或启动恢复守护进程，已保留原生任务栏。", "Could not snapshot taskbar state or start recovery watchdog; keeping native taskbar visible."),
                                ToolTipIcon.Warning);
                        }
                        catch { }
                    }
                    return;
                }

                WriteActiveSessionJournal(true, _originalTaskbarState, true, wantSecondaries);
                _activeMutatedAutoHide = true;
                _activeHideSecondaries = wantSecondaries;
                _activeHidePrimary = true;
                _taskbar.Hide();
                if (!_taskbar.IsTaskbarHidden)
                {
                    RestoreActiveTaskbarAndCleanupWatchdog();
                    target.HidePrimaryTaskbar = false;
                }
            }
            else
            {
                // userAutoHideEphemeral: Zero registry mutation (NEVER calls ABM_SETSTATE / StuckRects3).
                // Starts visibility-only watchdog (-1) so even force-kill restores Shell_TrayWnd visibility cleanly.
                if (!StartWatchdog(NativeMethods.DebugLoggingEnabled, -1))
                {
                    target.HidePrimaryTaskbar = false;
                    NativeMethods.LogDebug("Watchdog", "Visibility watchdog unavailable; keeping native taskbar visible.");
                    return;
                }

                WriteActiveSessionJournal(false, -1, true, wantSecondaries);
                _activeMutatedAutoHide = false;
                _activeHideSecondaries = wantSecondaries;
                _activeHidePrimary = true;
                _taskbar.Hide();
                if (!_taskbar.IsTaskbarHidden)
                {
                    RestoreActiveTaskbarAndCleanupWatchdog();
                    target.HidePrimaryTaskbar = false;
                }
            }
        }

        private static bool RestoreActiveTaskbarAndCleanupWatchdog()
        {
            bool restored = true;
            if (_taskbar != null && (_taskbar.IsTaskbarHidden || _taskbar.NeedsRestore))
            {
                restored = _taskbar.RestoreNow();
            }
            else if (_activeMutatedAutoHide && _originalTaskbarState >= 0)
            {
                restored = _trayInterceptor != null
                    ? _trayInterceptor.RunWithExplorerPriority(() => NativeMethods.ForceRestoreTaskbarState(_originalTaskbarState))
                    : NativeMethods.ForceRestoreTaskbarState(_originalTaskbarState);
            }
            else if (_activeHidePrimary)
            {
                restored = _trayInterceptor != null
                    ? _trayInterceptor.RunWithExplorerPriority(() => NativeMethods.RestoreTaskbarVisibilityOnly())
                    : NativeMethods.RestoreTaskbarVisibilityOnly();
            }

            if (restored)
            {
                bool wasMutated = _activeMutatedAutoHide;
                _activeHidePrimary = false;
                _activeMutatedAutoHide = false;
                _activeHideSecondaries = false;

                if (!_hasLeftoverCrashJournal)
                {
                    if (wasMutated) NativeMethods.ClearSavedTaskbarStateFile();
                    ConfigStore.ClearSessionJournal();
                }
                StopWatchdog();
            }
            return restored;
        }

        private static bool RestoreWindowsDefaultsNow(bool updateConfigToSafeMode)
        {
            if (_trayInterceptor != null && _trayInterceptor.IsRunning)
            {
                _trayInterceptor.Stop();
            }

            NativeMethods.DemoteNonExplorerTrayProxies();

            bool restored = RestoreActiveTaskbarAndCleanupWatchdog();

            // Also recover any leftover crash journal or legacy state snapshot cleanly
            if (_hasLeftoverCrashJournal || File.Exists(NativeMethods.GetStateFilePath()) || ConfigStore.LoadSessionJournal() != null)
            {
                int restoreState = -1;
                bool needsStateRestore = false;

                if (_leftoverJournal != null && _leftoverJournal.MutatedAutoHide
                    && _leftoverJournal.OriginalTaskbarState >= 0 && _leftoverJournal.OriginalTaskbarState <= 3)
                {
                    restoreState = _leftoverJournal.OriginalTaskbarState;
                    needsStateRestore = true;
                }
                else if (_leftoverLegacyState >= 0 && _leftoverLegacyState <= 3)
                {
                    restoreState = _leftoverLegacyState;
                    needsStateRestore = true;
                }
                else if (_originalTaskbarState >= 0 && _originalTaskbarState <= 3 && File.Exists(NativeMethods.GetStateFilePath()))
                {
                    restoreState = _originalTaskbarState;
                    needsStateRestore = true;
                }

                if (needsStateRestore)
                {
                    restored = NativeMethods.ForceRestoreTaskbarStateWithRetry(restoreState, 5, 250);
                }
                else
                {
                    bool restoreSec = _leftoverJournal != null && _leftoverJournal.HidSecondaryTaskbars;
                    restored = NativeMethods.RestoreTaskbarVisibilityOnly(restoreSec);
                }

                if (restored)
                {
                    _hasLeftoverCrashJournal = false;
                    _leftoverJournal = null;
                    _leftoverLegacyState = -1;
                    NativeMethods.ClearSavedTaskbarStateFile();
                    ConfigStore.ClearSessionJournal();
                }
            }

            if (restored)
            {
                StopWatchdog();
            }

            if (updateConfigToSafeMode && _config != null)
            {
                _config.HidePrimaryTaskbar = false;
                _config.HideSecondaryTaskbars = false;
                _config.TrayProxyEnabled = false;
                if (!_config.IsReadOnlySchema)
                {
                    ConfigStore.Save(_config);
                }
                if (_menuBar != null) _menuBar.ApplyConfig(_config, OpenSettingsOnTab);
                SyncSecondaryMenuBars(false, false);
                if (_dock != null) _dock.ApplyConfig(_config);
                if (_spotlight != null) _spotlight.ApplyConfig(_config, _runtimeActions);
                if (_settingsWindow != null && _settingsWindow.IsVisible) _settingsWindow.RefreshLiveValues();
                RebuildTrayMenu();
            }

            return restored;
        }

        private static void TriggerPanicRestore(bool openTrustCenter)
        {
            RestoreWindowsDefaultsNow(true);
            if (openTrustCenter)
            {
                OpenSettingsOnTab(2);
            }
        }

        private static void ResetSettingsAndRestore()
        {
            RestoreWindowsDefaultsNow(true);
            ConfigStore.SetAutostart(false, null);
            AppConfig fresh = new AppConfig();
            fresh.OnboardingCompleted = true;
            ApplyConfigLive(fresh);
        }

        private static void PurgeUserDataAndReset()
        {
            // Never delete rollback journal or backup before verifying taskbar restoration!
            bool restored = RestoreWindowsDefaultsNow(false);
            if (!restored) return;

            ConfigStore.PurgeUserData();

            AppConfig safeDefaults = new AppConfig();
            safeDefaults.OnboardingCompleted = false;
            _config = safeDefaults;

            Strings.SetLanguage(_config.Language);
            NativeMethods.DebugLoggingEnabled = _debugFlag;
            NativeMethods.RedactTrayTooltips = true;
            if (_trayInterceptor != null) _trayInterceptor.DebugEnabled = _debugFlag;

            ReapplyHotkeys();
            if (_menuBar != null)
            {
                _menuBar.ApplyConfig(_config, OpenSettingsOnTab);
                _menuBar.ReloadLanguage();
                if (!_menuBar.IsVisible) _menuBar.Show();
            }
            SyncSecondaryMenuBars(false, true);
            if (_dock != null)
            {
                _dock.ApplyConfig(_config);
                _dock.ReloadLanguage();
                if (!_dock.IsVisible) _dock.Show();
            }
            if (_spotlight != null)
            {
                _spotlight.ApplyConfig(_config, _runtimeActions);
                _spotlight.ReloadLanguage();
            }
            RebuildTrayMenu();
        }

        private static void OpenSettingsOnTab(int tabIndex)
        {
            if (_app == null) return;
            Action show = delegate
            {
                if (Volatile.Read(ref _cleanedUp) != 0) return;
                if (_settingsWindow == null)
                {
                    _settingsWindow = new SettingsWindow(_runtimeActions);
                }
                _settingsWindow.ShowOnTab(tabIndex);
            };
            if (_app.Dispatcher.CheckAccess()) show();
            else _app.Dispatcher.BeginInvoke(show);
        }

        private static void OpenWindowsTaskbarSettings()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:taskbar") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Settings", "Could not open ms-settings:taskbar: " + ex.Message);
            }
        }

        private static void ReapplyHotkeys()
        {
            if (_hostHwnd == IntPtr.Zero) return;

            if (_spotlightHotkeyRegistered)
            {
                NativeMethods.UnregisterHotKey(_hostHwnd, HOTKEY_ID);
                _spotlightHotkeyRegistered = false;
            }
            if (_config != null && _config.SpotlightEnabled && _config.SpotlightHotkeyEnabled
                && _config.SpotlightHotkeyModifiers != 0u && _config.SpotlightHotkeyKey != 0u)
            {
                _spotlightHotkeyRegistered = NativeMethods.RegisterHotKey(
                    _hostHwnd, HOTKEY_ID, _config.SpotlightHotkeyModifiers, _config.SpotlightHotkeyKey);
            }

            if (_panicHotkeyRegistered)
            {
                NativeMethods.UnregisterHotKey(_hostHwnd, PANIC_HOTKEY_ID);
                _panicHotkeyRegistered = false;
            }
            if (_config != null && _config.PanicHotkeyEnabled)
            {
                _panicHotkeyRegistered = NativeMethods.RegisterHotKey(
                    _hostHwnd,
                    PANIC_HOTKEY_ID,
                    NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT,
                    NativeMethods.VK_R);
            }
        }

        private static bool TestHotkeyAvailable(uint modifiers, uint vk)
        {
            if (modifiers == 0u || vk == 0u) return false;

            // Already registered by Kora itself as our active Spotlight hotkey
            if (_spotlightHotkeyRegistered && _config != null
                && _config.SpotlightHotkeyModifiers == modifiers && _config.SpotlightHotkeyKey == vk)
            {
                return true;
            }

            // Reserved for Kora's emergency Panic Restore hotkey when active
            if (_panicHotkeyRegistered
                && modifiers == (NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT)
                && vk == NativeMethods.VK_R)
            {
                return false;
            }

            IntPtr target = _hostHwnd;
            bool ok = NativeMethods.RegisterHotKey(target, TEST_HOTKEY_ID, modifiers, vk);
            if (ok)
            {
                NativeMethods.UnregisterHotKey(target, TEST_HOTKEY_ID);
            }
            return ok;
        }

        private static string GetAppVersionString()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                object[] attrs = asm.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
                if (attrs != null && attrs.Length > 0)
                {
                    AssemblyInformationalVersionAttribute info = attrs[0] as AssemblyInformationalVersionAttribute;
                    if (info != null && !string.IsNullOrWhiteSpace(info.InformationalVersion))
                        return info.InformationalVersion;
                }
                Version v = asm.GetName().Version;
                if (v != null) return v.Major + "." + v.Minor + "." + v.Build;
            }
            catch { }
            return "1.1.0";
        }

        private static string DescribeTaskbarState(int state)
        {
            if (state < 0) return Strings.T("未知", "Unknown");
            return (state & NativeMethods.ABS_AUTOHIDE) != 0
                ? Strings.T("自动隐藏", "Auto-Hide")
                : Strings.T("常驻显示", "Always Visible");
        }

        private static TrustStatusSnapshot BuildTrustStatusSnapshot()
        {
            bool autoHide = _trayInterceptor != null
                ? _trayInterceptor.RunWithExplorerPriority(() => NativeMethods.IsTaskbarAutoHideEnabled())
                : NativeMethods.IsTaskbarAutoHideEnabled();

            string primaryStatus;
            if (_taskbar != null && _taskbar.IsTaskbarHidden)
            {
                primaryStatus = _activeMutatedAutoHide
                    ? Strings.T(
                        "自动隐藏接管中（原始状态：" + DescribeTaskbarState(_originalTaskbarState) + "）",
                        "Managed Auto-Hide active (original: " + DescribeTaskbarState(_originalTaskbarState) + ")")
                    : Strings.T(
                        "内存级隐藏（零注册表写入）",
                        "Ephemeral RAM-only hide (Zero registry writes)");
            }
            else
            {
                primaryStatus = autoHide
                    ? Strings.T("未修改（Windows 原生自动隐藏）", "Untouched (Windows native Auto-Hide)")
                    : Strings.T("未修改（Windows 原生常驻）", "Untouched (Windows native Always Visible)");
            }

            int hiddenSec = NativeMethods.CountHiddenSecondaryTaskbars();
            int totalSec = NativeMethods.CountExplorerSecondaryTaskbars();
            string secStatus;
            if (hiddenSec > 0)
            {
                secStatus = Strings.T("已隐藏（" + hiddenSec + " 块副屏）", "Hidden (" + hiddenSec + " secondary monitor(s))");
            }
            else if (totalSec > 0)
            {
                secStatus = Strings.T("未修改（" + totalSec + " 块副屏正常显示）", "Untouched (" + totalSec + " secondary visible)");
            }
            else
            {
                secStatus = Strings.T("未修改（单屏环境）", "Untouched (Single display)");
            }

            string appBarStatus;
            if (_menuBar != null && _menuBar.IsVisible && _menuBar.IsAppBarRegistered)
            {
                appBarStatus = Strings.T("已预留顶部 30 DIP（退出自动释放）", "Top 30 DIP reserved (freed on exit)");
            }
            else if (_menuBar != null && _menuBar.IsVisible)
            {
                appBarStatus = Strings.T("浮动覆盖（未修改工作区）", "Floating overlay (Work area untouched)");
            }
            else
            {
                appBarStatus = Strings.T("未占用（菜单栏已隐藏）", "Not reserved (Menu Bar hidden)");
            }

            string trayStatus;
            if (_trayInterceptor != null && _trayInterceptor.IsRunning)
            {
                int count = _trayInterceptor.CapturedCount;
                trayStatus = Strings.T(
                    "运行中（已捕获 " + count + " 个图标 · 零 DLL 注入）",
                    "Active (" + count + " icons captured · Zero DLL injection)");
            }
            else
            {
                trayStatus = Strings.T("未启用（原生系统托盘完全独立）", "Disabled (Native system tray untouched)");
            }

            string spotlightStatus;
            if (_config == null || !_config.SpotlightEnabled || !_config.SpotlightHotkeyEnabled)
            {
                spotlightStatus = Strings.T("已禁用", "Disabled");
            }
            else
            {
                string hk = NativeMethods.FormatHotkeyDisplay(_config.SpotlightHotkeyModifiers, _config.SpotlightHotkeyKey);
                spotlightStatus = _spotlightHotkeyRegistered
                    ? Strings.T(hk + "（已就绪）", hk + " (Active)")
                    : Strings.T(hk + "（被其他程序占用）", hk + " (Conflict)");
            }

            string panicStatus;
            if (_config == null || !_config.PanicHotkeyEnabled)
            {
                panicStatus = Strings.T("已禁用", "Disabled");
            }
            else
            {
                panicStatus = _panicHotkeyRegistered
                    ? Strings.T("Ctrl+Alt+Shift+R（就绪）", "Ctrl+Alt+Shift+R (Ready)")
                    : Strings.T("Ctrl+Alt+Shift+R（注册冲突）", "Ctrl+Alt+Shift+R (Conflict)");
            }

            string watchdogStatus;
            if (WatchdogRunning())
            {
                int pid = 0;
                try { pid = _watchdog.Id; } catch { }
                watchdogStatus = Strings.T("运行中（PID " + pid + "）", "Running (PID " + pid + ")");
            }
            else
            {
                watchdogStatus = Strings.T("未运行（零子进程）", "Not running (0 child processes)");
            }

            string dataDir = ConfigStore.GetDataDirectory();
            string filesSummary = BuildLocalFilesSummary(dataDir);

            string crashSummary = "";
            if (_hasLeftoverCrashJournal)
            {
                int saved = -1;
                if (_leftoverJournal != null && _leftoverJournal.OriginalTaskbarState >= 0)
                    saved = _leftoverJournal.OriginalTaskbarState;
                else if (_leftoverLegacyState >= 0)
                    saved = _leftoverLegacyState;

                string origDesc = saved >= 0 ? DescribeTaskbarState(saved) : Strings.T("原状态", "Previous state");
                string curDesc = autoHide ? Strings.T("自动隐藏", "Auto-Hide") : Strings.T("常驻显示", "Always Visible");
                crashSummary = Strings.T(
                    "检测到上次 Kora 异常退出遗留的恢复日志（原始任务栏：" + origDesc + "，当前：" + curDesc + "）。本次已自动以安全模式启动，请点击一键还原。",
                    "Detected a leftover recovery journal from an abnormal Kora exit (original taskbar: " + origDesc + ", current: " + curDesc + "). Started in Safe Mode; click Restore to verify and clean up.");
            }

            return new TrustStatusSnapshot
            {
                PrimaryTaskbarStatus = primaryStatus,
                SecondaryTaskbarStatus = secStatus,
                AppBarStatus = appBarStatus,
                TrayProxyStatus = trayStatus,
                SpotlightHotkeyStatus = spotlightStatus,
                PanicHotkeyStatus = panicStatus,
                WatchdogStatus = watchdogStatus,
                DataDirectory = dataDir,
                LocalFilesSummary = filesSummary,
                HasLeftoverCrashJournal = _hasLeftoverCrashJournal,
                CrashJournalSummary = crashSummary,
                IsTaskbarModifiedByKora = (_taskbar != null && (_taskbar.IsTaskbarHidden || _taskbar.NeedsRestore)) || _activeMutatedAutoHide || _hasLeftoverCrashJournal,
                IsWindowsAutoHideEnabled = autoHide,
                AppVersion = GetAppVersionString()
            };
        }

        private static string BuildLocalFilesSummary(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    return Strings.T("本地目录尚未创建（零文件写入）", "Data directory not created yet (0 files)");

                FileInfo[] files = new DirectoryInfo(dir).GetFiles();
                if (files.Length == 0)
                    return Strings.T("目录为空", "Directory is empty");

                Array.Sort(files, delegate(FileInfo a, FileInfo b)
                {
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });

                List<string> items = new List<string>();
                for (int i = 0; i < files.Length; i++)
                {
                    string sizeText = files[i].Length >= 1024
                        ? (files[i].Length / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB"
                        : files[i].Length + " B";
                    items.Add(files[i].Name + " (" + sizeText + ")");
                }
                return string.Join(", ", items.ToArray());
            }
            catch
            {
                return Strings.T("无法读取目录列表", "Unable to list files");
            }
        }

        private static string RedactSensitiveText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            string result = text;
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(userProfile))
            {
                result = ReplaceOrdinalIgnoreCase(result, userProfile, "<USERPROFILE>");
            }
            string userName = Environment.UserName;
            if (!string.IsNullOrEmpty(userName) && userName.Length >= 3)
            {
                result = ReplaceOrdinalIgnoreCase(result, "\\" + userName + "\\", "\\<USER>\\");
            }
            return result;
        }

        private static string ReplaceOrdinalIgnoreCase(string source, string oldValue, string newValue)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(oldValue)) return source;
            int idx = source.IndexOf(oldValue, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return source;
            StringBuilder sb = new StringBuilder(source.Length);
            int pos = 0;
            while (idx >= 0)
            {
                sb.Append(source, pos, idx - pos);
                sb.Append(newValue);
                pos = idx + oldValue.Length;
                idx = source.IndexOf(oldValue, pos, StringComparison.OrdinalIgnoreCase);
            }
            sb.Append(source, pos, source.Length - pos);
            return sb.ToString();
        }

        private static void AppendTailLogLines(StringBuilder sb, string filePath, string title, int maxLines)
        {
            sb.AppendLine("--- " + title + " ---");
            try
            {
                if (!File.Exists(filePath))
                {
                    sb.AppendLine("(not present)");
                    return;
                }
                string[] allLines = File.ReadAllLines(filePath);
                int start = Math.Max(0, allLines.Length - maxLines);
                for (int i = start; i < allLines.Length; i++)
                {
                    sb.AppendLine(RedactSensitiveText(allLines[i]));
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("(unreadable: " + ex.Message + ")");
            }
        }

        private static string ExportDiagnosticsReport()
        {
            try
            {
                TrustStatusSnapshot status = BuildTrustStatusSnapshot();
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("============================================================");
                sb.AppendLine("Kora Redacted Diagnostics Report");
                sb.AppendLine("Generated (UTC): " + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                sb.AppendLine("Version: " + status.AppVersion);
                sb.AppendLine("OS: " + Environment.OSVersion.VersionString + " (64-bit OS: " + Environment.Is64BitOperatingSystem + ", 64-bit Proc: " + Environment.Is64BitProcess + ")");
                sb.AppendLine("CLR: " + Environment.Version);

                int pxW = NativeMethods.GetSystemMetrics(0);
                int pxH = NativeMethods.GetSystemMetrics(1);
                double dipW = SystemParameters.PrimaryScreenWidth;
                double dipH = SystemParameters.PrimaryScreenHeight;
                double dpiScale = dipW > 0 ? (pxW / dipW) : 1.0;
                sb.AppendLine("Primary Screen: " + pxW + "x" + pxH + " px / "
                    + dipW.ToString("0.#", CultureInfo.InvariantCulture) + "x" + dipH.ToString("0.#", CultureInfo.InvariantCulture)
                    + " DIP (scale=" + dpiScale.ToString("0.00", CultureInfo.InvariantCulture) + ")");
                sb.AppendLine();

                sb.AppendLine("[Configuration]");
                if (_config != null)
                {
                    sb.AppendLine("SchemaVersion: " + _config.SchemaVersion + " (ReadOnly=" + _config.IsReadOnlySchema + ")");
                    sb.AppendLine("Language: " + _config.Language + " (IsEnglish=" + Strings.IsEnglish + ")");
                    sb.AppendLine("HidePrimaryTaskbar: " + _config.HidePrimaryTaskbar + " (Method=" + _config.TaskbarHideMethod + ")");
                    sb.AppendLine("HideSecondaryTaskbars: " + _config.HideSecondaryTaskbars);
                    sb.AppendLine("TrayProxyEnabled: " + _config.TrayProxyEnabled);
                    sb.AppendLine("MenuBarEnabled: " + _config.MenuBarEnabled + ", AllMonitors: " + _config.MenuBarAllMonitors + ", ReserveTopWorkArea: " + _config.ReserveTopWorkArea + ", AdaptiveColorSampling: " + _config.AdaptiveColorSampling);
                    sb.AppendLine("DockEnabled: " + _config.DockEnabled + ", MonitorMode: " + _config.DockMonitorMode + ", WindowPreviews: " + _config.DockWindowPreviews + ", SmartAutoHide: " + _config.DockSmartAutoHide + ", Magnification: " + _config.DockMagnification + ", BaseIconSize: " + _config.DockBaseIconSize.ToString("0.#", CultureInfo.InvariantCulture) + ", PinnedCount: " + (_config.PinnedDockItems != null ? _config.PinnedDockItems.Count : 0));
                    sb.AppendLine("SpotlightEnabled: " + _config.SpotlightEnabled + ", HotkeyEnabled: " + _config.SpotlightHotkeyEnabled + ", Hotkey: " + NativeMethods.FormatHotkeyDisplay(_config.SpotlightHotkeyModifiers, _config.SpotlightHotkeyKey) + ", SearchEngine: " + _config.SearchEngine);
                    sb.AppendLine("PanicHotkeyEnabled: " + _config.PanicHotkeyEnabled + ", LaunchAtLogin: " + _config.LaunchAtLogin + ", DebugLogging: " + _config.DebugLogging + ", RedactTrayTooltips: " + _config.RedactTrayTooltips);
                }
                sb.AppendLine();

                sb.AppendLine("[Live Trust Status]");
                sb.AppendLine("PrimaryTaskbar: " + status.PrimaryTaskbarStatus);
                sb.AppendLine("SecondaryTaskbars: " + status.SecondaryTaskbarStatus);
                sb.AppendLine("AppBar: " + status.AppBarStatus);
                sb.AppendLine("TrayProxy: " + status.TrayProxyStatus);
                sb.AppendLine("SpotlightHotkey: " + status.SpotlightHotkeyStatus);
                sb.AppendLine("PanicHotkey: " + status.PanicHotkeyStatus);
                sb.AppendLine("Watchdog: " + status.WatchdogStatus);
                sb.AppendLine("WindowsAutoHideEnabled: " + status.IsWindowsAutoHideEnabled);
                sb.AppendLine("HasLeftoverCrashJournal: " + status.HasLeftoverCrashJournal);
                sb.AppendLine("DataDirectory: " + RedactSensitiveText(status.DataDirectory));
                sb.AppendLine("LocalFiles: " + status.LocalFilesSummary);
                sb.AppendLine();

                string dir = ConfigStore.GetDataDirectory();
                AppendTailLogLines(sb, Path.Combine(dir, "kora-debug.log"), "kora-debug.log (last 200 lines)", 200);
                sb.AppendLine();
                AppendTailLogLines(sb, Path.Combine(dir, "tray-debug.log"), "tray-debug.log (last 200 lines)", 200);

                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string fileName = "Kora-Diagnostics-" + stamp + ".txt";
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string outPath;
                if (!string.IsNullOrEmpty(desktop) && Directory.Exists(desktop))
                {
                    outPath = Path.Combine(desktop, fileName);
                }
                else
                {
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    outPath = Path.Combine(dir, fileName);
                }

                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
                return outPath;
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Diagnostics", "Export failed: " + ex.Message);
                return null;
            }
        }

        private static void InitializeTrayIcon(Action toggleSpotlight, Action toggleMenuBar, Action toggleDock, Action exitApp)
        {
            _trayIcon = new NotifyIcon();
            try
            {
                string exePath = GetSelfExePath();
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    _ownedTrayIcon = Icon.ExtractAssociatedIcon(exePath);
                }
            }
            catch { }
            _trayIcon.Icon = _ownedTrayIcon ?? SystemIcons.Application;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { toggleSpotlight(); };

            _trayMenu = new ContextMenuStrip();
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayMenu.Tag = new Action[] { toggleSpotlight, toggleMenuBar, toggleDock, exitApp };
            RebuildTrayMenu();
        }

        private static void RebuildTrayMenu()
        {
            if (_trayIcon == null || _trayMenu == null) return;
            Action[] actions = _trayMenu.Tag as Action[];
            if (actions == null || actions.Length < 4) return;
            Action toggleSpotlight = actions[0];
            Action toggleMenuBar = actions[1];
            Action toggleDock = actions[2];
            Action exitApp = actions[3];

            string hk = (_config != null && _config.SpotlightEnabled && _config.SpotlightHotkeyEnabled)
                ? NativeMethods.FormatHotkeyDisplay(_config.SpotlightHotkeyModifiers, _config.SpotlightHotkeyKey)
                : "";
            string tip = string.IsNullOrEmpty(hk)
                ? Strings.T("Kora 桌面工具栏", "Kora Desktop Shell")
                : Strings.T("Kora (" + hk + " 聚焦搜索)", "Kora (" + hk + " Spotlight)");
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            try { _trayIcon.Text = tip; } catch { }

            _trayMenu.Items.Clear();
            string spotlightLabel = string.IsNullOrEmpty(hk)
                ? Strings.T("聚焦搜索", "Spotlight Search")
                : Strings.T("聚焦搜索 (" + hk + ")", "Spotlight Search (" + hk + ")");
            _trayMenu.Items.Add(spotlightLabel, null, delegate { toggleSpotlight(); });
            _trayMenu.Items.Add(Strings.T("设置与信任中心…", "Settings & Trust Center…"), null, delegate { OpenSettingsOnTab(2); });
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(Strings.T("显示 / 隐藏顶部菜单栏", "Show / Hide Menu Bar"), null, delegate { toggleMenuBar(); });
            _trayMenu.Items.Add(Strings.T("显示 / 隐藏底部 Dock", "Show / Hide Dock"), null, delegate { toggleDock(); });
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(Strings.T("紧急恢复任务栏 (Ctrl+Alt+Shift+R)", "Emergency Restore Taskbar (Ctrl+Alt+Shift+R)"), null, delegate { TriggerPanicRestore(true); });
            _trayMenu.Items.Add(Strings.T("退出 Kora（恢复原生任务栏）", "Quit Kora (Restore Native Taskbar)"), null, delegate { exitApp(); });
        }

        private static void DetectLeftoverCrashJournal()
        {
            _hasLeftoverCrashJournal = false;
            _leftoverJournal = null;
            _leftoverLegacyState = -1;

            SessionJournal journal = ConfigStore.LoadSessionJournal();
            if (journal != null && IsJournalFromDeadProcess(journal))
            {
                _hasLeftoverCrashJournal = true;
                _leftoverJournal = journal;
                if (journal.OriginalTaskbarState >= 0 && journal.OriginalTaskbarState <= 3)
                {
                    _originalTaskbarState = journal.OriginalTaskbarState;
                }
                return;
            }

            string legacyPath = NativeMethods.GetStateFilePath();
            if (File.Exists(legacyPath))
            {
                _hasLeftoverCrashJournal = true;
                try
                {
                    string raw = File.ReadAllText(legacyPath).Trim();
                    int saved;
                    if (int.TryParse(raw, out saved) && saved >= 0 && saved <= 3)
                    {
                        _leftoverLegacyState = saved;
                        _originalTaskbarState = saved;
                    }
                }
                catch { }
            }
        }

        private static bool TryAutoRestoreFromCrashJournal()
        {
            if (!_hasLeftoverCrashJournal) return false;
            try
            {
                NativeMethods.DemoteNonExplorerTrayProxies();

                int restoreState = -1;
                bool needsStateRestore = false;
                if (_leftoverJournal != null && _leftoverJournal.MutatedAutoHide
                    && _leftoverJournal.OriginalTaskbarState >= 0 && _leftoverJournal.OriginalTaskbarState <= 3)
                {
                    restoreState = _leftoverJournal.OriginalTaskbarState;
                    needsStateRestore = true;
                }
                else if (_leftoverLegacyState >= 0 && _leftoverLegacyState <= 3)
                {
                    restoreState = _leftoverLegacyState;
                    needsStateRestore = true;
                }

                bool restored;
                if (needsStateRestore)
                {
                    restored = NativeMethods.ForceRestoreTaskbarStateWithRetry(restoreState, 5, 200);
                }
                else
                {
                    bool restoreSec = _leftoverJournal != null && _leftoverJournal.HidSecondaryTaskbars;
                    restored = NativeMethods.RestoreTaskbarVisibilityOnly(restoreSec);
                }

                if (restored)
                {
                    NativeMethods.ClearSavedTaskbarStateFile();
                    ConfigStore.ClearSessionJournal();
                    _hasLeftoverCrashJournal = false;
                    _leftoverJournal = null;
                    _leftoverLegacyState = -1;
                    NativeMethods.LogDebug("Recovery", "Auto-restored native taskbar from leftover crash journal on startup.");
                }
                else
                {
                    NativeMethods.LogDebug("Recovery", "Startup auto-restore could not verify Explorer taskbar; preserving crash journal.");
                }
                return restored;
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Recovery", "TryAutoRestoreFromCrashJournal error: " + ex.Message);
                return false;
            }
        }

        private static bool IsJournalFromDeadProcess(SessionJournal journal)
        {
            if (journal == null) return false;
            if (journal.OwnerPid <= 0) return true;
            try
            {
                int myPid;
                using (Process self = Process.GetCurrentProcess()) { myPid = self.Id; }
                if (journal.OwnerPid == myPid) return false;

                using (Process owner = Process.GetProcessById(journal.OwnerPid))
                {
                    if (owner.HasExited) return true;
                    if (journal.OwnerStartTicksUtc != 0 && owner.StartTime.ToFileTimeUtc() != journal.OwnerStartTicksUtc)
                    {
                        return true;
                    }
                    return false;
                }
            }
            catch
            {
                return true;
            }
        }

        private static void WriteActiveSessionJournal(bool mutatedAutoHide, int originalState, bool hidPrimary, bool hidSecondaries)
        {
            try
            {
                int pid;
                long startTicks;
                using (Process self = Process.GetCurrentProcess())
                {
                    pid = self.Id;
                    startTicks = self.StartTime.ToFileTimeUtc();
                }

                SessionJournal journal = new SessionJournal
                {
                    SchemaVersion = SessionJournal.CurrentSchemaVersion,
                    OwnerPid = pid,
                    OwnerStartTicksUtc = startTicks,
                    StartedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    MutatedAutoHide = mutatedAutoHide,
                    OriginalTaskbarState = originalState,
                    HidPrimaryTaskbar = hidPrimary,
                    HidSecondaryTaskbars = hidSecondaries
                };
                ConfigStore.SaveSessionJournal(journal);
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Journal", "WriteActiveSessionJournal error: " + ex.Message);
            }
        }

        private static int RunCliRestoreTaskbar(bool silent)
        {
            try
            {
                AppConfig cfg = ConfigStore.Load();
                if (cfg != null) Strings.SetLanguage(cfg.Language);
            }
            catch { }

            // Read existing snapshot/journal BEFORE broadcasting to a running Kora instance,
            // so if the running instance restores visibility-only and deletes its journal,
            // this CLI preserves ephemeralOnly / targetState instead of wiping user Auto-Hide.
            SessionJournal preJournal = null;
            string legacyPath = NativeMethods.GetStateFilePath();
            bool hasSaved = false;
            bool ephemeralOnly = false;
            bool restoreSecondaries = false;
            int targetState = -1;

            try
            {
                preJournal = ConfigStore.LoadSessionJournal();
                if (preJournal != null && preJournal.HidSecondaryTaskbars)
                {
                    restoreSecondaries = true;
                }
                if (File.Exists(legacyPath))
                {
                    string raw = File.ReadAllText(legacyPath).Trim();
                    int parsed;
                    if (int.TryParse(raw, out parsed) && parsed >= 0 && parsed <= 3)
                    {
                        targetState = parsed;
                        hasSaved = true;
                    }
                }

                if (!hasSaved && preJournal != null)
                {
                    if (preJournal.MutatedAutoHide && preJournal.OriginalTaskbarState >= 0 && preJournal.OriginalTaskbarState <= 3)
                    {
                        targetState = preJournal.OriginalTaskbarState;
                        hasSaved = true;
                    }
                    else if (!preJournal.MutatedAutoHide)
                    {
                        ephemeralOnly = true;
                    }
                }
            }
            catch { }

            Mutex restoreMutex;
            bool acquired = TryAcquireInstanceMutex(out restoreMutex);
            if (!acquired && _emergencyRestoreMsg != 0)
            {
                // Ask any healthy running Kora instance to stop its proxy/re-hide timer and restore cleanly first
                NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, _emergencyRestoreMsg, IntPtr.Zero, IntPtr.Zero);
                Thread.Sleep(650);
                acquired = TryAcquireInstanceMutex(out restoreMutex);
            }

            try
            {
                NativeMethods.DemoteNonExplorerTrayProxies();

                if (!hasSaved && !ephemeralOnly)
                {
                    // Re-check in case a journal or legacy file was flushed just before we acquired the mutex
                    SessionJournal postJournal = ConfigStore.LoadSessionJournal();
                    if (postJournal != null && postJournal.HidSecondaryTaskbars)
                    {
                        restoreSecondaries = true;
                    }
                    if (File.Exists(legacyPath))
                    {
                        string raw = File.ReadAllText(legacyPath).Trim();
                        int parsed;
                        if (int.TryParse(raw, out parsed) && parsed >= 0 && parsed <= 3)
                        {
                            targetState = parsed;
                            hasSaved = true;
                        }
                    }
                    if (!hasSaved && postJournal != null)
                    {
                        if (postJournal.MutatedAutoHide && postJournal.OriginalTaskbarState >= 0 && postJournal.OriginalTaskbarState <= 3)
                        {
                            targetState = postJournal.OriginalTaskbarState;
                            hasSaved = true;
                        }
                        else if (!postJournal.MutatedAutoHide)
                        {
                            ephemeralOnly = true;
                        }
                    }
                }

                bool useVisibilityOnly = ShouldUseVisibilityOnlyRestore(silent, hasSaved, ephemeralOnly);
                bool forceShowSecondaries = restoreSecondaries || (silent && !ephemeralOnly);
                bool restored = false;
                for (int attempt = 1; attempt <= 10; attempt++)
                {
                    NativeMethods.DemoteNonExplorerTrayProxies();
                    if (useVisibilityOnly)
                    {
                        if (NativeMethods.RestoreTaskbarVisibilityOnly(forceShowSecondaries))
                        {
                            restored = true;
                            break;
                        }
                    }
                    else
                    {
                        if (!hasSaved)
                        {
                            int cur = NativeMethods.GetTaskbarState();
                            if (cur < 0)
                            {
                                if (attempt < 10) Thread.Sleep(400);
                                continue;
                            }
                            targetState = cur & ~NativeMethods.ABS_AUTOHIDE;
                        }
                        if (NativeMethods.ForceRestoreTaskbarState(targetState))
                        {
                            restored = true;
                            break;
                        }
                    }
                    if (attempt < 10) Thread.Sleep(400);
                }

                if (restored)
                {
                    if (!acquired)
                    {
                        acquired = TryAcquireInstanceMutex(out restoreMutex);
                    }
                    // Only clear rollback journals when holding the single-instance mutex;
                    // if another Kora process is still alive/hung, preserve its recovery files.
                    if (ShouldClearRecoveryFilesAfterCliRestore(restored, acquired))
                    {
                        NativeMethods.ClearSavedTaskbarStateFile();
                        ConfigStore.ClearSessionJournal();
                    }
                    if (!silent)
                    {
                        System.Windows.Forms.MessageBox.Show(
                            Strings.T(
                                "Windows 原生任务栏已成功恢复并完成可见性校验。",
                                "The native Windows taskbar has been verified and restored."),
                            "Kora",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                    return 0;
                }
                else
                {
                    if (!silent)
                    {
                        System.Windows.Forms.MessageBox.Show(
                            Strings.T(
                                "未能校验 Windows Explorer 任务栏恢复结果。已保留原有备份日志，请确认资源管理器正在运行后重试。",
                                "Could not verify Windows Explorer taskbar restoration. Existing recovery journals were preserved; please ensure Windows Explorer is running and try again."),
                            "Kora",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }
                    return 1;
                }
            }
            catch (Exception ex)
            {
                if (!silent)
                {
                    try
                    {
                        System.Windows.Forms.MessageBox.Show(
                            Strings.T("恢复任务栏时出错：", "Error while restoring taskbar: ") + ex.Message,
                            "Kora",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                    catch { }
                }
                return 1;
            }
            finally
            {
                if (acquired && restoreMutex != null)
                {
                    try { restoreMutex.ReleaseMutex(); } catch { }
                    restoreMutex.Dispose();
                }
            }
        }

        private static void OnProgramDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (Volatile.Read(ref _cleanedUp) != 0 || _app == null) return;
            try
            {
                _app.Dispatcher.BeginInvoke((Action)delegate
                {
                    if (Volatile.Read(ref _cleanedUp) != 0) return;
                    SyncSecondaryMenuBars(true, false);
                });
            }
            catch { }
        }

        private static void CloseSecondaryMenuBars()
        {
            for (int i = 0; i < _secondaryMenuBars.Count; i++)
            {
                MenuBarWindow bar = _secondaryMenuBars[i];
                if (bar == null) continue;
                try { bar.UnregisterTopAppBarSafe(); } catch { }
                try { bar.ForceClose(); } catch { }
            }
            _secondaryMenuBars.Clear();
        }

        private static void SyncSecondaryMenuBars(bool forceRebuild, bool langChanged)
        {
            if (Volatile.Read(ref _cleanedUp) != 0 || _config == null || !_config.MenuBarEnabled || !_config.MenuBarAllMonitors)
            {
                CloseSecondaryMenuBars();
                return;
            }

            if (_menuBar != null && !_menuBar.IsVisible)
            {
                CloseSecondaryMenuBars();
                return;
            }

            List<NativeMethods.DisplayMonitorInfo> all = NativeMethods.GetAllMonitors();
            List<NativeMethods.DisplayMonitorInfo> secondaries = new List<NativeMethods.DisplayMonitorInfo>();
            for (int i = 0; i < all.Count; i++)
            {
                if (!all[i].IsPrimary)
                {
                    secondaries.Add(all[i]);
                }
            }

            if (secondaries.Count == 0)
            {
                CloseSecondaryMenuBars();
                return;
            }

            if (forceRebuild || _secondaryMenuBars.Count != secondaries.Count)
            {
                CloseSecondaryMenuBars();
                NativeMethods.DisplayMonitorInfo primaryMon = NativeMethods.GetPrimaryMonitor();
                for (int i = 0; i < secondaries.Count; i++)
                {
                    NativeMethods.DisplayMonitorInfo mon = secondaries[i];
                    try
                    {
                        MenuBarWindow secBar = new MenuBarWindow(
                            _systemMonitor,
                            _trayInterceptor,
                            _toggleSpotlightAction,
                            _toggleDockAction,
                            _taskbar,
                            _exitAppAction,
                            null);
                        secBar.SetTargetMonitor(mon);
                        secBar.ApplyConfig(_config, OpenSettingsOnTab);

                        // Under PerMonitorV2 mixed-DPI, align initial WPF origin with primary DPI
                        // and pre-position the hidden HWND in physical pixels before Show() so the
                        // secondary MenuBar never flashes or overlaps the primary monitor.
                        if (mon.BoundsPx.right > mon.BoundsPx.left && mon.BoundsPx.bottom > mon.BoundsPx.top)
                        {
                            double initLeft;
                            double initTop;
                            NativeMethods.ComputeOriginDipForDpi(mon.BoundsPx, primaryMon.DpiX, primaryMon.DpiY, out initLeft, out initTop);
                            secBar.Left = initLeft;
                            secBar.Top = initTop;

                            IntPtr secHwnd = new WindowInteropHelper(secBar).EnsureHandle();
                            double monScaleY = (mon.DpiY >= 48.0) ? (mon.DpiY / 96.0) : 1.0;
                            int barHeightPx = Math.Max(1, (int)Math.Ceiling(secBar.Height * monScaleY));
                            NativeMethods.PositionWindowPhysical(
                                secHwnd,
                                mon.BoundsPx.left,
                                mon.BoundsPx.top,
                                mon.BoundsPx.right - mon.BoundsPx.left,
                                barHeightPx,
                                true);
                        }

                        secBar.Show();
                        secBar.ApplyConfig(_config, OpenSettingsOnTab);
                        _secondaryMenuBars.Add(secBar);
                    }
                    catch (Exception ex)
                    {
                        NativeMethods.LogDebug("MultiMon", "Failed to create secondary MenuBar: " + ex.Message);
                    }
                }
                return;
            }

            for (int i = 0; i < secondaries.Count; i++)
            {
                MenuBarWindow secBar = _secondaryMenuBars[i];
                if (secBar == null) continue;
                try
                {
                    secBar.SetTargetMonitor(secondaries[i]);
                    secBar.ApplyConfig(_config, OpenSettingsOnTab);
                    if (langChanged) secBar.ReloadLanguage();
                    if (!secBar.IsVisible) secBar.Show();
                }
                catch (Exception ex)
                {
                    NativeMethods.LogDebug("MultiMon", "Failed to sync secondary MenuBar: " + ex.Message);
                }
            }
        }

        private static string GetSelfExePath()
        {
            try
            {
                using (Process self = Process.GetCurrentProcess())
                {
                    return self.MainModule.FileName;
                }
            }
            catch
            {
                return null;
            }
        }

        private static void ApplyUnifiedDarkMenuTheme(System.Windows.Application app)
        {
            string xaml =
                "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                "<Style TargetType='ContextMenu'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='SnapsToDevicePixels' Value='True'/>" +
                "<Setter Property='HasDropShadow' Value='True'/>" +
                "<Setter Property='Foreground' Value='#F5FFFFFF'/>" +
                "<Setter Property='FontFamily' Value='Segoe UI, Microsoft YaHei UI'/>" +
                "<Setter Property='FontSize' Value='12.5'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType='ContextMenu'>" +
                "<Border Background='#FA222226' BorderBrush='#28FFFFFF' BorderThickness='0.75' CornerRadius='10' Padding='5' Margin='6'>" +
                "<Border.Effect><DropShadowEffect BlurRadius='20' ShadowDepth='6' Opacity='0.48' Color='Black'/></Border.Effect>" +
                "<StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>" +
                "</Border>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>" +
                "<Style TargetType='MenuItem'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='Foreground' Value='#F2FFFFFF'/>" +
                "<Setter Property='FontFamily' Value='Segoe UI, Microsoft YaHei UI'/>" +
                "<Setter Property='FontSize' Value='12.5'/>" +
                "<Setter Property='Cursor' Value='Hand'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType='MenuItem'>" +
                "<Border x:Name='Bg' Background='Transparent' CornerRadius='6' Padding='10,5,14,5' Margin='0,1,0,1'>" +
                "<Grid>" +
                "<Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>" +
                "<ContentPresenter x:Name='Icon' Grid.Column='0' ContentSource='Icon' Margin='0,0,8,0' VerticalAlignment='Center'/>" +
                "<ContentPresenter Grid.Column='1' ContentSource='Header' RecognizesAccessKey='True' VerticalAlignment='Center'/>" +
                "</Grid>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='Icon' Value='{x:Null}'>" +
                "<Setter TargetName='Icon' Property='Visibility' Value='Collapsed'/>" +
                "</Trigger>" +
                "<Trigger Property='IsHighlighted' Value='True'>" +
                "<Setter TargetName='Bg' Property='Background' Value='#FF0A84FF'/>" +
                "<Setter Property='Foreground' Value='#FFFFFFFF'/>" +
                "</Trigger>" +
                "<Trigger Property='IsEnabled' Value='False'>" +
                "<Setter Property='Foreground' Value='#66FFFFFF'/>" +
                "</Trigger>" +
                "</ControlTemplate.Triggers>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>" +
                "<Style TargetType='ToolTip'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='Foreground' Value='#F2FFFFFF'/>" +
                "<Setter Property='FontFamily' Value='Segoe UI, Microsoft YaHei UI'/>" +
                "<Setter Property='FontSize' Value='11.5'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType='ToolTip'>" +
                "<Border Background='#FA222226' BorderBrush='#28FFFFFF' BorderThickness='0.75' CornerRadius='8' Padding='8,4,8,4'>" +
                "<ContentPresenter/>" +
                "</Border>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>" +
                "<Style x:Key='{x:Static MenuItem.SeparatorStyleKey}' TargetType='Separator'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='SnapsToDevicePixels' Value='True'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType='Separator'>" +
                "<Border Height='1' Background='#1EFFFFFF' Margin='10,4,10,4'/>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>" +
                "<Style TargetType='Separator'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='SnapsToDevicePixels' Value='True'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType='Separator'>" +
                "<Border Height='1' Background='#1EFFFFFF' Margin='10,4,10,4'/>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>" +
                "</ResourceDictionary>";

            try
            {
                System.Windows.ResourceDictionary dict = (System.Windows.ResourceDictionary)System.Windows.Markup.XamlReader.Parse(xaml);
                app.Resources.MergedDictionaries.Add(dict);
            }
            catch { }
        }

        private static bool WatchdogRunning()
        {
            try { return _watchdog != null && !_watchdog.HasExited; }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Watchdog", ex.Message);
                return false;
            }
        }

        private static bool StartWatchdog(bool debugMode, int restoreState)
        {
            try
            {
                StopWatchdog();
                using (Process self = Process.GetCurrentProcess())
                {
                    int myPid = self.Id;
                    long startTicks = self.StartTime.ToFileTimeUtc();
                    string exe = self.MainModule.FileName;
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = exe,
                        Arguments = "--watchdog " + myPid + " " + restoreState + " " + startTicks + (debugMode ? " --debug" : ""),
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    };
                    _watchdog = Process.Start(psi);
                    return WatchdogRunning();
                }
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Watchdog", "StartWatchdog exception: " + ex.Message);
                return false;
            }
        }

        private static void StopWatchdog()
        {
            try
            {
                if (_watchdog != null)
                {
                    if (!_watchdog.HasExited) _watchdog.Kill();
                    _watchdog.Dispose();
                    _watchdog = null;
                }
            }
            catch { }
        }

        private static void RunWatchdog(string pidStr, string stateStr, long expectedStartTicks)
        {
            int targetPid;
            int restoreState;
            if (!int.TryParse(pidStr, out targetPid)) return;
            if (!int.TryParse(stateStr, out restoreState)) return;
            if (restoreState != -1 && (restoreState < 0 || restoreState > 3)) return;

            try
            {
                using (Process parent = Process.GetProcessById(targetPid))
                {
                    // Guard against PID reuse if parent already exited before watchdog started
                    if (expectedStartTicks == 0 || parent.StartTime.ToFileTimeUtc() == expectedStartTicks)
                    {
                        parent.WaitForExit();
                    }
                }
            }
            catch
            {
                // Parent already exited
            }

            // Acquire actual ownership of the single-instance mutex (catching AbandonedMutexException)
            // so a newly launched Kora is not clobbered while an unowned handle can never block recovery.
            // Retry briefly in case the kernel is still finalizing handle cleanup right after force-kill.
            Mutex recovery = null;
            bool gotMutex = false;
            for (int mAttempt = 0; mAttempt < 5; mAttempt++)
            {
                if (TryAcquireInstanceMutex(out recovery))
                {
                    gotMutex = true;
                    break;
                }
                Thread.Sleep(150);
            }
            if (!gotMutex) return;
            try
            {
                NativeMethods.DemoteNonExplorerTrayProxies();
                if (restoreState == -1)
                {
                    // Ephemeral visibility-only restore (ZERO ABM_SETSTATE / StuckRects3 writes)
                    SessionJournal journal = ConfigStore.LoadSessionJournal();
                    bool restoreSec = journal != null && journal.HidSecondaryTaskbars;
                    for (int attempt = 1; attempt <= 15; attempt++)
                    {
                        if (NativeMethods.RestoreTaskbarVisibilityOnly(restoreSec))
                        {
                            ConfigStore.ClearSessionJournal();
                            break;
                        }
                        if (attempt < 15) Thread.Sleep(400);
                    }
                }
                else
                {
                    if (NativeMethods.ForceRestoreTaskbarStateWithRetry(restoreState, 15, 400))
                    {
                        NativeMethods.ClearSavedTaskbarStateFile();
                        ConfigStore.ClearSessionJournal();
                    }
                }
            }
            finally
            {
                try { recovery.ReleaseMutex(); } catch { }
                recovery.Dispose();
            }
        }

        private static void Cleanup()
        {
            if (Interlocked.Exchange(ref _cleanedUp, 1) != 0) return;

            if (_displayEventsSubscribed)
            {
                try { SystemEvents.DisplaySettingsChanged -= OnProgramDisplaySettingsChanged; } catch { }
                _displayEventsSubscribed = false;
            }

            // Dispose tray proxy FIRST so FindWindow("Shell_TrayWnd") resolves directly to Explorer
            // during AppBar removal and taskbar state restoration.
            try { if (_trayInterceptor != null) _trayInterceptor.Dispose(); } catch { }

            try
            {
                if (_menuBar != null)
                {
                    _menuBar.UnregisterTopAppBarSafe();
                }
            }
            catch { }

            try
            {
                for (int i = 0; i < _secondaryMenuBars.Count; i++)
                {
                    if (_secondaryMenuBars[i] != null)
                    {
                        try { _secondaryMenuBars[i].UnregisterTopAppBarSafe(); } catch { }
                    }
                }
            }
            catch { }

            bool restored = true;
            if (_taskbar != null)
            {
                restored = _taskbar.RestoreOnExit(delegate
                {
                    if (_activeMutatedAutoHide && _originalTaskbarState >= 0)
                        StartWatchdog(NativeMethods.DebugLoggingEnabled, _originalTaskbarState);
                    else if (_activeHidePrimary)
                        StartWatchdog(NativeMethods.DebugLoggingEnabled, -1);
                });
                if (restored && !_hasLeftoverCrashJournal)
                {
                    if (_activeMutatedAutoHide) NativeMethods.ClearSavedTaskbarStateFile();
                    if (_activeHidePrimary || _activeMutatedAutoHide) ConfigStore.ClearSessionJournal();
                }
            }

            try
            {
                if (_watchdog != null)
                {
                    if (restored && !_watchdog.HasExited) _watchdog.Kill();
                    _watchdog.Dispose();
                    _watchdog = null;
                }
            }
            catch { }

            try
            {
                if (_hostHwnd != IntPtr.Zero)
                {
                    if (_spotlightHotkeyRegistered) NativeMethods.UnregisterHotKey(_hostHwnd, HOTKEY_ID);
                    if (_panicHotkeyRegistered) NativeMethods.UnregisterHotKey(_hostHwnd, PANIC_HOTKEY_ID);
                }
            }
            catch { }

            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.ContextMenuStrip = null;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }
                if (_trayMenu != null)
                {
                    _trayMenu.Dispose();
                    _trayMenu = null;
                }
                if (_ownedTrayIcon != null)
                {
                    _ownedTrayIcon.Dispose();
                    _ownedTrayIcon = null;
                }
            }
            catch { }

            try { if (_settingsWindow != null) _settingsWindow.ForceClose(); } catch { }
            try { if (_spotlight != null) _spotlight.ForceClose(); } catch { }
            try { if (_dock != null) _dock.ForceClose(); } catch { }
            try { CloseSecondaryMenuBars(); } catch { }
            try { if (_menuBar != null) _menuBar.ForceClose(); } catch { }
            try { StaWorkQueue.Shutdown(); } catch { }
            try
            {
                if (_mutex != null)
                {
                    if (_ownsMutex)
                    {
                        try { _mutex.ReleaseMutex(); } catch { }
                        _ownsMutex = false;
                    }
                    _mutex.Dispose();
                    _mutex = null;
                }
            }
            catch { }
        }
    }
}
