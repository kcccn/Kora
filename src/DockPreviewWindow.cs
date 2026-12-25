using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Kora
{
    /// <summary>
    /// Sleek macOS Sequoia-styled floating dark window preview strip above a hovered Dock icon.
    /// Renders up to 5 live DWM thumbnails with aspect-ratio-preserving physical pixel placement,
    /// clean dark placeholders for minimized/unavailable windows, hover close buttons, and
    /// zero-leak DWM thumbnail cleanup on every retarget, hide, and close.
    /// </summary>
    internal class DockPreviewWindow : ReusableWindow
    {
        private sealed class PreviewCardItem
        {
            public NativeMethods.WindowEntry Entry;
            public Border CardBorder;
            public FrameworkElement ThumbnailHost;
            public FrameworkElement Placeholder;
        }

        private const int MaxPreviewCards = 5;
        private const double CardWidthDip = 188.0;
        private const double CardHeightDip = 136.0;
        private const double CardSpacingDip = 8.0;
        private const double ViewportWidthDip = 172.0;
        private const double ViewportHeightDip = 98.0;
        private const double OuterMarginDip = 12.0;

        private static readonly FontFamily FontUi = new FontFamily("Segoe UI, Microsoft YaHei UI");
        private static readonly FontFamily FontGlyph = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        private static readonly SolidColorBrush BrushShellBg = CreateFrozenBrush(0xF6, 0x1E, 0x1E, 0x20);
        private static readonly SolidColorBrush BrushShellRim = CreateFrozenBrush(0x28, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushCardBg = CreateFrozenBrush(0xFF, 0x26, 0x26, 0x2A);
        private static readonly SolidColorBrush BrushCardHoverBg = CreateFrozenBrush(0xFF, 0x30, 0x30, 0x36);
        private static readonly SolidColorBrush BrushCardPressedBg = CreateFrozenBrush(0xFF, 0x3A, 0x3A, 0x42);
        private static readonly SolidColorBrush BrushCardBorder = CreateFrozenBrush(0x1C, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushCardHoverBorder = CreateFrozenBrush(0x42, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushViewportBg = CreateFrozenBrush(0xFF, 0x12, 0x12, 0x15);
        private static readonly SolidColorBrush BrushViewportBorder = CreateFrozenBrush(0x18, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTitleFg = CreateFrozenBrush(0xFF, 0xF5, 0xF5, 0xF7);
        private static readonly SolidColorBrush BrushTitleMutedFg = CreateFrozenBrush(0xFF, 0xC8, 0xC8, 0xCE);
        private static readonly SolidColorBrush BrushMinimizedCaption = CreateFrozenBrush(0xFF, 0x8E, 0x8E, 0x93);
        private static readonly SolidColorBrush BrushCloseBg = CreateFrozenBrush(0x24, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushCloseHoverBg = CreateFrozenBrush(0xE6, 0xFF, 0x45, 0x3A);
        private static readonly SolidColorBrush BrushClosePressedBg = CreateFrozenBrush(0xFF, 0xD7, 0x3A, 0x30);
        private static readonly SolidColorBrush BrushCloseGlyph = CreateFrozenBrush(0xE8, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFallbackBorder = CreateFrozenBrush(0x40, 0xFF, 0xFF, 0xFF);
        private static readonly DropShadowEffect EffectShellShadow = CreateFrozenShadow(20.0, 5.0, 0.48);
        private static readonly Geometry GeometryCloseGlyph = CreateFrozenCloseGeometry();

        private static Geometry CreateFrozenCloseGeometry()
        {
            Geometry g = Geometry.Parse("M 0,0 L 7,7 M 7,0 L 0,7");
            g.Freeze();
            return g;
        }

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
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

        private static Brush CreateFallbackSquircleBrush(string accentHex)
        {
            Color baseColor = Color.FromRgb(0x3B, 0x82, 0xF6);
            try
            {
                if (!string.IsNullOrWhiteSpace(accentHex))
                {
                    object parsed = ColorConverter.ConvertFromString(accentHex.Trim());
                    if (parsed is Color)
                    {
                        baseColor = (Color)parsed;
                    }
                }
            }
            catch { }

            LinearGradientBrush grad = new LinearGradientBrush();
            grad.StartPoint = new Point(0.5, 0.0);
            grad.EndPoint = new Point(0.5, 1.0);
            grad.GradientStops.Add(new GradientStop(Color.FromArgb(0xF0, baseColor.R, baseColor.G, baseColor.B), 0.0));
            grad.GradientStops.Add(new GradientStop(
                Color.FromArgb(0xF6, (byte)(baseColor.R * 0.72), (byte)(baseColor.G * 0.72), (byte)(baseColor.B * 0.72)),
                1.0));
            grad.Freeze();
            return grad;
        }

        private readonly List<IntPtr> _activeThumbs = new List<IntPtr>();
        private readonly List<PreviewCardItem> _cards = new List<PreviewCardItem>();

        private StackPanel _cardsPanel;
        private HwndSource _hwndSource;
        private int _retargetVersion;
        private bool _hasAnchor;
        private double _anchorCenterXPx;
        private double _anchorBottomYPx;
        private NativeMethods.DisplayMonitorInfo _anchorMonitor;
        private volatile bool _isClosed;

        public bool IsPointerInside { get; private set; }

        internal int ActiveThumbnailCount
        {
            get { return _activeThumbs.Count; }
        }

        public event Action PointerEntered;
        public event Action PointerLeft;
        public event Action<IntPtr> WindowActivated;
        public event Action<IntPtr> WindowClosed;

        public DockPreviewWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = FontUi;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            BuildUI();

            MouseEnter += delegate
            {
                if (_isClosed) return;
                if (!IsPointerInside)
                {
                    IsPointerInside = true;
                    Action handler = PointerEntered;
                    if (handler != null) handler();
                }
            };

            MouseLeave += delegate
            {
                if (_isClosed) return;
                if (IsPointerInside)
                {
                    IsPointerInside = false;
                    Action handler = PointerLeft;
                    if (handler != null) handler();
                }
            };

            IsVisibleChanged += delegate
            {
                if (!IsVisible)
                {
                    IsPointerInside = false;
                    UnregisterAllThumbnails();
                }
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

                NativeMethods.ApplyGlassEffect(
                    this,
                    NativeMethods.AccentState.ACCENT_DISABLED,
                    0,
                    false,
                    true,
                    true);
            }
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_DPICHANGED && !_isClosed && IsVisible)
            {
                int version = _retargetVersion;
                Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
                {
                    if (_isClosed || !IsVisible || _retargetVersion != version) return;
                    PositionWindowToAnchor();
                    RebindThumbnails();
                });
            }
            return IntPtr.Zero;
        }

        /// <summary>
        /// Computes an aspect-ratio-preserving, centered destination rectangle in physical pixels
        /// inside <paramref name="boxPx"/> for a DWM thumbnail source of dimensions (<paramref name="srcW"/>, <paramref name="srcH"/>).
        /// </summary>
        internal static NativeMethods.RECT ComputeThumbnailDestRect(NativeMethods.RECT boxPx, int srcW, int srcH)
        {
            int boxW = boxPx.right - boxPx.left;
            int boxH = boxPx.bottom - boxPx.top;
            if (boxW <= 0 || boxH <= 0)
            {
                NativeMethods.RECT empty = new NativeMethods.RECT();
                empty.left = boxPx.left;
                empty.top = boxPx.top;
                empty.right = boxPx.left;
                empty.bottom = boxPx.top;
                return empty;
            }

            if (srcW <= 0 || srcH <= 0)
            {
                return boxPx;
            }

            double scaleX = (double)boxW / (double)srcW;
            double scaleY = (double)boxH / (double)srcH;
            double scale = scaleX < scaleY ? scaleX : scaleY;

            int destW = (int)Math.Round(srcW * scale);
            int destH = (int)Math.Round(srcH * scale);
            if (destW < 1) destW = 1;
            if (destH < 1) destH = 1;
            if (destW > boxW) destW = boxW;
            if (destH > boxH) destH = boxH;

            int offsetX = (boxW - destW) / 2;
            int offsetY = (boxH - destH) / 2;

            NativeMethods.RECT dest = new NativeMethods.RECT();
            dest.left = boxPx.left + offsetX;
            dest.top = boxPx.top + offsetY;
            dest.right = dest.left + destW;
            dest.bottom = dest.top + destH;
            return dest;
        }

        private void BuildUI()
        {
            _cardsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border shell = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = BrushShellBg,
                BorderBrush = BrushShellRim,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(8),
                Margin = new Thickness(OuterMarginDip, 10, OuterMarginDip, OuterMarginDip),
                Effect = EffectShellShadow,
                SnapsToDevicePixels = true,
                Child = _cardsPanel
            };

            Content = shell;
        }

        public void ShowForApp(
            string appName,
            ImageSource appIcon,
            string fallbackGlyph,
            string accentHex,
            List<NativeMethods.WindowEntry> windows,
            double anchorCenterXPx,
            double anchorBottomYPx,
            NativeMethods.DisplayMonitorInfo monitor)
        {
            if (_isClosed) return;

            _retargetVersion++;
            int version = _retargetVersion;

            // Always unregister all active DWM thumbnails BEFORE retargeting
            UnregisterAllThumbnails();
            _cards.Clear();
            _cardsPanel.Children.Clear();

            List<NativeMethods.WindowEntry> valid = new List<NativeMethods.WindowEntry>();
            if (windows != null)
            {
                for (int i = 0; i < windows.Count && valid.Count < MaxPreviewCards; i++)
                {
                    NativeMethods.WindowEntry w = windows[i];
                    if (w != null && w.HWnd != IntPtr.Zero && NativeMethods.IsWindow(w.HWnd))
                    {
                        valid.Add(w);
                    }
                }
            }

            if (valid.Count == 0)
            {
                HidePreview();
                return;
            }

            _anchorCenterXPx = anchorCenterXPx;
            _anchorBottomYPx = anchorBottomYPx;
            _anchorMonitor = monitor;
            _hasAnchor = true;

            for (int i = 0; i < valid.Count; i++)
            {
                PreviewCardItem item = CreatePreviewCard(valid[i], appName, appIcon, fallbackGlyph, accentHex, i > 0);
                _cards.Add(item);
                _cardsPanel.Children.Add(item.CardBorder);
            }

            Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (!IsVisible)
            {
                PositionWindowToAnchor();
                Show();
            }

            UpdateLayout();
            PositionWindowToAnchor();
            RebindThumbnails();

            // Re-sync once layout & any cross-monitor DPI scaling have completely settled
            Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
            {
                if (_isClosed || !IsVisible || _retargetVersion != version) return;
                PositionWindowToAnchor();
                RebindThumbnails();
            });
        }

        public void HidePreview()
        {
            _retargetVersion++;
            IsPointerInside = false;
            UnregisterAllThumbnails();
            if (!_isClosed && IsVisible)
            {
                Hide();
            }
        }

        public void ClearPointerInside()
        {
            IsPointerInside = false;
        }

        public bool ContainsScreenPointPx(int pxX, int pxY, int marginPx)
        {
            if (_isClosed || !IsVisible) return false;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return false;
            NativeMethods.RECT r;
            if (!NativeMethods.GetWindowRect(hwnd, out r)) return false;
            int pad = Math.Max(0, marginPx);
            return pxX >= r.left - pad && pxX <= r.right + pad
                && pxY >= r.top - pad && pxY <= r.bottom + pad;
        }

        public void UnregisterAllThumbnails()
        {
            for (int i = 0; i < _activeThumbs.Count; i++)
            {
                IntPtr thumbId = _activeThumbs[i];
                if (thumbId != IntPtr.Zero)
                {
                    try { NativeMethods.DwmUnregisterThumbnail(thumbId); } catch { }
                }
            }
            _activeThumbs.Clear();
        }

        private PreviewCardItem CreatePreviewCard(
            NativeMethods.WindowEntry entry,
            string appName,
            ImageSource appIcon,
            string fallbackGlyph,
            string accentHex,
            bool addLeftSpacing)
        {
            PreviewCardItem item = new PreviewCardItem();
            item.Entry = entry;

            IntPtr targetHwnd = entry.HWnd;
            bool isMinimized = entry.IsMinimized || NativeMethods.IsIconic(targetHwnd);
            string displayTitle = !string.IsNullOrWhiteSpace(entry.Title)
                ? entry.Title.Trim()
                : (!string.IsNullOrWhiteSpace(appName) ? appName.Trim() : Strings.T("窗口", "Window"));

            Grid cardLayout = new Grid();
            cardLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(21.0) });
            cardLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });

            // Row 0: Compact top title bar + crisp hover close button
            Grid headerRow = new Grid();
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock titleText = new TextBlock
            {
                Text = displayTitle,
                Foreground = isMinimized ? BrushTitleMutedFg : BrushTitleFg,
                FontSize = 12.0,
                FontWeight = FontWeights.Medium,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 6, 0),
                ToolTip = displayTitle
            };
            Grid.SetColumn(titleText, 0);
            headerRow.Children.Add(titleText);

            Path closeIcon = new Path
            {
                Data = GeometryCloseGlyph,
                Stroke = BrushCloseGlyph,
                StrokeThickness = 1.35,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 7,
                Height = 7,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };

            Border closeBtn = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = BrushCloseBg,
                Cursor = Cursors.Hand,
                Opacity = 0.0,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                ToolTip = Strings.T("关闭窗口", "Close Window"),
                Child = closeIcon
            };
            Grid.SetColumn(closeBtn, 1);
            headerRow.Children.Add(closeBtn);

            Grid.SetRow(headerRow, 0);
            cardLayout.Children.Add(headerRow);

            // Row 1: Live DWM thumbnail viewport with clean centered dark placeholder underneath
            StackPanel placeholder = BuildPlaceholderVisual(appIcon, fallbackGlyph, accentHex, isMinimized);

            Grid thumbHost = new Grid
            {
                Margin = new Thickness(2),
                Background = Brushes.Transparent,
                ClipToBounds = true
            };
            thumbHost.Children.Add(placeholder);

            Border viewportFrame = new Border
            {
                Width = ViewportWidthDip,
                Height = ViewportHeightDip,
                CornerRadius = new CornerRadius(7),
                Background = BrushViewportBg,
                BorderBrush = BrushViewportBorder,
                BorderThickness = new Thickness(0.75),
                Margin = new Thickness(0, 3, 0, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                ClipToBounds = true,
                Child = thumbHost
            };
            Grid.SetRow(viewportFrame, 1);
            cardLayout.Children.Add(viewportFrame);

            Border card = new Border
            {
                Width = CardWidthDip,
                Height = CardHeightDip,
                CornerRadius = new CornerRadius(10),
                Background = BrushCardBg,
                BorderBrush = BrushCardBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(7, 5, 7, 7),
                Margin = new Thickness(addLeftSpacing ? CardSpacingDip : 0.0, 0, 0, 0),
                Cursor = Cursors.Hand,
                SnapsToDevicePixels = true,
                Child = cardLayout
            };

            bool closePressed = false;
            closeBtn.MouseEnter += delegate
            {
                closeBtn.Background = BrushCloseHoverBg;
                closeBtn.Opacity = 1.0;
            };
            closeBtn.MouseLeave += delegate
            {
                closePressed = false;
                closeBtn.Background = BrushCloseBg;
                closeBtn.Opacity = card.IsMouseOver ? 1.0 : 0.0;
            };
            closeBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                closePressed = true;
                closeBtn.Background = BrushClosePressedBg;
            };
            closeBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                bool wasPressed = closePressed;
                closePressed = false;
                closeBtn.Background = closeBtn.IsMouseOver ? BrushCloseHoverBg : BrushCloseBg;
                if (wasPressed)
                {
                    CloseCardWindow(item, targetHwnd);
                }
            };

            bool cardPressed = false;
            card.MouseEnter += delegate
            {
                card.Background = BrushCardHoverBg;
                card.BorderBrush = BrushCardHoverBorder;
                closeBtn.Opacity = 1.0;
            };
            card.MouseLeave += delegate
            {
                cardPressed = false;
                card.Background = BrushCardBg;
                card.BorderBrush = BrushCardBorder;
                closeBtn.Opacity = 0.0;
            };
            card.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.Handled) return;
                e.Handled = true;
                cardPressed = true;
                card.Background = BrushCardPressedBg;
            };
            card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.Handled) return;
                e.Handled = true;
                bool wasPressed = cardPressed;
                cardPressed = false;
                card.Background = card.IsMouseOver ? BrushCardHoverBg : BrushCardBg;
                if (wasPressed)
                {
                    HidePreview();
                    NativeMethods.ActivateWindowOnly(targetHwnd);
                    Action<IntPtr> activated = WindowActivated;
                    if (activated != null) activated(targetHwnd);
                }
            };

            item.CardBorder = card;
            item.ThumbnailHost = thumbHost;
            item.Placeholder = placeholder;
            return item;
        }

        private static StackPanel BuildPlaceholderVisual(
            ImageSource appIcon,
            string fallbackGlyph,
            string accentHex,
            bool isMinimized)
        {
            StackPanel stack = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };

            if (appIcon != null)
            {
                Image img = new Image
                {
                    Source = appIcon,
                    Width = 34,
                    Height = 34,
                    Stretch = Stretch.Uniform,
                    Opacity = isMinimized ? 0.88 : 0.94,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                stack.Children.Add(img);
            }
            else
            {
                Border squircle = new Border
                {
                    Width = 34,
                    Height = 34,
                    CornerRadius = new CornerRadius(8),
                    Background = CreateFallbackSquircleBrush(accentHex),
                    BorderBrush = BrushFallbackBorder,
                    BorderThickness = new Thickness(0.75),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = string.IsNullOrEmpty(fallbackGlyph) ? "\uE737" : fallbackGlyph,
                        FontFamily = FontGlyph,
                        FontSize = 16,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                stack.Children.Add(squircle);
            }

            if (isMinimized)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = Strings.T("已最小化", "Minimized"),
                    Foreground = BrushMinimizedCaption,
                    FontSize = 10.5,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 6, 0, 0)
                });
            }

            return stack;
        }

        private void CloseCardWindow(PreviewCardItem item, IntPtr targetHwnd)
        {
            NativeMethods.CloseWindowAsync(targetHwnd);

            int idx = _cards.IndexOf(item);
            if (idx >= 0)
            {
                _cards.RemoveAt(idx);
                _cardsPanel.Children.Remove(item.CardBorder);
                if (_cards.Count > 0)
                {
                    _cards[0].CardBorder.Margin = new Thickness(0);
                }
            }

            if (_cards.Count == 0)
            {
                HidePreview();
            }
            else
            {
                _retargetVersion++;
                int version = _retargetVersion;
                UpdateLayout();
                PositionWindowToAnchor();
                RebindThumbnails();
                Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
                {
                    if (_isClosed || !IsVisible || _retargetVersion != version) return;
                    PositionWindowToAnchor();
                    RebindThumbnails();
                });
            }

            Action<IntPtr> closed = WindowClosed;
            if (closed != null) closed(targetHwnd);
        }

        private void PositionWindowToAnchor()
        {
            if (_isClosed || !_hasAnchor) return;

            NativeMethods.DisplayMonitorInfo mon = _anchorMonitor;
            if (mon.BoundsPx.right <= mon.BoundsPx.left || mon.BoundsPx.bottom <= mon.BoundsPx.top)
            {
                mon = NativeMethods.GetPrimaryMonitor();
            }

            double monScaleX = (mon.DpiX >= 48.0) ? (mon.DpiX / 96.0) : 1.0;
            double monScaleY = (mon.DpiY >= 48.0) ? (mon.DpiY / 96.0) : 1.0;

            double winDipW = ActualWidth > 1.0 ? ActualWidth : DesiredSize.Width;
            double winDipH = ActualHeight > 1.0 ? ActualHeight : DesiredSize.Height;
            if (winDipW <= 1.0)
            {
                int count = Math.Max(1, _cards.Count);
                winDipW = count * CardWidthDip + (count - 1) * CardSpacingDip + 16.0 + OuterMarginDip * 2.0;
            }
            if (winDipH <= 1.0)
            {
                winDipH = CardHeightDip + 16.0 + 22.0;
            }

            int winPxW = (int)Math.Round(winDipW * monScaleX);
            int winPxH = (int)Math.Round(winDipH * monScaleY);
            int padPxX = (int)Math.Round(6.0 * monScaleX);
            int topSafePx = mon.BoundsPx.top + (int)Math.Round(34.0 * monScaleY);

            int targetPxLeft = (int)Math.Round(_anchorCenterXPx - (winPxW / 2.0));
            int minLeft = mon.BoundsPx.left + padPxX;
            int maxLeft = Math.Max(minLeft, mon.BoundsPx.right - winPxW - padPxX);
            if (targetPxLeft < minLeft) targetPxLeft = minLeft;
            if (targetPxLeft > maxLeft) targetPxLeft = maxLeft;

            // Anchor bottom edge of the visible shell card cleanly above _anchorBottomYPx
            int shadowBottomPx = (int)Math.Round(OuterMarginDip * monScaleY);
            int targetPxTop = (int)Math.Round(_anchorBottomYPx) - (winPxH - shadowBottomPx);
            if (targetPxTop < topSafePx) targetPxTop = topSafePx;
            int maxTop = Math.Max(topSafePx, mon.BoundsPx.bottom - winPxH);
            if (targetPxTop > maxTop) targetPxTop = maxTop;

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
                    Top = Math.Round(targetPxTop * fromDevice.M22);
                }
                else
                {
                    NativeMethods.SetWindowPos(
                        hwnd,
                        NativeMethods.HWND_TOPMOST,
                        targetPxLeft,
                        targetPxTop,
                        winPxW,
                        winPxH,
                        NativeMethods.SWP_NOACTIVATE);
                }
            }
            else
            {
                NativeMethods.DisplayMonitorInfo primary = mon.IsPrimary ? mon : NativeMethods.GetPrimaryMonitor();
                double initScaleX = (primary.DpiX >= 48.0) ? (primary.DpiX / 96.0) : 1.0;
                double initScaleY = (primary.DpiY >= 48.0) ? (primary.DpiY / 96.0) : 1.0;
                Left = Math.Round(targetPxLeft / initScaleX);
                Top = Math.Round(targetPxTop / initScaleY);
            }
        }

        private void RebindThumbnails()
        {
            UnregisterAllThumbnails();
            if (_isClosed || !IsVisible || _cards.Count == 0) return;

            IntPtr previewHwnd = new WindowInteropHelper(this).Handle;
            if (previewHwnd == IntPtr.Zero) return;

            PresentationSource src = PresentationSource.FromVisual(this);
            if (src == null || src.CompositionTarget == null) return;
            Matrix toDevice = src.CompositionTarget.TransformToDevice;

            for (int i = 0; i < _cards.Count; i++)
            {
                PreviewCardItem item = _cards[i];
                if (item == null || item.Entry == null || item.ThumbnailHost == null) continue;

                bool bound = TryBindCardThumbnail(previewHwnd, item, toDevice);
                if (item.Placeholder != null)
                {
                    item.Placeholder.Visibility = bound ? Visibility.Collapsed : Visibility.Visible;
                }
            }
        }

        private bool TryBindCardThumbnail(IntPtr previewHwnd, PreviewCardItem item, Matrix toDevice)
        {
            IntPtr targetHwnd = item.Entry.HWnd;
            if (targetHwnd == IntPtr.Zero || targetHwnd == previewHwnd || !NativeMethods.IsWindow(targetHwnd))
            {
                return false;
            }

            if (item.ThumbnailHost.ActualWidth <= 2.0 || item.ThumbnailHost.ActualHeight <= 2.0)
            {
                return false;
            }

            Point topLeftDip;
            Point bottomRightDip;
            try
            {
                topLeftDip = item.ThumbnailHost.TranslatePoint(new Point(0.0, 0.0), this);
                bottomRightDip = item.ThumbnailHost.TranslatePoint(
                    new Point(item.ThumbnailHost.ActualWidth, item.ThumbnailHost.ActualHeight),
                    this);
            }
            catch
            {
                return false;
            }

            Point topLeftPx = toDevice.Transform(topLeftDip);
            Point bottomRightPx = toDevice.Transform(bottomRightDip);

            NativeMethods.RECT boxPx = new NativeMethods.RECT();
            boxPx.left = (int)Math.Round(topLeftPx.X);
            boxPx.top = (int)Math.Round(topLeftPx.Y);
            boxPx.right = (int)Math.Round(bottomRightPx.X);
            boxPx.bottom = (int)Math.Round(bottomRightPx.Y);
            if (boxPx.right - boxPx.left < 8 || boxPx.bottom - boxPx.top < 8)
            {
                return false;
            }

            IntPtr thumbId = IntPtr.Zero;
            int hr;
            try
            {
                hr = NativeMethods.DwmRegisterThumbnail(previewHwnd, targetHwnd, out thumbId);
            }
            catch
            {
                return false;
            }

            if (hr != 0 || thumbId == IntPtr.Zero)
            {
                return false;
            }

            bool kept = false;
            try
            {
                NativeMethods.PSIZE srcSize;
                if (NativeMethods.DwmQueryThumbnailSourceSize(thumbId, out srcSize) != 0)
                {
                    return false;
                }

                // Fall back to clean icon placeholder if the window is minimized with a tiny/unavailable surface
                bool isMinimized = item.Entry.IsMinimized || NativeMethods.IsIconic(targetHwnd);
                if (srcSize.x < 48 || srcSize.y < 48)
                {
                    return false;
                }
                if (isMinimized && (srcSize.x < 120 || srcSize.y < 80))
                {
                    return false;
                }

                NativeMethods.RECT destRect = ComputeThumbnailDestRect(boxPx, srcSize.x, srcSize.y);
                if (destRect.right <= destRect.left || destRect.bottom <= destRect.top)
                {
                    return false;
                }

                NativeMethods.DWM_THUMBNAIL_PROPERTIES props = new NativeMethods.DWM_THUMBNAIL_PROPERTIES();
                props.dwFlags = NativeMethods.DWM_TNP_RECTDESTINATION
                    | NativeMethods.DWM_TNP_VISIBLE
                    | NativeMethods.DWM_TNP_OPACITY
                    | NativeMethods.DWM_TNP_SOURCECLIENTAREAONLY;
                props.rcDestination = destRect;
                props.opacity = 255;
                props.fVisible = true;
                props.fSourceClientAreaOnly = false;

                if (NativeMethods.DwmUpdateThumbnailProperties(thumbId, ref props) != 0)
                {
                    return false;
                }

                _activeThumbs.Add(thumbId);
                kept = true;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (!kept && thumbId != IntPtr.Zero)
                {
                    try { NativeMethods.DwmUnregisterThumbnail(thumbId); } catch { }
                }
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            IsPointerInside = false;
            UnregisterAllThumbnails();
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            _isClosed = true;
            IsPointerInside = false;
            UnregisterAllThumbnails();
            if (_hwndSource != null)
            {
                try { _hwndSource.RemoveHook(WndProcHook); } catch { }
                _hwndSource = null;
            }
            base.OnClosed(e);
        }
    }
}
