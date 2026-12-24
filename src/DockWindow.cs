using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
            public double CurrentScale = 1.0;
            public double TargetScale = 1.0;
        }

        private readonly List<DockSlot> _slots = new List<DockSlot>();
        private readonly Action _openSpotlight;
        private readonly Action _toggleMenuBar;
        private readonly Action _exitApp;

        private Border _dockPill;
        private StackPanel _iconRow;
        private Border _tooltipPill;
        private TextBlock _tooltipText;
        private DispatcherTimer _animTimer;
        private DispatcherTimer _runningTimer;
        private DispatcherTimer _autoHideTimer;
        private bool _smartAutoHide = true;
        private bool _isPointerInside;
        private bool _dockPeeking;
        private DateTime _lastMouseLeaveUtc = DateTime.MinValue;
        private double _baseTop;
        private double _currentOffsetY;
        private double _targetOffsetY;
        private readonly IntPtr _selfPid;
        private int _refreshingDots;

        private const double BaseIconSize = 46.0;
        private const double MaxScale = 1.56;
        private const double SpreadRadius = 110.0;
        private const double HideOffsetY = 92.0;

        public DockWindow(Action openSpotlight, Action toggleMenuBar, Action exitApp)
        {
            _openSpotlight = openSpotlight;
            _toggleMenuBar = toggleMenuBar;
            _exitApp = exitApp;
            _selfPid = (IntPtr)Process.GetCurrentProcess().Id;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = Math.Min(SystemParameters.PrimaryScreenWidth - 40, 1080);
            Height = 132;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");

            BuildUI();
            PositionBottomCenter();

            SourceInitialized += delegate
            {
                NativeMethods.ApplyGlassEffect(
                    this,
                    NativeMethods.AccentState.ACCENT_DISABLED,
                    0,
                    false,
                    true);
            };

            _animTimer = new DispatcherTimer();
            _animTimer.Interval = TimeSpan.FromMilliseconds(16); // ~60fps smooth spring, auto-stops when settled
            _animTimer.Tick += delegate { AnimateMagnification(); };

            _runningTimer = new DispatcherTimer();
            _runningTimer.Interval = TimeSpan.FromSeconds(2);
            _runningTimer.Tick += delegate { RefreshRunningDots(); };
            _runningTimer.Start();
            RefreshRunningDots();

            _autoHideTimer = new DispatcherTimer();
            _autoHideTimer.Interval = TimeSpan.FromMilliseconds(50);
            _autoHideTimer.Tick += delegate { UpdateSmartAutoHide(); };
            _autoHideTimer.Start();

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke((Action)delegate
            {
                Width = Math.Min(SystemParameters.PrimaryScreenWidth - 40, 1080);
                PositionBottomCenter();
            });
        }

        private void EnsureAnimating()
        {
            if (_animTimer != null && !_animTimer.IsEnabled)
            {
                _animTimer.Start();
            }
        }

        private void SetTargetOffsetY(double target)
        {
            if (Math.Abs(_targetOffsetY - target) > 0.01)
            {
                _targetOffsetY = target;
                EnsureAnimating();
            }
        }

        private void PositionBottomCenter()
        {
            Left = (SystemParameters.PrimaryScreenWidth - Width) / 2.0;
            // Float gently above the bottom edge of the screen
            _baseTop = SystemParameters.PrimaryScreenHeight - Height - 10;
            Top = _baseTop + _currentOffsetY;
        }

        private void UpdateSmartAutoHide()
        {
            if (!IsVisible || _dockPill.ActualWidth <= 0 || _dockPill.ActualHeight <= 0) return;
            if (!_smartAutoHide)
            {
                SetTargetOffsetY(0);
                return;
            }

            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt)) return;

            int screenW = NativeMethods.GetSystemMetrics(0); // SM_CXSCREEN
            int screenH = NativeMethods.GetSystemMetrics(1); // SM_CYSCREEN
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src == null || src.CompositionTarget == null) return;
            Matrix scale = src.CompositionTarget.TransformToDevice;
            double dpiY = scale.M22;
            System.Windows.Point origin = _dockPill.TranslatePoint(new System.Windows.Point(), this);
            // Use the resting position so sliding off screen cannot clear the overlap.
            double x = Left + origin.X;
            double y = _baseTop + origin.Y;
            NativeMethods.RECT dock = new NativeMethods.RECT
            {
                left = (int)Math.Floor(x * scale.M11),
                top = (int)Math.Floor(y * dpiY),
                right = (int)Math.Ceiling((x + _dockPill.ActualWidth) * scale.M11),
                bottom = (int)Math.Ceiling((y + _dockPill.ActualHeight) * dpiY)
            };
            bool overlap = NativeMethods.IsForegroundOverlappingDock(dock, _selfPid);

            if (!overlap)
            {
                _dockPeeking = false;
                SetTargetOffsetY(0);
                return;
            }

            bool cursorOnPrimary = pt.X >= 0 && pt.X < screenW && pt.Y >= 0 && pt.Y < screenH;
            int hotEdgePx = Math.Max(4, (int)Math.Round(6 * dpiY));
            if (cursorOnPrimary && pt.Y >= screenH - hotEdgePx)
            {
                _dockPeeking = true;
                _lastMouseLeaveUtc = DateTime.UtcNow;
                SetTargetOffsetY(0);
                return;
            }

            if (_dockPeeking)
            {
                int keepOpenTopPx = (int)Math.Round((_baseTop + Height - 105) * dpiY);
                if (cursorOnPrimary && (_isPointerInside || pt.Y >= keepOpenTopPx))
                {
                    _lastMouseLeaveUtc = DateTime.UtcNow;
                    SetTargetOffsetY(0);
                }
                else if ((DateTime.UtcNow - _lastMouseLeaveUtc).TotalMilliseconds > 450)
                {
                    _dockPeeking = false;
                    _tooltipPill.Visibility = Visibility.Collapsed;
                    SetTargetOffsetY(HideOffsetY);
                }
            }
            else
            {
                SetTargetOffsetY(HideOffsetY);
            }
        }

        private void BuildUI()
        {
            Grid root = new Grid();
            root.VerticalAlignment = VerticalAlignment.Bottom;

            // Floating tooltip above hovered icon
            _tooltipText = new TextBlock
            {
                Text = "",
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.Medium
            };
            _tooltipPill = new Border
            {
                Child = _tooltipText,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD8, 0x1A, 0x1D, 0x26)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x36, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };

            // Frosted Dock Pill
            _iconRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            List<AppEntry> items = AppIndexer.GetDefaultDockItems(_openSpotlight);
            for (int i = 0; i < items.Count; i++)
            {
                AppEntry entry = items[i];
                // Subtle vertical separator before Settings/Trash
                if (entry.Name == "系统设置" || entry.ProcessName == "__trash__")
                {
                    if (entry.Name == "系统设置")
                    {
                        Border sep = new Border
                        {
                            Width = 1,
                            Height = 36,
                            Margin = new Thickness(6, 0, 6, 10),
                            Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)),
                            VerticalAlignment = VerticalAlignment.Bottom
                        };
                        _iconRow.Children.Add(sep);
                    }
                }

                DockSlot slot = CreateDockSlot(entry);
                _slots.Add(slot);
                _iconRow.Children.Add(slot.Outer);
            }

            _dockPill = new Border
            {
                Child = _iconRow,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Padding = new Thickness(12, 8, 12, 6),
                Margin = new Thickness(0, 0, 0, 4),
                CornerRadius = new CornerRadius(22),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xB8, 0x16, 0x19, 0x22)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x45, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1)
            };

            _dockPill.MouseMove += OnDockMouseMove;
            _dockPill.MouseEnter += delegate { _isPointerInside = true; };
            _dockPill.MouseLeave += delegate
            {
                _isPointerInside = false;
                _lastMouseLeaveUtc = DateTime.UtcNow;
                _tooltipPill.Visibility = Visibility.Collapsed;
                for (int i = 0; i < _slots.Count; i++) _slots[i].TargetScale = 1.0;
                EnsureAnimating();
            };

            Canvas overlay = new Canvas();
            overlay.IsHitTestVisible = false;
            overlay.Children.Add(_tooltipPill);

            root.Children.Add(_dockPill);
            root.Children.Add(overlay);
            Content = root;
        }

        private DockSlot CreateDockSlot(AppEntry entry)
        {
            DockSlot slot = new DockSlot();
            slot.Entry = entry;

            StackPanel stack = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            Border iconBox = new Border
            {
                Width = BaseIconSize,
                Height = BaseIconSize,
                CornerRadius = new CornerRadius(12),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            if (entry.Icon != null)
            {
                iconBox.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
                iconBox.Child = new Image
                {
                    Source = entry.Icon,
                    Width = BaseIconSize - 8,
                    Height = BaseIconSize - 8,
                    Stretch = Stretch.Uniform,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(iconBox.Child, BitmapScalingMode.HighQuality);
            }
            else
            {
                System.Windows.Media.Color bg = (System.Windows.Media.Color)ColorConverter.ConvertFromString(entry.AccentHex ?? "#3B82F6");
                iconBox.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xE0, bg.R, bg.G, bg.B));
                iconBox.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF));
                iconBox.BorderThickness = new Thickness(1);
                iconBox.Child = new TextBlock
                {
                    Text = entry.Glyph ?? "\uE737",
                    FontFamily = new FontFamily("Segoe MDL2 Assets"),
                    FontSize = 22,
                    Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
            }

            Ellipse dot = new Ellipse
            {
                Width = 4.5,
                Height = 4.5,
                Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xEE, 0xFF, 0xFF, 0xFF)),
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Hidden
            };

            stack.Children.Add(iconBox);
            stack.Children.Add(dot);

            Border outer = new Border
            {
                Child = stack,
                Padding = new Thickness(5, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = Brushes.Transparent
            };

            outer.MouseLeftButtonUp += delegate { AppIndexer.Launch(entry, true); };
            outer.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                ShowSlotContextMenu(outer, entry);
            };

            slot.Outer = outer;
            slot.IconBox = iconBox;
            slot.Dot = dot;
            return slot;
        }

        private void ShowSlotContextMenu(UIElement target, AppEntry entry)
        {
            ContextMenu menu = new ContextMenu();
            MenuItem open = new MenuItem { Header = "打开 " + entry.Name };
            open.Click += delegate { AppIndexer.Launch(entry, true); };
            menu.Items.Add(open);

            if (!string.IsNullOrEmpty(entry.Path) && System.IO.File.Exists(entry.Path))
            {
                MenuItem newWin = new MenuItem { Header = "新开窗口" };
                newWin.Click += delegate
                {
                    try { Process.Start(entry.Path); } catch { }
                };
                menu.Items.Add(newWin);

                MenuItem showFolder = new MenuItem { Header = "在资源管理器中显示" };
                showFolder.Click += delegate
                {
                    try { Process.Start("explorer.exe", "/select,\"" + entry.Path + "\""); } catch { }
                };
                menu.Items.Add(showFolder);
            }

            menu.Items.Add(new Separator());
            MenuItem autoHideItem = new MenuItem
            {
                Header = _smartAutoHide ? "✓ 智能自动隐藏 Dock" : "智能自动隐藏 Dock"
            };
            autoHideItem.Click += delegate
            {
                _smartAutoHide = !_smartAutoHide;
                if (!_smartAutoHide) SetTargetOffsetY(0);
            };
            menu.Items.Add(autoHideItem);

            MenuItem toggleTop = new MenuItem { Header = "显示 / 隐藏顶部菜单栏" };
            toggleTop.Click += delegate { _toggleMenuBar(); };
            menu.Items.Add(toggleTop);

            MenuItem quit = new MenuItem { Header = "退出 Kora" };
            quit.Click += delegate { _exitApp(); };
            menu.Items.Add(quit);

            menu.PlacementTarget = target;
            menu.IsOpen = true;
        }

        private void OnDockMouseMove(object sender, MouseEventArgs e)
        {
            System.Windows.Point mousePos = e.GetPosition(this);
            DockSlot closest = null;
            double minDist = double.MaxValue;

            for (int i = 0; i < _slots.Count; i++)
            {
                DockSlot slot = _slots[i];
                System.Windows.Point center = slot.IconBox.TranslatePoint(
                    new System.Windows.Point(slot.IconBox.Width / 2.0, slot.IconBox.Height / 2.0), this);
                double dx = Math.Abs(mousePos.X - center.X);

                if (dx < minDist)
                {
                    minDist = dx;
                    closest = slot;
                }

                if (dx < SpreadRadius)
                {
                    double t = Math.Cos((dx / SpreadRadius) * (Math.PI / 2.0));
                    slot.TargetScale = 1.0 + (MaxScale - 1.0) * (t * t);
                }
                else
                {
                    slot.TargetScale = 1.0;
                }
            }

            if (closest != null && minDist < 48)
            {
                _tooltipText.Text = closest.Entry.Name;
                _tooltipPill.Visibility = Visibility.Visible;
                _tooltipPill.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                System.Windows.Point topCenter = closest.IconBox.TranslatePoint(
                    new System.Windows.Point(closest.IconBox.ActualWidth / 2.0, 0), this);
                double tx = topCenter.X - (_tooltipPill.DesiredSize.Width / 2.0);
                double ty = Math.Max(2, topCenter.Y - _tooltipPill.DesiredSize.Height - 10);
                Canvas.SetLeft(_tooltipPill, tx);
                Canvas.SetTop(_tooltipPill, ty);
            }
            else
            {
                _tooltipPill.Visibility = Visibility.Collapsed;
            }

            EnsureAnimating();
        }

        private void AnimateMagnification()
        {
            bool anyMoving = false;
            double dy = _targetOffsetY - _currentOffsetY;
            if (Math.Abs(dy) > 0.4)
            {
                _currentOffsetY += dy * 0.24;
                Top = _baseTop + _currentOffsetY;
                anyMoving = true;
            }
            else if (Math.Abs(dy) > 0.01)
            {
                _currentOffsetY = _targetOffsetY;
                Top = _baseTop + _currentOffsetY;
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                DockSlot slot = _slots[i];
                double diff = slot.TargetScale - slot.CurrentScale;
                if (Math.Abs(diff) > 0.004)
                {
                    slot.CurrentScale += diff * 0.28;
                    anyMoving = true;
                }
                else if (Math.Abs(diff) > 0.0001)
                {
                    slot.CurrentScale = slot.TargetScale;
                }
                else
                {
                    continue;
                }

                double size = BaseIconSize * slot.CurrentScale;
                slot.IconBox.Width = size;
                slot.IconBox.Height = size;
                Image img = slot.IconBox.Child as Image;
                if (img != null)
                {
                    img.Width = size - 8;
                    img.Height = size - 8;
                }
                else
                {
                    TextBlock tb = slot.IconBox.Child as TextBlock;
                    if (tb != null) tb.FontSize = 22 * slot.CurrentScale;
                }
            }

            if (!anyMoving && _animTimer != null && _animTimer.IsEnabled)
            {
                _animTimer.Stop();
            }
        }

        private void RefreshRunningDots()
        {
            if (Interlocked.CompareExchange(ref _refreshingDots, 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    HashSet<string> running = NativeMethods.GetRunningProcessNames();
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        for (int i = 0; i < _slots.Count; i++)
                        {
                            DockSlot slot = _slots[i];
                            if (slot.Entry.IsSpecial || slot.Entry.ProcessName == "__trash__")
                            {
                                slot.Dot.Visibility = Visibility.Hidden;
                            }
                            else if (slot.Entry.ProcessName == "explorer")
                            {
                                slot.Dot.Visibility = Visibility.Visible;
                            }
                            else
                            {
                                slot.Dot.Visibility = (!string.IsNullOrEmpty(slot.Entry.ProcessName) && running.Contains(slot.Entry.ProcessName))
                                    ? Visibility.Visible
                                    : Visibility.Hidden;
                            }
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
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            if (_animTimer != null) _animTimer.Stop();
            if (_runningTimer != null) _runningTimer.Stop();
            if (_autoHideTimer != null) _autoHideTimer.Stop();
            base.OnClosed(e);
        }
    }
}
