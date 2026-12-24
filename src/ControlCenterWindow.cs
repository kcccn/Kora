using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Kora
{
    /// <summary>
    /// Compact macOS Sonoma/Sequoia-inspired Control Center with a custom
    /// full-width capsule volume scrubber (click/drag/wheel, no ugly default WPF Slider).
    /// </summary>
    internal class ControlCenterWindow : ReusableWindow
    {
        private static readonly SolidColorBrush BrushTileNormal = CreateFrozenBrush(0x22, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTileHover = CreateFrozenBrush(0x34, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushMiniHover = CreateFrozenBrush(0x88, 0x25, 0x63, 0xEB);
        private static readonly SolidColorBrush BrushVolGlyphDark = CreateFrozenBrush(0xFF, 0x1B, 0x1D, 0x25);
        private static readonly SolidColorBrush BrushVolGlyphLight = CreateFrozenBrush(0xCC, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushWifiConnected = CreateFrozenBrush(0xFF, 0x25, 0x63, 0xEB);
        private static readonly SolidColorBrush BrushWifiDisconnected = CreateFrozenBrush(0xFF, 0x47, 0x55, 0x69);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private readonly SystemMonitor _monitor;
        private readonly Action _openSpotlight;
        private readonly Action _toggleDock;
        private readonly Action _toggleNativeTaskbar;
        private readonly Action _onVolumeChanged;

        private TextBlock _wifiTitle;
        private TextBlock _wifiSub;
        private Border _wifiIconBg;
        private TextBlock _wifiGlyph;
        private TextBlock _cpuVal;
        private TextBlock _ramVal;

        // Custom macOS capsule volume bar
        private Border _volTrack;
        private Border _volFill;
        private TextBlock _volGlyph;
        private TextBlock _volPctText;
        private bool _draggingVol;
        private int _currentVolPct = 50;
        private bool _currentMuted;
        private int _lastAppliedVolPct = -1;
        private DateTime _lastVolCommitUtc = DateTime.MinValue;

        public ControlCenterWindow(SystemMonitor monitor, Action openSpotlight, Action toggleDock, Action toggleNativeTaskbar, Action onVolumeChanged)
        {
            _monitor = monitor;
            _openSpotlight = openSpotlight;
            _toggleDock = toggleDock;
            _toggleNativeTaskbar = toggleNativeTaskbar;
            _onVolumeChanged = onVolumeChanged;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 286;
            SizeToContent = SizeToContent.Height;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");

            BuildUI();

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

        private void BuildUI()
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xEC, 0x1B, 0x1D, 0x25)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(11),
                Margin = new Thickness(6)
            };
            card.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 20,
                ShadowDepth = 4,
                Opacity = 0.45,
                Color = Colors.Black
            };

            StackPanel main = new StackPanel();

            // Row 1: Network & Bluetooth
            Grid topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border wifiTile = MakeTile(out _wifiIconBg, out _wifiGlyph, "\uE701", "网络", "—", out _wifiTitle, out _wifiSub, delegate
            {
                Hide();
                try { Process.Start("ms-settings:network"); } catch { }
            });
            Grid.SetColumn(wifiTile, 0);
            topGrid.Children.Add(wifiTile);

            Border btBg;
            TextBlock btGlyph, btT, btS;
            Border btTile = MakeTile(out btBg, out btGlyph, "\uE702", "蓝牙", "设置", out btT, out btS, delegate
            {
                Hide();
                try { Process.Start("ms-settings:bluetooth"); } catch { }
            });
            btBg.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x25, 0x63, 0xEB));
            Grid.SetColumn(btTile, 2);
            topGrid.Children.Add(btTile);

            main.Children.Add(topGrid);

            // Row 2: Compact CPU & Memory stats
            Grid statGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            statGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            statGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border cpuTile = MakeStatCard("CPU", "--%", out _cpuVal, delegate
            {
                Hide();
                try { Process.Start("taskmgr.exe"); } catch { }
            });
            Grid.SetColumn(cpuTile, 0);
            statGrid.Children.Add(cpuTile);

            Border ramTile = MakeStatCard("内存", "--%", out _ramVal, delegate
            {
                Hide();
                try { Process.Start("taskmgr.exe"); } catch { }
            });
            Grid.SetColumn(ramTile, 2);
            statGrid.Children.Add(ramTile);

            main.Children.Add(statGrid);

            // Row 3: macOS Capsule Volume Scrubber
            Border volCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(10, 9, 10, 10),
                Margin = new Thickness(0, 8, 0, 0)
            };
            StackPanel volStack = new StackPanel();

            Grid volHeader = new Grid { Margin = new Thickness(2, 0, 2, 7) };
            volHeader.Children.Add(new TextBlock
            {
                Text = "声音",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xEC, 0xFF, 0xFF, 0xFF)),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Left
            });
            _volPctText = new TextBlock
            {
                Text = "--%",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            volHeader.Children.Add(_volPctText);
            volStack.Children.Add(volHeader);

            // Capsule Track
            _volTrack = new Border
            {
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0.75),
                Cursor = Cursors.Hand,
                ClipToBounds = true
            };

            Grid trackInner = new Grid();
            _volFill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 100,
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xEE, 0xFF, 0xFF, 0xFF))
            };
            trackInner.Children.Add(_volFill);

            _volGlyph = new TextBlock
            {
                Text = "\uE767",
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1B, 0x1D, 0x25)),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(9, 0, 0, 0),
                IsHitTestVisible = false
            };
            trackInner.Children.Add(_volGlyph);

            _volTrack.Child = trackInner;
            _volTrack.SizeChanged += delegate { UpdateVolumeVisual(); };

            _volTrack.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                _draggingVol = true;
                _volTrack.CaptureMouse();
                SetVolumeFromPoint(e.GetPosition(_volTrack));
            };
            _volTrack.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_draggingVol)
                {
                    SetVolumeFromPoint(e.GetPosition(_volTrack));
                }
            };
            _volTrack.MouseLeftButtonUp += delegate
            {
                if (_draggingVol)
                {
                    _draggingVol = false;
                    _volTrack.ReleaseMouseCapture();
                    // Flush exact final volume immediately on release
                    SystemControls.SetVolumePercent(_currentVolPct);
                    _lastAppliedVolPct = _currentVolPct;
                    if (_onVolumeChanged != null) _onVolumeChanged();
                }
            };
            _volTrack.LostMouseCapture += delegate
            {
                if (_draggingVol)
                {
                    _draggingVol = false;
                    SystemControls.SetVolumePercent(_currentVolPct);
                    _lastAppliedVolPct = _currentVolPct;
                    if (_onVolumeChanged != null) _onVolumeChanged();
                }
            };
            _volTrack.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                SystemControls.AdjustVolume(e.Delta > 0 ? 4 : -4);
                RefreshVolumeOnly();
                if (_onVolumeChanged != null) _onVolumeChanged();
            };

            volStack.Children.Add(_volTrack);
            volCard.Child = volStack;
            main.Children.Add(volCard);

            // Row 4: Compact 4-icon quick row
            Grid actGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            for (int c = 0; c < 4; c++)
            {
                actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (c < 3) actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            }

            Border a0 = MakeMiniAction("\uE721", "搜索", delegate { Hide(); _openSpotlight(); });
            Border a1 = MakeMiniAction("\uE7F4", "Dock", delegate { _toggleDock(); });
            Border a2 = MakeMiniAction("\uE8A7", "托盘", delegate { Hide(); _toggleNativeTaskbar(); });
            Border a3 = MakeMiniAction("\uE713", "设置", delegate { Hide(); try { Process.Start("ms-settings:"); } catch { } });

            Grid.SetColumn(a0, 0); actGrid.Children.Add(a0);
            Grid.SetColumn(a1, 2); actGrid.Children.Add(a1);
            Grid.SetColumn(a2, 4); actGrid.Children.Add(a2);
            Grid.SetColumn(a3, 6); actGrid.Children.Add(a3);

            main.Children.Add(actGrid);
            card.Child = main;
            Content = card;
        }

        private void SetVolumeFromPoint(System.Windows.Point pt)
        {
            double w = _volTrack.ActualWidth;
            if (w <= 0) return;
            double ratio = pt.X / w;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            int pct = (int)Math.Round(ratio * 100.0);

            _currentVolPct = pct;
            _currentMuted = (pct == 0);
            UpdateVolumeVisual();

            // Throttle COM audio writes during fast drag for silky 60-144fps visual tracking
            DateTime now = DateTime.UtcNow;
            if (pct != _lastAppliedVolPct && (now - _lastVolCommitUtc).TotalMilliseconds >= 25)
            {
                _lastAppliedVolPct = pct;
                _lastVolCommitUtc = now;
                SystemControls.SetVolumePercent(pct);
                if (_onVolumeChanged != null) _onVolumeChanged();
            }
        }

        private void UpdateVolumeVisual()
        {
            double w = _volTrack.ActualWidth;
            if (w <= 0) return;
            int displayPct = _currentMuted ? 0 : _currentVolPct;
            double fillW = displayPct == 0 ? 0 : Math.Max(24, (displayPct / 100.0) * w);
            _volFill.Width = fillW;
            _volPctText.Text = _currentMuted || _currentVolPct == 0 ? "静音" : (_currentVolPct + "%");
            _volGlyph.Text = (_currentMuted || _currentVolPct == 0) ? "\uE74F"
                : (_currentVolPct < 35 ? "\uE993" : (_currentVolPct < 70 ? "\uE994" : "\uE995"));
            _volGlyph.Foreground = fillW >= 24 ? BrushVolGlyphDark : BrushVolGlyphLight;
        }

        private Border MakeTile(out Border iconBg, out TextBlock glyphTb, string glyph, string title, string subtitle, out TextBlock titleTb, out TextBlock subTb, Action onClick)
        {
            glyphTb = new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 12.5,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBg = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x33, 0x41, 0x55)),
                Margin = new Thickness(0, 0, 8, 0),
                Child = glyphTb
            };

            titleTb = new TextBlock
            {
                Text = title,
                Foreground = Brushes.White,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            };
            subTb = new TextBlock
            {
                Text = subtitle,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x9E, 0xFF, 0xFF, 0xFF)),
                FontSize = 10,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            StackPanel texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(titleTb);
            texts.Children.Add(subTb);

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(iconBg);
            row.Children.Add(texts);

            Border tile = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(9, 8, 9, 8),
                Cursor = Cursors.Hand,
                Child = row
            };
            tile.MouseEnter += delegate { tile.Background = BrushTileHover; };
            tile.MouseLeave += delegate { tile.Background = BrushTileNormal; };
            tile.MouseLeftButtonUp += delegate { onClick(); };
            return tile;
        }

        private Border MakeStatCard(string label, string val, out TextBlock valTb, Action onClick)
        {
            valTb = new TextBlock
            {
                Text = val,
                Foreground = Brushes.White,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid row = new Grid();
            row.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xA0, 0xFF, 0xFF, 0xFF)),
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            });
            row.Children.Add(valTb);

            Border b = new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(10, 7, 10, 7),
                Cursor = Cursors.Hand,
                Child = row
            };
            b.MouseEnter += delegate { b.Background = BrushTileHover; };
            b.MouseLeave += delegate { b.Background = BrushTileNormal; };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private Border MakeMiniAction(string glyph, string label, Action onClick)
        {
            StackPanel stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 12,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xE8, 0xFF, 0xFF, 0xFF)),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 3)
            });
            stack.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 10,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF)),
                HorizontalAlignment = HorizontalAlignment.Center
            });

            Border b = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(4, 7, 4, 6),
                Cursor = Cursors.Hand,
                Child = stack
            };
            b.MouseEnter += delegate { b.Background = BrushMiniHover; };
            b.MouseLeave += delegate { b.Background = BrushTileNormal; };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        public void ShowAtTopRight()
        {
            RefreshValues();
            Left = SystemParameters.PrimaryScreenWidth - Width - 10;
            Top = 34;
            Show();
            Activate();
            UpdateLayout();
            UpdateVolumeVisual();
        }

        private void RefreshVolumeOnly()
        {
            int volPct;
            bool muted;
            if (SystemControls.TryGetVolume(out volPct, out muted))
            {
                _currentVolPct = volPct;
                _currentMuted = muted;
                UpdateVolumeVisual();
            }
        }

        private void RefreshValues()
        {
            _monitor.Update();

            bool netUp, isWifi;
            string netName = SystemControls.GetNetworkStatus(out netUp, out isWifi);
            _wifiTitle.Text = !netUp ? "未连接" : (isWifi ? "Wi-Fi" : "以太网");
            _wifiGlyph.Text = !netUp ? "\uE871" : (isWifi ? "\uE701" : "\uE839");
            _wifiSub.Text = netName;
            _wifiIconBg.Background = netUp ? BrushWifiConnected : BrushWifiDisconnected;

            _cpuVal.Text = Math.Round(_monitor.CpuPercent) + "%";
            _ramVal.Text = _monitor.MemoryPercent + "%";

            RefreshVolumeOnly();
        }
    }
}
