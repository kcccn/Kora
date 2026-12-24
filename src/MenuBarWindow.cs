using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Kora
{
    internal class MenuBarWindow : ReusableWindow
    {
        private static readonly SolidColorBrush BrushDefaultBg = CreateFrozenBrush(0x98, 0x16, 0x18, 0x20);
        private static readonly SolidColorBrush BrushDefaultBorder = CreateFrozenBrush(0x28, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushHoverStrong = CreateFrozenBrush(0x28, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushHoverSoft = CreateFrozenBrush(0x24, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushHoverDarkMode = CreateFrozenBrush(0x18, 0x00, 0x00, 0x00);
        private static readonly SolidColorBrush BrushStatusNormal = CreateFrozenBrush(0x2A, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushStatusNormalLight = CreateFrozenBrush(0x18, 0x00, 0x00, 0x00);
        private static readonly SolidColorBrush BrushStatusWarn = CreateFrozenBrush(0x70, 0xF5, 0x9E, 0x0B);
        private static readonly SolidColorBrush BrushStatusHigh = CreateFrozenBrush(0x88, 0xEF, 0x44, 0x44);
        private static readonly SolidColorBrush BrushFgWhite = CreateFrozenBrush(0xFF, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFgWhiteSoft = CreateFrozenBrush(0xDC, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFgDark = CreateFrozenBrush(0xFF, 0x16, 0x19, 0x22);
        private static readonly SolidColorBrush BrushFgDarkSoft = CreateFrozenBrush(0xD8, 0x16, 0x19, 0x22);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private readonly SystemMonitor _monitor;
        private readonly TrayInterceptor _trayInterceptor;
        private readonly Action _openSpotlight;
        private readonly Action _toggleDock;
        private readonly TaskbarController _taskbar;
        private readonly Action _exitApp;
        private readonly IntPtr _selfPid;

        private TextBlock _activeAppText;
        private TextBlock _cpuText;
        private Border _cpuPill;
        private TextBlock _ramText;
        private Border _ramPill;
        private TextBlock _batText;
        private TextBlock _clockText;
        private TextBlock _netIcon;
        private Border _netBtn;
        private TextBlock _volIcon;
        private TextBlock _volText;
        private Border _volBtn;
        private Border _trayBtn;
        private DateTime _lastNetCheckUtc = DateTime.MinValue;
        private ControlCenterWindow _controlCenter;
        private TrayPopupWindow _trayPopup;
        private Border _rootBorder;
        private readonly List<TextBlock> _strongTextBlocks = new List<TextBlock>();
        private readonly List<TextBlock> _softTextBlocks = new List<TextBlock>();
        private bool _isLightTheme;
        private bool _isAdapted;
        private byte _adaptedR, _adaptedG, _adaptedB;
        private IntPtr _lastSampledFg = IntPtr.Zero;
        private DateTime _lastColorSampleUtc = DateTime.MinValue;
        private DispatcherTimer _timer;
        private DispatcherTimer _colorTimer;
        private bool _appBarRegistered;
        private IntPtr _hwnd = IntPtr.Zero;

        public MenuBarWindow(SystemMonitor monitor, TrayInterceptor trayInterceptor, Action openSpotlight, Action toggleDock, TaskbarController taskbar, Action exitApp)
        {
            _monitor = monitor;
            _trayInterceptor = trayInterceptor;
            _openSpotlight = openSpotlight;
            _toggleDock = toggleDock;
            _taskbar = taskbar;
            _exitApp = exitApp;
            _selfPid = (IntPtr)Process.GetCurrentProcess().Id;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x98, 0x16, 0x18, 0x20));
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Height = 30;
            Width = SystemParameters.PrimaryScreenWidth;
            Left = 0;
            Top = 0;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");

            BuildUI();

            SourceInitialized += delegate
            {
                _hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                NativeMethods.ApplyGlassEffect(
                    this,
                    NativeMethods.AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
                    NativeMethods.PackABGR(0x99, 0x14, 0x16, 0x1E),
                    false,
                    true);
                EnsureTopAppBarRegistered(false);
            };

            Loaded += delegate
            {
                if (_hwnd == IntPtr.Zero)
                    _hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (!_appBarRegistered)
                {
                    EnsureTopAppBarRegistered(false);
                }
            };

            IsVisibleChanged += delegate
            {
                if (_hwnd == IntPtr.Zero) return;
                if (IsVisible && !_appBarRegistered)
                {
                    EnsureTopAppBarRegistered(false);
                }
                else if (!IsVisible && _appBarRegistered)
                {
                    UnregisterTopAppBarSafe();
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
            _colorTimer.Start();

            RefreshStats();
        }

        private void UpdateAdaptiveColor(bool force)
        {
            if (!IsVisible || _hwnd == IntPtr.Zero) return;
            IntPtr fg = NativeMethods.GetForegroundWindow();
            DateTime now = DateTime.UtcNow;
            if (!force && fg == _lastSampledFg && (now - _lastColorSampleUtc).TotalMilliseconds < 1200)
                return;
            _lastSampledFg = fg;
            _lastColorSampleUtc = now;

            double dpiY = 1.0;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
                dpiY = src.CompositionTarget.TransformToDevice.M22;
            int barHeightPx = (int)Math.Ceiling(Height * dpiY);

            byte r, g, b;
            bool matched = NativeMethods.TrySampleMaximizedTopBarColor(barHeightPx, _selfPid, out r, out g, out b);
            ApplyAdaptiveBarTheme(matched, r, g, b);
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

                SolidColorBrush bg = CreateFrozenBrush(0xF6, r, g, b);
                Background = bg;
                if (_rootBorder != null) _rootBorder.BorderBrush = Brushes.Transparent;
                NativeMethods.ApplyGlassEffect(
                    this,
                    NativeMethods.AccentState.ACCENT_ENABLE_GRADIENT,
                    NativeMethods.PackABGR(0xF6, r, g, b),
                    false,
                    false);

                double lum = 0.299 * r + 0.587 * g + 0.114 * b;
                SetForegroundTheme(lum > 165.0);
            }
            else if (_isAdapted)
            {
                _isAdapted = false;
                Background = BrushDefaultBg;
                if (_rootBorder != null) _rootBorder.BorderBrush = BrushDefaultBorder;
                NativeMethods.ApplyGlassEffect(
                    this,
                    NativeMethods.AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
                    NativeMethods.PackABGR(0x99, 0x14, 0x16, 0x1E),
                    false,
                    false);
                SetForegroundTheme(false);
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
            if (_cpuPill != null) _cpuPill.Background = GetStatusBrush(Math.Round(_monitor.CpuPercent));
            if (_ramPill != null) _ramPill.Background = GetStatusBrush(_monitor.MemoryPercent);
        }

        private void EnsureTopAppBarRegistered(bool forceReRegister)
        {
            if (_hwnd == IntPtr.Zero) return;
            Action doRegister = delegate
            {
                double dpiY = 1.0;
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                    dpiY = src.CompositionTarget.TransformToDevice.M22;
                int barHeightPx = (int)Math.Ceiling(Height * dpiY);
                uint cbMsg = NativeMethods.RegisterWindowMessage("Kora_AppBarCallback");
                if (forceReRegister) NativeMethods.UnregisterAppBar(_hwnd);
                NativeMethods.RegisterTopAppBar(_hwnd, barHeightPx, cbMsg);
                _appBarRegistered = true;
            };
            if (_trayInterceptor != null) _trayInterceptor.RunWithExplorerPriority(doRegister);
            else doRegister();
        }

        private void UnregisterTopAppBarSafe()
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
            Dispatcher.BeginInvoke((Action)delegate
            {
                Width = SystemParameters.PrimaryScreenWidth;
                Left = 0;
                Top = 0;
                if (IsVisible && _hwnd != IntPtr.Zero)
                {
                    EnsureTopAppBarRegistered(true);
                }
            });
        }

        private void BuildUI()
        {
            _rootBorder = new Border();
            _rootBorder.BorderBrush = BrushDefaultBorder;
            _rootBorder.BorderThickness = new Thickness(0, 0, 0, 1);
            _rootBorder.Padding = new Thickness(14, 0, 14, 0);
            Border root = _rootBorder;

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // LEFT
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            // Brand / System menu button
            Border logoBtn = MakeMenuButton("\uF8AA", true, 13);
            logoBtn.ToolTip = "Kora 菜单";
            logoBtn.MouseLeftButtonUp += delegate { ShowBrandMenu(logoBtn); };
            left.Children.Add(logoBtn);

            // Active app name
            _activeAppText = new TextBlock
            {
                Text = "Finder",
                Foreground = BrushFgWhite,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 14, 0)
            };
            _strongTextBlocks.Add(_activeAppText);
            left.Children.Add(_activeAppText);

            left.Children.Add(MakeTextMenuItem("聚焦搜索", delegate { _openSpotlight(); }));
            left.Children.Add(MakeTextMenuItem("访达", delegate { Process.Start("explorer.exe"); }));
            left.Children.Add(MakeTextMenuItem("任务管理器", delegate { Process.Start("taskmgr.exe"); }));
            left.Children.Add(MakeTextMenuItem("显示/隐藏 Dock", delegate { _toggleDock(); }));

            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            // RIGHT
            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            // CPU pill
            _cpuText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Medium, Foreground = BrushFgWhite, VerticalAlignment = VerticalAlignment.Center };
            _strongTextBlocks.Add(_cpuText);
            _cpuPill = MakePill(_cpuText, "点击打开任务管理器");
            _cpuPill.MouseLeftButtonUp += delegate { try { Process.Start("taskmgr.exe"); } catch { } };
            right.Children.Add(_cpuPill);

            // RAM pill
            _ramText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.Medium, Foreground = BrushFgWhite, VerticalAlignment = VerticalAlignment.Center };
            _strongTextBlocks.Add(_ramText);
            _ramPill = MakePill(_ramText, "点击打开任务管理器");
            _ramPill.MouseLeftButtonUp += delegate { try { Process.Start("taskmgr.exe"); } catch { } };
            right.Children.Add(_ramPill);

            // Network / Wi-Fi status (live)
            _netIcon = new TextBlock
            {
                Text = "\uE701",
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 11,
                Foreground = BrushFgWhiteSoft,
                VerticalAlignment = VerticalAlignment.Center
            };
            _softTextBlocks.Add(_netIcon);
            _netBtn = new Border
            {
                Child = _netIcon,
                Padding = new Thickness(5, 3, 5, 3),
                Margin = new Thickness(2, 0, 0, 0),
                CornerRadius = new CornerRadius(4),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = "网络"
            };
            _netBtn.MouseEnter += delegate { _netBtn.Background = _isLightTheme ? BrushHoverDarkMode : BrushHoverStrong; };
            _netBtn.MouseLeave += delegate { _netBtn.Background = Brushes.Transparent; };
            _netBtn.MouseLeftButtonUp += delegate { try { Process.Start("ms-settings:network"); } catch { } };
            right.Children.Add(_netBtn);

            // Master Volume (live, click to mute, scroll wheel to adjust)
            StackPanel volRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _volIcon = new TextBlock
            {
                Text = "\uE767",
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 11,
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
                Padding = new Thickness(5, 3, 5, 3),
                Margin = new Thickness(0, 0, 0, 0),
                CornerRadius = new CornerRadius(4),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = "音量"
            };
            _volBtn.MouseEnter += delegate { _volBtn.Background = _isLightTheme ? BrushHoverDarkMode : BrushHoverStrong; };
            _volBtn.MouseLeave += delegate { _volBtn.Background = Brushes.Transparent; };
            _volBtn.MouseLeftButtonUp += delegate { SystemControls.ToggleMute(); RefreshStats(); };
            _volBtn.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                SystemControls.AdjustVolume(e.Delta > 0 ? 4 : -4);
                RefreshStats();
            };
            right.Children.Add(_volBtn);

            // Spotlight quick icon
            Border searchIcon = MakeMenuButton("\uE721", true, 12);
            searchIcon.ToolTip = "聚焦搜索 (Alt + Space)";
            searchIcon.Margin = new Thickness(1, 0, 1, 0);
            searchIcon.MouseLeftButtonUp += delegate { _openSpotlight(); };
            right.Children.Add(searchIcon);

            // Control Center (Kora native dark card)
            Border ccBtn = MakeMenuButton("\uE9E9", true, 12);
            ccBtn.ToolTip = "控制中心";
            ccBtn.Margin = new Thickness(1, 0, 1, 0);
            ccBtn.MouseLeftButtonUp += delegate
            {
                if (_controlCenter == null)
                {
                    _controlCenter = new ControlCenterWindow(
                        _monitor,
                        _openSpotlight,
                        _toggleDock,
                        _taskbar.PeekNativeTray,
                        delegate { RefreshVolumeIndicatorOnly(); });
                }
                if (_controlCenter.IsVisible) _controlCenter.Hide();
                else _controlCenter.ShowAtTopRight();
            };
            right.Children.Add(ccBtn);

            // Native icon-grid tray popup
            _trayBtn = MakeMenuButton("\uE70E", true, 12);
            _trayBtn.ToolTip = "托盘";
            _trayBtn.Margin = new Thickness(1, 0, 4, 0);
            _trayBtn.MouseLeftButtonUp += delegate { ToggleTrayPopup(_trayBtn); };
            right.Children.Add(_trayBtn);

            // Battery
            _batText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = BrushFgWhiteSoft,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 10, 0)
            };
            _softTextBlocks.Add(_batText);
            right.Children.Add(_batText);

            // Clock
            _clockText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = BrushFgWhite,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            _strongTextBlocks.Add(_clockText);
            _clockText.MouseLeftButtonUp += delegate
            {
                try { Process.Start("ms-settings:dateandtime"); } catch { }
            };
            right.Children.Add(_clockText);

            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            root.Child = grid;
            Content = root;
        }

        private Border MakeMenuButton(string text, bool isGlyph, double fontSize)
        {
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = fontSize,
                Foreground = BrushFgWhite,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            if (isGlyph) tb.FontFamily = new FontFamily("Segoe MDL2 Assets");
            _strongTextBlocks.Add(tb);

            Border b = new Border
            {
                Child = tb,
                Padding = new Thickness(7, 3, 7, 3),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            b.MouseEnter += delegate { b.Background = _isLightTheme ? BrushHoverDarkMode : BrushHoverStrong; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            return b;
        }

        private Border MakeTextMenuItem(string label, Action onClick)
        {
            TextBlock tb = new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = BrushFgWhiteSoft,
                VerticalAlignment = VerticalAlignment.Center
            };
            _softTextBlocks.Add(tb);
            Border b = new Border
            {
                Child = tb,
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(1, 0, 1, 0),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            b.MouseEnter += delegate { b.Background = _isLightTheme ? BrushHoverDarkMode : BrushHoverSoft; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private Border MakePill(TextBlock content, string tooltip)
        {
            Border b = new Border
            {
                Child = content,
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(3, 0, 3, 0),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)),
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
            return b;
        }

        private void ToggleTrayPopup(UIElement target)
        {
            if (_trayPopup == null)
            {
                _trayPopup = new TrayPopupWindow(_trayInterceptor, _taskbar.PeekNativeTray);
            }

            if (_trayPopup.IsVisible)
            {
                _trayPopup.Hide();
                return;
            }

            System.Windows.Point pt = target.TranslatePoint(new System.Windows.Point(target.RenderSize.Width / 2.0, 0), this);
            _trayPopup.ShowAtTopRight(Left + pt.X);
        }

        private void ShowBrandMenu(UIElement target)
        {
            ContextMenu menu = new ContextMenu();
            menu.Items.Add(MakeCMItem("聚焦搜索  (Alt+Space)", delegate { _openSpotlight(); }));
            menu.Items.Add(MakeCMItem("显示 / 隐藏底部 Dock", delegate { _toggleDock(); }));
            menu.Items.Add(MakeCMItem("显示 / 隐藏原生任务栏", _taskbar.Toggle));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeCMItem("Windows 设置", delegate { try { Process.Start("ms-settings:"); } catch { } }));
            menu.Items.Add(MakeCMItem("任务管理器", delegate { try { Process.Start("taskmgr.exe"); } catch { } }));
            menu.Items.Add(MakeCMItem("打开 Kora 目录", delegate
            {
                try { Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory); } catch { }
            }));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeCMItem("退出 Kora", delegate { _exitApp(); }));

            menu.PlacementTarget = target;
            menu.IsOpen = true;
        }

        private MenuItem MakeCMItem(string text, Action onClick)
        {
            MenuItem mi = new MenuItem { Header = text };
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
                    _volText.Text = "静音";
                }
                else
                {
                    _volIcon.Text = volPct < 35 ? "\uE993" : (volPct < 70 ? "\uE994" : "\uE995");
                    _volText.Text = volPct + "%";
                }
            }
        }

        private void RefreshStats()
        {
            // Guard: re-assert top AppBar if WorkArea.Top ever resets to 0
            if (IsVisible && _hwnd != IntPtr.Zero && SystemParameters.WorkArea.Top < 2)
            {
                EnsureTopAppBarRegistered(true);
            }

            _monitor.Update();

            _activeAppText.Text = NativeMethods.GetActiveProcessFriendlyName(_selfPid);

            double cpu = Math.Round(_monitor.CpuPercent);
            _cpuText.Text = "CPU " + cpu + "%";
            _cpuPill.Background = GetStatusBrush(cpu);

            uint ram = _monitor.MemoryPercent;
            _ramText.Text = "RAM " + ram + "% (" + _monitor.UsedMemoryGB.ToString("0.0") + "G)";
            _ramPill.Background = GetStatusBrush(ram);

            // Check network interfaces every 8 seconds to keep CPU usage minimal
            if ((DateTime.UtcNow - _lastNetCheckUtc).TotalSeconds >= 8.0)
            {
                _lastNetCheckUtc = DateTime.UtcNow;
                bool netUp, isWifi;
                string netName = SystemControls.GetNetworkStatus(out netUp, out isWifi);
                if (!netUp) _netIcon.Text = "\uE871";
                else if (isWifi) _netIcon.Text = "\uE701";
                else _netIcon.Text = "\uE839";
                _netBtn.ToolTip = "网络: " + netName;
            }

            RefreshVolumeIndicatorOnly();

            if (_monitor.HasBattery)
            {
                string bolt = _monitor.IsCharging ? "⚡" : "";
                _batText.Text = bolt + _monitor.BatteryPercent + "%";
            }
            else
            {
                _batText.Text = "AC";
            }

            _clockText.Text = DateTime.Now.ToString("ddd  HH:mm");
        }

        private SolidColorBrush GetStatusBrush(double pct)
        {
            if (pct >= 88) return BrushStatusHigh;
            if (pct >= 72) return BrushStatusWarn;
            return _isLightTheme ? BrushStatusNormalLight : BrushStatusNormal;
        }

        protected override void OnClosed(EventArgs e)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            if (_timer != null) _timer.Stop();
            if (_colorTimer != null) _colorTimer.Stop();
            if (_controlCenter != null) { _controlCenter.ForceClose(); _controlCenter = null; }
            if (_trayPopup != null) { _trayPopup.ForceClose(); _trayPopup = null; }
            UnregisterTopAppBarSafe();
            base.OnClosed(e);
        }
    }
}
