using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Kora
{
    /// <summary>
    /// Compact macOS Sequoia-styled frosted icon-grid popover for captured Windows
    /// system tray icons, with high-DPI icon rendering, safe click dispatch,
    /// clean empty/loading states, and dynamic anchor re-alignment.
    /// </summary>
    internal class TrayPopupWindow : ReusableWindow
    {
        private static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        private static readonly SolidColorBrush BrushCardBg = CreateFrozenBrush(0xEB, 0x1C, 0x1E, 0x26);
        private static readonly Brush BrushCardBorder = CreateFrozenBorderGradient(
            Color.FromArgb(0x4A, 0xFF, 0xFF, 0xFF),
            Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush BrushSeparator = CreateFrozenBrush(0x1E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTileHover = CreateFrozenBrush(0x32, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTilePressed = CreateFrozenBrush(0x44, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFooterHover = CreateFrozenBrush(0x28, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFooterPressed = CreateFrozenBrush(0x38, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFooterGlyphNormal = CreateFrozenBrush(0xB8, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushEmptyText = CreateFrozenBrush(0x88, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSafeAccent = CreateFrozenBrush(0xFF, 0x30, 0xD1, 0x58);
        private static readonly SolidColorBrush BrushSafeTitle = CreateFrozenBrush(0xF5, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSafeBody = CreateFrozenBrush(0xB2, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTrustBtnBg = CreateFrozenBrush(0x28, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushTrustBtnHover = CreateFrozenBrush(0x42, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushTrustBtnPressed = CreateFrozenBrush(0x58, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushTrustBtnBorder = CreateFrozenBrush(0x55, 0x5A, 0xC8, 0xFA);
        private static readonly SolidColorBrush BrushTrustBtnFg = CreateFrozenBrush(0xFF, 0x7A, 0xC6, 0xFF);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush CreateFrozenBorderGradient(Color top, Color bottom)
        {
            LinearGradientBrush lgb = new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0, 1));
            lgb.Freeze();
            return lgb;
        }

        private readonly TrayInterceptor _trayInterceptor;
        private readonly Action _onPeekNative;
        private Action _openTrustCenter;
        private Func<bool> _isProxyEnabled;
        private WrapPanel _iconGrid;
        private ScrollViewer _gridScroll;
        private TextBlock _emptyText;
        private StackPanel _safeModePanel;
        private TextBlock _safeModeTitle;
        private TextBlock _safeModeBody;
        private Border _trustCenterBtn;
        private TextBlock _trustCenterBtnLabel;
        private Border _nativeBtn;
        private TextBlock _nativeBtnGlyph;
        private TextBlock _nativeBtnLabel;
        private DispatcherTimer _pendingClickTimer;
        private DispatcherTimer _loadingTimer;
        private bool _hasAnchor;
        private double _lastAnchorX;
        private double _menuBarHeight = 30.0;
        private NativeMethods.DisplayMonitorInfo _lastMonitor;
        private HwndSource _hwndSource;
        private int _refreshQueued;
        private volatile bool _isClosed;

        public TrayPopupWindow(TrayInterceptor trayInterceptor, Action onPeekNative)
            : this(trayInterceptor, onPeekNative, null, null)
        {
        }

        public TrayPopupWindow(TrayInterceptor trayInterceptor, Action onPeekNative, Action openTrustCenter, Func<bool> isProxyEnabled)
        {
            _trayInterceptor = trayInterceptor;
            _onPeekNative = onPeekNative;
            _openTrustCenter = openTrustCenter;
            _isProxyEnabled = isProxyEnabled;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            BuildUI();

            if (_trayInterceptor != null)
            {
                _trayInterceptor.TrayChanged += OnTrayChanged;
            }

            Deactivated += delegate
            {
                if (IsVisible) Hide();
            };

            IsVisibleChanged += delegate
            {
                if (!IsVisible) StopLoadingTimer();
            };

            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Hide();
                    e.Handled = true;
                }
            };

            SizeChanged += delegate
            {
                if (IsVisible && _hasAnchor) PositionToAnchor();
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                _hwndSource = HwndSource.FromHwnd(hwnd);
                if (_hwndSource != null)
                {
                    _hwndSource.AddHook(WndProcHook);
                }
            }
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_DPICHANGED && !_isClosed && IsVisible && _hasAnchor)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
                {
                    if (!_isClosed && IsVisible && _hasAnchor)
                    {
                        PositionToAnchor();
                    }
                });
            }
            return IntPtr.Zero;
        }

        internal static Point ComputeAnchoredPosition(double screenW, double screenH, double winW, double winH, double anchorCenterX, double menuBarHeight)
        {
            double barBottom = Math.Max(0.0, menuBarHeight);
            double effectiveW = winW > 0.0 ? winW : 164.0;
            double maxX = Math.Max(6.0, screenW - effectiveW - 6.0);
            double x = anchorCenterX - effectiveW / 2.0;
            if (x < 6.0) x = 6.0;
            if (x > maxX) x = maxX;

            double y = barBottom + 4.0;
            if (winH > 0.0 && y + winH > screenH - 8.0)
            {
                y = Math.Max(barBottom + 2.0, screenH - winH - 8.0);
            }
            return new Point(x, y);
        }

        internal static Point ComputeAnchoredPositionForMonitor(double anchorCenterX, double menuBarHeight, NativeMethods.DisplayMonitorInfo monitor, double winW, double winH)
        {
            double monLeft = monitor.LeftDip;
            double monTop = monitor.TopDip;
            double monW = monitor.WidthDip > 100.0 ? monitor.WidthDip : SystemParameters.PrimaryScreenWidth;
            double monH = monitor.HeightDip > 100.0 ? monitor.HeightDip : SystemParameters.PrimaryScreenHeight;

            double barBottom = Math.Max(0.0, menuBarHeight);
            double effectiveW = winW > 0.0 ? winW : 164.0;
            const double padX = 6.0;
            double minX = monLeft + padX;
            double maxX = monLeft + monW - effectiveW - padX;
            if (maxX < minX) maxX = monLeft;

            double x = anchorCenterX - effectiveW / 2.0;
            if (x < minX) x = minX;
            if (x > maxX) x = maxX;

            double y = monTop + barBottom + 4.0;
            if (winH > 0.0 && y + winH > monTop + monH - 8.0)
            {
                y = Math.Max(monTop + barBottom + 2.0, monTop + monH - winH - 8.0);
            }
            return new Point(x, y);
        }

        public void SetSafeModeCallbacks(Action openTrustCenter, Func<bool> isProxyEnabled)
        {
            _openTrustCenter = openTrustCenter;
            _isProxyEnabled = isProxyEnabled;
            if (IsVisible) PopulateIcons(false);
        }

        public void ReloadLanguage()
        {
            UpdateLocalizedChrome();
            if (IsVisible) PopulateIcons(false);
        }

        internal static string FormatTrayTooltip(string rawTip)
        {
            if (string.IsNullOrWhiteSpace(rawTip)) return Strings.T("托盘图标", "Tray Icon");
            string trimmed = rawTip.Trim();
            if (trimmed.Length > 140) return trimmed.Substring(0, 139) + "…";
            return trimmed;
        }

        protected override void OnClosed(EventArgs e)
        {
            _isClosed = true;
            StopLoadingTimer();
            StopPendingClickTimer();
            if (_hwndSource != null)
            {
                try { _hwndSource.RemoveHook(WndProcHook); } catch { }
                _hwndSource = null;
            }
            if (_trayInterceptor != null)
            {
                _trayInterceptor.TrayChanged -= OnTrayChanged;
            }
            base.OnClosed(e);
        }

        private void StopLoadingTimer()
        {
            if (_loadingTimer != null)
            {
                _loadingTimer.Stop();
                _loadingTimer = null;
            }
        }

        private void StopPendingClickTimer()
        {
            if (_pendingClickTimer != null)
            {
                _pendingClickTimer.Stop();
                _pendingClickTimer = null;
            }
        }

        private void OnTrayChanged()
        {
            if (_isClosed) return;
            if (Interlocked.CompareExchange(ref _refreshQueued, 1, 0) != 0) return;
            bool dispatched = false;
            try
            {
                Dispatcher.BeginInvoke((Action)delegate
                {
                    Interlocked.Exchange(ref _refreshQueued, 0);
                    if (!_isClosed && IsVisible) PopulateIcons(false);
                });
                dispatched = true;
            }
            catch { }
            finally
            {
                if (!dispatched) Interlocked.Exchange(ref _refreshQueued, 0);
            }
        }

        private void BuildUI()
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = BrushCardBg,
                BorderBrush = BrushCardBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 8, 8, 7),
                Margin = new Thickness(6),
                MinWidth = 148,
                SnapsToDevicePixels = true
            };
            DropShadowEffect shadow = new DropShadowEffect
            {
                BlurRadius = 20,
                ShadowDepth = 4,
                Opacity = 0.46,
                Color = Colors.Black
            };
            shadow.Freeze();
            card.Effect = shadow;

            StackPanel main = new StackPanel();

            _iconGrid = new WrapPanel
            {
                MaxWidth = 5 * 36, // 5 crisp 32x32 (+2px margin) tiles per row
                HorizontalAlignment = HorizontalAlignment.Center
            };

            _gridScroll = new ScrollViewer
            {
                MaxHeight = 220,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _iconGrid
            };
            main.Children.Add(_gridScroll);

            _emptyText = new TextBlock
            {
                Text = Strings.T("暂无后台托盘图标", "No background tray icons"),
                Foreground = BrushEmptyText,
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(10, 12, 10, 12),
                Visibility = Visibility.Collapsed
            };
            main.Children.Add(_emptyText);

            _safeModePanel = BuildSafeModePanel();
            main.Children.Add(_safeModePanel);

            // Razor-thin macOS hairline separator
            main.Children.Add(new Border
            {
                Height = 1,
                Background = BrushSeparator,
                Margin = new Thickness(4, 6, 4, 5)
            });

            // Clear macOS-style footer action for native Windows overflow tray
            _nativeBtn = BuildFooterButton();
            main.Children.Add(_nativeBtn);
            UpdateLocalizedChrome();
            card.Child = main;
            Content = card;
        }

        private StackPanel BuildSafeModePanel()
        {
            StackPanel panel = new StackPanel
            {
                MaxWidth = 236,
                Margin = new Thickness(6, 5, 6, 4),
                Visibility = Visibility.Collapsed
            };

            StackPanel titleRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleRow.Children.Add(new TextBlock
            {
                Text = "\uEA18",
                FontFamily = IconFont,
                FontSize = 12.5,
                Foreground = BrushSafeAccent,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });
            _safeModeTitle = new TextBlock
            {
                Foreground = BrushSafeTitle,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleRow.Children.Add(_safeModeTitle);
            panel.Children.Add(titleRow);

            _safeModeBody = new TextBlock
            {
                Foreground = BrushSafeBody,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 16,
                Margin = new Thickness(0, 6, 0, 9)
            };
            panel.Children.Add(_safeModeBody);

            _trustCenterBtnLabel = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = BrushTrustBtnFg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _trustCenterBtn = new Border
            {
                Height = 26,
                Padding = new Thickness(10, 0, 10, 0),
                CornerRadius = new CornerRadius(7),
                Background = BrushTrustBtnBg,
                BorderBrush = BrushTrustBtnBorder,
                BorderThickness = new Thickness(0.75),
                Cursor = Cursors.Hand,
                Child = _trustCenterBtnLabel
            };

            bool pressed = false;
            _trustCenterBtn.MouseEnter += delegate { _trustCenterBtn.Background = BrushTrustBtnHover; };
            _trustCenterBtn.MouseLeave += delegate
            {
                pressed = false;
                _trustCenterBtn.Background = BrushTrustBtnBg;
            };
            _trustCenterBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                _trustCenterBtn.Background = BrushTrustBtnPressed;
            };
            _trustCenterBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    _trustCenterBtn.Background = BrushTrustBtnBg;
                    Hide();
                    if (_openTrustCenter != null) _openTrustCenter();
                }
            };
            panel.Children.Add(_trustCenterBtn);
            return panel;
        }

        private void UpdateLocalizedChrome()
        {
            if (_safeModeTitle != null)
            {
                _safeModeTitle.Text = Strings.T("安全模式 · 托盘代理未启用", "Safe Mode · Tray Proxy Off");
            }
            if (_safeModeBody != null)
            {
                _safeModeBody.Text = Strings.T(
                    "安全模式下未启用系统托盘代理，保护系统原生托盘不被接管。",
                    "System tray proxy is off in Safe Mode so your native Windows tray remains untouched.");
            }
            if (_trustCenterBtnLabel != null)
            {
                _trustCenterBtnLabel.Text = Strings.T("打开信任中心…", "Open Trust Center…");
            }
            if (_nativeBtnLabel != null)
            {
                _nativeBtnLabel.Text = Strings.T("原生托盘", "Native Taskbar");
            }
            if (_nativeBtn != null)
            {
                _nativeBtn.ToolTip = Strings.T("临时展开 Windows 原生托盘溢出区", "Temporarily peek the native Windows tray/taskbar");
            }
        }

        private Border BuildFooterButton()
        {
            _nativeBtnGlyph = new TextBlock
            {
                Text = "\uE8A7",
                FontFamily = IconFont,
                FontSize = 11,
                Foreground = BrushFooterGlyphNormal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            };
            _nativeBtnLabel = new TextBlock
            {
                Text = "原生托盘",
                FontSize = 11,
                Foreground = BrushFooterGlyphNormal,
                VerticalAlignment = VerticalAlignment.Center
            };

            StackPanel row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(_nativeBtnGlyph);
            row.Children.Add(_nativeBtnLabel);

            Border b = new Border
            {
                Height = 26,
                Padding = new Thickness(10, 0, 10, 0),
                CornerRadius = new CornerRadius(7),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = "临时展开 Windows 原生托盘溢出区",
                Child = row
            };

            bool pressed = false;
            b.MouseEnter += delegate
            {
                b.Background = BrushFooterHover;
                _nativeBtnGlyph.Foreground = Brushes.White;
                _nativeBtnLabel.Foreground = Brushes.White;
            };
            b.MouseLeave += delegate
            {
                pressed = false;
                ResetFooterVisual();
            };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                b.Background = BrushFooterPressed;
            };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    Hide();
                    if (_onPeekNative != null) _onPeekNative();
                }
            };
            return b;
        }

        private void ResetFooterVisual()
        {
            if (_nativeBtn != null) _nativeBtn.Background = Brushes.Transparent;
            if (_nativeBtnGlyph != null) _nativeBtnGlyph.Foreground = BrushFooterGlyphNormal;
            if (_nativeBtnLabel != null) _nativeBtnLabel.Foreground = BrushFooterGlyphNormal;
        }

        private void PopulateIcons(bool isInitialLoading)
        {
            _iconGrid.Children.Clear();
            UpdateLocalizedChrome();

            bool proxyEnabled = (_isProxyEnabled == null) || _isProxyEnabled();
            if (!proxyEnabled)
            {
                StopLoadingTimer();
                _gridScroll.Visibility = Visibility.Collapsed;
                _emptyText.Visibility = Visibility.Collapsed;
                if (_safeModePanel != null) _safeModePanel.Visibility = Visibility.Visible;
                if (_trustCenterBtn != null)
                {
                    _trustCenterBtn.Visibility = _openTrustCenter != null ? Visibility.Visible : Visibility.Collapsed;
                }
                return;
            }

            if (_safeModePanel != null) _safeModePanel.Visibility = Visibility.Collapsed;

            List<TrayIconItem> items = _trayInterceptor != null
                ? _trayInterceptor.GetSnapshot()
                : new List<TrayIconItem>();

            if (items.Count == 0)
            {
                _gridScroll.Visibility = Visibility.Collapsed;
                _emptyText.Visibility = Visibility.Visible;
                if (isInitialLoading && _trayInterceptor != null)
                {
                    _emptyText.Text = Strings.T("正在加载托盘图标…", "Loading tray icons…");
                    StopLoadingTimer();
                    _loadingTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
                    _loadingTimer.Tick += delegate
                    {
                        StopLoadingTimer();
                        if (_iconGrid.Children.Count == 0)
                        {
                            _emptyText.Text = Strings.T("暂无后台托盘图标", "No background tray icons");
                        }
                    };
                    _loadingTimer.Start();
                }
                else
                {
                    StopLoadingTimer();
                    _emptyText.Text = Strings.T("暂无后台托盘图标", "No background tray icons");
                }
                return;
            }

            StopLoadingTimer();
            _emptyText.Visibility = Visibility.Collapsed;
            _gridScroll.Visibility = Visibility.Visible;

            for (int i = 0; i < items.Count; i++)
            {
                TrayIconItem item = items[i];
                TrayIconItem captured = item;

                FrameworkElement visual;
                if (item.Icon != null)
                {
                    Image img = new Image
                    {
                        Source = item.Icon,
                        Width = 16,
                        Height = 16,
                        Stretch = Stretch.Uniform,
                        SnapsToDevicePixels = true,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    visual = img;
                }
                else
                {
                    visual = new TextBlock
                    {
                        Text = "\uE737",
                        FontFamily = IconFont,
                        FontSize = 13,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }

                Border tile = new Border
                {
                    Width = 32,
                    Height = 32,
                    Margin = new Thickness(2),
                    CornerRadius = new CornerRadius(8),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    SnapsToDevicePixels = true,
                    ToolTip = FormatTrayTooltip(item.Tip),
                    Child = visual
                };

                bool leftPressed = false;
                bool rightPressed = false;
                tile.MouseEnter += delegate { tile.Background = BrushTileHover; };
                tile.MouseLeave += delegate
                {
                    leftPressed = false;
                    rightPressed = false;
                    tile.Background = Brushes.Transparent;
                };
                tile.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    leftPressed = true;
                    tile.Background = BrushTilePressed;
                };
                tile.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    if (leftPressed)
                    {
                        e.Handled = true;
                        leftPressed = false;
                        tile.Background = Brushes.Transparent;
                        if (_trayInterceptor != null) _trayInterceptor.PrepareForegroundForClick(captured);
                        if (IsVisible) Hide();
                        DispatchClick(captured, false);
                    }
                };
                tile.MouseRightButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    rightPressed = true;
                    tile.Background = BrushTilePressed;
                };
                tile.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    if (rightPressed)
                    {
                        e.Handled = true;
                        rightPressed = false;
                        tile.Background = Brushes.Transparent;
                        if (_trayInterceptor != null) _trayInterceptor.PrepareForegroundForClick(captured);
                        if (IsVisible) Hide();
                        DispatchClick(captured, true);
                    }
                };

                _iconGrid.Children.Add(tile);
            }
        }

        private void DispatchClick(TrayIconItem item, bool isRightClick)
        {
            StopPendingClickTimer();
            _pendingClickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(55) };
            _pendingClickTimer.Tick += delegate
            {
                StopPendingClickTimer();
                if (_trayInterceptor != null) _trayInterceptor.SendTrayClick(item, isRightClick, _onPeekNative);
            };
            _pendingClickTimer.Start();
        }

        private void PositionToAnchor()
        {
            if (_isClosed || !_hasAnchor) return;

            double w = ActualWidth > 0 ? ActualWidth : (DesiredSize.Width > 0 ? DesiredSize.Width : 164.0);
            double h = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;

            NativeMethods.DisplayMonitorInfo mon = _lastMonitor;
            if (mon.WidthDip <= 100.0 || mon.HeightDip <= 100.0)
            {
                mon = NativeMethods.GetPrimaryMonitor();
            }

            Point pos = ComputeAnchoredPositionForMonitor(_lastAnchorX, _menuBarHeight, mon, w, h);

            bool hasValidPx = (mon.BoundsPx.right > mon.BoundsPx.left && mon.BoundsPx.bottom > mon.BoundsPx.top);
            double monScaleX = (mon.DpiX >= 48.0) ? (mon.DpiX / 96.0) : 1.0;
            double monScaleY = (mon.DpiY >= 48.0) ? (mon.DpiY / 96.0) : 1.0;

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero && hasValidPx)
            {
                PresentationSource src = PresentationSource.FromVisual(this);
                bool sameDpi = false;
                if (src != null && src.CompositionTarget != null)
                {
                    Matrix toDevice = src.CompositionTarget.TransformToDevice;
                    sameDpi = Math.Abs(toDevice.M11 - monScaleX) < 0.02 && Math.Abs(toDevice.M22 - monScaleY) < 0.02;
                }

                if (!sameDpi)
                {
                    int targetPxW = (int)Math.Round(w * monScaleX);
                    int targetPxH = (int)Math.Round((h > 0.0 ? h : 140.0) * monScaleY);
                    int targetPxLeft = mon.BoundsPx.left + (int)Math.Round((pos.X - mon.LeftDip) * monScaleX);
                    int targetPxTop = mon.BoundsPx.top + (int)Math.Round((pos.Y - mon.TopDip) * monScaleY);

                    int padPxX = (int)Math.Round(6.0 * monScaleX);
                    int minPxLeft = mon.BoundsPx.left + padPxX;
                    int maxPxLeft = Math.Max(minPxLeft, mon.BoundsPx.right - targetPxW - padPxX);
                    if (targetPxLeft < minPxLeft) targetPxLeft = minPxLeft;
                    if (targetPxLeft > maxPxLeft) targetPxLeft = maxPxLeft;

                    double barBottom = Math.Max(0.0, _menuBarHeight);
                    int minPxTop = mon.BoundsPx.top + (int)Math.Round((barBottom + 2.0) * monScaleY);
                    int maxPxTop = Math.Max(minPxTop, mon.BoundsPx.bottom - targetPxH - (int)Math.Round(8.0 * monScaleY));
                    if (targetPxTop < minPxTop) targetPxTop = minPxTop;
                    if (targetPxTop > maxPxTop) targetPxTop = maxPxTop;

                    NativeMethods.SetWindowPos(
                        hwnd,
                        NativeMethods.HWND_TOPMOST,
                        targetPxLeft,
                        targetPxTop,
                        targetPxW,
                        targetPxH,
                        NativeMethods.SWP_NOACTIVATE);
                    return;
                }
            }

            Left = pos.X;
            Top = pos.Y;
        }

        public void ShowAtTopRight(double anchorCenterX)
        {
            ShowAtTopRight(anchorCenterX, 30.0, NativeMethods.GetPrimaryMonitor());
        }

        public void ShowAtTopRight(double anchorCenterX, double menuBarHeight)
        {
            ShowAtTopRight(anchorCenterX, menuBarHeight, NativeMethods.GetPrimaryMonitor());
        }

        public void ShowAtTopRight(double anchorCenterX, double menuBarHeight, NativeMethods.DisplayMonitorInfo monitor)
        {
            if (monitor.WidthDip <= 100.0 || monitor.HeightDip <= 100.0)
            {
                monitor = NativeMethods.GetPrimaryMonitor();
            }

            _lastAnchorX = anchorCenterX;
            _menuBarHeight = menuBarHeight > 0 ? menuBarHeight : 30.0;
            _lastMonitor = monitor;
            _hasAnchor = true;
            ResetFooterVisual();

            bool proxyEnabled = (_isProxyEnabled == null) || _isProxyEnabled();
            bool mightBeLoading = false;
            if (proxyEnabled && _trayInterceptor != null)
            {
                List<TrayIconItem> snap = _trayInterceptor.GetSnapshot();
                if (snap.Count == 0)
                {
                    mightBeLoading = true;
                    _trayInterceptor.RefreshIfEmpty();
                }
            }

            PopulateIcons(mightBeLoading);
            Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            PositionToAnchor();
            Show();
            Activate();
            UpdateLayout();
            PositionToAnchor();
        }
    }
}
