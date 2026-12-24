using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;

namespace Kora
{
    internal static class Program
    {
        private const int HOTKEY_ID = 9001;
        private const string InstanceMutexName = "Kora_SingleInstance_Mutex";
        private static Mutex _mutex;
        private static MenuBarWindow _menuBar;
        private static DockWindow _dock;
        private static SpotlightWindow _spotlight;
        private static TrayInterceptor _trayInterceptor;
        private static NotifyIcon _trayIcon;
        private static Icon _ownedTrayIcon;
        private static System.Windows.Application _app;
        private static Process _watchdog;
        private static TaskbarController _taskbar;
        private static int _originalTaskbarState;
        private static bool _cleanedUp;

        [STAThread]
        public static void Main(string[] args)
        {
            // Watchdog mode: waits for parent Kora PID to exit (even if force-killed!)
            // and immediately restores the native Windows taskbar state & visibility.
            if (args != null && args.Length >= 3 && args[0] == "--watchdog")
            {
                if (args.Length >= 4 && string.Equals(args[3], "--debug", StringComparison.OrdinalIgnoreCase))
                    NativeMethods.DebugLoggingEnabled = true;
                RunWatchdog(args[1], args[2]);
                return;
            }

            bool createdNew;
            _mutex = new Mutex(true, InstanceMutexName, out createdNew);
            if (!createdNew)
            {
                return;
            }

            bool debugMode = Array.Exists(args ?? new string[0],
                arg => string.Equals(arg, "--debug", StringComparison.OrdinalIgnoreCase));
            NativeMethods.DebugLoggingEnabled = debugMode;
            _originalTaskbarState = NativeMethods.LoadOrCaptureOriginalTaskbarState(
                NativeMethods.GetStateFilePath(), NativeMethods.GetTaskbarState);
            AppDomain.CurrentDomain.ProcessExit += delegate
            {
                if (!_cleanedUp) NativeMethods.ForceRestoreTaskbarState(_originalTaskbarState);
            };

            _app = new System.Windows.Application();
            _app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _app.DispatcherUnhandledException += delegate
            {
                NativeMethods.ForceRestoreTaskbarState(_originalTaskbarState);
            };
            ApplyUnifiedDarkMenuTheme(_app);

            SystemMonitor monitor = new SystemMonitor();
            List<AppEntry> initialApps = AppIndexer.BuildBuiltinApps();

            Action toggleSpotlight = delegate
            {
                if (_spotlight == null) return;
                if (_spotlight.IsVisible) _spotlight.Hide();
                else _spotlight.ShowCentered();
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
                if (_menuBar.IsVisible) _menuBar.Hide();
                else _menuBar.Show();
            };

            _taskbar = new TaskbarController(WatchdogRunning,
                () => NativeMethods.TryHideTaskbar(_originalTaskbarState),
                NativeMethods.EnsureTaskbarHidden,
                () => NativeMethods.ForceRestoreTaskbarState(_originalTaskbarState));

            Action exitApp = delegate
            {
                Cleanup();
                _app.Shutdown();
            };

            _trayInterceptor = new TrayInterceptor(debugMode);
            _spotlight = new SpotlightWindow(initialApps);
            _menuBar = new MenuBarWindow(monitor, _trayInterceptor, toggleSpotlight, toggleDock, _taskbar, exitApp);
            _dock = new DockWindow(toggleSpotlight, toggleMenuBar, exitApp);

            // Index Start Menu & Desktop shortcuts in the background so startup is instant
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<AppEntry> indexed = AppIndexer.BuildAppIndex();
                if (_spotlight != null)
                {
                    try
                    {
                        _spotlight.Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_spotlight != null) _spotlight.SetApps(indexed);
                        });
                    }
                    catch { }
                }
            });

            // Start watchdog BEFORE hiding taskbar; if watchdog fails to start, keep native taskbar visible for safety
            bool watchdogStarted = _originalTaskbarState >= 0 && StartWatchdog(debugMode);
            if (watchdogStarted)
            {
                _taskbar.Hide();
            }
            else
            {
                NativeMethods.LogDebug("Watchdog", "Taskbar snapshot or watchdog unavailable; leaving the taskbar visible.");
            }

            // Show MenuBar first so it registers the top ABE_TOP AppBar cleanly BEFORE the tray proxy window is created
            _menuBar.Show();
            _dock.Show();

            // Start lightweight WM_COPYDATA tray interceptor after AppBar is registered
            _trayInterceptor.Start();

            // Register global hotkey Alt + Space on MenuBar HWND
            bool hotkeyRegistered = false;
            IntPtr menuHwnd = new WindowInteropHelper(_menuBar).Handle;
            HwndSource src = HwndSource.FromHwnd(menuHwnd);
            if (src != null)
            {
                src.AddHook(delegate(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
                {
                    if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
                    {
                        toggleSpotlight();
                        handled = true;
                    }
                    return IntPtr.Zero;
                });
                hotkeyRegistered = NativeMethods.RegisterHotKey(menuHwnd, HOTKEY_ID, NativeMethods.MOD_ALT, NativeMethods.VK_SPACE);
            }

            // Tray icon for easy management
            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "Kora (Alt+Space 聚焦搜索)";
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                _ownedTrayIcon = Icon.ExtractAssociatedIcon(exePath);
            }
            catch { }
            _trayIcon.Icon = _ownedTrayIcon ?? SystemIcons.Application;
            _trayIcon.Visible = true;

            if (!watchdogStarted)
            {
                try
                {
                    _trayIcon.ShowBalloonTip(4000, "Kora", "无法读取任务栏状态或启动守护进程，已保留原生任务栏。", ToolTipIcon.Warning);
                }
                catch { }
            }
            else if (!hotkeyRegistered)
            {
                try
                {
                    _trayIcon.ShowBalloonTip(3500, "Kora", "快捷键 Alt+Space 已被其他程序占用，可通过顶部菜单栏或托盘图标打开聚焦搜索。", ToolTipIcon.Info);
                }
                catch { }
            }

            ContextMenuStrip trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("聚焦搜索 (Alt+Space)", null, delegate { toggleSpotlight(); });
            trayMenu.Items.Add("显示 / 隐藏原生任务栏", null, delegate { _taskbar.Toggle(); });
            trayMenu.Items.Add("显示 / 隐藏顶部菜单栏", null, delegate { toggleMenuBar(); });
            trayMenu.Items.Add("显示 / 隐藏底部 Dock", null, delegate { toggleDock(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出 Kora (恢复原生任务栏)", null, delegate { exitApp(); });
            _trayIcon.ContextMenuStrip = trayMenu;
            _trayIcon.DoubleClick += delegate { toggleSpotlight(); };

            _app.Run();
            Cleanup();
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
                "<Border Background='#EE1E212B' BorderBrush='#44FFFFFF' BorderThickness='1' CornerRadius='12' Padding='6' Margin='6'>" +
                "<Border.Effect><DropShadowEffect BlurRadius='18' ShadowDepth='4' Opacity='0.45' Color='Black'/></Border.Effect>" +
                "<StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>" +
                "</Border>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>" +
                "<Style TargetType='MenuItem'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='Foreground' Value='#F0FFFFFF'/>" +
                "<Setter Property='FontFamily' Value='Segoe UI, Microsoft YaHei UI'/>" +
                "<Setter Property='FontSize' Value='12.5'/>" +
                "<Setter Property='Cursor' Value='Hand'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType='MenuItem'>" +
                "<Border x:Name='Bg' Background='Transparent' CornerRadius='7' Padding='10,6,14,6' Margin='0,1,0,1'>" +
                "<Grid>" +
                "<Grid.ColumnDefinitions><ColumnDefinition Width='Auto'/><ColumnDefinition Width='*'/></Grid.ColumnDefinitions>" +
                "<ContentPresenter x:Name='Icon' Grid.Column='0' ContentSource='Icon' Margin='0,0,8,0' VerticalAlignment='Center'/>" +
                "<ContentPresenter Grid.Column='1' ContentSource='Header' RecognizesAccessKey='True' VerticalAlignment='Center'/>" +
                "</Grid>" +
                "</Border>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property='IsHighlighted' Value='True'>" +
                "<Setter TargetName='Bg' Property='Background' Value='#CC2563EB'/>" +
                "</Trigger>" +
                "<Trigger Property='IsEnabled' Value='False'>" +
                "<Setter Property='Foreground' Value='#70FFFFFF'/>" +
                "</Trigger>" +
                "</ControlTemplate.Triggers>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>" +
                "<Style TargetType='ToolTip'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='Foreground' Value='#F0FFFFFF'/>" +
                "<Setter Property='FontFamily' Value='Segoe UI, Microsoft YaHei UI'/>" +
                "<Setter Property='FontSize' Value='11.5'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType='ToolTip'>" +
                "<Border Background='#E61C1F29' BorderBrush='#38FFFFFF' BorderThickness='1' CornerRadius='8' Padding='8,4,8,4'>" +
                "<ContentPresenter/>" +
                "</Border>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>" +
                "<Style TargetType='Separator'>" +
                "<Setter Property='OverridesDefaultStyle' Value='True'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType='Separator'>" +
                "<Border Height='1' Background='#22FFFFFF' Margin='8,5,8,5'/>" +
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

        private static bool StartWatchdog(bool debugMode)
        {
            try
            {
                int myPid = Process.GetCurrentProcess().Id;
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "--watchdog " + myPid + " " + _originalTaskbarState + (debugMode ? " --debug" : ""),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                if (_watchdog != null) _watchdog.Dispose();
                _watchdog = Process.Start(psi);
                return WatchdogRunning();
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("Watchdog", "StartWatchdog exception: " + ex.Message);
                return false;
            }
        }

        private static void RunWatchdog(string pidStr, string stateStr)
        {
            int targetPid;
            int restoreState;
            if (!int.TryParse(pidStr, out targetPid)) return;
            if (!int.TryParse(stateStr, out restoreState) || restoreState < 0 || restoreState > 3) return;

            try
            {
                using (Process parent = Process.GetProcessById(targetPid))
                {
                    parent.WaitForExit();
                }
            }
            catch
            {
                // Parent already exited
            }

            // A newly started instance may already own the taskbar and its backup.
            bool createdNew;
            using (Mutex recovery = new Mutex(true, InstanceMutexName, out createdNew))
            {
                if (!createdNew) return;
                try
                {
                    if (NativeMethods.ForceRestoreTaskbarStateWithRetry(restoreState, 10, 400))
                        NativeMethods.ClearSavedTaskbarStateFile();
                }
                finally { recovery.ReleaseMutex(); }
            }
        }

        private static void Cleanup()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;

            try
            {
                if (_menuBar != null)
                {
                    IntPtr h = new WindowInteropHelper(_menuBar).Handle;
                    if (h != IntPtr.Zero) NativeMethods.UnregisterAppBar(h);
                }
            }
            catch { }

            bool restored = _taskbar.RestoreOnExit(delegate
            {
                if (_originalTaskbarState >= 0) StartWatchdog(NativeMethods.DebugLoggingEnabled);
            });
            if (restored)
            {
                NativeMethods.ClearSavedTaskbarStateFile();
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
                if (_menuBar != null)
                {
                    IntPtr h = new WindowInteropHelper(_menuBar).Handle;
                    if (h != IntPtr.Zero) NativeMethods.UnregisterHotKey(h, HOTKEY_ID);
                }
            }
            catch { }

            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }
                if (_ownedTrayIcon != null)
                {
                    _ownedTrayIcon.Dispose();
                    _ownedTrayIcon = null;
                }
            }
            catch { }

            try { if (_trayInterceptor != null) _trayInterceptor.Dispose(); } catch { }
            try { if (_spotlight != null) _spotlight.ForceClose(); } catch { }
            try { if (_dock != null) _dock.ForceClose(); } catch { }
            try { if (_menuBar != null) _menuBar.ForceClose(); } catch { }
            try
            {
                if (_mutex != null)
                {
                    _mutex.ReleaseMutex();
                    _mutex.Dispose();
                    _mutex = null;
                }
            }
            catch { }
        }
    }
}
