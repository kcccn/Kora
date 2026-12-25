using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Kora
{
    internal class MenuBarWindow : ReusableWindow
    {
        private static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        private static readonly SolidColorBrush BrushDefaultBg = CreateFrozenBrush(0x98, 0x16, 0x18, 0x20);
        private static readonly SolidColorBrush BrushDefaultBorder = CreateFrozenBrush(0x26, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushAdaptedBorderDark = CreateFrozenBrush(0x18, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushAdaptedBorderLight = CreateFrozenBrush(0x16, 0x00, 0x00, 0x00);

        private static readonly SolidColorBrush BrushHoverStrong = CreateFrozenBrush(0x28, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushHoverSoft = CreateFrozenBrush(0x22, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushActiveDarkBg = CreateFrozenBrush(0x38, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushHoverLightBg = CreateFrozenBrush(0x16, 0x00, 0x00, 0x00);
        private static readonly SolidColorBrush BrushActiveLightBg = CreateFrozenBrush(0x24, 0x00, 0x00, 0x00);

        private static readonly SolidColorBrush BrushStatusNormal = CreateFrozenBrush(0x24, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushStatusNormalHover = CreateFrozenBrush(0x34, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushStatusNormalLight = CreateFrozenBrush(0x14, 0x00, 0x00, 0x00);
        private static readonly SolidColorBrush BrushStatusNormalLightHover = CreateFrozenBrush(0x22, 0x00, 0x00, 0x00);

        private static readonly SolidColorBrush BrushStatusWarn = CreateFrozenBrush(0x6E, 0xFF, 0x9F, 0x0A);
        private static readonly SolidColorBrush BrushStatusWarnLight = CreateFrozenBrush(0x38, 0xF5, 0x9E, 0x0B);
        private static readonly SolidColorBrush BrushStatusWarnLightText = CreateFrozenBrush(0xFF, 0x92, 0x40, 0x0E);

        private static readonly SolidColorBrush BrushStatusHigh = CreateFrozenBrush(0x88, 0xFF, 0x45, 0x3A);
        private static readonly SolidColorBrush BrushStatusHighLight = CreateFrozenBrush(0x32, 0xEF, 0x44, 0x44);
        private static readonly SolidColorBrush BrushStatusHighLightText = CreateFrozenBrush(0xFF, 0x99, 0x1B, 0x1B);

        private static readonly SolidColorBrush BrushFgWhite = CreateFrozenBrush(0xFF, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFgWhiteSoft = CreateFrozenBrush(0xE0, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFgDark = CreateFrozenBrush(0xFF, 0x16, 0x19, 0x22);
        private static readonly SolidColorBrush BrushFgDarkSoft = CreateFrozenBrush(0xD8, 0x16, 0x19, 0x22);

        private static readonly SolidColorBrush BrushBatCharging = CreateFrozenBrush(0xFF, 0x30, 0xD1, 0x58);
        private static readonly SolidColorBrush BrushBatSaver = CreateFrozenBrush(0xFF, 0xFF, 0x9F, 0x0A);
        private static readonly SolidColorBrush BrushBatLow = CreateFrozenBrush(0xFF, 0xFF, 0x45, 0x3A);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private readonly SystemMonitor _monitor;
        private readonly TrayInterceptor _trayInterceptor;
        private readonly Action _openSpotlight;
        private readonly Action _toggleDock;
        private readonly TaskbarController _taskbar;
        private readonly Action _exitApp;
        private readonly Action<bool> _onFullscreenChanged;
        private readonly IntPtr _selfPid;

        private Border _logoBtn;
        private Rectangle _logoShellBorder;
        private Rectangle _logoTopBar;
        private Ellipse _logoDiscBack;
        private Ellipse _logoDiscFront;
        private Rectangle _logoDockPill;
        private TextBlock _activeAppText;
        private Border _finderMenuBtn;
        private TextBlock _finderMenuLabel;
        private Border _spotlightMenuBtn;
        private TextBlock _spotlightMenuLabel;
        private Border _taskmgrMenuBtn;
        private TextBlock _taskmgrMenuLabel;
        private Border _dockMenuBtn;
        private TextBlock _dockMenuLabel;
        private Border _searchIconBtn;
        private TextBlock _cpuText;
        private Border _cpuPill;
        private double _lastCpuPct;
        private TextBlock _ramText;
        private Border _ramPill;
        private double _lastRamPct;

        private Border _batBtn;
        private TextBlock _batText;
        private Border _batOutline;
        private Border _batFill;
        private Border _batNub;
        private TextBlock _batBolt;

        private Border _clockBtn;
        private TextBlock _clockText;
        private TextBlock _netIcon;
        private Border _netBtn;
        private bool _lastNetIsWifi;
        private TextBlock _volIcon;
        private TextBlock _volText;
        private Border _volBtn;
        private Border _ccBtn;
        private Border _ccTopCapsule;
        private Border _ccBottomCapsule;
        private Border _ccTopDot;
        private Border _ccBottomDot;
        private Border _trayBtn;

        private DateTime _lastNetCheckUtc = DateTime.MinValue;
        private DateTime _lastAppBarAttemptUtc = DateTime.MinValue;
        private DateTime _brandMenuClosedUtc = DateTime.MinValue;
        private ControlCenterWindow _controlCenter;
        private TrayPopupWindow _trayPopup;
        private CalendarPopupWindow _calendarPopup;
        private Border _rootBorder;
        private readonly List<TextBlock> _strongTextBlocks = new List<TextBlock>();
        private readonly List<TextBlock> _softTextBlocks = new List<TextBlock>();
        private readonly List<KeyValuePair<Border, bool>> _hoverTargets = new List<KeyValuePair<Border, bool>>();
        private readonly HashSet<Border> _activeButtons = new HashSet<Border>();

        private NativeMethods.DisplayMonitorInfo _targetMonitor;
        private bool _hasTargetMonitor;
        private bool _isPrimaryMonitor = true;

        private Action<int> _openSettingsTab;
        private bool _reserveTopWorkArea = true;
        private bool _adaptiveColorSampling;
        private bool _trayProxyEnabled;
        private string _spotlightHotkeyLabel = "Alt+Space";

        private bool _isLightTheme;
        private bool _isAdapted;
        private byte _adaptedR, _adaptedG, _adaptedB;
        private IntPtr _lastSampledFg = IntPtr.Zero;
        private DateTime _lastColorSampleUtc = DateTime.MinValue;
        private int _samplingColor;
        private int _refreshingNetwork;
        private volatile bool _isClosed;
        private DispatcherTimer _timer;
        private DispatcherTimer _colorTimer;
        private bool _appBarRegistered;
        private bool _inFullscreenApp;
        private uint _appBarCallbackMsg;
        private IntPtr _hwnd = IntPtr.Zero;
        private HwndSource _hwndSource;

        public bool IsAppBarRegistered
        {
            get { return _appBarRegistered; }
        }

        public MenuBarWindow(SystemMonitor monitor, TrayInterceptor trayInterceptor, Action openSpotlight, Action toggleDock, TaskbarController taskbar, Action exitApp)
            : this(monitor, trayInterceptor, openSpotlight, toggleDock, taskbar, exitApp, null)
        {
        }

        public MenuBarWindow(SystemMonitor monitor, TrayInterceptor trayInterceptor, Action openSpotlight, Action toggleDock, TaskbarController taskbar, Action exitApp, Action<bool> onFullscreenChanged)
        {
            _monitor = monitor;
            _trayInterceptor = trayInterceptor;
            _openSpotlight = openSpotlight;
            _toggleDock = toggleDock;
            _taskbar = taskbar;
            _exitApp = exitApp;
            _onFullscreenChanged = onFullscreenChanged;
            _selfPid = (IntPtr)Process.GetCurrentProcess().Id;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = BrushDefaultBg;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Height = 30;
            NativeMethods.DisplayMonitorInfo initialMonitor = NativeMethods.GetPrimaryMonitor();
            if (initialMonitor.WidthDip > 100.0 && initialMonitor.HeightDip > 100.0)
            {
                _targetMonitor = initialMonitor;
                _hasTargetMonitor = true;
                _isPrimaryMonitor = initialMonitor.IsPrimary;
                Width = initialMonitor.WidthDip;
                Left = initialMonitor.LeftDip;
                Top = initialMonitor.TopDip;
            }
            else
            {
                Width = SystemParameters.PrimaryScreenWidth;
                Left = 0;
                Top = 0;
            }
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            BuildUI();

            SourceInitialized += delegate
            {
                _hwnd = new WindowInteropHelper(this).Handle;
                _appBarCallbackMsg = NativeMethods.RegisterWindowMessage("Kora_AppBarCallback");
                _hwndSource = HwndSource.FromHwnd(_hwnd);
                if (_hwndSource != null)
                {
                    _hwndSource.AddHook(WndProcHook);
                }

                NativeMethods.ApplyGlassEffect(
                    this,
                    NativeMethods.AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
                    NativeMethods.PackABGR(0x99, 0x14, 0x16, 0x1E),
                    false,
                    true,
                    true);
                SyncTargetMonitorBounds();
                if (_reserveTopWorkArea && IsVisible)
                {
                    EnsureTopAppBarRegistered(false);
                }
            };

            Loaded += delegate
            {
                if (_hwnd == IntPtr.Zero)
                    _hwnd = new WindowInteropHelper(this).Handle;
                SyncTargetMonitorBounds();
                if (_reserveTopWorkArea && IsVisible && !_appBarRegistered)
                {
                    EnsureTopAppBarRegistered(false);
                }
            };

            IsVisibleChanged += delegate
            {
                if (IsVisible)
                {
                    _inFullscreenApp = false;
                    Topmost = true;
                    SyncTargetMonitorBounds();
                    if (_timer != null) _timer.Start();
                    if (_isPrimaryMonitor && _adaptiveColorSampling && _colorTimer != null) _colorTimer.Start();
                    if (_reserveTopWorkArea && _hwnd != IntPtr.Zero && !_appBarRegistered)
                    {
                        EnsureTopAppBarRegistered(false);
                    }
                    RefreshStats();
                    RefreshNetworkStatusAsync(true);
                    if (_isPrimaryMonitor && _adaptiveColorSampling)
                    {
                        UpdateAdaptiveColor(true);
                    }
                }
                else
                {
                    _inFullscreenApp = false;
                    NotifyFullscreenChanged(false);
                    if (_cpuPill != null) _cpuPill.Opacity = 1.0;
                    if (_ramPill != null) _ramPill.Opacity = 1.0;
                    if (_controlCenter != null && _controlCenter.IsVisible) _controlCenter.Hide();
                    if (_trayPopup != null && _trayPopup.IsVisible) _trayPopup.Hide();
                    if (_calendarPopup != null && _calendarPopup.IsVisible) _calendarPopup.Hide();
                    if (_timer != null) _timer.Stop();
                    if (_colorTimer != null) _colorTimer.Stop();
                    if (_hwnd != IntPtr.Zero && _appBarRegistered)
                    {
                        UnregisterTopAppBarSafe();
                    }
                }
            };

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1.5);
            _timer.Tick += delegate { RefreshStats(); };
            _timer.Start();

            _colorTimer = new DispatcherTimer();
            _colorTimer.Interval = TimeSpan.FromMilliseconds(350);
            _colorTimer.Tick += delegate { UpdateAdaptiveColor(false); };
            if (_isPrimaryMonitor && _adaptiveColorSampling) _colorTimer.Start();

            RefreshStats();
        }

        public void SetTargetMonitor(NativeMethods.DisplayMonitorInfo monitor)
        {
            if (_isClosed) return;
            _targetMonitor = monitor;
            _hasTargetMonitor = (monitor.WidthDip > 100.0 && monitor.HeightDip > 100.0);
            _isPrimaryMonitor = !_hasTargetMonitor || monitor.IsPrimary;

            SyncTargetMonitorBounds();

            if (_controlCenter != null && _controlCenter.IsVisible)
            {
                _controlCenter.Hide();
            }
            if (_trayPopup != null && _trayPopup.IsVisible)
            {
                _trayPopup.Hide();
            }
            if (_calendarPopup != null && _calendarPopup.IsVisible)
            {
                _calendarPopup.Hide();
            }

            if (!_isPrimaryMonitor)
            {
                if (_colorTimer != null) _colorTimer.Stop();
                if (_isAdapted || _isLightTheme)
                {
                    ResetToDefaultAcrylicTheme();
                }
            }
            else if (_adaptiveColorSampling && IsVisible)
            {
                if (_colorTimer != null && !_colorTimer.IsEnabled) _colorTimer.Start();
                UpdateAdaptiveColor(true);
            }

            if (_reserveTopWorkArea && IsVisible && _hwnd != IntPtr.Zero)
            {
                EnsureTopAppBarRegistered(true);
            }
        }

        public void ApplyConfig(AppConfig cfg)
        {
            ApplyConfig(cfg, _openSettingsTab);
        }

        public void ApplyConfig(AppConfig cfg, Action<int> openSettingsTab)
        {
            if (_isClosed) return;
            if (openSettingsTab != null)
            {
                _openSettingsTab = openSettingsTab;
            }
            if (cfg == null) return;

            _trayProxyEnabled = cfg.TrayProxyEnabled;
            _spotlightHotkeyLabel = cfg.SpotlightHotkeyEnabled
                ? NativeMethods.FormatHotkeyDisplay(cfg.SpotlightHotkeyModifiers, cfg.SpotlightHotkeyKey)
                : "";

            _reserveTopWorkArea = cfg.ReserveTopWorkArea;
            if (IsVisible && _hwnd != IntPtr.Zero)
            {
                if (_reserveTopWorkArea && !_appBarRegistered)
                {
                    EnsureTopAppBarRegistered(false);
                }
                else if (!_reserveTopWorkArea && _appBarRegistered)
                {
                    UnregisterTopAppBarSafe();
                }
            }

            _adaptiveColorSampling = cfg.AdaptiveColorSampling;
            if (_isPrimaryMonitor && _adaptiveColorSampling)
            {
                if (IsVisible && !_isClosed)
                {
                    if (_colorTimer != null && !_colorTimer.IsEnabled) _colorTimer.Start();
                    UpdateAdaptiveColor(true);
                }
            }
            else
            {
                if (_colorTimer != null) _colorTimer.Stop();
                if (_isAdapted || _isLightTheme)
                {
                    ResetToDefaultAcrylicTheme();
                }
            }

            if (_controlCenter != null)
            {
                _controlCenter.SetOpenSettingsAction(CreateOpenSettingsAction());
            }
            if (_trayPopup != null)
            {
                _trayPopup.SetSafeModeCallbacks(CreateOpenTrustCenterAction(), IsTrayProxyEffective);
            }

            ReloadLanguage();
        }

        public void ReloadLanguage()
        {
            if (_isClosed) return;
            ApplyLocalizedChrome();
            if (IsVisible)
            {
                RefreshStats();
                RefreshNetworkStatusAsync(true);
            }
            if (_controlCenter != null) _controlCenter.ReloadLanguage();
            if (_trayPopup != null) _trayPopup.ReloadLanguage();
            if (_calendarPopup != null) _calendarPopup.ReloadLanguage();
        }

        private Action CreateOpenSettingsAction()
        {
            return delegate
            {
                if (_openSettingsTab != null) _openSettingsTab(0);
                else SystemControls.OpenSettingsUri("ms-settings:");
            };
        }

        private Action CreateOpenTrustCenterAction()
        {
            return delegate
            {
                if (_openSettingsTab != null) _openSettingsTab(2);
            };
        }

        private bool IsTrayProxyEffective()
        {
            return _trayProxyEnabled && _trayInterceptor != null && _trayInterceptor.IsRunning;
        }

        private void ApplyLocalizedChrome()
        {
            string hkSuffix = !string.IsNullOrEmpty(_spotlightHotkeyLabel) ? (" (" + _spotlightHotkeyLabel + ")") : "";
            if (_logoBtn != null) _logoBtn.ToolTip = Strings.T("Kora 系统菜单", "Kora System Menu");
            if (_finderMenuLabel != null) _finderMenuLabel.Text = Strings.T("访达", "Finder");
            if (_finderMenuBtn != null) _finderMenuBtn.ToolTip = Strings.T("打开文件资源管理器", "Open File Explorer");
            if (_spotlightMenuLabel != null) _spotlightMenuLabel.Text = Strings.T("聚焦搜索", "Spotlight");
            if (_spotlightMenuBtn != null) _spotlightMenuBtn.ToolTip = Strings.T("打开聚焦搜索", "Open Spotlight") + hkSuffix;
            if (_taskmgrMenuLabel != null) _taskmgrMenuLabel.Text = Strings.T("任务管理器", "Task Manager");
            if (_taskmgrMenuBtn != null) _taskmgrMenuBtn.ToolTip = Strings.T("打开任务管理器", "Open Task Manager");
            if (_dockMenuLabel != null) _dockMenuLabel.Text = "Dock";
            if (_dockMenuBtn != null) _dockMenuBtn.ToolTip = Strings.T("显示 / 隐藏底部 Dock", "Show / Hide Dock");
            if (_cpuPill != null) _cpuPill.ToolTip = Strings.T("处理器使用率（点击打开任务管理器）", "CPU Usage (click to open Task Manager)");
            if (_ramPill != null) _ramPill.ToolTip = Strings.T("内存使用率（点击打开任务管理器）", "Memory Usage (click to open Task Manager)");
            if (_trayBtn != null) _trayBtn.ToolTip = Strings.T("系统托盘", "System Tray");
            if (_searchIconBtn != null) _searchIconBtn.ToolTip = Strings.T("聚焦搜索", "Spotlight") + hkSuffix;
            if (_ccBtn != null) _ccBtn.ToolTip = Strings.T("控制中心", "Control Center");
        }

        private void ResetToDefaultAcrylicTheme()
        {
            _isAdapted = false;
            Background = BrushDefaultBg;
            if (_rootBorder != null) _rootBorder.BorderBrush = BrushDefaultBorder;
            if (_hwnd != IntPtr.Zero)
            {
                NativeMethods.ApplyGlassEffect(
                    this,
                    NativeMethods.AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
                    NativeMethods.PackABGR(0x99, 0x14, 0x16, 0x1E),
                    false,
                    false);
            }
            SetForegroundTheme(false);
        }

        internal static bool ShouldUseLightForegroundTheme(byte r, byte g, byte b, bool currentlyLight)
        {
            double lum = 0.299 * r + 0.587 * g + 0.114 * b;
            // Hysteresis prevents foreground color flicker on borderline gray titlebars
            return currentlyLight ? (lum >= 138.0) : (lum > 152.0);
        }

        internal static string FormatMenuBarClock(DateTime now, CultureInfo culture)
        {
            CultureInfo effective = culture ?? CultureInfo.CurrentCulture;
            if (effective.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            {
                return now.ToString("M月d日 ddd  HH:mm", effective);
            }
            return now.ToString("ddd MMM d  HH:mm", effective);
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (_appBarCallbackMsg != 0 && (uint)msg == _appBarCallbackMsg)
            {
                int notify = wParam.ToInt32();
                if (notify == NativeMethods.ABN_FULLSCREENAPP)
                {
                    // Only the primary MenuBar owns global fullscreen / Dock coordination
                    if (!_isPrimaryMonitor)
                    {
                        handled = true;
                        return IntPtr.Zero;
                    }
                    bool enteringFullscreen = (lParam != IntPtr.Zero);
                    _inFullscreenApp = enteringFullscreen;
                    if (enteringFullscreen)
                    {
                        if (_controlCenter != null && _controlCenter.IsVisible) _controlCenter.Hide();
                        if (_trayPopup != null && _trayPopup.IsVisible) _trayPopup.Hide();
                        if (_calendarPopup != null && _calendarPopup.IsVisible) _calendarPopup.Hide();
                        Topmost = false;
                        NativeMethods.SetWindowPos(
                            hwnd,
                            NativeMethods.HWND_BOTTOM,
                            0, 0, 0, 0,
                            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                    }
                    else
                    {
                        Topmost = true;
                        NativeMethods.SetWindowPos(
                            hwnd,
                            NativeMethods.HWND_TOPMOST,
                            0, 0, 0, 0,
                            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                        UpdateAdaptiveColor(true);
                    }
                    NotifyFullscreenChanged(enteringFullscreen);
                    handled = true;
                }
                else if (notify == NativeMethods.ABN_POSCHANGED && IsVisible && _appBarRegistered)
                {
                    RepositionAppBarSafe();
                    handled = true;
                }
            }
            else if (msg == NativeMethods.WM_DPICHANGED && IsVisible)
            {
                Dispatcher.BeginInvoke((Action)delegate
                {
                    if (_isClosed) return;
                    RefreshTargetMonitorMetrics();
                    SyncTargetMonitorBounds();
                    if (_appBarRegistered) RepositionAppBarSafe();
                    if (_isPrimaryMonitor && !_inFullscreenApp) UpdateAdaptiveColor(true);
                });
            }
            return IntPtr.Zero;
        }

        private void NotifyFullscreenChanged(bool entering)
        {
            if (!_isPrimaryMonitor) return;
            if (_onFullscreenChanged != null)
            {
                try { _onFullscreenChanged(entering); } catch { }
            }
        }

        private Size GetPrimaryScreenDipSize()
        {
            int pxW = NativeMethods.GetSystemMetrics(0);
            int pxH = NativeMethods.GetSystemMetrics(1);
            if (pxW > 0 && pxH > 0)
            {
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    Matrix fromDevice = src.CompositionTarget.TransformFromDevice;
                    double dipW = pxW * fromDevice.M11;
                    double dipH = pxH * fromDevice.M22;
                    if (dipW > 100.0 && dipH > 100.0)
                        return new Size(dipW, dipH);
                }
            }
            return new Size(SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight);
        }

        private NativeMethods.DisplayMonitorInfo GetEffectiveTargetMonitor()
        {
            if (_hasTargetMonitor && _targetMonitor.WidthDip > 100.0 && _targetMonitor.HeightDip > 100.0)
            {
                return _targetMonitor;
            }
            NativeMethods.DisplayMonitorInfo primary = NativeMethods.GetPrimaryMonitor();
            if (primary.WidthDip > 100.0 && primary.HeightDip > 100.0)
            {
                return primary;
            }
            Size fallback = GetPrimaryScreenDipSize();
            NativeMethods.DisplayMonitorInfo synthetic = new NativeMethods.DisplayMonitorInfo();
            synthetic.IsPrimary = true;
            synthetic.LeftDip = 0.0;
            synthetic.TopDip = 0.0;
            synthetic.WidthDip = fallback.Width;
            synthetic.HeightDip = fallback.Height;
            synthetic.DpiX = 96.0;
            synthetic.DpiY = 96.0;
            return synthetic;
        }

        private void RefreshTargetMonitorMetrics()
        {
            if (_isPrimaryMonitor || !_hasTargetMonitor)
            {
                NativeMethods.DisplayMonitorInfo primary = NativeMethods.GetPrimaryMonitor();
                if (primary.WidthDip > 100.0 && primary.HeightDip > 100.0)
                {
                    _targetMonitor = primary;
                    _hasTargetMonitor = true;
                    _isPrimaryMonitor = true;
                }
                return;
            }

            List<NativeMethods.DisplayMonitorInfo> monitors = NativeMethods.GetAllMonitors();
            if (monitors != null)
            {
                for (int i = 0; i < monitors.Count; i++)
                {
                    NativeMethods.DisplayMonitorInfo m = monitors[i];
                    bool sameHandle = (_targetMonitor.Handle != IntPtr.Zero && m.Handle == _targetMonitor.Handle);
                    bool sameDevice = (!string.IsNullOrEmpty(_targetMonitor.DeviceName)
                        && string.Equals(_targetMonitor.DeviceName, m.DeviceName, StringComparison.OrdinalIgnoreCase));
                    if (sameHandle || sameDevice)
                    {
                        if (m.WidthDip > 100.0 && m.HeightDip > 100.0)
                        {
                            _targetMonitor = m;
                            _isPrimaryMonitor = m.IsPrimary;
                        }
                        break;
                    }
                }
            }
        }

        private void SyncTargetMonitorBounds()
        {
            NativeMethods.DisplayMonitorInfo mon = GetEffectiveTargetMonitor();
            bool hasValidPx = (mon.BoundsPx.right > mon.BoundsPx.left && mon.BoundsPx.bottom > mon.BoundsPx.top);
            double monScaleX = (mon.DpiX >= 48.0) ? (mon.DpiX / 96.0) : 1.0;
            double monScaleY = (mon.DpiY >= 48.0) ? (mon.DpiY / 96.0) : 1.0;

            IntPtr hwnd = _hwnd != IntPtr.Zero ? _hwnd : new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero && hasValidPx)
            {
                PresentationSource src = PresentationSource.FromVisual(this);
                bool sameDpi = false;
                if (src != null && src.CompositionTarget != null)
                {
                    Matrix toDevice = src.CompositionTarget.TransformToDevice;
                    sameDpi = Math.Abs(toDevice.M11 - monScaleX) < 0.02 && Math.Abs(toDevice.M22 - monScaleY) < 0.02;
                }

                if (sameDpi)
                {
                    Matrix fromDevice = src.CompositionTarget.TransformFromDevice;
                    Width = Math.Round((mon.BoundsPx.right - mon.BoundsPx.left) * fromDevice.M11);
                    Left = Math.Round(mon.BoundsPx.left * fromDevice.M11);
                    Top = Math.Round(mon.BoundsPx.top * fromDevice.M22);
                }
                else
                {
                    NativeMethods.SetWindowPos(
                        hwnd,
                        IntPtr.Zero,
                        mon.BoundsPx.left,
                        mon.BoundsPx.top,
                        mon.BoundsPx.right - mon.BoundsPx.left,
                        GetBarHeightPx(),
                        NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
                }
                return;
            }

            Width = mon.WidthDip;
            Left = mon.LeftDip;
            Top = mon.TopDip;
        }

        private int GetBarHeightPx()
        {
            double dpiY = 1.0;
            if (_hasTargetMonitor && _targetMonitor.DpiY >= 48.0)
            {
                dpiY = _targetMonitor.DpiY / 96.0;
            }
            else
            {
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                    dpiY = src.CompositionTarget.TransformToDevice.M22;
            }
            return (int)Math.Ceiling(Height * dpiY);
        }

        private void UpdateAdaptiveColor(bool force)
        {
            if (!_isPrimaryMonitor || !_adaptiveColorSampling || !IsVisible || _hwnd == IntPtr.Zero || _inFullscreenApp) return;
            IntPtr fg = NativeMethods.FindEffectiveForegroundWindow(_selfPid);
            DateTime now = DateTime.UtcNow;
            if (!force && fg == _lastSampledFg && (now - _lastColorSampleUtc).TotalMilliseconds < 1200)
                return;
            if (Interlocked.CompareExchange(ref _samplingColor, 1, 0) != 0)
                return;

            _lastSampledFg = fg;
            _lastColorSampleUtc = now;
            int barHeightPx = GetBarHeightPx();

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    byte r, g, b;
                    bool matched = NativeMethods.TrySampleMaximizedTopBarColor(barHeightPx, _selfPid, out r, out g, out b);
                    if (_isClosed) return;
                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (!_isClosed && _adaptiveColorSampling && IsVisible && !_inFullscreenApp) ApplyAdaptiveBarTheme(matched, r, g, b);
                        });
                    }
                    catch { }
                }
                finally
                {
                    Interlocked.Exchange(ref _samplingColor, 0);
                }
            });
        }

        private void ApplyAdaptiveBarTheme(bool matched, byte r, byte g, byte b)
        {
            if (matched)
            {
                if (_isAdapted
                    && Math.Abs(r - _adaptedR) <= 4
                    && Math.Abs(g - _adaptedG) <= 4
                    && Math.Abs(b - _adaptedB) <= 4)
                {
                    return;
                }
                _isAdapted = true;
                _adaptedR = r;
                _adaptedG = g;
                _adaptedB = b;

                bool lightBg = ShouldUseLightForegroundTheme(r, g, b, _isLightTheme);

                // Disable DWM acrylic tint and render a single solid-feel WPF layer to avoid double compositing
                NativeMethods.ApplyGlassEffect(
                    this,
                    NativeMethods.AccentState.ACCENT_DISABLED,
                    0,
                    false,
                    false);
                Background = CreateFrozenBrush(0xFA, r, g, b);
                if (_rootBorder != null)
                {
                    _rootBorder.BorderBrush = lightBg ? BrushAdaptedBorderLight : BrushAdaptedBorderDark;
                }

                SetForegroundTheme(lightBg);
            }
            else if (_isAdapted)
            {
                ResetToDefaultAcrylicTheme();
            }
        }

        private SolidColorBrush GetButtonHoverBrush(bool isStrong)
        {
            if (_isLightTheme) return BrushHoverLightBg;
            return isStrong ? BrushHoverStrong : BrushHoverSoft;
        }

        private SolidColorBrush GetButtonActiveBrush()
        {
            return _isLightTheme ? BrushActiveLightBg : BrushActiveDarkBg;
        }

        private void SetButtonActive(Border btn, bool active)
        {
            if (btn == null) return;
            if (active)
            {
                _activeButtons.Add(btn);
                btn.Background = GetButtonActiveBrush();
            }
            else
            {
                _activeButtons.Remove(btn);
                btn.Background = btn.IsMouseOver ? GetButtonHoverBrush(true) : Brushes.Transparent;
            }
        }

        private void SetForegroundTheme(bool lightBg)
        {
            if (_isLightTheme == lightBg) return;
            _isLightTheme = lightBg;
            SolidColorBrush strong = lightBg ? BrushFgDark : BrushFgWhite;
            SolidColorBrush soft = lightBg ? BrushFgDarkSoft : BrushFgWhiteSoft;

            for (int i = 0; i < _strongTextBlocks.Count; i++) _strongTextBlocks[i].Foreground = strong;
            for (int i = 0; i < _softTextBlocks.Count; i++) _softTextBlocks[i].Foreground = soft;

            if (_ccTopCapsule != null) _ccTopCapsule.BorderBrush = strong;
            if (_ccBottomCapsule != null) _ccBottomCapsule.BorderBrush = strong;
            if (_ccTopDot != null) _ccTopDot.Background = strong;
            if (_ccBottomDot != null) _ccBottomDot.Background = strong;

            if (_logoShellBorder != null) _logoShellBorder.Stroke = strong;
            if (_logoTopBar != null) _logoTopBar.Fill = strong;
            if (_logoDiscBack != null) _logoDiscBack.Fill = strong;
            if (_logoDiscFront != null) _logoDiscFront.Fill = strong;
            if (_logoDockPill != null) _logoDockPill.Fill = strong;

            if (_batOutline != null) _batOutline.BorderBrush = soft;
            if (_batNub != null) _batNub.Background = soft;
            if (_batBolt != null) _batBolt.Foreground = strong;
            UpdateBatteryVisual();

            for (int i = 0; i < _hoverTargets.Count; i++)
            {
                Border b = _hoverTargets[i].Key;
                if (_activeButtons.Contains(b))
                {
                    b.Background = GetButtonActiveBrush();
                }
                else if (b.IsMouseOver)
                {
                    b.Background = GetButtonHoverBrush(_hoverTargets[i].Value);
                }
            }

            ApplyStatusPillVisual(_cpuPill, _cpuText, _lastCpuPct);
            ApplyStatusPillVisual(_ramPill, _ramText, _lastRamPct);
        }

        private void EnsureTopAppBarRegistered(bool forceReRegister)
        {
            if (!_reserveTopWorkArea || _hwnd == IntPtr.Zero) return;
            if (NativeMethods.FindExplorerTaskbar() == IntPtr.Zero) return;
            _lastAppBarAttemptUtc = DateTime.UtcNow;

            int barHeightPx = GetBarHeightPx();
            uint cbMsg = _appBarCallbackMsg != 0 ? _appBarCallbackMsg : NativeMethods.RegisterWindowMessage("Kora_AppBarCallback");
            bool forceTopmost = !_inFullscreenApp;
            NativeMethods.DisplayMonitorInfo mon = GetEffectiveTargetMonitor();
            bool hasMonitorRect = (mon.BoundsPx.right > mon.BoundsPx.left && mon.BoundsPx.bottom > mon.BoundsPx.top);
            Func<bool> doRegister = delegate
            {
                if (forceReRegister) NativeMethods.UnregisterAppBar(_hwnd);
                if (hasMonitorRect)
                {
                    return NativeMethods.RegisterTopAppBarForMonitor(_hwnd, mon.BoundsPx, barHeightPx, cbMsg, forceTopmost);
                }
                return NativeMethods.RegisterTopAppBar(_hwnd, barHeightPx, cbMsg, forceTopmost);
            };
            bool ok = _trayInterceptor != null
                ? _trayInterceptor.RunWithExplorerPriority(doRegister)
                : doRegister();
            _appBarRegistered = ok;
        }

        private void RepositionAppBarSafe()
        {
            if (_hwnd == IntPtr.Zero || !_appBarRegistered) return;
            int barHeightPx = GetBarHeightPx();
            bool forceTopmost = !_inFullscreenApp;
            NativeMethods.DisplayMonitorInfo mon = GetEffectiveTargetMonitor();
            bool hasMonitorRect = (mon.BoundsPx.right > mon.BoundsPx.left && mon.BoundsPx.bottom > mon.BoundsPx.top);
            Action doPos = delegate
            {
                if (hasMonitorRect)
                {
                    NativeMethods.PositionTopAppBarForMonitor(_hwnd, mon.BoundsPx, barHeightPx, forceTopmost);
                }
                else
                {
                    NativeMethods.PositionTopAppBar(_hwnd, barHeightPx);
                }
            };
            if (_trayInterceptor != null) _trayInterceptor.RunWithExplorerPriority(doPos);
            else doPos();
        }

        internal void UnregisterTopAppBarSafe()
        {
            if (!_appBarRegistered || _hwnd == IntPtr.Zero) return;
            Action doUnregister = delegate
            {
                NativeMethods.UnregisterAppBar(_hwnd);
                _appBarRegistered = false;
            };
            if (_trayInterceptor != null) _trayInterceptor.RunWithExplorerPriority(doUnregister);
            else doUnregister();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_isClosed) return;
            Dispatcher.BeginInvoke((Action)delegate
            {
                if (_isClosed) return;
                RefreshTargetMonitorMetrics();
                SyncTargetMonitorBounds();
                if (IsVisible && _hwnd != IntPtr.Zero)
                {
                    if (_reserveTopWorkArea)
                    {
                        EnsureTopAppBarRegistered(true);
                    }
                    if (_isPrimaryMonitor && _adaptiveColorSampling && !_inFullscreenApp)
                    {
                        UpdateAdaptiveColor(true);
                    }
                }
            });
        }

        private void BuildUI()
        {
            _rootBorder = new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = BrushDefaultBorder,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(10, 0, 10, 0),
                SnapsToDevicePixels = true
            };
            _rootBorder.MouseLeftButtonDown += delegate
            {
                if (_controlCenter != null && _controlCenter.IsVisible) _controlCenter.Hide();
                if (_trayPopup != null && _trayPopup.IsVisible) _trayPopup.Hide();
                if (_calendarPopup != null && _calendarPopup.IsVisible) _calendarPopup.Hide();
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // LEFT: Brand Logo + Active App (Bold) + Concise macOS menu items
            StackPanel left = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _logoBtn = BuildLogoButton();
            left.Children.Add(_logoBtn);

            _activeAppText = new TextBlock
            {
                Text = "Finder",
                Foreground = BrushFgWhite,
                FontWeight = FontWeights.Bold,
                FontSize = 12.5,
                MaxWidth = 170,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 10, 0)
            };
            _strongTextBlocks.Add(_activeAppText);
            left.Children.Add(_activeAppText);

            _finderMenuBtn = MakeTextMenuItem(Strings.T("访达", "Finder"), Strings.T("打开文件资源管理器", "Open File Explorer"), out _finderMenuLabel, delegate { try { Process.Start(NativeMethods.GetSystemExePath("explorer.exe")); } catch { } });
            _spotlightMenuBtn = MakeTextMenuItem(Strings.T("聚焦搜索", "Spotlight"), Strings.T("打开聚焦搜索 (Alt+Space)", "Open Spotlight (Alt+Space)"), out _spotlightMenuLabel, delegate { _openSpotlight(); });
            _taskmgrMenuBtn = MakeTextMenuItem(Strings.T("任务管理器", "Task Manager"), Strings.T("打开任务管理器", "Open Task Manager"), out _taskmgrMenuLabel, delegate { try { Process.Start(NativeMethods.GetSystemExePath("taskmgr.exe")); } catch { } });
            _dockMenuBtn = MakeTextMenuItem("Dock", Strings.T("显示 / 隐藏底部 Dock", "Show / Hide Dock"), out _dockMenuLabel, delegate { _toggleDock(); });

            left.Children.Add(_finderMenuBtn);
            left.Children.Add(_spotlightMenuBtn);
            left.Children.Add(_taskmgrMenuBtn);
            left.Children.Add(_dockMenuBtn);

            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            // RIGHT: Hardware Pills + Tray + Network + Volume + Battery + Spotlight + Control Center + Clock
            StackPanel right = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            // CPU pill
            _cpuText = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = BrushFgWhite,
                VerticalAlignment = VerticalAlignment.Center
            };
            _cpuPill = MakeStatusPill(_cpuText, "处理器使用率（点击打开任务管理器）", delegate
            {
                try { Process.Start(NativeMethods.GetSystemExePath("taskmgr.exe")); } catch { }
            });
            right.Children.Add(_cpuPill);

            // RAM pill
            _ramText = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = BrushFgWhite,
                VerticalAlignment = VerticalAlignment.Center
            };
            _ramPill = MakeStatusPill(_ramText, "内存使用率（点击打开任务管理器）", delegate
            {
                try { Process.Start(NativeMethods.GetSystemExePath("taskmgr.exe")); } catch { }
            });
            right.Children.Add(_ramPill);

            // Tray popover button (downward chevron pointing into the popover)
            _trayBtn = MakeMenuButton("\uE70D", true, 10.5, delegate { ToggleTrayPopup(_trayBtn); });
            _trayBtn.Padding = new Thickness(6, 4, 6, 4);
            _trayBtn.Margin = new Thickness(3, 0, 1, 0);
            _trayBtn.ToolTip = "系统托盘";
            right.Children.Add(_trayBtn);

            // Network / Wi-Fi status (live)
            _netIcon = new TextBlock
            {
                Text = "\uE701",
                FontFamily = IconFont,
                FontSize = 12,
                Foreground = BrushFgWhiteSoft,
                VerticalAlignment = VerticalAlignment.Center
            };
            _softTextBlocks.Add(_netIcon);
            _netBtn = new Border
            {
                Child = _netIcon,
                Padding = new Thickness(6, 3, 6, 3),
                Margin = new Thickness(1, 0, 1, 0),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = "网络"
            };
            AttachMenuButtonBehavior(_netBtn, true, delegate
            {
                SystemControls.OpenSettingsUri(_lastNetIsWifi ? "ms-settings:network-wifi" : "ms-settings:network");
            });
            right.Children.Add(_netBtn);

            // Master Volume (live, click to mute, right-click for sound settings, scroll wheel to adjust)
            StackPanel volRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _volIcon = new TextBlock
            {
                Text = "\uE767",
                FontFamily = IconFont,
                FontSize = 11.5,
                Foreground = BrushFgWhiteSoft,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 3, 0)
            };
            _softTextBlocks.Add(_volIcon);
            _volText = new TextBlock
            {
                Text = "--%",
                FontSize = 11,
                Foreground = BrushFgWhiteSoft,
                VerticalAlignment = VerticalAlignment.Center
            };
            _softTextBlocks.Add(_volText);
            volRow.Children.Add(_volIcon);
            volRow.Children.Add(_volText);

            _volBtn = new Border
            {
                Child = volRow,
                Padding = new Thickness(6, 3, 6, 3),
                Margin = new Thickness(1, 0, 1, 0),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = "音量（左键静音 · 滚轮调节 · 右键设置）"
            };
            AttachMenuButtonBehavior(_volBtn, true, delegate
            {
                SystemControls.ToggleMute();
                RefreshVolumeIndicatorOnly();
                if (_controlCenter != null) _controlCenter.SyncVolumeFromExternal();
            });
            bool volRightPressed = false;
            _volBtn.MouseLeave += delegate { volRightPressed = false; };
            _volBtn.MouseRightButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                volRightPressed = true;
            };
            _volBtn.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (volRightPressed)
                {
                    e.Handled = true;
                    volRightPressed = false;
                    SystemControls.OpenSettingsUri("ms-settings:sound");
                }
            };
            _volBtn.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                e.Handled = true;
                SystemControls.AdjustVolume(e.Delta > 0 ? 4 : -4);
                RefreshVolumeIndicatorOnly();
                if (_controlCenter != null) _controlCenter.SyncVolumeFromExternal();
            };
            right.Children.Add(_volBtn);

            // Battery (macOS pure-vector capsule icon + percentage, hidden cleanly on battery-less desktops)
            _batBtn = BuildBatteryButton();
            right.Children.Add(_batBtn);

            // Spotlight quick icon
            _searchIconBtn = MakeMenuButton("\uE721", true, 12, delegate { _openSpotlight(); });
            _searchIconBtn.Padding = new Thickness(6, 3, 6, 3);
            _searchIconBtn.Margin = new Thickness(1, 0, 1, 0);
            _searchIconBtn.ToolTip = Strings.T("聚焦搜索 (Alt+Space)", "Spotlight (Alt+Space)");
            right.Children.Add(_searchIconBtn);

            // Authentic pure-vector macOS dual-switch Control Center icon
            _ccBtn = BuildControlCenterButton();
            right.Children.Add(_ccBtn);

            // Clock pill (authentic macOS date + weekday + time)
            _clockText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = BrushFgWhite,
                VerticalAlignment = VerticalAlignment.Center
            };
            _strongTextBlocks.Add(_clockText);
            _clockBtn = new Border
            {
                Child = _clockText,
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(2, 0, 0, 0),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            AttachMenuButtonBehavior(_clockBtn, true, delegate
            {
                ToggleCalendarPopup();
            });
            right.Children.Add(_clockBtn);

            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            _rootBorder.Child = grid;
            Content = _rootBorder;
            ApplyLocalizedChrome();
        }

        private Border BuildLogoButton()
        {
            Canvas emblem = new Canvas
            {
                Width = 15,
                Height = 15,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                SnapsToDevicePixels = true
            };

            _logoShellBorder = new Rectangle
            {
                Width = 14,
                Height = 14,
                RadiusX = 3.6,
                RadiusY = 3.6,
                Stroke = BrushFgWhite,
                StrokeThickness = 1.1,
                Fill = Brushes.Transparent
            };
            Canvas.SetLeft(_logoShellBorder, 0.5);
            Canvas.SetTop(_logoShellBorder, 0.5);

            _logoTopBar = new Rectangle
            {
                Width = 6.5,
                Height = 1.0,
                RadiusX = 0.5,
                RadiusY = 0.5,
                Fill = BrushFgWhite,
                Opacity = 0.48
            };
            Canvas.SetLeft(_logoTopBar, 4.25);
            Canvas.SetTop(_logoTopBar, 2.4);

            _logoDiscBack = new Ellipse
            {
                Width = 5.4,
                Height = 5.4,
                Fill = BrushFgWhite,
                Opacity = 0.42
            };
            Canvas.SetLeft(_logoDiscBack, 3.7);
            Canvas.SetTop(_logoDiscBack, 4.6);

            _logoDiscFront = new Ellipse
            {
                Width = 5.0,
                Height = 5.0,
                Fill = BrushFgWhite,
                Opacity = 0.96
            };
            Canvas.SetLeft(_logoDiscFront, 6.3);
            Canvas.SetTop(_logoDiscFront, 5.4);

            _logoDockPill = new Rectangle
            {
                Width = 5.0,
                Height = 1.2,
                RadiusX = 0.6,
                RadiusY = 0.6,
                Fill = BrushFgWhite,
                Opacity = 0.55
            };
            Canvas.SetLeft(_logoDockPill, 5.0);
            Canvas.SetTop(_logoDockPill, 11.4);

            emblem.Children.Add(_logoShellBorder);
            emblem.Children.Add(_logoTopBar);
            emblem.Children.Add(_logoDiscBack);
            emblem.Children.Add(_logoDiscFront);
            emblem.Children.Add(_logoDockPill);

            Border logoBtn = new Border
            {
                Child = emblem,
                Padding = new Thickness(8, 4, 8, 4),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = Strings.T("Kora 系统菜单", "Kora System Menu")
            };
            AttachMenuButtonBehavior(logoBtn, true, delegate { ToggleBrandMenu(); });
            return logoBtn;
        }

        private Border BuildControlCenterButton()
        {
            Grid iconGrid = new Grid
            {
                Width = 14,
                Height = 12,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            _ccTopDot = new Border
            {
                Width = 3.5,
                Height = 3.5,
                CornerRadius = new CornerRadius(1.75),
                Background = BrushFgWhite,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 1, 0)
            };
            _ccTopCapsule = new Border
            {
                Width = 13,
                Height = 5.5,
                CornerRadius = new CornerRadius(2.75),
                BorderBrush = BrushFgWhite,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = _ccTopDot
            };

            _ccBottomDot = new Border
            {
                Width = 3.5,
                Height = 3.5,
                CornerRadius = new CornerRadius(1.75),
                Background = BrushFgWhite,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(1, 0, 0, 0)
            };
            _ccBottomCapsule = new Border
            {
                Width = 13,
                Height = 5.5,
                CornerRadius = new CornerRadius(2.75),
                BorderBrush = BrushFgWhite,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = _ccBottomDot
            };

            iconGrid.Children.Add(_ccTopCapsule);
            iconGrid.Children.Add(_ccBottomCapsule);

            Border ccBtn = new Border
            {
                Child = iconGrid,
                Padding = new Thickness(7, 4, 7, 4),
                Margin = new Thickness(1, 0, 1, 0),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = "控制中心"
            };
            AttachMenuButtonBehavior(ccBtn, true, delegate { ToggleControlCenter(); });
            return ccBtn;
        }

        private Border BuildBatteryButton()
        {
            StackPanel row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _batText = new TextBlock
            {
                FontSize = 11,
                Foreground = BrushFgWhiteSoft,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            };
            _softTextBlocks.Add(_batText);
            row.Children.Add(_batText);

            StackPanel capsule = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid bodyGrid = new Grid();
            _batFill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(1.2),
                CornerRadius = new CornerRadius(1.2),
                Width = 12,
                Background = BrushFgWhite
            };
            _batBolt = new TextBlock
            {
                Text = "\uE945",
                FontFamily = IconFont,
                FontSize = 8,
                Foreground = BrushFgWhite,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -0.5, 0, 0),
                Visibility = Visibility.Collapsed
            };
            bodyGrid.Children.Add(_batFill);
            bodyGrid.Children.Add(_batBolt);

            _batOutline = new Border
            {
                Width = 22,
                Height = 11,
                CornerRadius = new CornerRadius(2.5),
                BorderBrush = BrushFgWhiteSoft,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = bodyGrid
            };
            _batNub = new Border
            {
                Width = 1.6,
                Height = 4.5,
                CornerRadius = new CornerRadius(0, 1.2, 1.2, 0),
                Background = BrushFgWhiteSoft,
                Margin = new Thickness(1, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            capsule.Children.Add(_batOutline);
            capsule.Children.Add(_batNub);
            row.Children.Add(capsule);

            Border btn = new Border
            {
                Child = row,
                Padding = new Thickness(6, 3, 6, 3),
                Margin = new Thickness(1, 0, 1, 0),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed
            };
            AttachMenuButtonBehavior(btn, true, delegate
            {
                SystemControls.OpenSettingsUri("ms-settings:powersleep");
            });
            return btn;
        }

        private void AttachMenuButtonBehavior(Border b, bool isStrong, Action onClick)
        {
            _hoverTargets.Add(new KeyValuePair<Border, bool>(b, isStrong));
            bool pressed = false;
            b.MouseEnter += delegate
            {
                if (!_activeButtons.Contains(b))
                    b.Background = GetButtonHoverBrush(isStrong);
            };
            b.MouseLeave += delegate
            {
                pressed = false;
                if (!_activeButtons.Contains(b))
                    b.Background = Brushes.Transparent;
            };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                b.Background = GetButtonActiveBrush();
            };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    if (!_activeButtons.Contains(b))
                        b.Background = b.IsMouseOver ? GetButtonHoverBrush(isStrong) : Brushes.Transparent;
                    onClick();
                }
            };
        }

        private Border MakeMenuButton(string text, bool isGlyph, double fontSize, Action onClick)
        {
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = fontSize,
                Foreground = BrushFgWhite,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            if (isGlyph) tb.FontFamily = IconFont;
            _strongTextBlocks.Add(tb);

            Border b = new Border
            {
                Child = tb,
                Padding = new Thickness(7, 3, 7, 3),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            AttachMenuButtonBehavior(b, true, onClick);
            return b;
        }

        private Border MakeTextMenuItem(string label, string tooltip, out TextBlock labelTb, Action onClick)
        {
            labelTb = new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = BrushFgWhiteSoft,
                VerticalAlignment = VerticalAlignment.Center
            };
            _softTextBlocks.Add(labelTb);
            Border b = new Border
            {
                Child = labelTb,
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(1, 0, 1, 0),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            AttachMenuButtonBehavior(b, false, onClick);
            return b;
        }

        private Border MakeStatusPill(TextBlock content, string tooltip, Action onClick)
        {
            Border b = new Border
            {
                Child = content,
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(2, 0, 2, 0),
                CornerRadius = new CornerRadius(9),
                Background = BrushStatusNormal,
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            bool pressed = false;
            b.MouseEnter += delegate
            {
                if (b == _cpuPill) ApplyStatusPillVisual(_cpuPill, _cpuText, _lastCpuPct);
                else if (b == _ramPill) ApplyStatusPillVisual(_ramPill, _ramText, _lastRamPct);
            };
            b.MouseLeave += delegate
            {
                pressed = false;
                b.Opacity = 1.0;
                if (b == _cpuPill) ApplyStatusPillVisual(_cpuPill, _cpuText, _lastCpuPct);
                else if (b == _ramPill) ApplyStatusPillVisual(_ramPill, _ramText, _lastRamPct);
            };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                b.Opacity = 0.82;
            };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                b.Opacity = 1.0;
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    onClick();
                }
            };
            return b;
        }

        private void ToggleControlCenter()
        {
            if (_trayPopup != null && _trayPopup.IsVisible)
            {
                _trayPopup.Hide();
            }
            if (_calendarPopup != null && _calendarPopup.IsVisible)
            {
                _calendarPopup.Hide();
            }

            if (_controlCenter == null)
            {
                _controlCenter = new ControlCenterWindow(
                    _monitor,
                    _openSpotlight,
                    _toggleDock,
                    _taskbar.PeekNativeTray,
                    delegate { RefreshVolumeIndicatorOnly(); },
                    CreateOpenSettingsAction());
                _controlCenter.IsVisibleChanged += delegate
                {
                    SetButtonActive(_ccBtn, _controlCenter != null && _controlCenter.IsVisible);
                };
            }

            if (_controlCenter.IsVisible) _controlCenter.Hide();
            else if (!_controlCenter.WasJustDeactivated(220)) _controlCenter.ShowAtTopRight(Height, GetEffectiveTargetMonitor());
        }

        private void ToggleTrayPopup(UIElement target)
        {
            if (_controlCenter != null && _controlCenter.IsVisible)
            {
                _controlCenter.Hide();
            }
            if (_calendarPopup != null && _calendarPopup.IsVisible)
            {
                _calendarPopup.Hide();
            }

            if (_trayPopup == null)
            {
                _trayPopup = new TrayPopupWindow(
                    _trayInterceptor,
                    _taskbar.PeekNativeTray,
                    CreateOpenTrustCenterAction(),
                    IsTrayProxyEffective);
                _trayPopup.IsVisibleChanged += delegate
                {
                    SetButtonActive(_trayBtn, _trayPopup != null && _trayPopup.IsVisible);
                };
            }

            if (_trayPopup.IsVisible)
            {
                _trayPopup.Hide();
                return;
            }
            if (_trayPopup.WasJustDeactivated(220)) return;

            NativeMethods.DisplayMonitorInfo mon = GetEffectiveTargetMonitor();
            Point pt = target.TranslatePoint(new Point(target.RenderSize.Width / 2.0, 0), this);
            _trayPopup.ShowAtTopRight(mon.LeftDip + pt.X, Height, mon);
        }

        private void ToggleCalendarPopup()
        {
            if (_controlCenter != null && _controlCenter.IsVisible)
            {
                _controlCenter.Hide();
            }
            if (_trayPopup != null && _trayPopup.IsVisible)
            {
                _trayPopup.Hide();
            }

            if (_calendarPopup == null)
            {
                _calendarPopup = new CalendarPopupWindow();
                _calendarPopup.IsVisibleChanged += delegate
                {
                    SetButtonActive(_clockBtn, _calendarPopup != null && _calendarPopup.IsVisible);
                };
            }

            if (_calendarPopup.IsVisible)
            {
                _calendarPopup.Hide();
                return;
            }
            if (_calendarPopup.WasJustDeactivated(220)) return;

            NativeMethods.DisplayMonitorInfo mon = GetEffectiveTargetMonitor();
            Point pt = _clockBtn.TranslatePoint(new Point(_clockBtn.RenderSize.Width / 2.0, 0), this);
            _calendarPopup.ShowAnchored(mon.LeftDip + pt.X, mon);
        }

        private void ToggleBrandMenu()
        {
            double sinceClosedMs = (DateTime.UtcNow - _brandMenuClosedUtc).TotalMilliseconds;
            if (sinceClosedMs >= 0.0 && sinceClosedMs < 220.0)
                return;

            if (_controlCenter != null && _controlCenter.IsVisible) _controlCenter.Hide();
            if (_trayPopup != null && _trayPopup.IsVisible) _trayPopup.Hide();
            if (_calendarPopup != null && _calendarPopup.IsVisible) _calendarPopup.Hide();

            ContextMenu menu = new ContextMenu();
            menu.PlacementTarget = _logoBtn;
            menu.Placement = PlacementMode.Bottom;
            menu.HorizontalOffset = -4;
            menu.VerticalOffset = 3;
            menu.MinWidth = 196;

            menu.Items.Add(MakeCMItem(Strings.T("关于 Kora", "About Kora"), delegate
            {
                if (_openSettingsTab != null) _openSettingsTab(3);
                else SystemControls.OpenSettingsUri("ms-settings:about");
            }));
            menu.Items.Add(MakeCMItem(Strings.T("关于本机", "About This PC"), delegate { SystemControls.OpenSettingsUri("ms-settings:about"); }));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeCMItem(Strings.T("设置…", "Settings…"), delegate
            {
                if (_openSettingsTab != null) _openSettingsTab(0);
                else SystemControls.OpenSettingsUri("ms-settings:");
            }));
            menu.Items.Add(MakeCMItem(Strings.T("系统与恢复…", "System & Recovery…"), delegate
            {
                if (_openSettingsTab != null) _openSettingsTab(2);
                else SystemControls.OpenSettingsUri("ms-settings:");
            }));
            menu.Items.Add(MakeCMItem(Strings.T("任务管理器", "Task Manager"), delegate { try { Process.Start(NativeMethods.GetSystemExePath("taskmgr.exe")); } catch { } }));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeCMItem(Strings.T("显示 / 隐藏程序坞", "Show / Hide Dock"), delegate { _toggleDock(); }));
            if (_taskbar != null && _taskbar.IsTaskbarHidden)
            {
                menu.Items.Add(MakeCMItem(Strings.T("显示原生任务栏", "Show Native Taskbar"), delegate
                {
                    if (_taskbar != null && _taskbar.IsTaskbarHidden)
                    {
                        _taskbar.Toggle();
                    }
                }));
            }
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeCMItem(Strings.T("睡眠", "Sleep"), delegate { SystemControls.SleepSystem(); }));
            menu.Items.Add(MakeCMItem(Strings.T("锁定屏幕", "Lock Screen"), delegate { SystemControls.LockScreen(); }));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeCMItem(Strings.T("退出 Kora", "Quit Kora"), delegate { _exitApp(); }));

            menu.Opened += delegate { SetButtonActive(_logoBtn, true); };
            menu.Closed += delegate
            {
                _brandMenuClosedUtc = DateTime.UtcNow;
                SetButtonActive(_logoBtn, false);
            };
            if (_hwnd == IntPtr.Zero) _hwnd = new WindowInteropHelper(this).Handle;
            if (_hwnd != IntPtr.Zero) NativeMethods.SetForegroundWindow(_hwnd);
            menu.IsOpen = true;
        }

        private MenuItem MakeCMItem(string text, Action onClick)
        {
            MenuItem mi = new MenuItem
            {
                Header = text,
                Padding = new Thickness(12, 4, 16, 4)
            };
            mi.Click += delegate { onClick(); };
            return mi;
        }

        private void RefreshVolumeIndicatorOnly()
        {
            int volPct;
            bool muted;
            if (SystemControls.TryGetVolume(out volPct, out muted))
            {
                if (muted || volPct == 0)
                {
                    _volIcon.Text = "\uE74F";
                    _volText.Text = Strings.T("静音", "Muted");
                    _volBtn.ToolTip = Strings.T("已静音（左键取消静音 · 滚轮调节 · 右键设置）", "Muted (click to unmute · scroll to adjust · right-click for Settings)");
                }
                else
                {
                    _volIcon.Text = volPct < 35 ? "\uE993" : (volPct < 70 ? "\uE994" : "\uE995");
                    _volText.Text = volPct + "%";
                    _volBtn.ToolTip = Strings.T("音量 ", "Volume ") + volPct + "%" + Strings.T("（左键静音 · 滚轮调节 · 右键设置）", " (click to mute · scroll to adjust · right-click for Settings)");
                }
            }
        }

        private void UpdateBatteryVisual()
        {
            if (_batBtn == null || _monitor == null) return;
            if (!_monitor.HasBattery)
            {
                _batBtn.Visibility = Visibility.Collapsed;
                return;
            }

            _batBtn.Visibility = Visibility.Visible;
            int pct = _monitor.BatteryPercent;
            if (pct < 0) pct = 0;
            if (pct > 100) pct = 100;

            _batText.Text = pct + "%";

            // Inner fill area inside 22px border (1px border * 2 + 1.2px margin * 2 = 4.4px -> 17.6px max width)
            const double maxFillWidth = 17.5;
            _batFill.Width = pct <= 0 ? 0 : Math.Max(2.0, maxFillWidth * (pct / 100.0));

            if (_monitor.IsCharging)
            {
                _batFill.Background = BrushBatCharging;
                _batBolt.Visibility = Visibility.Visible;
                if (pct >= 100)
                    _batBtn.ToolTip = Strings.T("已接通电源 · 已充满 (100%)", "Plugged In · Fully Charged (100%)");
                else if (_monitor.IsActivelyCharging)
                    _batBtn.ToolTip = Strings.T("已接通电源 · 正在充电 (", "Plugged In · Charging (") + pct + "%)";
                else
                    _batBtn.ToolTip = Strings.T("已接通电源 · 电量保持 (", "Plugged In · Not Charging (") + pct + "%)";
            }
            else if (_monitor.IsBatterySaver)
            {
                _batFill.Background = BrushBatSaver;
                _batBolt.Visibility = Visibility.Collapsed;
                string rem = SystemMonitor.FormatBatteryRemainingLocalized(_monitor.BatteryLifeSeconds);
                _batBtn.ToolTip = rem != null
                    ? (Strings.T("电池 ", "Battery ") + pct + "%" + Strings.T(" · 节能模式 · 预计剩余 ", " · Battery Saver · ") + rem + Strings.T("", " left"))
                    : (Strings.T("电池 ", "Battery ") + pct + "%" + Strings.T(" · 节能模式", " · Battery Saver"));
            }
            else if (pct <= 15)
            {
                _batFill.Background = BrushBatLow;
                _batBolt.Visibility = Visibility.Collapsed;
                string rem = SystemMonitor.FormatBatteryRemainingLocalized(_monitor.BatteryLifeSeconds);
                _batBtn.ToolTip = rem != null
                    ? (Strings.T("电量较低 ", "Low Battery ") + pct + "%" + Strings.T(" · 预计剩余 ", " · ") + rem + Strings.T("", " left"))
                    : (Strings.T("电量较低 ", "Low Battery ") + pct + "%");
            }
            else
            {
                _batFill.Background = _isLightTheme ? BrushFgDark : BrushFgWhite;
                _batBolt.Visibility = Visibility.Collapsed;
                string rem = SystemMonitor.FormatBatteryRemainingLocalized(_monitor.BatteryLifeSeconds);
                _batBtn.ToolTip = rem != null
                    ? (Strings.T("电池 ", "Battery ") + pct + "%" + Strings.T(" · 预计剩余 ", " · ") + rem + Strings.T("", " left"))
                    : (Strings.T("电池 ", "Battery ") + pct + "%");
            }
        }

        private void RefreshNetworkStatusAsync(bool force)
        {
            if (_isClosed) return;
            DateTime now = DateTime.UtcNow;
            if (!force && (now - _lastNetCheckUtc).TotalSeconds < 8.0)
                return;
            if (Interlocked.CompareExchange(ref _refreshingNetwork, 1, 0) != 0)
                return;

            _lastNetCheckUtc = now;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (_isClosed) return;
                    bool netUp, isWifi;
                    string netName = SystemControls.GetNetworkStatus(out netUp, out isWifi);
                    if (_isClosed) return;
                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_isClosed) return;
                            ApplyNetworkVisual(netUp, isWifi, netName);
                        });
                    }
                    catch { }
                }
                finally
                {
                    Interlocked.Exchange(ref _refreshingNetwork, 0);
                }
            });
        }

        private void ApplyNetworkVisual(bool netUp, bool isWifi, string netName)
        {
            _lastNetIsWifi = netUp && isWifi;
            if (!netUp)
            {
                _netIcon.Text = "\uE871";
                _netBtn.ToolTip = Strings.T("网络: 未连接（点击打开网络设置）", "Network: Disconnected (click for Network Settings)");
            }
            else if (isWifi)
            {
                _netIcon.Text = "\uE701";
                _netBtn.ToolTip = "Wi-Fi: " + netName;
            }
            else
            {
                _netIcon.Text = "\uE839";
                string displayNet = netName == "以太网" ? Strings.T("以太网", "Ethernet") : netName;
                _netBtn.ToolTip = Strings.T("以太网: ", "Ethernet: ") + displayNet;
            }
        }

        private void RefreshStats()
        {
            // Guard: re-assert top AppBar with a 10s cooldown if WorkArea.Top resets (e.g. Explorer restart)
            if (_reserveTopWorkArea && IsVisible && _hwnd != IntPtr.Zero && !_inFullscreenApp
                && (DateTime.UtcNow - _lastAppBarAttemptUtc).TotalSeconds >= 10.0)
            {
                bool needsReassert = _isPrimaryMonitor
                    ? (SystemParameters.WorkArea.Top < 2)
                    : (!_appBarRegistered);
                if (needsReassert)
                {
                    EnsureTopAppBarRegistered(_appBarRegistered);
                }
            }

            _monitor.Update();

            string appName = NativeMethods.GetActiveProcessFriendlyName(_selfPid);
            if (string.IsNullOrWhiteSpace(appName)) appName = "Finder";
            _activeAppText.Text = appName;
            _activeAppText.ToolTip = appName;

            _lastCpuPct = Math.Round(_monitor.CpuPercent);
            _cpuText.Text = "CPU " + _lastCpuPct + "%";
            ApplyStatusPillVisual(_cpuPill, _cpuText, _lastCpuPct);

            _lastRamPct = _monitor.MemoryPercent;
            _ramText.Text = "RAM " + _monitor.MemoryPercent + "% (" + _monitor.UsedMemoryGB.ToString("0.0") + "G)";
            ApplyStatusPillVisual(_ramPill, _ramText, _lastRamPct);

            // Check network interfaces off the UI thread every 8 seconds while visible
            if (IsVisible)
            {
                RefreshNetworkStatusAsync(false);
            }

            RefreshVolumeIndicatorOnly();
            UpdateBatteryVisual();

            DateTime now = DateTime.Now;
            CultureInfo culture = Strings.IsEnglish
                ? CultureInfo.GetCultureInfo("en-US")
                : CultureInfo.GetCultureInfo("zh-CN");
            _clockText.Text = FormatMenuBarClock(now, culture);
            _clockBtn.ToolTip = Strings.IsEnglish
                ? (now.ToString("D", culture) + " (Click to open Calendar)")
                : (now.ToString("yyyy年M月d日 dddd", culture) + "（点击打开日历）");
        }

        private void ApplyStatusPillVisual(Border pill, TextBlock text, double pct)
        {
            if (pill == null || text == null) return;
            if (pct >= 88)
            {
                pill.Background = _isLightTheme ? BrushStatusHighLight : BrushStatusHigh;
                text.Foreground = _isLightTheme ? BrushStatusHighLightText : BrushFgWhite;
            }
            else if (pct >= 72)
            {
                pill.Background = _isLightTheme ? BrushStatusWarnLight : BrushStatusWarn;
                text.Foreground = _isLightTheme ? BrushStatusWarnLightText : BrushFgWhite;
            }
            else
            {
                if (_isLightTheme)
                    pill.Background = pill.IsMouseOver ? BrushStatusNormalLightHover : BrushStatusNormalLight;
                else
                    pill.Background = pill.IsMouseOver ? BrushStatusNormalHover : BrushStatusNormal;
                text.Foreground = _isLightTheme ? BrushFgDark : BrushFgWhite;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _isClosed = true;
            _inFullscreenApp = false;
            NotifyFullscreenChanged(false);
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            if (_timer != null) _timer.Stop();
            if (_colorTimer != null) _colorTimer.Stop();
            if (_hwndSource != null)
            {
                try { _hwndSource.RemoveHook(WndProcHook); } catch { }
                _hwndSource = null;
            }
            if (_controlCenter != null) { _controlCenter.ForceClose(); _controlCenter = null; }
            if (_trayPopup != null) { _trayPopup.ForceClose(); _trayPopup = null; }
            if (_calendarPopup != null) { _calendarPopup.ForceClose(); _calendarPopup = null; }
            if (_isPrimaryMonitor)
            {
                SystemControls.ReleaseAudioCache();
            }
            UnregisterTopAppBarSafe();
            base.OnClosed(e);
        }
    }
}
