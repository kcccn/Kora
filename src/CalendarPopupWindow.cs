using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Kora
{
    /// <summary>
    /// Authentic macOS Sequoia dark glass month calendar popover anchored below the
    /// Menu Bar clock on any display. Dismisses cleanly on Deactivated or Esc.
    /// </summary>
    internal class CalendarPopupWindow : ReusableWindow
    {
        private static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        private static readonly FontFamily MainFont = new FontFamily("Segoe UI, Microsoft YaHei UI");

        private static readonly string[] WeekdaysZh = new string[] { "一", "二", "三", "四", "五", "六", "日" };
        private static readonly string[] WeekdaysEn = new string[] { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };

        private static readonly SolidColorBrush BrushCardBg = CreateFrozenBrush(0xFF, 0x20, 0x20, 0x22);
        private static readonly Brush BrushCardBorder = CreateFrozenVerticalGradient(
            Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF),
            Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush BrushHairline = CreateFrozenBrush(0x1A, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushTextPrimary = CreateFrozenBrush(0xFF, 0xF5, 0xF5, 0xF7);
        private static readonly SolidColorBrush BrushTextSecondary = CreateFrozenBrush(0xFF, 0x98, 0x98, 0x9D);
        private static readonly SolidColorBrush BrushWeekdayLabel = CreateFrozenBrush(0xFF, 0x8E, 0x8E, 0x93);
        private static readonly SolidColorBrush BrushWeekdayWeekend = CreateFrozenBrush(0xFF, 0x6E, 0x6E, 0x73);

        private static readonly SolidColorBrush BrushDayInMonth = CreateFrozenBrush(0xF0, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushDayWeekend = CreateFrozenBrush(0xB0, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushDayOutOfMonth = CreateFrozenBrush(0x48, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushDayHover = CreateFrozenBrush(0x1A, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushTodayCircle = CreateFrozenBrush(0xFF, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushTodayCircleHover = CreateFrozenBrush(0xFF, 0x24, 0x93, 0xFF);
        private static readonly SolidColorBrush BrushWhite = CreateFrozenBrush(0xFF, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushNavGlyph = CreateFrozenBrush(0xB8, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushNavHover = CreateFrozenBrush(0x1E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushNavPressed = CreateFrozenBrush(0x2E, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushTodayPillQuietBg = CreateFrozenBrush(0x12, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTodayPillQuietBorder = CreateFrozenBrush(0x16, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTodayPillQuietFg = CreateFrozenBrush(0xA6, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTodayPillActiveBg = CreateFrozenBrush(0x26, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushTodayPillActiveHover = CreateFrozenBrush(0x3C, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushTodayPillActiveBorder = CreateFrozenBrush(0x4A, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushTodayPillActiveFg = CreateFrozenBrush(0xFF, 0x64, 0xB5, 0xFF);

        private static readonly SolidColorBrush BrushLinkQuiet = CreateFrozenBrush(0xFF, 0x5A, 0xC8, 0xFA);
        private static readonly SolidColorBrush BrushLinkHover = CreateFrozenBrush(0xFF, 0x7A, 0xD4, 0xFF);

        private static readonly DropShadowEffect CardShadow = CreateFrozenShadow();

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush CreateFrozenVerticalGradient(Color top, Color bottom)
        {
            LinearGradientBrush lgb = new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0, 1));
            lgb.Freeze();
            return lgb;
        }

        private static DropShadowEffect CreateFrozenShadow()
        {
            DropShadowEffect shadow = new DropShadowEffect
            {
                BlurRadius = 18,
                ShadowDepth = 5,
                Direction = 270,
                Opacity = 0.46,
                Color = Colors.Black
            };
            shadow.Freeze();
            return shadow;
        }

        private sealed class DayCellVisual
        {
            public Border Outer;
            public Border Circle;
            public TextBlock Label;
            public DateTime Date;
            public bool IsToday;
            public bool IsCurrentMonth;
        }

        private TextBlock _monthTitleText;
        private Border _prevBtn;
        private TextBlock _prevGlyph;
        private Border _todayBtn;
        private TextBlock _todayBtnLabel;
        private Border _nextBtn;
        private TextBlock _nextGlyph;
        private readonly TextBlock[] _weekdayLabels = new TextBlock[7];
        private readonly DayCellVisual[] _dayCells = new DayCellVisual[42];
        private TextBlock _footerDateText;
        private Border _dateSettingsBtn;
        private TextBlock _dateSettingsLabel;

        private int _displayYear;
        private int _displayMonth;
        private bool _isViewingCurrentMonth = true;
        private bool _hasAnchor;
        private double _lastAnchorX;
        private NativeMethods.DisplayMonitorInfo _lastMonitor;
        private HwndSource _hwndSource;
        private volatile bool _isClosed;

        public CalendarPopupWindow()
        {
            DateTime today = DateTime.Today;
            _displayYear = today.Year;
            _displayMonth = today.Month;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = MainFont;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            BuildUI();
            RenderMonth();

            Deactivated += delegate
            {
                if (IsVisible) Hide();
            };

            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Hide();
                    e.Handled = true;
                }
                else if (e.Key == Key.PageUp)
                {
                    NavigateMonth(-1);
                    e.Handled = true;
                }
                else if (e.Key == Key.PageDown)
                {
                    NavigateMonth(1);
                    e.Handled = true;
                }
                else if (e.Key == Key.Home)
                {
                    JumpToToday();
                    e.Handled = true;
                }
            };

            SizeChanged += delegate
            {
                if (IsVisible && _hasAnchor) PositionToAnchor();
            };
        }

        /// <summary>
        /// Pure 6x7 calendar grid builder returning 42 DateTime cells starting on firstDayOfWeek.
        /// </summary>
        internal static DateTime[] BuildMonthGrid(int year, int month, DayOfWeek firstDayOfWeek)
        {
            DateTime firstOfMonth = new DateTime(year, month, 1);
            int offset = ((int)firstOfMonth.DayOfWeek - (int)firstDayOfWeek + 7) % 7;
            DateTime startDate = firstOfMonth.AddDays(-offset);

            DateTime[] cells = new DateTime[42];
            for (int i = 0; i < 42; i++)
            {
                cells[i] = startDate.AddDays(i);
            }
            return cells;
        }

        internal static string FormatMonthYearHeader(int year, int month, bool isEnglish)
        {
            if (isEnglish)
            {
                return new DateTime(year, month, 1).ToString("MMMM yyyy", CultureInfo.GetCultureInfo("en-US"));
            }
            return year.ToString(CultureInfo.InvariantCulture) + "年" + month.ToString(CultureInfo.InvariantCulture) + "月";
        }

        internal static string FormatFooterDate(DateTime date, bool isEnglish)
        {
            if (isEnglish)
            {
                return date.ToString("dddd, MMM d", CultureInfo.GetCultureInfo("en-US"));
            }
            return date.ToString("M月d日 dddd", CultureInfo.GetCultureInfo("zh-CN"));
        }

        internal static Point ComputeAnchoredPosition(double anchorCenterX, NativeMethods.DisplayMonitorInfo monitor, double winW, double winH)
        {
            double monLeft = monitor.LeftDip;
            double monTop = monitor.TopDip;
            double monW = monitor.WidthDip > 100.0 ? monitor.WidthDip : SystemParameters.PrimaryScreenWidth;
            double monH = monitor.HeightDip > 100.0 ? monitor.HeightDip : SystemParameters.PrimaryScreenHeight;

            double effectiveW = winW > 0.0 ? winW : 296.0;
            const double padX = 2.0;
            double minX = monLeft + padX;
            double maxX = monLeft + monW - effectiveW - padX;
            if (maxX < minX) maxX = monLeft;

            double x = anchorCenterX - effectiveW / 2.0;
            if (x < minX) x = minX;
            if (x > maxX) x = maxX;

            double y = monTop + 34.0;
            if (winH > 0.0 && y + winH > monTop + monH - 8.0)
            {
                y = Math.Max(monTop + 32.0, monTop + monH - winH - 8.0);
            }
            return new Point(x, y);
        }

        public void ShowAnchored(double anchorCenterX, NativeMethods.DisplayMonitorInfo monitor)
        {
            if (monitor.WidthDip <= 100.0 || monitor.HeightDip <= 100.0)
            {
                monitor = NativeMethods.GetPrimaryMonitor();
            }

            DateTime today = DateTime.Today;
            _displayYear = today.Year;
            _displayMonth = today.Month;
            _lastAnchorX = anchorCenterX;
            _lastMonitor = monitor;
            _hasAnchor = true;

            ResetInteractiveVisuals();
            RenderMonth();

            Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            PositionToAnchor();
            Show();
            Activate();
            UpdateLayout();
            PositionToAnchor();
        }

        public void ReloadLanguage()
        {
            RenderMonth();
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

        protected override void OnClosed(EventArgs e)
        {
            _isClosed = true;
            if (_hwndSource != null)
            {
                try { _hwndSource.RemoveHook(WndProcHook); } catch { }
                _hwndSource = null;
            }
            base.OnClosed(e);
        }

        private void PositionToAnchor()
        {
            if (_isClosed || !_hasAnchor) return;

            double w = ActualWidth > 0.0 ? ActualWidth : (DesiredSize.Width > 0.0 ? DesiredSize.Width : 296.0);
            double h = ActualHeight > 0.0 ? ActualHeight : DesiredSize.Height;
            Point pos = ComputeAnchoredPosition(_lastAnchorX, _lastMonitor, w, h);

            NativeMethods.DisplayMonitorInfo mon = _lastMonitor;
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
                    int targetPxH = (int)Math.Round((h > 0.0 ? h : 330.0) * monScaleY);
                    int targetPxLeft = mon.BoundsPx.left + (int)Math.Round((pos.X - mon.LeftDip) * monScaleX);
                    int targetPxTop = mon.BoundsPx.top + (int)Math.Round((pos.Y - mon.TopDip) * monScaleY);

                    int padPxX = (int)Math.Round(2.0 * monScaleX);
                    int minPxLeft = mon.BoundsPx.left + padPxX;
                    int maxPxLeft = Math.Max(minPxLeft, mon.BoundsPx.right - targetPxW - padPxX);
                    if (targetPxLeft < minPxLeft) targetPxLeft = minPxLeft;
                    if (targetPxLeft > maxPxLeft) targetPxLeft = maxPxLeft;

                    int minPxTop = mon.BoundsPx.top + (int)Math.Round(32.0 * monScaleY);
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

        private void BuildUI()
        {
            Border card = new Border
            {
                Width = 276,
                CornerRadius = new CornerRadius(14),
                Background = BrushCardBg,
                BorderBrush = BrushCardBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(14, 13, 14, 11),
                Margin = new Thickness(10, 6, 10, 14),
                SnapsToDevicePixels = true,
                Effect = CardShadow
            };

            StackPanel root = new StackPanel();

            // 1. Header: Bold Month & Year + quiet navigation controls (<, Today, >)
            Grid header = new Grid
            {
                Margin = new Thickness(2, 0, 0, 10)
            };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _monthTitleText = new TextBlock
            {
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushTextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_monthTitleText, 0);
            header.Children.Add(_monthTitleText);

            StackPanel navRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _prevBtn = BuildNavIconButton("\uE76B", out _prevGlyph, delegate { NavigateMonth(-1); });
            _todayBtn = BuildTodayPillButton();
            _nextBtn = BuildNavIconButton("\uE76C", out _nextGlyph, delegate { NavigateMonth(1); });

            navRow.Children.Add(_prevBtn);
            navRow.Children.Add(_todayBtn);
            navRow.Children.Add(_nextBtn);

            Grid.SetColumn(navRow, 1);
            header.Children.Add(navRow);
            root.Children.Add(header);

            // 2. Weekday Headers (7 columns)
            UniformGrid weekdayGrid = new UniformGrid
            {
                Columns = 7,
                Rows = 1,
                Margin = new Thickness(0, 0, 0, 4)
            };
            for (int i = 0; i < 7; i++)
            {
                TextBlock wd = new TextBlock
                {
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    Foreground = BrushWeekdayLabel,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center,
                    Height = 18
                };
                _weekdayLabels[i] = wd;
                weekdayGrid.Children.Add(wd);
            }
            root.Children.Add(weekdayGrid);

            // 3. 6x7 Day Grid (32x30 cells with centered 26x26 Today circle)
            UniformGrid daysGrid = new UniformGrid
            {
                Columns = 7,
                Rows = 6,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            daysGrid.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                e.Handled = true;
                if (e.Delta > 0) NavigateMonth(-1);
                else if (e.Delta < 0) NavigateMonth(1);
            };

            for (int i = 0; i < 42; i++)
            {
                DayCellVisual cell = CreateDayCell();
                _dayCells[i] = cell;
                daysGrid.Children.Add(cell.Outer);
            }
            root.Children.Add(daysGrid);

            // 4. Quiet Footer Hairline
            root.Children.Add(new Border
            {
                Height = 1,
                Background = BrushHairline,
                Margin = new Thickness(0, 8, 0, 8)
            });

            // 5. Footer: Current full date on left + quiet Date & Time settings link on right
            Grid footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _footerDateText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 8, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(_footerDateText, 0);
            footer.Children.Add(_footerDateText);

            _dateSettingsBtn = BuildDateSettingsLink();
            Grid.SetColumn(_dateSettingsBtn, 1);
            footer.Children.Add(_dateSettingsBtn);

            root.Children.Add(footer);

            card.Child = root;
            Content = card;
        }

        private Border BuildNavIconButton(string glyph, out TextBlock glyphTb, Action onClick)
        {
            TextBlock tb = new TextBlock
            {
                Text = glyph,
                FontFamily = IconFont,
                FontSize = 10,
                Foreground = BrushNavGlyph,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            glyphTb = tb;

            Border btn = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(6),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                SnapsToDevicePixels = true,
                Child = tb
            };

            bool pressed = false;
            btn.MouseEnter += delegate
            {
                btn.Background = BrushNavHover;
                tb.Foreground = BrushWhite;
            };
            btn.MouseLeave += delegate
            {
                pressed = false;
                btn.Background = Brushes.Transparent;
                tb.Foreground = BrushNavGlyph;
            };
            btn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                btn.Background = BrushNavPressed;
            };
            btn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    btn.Background = btn.IsMouseOver ? BrushNavHover : Brushes.Transparent;
                    onClick();
                }
            };
            return btn;
        }

        private Border BuildTodayPillButton()
        {
            _todayBtnLabel = new TextBlock
            {
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = BrushTodayPillQuietFg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border btn = new Border
            {
                Height = 22,
                MinWidth = 26,
                Padding = new Thickness(7, 0, 7, 0),
                Margin = new Thickness(3, 0, 3, 0),
                CornerRadius = new CornerRadius(6),
                Background = BrushTodayPillQuietBg,
                BorderBrush = BrushTodayPillQuietBorder,
                BorderThickness = new Thickness(0.75),
                Cursor = Cursors.Hand,
                SnapsToDevicePixels = true,
                Child = _todayBtnLabel
            };

            bool pressed = false;
            btn.MouseEnter += delegate
            {
                btn.Background = _isViewingCurrentMonth ? BrushNavHover : BrushTodayPillActiveHover;
                _todayBtnLabel.Foreground = BrushWhite;
            };
            btn.MouseLeave += delegate
            {
                pressed = false;
                ApplyTodayPillVisual();
            };
            btn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                btn.Background = BrushNavPressed;
            };
            btn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    JumpToToday();
                }
            };
            return btn;
        }

        private DayCellVisual CreateDayCell()
        {
            TextBlock label = new TextBlock
            {
                FontSize = 12,
                Foreground = BrushDayInMonth,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center
            };

            Border circle = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true,
                Child = label
            };

            Border outer = new Border
            {
                Width = 32,
                Height = 30,
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true,
                Child = circle
            };

            DayCellVisual cell = new DayCellVisual
            {
                Outer = outer,
                Circle = circle,
                Label = label
            };

            bool pressed = false;
            outer.MouseEnter += delegate
            {
                cell.Circle.Background = cell.IsToday ? BrushTodayCircleHover : BrushDayHover;
            };
            outer.MouseLeave += delegate
            {
                pressed = false;
                cell.Circle.Background = cell.IsToday ? BrushTodayCircle : Brushes.Transparent;
            };
            outer.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (!cell.IsCurrentMonth)
                {
                    e.Handled = true;
                    pressed = true;
                }
            };
            outer.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    if (!cell.IsCurrentMonth)
                    {
                        _displayYear = cell.Date.Year;
                        _displayMonth = cell.Date.Month;
                        RenderMonth();
                    }
                }
            };

            return cell;
        }

        private Border BuildDateSettingsLink()
        {
            _dateSettingsLabel = new TextBlock
            {
                FontSize = 11.5,
                Foreground = BrushLinkQuiet,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border btn = new Border
            {
                Padding = new Thickness(6, 3, 6, 3),
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                SnapsToDevicePixels = true,
                Child = _dateSettingsLabel
            };

            bool pressed = false;
            btn.MouseEnter += delegate
            {
                btn.Background = BrushNavHover;
                _dateSettingsLabel.Foreground = BrushLinkHover;
            };
            btn.MouseLeave += delegate
            {
                pressed = false;
                btn.Background = Brushes.Transparent;
                _dateSettingsLabel.Foreground = BrushLinkQuiet;
            };
            btn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                btn.Background = BrushNavPressed;
            };
            btn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    btn.Background = Brushes.Transparent;
                    _dateSettingsLabel.Foreground = BrushLinkQuiet;
                    Hide();
                    SystemControls.OpenSettingsUri("ms-settings:dateandtime");
                }
            };

            return btn;
        }

        private void ResetInteractiveVisuals()
        {
            if (_prevBtn != null) _prevBtn.Background = Brushes.Transparent;
            if (_prevGlyph != null) _prevGlyph.Foreground = BrushNavGlyph;
            if (_nextBtn != null) _nextBtn.Background = Brushes.Transparent;
            if (_nextGlyph != null) _nextGlyph.Foreground = BrushNavGlyph;
            if (_dateSettingsBtn != null) _dateSettingsBtn.Background = Brushes.Transparent;
            if (_dateSettingsLabel != null) _dateSettingsLabel.Foreground = BrushLinkQuiet;
        }

        private void ApplyTodayPillVisual()
        {
            if (_todayBtn == null || _todayBtnLabel == null) return;
            if (_isViewingCurrentMonth)
            {
                _todayBtn.Background = BrushTodayPillQuietBg;
                _todayBtn.BorderBrush = BrushTodayPillQuietBorder;
                _todayBtnLabel.Foreground = BrushTodayPillQuietFg;
            }
            else
            {
                _todayBtn.Background = BrushTodayPillActiveBg;
                _todayBtn.BorderBrush = BrushTodayPillActiveBorder;
                _todayBtnLabel.Foreground = BrushTodayPillActiveFg;
            }
        }

        private void NavigateMonth(int deltaMonths)
        {
            int totalMonths = (_displayYear * 12) + (_displayMonth - 1) + deltaMonths;
            int minTotal = 1900 * 12;
            int maxTotal = (9998 * 12) + 11;
            if (totalMonths < minTotal) totalMonths = minTotal;
            if (totalMonths > maxTotal) totalMonths = maxTotal;

            _displayYear = totalMonths / 12;
            _displayMonth = (totalMonths % 12) + 1;
            RenderMonth();
        }

        private void JumpToToday()
        {
            DateTime today = DateTime.Today;
            _displayYear = today.Year;
            _displayMonth = today.Month;
            RenderMonth();
        }

        private void RenderMonth()
        {
            bool isEn = Strings.IsEnglish;
            DateTime today = DateTime.Today;
            _isViewingCurrentMonth = (_displayYear == today.Year && _displayMonth == today.Month);

            // Header text & chrome
            if (_monthTitleText != null)
            {
                _monthTitleText.Text = FormatMonthYearHeader(_displayYear, _displayMonth, isEn);
            }
            if (_prevBtn != null) _prevBtn.ToolTip = Strings.T("上个月", "Previous Month");
            if (_nextBtn != null) _nextBtn.ToolTip = Strings.T("下个月", "Next Month");
            if (_todayBtnLabel != null) _todayBtnLabel.Text = Strings.T("今", "Today");
            if (_todayBtn != null) _todayBtn.ToolTip = Strings.T("回到今天", "Jump to Today");
            ApplyTodayPillVisual();

            // Weekday headers
            string[] headers = isEn ? WeekdaysEn : WeekdaysZh;
            for (int i = 0; i < 7; i++)
            {
                TextBlock wd = _weekdayLabels[i];
                if (wd == null) continue;
                wd.Text = headers[i];
                bool isWeekendCol = isEn ? (i == 0 || i == 6) : (i == 5 || i == 6);
                wd.Foreground = isWeekendCol ? BrushWeekdayWeekend : BrushWeekdayLabel;
            }

            // 6x7 day cells
            DayOfWeek firstDay = isEn ? DayOfWeek.Sunday : DayOfWeek.Monday;
            DateTime[] gridDates = BuildMonthGrid(_displayYear, _displayMonth, firstDay);

            for (int i = 0; i < 42; i++)
            {
                DayCellVisual cell = _dayCells[i];
                if (cell == null) continue;

                DateTime dt = gridDates[i];
                bool inMonth = (dt.Year == _displayYear && dt.Month == _displayMonth);
                bool isToday = (dt.Year == today.Year && dt.Month == today.Month && dt.Day == today.Day);
                bool isWeekend = (dt.DayOfWeek == DayOfWeek.Saturday || dt.DayOfWeek == DayOfWeek.Sunday);

                cell.Date = dt;
                cell.IsCurrentMonth = inMonth;
                cell.IsToday = isToday;
                cell.Label.Text = dt.Day.ToString(CultureInfo.InvariantCulture);

                if (isToday)
                {
                    cell.Circle.Background = BrushTodayCircle;
                    cell.Label.Foreground = BrushWhite;
                    cell.Label.FontWeight = FontWeights.SemiBold;
                    cell.Outer.Cursor = Cursors.Arrow;
                }
                else if (!inMonth)
                {
                    cell.Circle.Background = Brushes.Transparent;
                    cell.Label.Foreground = BrushDayOutOfMonth;
                    cell.Label.FontWeight = FontWeights.Normal;
                    cell.Outer.Cursor = Cursors.Hand;
                }
                else if (isWeekend)
                {
                    cell.Circle.Background = Brushes.Transparent;
                    cell.Label.Foreground = BrushDayWeekend;
                    cell.Label.FontWeight = FontWeights.Normal;
                    cell.Outer.Cursor = Cursors.Arrow;
                }
                else
                {
                    cell.Circle.Background = Brushes.Transparent;
                    cell.Label.Foreground = BrushDayInMonth;
                    cell.Label.FontWeight = FontWeights.Normal;
                    cell.Outer.Cursor = Cursors.Arrow;
                }
            }

            // Footer
            if (_footerDateText != null)
            {
                _footerDateText.Text = FormatFooterDate(today, isEn);
            }
            if (_dateSettingsLabel != null)
            {
                _dateSettingsLabel.Text = Strings.T("日期与时间…", "Date & Time…");
            }
            if (_dateSettingsBtn != null)
            {
                _dateSettingsBtn.ToolTip = Strings.T("打开 Windows 日期与时间设置", "Open Windows Date & Time Settings");
            }
        }
    }
}
