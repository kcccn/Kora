using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Kora
{
    internal class DockWindow : ReusableWindow
    {
        private class DockSlot
        {
            public AppEntry Entry;
            public Border Outer;
            public Border IconBox;
            public Ellipse Dot;
            public TranslateTransform BounceTransform;
            public double CurrentScale = 1.0;
            public double TargetScale = 1.0;
            public double BounceElapsed;
            public double BounceDuration;
            public bool IsDynamic;
            public IntPtr WindowHandle;
            public List<NativeMethods.WindowEntry> Windows = new List<NativeMethods.WindowEntry>();
        }

        private static readonly SolidColorBrush BrushFallbackBorder = CreateFrozenBrush(0x52, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushDotFill = CreateFrozenBrush(0xF0, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushDockOuterBorder = CreateFrozenBrush(0x78, 0x05, 0x07, 0x0C);
        private static readonly SolidColorBrush BrushTooltipBg = CreateFrozenBrush(0xEC, 0x1B, 0x1E, 0x28);
        private static readonly SolidColorBrush BrushTooltipBorder = CreateFrozenBrush(0x46, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTooltipFg = CreateFrozenBrush(0xF8, 0xFF, 0xFF, 0xFF);
        private static readonly LinearGradientBrush BrushDockGlassBg = CreateDockGlassBackground();
        private static readonly LinearGradientBrush BrushDockInnerRim = CreateDockInnerRimBrush();
        private static readonly LinearGradientBrush BrushSeparator = CreateSeparatorBrush();
        private static readonly DropShadowEffect EffectDockShadow = CreateFrozenShadow(22.0, 6.0, 0.50);
        private static readonly DropShadowEffect EffectTooltipShadow = CreateFrozenShadow(12.0, 3.0, 0.44);
        private static readonly FontFamily FontUi = new FontFamily("Segoe UI, Microsoft YaHei UI");
        private static readonly FontFamily FontGlyph = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        private static readonly Dictionary<string, Brush> SquircleBrushCache =
            new Dictionary<string, Brush>(StringComparer.OrdinalIgnoreCase);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush CreateDockGlassBackground()
        {
            LinearGradientBrush brush = new LinearGradientBrush();
            brush.StartPoint = new System.Windows.Point(0.5, 0.0);
            brush.EndPoint = new System.Windows.Point(0.5, 1.0);
            brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xB8, 0x28, 0x2C, 0x3A), 0.0));
            brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xC6, 0x1B, 0x1E, 0x29), 0.45));
            brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xD4, 0x12, 0x15, 0x1F), 1.0));
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush CreateDockInnerRimBrush()
        {
            LinearGradientBrush brush = new LinearGradientBrush();
            brush.StartPoint = new System.Windows.Point(0.5, 0.0);
            brush.EndPoint = new System.Windows.Point(0.5, 1.0);
            brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x56, 0xFF, 0xFF, 0xFF), 0.0));
            brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF), 0.32));
            brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x16, 0xFF, 0xFF, 0xFF), 1.0));
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush CreateSeparatorBrush()
        {
            LinearGradientBrush brush = new LinearGradientBrush();
            brush.StartPoint = new System.Windows.Point(0.5, 0.0);
            brush.EndPoint = new System.Windows.Point(0.5, 1.0);
            brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF), 0.0));
            brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x4E, 0xFF, 0xFF, 0xFF), 0.5));
            brush.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF), 1.0));
            brush.Freeze();
            return brush;
        }

        private static DropShadowEffect CreateFrozenShadow(double blurRadius, double shadowDepth, double opacity)
        {
            DropShadowEffect effect = new DropShadowEffect();
            effect.Color = Colors.Black;
            effect.BlurRadius = blurRadius;
            effect.ShadowDepth = shadowDepth;
            effect.Direction = 270;
            effect.Opacity = opacity;
            effect.Freeze();
            return effect;
        }

        private static System.Windows.Media.Color ParseAccentColor(string accentHex)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(accentHex))
                {
                    object parsed = ColorConverter.ConvertFromString(accentHex);
                    if (parsed is System.Windows.Media.Color)
                    {
                        return (System.Windows.Media.Color)parsed;
                    }
                }
            }
            catch { }
            return System.Windows.Media.Color.FromRgb(0x3B, 0x82, 0xF6);
        }

        private static byte BlendChannel(byte value, byte target, double amount)
        {
            double blended = value + (target - value) * amount;
            if (blended < 0.0) return 0;
            if (blended > 255.0) return 255;
            return (byte)Math.Round(blended);
        }

        private static Brush GetSquircleGradientBrush(string accentHex)
        {
            string key = string.IsNullOrWhiteSpace(accentHex) ? "#3B82F6" : accentHex.Trim();
            Brush cached;
            if (SquircleBrushCache.TryGetValue(key, out cached))
            {
                return cached;
            }

            System.Windows.Media.Color c = ParseAccentColor(key);
            System.Windows.Media.Color top = System.Windows.Media.Color.FromArgb(
                0xF2,
                BlendChannel(c.R, 255, 0.24),
                BlendChannel(c.G, 255, 0.24),
                BlendChannel(c.B, 255, 0.24));
            System.Windows.Media.Color mid = System.Windows.Media.Color.FromArgb(0xF0, c.R, c.G, c.B);
            System.Windows.Media.Color bot = System.Windows.Media.Color.FromArgb(
                0xF6,
                BlendChannel(c.R, 0, 0.26),
                BlendChannel(c.G, 0, 0.26),
                BlendChannel(c.B, 0, 0.26));

            LinearGradientBrush grad = new LinearGradientBrush();
            grad.StartPoint = new System.Windows.Point(0.5, 0.0);
            grad.EndPoint = new System.Windows.Point(0.5, 1.0);
            grad.GradientStops.Add(new GradientStop(top, 0.0));
            grad.GradientStops.Add(new GradientStop(mid, 0.52));
            grad.GradientStops.Add(new GradientStop(bot, 1.0));
            grad.Freeze();

            SquircleBrushCache[key] = grad;
            return grad;
        }

        private readonly List<DockSlot> _slots = new List<DockSlot>();
        private readonly List<AppEntry> _pinnedEntries = new List<AppEntry>();
        private readonly List<AppEntry> _utilityEntries = new List<AppEntry>();
        private readonly HashSet<string> _pinnedProcessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _pinnedAumids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DockSlot> _dynamicSlots = new Dictionary<string, DockSlot>(StringComparer.OrdinalIgnoreCase);
        private readonly Action _openSpotlight;
        private readonly Action _toggleMenuBar;
        private readonly Action _exitApp;
        private readonly IntPtr _selfPid;
        private readonly Stopwatch _animClock = Stopwatch.StartNew();

        private Action<AppConfig> _onConfigChanged;
        private Action<int> _openSettingsTab;
        private AppConfig _currentConfig;
        private string _lastPinnedSignature = "__default__";
        private double _configuredBaseIconSize = BaseIconSize;

        private Grid _dockAssembly;
        private Border _dockGlass;
        private Border _dockInnerRim;
        private TranslateTransform _slideTransform;
        private Canvas _overlayCanvas;
        private StackPanel _iconRow;
        private StackPanel _pinnedRow;
        private Border _dynamicSep;
        private Border _utilitySep;
        private StackPanel _dynamicRow;
        private StackPanel _utilityRow;
        private StackPanel _tooltipContainer;
        private Border _tooltipPill;
        private TextBlock _tooltipText;
        private Polygon _tooltipArrow;
        private HwndSource _hwndSource;
        private DispatcherTimer _animTimer;
        private DispatcherTimer _runningTimer;
        private DispatcherTimer _autoHideTimer;
        private DispatcherTimer _quickRefreshTimer;
        private DispatcherTimer _previewShowTimer;
        private DispatcherTimer _previewHideTimer;
        private DockPreviewWindow _previewWindow;

        private bool _smartAutoHide = true;
        private bool _magnificationEnabled = true;
        private bool _windowPreviewsEnabled = true;
        private string _dockMonitorMode = AppConfig.DockMonitorPrimary;
        private NativeMethods.DisplayMonitorInfo _activeMonitor;
        private bool _hasActiveMonitor;
        private IntPtr _pendingMonitorHandle = IntPtr.Zero;
        private DateTime _pendingMonitorSinceUtc = DateTime.MinValue;
        private bool _isPointerInside;
        private bool _isContextMenuOpen;
        private bool _dockPeeking;
        private bool _fullscreenSuppressed;
        private volatile bool _isClosed;
        private ContextMenu _activeContextMenu;
        private DockSlot _hoveredSlot;
        private DockSlot _pressedSlot;
        private DockSlot _pendingPreviewSlot;
        private DockSlot _activePreviewSlot;
        private DateTime _lastMouseLeaveUtc = DateTime.MinValue;
        private double _baseTop;
        private double _effectiveIconSize = BaseIconSize;
        private double _currentOffsetY;
        private double _targetOffsetY;
        private double _slideVelocityY;
        private double _tooltipOpacity;
        private double _tooltipTargetOpacity;
        private double _tooltipX;
        private double _tooltipTargetX;
        private double _tooltipY;
        private double _tooltipArrowX;
        private bool _tooltipHasPosition;
        private double _lastFrameTimeSec;
        private int _refreshingDots;

        private const double BaseIconSize = 46.0;
        private const double MinIconSize = 30.0;
        private const double MaxScale = 1.52;
        private const double DockWindowHeight = 160.0;
        private const double DockBottomMargin = 12.0;
        private const double HideOffsetY = 104.0;
        private const double BounceHeight = 16.0;
        private const double BounceDurationSec = 0.82;
        private const double TooltipArrowWidth = 10.0;
        private const int PreviewShowDelayMs = 260;
        private const int PreviewHideDelayMs = 220;
        private const double MonitorSwitchDwellMs = 280.0;

        public DockWindow(Action openSpotlight, Action toggleMenuBar, Action exitApp)
            : this(openSpotlight, toggleMenuBar, exitApp, null, null)
        {
        }

        public DockWindow(Action openSpotlight, Action toggleMenuBar, Action exitApp, Action<AppConfig> onConfigChanged, Action<int> openSettingsTab)
        {
            _openSpotlight = openSpotlight;
            _toggleMenuBar = toggleMenuBar;
            _exitApp = exitApp;
            _onConfigChanged = onConfigChanged;
            _openSettingsTab = openSettingsTab;
            _selfPid = (IntPtr)Process.GetCurrentProcess().Id;

            _activeMonitor = NativeMethods.GetPrimaryMonitor();
            _hasActiveMonitor = true;
            double initialScreenW = _activeMonitor.WidthDip > 320.0 ? _activeMonitor.WidthDip : SystemParameters.PrimaryScreenWidth;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Height = DockWindowHeight;
            Width = Math.Min(initialScreenW - 16.0, 1080.0);
            FontFamily = FontUi;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            BuildUI();
            RecalculateDockGeometry(true);

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                _hwndSource = HwndSource.FromHwnd(hwnd);
                if (_hwndSource != null)
                {
                    _hwndSource.AddHook(WndProcHook);
                }

                NativeMethods.ApplyGlassEffect(
                    this,
                    NativeMethods.AccentState.ACCENT_DISABLED,
                    0,
                    false,
                    true,
                    true);

                if (_fullscreenSuppressed && hwnd != IntPtr.Zero)
                {
                    Topmost = false;
                    NativeMethods.SetWindowPos(
                        hwnd,
                        NativeMethods.HWND_BOTTOM,
                        0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                }
            };

            _animTimer = new DispatcherTimer();
            _animTimer.Interval = TimeSpan.FromMilliseconds(16);
            _animTimer.Tick += delegate { AnimateFrame(); };

            _runningTimer = new DispatcherTimer();
            _runningTimer.Interval = TimeSpan.FromSeconds(2);
            _runningTimer.Tick += delegate { RefreshRunningDots(); };

            _autoHideTimer = new DispatcherTimer();
            _autoHideTimer.Interval = TimeSpan.FromMilliseconds(50);
            _autoHideTimer.Tick += delegate { UpdateSmartAutoHide(); };

            _quickRefreshTimer = new DispatcherTimer();
            _quickRefreshTimer.Tick += delegate
            {
                _quickRefreshTimer.Stop();
                if (!_isClosed && IsVisible) RefreshRunningDots();
            };

            _previewShowTimer = new DispatcherTimer();
            _previewShowTimer.Interval = TimeSpan.FromMilliseconds(PreviewShowDelayMs);
            _previewShowTimer.Tick += delegate
            {
                _previewShowTimer.Stop();
                if (_isClosed || !IsVisible || _fullscreenSuppressed || _isContextMenuOpen || !_windowPreviewsEnabled)
                    return;
                if (_isPointerInside && _hoveredSlot != null && _hoveredSlot == _pendingPreviewSlot && CanShowPreviewForSlot(_hoveredSlot))
                {
                    ShowPreviewForSlot(_hoveredSlot);
                }
            };

            _previewHideTimer = new DispatcherTimer();
            _previewHideTimer.Interval = TimeSpan.FromMilliseconds(PreviewHideDelayMs);
            _previewHideTimer.Tick += delegate
            {
                _previewHideTimer.Stop();
                if (_isClosed) return;
                if (ShouldKeepPreviewOpen()) return;
                HidePreviewImmediate();
            };

            Loaded += delegate
            {
                if (_isClosed || !IsVisible) return;
                if (CanRepositionWindow())
                {
                    RecalculateDockGeometry(true);
                }
                _runningTimer.Start();
                SyncAutoHideTimerState();
                RefreshRunningDots();
            };

            IsVisibleChanged += delegate
            {
                if (_isClosed) return;
                if (IsVisible)
                {
                    if (IsLoaded)
                    {
                        _runningTimer.Start();
                        SyncAutoHideTimerState();
                        RefreshRunningDots();
                        if (!_fullscreenSuppressed)
                        {
                            if (!_smartAutoHide) SetTargetOffsetY(0.0);
                            UpdateSmartAutoHide();
                        }
                    }
                }
                else
                {
                    _runningTimer.Stop();
                    _autoHideTimer.Stop();
                    _quickRefreshTimer.Stop();
                    _animTimer.Stop();
                    HidePreviewImmediate();
                    if (_activeContextMenu != null)
                    {
                        _activeContextMenu.IsOpen = false;
                    }
                    ResetHoverState(true);
                }
            };

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_DPICHANGED && !_isClosed)
            {
                Dispatcher.BeginInvoke((Action)delegate
                {
                    if (!_isClosed) RecalculateDockGeometry(CanRepositionWindow());
                });
            }
            return IntPtr.Zero;
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_isClosed) return;
            Dispatcher.BeginInvoke((Action)delegate
            {
                if (_isClosed) return;
                HidePreviewImmediate();
                RefreshActiveMonitorAfterDisplayChange();
                RecalculateDockGeometry(CanRepositionWindow());
            });
        }

        internal static double ComputeMagnificationScale(double dx, double spreadRadius, double maxScale)
        {
            if (spreadRadius <= 0.0 || maxScale <= 1.0) return 1.0;
            double absDx = Math.Abs(dx);
            if (absDx >= spreadRadius) return 1.0;
            double t = Math.Cos((absDx / spreadRadius) * (Math.PI / 2.0));
            return 1.0 + (maxScale - 1.0) * (t * t);
        }

        internal static double ComputeBounceOffsetY(double elapsedSec, double durationSec, double maxHeight)
        {
            if (elapsedSec <= 0.0 || durationSec <= 0.0 || elapsedSec >= durationSec || maxHeight <= 0.0)
                return 0.0;
            double progress = elapsedSec / durationSec;
            const double split = 0.56;
            if (progress < split)
            {
                double u = progress / split;
                return -maxHeight * 4.0 * u * (1.0 - u);
            }
            else
            {
                double u = (progress - split) / (1.0 - split);
                return -(maxHeight * 0.45) * 4.0 * u * (1.0 - u);
            }
        }

        internal static void StepCriticallyDampedSpring(
            ref double current,
            ref double velocity,
            double target,
            double omega,
            double dt)
        {
            if (dt <= 0.0 || omega <= 0.0) return;
            double x0 = current - target;
            double expTerm = Math.Exp(-omega * dt);
            double c2 = velocity + omega * x0;
            current = target + (x0 + c2 * dt) * expTerm;
            velocity = (velocity - omega * c2 * dt) * expTerm;
        }

        public void SetCallbacks(Action<AppConfig> onConfigChanged, Action<int> openSettingsTab)
        {
            _onConfigChanged = onConfigChanged;
            _openSettingsTab = openSettingsTab;
        }

        public void ApplyConfig(AppConfig cfg)
        {
            if (_isClosed || cfg == null) return;
            _currentConfig = cfg.Clone();

            bool autoHideChanged = (_smartAutoHide != cfg.DockSmartAutoHide);
            _smartAutoHide = cfg.DockSmartAutoHide;
            if (autoHideChanged)
            {
                if (!_smartAutoHide && !_fullscreenSuppressed)
                {
                    _dockPeeking = false;
                    SetTargetOffsetY(0.0);
                }
                SyncAutoHideTimerState();
            }

            bool magChanged = (_magnificationEnabled != cfg.DockMagnification);
            _magnificationEnabled = cfg.DockMagnification;
            if (magChanged && !_magnificationEnabled)
            {
                for (int i = 0; i < _slots.Count; i++) _slots[i].TargetScale = 1.0;
                EnsureAnimating();
            }

            _windowPreviewsEnabled = cfg.DockWindowPreviews;
            if (!_windowPreviewsEnabled)
            {
                HidePreviewImmediate();
            }

            string newMonitorMode = string.Equals(
                cfg.DockMonitorMode,
                AppConfig.DockMonitorFollowCursor,
                StringComparison.OrdinalIgnoreCase)
                ? AppConfig.DockMonitorFollowCursor
                : AppConfig.DockMonitorPrimary;
            bool monitorModeChanged = !string.Equals(_dockMonitorMode, newMonitorMode, StringComparison.OrdinalIgnoreCase);
            _dockMonitorMode = newMonitorMode;
            if (monitorModeChanged)
            {
                _pendingMonitorHandle = IntPtr.Zero;
                if (!IsFollowCursorMode())
                {
                    NativeMethods.DisplayMonitorInfo primary = NativeMethods.GetPrimaryMonitor();
                    if (!_hasActiveMonitor || !MonitorsEquivalent(_activeMonitor, primary))
                    {
                        HidePreviewImmediate();
                        _activeMonitor = primary;
                        _hasActiveMonitor = true;
                        RecalculateDockGeometry(CanRepositionWindow());
                    }
                }
                SyncAutoHideTimerState();
            }

            double clampedBase = cfg.DockBaseIconSize;
            if (double.IsNaN(clampedBase) || double.IsInfinity(clampedBase)) clampedBase = BaseIconSize;
            if (clampedBase < AppConfig.MinDockBaseIconSize) clampedBase = AppConfig.MinDockBaseIconSize;
            if (clampedBase > AppConfig.MaxDockBaseIconSize) clampedBase = AppConfig.MaxDockBaseIconSize;
            bool baseSizeChanged = Math.Abs(_configuredBaseIconSize - clampedBase) > 0.25;
            _configuredBaseIconSize = clampedBase;

            string newSig = ComputePinnedSignature(cfg.PinnedDockItems);
            bool pinnedChanged = !string.Equals(newSig, _lastPinnedSignature, StringComparison.Ordinal);
            if (pinnedChanged)
            {
                _lastPinnedSignature = newSig;
                List<AppEntry> rebuilt = AppIndexer.BuildDockItemsFromConfig(cfg, _openSpotlight);
                RebuildPinnedAndUtilitySlots(rebuilt);
            }
            else if (baseSizeChanged)
            {
                RecalculateDockGeometry(CanRepositionWindow());
            }

            ReloadLanguage();
        }

        public void ReloadLanguage()
        {
            if (_isClosed) return;
            UpdateKnownEntryLocalizedName(_pinnedEntries);
            UpdateKnownEntryLocalizedName(_utilityEntries);
            if (_hoveredSlot != null && _tooltipContainer != null && _tooltipContainer.Visibility == Visibility.Visible)
            {
                UpdateTooltipTarget(_hoveredSlot, false);
            }
        }

        private static void UpdateKnownEntryLocalizedName(List<AppEntry> entries)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                AppEntry e = entries[i];
                if (e == null) continue;
                if (string.Equals(e.ProcessName, "__spotlight__", StringComparison.OrdinalIgnoreCase)
                    && (e.Name == "聚焦搜索" || e.Name == "Spotlight"))
                {
                    e.Name = Strings.T("聚焦搜索", "Spotlight");
                }
                else if (string.Equals(e.ProcessName, "WindowsTerminal", StringComparison.OrdinalIgnoreCase)
                    && (e.Name == "终端" || e.Name == "Terminal"))
                {
                    e.Name = Strings.T("终端", "Terminal");
                }
                else if (string.Equals(e.ProcessName, "Taskmgr", StringComparison.OrdinalIgnoreCase)
                    && (e.Name == "任务管理器" || e.Name == "Task Manager"))
                {
                    e.Name = Strings.T("任务管理器", "Task Manager");
                }
                else if (string.Equals(e.ProcessName, "SystemSettings", StringComparison.OrdinalIgnoreCase)
                    && (e.Name == "系统设置" || e.Name == "Settings"))
                {
                    e.Name = Strings.T("系统设置", "Settings");
                }
                else if (string.Equals(e.ProcessName, "__trash__", StringComparison.OrdinalIgnoreCase)
                    && (e.Name == "废纸篓" || e.Name == "Trash"))
                {
                    e.Name = Strings.T("废纸篓", "Trash");
                }
            }
        }

        private static bool IsTrashEntry(AppEntry entry)
        {
            return entry != null && string.Equals(entry.ProcessName, "__trash__", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsUtilityEntry(AppEntry entry)
        {
            if (entry == null) return false;
            return IsTrashEntry(entry)
                || string.Equals(entry.ProcessName, "SystemSettings", StringComparison.OrdinalIgnoreCase);
        }

        private static string ComputePinnedSignature(List<PinnedDockItem> items)
        {
            if (items == null || items.Count == 0) return "__default__";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < items.Count; i++)
            {
                PinnedDockItem it = items[i];
                if (it == null) continue;
                sb.Append(it.Name ?? "").Append('|')
                  .Append(it.Path ?? "").Append('|')
                  .Append(it.Aumid ?? "").Append('|')
                  .Append(it.ShellParsingName ?? "").Append('|')
                  .Append(it.ProcessName ?? "").Append('|')
                  .Append(it.IsSpecial ? '1' : '0').Append('\n');
            }
            return sb.ToString();
        }

        private void PersistConfigChange(bool includePinnedItems)
        {
            if (_onConfigChanged == null) return;
            AppConfig next = _currentConfig != null ? _currentConfig.Clone() : new AppConfig();
            next.DockSmartAutoHide = _smartAutoHide;
            next.DockMagnification = _magnificationEnabled;
            next.DockBaseIconSize = _configuredBaseIconSize;
            next.DockMonitorMode = _dockMonitorMode;
            next.DockWindowPreviews = _windowPreviewsEnabled;
            if (includePinnedItems)
            {
                List<AppEntry> combined = new List<AppEntry>(_pinnedEntries.Count + _utilityEntries.Count);
                combined.AddRange(_pinnedEntries);
                combined.AddRange(_utilityEntries);
                next.PinnedDockItems = AppIndexer.ToPinnedDockItems(combined);
                _lastPinnedSignature = ComputePinnedSignature(next.PinnedDockItems);
            }
            _currentConfig = next.Clone();
            _onConfigChanged(next);
        }

        private void RebuildPinnedAndUtilitySlots(List<AppEntry> items)
        {
            if (_pinnedRow == null || _utilityRow == null) return;

            if (_hoveredSlot != null && !_hoveredSlot.IsDynamic)
            {
                _hoveredSlot = null;
                _tooltipTargetOpacity = 0.0;
            }
            if (_pressedSlot != null && !_pressedSlot.IsDynamic)
            {
                _pressedSlot = null;
            }
            if (_pendingPreviewSlot != null && !_pendingPreviewSlot.IsDynamic)
            {
                _pendingPreviewSlot = null;
                if (_previewShowTimer != null) _previewShowTimer.Stop();
            }
            if (_activePreviewSlot != null && !_activePreviewSlot.IsDynamic)
            {
                HidePreviewImmediate();
            }

            _pinnedEntries.Clear();
            _utilityEntries.Clear();
            _pinnedProcessNames.Clear();
            _pinnedAumids.Clear();
            _pinnedRow.Children.Clear();
            _utilityRow.Children.Clear();

            for (int i = _slots.Count - 1; i >= 0; i--)
            {
                if (!_slots[i].IsDynamic)
                {
                    _slots.RemoveAt(i);
                }
            }

            List<DockSlot> newPinnedSlots = new List<DockSlot>();
            List<DockSlot> newUtilitySlots = new List<DockSlot>();

            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    AppEntry entry = items[i];
                    if (entry == null) continue;
                    if (!string.IsNullOrEmpty(entry.ProcessName)
                        && !string.Equals(entry.ProcessName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                    {
                        _pinnedProcessNames.Add(entry.ProcessName);
                    }
                    if (!string.IsNullOrEmpty(entry.Aumid))
                    {
                        _pinnedAumids.Add(entry.Aumid);
                    }

                    DockSlot slot = CreateDockSlot(entry, false, IntPtr.Zero);
                    if (IsUtilityEntry(entry))
                    {
                        _utilityEntries.Add(entry);
                        _utilityRow.Children.Add(slot.Outer);
                        newUtilitySlots.Add(slot);
                    }
                    else
                    {
                        _pinnedEntries.Add(entry);
                        _pinnedRow.Children.Add(slot.Outer);
                        newPinnedSlots.Add(slot);
                    }
                }
            }

            // Drop any dynamic slots that are now covered by pinned processes or AUMIDs
            List<string> dynToRemove = new List<string>();
            foreach (KeyValuePair<string, DockSlot> kv in _dynamicSlots)
            {
                DockSlot ds = kv.Value;
                if (ds != null && ds.Entry != null)
                {
                    bool matchedProc = !string.IsNullOrEmpty(ds.Entry.ProcessName)
                        && _pinnedProcessNames.Contains(ds.Entry.ProcessName);
                    bool matchedAumid = !string.IsNullOrEmpty(ds.Entry.Aumid)
                        && _pinnedAumids.Contains(ds.Entry.Aumid);
                    if (matchedProc || matchedAumid)
                    {
                        dynToRemove.Add(kv.Key);
                    }
                }
            }
            for (int i = 0; i < dynToRemove.Count; i++)
            {
                DockSlot dead = _dynamicSlots[dynToRemove[i]];
                if (_hoveredSlot == dead) { _hoveredSlot = null; _tooltipTargetOpacity = 0.0; }
                if (_pressedSlot == dead) { _pressedSlot = null; }
                if (_pendingPreviewSlot == dead) { _pendingPreviewSlot = null; if (_previewShowTimer != null) _previewShowTimer.Stop(); }
                if (_activePreviewSlot == dead) { HidePreviewImmediate(); }
                _dynamicSlots.Remove(dynToRemove[i]);
                _slots.Remove(dead);
                if (_dynamicRow != null) _dynamicRow.Children.Remove(dead.Outer);
            }

            // Reorder _slots to match visual left-to-right order: [Pinned] [Dynamic] [Utility]
            List<DockSlot> dynamicRemaining = new List<DockSlot>(_slots);
            _slots.Clear();
            _slots.AddRange(newPinnedSlots);
            _slots.AddRange(dynamicRemaining);
            _slots.AddRange(newUtilitySlots);

            if (_dynamicSep != null)
            {
                _dynamicSep.Visibility = _dynamicSlots.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_utilitySep != null)
            {
                _utilitySep.Visibility = _utilityEntries.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            RecalculateDockGeometry(CanRepositionWindow());
            if (IsLoaded && IsVisible)
            {
                ScheduleQuickRefresh(120);
            }
        }

        private void PinDynamicSlot(DockSlot slot)
        {
            if (slot == null || !slot.IsDynamic || slot.Entry == null) return;
            AppEntry src = slot.Entry;
            AppEntry pinned = new AppEntry
            {
                Name = src.Name,
                Path = src.Path,
                ResolvedTarget = (!string.IsNullOrEmpty(src.Path) && File.Exists(src.Path)) ? src.Path : src.ResolvedTarget,
                Aumid = src.Aumid,
                ShellParsingName = !string.IsNullOrEmpty(src.ShellParsingName)
                    ? src.ShellParsingName
                    : (!string.IsNullOrEmpty(src.Aumid) ? ("shell:AppsFolder\\" + src.Aumid) : null),
                ProcessName = src.ProcessName,
                Icon = src.Icon,
                Glyph = string.IsNullOrEmpty(src.Glyph) ? "\uE737" : src.Glyph,
                AccentHex = string.IsNullOrEmpty(src.AccentHex) ? "#3B82F6" : src.AccentHex,
                IsSpecial = false
            };

            List<AppEntry> combined = new List<AppEntry>(_pinnedEntries.Count + _utilityEntries.Count + 1);
            combined.AddRange(_pinnedEntries);
            combined.Add(pinned);
            combined.AddRange(_utilityEntries);
            RebuildPinnedAndUtilitySlots(combined);
            PersistConfigChange(true);
        }

        private void UnpinEntry(AppEntry entry)
        {
            if (entry == null || entry.IsSpecial || IsTrashEntry(entry)) return;
            bool removed = _pinnedEntries.Remove(entry);
            if (!removed)
            {
                removed = _utilityEntries.Remove(entry);
            }
            if (!removed) return;

            List<AppEntry> combined = new List<AppEntry>(_pinnedEntries.Count + _utilityEntries.Count);
            combined.AddRange(_pinnedEntries);
            combined.AddRange(_utilityEntries);
            RebuildPinnedAndUtilitySlots(combined);
            PersistConfigChange(true);
        }

        private void MovePinnedEntry(AppEntry entry, int delta)
        {
            if (entry == null) return;
            int idx = _pinnedEntries.IndexOf(entry);
            int targetIdx = idx + delta;
            if (idx < 0 || targetIdx < 0 || targetIdx >= _pinnedEntries.Count) return;

            AppEntry swap = _pinnedEntries[targetIdx];
            _pinnedEntries[targetIdx] = _pinnedEntries[idx];
            _pinnedEntries[idx] = swap;

            List<AppEntry> combined = new List<AppEntry>(_pinnedEntries.Count + _utilityEntries.Count);
            combined.AddRange(_pinnedEntries);
            combined.AddRange(_utilityEntries);
            RebuildPinnedAndUtilitySlots(combined);
            PersistConfigChange(true);
        }

        private static void LaunchEmptyRecycleBinAsync()
        {
            Thread t = new Thread(delegate()
            {
                NativeMethods.EmptyRecycleBin(IntPtr.Zero);
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        internal static void ComputeDockLayoutMetrics(
            double screenDipWidth,
            int slotCount,
            int separatorCount,
            out double iconSize,
            out double windowWidth)
        {
            ComputeDockLayoutMetrics(screenDipWidth, slotCount, separatorCount, BaseIconSize, out iconSize, out windowWidth);
        }

        internal static void ComputeDockLayoutMetrics(
            double screenDipWidth,
            int slotCount,
            int separatorCount,
            double preferredBaseIconSize,
            out double iconSize,
            out double windowWidth)
        {
            double safeScreenW = screenDipWidth > 320.0 ? screenDipWidth : 1280.0;
            double maxW = Math.Max(420.0, safeScreenW - 16.0);
            int safeSlots = Math.Max(1, slotCount);
            int safeSeps = Math.Max(0, separatorCount);
            double maxPreferred = preferredBaseIconSize;
            if (double.IsNaN(maxPreferred) || double.IsInfinity(maxPreferred)) maxPreferred = BaseIconSize;
            if (maxPreferred < MinIconSize) maxPreferred = MinIconSize;
            if (maxPreferred > AppConfig.MaxDockBaseIconSize) maxPreferred = AppConfig.MaxDockBaseIconSize;

            // Overhead: separators + pill horizontal margins + shadow clearance
            double fixedOverhead = safeSeps * 15.0 + 24.0 + 64.0;
            // Per-icon footprint (icon + horizontal padding) + magnification wave expansion headroom
            double perIconFactor = safeSlots * 1.22 + 1.65;
            double fitIconSize = (maxW - fixedOverhead) / perIconFactor;

            iconSize = Math.Max(MinIconSize, Math.Min(maxPreferred, Math.Floor(fitIconSize)));
            double halfPad = Math.Max(3.0, Math.Round(iconSize * 0.10));
            double desiredW = safeSlots * (iconSize + halfPad * 2.0) + fixedOverhead + iconSize * 1.65;
            windowWidth = Math.Min(maxW, Math.Max(640.0, desiredW));
        }

        internal static void ComputeTooltipPosition(
            double iconCenterX,
            double iconTopY,
            double canvasWidth,
            double tooltipWidth,
            double tooltipHeight,
            double arrowWidth,
            out double left,
            out double top,
            out double arrowLeft)
        {
            double maxLeft = Math.Max(4.0, canvasWidth - tooltipWidth - 4.0);
            left = Math.Max(4.0, Math.Min(maxLeft, iconCenterX - (tooltipWidth / 2.0)));
            top = Math.Max(2.0, iconTopY - tooltipHeight - 8.0);
            double desiredArrow = iconCenterX - left - (arrowWidth / 2.0);
            double minArrow = Math.Min(10.0, Math.Max(0.0, (tooltipWidth - arrowWidth) / 2.0));
            double maxArrow = Math.Max(minArrow, tooltipWidth - arrowWidth - 10.0);
            arrowLeft = Math.Max(minArrow, Math.Min(maxArrow, desiredArrow));
        }

        private bool CanRepositionWindow()
        {
            return Left > -5000.0 || Top > -5000.0;
        }

        private bool IsFollowCursorMode()
        {
            return string.Equals(_dockMonitorMode, AppConfig.DockMonitorFollowCursor, StringComparison.OrdinalIgnoreCase);
        }

        private static bool MonitorsEquivalent(NativeMethods.DisplayMonitorInfo a, NativeMethods.DisplayMonitorInfo b)
        {
            return a.Handle == b.Handle
                && a.BoundsPx.left == b.BoundsPx.left
                && a.BoundsPx.top == b.BoundsPx.top
                && a.BoundsPx.right == b.BoundsPx.right
                && a.BoundsPx.bottom == b.BoundsPx.bottom
                && Math.Abs(a.DpiX - b.DpiX) < 0.5
                && Math.Abs(a.DpiY - b.DpiY) < 0.5;
        }

        private NativeMethods.DisplayMonitorInfo EnsureActiveMonitor()
        {
            if (!_hasActiveMonitor
                || _activeMonitor.WidthDip <= 100.0
                || _activeMonitor.HeightDip <= 100.0
                || _activeMonitor.BoundsPx.right <= _activeMonitor.BoundsPx.left
                || _activeMonitor.BoundsPx.bottom <= _activeMonitor.BoundsPx.top)
            {
                _activeMonitor = NativeMethods.GetPrimaryMonitor();
                _hasActiveMonitor = true;
            }
            return _activeMonitor;
        }

        private void RefreshActiveMonitorAfterDisplayChange()
        {
            _pendingMonitorHandle = IntPtr.Zero;
            if (!IsFollowCursorMode())
            {
                _activeMonitor = NativeMethods.GetPrimaryMonitor();
                _hasActiveMonitor = true;
                return;
            }

            List<NativeMethods.DisplayMonitorInfo> all = NativeMethods.GetAllMonitors();
            if (_hasActiveMonitor)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (_activeMonitor.Handle != IntPtr.Zero && all[i].Handle == _activeMonitor.Handle)
                    {
                        _activeMonitor = all[i];
                        return;
                    }
                }
                if (!string.IsNullOrEmpty(_activeMonitor.DeviceName))
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (string.Equals(all[i].DeviceName, _activeMonitor.DeviceName, StringComparison.OrdinalIgnoreCase))
                        {
                            _activeMonitor = all[i];
                            return;
                        }
                    }
                }
            }

            _activeMonitor = NativeMethods.GetPrimaryMonitor();
            _hasActiveMonitor = true;
        }

        private void SwitchActiveMonitor(NativeMethods.DisplayMonitorInfo target, bool peekImmediately)
        {
            if (_isClosed) return;
            HidePreviewImmediate();
            _pendingMonitorHandle = IntPtr.Zero;
            _activeMonitor = target;
            _hasActiveMonitor = true;
            RecalculateDockGeometry(true);

            if (peekImmediately)
            {
                _dockPeeking = true;
                _lastMouseLeaveUtc = DateTime.UtcNow;
                SetTargetOffsetY(0.0);
            }
        }

        internal static int GetDockAnchorBottomPx(NativeMethods.DisplayMonitorInfo mon)
        {
            // When a real visible native Windows taskbar sits at the bottom of the monitor,
            // WorkAreaPx.bottom sits above it (>= 24px inset). Ignore the thin 1-4px hot-edge
            // strip reserved under Windows auto-hide (ABS_AUTOHIDE) so the Dock sits flush.
            int bottomInset = mon.BoundsPx.bottom - mon.WorkAreaPx.bottom;
            if (bottomInset >= 24 && mon.WorkAreaPx.bottom > mon.BoundsPx.top)
            {
                return mon.WorkAreaPx.bottom;
            }
            return mon.BoundsPx.bottom;
        }

        private void RefreshActiveMonitorWorkArea()
        {
            if (!_hasActiveMonitor) return;
            NativeMethods.DisplayMonitorInfo refreshed = _activeMonitor.IsPrimary
                ? NativeMethods.GetPrimaryMonitor()
                : NativeMethods.GetMonitorAtPoint(
                    (_activeMonitor.BoundsPx.left + _activeMonitor.BoundsPx.right) / 2,
                    (_activeMonitor.BoundsPx.top + _activeMonitor.BoundsPx.bottom) / 2);
            if (refreshed.WorkAreaPx.bottom != _activeMonitor.WorkAreaPx.bottom
                || refreshed.WorkAreaPx.top != _activeMonitor.WorkAreaPx.top)
            {
                _activeMonitor = refreshed;
                RecalculateDockGeometry(CanRepositionWindow());
            }
        }

        private void RecalculateDockGeometry(bool repositionWindow)
        {
            NativeMethods.DisplayMonitorInfo mon = EnsureActiveMonitor();
            double screenDipW = mon.WidthDip > 100.0 ? mon.WidthDip : SystemParameters.PrimaryScreenWidth;
            double screenDipH = mon.HeightDip > 100.0 ? mon.HeightDip : SystemParameters.PrimaryScreenHeight;

            int sepCount = (_dynamicSlots.Count > 0 ? 1 : 0) + (_utilityEntries.Count > 0 ? 1 : 0);
            double newIconSize, targetW;
            ComputeDockLayoutMetrics(screenDipW, _slots.Count, sepCount, _configuredBaseIconSize, out newIconSize, out targetW);
            double maxFitW = Math.Max(240.0, screenDipW - 16.0);
            if (targetW > maxFitW) targetW = maxFitW;

            bool iconSizeChanged = Math.Abs(_effectiveIconSize - newIconSize) > 0.5;
            _effectiveIconSize = newIconSize;

            if (iconSizeChanged || _dockGlass != null)
            {
                ApplyEffectiveSizingMetrics(iconSizeChanged);
            }

            if (Math.Abs(Width - targetW) > 1.0)
            {
                Width = targetW;
            }

            if (repositionWindow)
            {
                double monScaleX = (mon.DpiX >= 48.0) ? (mon.DpiX / 96.0) : 1.0;
                double monScaleY = (mon.DpiY >= 48.0) ? (mon.DpiY / 96.0) : 1.0;
                int monPxW = Math.Max(1, mon.BoundsPx.right - mon.BoundsPx.left);
                int targetPxW = (int)Math.Round(Width * monScaleX);
                int targetPxH = (int)Math.Round(Height * monScaleY);
                int targetPxLeft = mon.BoundsPx.left + (int)Math.Round((monPxW - targetPxW) / 2.0);
                int targetPxTop = GetDockAnchorBottomPx(mon) - targetPxH;

                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                PresentationSource src = PresentationSource.FromVisual(this);
                if (hwnd != IntPtr.Zero && src != null && src.CompositionTarget != null)
                {
                    Matrix toDevice = src.CompositionTarget.TransformToDevice;
                    bool sameDpi = Math.Abs(toDevice.M11 - monScaleX) < 0.02 && Math.Abs(toDevice.M22 - monScaleY) < 0.02;
                    if (sameDpi)
                    {
                        Matrix fromDevice = src.CompositionTarget.TransformFromDevice;
                        Left = Math.Round(targetPxLeft * fromDevice.M11);
                        _baseTop = Math.Round(targetPxTop * fromDevice.M22);
                        Top = _baseTop;
                    }
                    else
                    {
                        NativeMethods.SetWindowPos(
                            hwnd,
                            IntPtr.Zero,
                            targetPxLeft,
                            targetPxTop,
                            targetPxW,
                            targetPxH,
                            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
                        _baseTop = Math.Round(targetPxTop / monScaleY);
                    }
                }
                else
                {
                    NativeMethods.DisplayMonitorInfo primary = mon.IsPrimary ? mon : NativeMethods.GetPrimaryMonitor();
                    double initScaleX = (primary.DpiX >= 48.0) ? (primary.DpiX / 96.0) : 1.0;
                    double initScaleY = (primary.DpiY >= 48.0) ? (primary.DpiY / 96.0) : 1.0;
                    Left = Math.Round(targetPxLeft / initScaleX);
                    _baseTop = Math.Round(targetPxTop / initScaleY);
                    Top = _baseTop;
                }
            }
        }

        private void ApplyEffectiveSizingMetrics(bool updateSlotSizes)
        {
            double glassHeight = Math.Round(_effectiveIconSize + 19.0);
            double glassRadius = Math.Max(16.0, Math.Round(glassHeight * 0.32));
            if (_dockGlass != null)
            {
                _dockGlass.Height = glassHeight;
                _dockGlass.CornerRadius = new CornerRadius(glassRadius);
            }
            if (_dockInnerRim != null)
            {
                _dockInnerRim.CornerRadius = new CornerRadius(Math.Max(15.0, glassRadius - 1.0));
            }

            double sepHeight = Math.Max(22.0, Math.Round(_effectiveIconSize * 0.76));
            double sepBottom = Math.Max(9.0, Math.Round(8.0 + (_effectiveIconSize - sepHeight) / 2.0));
            Thickness sepMargin = new Thickness(7, 0, 7, sepBottom);
            if (_dynamicSep != null)
            {
                _dynamicSep.Height = sepHeight;
                _dynamicSep.Margin = sepMargin;
            }
            if (_utilitySep != null)
            {
                _utilitySep.Height = sepHeight;
                _utilitySep.Margin = sepMargin;
            }

            if (updateSlotSizes)
            {
                double halfPad = Math.Max(3.0, Math.Round(_effectiveIconSize * 0.10));
                Thickness slotPad = new Thickness(halfPad, 0, halfPad, 0);
                for (int i = 0; i < _slots.Count; i++)
                {
                    DockSlot slot = _slots[i];
                    slot.Outer.Padding = slotPad;
                    ApplySlotDimensions(slot, _effectiveIconSize * slot.CurrentScale);
                }
            }
        }

        private void SyncAutoHideTimerState()
        {
            if (_autoHideTimer == null) return;
            bool followCursor = IsFollowCursorMode();
            bool previewVisible = (_previewWindow != null && _previewWindow.IsVisible);
            bool shouldRun = !_isClosed && !_fullscreenSuppressed && IsVisible && IsLoaded
                && (_smartAutoHide || _isPointerInside || followCursor || previewVisible);
            if (shouldRun)
            {
                if (!_autoHideTimer.IsEnabled) _autoHideTimer.Start();
            }
            else
            {
                if (_autoHideTimer.IsEnabled) _autoHideTimer.Stop();
            }
        }

        internal bool IsFullscreenSuppressed
        {
            get { return _fullscreenSuppressed; }
        }

        public void SetFullscreenSuppressed(bool suppressed)
        {
            if (_isClosed || _fullscreenSuppressed == suppressed) return;
            _fullscreenSuppressed = suppressed;

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (suppressed)
            {
                HidePreviewImmediate();
                if (_activeContextMenu != null)
                {
                    _activeContextMenu.IsOpen = false;
                }
                if (IsVisible)
                {
                    HideDockCleanly();
                }
                else
                {
                    _dockPeeking = false;
                    ResetHoverState(true);
                    _targetOffsetY = HideOffsetY;
                    _currentOffsetY = HideOffsetY;
                    _slideVelocityY = 0.0;
                    if (_slideTransform != null) _slideTransform.Y = HideOffsetY;
                    if (_dockAssembly != null) _dockAssembly.Visibility = Visibility.Hidden;
                }
                Topmost = false;
                if (hwnd != IntPtr.Zero)
                {
                    NativeMethods.SetWindowPos(
                        hwnd,
                        NativeMethods.HWND_BOTTOM,
                        0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                }
                SyncAutoHideTimerState();
            }
            else
            {
                Topmost = true;
                if (hwnd != IntPtr.Zero)
                {
                    NativeMethods.SetWindowPos(
                        hwnd,
                        NativeMethods.HWND_TOPMOST,
                        0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                }
                SyncAutoHideTimerState();
                if (IsVisible)
                {
                    if (!_smartAutoHide)
                    {
                        SetTargetOffsetY(0.0);
                    }
                    UpdateSmartAutoHide();
                }
            }
        }

        private void ScheduleQuickRefresh(int delayMs)
        {
            if (_isClosed || !IsVisible || _quickRefreshTimer == null) return;
            _quickRefreshTimer.Stop();
            _quickRefreshTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(120, delayMs));
            _quickRefreshTimer.Start();
        }

        private void EnsureAnimating()
        {
            if (_isClosed || !IsVisible || _animTimer == null) return;
            if (!_animTimer.IsEnabled)
            {
                _lastFrameTimeSec = _animClock.Elapsed.TotalSeconds;
                _animTimer.Start();
            }
        }

        private void SetTargetOffsetY(double target)
        {
            if (target < HideOffsetY - 0.1 && _dockAssembly != null && _dockAssembly.Visibility != Visibility.Visible)
            {
                _dockAssembly.Visibility = Visibility.Visible;
            }
            if (Math.Abs(_targetOffsetY - target) > 0.01)
            {
                _targetOffsetY = target;
                EnsureAnimating();
            }
        }

        private void ResetHoverState(bool immediate)
        {
            _isPointerInside = false;
            _hoveredSlot = null;
            if (_pressedSlot != null)
            {
                _pressedSlot.IconBox.Opacity = 1.0;
                _pressedSlot = null;
            }
            _tooltipTargetOpacity = 0.0;

            for (int i = 0; i < _slots.Count; i++)
            {
                DockSlot slot = _slots[i];
                slot.TargetScale = 1.0;
                if (immediate)
                {
                    slot.CurrentScale = 1.0;
                    slot.BounceDuration = 0.0;
                    slot.BounceElapsed = 0.0;
                    if (slot.BounceTransform != null) slot.BounceTransform.Y = 0.0;
                    ApplySlotDimensions(slot, _effectiveIconSize);
                }
            }

            if (immediate)
            {
                _tooltipOpacity = 0.0;
                _tooltipHasPosition = false;
                if (_tooltipContainer != null)
                {
                    _tooltipContainer.Opacity = 0.0;
                    _tooltipContainer.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                EnsureAnimating();
            }

            SyncAutoHideTimerState();
        }

        private void HideDockCleanly()
        {
            _dockPeeking = false;
            HidePreviewImmediate();
            ResetHoverState(false);
            SetTargetOffsetY(HideOffsetY);
        }

        private void UpdateSmartAutoHide()
        {
            if (_isClosed || !IsVisible || _dockGlass == null || _dockGlass.ActualWidth <= 0 || _dockGlass.ActualHeight <= 0)
                return;

            if (_fullscreenSuppressed)
            {
                if (_dockPeeking || _targetOffsetY < HideOffsetY - 0.1)
                {
                    HideDockCleanly();
                }
                return;
            }

            NativeMethods.POINT pt;
            bool hasCursor = NativeMethods.GetCursorPos(out pt);

            PresentationSource src = PresentationSource.FromVisual(this);
            if (src == null || src.CompositionTarget == null) return;
            Matrix scale = src.CompositionTarget.TransformToDevice;
            double dpiX = scale.M11;
            double dpiY = scale.M22;

            // Watchdog for missed WPF MouseLeave on DockWindow (e.g. fast flick or Alt+Tab)
            if (_isPointerInside && !_isContextMenuOpen && hasCursor)
            {
                bool outsideDock = false;
                IntPtr dockHwnd = new WindowInteropHelper(this).Handle;
                NativeMethods.RECT winRect;
                int marginPx = (int)Math.Round(18.0 * dpiY);
                if (dockHwnd != IntPtr.Zero && NativeMethods.GetWindowRect(dockHwnd, out winRect))
                {
                    outsideDock = pt.X < winRect.left - marginPx || pt.X > winRect.right + marginPx
                        || pt.Y < winRect.top - marginPx || pt.Y > winRect.bottom + marginPx;
                }
                else
                {
                    double winLeftPx = Left * dpiX;
                    double winRightPx = (Left + ActualWidth) * dpiX;
                    double winTopPx = _baseTop * dpiY;
                    double winBottomPx = (_baseTop + Height) * dpiY;
                    outsideDock = pt.X < winLeftPx - marginPx || pt.X > winRightPx + marginPx
                        || pt.Y < winTopPx - marginPx || pt.Y > winBottomPx + marginPx;
                }

                if (outsideDock)
                {
                    _lastMouseLeaveUtc = DateTime.UtcNow;
                    ResetHoverState(false);
                    if (_previewWindow != null && _previewWindow.IsVisible && !_previewWindow.IsPointerInside)
                    {
                        SchedulePreviewHide();
                    }
                }
            }

            // Watchdog for missed WPF MouseLeave on DockPreviewWindow
            if (_previewWindow != null && _previewWindow.IsVisible && _previewWindow.IsPointerInside && hasCursor)
            {
                int previewMarginPx = (int)Math.Round(12.0 * dpiY);
                if (!_previewWindow.ContainsScreenPointPx(pt.X, pt.Y, previewMarginPx))
                {
                    _previewWindow.ClearPointerInside();
                    if (!_isPointerInside)
                    {
                        SchedulePreviewHide();
                    }
                }
            }

            bool previewVisible = (_previewWindow != null && _previewWindow.IsVisible);
            bool previewHovered = (previewVisible && _previewWindow.IsPointerInside);

            // Multi-monitor followCursor mode: switch active monitor cleanly with zero jitter
            if (hasCursor && IsFollowCursorMode() && !_isContextMenuOpen && !_isPointerInside && !previewHovered && CanRepositionWindow())
            {
                NativeMethods.DisplayMonitorInfo cursorMon = NativeMethods.GetMonitorAtPoint(pt.X, pt.Y);
                NativeMethods.DisplayMonitorInfo curActive = EnsureActiveMonitor();
                if (cursorMon.Handle != IntPtr.Zero && cursorMon.Handle != curActive.Handle)
                {
                    double otherScaleY = (cursorMon.DpiY > 0.0) ? (cursorMon.DpiY / 96.0) : 1.0;
                    int otherHotEdgePx = Math.Max(6, (int)Math.Round(10.0 * otherScaleY));
                    bool touchingOtherBottom = pt.Y >= cursorMon.BoundsPx.bottom - otherHotEdgePx;
                    if (touchingOtherBottom)
                    {
                        SwitchActiveMonitor(cursorMon, true);
                    }
                    else if (_pendingMonitorHandle == cursorMon.Handle)
                    {
                        if ((DateTime.UtcNow - _pendingMonitorSinceUtc).TotalMilliseconds >= MonitorSwitchDwellMs)
                        {
                            SwitchActiveMonitor(cursorMon, false);
                        }
                    }
                    else
                    {
                        _pendingMonitorHandle = cursorMon.Handle;
                        _pendingMonitorSinceUtc = DateTime.UtcNow;
                    }
                }
                else
                {
                    _pendingMonitorHandle = IntPtr.Zero;
                }
            }
            else
            {
                _pendingMonitorHandle = IntPtr.Zero;
            }

            if (!_smartAutoHide)
            {
                SetTargetOffsetY(0.0);
                SyncAutoHideTimerState();
                return;
            }

            if (_isContextMenuOpen || previewHovered)
            {
                _dockPeeking = true;
                _lastMouseLeaveUtc = DateTime.UtcNow;
                SetTargetOffsetY(0.0);
                return;
            }

            if (!hasCursor) return;

            NativeMethods.DisplayMonitorInfo mon = EnsureActiveMonitor();
            double monScaleX = (mon.DpiX > 0.0) ? (mon.DpiX / 96.0) : dpiX;
            double monScaleY = (mon.DpiY > 0.0) ? (mon.DpiY / 96.0) : dpiY;

            // Resting dock capsule rectangle in physical pixels on _activeMonitor (independent of _slideTransform)
            int monCenterX = (mon.BoundsPx.left + mon.BoundsPx.right) / 2;
            int glassWpx = (int)Math.Ceiling(_dockGlass.ActualWidth * monScaleX);
            int glassHpx = (int)Math.Ceiling(_dockGlass.ActualHeight * monScaleY);
            int anchorBottomPx = GetDockAnchorBottomPx(mon);
            int bottomMarginPx = (int)Math.Round(DockBottomMargin * monScaleY);
            int dockBottomPx = anchorBottomPx - bottomMarginPx;
            NativeMethods.RECT dock = new NativeMethods.RECT
            {
                left = monCenterX - (glassWpx / 2),
                top = dockBottomPx - glassHpx,
                right = monCenterX + (glassWpx - (glassWpx / 2)),
                bottom = dockBottomPx
            };
            bool overlap = NativeMethods.IsForegroundOverlappingDock(dock, _selfPid);

            if (!overlap)
            {
                _dockPeeking = false;
                SetTargetOffsetY(0.0);
                return;
            }

            bool cursorOnActive = pt.X >= mon.BoundsPx.left && pt.X < mon.BoundsPx.right
                && pt.Y >= mon.BoundsPx.top && pt.Y < mon.BoundsPx.bottom;
            int hotEdgePx = Math.Max(4, (int)Math.Round(6.0 * monScaleY));
            bool onBottomHotEdge = (pt.Y >= anchorBottomPx - hotEdgePx && pt.Y <= anchorBottomPx + hotEdgePx)
                || pt.Y >= mon.BoundsPx.bottom - hotEdgePx;
            if (cursorOnActive && (_isPointerInside || onBottomHotEdge))
            {
                _dockPeeking = true;
                _lastMouseLeaveUtc = DateTime.UtcNow;
                SetTargetOffsetY(0.0);
                return;
            }

            if (_dockPeeking)
            {
                int keepOpenTopPx = anchorBottomPx - (int)Math.Round(115.0 * monScaleY);
                bool keepOpenForPreview = previewVisible
                    && _previewWindow.ContainsScreenPointPx(pt.X, pt.Y, (int)Math.Round(24.0 * monScaleY));
                if ((cursorOnActive && pt.Y >= keepOpenTopPx) || keepOpenForPreview)
                {
                    _lastMouseLeaveUtc = DateTime.UtcNow;
                    SetTargetOffsetY(0.0);
                }
                else if ((DateTime.UtcNow - _lastMouseLeaveUtc).TotalMilliseconds > 400.0)
                {
                    HideDockCleanly();
                }
            }
            else
            {
                HideDockCleanly();
            }
        }

        private void BuildUI()
        {
            // ClipToBounds keeps the slide-out transform cleanly clipped at the primary monitor bottom edge
            // so the Dock never bleeds onto a lower stacked display.
            Grid root = new Grid();
            root.ClipToBounds = true;

            // Floating macOS Sonoma tooltip capsule + downward pointer notch
            _tooltipText = new TextBlock
            {
                Text = "",
                Foreground = BrushTooltipFg,
                FontSize = 12,
                FontWeight = FontWeights.Medium
            };
            _tooltipPill = new Border
            {
                Child = _tooltipText,
                Background = BrushTooltipBg,
                BorderBrush = BrushTooltipBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 4.5, 10, 4.5),
                HorizontalAlignment = HorizontalAlignment.Left,
                IsHitTestVisible = false
            };

            _tooltipArrow = new Polygon
            {
                Points = new PointCollection(new System.Windows.Point[]
                {
                    new System.Windows.Point(0, 0),
                    new System.Windows.Point(TooltipArrowWidth, 0),
                    new System.Windows.Point(TooltipArrowWidth / 2.0, 5.0)
                }),
                Fill = BrushTooltipBg,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(12, -1, 0, 0),
                IsHitTestVisible = false
            };

            _tooltipContainer = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Opacity = 0.0,
                Visibility = Visibility.Collapsed,
                Effect = EffectTooltipShadow,
                IsHitTestVisible = false
            };
            _tooltipContainer.Children.Add(_tooltipPill);
            _tooltipContainer.Children.Add(_tooltipArrow);

            // Icon row sitting above the fixed-height frosted glass shelf
            _iconRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(11, 0, 11, 5),
                Background = Brushes.Transparent
            };

            _pinnedRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            _dynamicSep = CreateDockSeparator();
            _dynamicSep.Visibility = Visibility.Collapsed;
            _dynamicRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            _utilitySep = CreateDockSeparator();
            _utilityRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            _iconRow.Children.Add(_pinnedRow);
            _iconRow.Children.Add(_dynamicSep);
            _iconRow.Children.Add(_dynamicRow);
            _iconRow.Children.Add(_utilitySep);
            _iconRow.Children.Add(_utilityRow);

            List<AppEntry> items = AppIndexer.GetDefaultDockItems(_openSpotlight);
            RebuildPinnedAndUtilitySlots(items);

            // Fixed-height macOS frosted glass shelf: widens smoothly horizontally with _iconRow
            // while magnified icons float cleanly above its top specular edge.
            _dockInnerRim = new Border
            {
                CornerRadius = new CornerRadius(20),
                BorderBrush = BrushDockInnerRim,
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false
            };

            _dockGlass = new Border
            {
                Child = _dockInnerRim,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Bottom,
                Height = BaseIconSize + 19.0,
                CornerRadius = new CornerRadius(21),
                Background = BrushDockGlassBg,
                BorderBrush = BrushDockOuterBorder,
                BorderThickness = new Thickness(1),
                Effect = EffectDockShadow
            };

            _slideTransform = new TranslateTransform(0.0, 0.0);
            _dockAssembly = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                RenderTransform = _slideTransform
            };
            _dockAssembly.Children.Add(_dockGlass);
            _dockAssembly.Children.Add(_iconRow);

            _dockAssembly.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!e.Handled)
                {
                    e.Handled = true;
                    ShowDockOptionsMenu(_dockGlass);
                }
            };

            _dockAssembly.MouseMove += OnDockMouseMove;
            _dockAssembly.MouseEnter += delegate
            {
                _isPointerInside = true;
                if (_previewHideTimer != null) _previewHideTimer.Stop();
                SyncAutoHideTimerState();
            };
            _dockAssembly.MouseLeave += delegate
            {
                _lastMouseLeaveUtc = DateTime.UtcNow;
                _pendingPreviewSlot = null;
                if (_previewShowTimer != null) _previewShowTimer.Stop();
                if (!_isContextMenuOpen)
                {
                    ResetHoverState(false);
                    if (_previewWindow != null && _previewWindow.IsVisible && !_previewWindow.IsPointerInside)
                    {
                        SchedulePreviewHide();
                    }
                }
                else
                {
                    _isPointerInside = false;
                }
            };

            Grid dockStage = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, DockBottomMargin)
            };
            dockStage.Children.Add(_dockAssembly);

            _overlayCanvas = new Canvas();
            _overlayCanvas.IsHitTestVisible = false;
            _overlayCanvas.Children.Add(_tooltipContainer);

            root.Children.Add(dockStage);
            root.Children.Add(_overlayCanvas);
            Content = root;
        }

        private static Border CreateDockSeparator()
        {
            return new Border
            {
                Width = 1,
                Height = 35,
                Margin = new Thickness(7, 0, 7, 14),
                Background = BrushSeparator,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false
            };
        }

        private DockSlot CreateDockSlot(AppEntry entry, bool isDynamic, IntPtr windowHandle)
        {
            DockSlot slot = new DockSlot();
            slot.Entry = entry;
            slot.IsDynamic = isDynamic;
            slot.WindowHandle = windowHandle;
            slot.BounceTransform = new TranslateTransform(0.0, 0.0);

            StackPanel stack = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            Border iconBox = new Border
            {
                Width = _effectiveIconSize,
                Height = _effectiveIconSize,
                CornerRadius = new CornerRadius(Math.Round(_effectiveIconSize * 0.23)),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                RenderTransform = slot.BounceTransform
            };

            ApplySlotIconVisual(iconBox, entry, _effectiveIconSize);

            Ellipse dot = new Ellipse
            {
                Width = 4.0,
                Height = 4.0,
                Fill = BrushDotFill,
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Hidden,
                IsHitTestVisible = false
            };

            stack.Children.Add(iconBox);
            stack.Children.Add(dot);

            double halfPad = Math.Max(3.0, Math.Round(_effectiveIconSize * 0.10));
            Border outer = new Border
            {
                Child = stack,
                Padding = new Thickness(halfPad, 0, halfPad, 0),
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent
            };

            outer.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (_pressedSlot != null && _pressedSlot != slot)
                {
                    _pressedSlot.IconBox.Opacity = 1.0;
                }
                _pressedSlot = slot;
                slot.IconBox.Opacity = 0.72;
            };

            outer.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                bool wasPressed = (_pressedSlot == slot);
                if (_pressedSlot != null)
                {
                    _pressedSlot.IconBox.Opacity = 1.0;
                    _pressedSlot = null;
                }
                if (wasPressed)
                {
                    ActivateSlot(slot);
                }
            };

            outer.MouseLeave += delegate
            {
                if (_pressedSlot == slot)
                {
                    slot.IconBox.Opacity = 1.0;
                    _pressedSlot = null;
                }
            };

            outer.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (_pressedSlot != null)
                {
                    _pressedSlot.IconBox.Opacity = 1.0;
                    _pressedSlot = null;
                }
                ShowSlotContextMenu(outer, slot);
            };

            slot.Outer = outer;
            slot.IconBox = iconBox;
            slot.Dot = dot;
            return slot;
        }

        private static void ApplySlotIconVisual(Border iconBox, AppEntry entry, double size)
        {
            if (entry.Icon != null)
            {
                iconBox.Background = Brushes.Transparent;
                iconBox.BorderBrush = null;
                iconBox.BorderThickness = new Thickness(0);
                double imgSize = Math.Max(16.0, size - 2.0);
                Image img = new Image
                {
                    Source = entry.Icon,
                    Width = imgSize,
                    Height = imgSize,
                    Stretch = Stretch.Uniform,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                iconBox.Child = img;
            }
            else
            {
                iconBox.Background = GetSquircleGradientBrush(entry.AccentHex);
                iconBox.BorderBrush = BrushFallbackBorder;
                iconBox.BorderThickness = new Thickness(1);
                iconBox.CornerRadius = new CornerRadius(Math.Round(size * 0.23));
                iconBox.Child = new TextBlock
                {
                    Text = entry.Glyph ?? "\uE737",
                    FontFamily = FontGlyph,
                    FontSize = Math.Max(12.0, size * 0.48),
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
            }
        }

        private static void ApplySlotDimensions(DockSlot slot, double size)
        {
            slot.IconBox.Width = size;
            slot.IconBox.Height = size;
            Image img = slot.IconBox.Child as Image;
            if (img != null)
            {
                double imgSize = Math.Max(16.0, size - 2.0);
                img.Width = imgSize;
                img.Height = imgSize;
            }
            else
            {
                slot.IconBox.CornerRadius = new CornerRadius(Math.Round(size * 0.23));
                TextBlock tb = slot.IconBox.Child as TextBlock;
                if (tb != null)
                {
                    tb.FontSize = Math.Max(12.0, size * 0.48);
                }
            }
        }

        private void TriggerBounce(DockSlot slot)
        {
            if (slot == null) return;
            slot.BounceElapsed = 0.0;
            slot.BounceDuration = BounceDurationSec;
            EnsureAnimating();
        }

        private static List<NativeMethods.WindowEntry> GetLiveWindows(DockSlot slot)
        {
            List<NativeMethods.WindowEntry> live = new List<NativeMethods.WindowEntry>();
            if (slot == null) return live;

            HashSet<IntPtr> seen = new HashSet<IntPtr>();
            if (slot.Windows != null)
            {
                for (int i = 0; i < slot.Windows.Count; i++)
                {
                    NativeMethods.WindowEntry w = slot.Windows[i];
                    if (w != null && w.HWnd != IntPtr.Zero && NativeMethods.IsWindow(w.HWnd) && seen.Add(w.HWnd))
                    {
                        live.Add(w);
                    }
                }
            }

            if (live.Count == 0 && slot.WindowHandle != IntPtr.Zero && NativeMethods.IsWindow(slot.WindowHandle))
            {
                NativeMethods.WindowEntry fallback = new NativeMethods.WindowEntry();
                fallback.HWnd = slot.WindowHandle;
                fallback.Title = (slot.Entry != null && !string.IsNullOrWhiteSpace(slot.Entry.Name)) ? slot.Entry.Name : "";
                fallback.IsMinimized = NativeMethods.IsIconic(slot.WindowHandle);
                live.Add(fallback);
            }
            return live;
        }

        private bool CanShowPreviewForSlot(DockSlot slot)
        {
            if (_isClosed || !IsVisible || _fullscreenSuppressed || _isContextMenuOpen || !_windowPreviewsEnabled)
                return false;
            if (slot == null || slot.Entry == null || slot.Entry.IsSpecial || IsTrashEntry(slot.Entry))
                return false;
            return GetLiveWindows(slot).Count > 0;
        }

        private DockPreviewWindow EnsurePreviewWindow()
        {
            if (_previewWindow != null) return _previewWindow;

            _previewWindow = new DockPreviewWindow();
            _previewWindow.PointerEntered += delegate
            {
                if (_isClosed) return;
                if (_previewHideTimer != null) _previewHideTimer.Stop();
                if (_previewShowTimer != null) _previewShowTimer.Stop();
                _dockPeeking = true;
                _lastMouseLeaveUtc = DateTime.UtcNow;
                SetTargetOffsetY(0.0);
                SuppressTooltipImmediate();
            };
            _previewWindow.PointerLeft += delegate
            {
                if (_isClosed) return;
                if (!_isPointerInside)
                {
                    SchedulePreviewHide();
                }
            };
            _previewWindow.WindowActivated += delegate(IntPtr hwnd)
            {
                _activePreviewSlot = null;
                _pendingPreviewSlot = null;
                if (_previewShowTimer != null) _previewShowTimer.Stop();
                if (_previewHideTimer != null) _previewHideTimer.Stop();
                SyncAutoHideTimerState();
            };
            _previewWindow.WindowClosed += delegate(IntPtr hwnd)
            {
                if (_previewWindow != null && !_previewWindow.IsVisible)
                {
                    _activePreviewSlot = null;
                }
                ScheduleQuickRefresh(280);
            };
            return _previewWindow;
        }

        private void SuppressTooltipImmediate()
        {
            _tooltipTargetOpacity = 0.0;
            _tooltipOpacity = 0.0;
            _tooltipHasPosition = false;
            if (_tooltipContainer != null)
            {
                _tooltipContainer.Opacity = 0.0;
                _tooltipContainer.Visibility = Visibility.Collapsed;
            }
        }

        private void SchedulePreviewHide()
        {
            if (_isClosed || _previewHideTimer == null) return;
            if (_previewWindow == null || !_previewWindow.IsVisible) return;
            _previewHideTimer.Stop();
            _previewHideTimer.Start();
        }

        private bool ShouldKeepPreviewOpen()
        {
            if (_isClosed || !IsVisible || _fullscreenSuppressed || _isContextMenuOpen || !_windowPreviewsEnabled)
                return false;
            if (_previewWindow == null || !_previewWindow.IsVisible)
                return false;
            if (_previewWindow.IsPointerInside)
                return true;
            if (_isPointerInside && _hoveredSlot != null && CanShowPreviewForSlot(_hoveredSlot))
                return true;

            NativeMethods.POINT pt;
            if (NativeMethods.GetCursorPos(out pt) && _previewWindow.ContainsScreenPointPx(pt.X, pt.Y, 6))
                return true;

            return false;
        }

        private void HidePreviewImmediate()
        {
            if (_previewShowTimer != null) _previewShowTimer.Stop();
            if (_previewHideTimer != null) _previewHideTimer.Stop();
            _pendingPreviewSlot = null;
            _activePreviewSlot = null;
            if (_previewWindow != null)
            {
                _previewWindow.HidePreview();
            }
            SyncAutoHideTimerState();
        }

        private void ShowPreviewForSlot(DockSlot slot)
        {
            if (!CanShowPreviewForSlot(slot))
            {
                HidePreviewImmediate();
                return;
            }

            List<NativeMethods.WindowEntry> liveWindows = GetLiveWindows(slot);
            if (liveWindows.Count == 0)
            {
                HidePreviewImmediate();
                return;
            }

            SuppressTooltipImmediate();

            NativeMethods.DisplayMonitorInfo mon = EnsureActiveMonitor();
            double monScaleY = (mon.DpiY >= 48.0) ? (mon.DpiY / 96.0) : 1.0;

            double anchorCenterXPx = (mon.BoundsPx.left + mon.BoundsPx.right) / 2.0;
            if (slot.IconBox != null && slot.IconBox.IsLoaded && slot.IconBox.ActualWidth > 0.0)
            {
                try
                {
                    System.Windows.Point iconScreenPt = slot.IconBox.PointToScreen(
                        new System.Windows.Point(slot.IconBox.ActualWidth / 2.0, 0.0));
                    anchorCenterXPx = iconScreenPt.X;
                }
                catch { }
            }

            double glassHeight = (_dockGlass != null && _dockGlass.ActualHeight > 0.0)
                ? _dockGlass.ActualHeight
                : (_effectiveIconSize + 19.0);
            double iconPeakDip = _effectiveIconSize * (_magnificationEnabled ? MaxScale : 1.0) + 14.0;
            double clearanceDip = Math.Max(glassHeight + DockBottomMargin + 10.0, iconPeakDip + DockBottomMargin + 8.0);
            double anchorBottomYPx = GetDockAnchorBottomPx(mon) - Math.Round(clearanceDip * monScaleY);

            if (_previewHideTimer != null) _previewHideTimer.Stop();
            DockPreviewWindow preview = EnsurePreviewWindow();
            preview.ShowForApp(
                slot.Entry.Name,
                slot.Entry.Icon,
                slot.Entry.Glyph,
                slot.Entry.AccentHex,
                liveWindows,
                anchorCenterXPx,
                anchorBottomYPx,
                mon);
            _activePreviewSlot = slot;
            SyncAutoHideTimerState();
        }

        private void ActivateSlot(DockSlot slot)
        {
            if (slot == null || slot.Entry == null) return;
            HidePreviewImmediate();
            AppEntry entry = slot.Entry;

            if (entry.CustomAction != null)
            {
                entry.CustomAction();
                return;
            }

            List<NativeMethods.WindowEntry> liveWindows = GetLiveWindows(slot);

            if (slot.IsDynamic)
            {
                if (liveWindows.Count >= 2)
                {
                    if (!NativeMethods.ActivateWindowOnly(liveWindows[0].HWnd))
                    {
                        ScheduleQuickRefresh(250);
                    }
                    return;
                }

                if (!NativeMethods.FocusOrToggleWindow(slot.WindowHandle)
                    && (string.IsNullOrEmpty(entry.ProcessName)
                        || string.Equals(entry.ProcessName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase)
                        || !NativeMethods.FocusOrRestoreProcess(entry.ProcessName)))
                {
                    ScheduleQuickRefresh(250);
                }
                return;
            }

            if (string.Equals(entry.ProcessName, "__trash__", StringComparison.OrdinalIgnoreCase))
            {
                TriggerBounce(slot);
                AppIndexer.Launch(entry, false);
                return;
            }

            if (liveWindows.Count >= 2)
            {
                if (NativeMethods.ActivateWindowOnly(liveWindows[0].HWnd))
                {
                    return;
                }
            }

            if (slot.WindowHandle != IntPtr.Zero && NativeMethods.FocusOrToggleWindow(slot.WindowHandle))
            {
                return;
            }

            if (!string.IsNullOrEmpty(entry.ProcessName)
                && !string.Equals(entry.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase)
                && NativeMethods.FocusOrRestoreProcess(entry.ProcessName))
            {
                return;
            }

            TriggerBounce(slot);
            AppIndexer.Launch(entry, false);
            ScheduleQuickRefresh(900);
        }

        private void AppendDockShellMenuItems(ContextMenu menu)
        {
            MenuItem autoHideItem = new MenuItem
            {
                Header = _smartAutoHide
                    ? Strings.T("✓ 智能自动隐藏 Dock", "✓ Auto-Hide Dock")
                    : Strings.T("智能自动隐藏 Dock", "Auto-Hide Dock")
            };
            autoHideItem.Click += delegate
            {
                _smartAutoHide = !_smartAutoHide;
                if (!_smartAutoHide && !_fullscreenSuppressed)
                {
                    _dockPeeking = false;
                    SetTargetOffsetY(0.0);
                }
                SyncAutoHideTimerState();
                PersistConfigChange(false);
            };
            menu.Items.Add(autoHideItem);

            MenuItem magItem = new MenuItem
            {
                Header = _magnificationEnabled
                    ? Strings.T("✓ 图标放大效果", "✓ Magnification")
                    : Strings.T("图标放大效果", "Magnification")
            };
            magItem.Click += delegate
            {
                _magnificationEnabled = !_magnificationEnabled;
                if (!_magnificationEnabled)
                {
                    for (int i = 0; i < _slots.Count; i++) _slots[i].TargetScale = 1.0;
                    EnsureAnimating();
                }
                PersistConfigChange(false);
            };
            menu.Items.Add(magItem);

            MenuItem toggleTop = new MenuItem { Header = Strings.T("显示 / 隐藏顶部菜单栏", "Show / Hide Menu Bar") };
            toggleTop.Click += delegate { _toggleMenuBar(); };
            menu.Items.Add(toggleTop);

            if (_openSettingsTab != null)
            {
                MenuItem settingsItem = new MenuItem
                {
                    Header = Strings.T("Kora 设置与信任中心…", "Kora Settings & Trust Center…")
                };
                settingsItem.Click += delegate { _openSettingsTab(0); };
                menu.Items.Add(settingsItem);
            }

            menu.Items.Add(new Separator());

            MenuItem quit = new MenuItem { Header = Strings.T("退出 Kora", "Quit Kora") };
            quit.Click += delegate { _exitApp(); };
            menu.Items.Add(quit);
        }

        private void OpenDockedContextMenu(ContextMenu menu, UIElement target)
        {
            if (_isClosed || _fullscreenSuppressed || menu == null) return;

            HidePreviewImmediate();

            if (_activeContextMenu != null && _activeContextMenu != menu)
            {
                _activeContextMenu.IsOpen = false;
            }

            _hoveredSlot = null;
            SuppressTooltipImmediate();

            menu.Opened += delegate
            {
                _activeContextMenu = menu;
                _isContextMenuOpen = true;
                _dockPeeking = true;
                _lastMouseLeaveUtc = DateTime.UtcNow;
                SetTargetOffsetY(0.0);
            };
            menu.Closed += delegate
            {
                if (_activeContextMenu == menu)
                {
                    _activeContextMenu = null;
                    _isContextMenuOpen = false;
                }
                _lastMouseLeaveUtc = DateTime.UtcNow;
                if (!_isPointerInside && !_isContextMenuOpen)
                {
                    ResetHoverState(false);
                }
            };

            // Bring this WS_EX_NOACTIVATE window to foreground briefly so WPF's ContextMenu
            // popup receives Win32 capture/focus and dismisses cleanly on Esc or click-outside.
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                NativeMethods.SetForegroundWindow(hwnd);
            }

            menu.PlacementTarget = target;
            menu.Placement = PlacementMode.Top;
            menu.VerticalOffset = -8;
            menu.IsOpen = true;
        }

        private void ShowDockOptionsMenu(UIElement target)
        {
            ContextMenu menu = new ContextMenu();
            AppendDockShellMenuItems(menu);
            OpenDockedContextMenu(menu, target);
        }

        private void ShowSlotContextMenu(UIElement target, DockSlot slot)
        {
            AppEntry entry = slot.Entry;
            ContextMenu menu = new ContextMenu();

            List<NativeMethods.WindowEntry> liveWindows = GetLiveWindows(slot);
            IntPtr primaryHwnd = liveWindows.Count > 0 ? liveWindows[0].HWnd : slot.WindowHandle;
            bool hasValidHwnd = primaryHwnd != IntPtr.Zero && NativeMethods.IsWindow(primaryHwnd);
            bool isMinimized = hasValidHwnd && NativeMethods.IsIconic(primaryHwnd);
            bool hasExistingFile = !string.IsNullOrEmpty(entry.Path) && File.Exists(entry.Path);
            bool canRevealInExplorer = hasExistingFile
                && !string.Equals(entry.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase)
                && entry.Path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0;
            bool canLaunchNew = !entry.IsSpecial
                && !IsTrashEntry(entry)
                && ((!string.IsNullOrEmpty(entry.Aumid)) || hasExistingFile);

            if (entry.IsSpecial)
            {
                MenuItem openSpecial = new MenuItem { Header = Strings.T("打开 ", "Open ") + entry.Name };
                openSpecial.Click += delegate { ActivateSlot(slot); };
                menu.Items.Add(openSpecial);
            }
            else if (IsTrashEntry(entry))
            {
                MenuItem openTrash = new MenuItem { Header = Strings.T("打开废纸篓", "Open Trash") };
                openTrash.Click += delegate { ActivateSlot(slot); };
                menu.Items.Add(openTrash);

                MenuItem emptyTrash = new MenuItem { Header = Strings.T("清空废纸篓…", "Empty Trash…") };
                emptyTrash.Click += delegate { LaunchEmptyRecycleBinAsync(); };
                menu.Items.Add(emptyTrash);
            }
            else if (slot.IsDynamic || hasValidHwnd)
            {
                if (liveWindows.Count >= 2)
                {
                    MenuItem windowsHeader = new MenuItem
                    {
                        Header = Strings.T("窗口列表", "Windows") + " (" + liveWindows.Count + ")",
                        IsEnabled = false
                    };
                    menu.Items.Add(windowsHeader);

                    IntPtr fgHwnd = NativeMethods.GetForegroundWindow();
                    int maxListed = Math.Min(liveWindows.Count, 12);
                    for (int i = 0; i < maxListed; i++)
                    {
                        NativeMethods.WindowEntry win = liveWindows[i];
                        IntPtr winHwnd = win.HWnd;
                        string rawTitle = !string.IsNullOrWhiteSpace(win.Title) ? win.Title.Trim() : entry.Name;
                        if (rawTitle.Length > 42) rawTitle = rawTitle.Substring(0, 41) + "…";
                        bool winMin = win.IsMinimized || NativeMethods.IsIconic(winHwnd);
                        string prefix = (winHwnd == fgHwnd && !winMin) ? "✓ " : "• ";
                        string suffix = winMin ? Strings.T(" (最小化)", " (Minimized)") : "";

                        MenuItem winItem = new MenuItem { Header = prefix + rawTitle + suffix };
                        winItem.Click += delegate
                        {
                            NativeMethods.ActivateWindowOnly(winHwnd);
                        };
                        menu.Items.Add(winItem);
                    }
                    menu.Items.Add(new Separator());
                }

                MenuItem focusItem = new MenuItem
                {
                    Header = (isMinimized ? Strings.T("恢复显示 ", "Restore ") : Strings.T("切换到 ", "Switch to ")) + entry.Name
                };
                focusItem.Click += delegate
                {
                    if (!NativeMethods.ActivateWindowOnly(primaryHwnd)
                        && !string.IsNullOrEmpty(entry.ProcessName)
                        && !string.Equals(entry.ProcessName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                    {
                        NativeMethods.ActivateProcessOnly(entry.ProcessName);
                    }
                };
                menu.Items.Add(focusItem);

                if (hasValidHwnd && !isMinimized)
                {
                    MenuItem minItem = new MenuItem { Header = Strings.T("最小化窗口", "Minimize Window") };
                    minItem.Click += delegate
                    {
                        if (NativeMethods.IsWindow(primaryHwnd))
                        {
                            NativeMethods.ShowWindow(primaryHwnd, NativeMethods.SW_MINIMIZE);
                        }
                    };
                    menu.Items.Add(minItem);
                }

                if (canLaunchNew)
                {
                    MenuItem newWin = new MenuItem { Header = Strings.T("新开窗口", "New Window") };
                    newWin.Click += delegate
                    {
                        TriggerBounce(slot);
                        AppIndexer.Launch(entry, false);
                        ScheduleQuickRefresh(900);
                    };
                    menu.Items.Add(newWin);
                }

                if (canRevealInExplorer)
                {
                    MenuItem showFolder = new MenuItem { Header = Strings.T("在资源管理器中显示", "Show in File Explorer") };
                    showFolder.Click += delegate
                    {
                        try { Process.Start(NativeMethods.GetSystemExePath("explorer.exe"), "/select,\"" + entry.Path + "\""); } catch { }
                    };
                    menu.Items.Add(showFolder);
                }

                if (hasValidHwnd)
                {
                    MenuItem closeItem = new MenuItem { Header = Strings.T("关闭窗口", "Close Window") };
                    closeItem.Click += delegate
                    {
                        NativeMethods.CloseWindowAsync(primaryHwnd);
                        ScheduleQuickRefresh(350);
                    };
                    menu.Items.Add(closeItem);
                }
            }
            else
            {
                MenuItem open = new MenuItem { Header = Strings.T("打开 ", "Open ") + entry.Name };
                open.Click += delegate
                {
                    TriggerBounce(slot);
                    AppIndexer.Launch(entry, false);
                    ScheduleQuickRefresh(900);
                };
                menu.Items.Add(open);

                if (canRevealInExplorer)
                {
                    MenuItem showFolder = new MenuItem { Header = Strings.T("在资源管理器中显示", "Show in File Explorer") };
                    showFolder.Click += delegate
                    {
                        try { Process.Start(NativeMethods.GetSystemExePath("explorer.exe"), "/select,\"" + entry.Path + "\""); } catch { }
                    };
                    menu.Items.Add(showFolder);
                }
            }

            // Dock pinning / reordering actions
            if (slot.IsDynamic)
            {
                menu.Items.Add(new Separator());
                MenuItem pinItem = new MenuItem { Header = Strings.T("固定到 Dock", "Pin to Dock") };
                pinItem.Click += delegate { PinDynamicSlot(slot); };
                menu.Items.Add(pinItem);
            }
            else if (!entry.IsSpecial && !IsTrashEntry(entry))
            {
                menu.Items.Add(new Separator());
                int pinnedIdx = _pinnedEntries.IndexOf(entry);
                if (pinnedIdx >= 0)
                {
                    MenuItem moveLeft = new MenuItem
                    {
                        Header = Strings.T("向左移动", "Move Left"),
                        IsEnabled = pinnedIdx > 0
                    };
                    moveLeft.Click += delegate { MovePinnedEntry(entry, -1); };
                    menu.Items.Add(moveLeft);

                    MenuItem moveRight = new MenuItem
                    {
                        Header = Strings.T("向右移动", "Move Right"),
                        IsEnabled = pinnedIdx < _pinnedEntries.Count - 1
                    };
                    moveRight.Click += delegate { MovePinnedEntry(entry, 1); };
                    menu.Items.Add(moveRight);
                }

                MenuItem unpinItem = new MenuItem { Header = Strings.T("取消固定", "Unpin from Dock") };
                unpinItem.Click += delegate { UnpinEntry(entry); };
                menu.Items.Add(unpinItem);
            }

            menu.Items.Add(new Separator());
            AppendDockShellMenuItems(menu);
            OpenDockedContextMenu(menu, target);
        }

        private void UpdateTooltipTarget(DockSlot slot, bool snapHorizontal)
        {
            if (slot == null || _overlayCanvas == null || _tooltipContainer == null || _isContextMenuOpen) return;
            if (_previewWindow != null && _previewWindow.IsVisible) return;
            if (slot.IconBox == null || !slot.IconBox.IsLoaded || slot.IconBox.ActualWidth <= 0) return;
            if (PresentationSource.FromVisual(slot.IconBox) == null) return;

            _tooltipText.Text = slot.Entry.Name ?? "";
            if (_tooltipContainer.Visibility != Visibility.Visible)
            {
                _tooltipContainer.Visibility = Visibility.Visible;
            }
            _tooltipArrow.Margin = new Thickness(0, -1, 0, 0);
            _tooltipContainer.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));

            System.Windows.Point topCenter;
            try
            {
                topCenter = slot.IconBox.TranslatePoint(
                    new System.Windows.Point(slot.IconBox.ActualWidth / 2.0, 0), _overlayCanvas);
            }
            catch
            {
                return;
            }

            double canvasW = _overlayCanvas.ActualWidth > 0 ? _overlayCanvas.ActualWidth : ActualWidth;
            double tipW = _tooltipPill.DesiredSize.Width;
            double tipH = _tooltipContainer.DesiredSize.Height;

            double tx, ty, arrowX;
            ComputeTooltipPosition(topCenter.X, topCenter.Y, canvasW, tipW, tipH, TooltipArrowWidth, out tx, out ty, out arrowX);

            _tooltipTargetX = tx;
            _tooltipY = ty;
            _tooltipArrowX = arrowX;
            _tooltipTargetOpacity = 1.0;

            if (snapHorizontal || !_tooltipHasPosition || _tooltipOpacity < 0.08)
            {
                _tooltipX = tx;
                _tooltipHasPosition = true;
            }

            Canvas.SetLeft(_tooltipContainer, _tooltipX);
            Canvas.SetTop(_tooltipContainer, _tooltipY);
            _tooltipArrow.Margin = new Thickness(_tooltipArrowX, -1, 0, 0);
        }

        private void OnDockMouseMove(object sender, MouseEventArgs e)
        {
            if (_isClosed || _isContextMenuOpen) return;
            _isPointerInside = true;

            System.Windows.Point mousePos = e.GetPosition(this);
            DockSlot closest = null;
            double minDist = double.MaxValue;
            double spreadRadius = _effectiveIconSize * 2.45;

            for (int i = 0; i < _slots.Count; i++)
            {
                DockSlot slot = _slots[i];
                if (slot.IconBox == null || !slot.IconBox.IsLoaded || slot.IconBox.ActualWidth <= 0)
                {
                    slot.TargetScale = 1.0;
                    continue;
                }

                System.Windows.Point center;
                try
                {
                    center = slot.IconBox.TranslatePoint(
                        new System.Windows.Point(slot.IconBox.ActualWidth / 2.0, slot.IconBox.ActualHeight / 2.0), this);
                }
                catch
                {
                    slot.TargetScale = 1.0;
                    continue;
                }

                double dx = Math.Abs(mousePos.X - center.X);
                if (dx < minDist)
                {
                    minDist = dx;
                    closest = slot;
                }

                slot.TargetScale = _magnificationEnabled
                    ? ComputeMagnificationScale(dx, spreadRadius, MaxScale)
                    : 1.0;
            }

            double hitThreshold = Math.Max(30.0, _effectiveIconSize * 0.96);
            if (closest != null && minDist < hitThreshold)
            {
                _hoveredSlot = closest;

                if (CanShowPreviewForSlot(closest))
                {
                    if (_previewHideTimer != null) _previewHideTimer.Stop();
                    if (_previewWindow != null && _previewWindow.IsVisible)
                    {
                        SuppressTooltipImmediate();
                        if (_activePreviewSlot != closest)
                        {
                            ShowPreviewForSlot(closest);
                        }
                    }
                    else
                    {
                        UpdateTooltipTarget(closest, !_tooltipHasPosition);
                        if (_pendingPreviewSlot != closest)
                        {
                            _pendingPreviewSlot = closest;
                            if (_previewShowTimer != null)
                            {
                                _previewShowTimer.Stop();
                                _previewShowTimer.Start();
                            }
                        }
                    }
                }
                else
                {
                    _pendingPreviewSlot = null;
                    if (_previewShowTimer != null) _previewShowTimer.Stop();
                    if (_previewWindow != null && _previewWindow.IsVisible)
                    {
                        HidePreviewImmediate();
                    }
                    UpdateTooltipTarget(closest, !_tooltipHasPosition);
                }
            }
            else
            {
                _hoveredSlot = null;
                _pendingPreviewSlot = null;
                if (_previewShowTimer != null) _previewShowTimer.Stop();
                _tooltipTargetOpacity = 0.0;
                if (_previewWindow != null && _previewWindow.IsVisible && !_previewWindow.IsPointerInside)
                {
                    SchedulePreviewHide();
                }
            }

            EnsureAnimating();
        }

        private void AnimateFrame()
        {
            if (_isClosed)
            {
                if (_animTimer != null) _animTimer.Stop();
                return;
            }

            double nowSec = _animClock.Elapsed.TotalSeconds;
            double dt = nowSec - _lastFrameTimeSec;
            _lastFrameTimeSec = nowSec;
            if (dt < 0.004) dt = 0.004;
            if (dt > 0.045) dt = 0.045;

            bool anyMoving = false;
            bool slideMoved = false;

            // 1. Critically damped spring slide for smart auto-hide & bottom-edge peek
            if (Math.Abs(_currentOffsetY - _targetOffsetY) > 0.25 || Math.Abs(_slideVelocityY) > 1.0)
            {
                double omega = (_targetOffsetY < _currentOffsetY) ? 22.0 : 17.0;
                StepCriticallyDampedSpring(ref _currentOffsetY, ref _slideVelocityY, _targetOffsetY, omega, dt);
                if (_slideTransform != null) _slideTransform.Y = _currentOffsetY;
                anyMoving = true;
                slideMoved = true;
            }
            else if (Math.Abs(_currentOffsetY - _targetOffsetY) > 0.01 || Math.Abs(_slideVelocityY) > 0.01)
            {
                _currentOffsetY = _targetOffsetY;
                _slideVelocityY = 0.0;
                if (_slideTransform != null) _slideTransform.Y = _currentOffsetY;
                slideMoved = true;
            }

            // Once settled hidden, hide the visual assembly so nothing is drawn or hit-tested
            if (_targetOffsetY >= HideOffsetY - 0.1 && Math.Abs(_currentOffsetY - HideOffsetY) < 0.5)
            {
                if (_dockAssembly != null && _dockAssembly.Visibility == Visibility.Visible)
                {
                    _dockAssembly.Visibility = Visibility.Hidden;
                }
            }

            // 2. Smooth parabolic magnification & launch bounce micro-animation
            double scaleAlpha = 1.0 - Math.Exp(-20.0 * dt);
            bool anyIconMoved = false;

            for (int i = 0; i < _slots.Count; i++)
            {
                DockSlot slot = _slots[i];

                double diff = slot.TargetScale - slot.CurrentScale;
                if (Math.Abs(diff) > 0.003)
                {
                    slot.CurrentScale += diff * scaleAlpha;
                    ApplySlotDimensions(slot, _effectiveIconSize * slot.CurrentScale);
                    anyMoving = true;
                    anyIconMoved = true;
                }
                else if (Math.Abs(diff) > 0.0001)
                {
                    slot.CurrentScale = slot.TargetScale;
                    ApplySlotDimensions(slot, _effectiveIconSize * slot.CurrentScale);
                    anyIconMoved = true;
                }

                if (slot.BounceDuration > 0.0)
                {
                    slot.BounceElapsed += dt;
                    if (slot.BounceElapsed >= slot.BounceDuration)
                    {
                        slot.BounceDuration = 0.0;
                        slot.BounceElapsed = 0.0;
                        if (slot.BounceTransform != null) slot.BounceTransform.Y = 0.0;
                    }
                    else
                    {
                        double offsetY = ComputeBounceOffsetY(slot.BounceElapsed, slot.BounceDuration, BounceHeight);
                        if (slot.BounceTransform != null) slot.BounceTransform.Y = offsetY;
                        anyMoving = true;
                    }
                    anyIconMoved = true;
                }
            }

            // 3. Smooth tooltip opacity fade & horizontal glide above the magnified icon
            if (_hoveredSlot != null && !_isContextMenuOpen && (anyIconMoved || slideMoved))
            {
                UpdateTooltipTarget(_hoveredSlot, false);
            }

            double opacityDiff = _tooltipTargetOpacity - _tooltipOpacity;
            if (Math.Abs(opacityDiff) > 0.015)
            {
                double fadeRate = (_tooltipTargetOpacity > _tooltipOpacity) ? 20.0 : 24.0;
                _tooltipOpacity += opacityDiff * (1.0 - Math.Exp(-fadeRate * dt));
                if (_tooltipContainer != null) _tooltipContainer.Opacity = _tooltipOpacity;
                anyMoving = true;
            }
            else if (Math.Abs(opacityDiff) > 0.0001)
            {
                _tooltipOpacity = _tooltipTargetOpacity;
                if (_tooltipContainer != null)
                {
                    _tooltipContainer.Opacity = _tooltipOpacity;
                    if (_tooltipOpacity <= 0.001)
                    {
                        _tooltipContainer.Visibility = Visibility.Collapsed;
                        _tooltipHasPosition = false;
                    }
                }
            }

            if (_tooltipContainer != null && _tooltipContainer.Visibility == Visibility.Visible)
            {
                double dxTip = _tooltipTargetX - _tooltipX;
                if (Math.Abs(dxTip) > 0.35)
                {
                    _tooltipX += dxTip * (1.0 - Math.Exp(-24.0 * dt));
                    Canvas.SetLeft(_tooltipContainer, _tooltipX);
                    anyMoving = true;
                }
                else if (Math.Abs(dxTip) > 0.01)
                {
                    _tooltipX = _tooltipTargetX;
                    Canvas.SetLeft(_tooltipContainer, _tooltipX);
                }
            }

            if (!anyMoving && _animTimer != null && _animTimer.IsEnabled)
            {
                _animTimer.Stop();
            }
        }

        private static bool IsSettingsApp(NativeMethods.OpenWindowApp app)
        {
            if (app == null) return false;
            if (string.Equals(app.ChildProcessName, "SystemSettings", StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.Equals(app.ProcessName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                return false;
            return app.Name == "设置" || app.Name == "Settings"
                || (!string.IsNullOrEmpty(app.Aumid)
                    && app.Aumid.IndexOf("immersivecontrolpanel", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static List<NativeMethods.WindowEntry> CopyAppWindows(NativeMethods.OpenWindowApp app)
        {
            List<NativeMethods.WindowEntry> list = new List<NativeMethods.WindowEntry>();
            if (app == null) return list;

            HashSet<IntPtr> seen = new HashSet<IntPtr>();
            if (app.Windows != null)
            {
                for (int i = 0; i < app.Windows.Count; i++)
                {
                    NativeMethods.WindowEntry w = app.Windows[i];
                    if (w != null && w.HWnd != IntPtr.Zero && seen.Add(w.HWnd))
                    {
                        list.Add(w);
                    }
                }
            }
            if (list.Count == 0 && app.HWnd != IntPtr.Zero)
            {
                NativeMethods.WindowEntry single = new NativeMethods.WindowEntry();
                single.HWnd = app.HWnd;
                single.Title = app.Name ?? "";
                single.IsMinimized = NativeMethods.IsIconic(app.HWnd);
                list.Add(single);
            }
            return list;
        }

        private static void AppendUniqueWindows(
            Dictionary<string, List<NativeMethods.WindowEntry>> map,
            string key,
            List<NativeMethods.WindowEntry> entries)
        {
            if (string.IsNullOrEmpty(key) || entries == null || entries.Count == 0) return;
            List<NativeMethods.WindowEntry> target;
            if (!map.TryGetValue(key, out target))
            {
                target = new List<NativeMethods.WindowEntry>();
                map[key] = target;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                NativeMethods.WindowEntry cand = entries[i];
                if (cand == null || cand.HWnd == IntPtr.Zero) continue;
                bool exists = false;
                for (int j = 0; j < target.Count; j++)
                {
                    if (target[j].HWnd == cand.HWnd)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                {
                    target.Add(cand);
                }
            }
        }

        private void RefreshRunningDots()
        {
            if (_isClosed || Interlocked.CompareExchange(ref _refreshingDots, 1, 0) != 0) return;
            StaWorkQueue.Enqueue(delegate
            {
                try
                {
                    if (_isClosed) return;
                    HashSet<string> running;
                    List<NativeMethods.OpenWindowApp> openApps = NativeMethods.GetVisibleTaskbarApps(_selfPid, out running);
                    if (_isClosed) return;

                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        if (_isClosed || !IsVisible) return;

                        // Map Z-order open windows for each pinned process / AUMID (including Settings and File Explorer)
                        Dictionary<string, List<NativeMethods.WindowEntry>> pinnedWindowsByProc =
                            new Dictionary<string, List<NativeMethods.WindowEntry>>(StringComparer.OrdinalIgnoreCase);
                        Dictionary<string, List<NativeMethods.WindowEntry>> pinnedWindowsByAumid =
                            new Dictionary<string, List<NativeMethods.WindowEntry>>(StringComparer.OrdinalIgnoreCase);

                        for (int i = 0; i < openApps.Count; i++)
                        {
                            NativeMethods.OpenWindowApp a = openApps[i];
                            List<NativeMethods.WindowEntry> appWins = CopyAppWindows(a);

                            if (IsSettingsApp(a))
                            {
                                AppendUniqueWindows(pinnedWindowsByProc, "SystemSettings", appWins);
                                running.Add("SystemSettings");
                                continue;
                            }
                            if (!string.IsNullOrEmpty(a.ProcessName) && _pinnedProcessNames.Contains(a.ProcessName))
                            {
                                AppendUniqueWindows(pinnedWindowsByProc, a.ProcessName, appWins);
                            }
                            if (!string.IsNullOrEmpty(a.ChildProcessName) && _pinnedProcessNames.Contains(a.ChildProcessName))
                            {
                                AppendUniqueWindows(pinnedWindowsByProc, a.ChildProcessName, appWins);
                            }
                            if (!string.IsNullOrEmpty(a.Aumid) && _pinnedAumids.Contains(a.Aumid))
                            {
                                AppendUniqueWindows(pinnedWindowsByAumid, a.Aumid, appWins);
                            }
                        }

                        // 1. Update running dots, live window handles, and multi-window lists on pinned slots
                        for (int i = 0; i < _slots.Count; i++)
                        {
                            DockSlot slot = _slots[i];
                            if (slot.IsDynamic)
                            {
                                slot.Dot.Visibility = Visibility.Visible;
                                continue;
                            }

                            if (slot.Entry.IsSpecial || IsTrashEntry(slot.Entry))
                            {
                                slot.Windows.Clear();
                                slot.WindowHandle = IntPtr.Zero;
                                slot.Dot.Visibility = Visibility.Hidden;
                                continue;
                            }

                            List<NativeMethods.WindowEntry> matchedWindows = null;
                            if (!string.IsNullOrEmpty(slot.Entry.Aumid))
                            {
                                pinnedWindowsByAumid.TryGetValue(slot.Entry.Aumid, out matchedWindows);
                            }
                            if ((matchedWindows == null || matchedWindows.Count == 0)
                                && !string.IsNullOrEmpty(slot.Entry.ProcessName))
                            {
                                pinnedWindowsByProc.TryGetValue(slot.Entry.ProcessName, out matchedWindows);
                            }

                            slot.Windows.Clear();
                            if (matchedWindows != null && matchedWindows.Count > 0)
                            {
                                slot.Windows.AddRange(matchedWindows);
                                slot.WindowHandle = matchedWindows[0].HWnd;
                            }
                            else
                            {
                                slot.WindowHandle = IntPtr.Zero;
                            }

                            if (string.Equals(slot.Entry.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase))
                            {
                                // Finder is always running on macOS
                                slot.Dot.Visibility = Visibility.Visible;
                            }
                            else
                            {
                                bool isRunning = !string.IsNullOrEmpty(slot.Entry.ProcessName)
                                    && (running.Contains(slot.Entry.ProcessName) || slot.WindowHandle != IntPtr.Zero || slot.Windows.Count > 0);
                                slot.Dot.Visibility = isRunning ? Visibility.Visible : Visibility.Hidden;
                            }
                        }

                        // 2. Sync dynamic running apps (non-pinned open windows)
                        if (_dynamicRow == null || _dynamicSep == null) return;

                        int prevCount = _dynamicSlots.Count;
                        HashSet<string> activeDynamicKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        const int maxDynamic = 10;
                        int addedCount = 0;

                        for (int i = 0; i < openApps.Count && addedCount < maxDynamic; i++)
                        {
                            NativeMethods.OpenWindowApp app = openApps[i];
                            if (_pinnedProcessNames.Contains(app.ProcessName)) continue;
                            if (!string.IsNullOrEmpty(app.ChildProcessName) && _pinnedProcessNames.Contains(app.ChildProcessName)) continue;
                            if (!string.IsNullOrEmpty(app.Aumid) && _pinnedAumids.Contains(app.Aumid)) continue;
                            if (IsSettingsApp(app)) continue;

                            activeDynamicKeys.Add(app.Key);
                            addedCount++;
                            List<NativeMethods.WindowEntry> dynWins = CopyAppWindows(app);

                            DockSlot existing;
                            if (_dynamicSlots.TryGetValue(app.Key, out existing))
                            {
                                existing.WindowHandle = app.HWnd;
                                existing.Windows.Clear();
                                existing.Windows.AddRange(dynWins);
                                bool nameChanged = !string.Equals(existing.Entry.Name, app.Name, StringComparison.Ordinal);
                                existing.Entry.Name = app.Name;
                                if (string.IsNullOrEmpty(existing.Entry.Path) && !string.IsNullOrEmpty(app.ExePath))
                                {
                                    existing.Entry.Path = app.ExePath;
                                }
                                if (string.IsNullOrEmpty(existing.Entry.Aumid) && !string.IsNullOrEmpty(app.Aumid))
                                {
                                    existing.Entry.Aumid = app.Aumid;
                                    existing.Entry.ShellParsingName = "shell:AppsFolder\\" + app.Aumid;
                                }
                                if (existing.Entry.Icon == null && app.Icon != null)
                                {
                                    existing.Entry.Icon = app.Icon;
                                    ApplySlotIconVisual(existing.IconBox, existing.Entry, _effectiveIconSize * existing.CurrentScale);
                                }
                                if (nameChanged && _hoveredSlot == existing && _tooltipContainer.Visibility == Visibility.Visible)
                                {
                                    UpdateTooltipTarget(existing, false);
                                }
                            }
                            else
                            {
                                string effectiveProc = !string.IsNullOrEmpty(app.ChildProcessName)
                                    ? app.ChildProcessName
                                    : app.ProcessName;
                                AppEntry dynEntry = new AppEntry
                                {
                                    Name = app.Name,
                                    Path = app.ExePath,
                                    Aumid = app.Aumid,
                                    ShellParsingName = !string.IsNullOrEmpty(app.Aumid) ? ("shell:AppsFolder\\" + app.Aumid) : null,
                                    ProcessName = effectiveProc,
                                    Icon = app.Icon,
                                    Glyph = "\uE737",
                                    AccentHex = "#475569"
                                };
                                DockSlot dynSlot = CreateDockSlot(dynEntry, true, app.HWnd);
                                dynSlot.Windows.AddRange(dynWins);
                                dynSlot.Dot.Visibility = Visibility.Visible;
                                _dynamicSlots[app.Key] = dynSlot;
                                _slots.Add(dynSlot);
                                _dynamicRow.Children.Add(dynSlot.Outer);
                            }
                        }

                        // Remove closed dynamic apps
                        List<string> toRemove = new List<string>();
                        foreach (KeyValuePair<string, DockSlot> kv in _dynamicSlots)
                        {
                            if (!activeDynamicKeys.Contains(kv.Key))
                            {
                                toRemove.Add(kv.Key);
                            }
                        }
                        for (int i = 0; i < toRemove.Count; i++)
                        {
                            DockSlot dead = _dynamicSlots[toRemove[i]];
                            if (_hoveredSlot == dead)
                            {
                                _hoveredSlot = null;
                                _tooltipTargetOpacity = 0.0;
                                EnsureAnimating();
                            }
                            if (_pressedSlot == dead)
                            {
                                _pressedSlot = null;
                            }
                            if (_pendingPreviewSlot == dead)
                            {
                                _pendingPreviewSlot = null;
                                if (_previewShowTimer != null) _previewShowTimer.Stop();
                            }
                            if (_activePreviewSlot == dead)
                            {
                                HidePreviewImmediate();
                            }
                            _dynamicSlots.Remove(toRemove[i]);
                            _slots.Remove(dead);
                            _dynamicRow.Children.Remove(dead.Outer);
                        }

                        if (_activePreviewSlot != null && GetLiveWindows(_activePreviewSlot).Count == 0)
                        {
                            HidePreviewImmediate();
                        }

                        _dynamicSep.Visibility = _dynamicSlots.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                        if (_dynamicSlots.Count != prevCount)
                        {
                            RecalculateDockGeometry(CanRepositionWindow());
                        }
                        else
                        {
                            RefreshActiveMonitorWorkArea();
                        }
                    });
                }
                catch { }
                finally
                {
                    Interlocked.Exchange(ref _refreshingDots, 0);
                }
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            _isClosed = true;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            if (_hwndSource != null)
            {
                try { _hwndSource.RemoveHook(WndProcHook); } catch { }
                _hwndSource = null;
            }
            if (_activeContextMenu != null)
            {
                try { _activeContextMenu.IsOpen = false; } catch { }
                _activeContextMenu = null;
            }
            if (_animTimer != null) _animTimer.Stop();
            if (_runningTimer != null) _runningTimer.Stop();
            if (_autoHideTimer != null) _autoHideTimer.Stop();
            if (_quickRefreshTimer != null) _quickRefreshTimer.Stop();
            if (_previewShowTimer != null) _previewShowTimer.Stop();
            if (_previewHideTimer != null) _previewHideTimer.Stop();
            if (_previewWindow != null)
            {
                try { _previewWindow.ForceClose(); } catch { }
                _previewWindow = null;
            }
            base.OnClosed(e);
        }
    }
}
