using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Kora
{
    /// <summary>
    /// Compact, unified dark rounded icon-grid popover for captured system tray icons,
    /// matching Windows 11's clean icon-only overflow style.
    /// </summary>
    internal class TrayPopupWindow : ReusableWindow
    {
        private static readonly SolidColorBrush BrushFooterHover = CreateFrozenBrush(0x2E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFooterGlyphNormal = CreateFrozenBrush(0xB8, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTileHover = CreateFrozenBrush(0x36, 0xFF, 0xFF, 0xFF);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private readonly TrayInterceptor _trayInterceptor;
        private readonly Action _onPeekNative;
        private WrapPanel _iconGrid;
        private TextBlock _emptyText;
        private bool _refreshQueued;

        public TrayPopupWindow(TrayInterceptor trayInterceptor, Action onPeekNative)
        {
            _trayInterceptor = trayInterceptor;
            _onPeekNative = onPeekNative;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");

            BuildUI();

            if (_trayInterceptor != null)
            {
                _trayInterceptor.TrayChanged += OnTrayChanged;
            }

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
            };
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_trayInterceptor != null)
            {
                _trayInterceptor.TrayChanged -= OnTrayChanged;
            }
            base.OnClosed(e);
        }

        private void OnTrayChanged()
        {
            if (_refreshQueued) return;
            _refreshQueued = true;
            try
            {
                Dispatcher.BeginInvoke((Action)delegate
                {
                    _refreshQueued = false;
                    if (IsVisible) PopulateIcons();
                });
            }
            catch
            {
                _refreshQueued = false;
            }
        }

        private void BuildUI()
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xEC, 0x1B, 0x1D, 0x25)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(6),
                Margin = new Thickness(6),
                MinWidth = 108
            };
            card.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 16,
                ShadowDepth = 3,
                Opacity = 0.42,
                Color = Colors.Black
            };

            StackPanel main = new StackPanel();

            _iconGrid = new WrapPanel
            {
                MaxWidth = 5 * 30, // 5 compact macOS-scale icons per row
                HorizontalAlignment = HorizontalAlignment.Center
            };
            main.Children.Add(_iconGrid);

            _emptyText = new TextBlock
            {
                Text = "空",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x78, 0xFF, 0xFF, 0xFF)),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(12, 8, 12, 8),
                Visibility = Visibility.Collapsed
            };
            main.Children.Add(_emptyText);

            // Razor-thin macOS hairline separator
            main.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF)),
                Margin = new Thickness(4, 5, 4, 4)
            });

            // Minimal icon-only footer: ⊞ (native tray fallback)
            Border nativeBtn = MakeFooterIcon("\uE8A7", "原生托盘", delegate
            {
                Hide();
                if (_onPeekNative != null) _onPeekNative();
            });
            nativeBtn.Width = 42;
            nativeBtn.HorizontalAlignment = HorizontalAlignment.Center;
            main.Children.Add(nativeBtn);
            card.Child = main;
            Content = card;
        }

        private Border MakeFooterIcon(string glyph, string tooltip, Action onClick)
        {
            Border b = new Border
            {
                Width = 26,
                Height = 22,
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = tooltip,
                Child = new TextBlock
                {
                    Text = glyph,
                    FontFamily = new FontFamily("Segoe MDL2 Assets"),
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            b.MouseEnter += delegate
            {
                b.Background = BrushFooterHover;
                ((TextBlock)b.Child).Foreground = Brushes.White;
            };
            b.MouseLeave += delegate
            {
                b.Background = Brushes.Transparent;
                ((TextBlock)b.Child).Foreground = BrushFooterGlyphNormal;
            };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private void PopulateIcons()
        {
            _iconGrid.Children.Clear();
            List<TrayIconItem> items = _trayInterceptor != null
                ? _trayInterceptor.GetSnapshot()
                : new List<TrayIconItem>();

            if (items.Count == 0)
            {
                _emptyText.Visibility = Visibility.Visible;
                return;
            }
            _emptyText.Visibility = Visibility.Collapsed;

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
                        FontFamily = new FontFamily("Segoe MDL2 Assets"),
                        FontSize = 12,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }

                Border tile = new Border
                {
                    Width = 28,
                    Height = 28,
                    Margin = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = string.IsNullOrEmpty(item.Tip) ? "托盘图标" : item.Tip,
                    Child = visual
                };
                tile.MouseEnter += delegate { tile.Background = BrushTileHover; };
                tile.MouseLeave += delegate { tile.Background = Brushes.Transparent; };
                tile.MouseLeftButtonUp += delegate
                {
                    Hide();
                    DispatchClick(captured, false);
                };
                tile.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    Hide();
                    DispatchClick(captured, true);
                };

                _iconGrid.Children.Add(tile);
            }
        }

        private void DispatchClick(TrayIconItem item, bool isRightClick)
        {
            DispatcherTimer dt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(55) };
            dt.Tick += delegate
            {
                dt.Stop();
                if (_trayInterceptor != null) _trayInterceptor.SendTrayClick(item, isRightClick);
            };
            dt.Start();
        }

        public void ShowAtTopRight(double rightEdgeAnchor)
        {
            PopulateIcons();
            if (_trayInterceptor != null) _trayInterceptor.RefreshIfEmpty();
            UpdateLayout();
            double w = ActualWidth > 0 ? ActualWidth : 150;
            Left = Math.Max(8, Math.Min(SystemParameters.PrimaryScreenWidth - w - 8, rightEdgeAnchor - w / 2.0));
            Top = 34;
            Show();
            Activate();
        }
    }
}
