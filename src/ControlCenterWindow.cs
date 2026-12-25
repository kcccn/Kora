using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Kora
{
    /// <summary>
    /// Authentic macOS Sequoia Control Center with opaque dark glass hierarchy,
    /// live connectivity & telemetry cards, real Display brightness control (WMI + DDC/CI),
    /// Sound capsule scrubber with inline CoreAudio output device switcher,
    /// and a compact Now Playing media card (via WM_APPCOMMAND).
    /// </summary>
    internal class ControlCenterWindow : ReusableWindow
    {
        private static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        // Opaque macOS Sequoia dark materials (zero background bleed-through)
        private static readonly SolidColorBrush BrushCardBg = CreateFrozenBrush(0xFF, 0x1E, 0x1E, 0x20);
        private static readonly Brush BrushCardBorder = CreateFrozenBorderGradient(
            Color.FromArgb(0x34, 0xFF, 0xFF, 0xFF),
            Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF));

        private static readonly SolidColorBrush BrushTileNormal = CreateFrozenBrush(0xFF, 0x28, 0x28, 0x2B);
        private static readonly SolidColorBrush BrushTileHover = CreateFrozenBrush(0xFF, 0x32, 0x32, 0x36);
        private static readonly SolidColorBrush BrushTilePressed = CreateFrozenBrush(0xFF, 0x3B, 0x3B, 0x40);
        private static readonly SolidColorBrush BrushTileBorder = CreateFrozenBrush(0x1A, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushDivider = CreateFrozenBrush(0x14, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushInsetBg = CreateFrozenBrush(0xFF, 0x20, 0x20, 0x23);
        private static readonly SolidColorBrush BrushInsetRowHover = CreateFrozenBrush(0x14, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushInsetRowPressed = CreateFrozenBrush(0x20, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushAccentBlue = CreateFrozenBrush(0xFF, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushAccentBlueHover = CreateFrozenBrush(0xFF, 0x26, 0x93, 0xFF);
        private static readonly SolidColorBrush BrushAccentBlueTint = CreateFrozenBrush(0x24, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushAccentGreen = CreateFrozenBrush(0xFF, 0x30, 0xD1, 0x58);
        private static readonly SolidColorBrush BrushAccentWarn = CreateFrozenBrush(0xFF, 0xFF, 0x9F, 0x0A);
        private static readonly SolidColorBrush BrushAccentHigh = CreateFrozenBrush(0xFF, 0xFF, 0x45, 0x3A);

        private static readonly SolidColorBrush BrushIconCircleInactive = CreateFrozenBrush(0xFF, 0x3A, 0x3A, 0x3E);
        private static readonly SolidColorBrush BrushIconCircleInactiveHover = CreateFrozenBrush(0xFF, 0x48, 0x48, 0x4E);
        private static readonly SolidColorBrush BrushMediaBadgeIdle = CreateFrozenBrush(0xFF, 0x34, 0x34, 0x38);
        private static readonly SolidColorBrush BrushMediaBtnHover = CreateFrozenBrush(0xFF, 0x3A, 0x3A, 0x3F);
        private static readonly SolidColorBrush BrushMediaBtnPressed = CreateFrozenBrush(0xFF, 0x48, 0x48, 0x4E);

        private static readonly SolidColorBrush BrushTextPrimary = CreateFrozenBrush(0xFF, 0xF5, 0xF5, 0xF7);
        private static readonly SolidColorBrush BrushTextSecondary = CreateFrozenBrush(0xFF, 0x98, 0x98, 0x9D);
        private static readonly SolidColorBrush BrushTextMuted = CreateFrozenBrush(0xFF, 0x6E, 0x6E, 0x73);

        private static readonly SolidColorBrush BrushTrackBg = CreateFrozenBrush(0xFF, 0x19, 0x19, 0x1C);
        private static readonly SolidColorBrush BrushTrackBorder = CreateFrozenBrush(0x20, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSliderFill = CreateFrozenBrush(0xFF, 0xF5, 0xF5, 0xF7);
        private static readonly SolidColorBrush BrushKnobBorder = CreateFrozenBrush(0x26, 0x00, 0x00, 0x00);
        private static readonly SolidColorBrush BrushStatBarTrack = CreateFrozenBrush(0xFF, 0x1B, 0x1B, 0x1E);

        // Frozen vector geometries (DPI-crisp at every scale factor)
        private static readonly Geometry GeomSun = CreateFrozenGeometry(
            "M 7,4.2 A 2.8,2.8 0 1 1 6.999,4.2 Z " +
            "M 7,1.2 L 7,2.6 M 7,11.4 L 7,12.8 M 1.2,7 L 2.6,7 M 11.4,7 L 12.8,7 " +
            "M 2.9,2.9 L 3.9,3.9 M 10.1,10.1 L 11.1,11.1 M 11.1,2.9 L 10.1,3.9 M 3.9,10.1 L 2.9,11.1");
        private static readonly Geometry GeomChevronDown = CreateFrozenGeometry("M 1.5,3 L 5,6.5 L 8.5,3");
        private static readonly Geometry GeomChevronUp = CreateFrozenGeometry("M 1.5,6.5 L 5,3 L 8.5,6.5");
        private static readonly Geometry GeomCheckmark = CreateFrozenGeometry("M 1.5,5.5 L 4.2,8.2 L 9.5,2.2");
        private static readonly Geometry GeomMusicNote = CreateFrozenGeometry(
            "M 5.6,11.4 A 1.8,1.4 0 1 1 5.599,11.39 Z M 12.4,10.2 A 1.8,1.4 0 1 1 12.399,10.19 Z " +
            "M 5.6,11.4 L 5.6,3.6 L 12.4,2.2 L 12.4,10.2");
        private static readonly Geometry GeomMediaPrev = CreateFrozenGeometry(
            "M 2.2,2.2 L 3.4,2.2 L 3.4,9.8 L 2.2,9.8 Z M 9.8,2.4 L 4.0,6.0 L 9.8,9.6 Z");
        private static readonly Geometry GeomMediaPlayPause = CreateFrozenGeometry(
            "M 1.5,2.3 L 6.4,6.0 L 1.5,9.7 Z M 7.8,2.4 L 9.2,2.4 L 9.2,9.6 L 7.8,9.6 Z M 10.4,2.4 L 11.8,2.4 L 11.8,9.6 L 10.4,9.6 Z");
        private static readonly Geometry GeomMediaNext = CreateFrozenGeometry(
            "M 2.2,2.4 L 8.0,6.0 L 2.2,9.6 Z M 8.6,2.2 L 9.8,2.2 L 9.8,9.8 L 8.6,9.8 Z");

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

        private static Geometry CreateFrozenGeometry(string data)
        {
            Geometry g = Geometry.Parse(data);
            g.Freeze();
            return g;
        }

        private readonly SystemMonitor _monitor;
        private readonly Action _openSpotlight;
        private readonly Action _toggleDock;
        private readonly Action _toggleNativeTaskbar;
        private readonly Action _onVolumeChanged;
        private Action _openKoraSettings;

        // Connectivity tiles
        private Border _wifiTile;
        private Border _wifiIconBg;
        private TextBlock _wifiGlyph;
        private TextBlock _wifiTitle;
        private TextBlock _wifiSub;
        private bool _lastNetIsWifi;

        private Border _btTile;
        private Border _btIconBg;
        private TextBlock _btGlyph;
        private TextBlock _btTitle;
        private TextBlock _btSub;

        // Telemetry tiles
        private Border _cpuTile;
        private TextBlock _cpuVal;
        private TextBlock _cpuSub;
        private Border _cpuBarTrack;
        private Border _cpuBarFill;
        private double _lastCpuPct;

        private Border _ramTile;
        private TextBlock _ramTitleLabel;
        private TextBlock _ramVal;
        private TextBlock _ramSub;
        private Border _ramBarTrack;
        private Border _ramBarFill;
        private double _lastRamPct;

        // Battery strip
        private Border _batCard;
        private TextBlock _batGlyph;
        private TextBlock _batPctText;
        private TextBlock _batDetailText;

        // Display Brightness Card (WMI + DDC/CI, auto-collapsed when unsupported)
        private Border _brightCard;
        private TextBlock _brightHeaderLabel;
        private TextBlock _brightPctText;
        private Border _brightTrack;
        private Grid _brightTrackInner;
        private Border _brightFill;
        private Border _brightThumb;
        private bool _brightnessSupported;
        private bool _draggingBright;
        private int _currentBrightPct = 75;
        private int _pendingBrightness = -1;
        private int _brightnessWorkerRunning;
        private int _refreshingBrightness;

        // Sound Card + Inline Audio Output Device Switcher
        private TextBlock _volHeaderLabel;
        private Border _muteBtn;
        private TextBlock _muteGlyph;
        private Border _volTrack;
        private Grid _volTrackInner;
        private Border _volFill;
        private Border _volThumb;
        private TextBlock _volPctText;
        private StackPanel _audioDeviceSection;
        private Border _audioDeviceHeaderBtn;
        private TextBlock _audioDeviceGlyph;
        private TextBlock _audioDeviceNameText;
        private Path _audioChevronPath;
        private Border _audioDeviceListBorder;
        private StackPanel _audioDeviceListPanel;
        private bool _audioListExpanded;
        private List<AudioOutputDevice> _audioDevices = new List<AudioOutputDevice>();
        private int _refreshingAudioDevices;
        private int _switchingAudioDevice;

        // Now Playing Media Card
        private Border _mediaCard;
        private Border _mediaBadge;
        private Path _mediaBadgeIcon;
        private TextBlock _mediaTitleText;
        private TextBlock _mediaSourceText;
        private Border _mediaPrevBtn;
        private Border _mediaPlayBtn;
        private Border _mediaNextBtn;
        private ActiveMediaInfo _currentMedia;
        private int _refreshingMedia;
        private DispatcherTimer _mediaPostActionTimer;

        // Bottom 4-icon Quick Row
        private Border _miniSearchBtn;
        private TextBlock _miniSearchLabel;
        private Border _miniDockBtn;
        private TextBlock _miniDockLabel;
        private Border _miniTaskbarBtn;
        private TextBlock _miniTaskbarLabel;
        private Border _miniSettingsBtn;
        private TextBlock _miniSettingsLabel;

        // State & Timers
        private bool _draggingVol;
        private int _currentVolPct = 50;
        private bool _currentMuted;
        private readonly object _volCmdLock = new object();
        private readonly List<int> _pendingVolOps = new List<int>(); // 0..100 = SetVolumePercent, -1 = ToggleMute
        private int _volumeWorkerRunning;
        private int _refreshingVolume;
        private int _volumeWriteGen;
        private double _menuBarHeight = 30.0;
        private NativeMethods.DisplayMonitorInfo _lastMonitor;
        private bool _hasMonitor;
        private HwndSource _hwndSource;
        private int _liveTickCount;
        private int _refreshingConnectivity;
        private volatile bool _isClosed;

        private readonly List<Border> _hoverTiles = new List<Border>();
        private DispatcherTimer _liveTimer;

        public ControlCenterWindow(SystemMonitor monitor, Action openSpotlight, Action toggleDock, Action toggleNativeTaskbar, Action onVolumeChanged)
            : this(monitor, openSpotlight, toggleDock, toggleNativeTaskbar, onVolumeChanged, null)
        {
        }

        public ControlCenterWindow(SystemMonitor monitor, Action openSpotlight, Action toggleDock, Action toggleNativeTaskbar, Action onVolumeChanged, Action openKoraSettings)
        {
            _monitor = monitor;
            _openSpotlight = openSpotlight;
            _toggleDock = toggleDock;
            _toggleNativeTaskbar = toggleNativeTaskbar;
            _onVolumeChanged = onVolumeChanged;
            _openKoraSettings = openKoraSettings;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 312;
            SizeToContent = SizeToContent.Height;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            BuildUI();

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            Deactivated += delegate
            {
                if (IsVisible) Hide();
            };

            _liveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            _liveTimer.Tick += delegate
            {
                if (IsVisible && !_draggingVol && !_draggingBright)
                {
                    _liveTickCount++;
                    RefreshValues((_liveTickCount % 3) == 0);
                }
            };

            _mediaPostActionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(420) };
            _mediaPostActionTimer.Tick += delegate
            {
                _mediaPostActionTimer.Stop();
                if (IsVisible && !_isClosed)
                {
                    RefreshMediaAsync();
                }
            };

            IsVisibleChanged += delegate
            {
                if (IsVisible)
                {
                    _liveTickCount = 0;
                    _liveTimer.Start();
                }
                else
                {
                    _liveTimer.Stop();
                    _mediaPostActionTimer.Stop();
                    if (_muteBtn != null) _muteBtn.Opacity = 1.0;
                    ResetInteractiveButtonVisuals();
                    if (_audioListExpanded)
                    {
                        SetAudioDeviceListExpanded(false, false);
                    }
                    if (_draggingVol)
                    {
                        _draggingVol = false;
                        if (_volTrack != null && _volTrack.IsMouseCaptured)
                            _volTrack.ReleaseMouseCapture();
                    }
                    if (_draggingBright)
                    {
                        _draggingBright = false;
                        if (_brightTrack != null && _brightTrack.IsMouseCaptured)
                            _brightTrack.ReleaseMouseCapture();
                    }
                }
            };

            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    if (_audioListExpanded)
                    {
                        SetAudioDeviceListExpanded(false, true);
                    }
                    else
                    {
                        Hide();
                    }
                    e.Handled = true;
                }
                else if (e.Key == Key.Left || e.Key == Key.Down)
                {
                    AdjustVolumeFromControlCenter(-4);
                    e.Handled = true;
                }
                else if (e.Key == Key.Right || e.Key == Key.Up)
                {
                    AdjustVolumeFromControlCenter(4);
                    e.Handled = true;
                }
                else if (e.Key == Key.M)
                {
                    ToggleMuteFromControlCenter();
                    e.Handled = true;
                }
            };
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            SystemControls.InvalidateBrightnessCache();
            if (!_isClosed && IsVisible)
            {
                try
                {
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        if (!_isClosed && IsVisible) RefreshBrightnessAsync();
                    });
                }
                catch { }
            }
        }

        public void SetOpenSettingsAction(Action openKoraSettings)
        {
            _openKoraSettings = openKoraSettings;
        }

        public void ReloadLanguage()
        {
            ApplyLocalizedChrome();
            ApplyMediaVisual(_currentMedia);
            if (IsVisible)
            {
                RefreshValues(true);
            }
        }

        private void ApplyLocalizedChrome()
        {
            if (_btTitle != null) _btTitle.Text = Strings.T("蓝牙", "Bluetooth");
            if (_ramTitleLabel != null) _ramTitleLabel.Text = Strings.T("内存", "Memory");
            if (_cpuTile != null) _cpuTile.ToolTip = Strings.T("点击打开任务管理器", "Click to open Task Manager");
            if (_ramTile != null) _ramTile.ToolTip = Strings.T("点击打开任务管理器", "Click to open Task Manager");
            if (_batCard != null) _batCard.ToolTip = Strings.T("点击打开电源与电池设置", "Click to open Power & Battery settings");

            if (_brightHeaderLabel != null) _brightHeaderLabel.Text = Strings.T("显示器", "Display");
            if (_brightTrack != null) _brightTrack.ToolTip = Strings.T("拖动或滚动滚轮调节亮度（右键打开显示设置）", "Drag or scroll to adjust brightness (right-click for Display Settings)");

            if (_volHeaderLabel != null) _volHeaderLabel.Text = Strings.T("声音", "Sound");
            if (_muteBtn != null) _muteBtn.ToolTip = Strings.T("点击静音 / 取消静音（快捷键 M）", "Click to mute / unmute (Key M)");
            if (_volTrack != null) _volTrack.ToolTip = Strings.T("拖动或滚动滚轮调节音量（右键打开声音设置）", "Drag or scroll to adjust volume (right-click for Sound Settings)");
            if (_audioDeviceHeaderBtn != null) _audioDeviceHeaderBtn.ToolTip = Strings.T("点击切换音频输出设备", "Click to switch audio output device");

            if (_mediaPrevBtn != null) _mediaPrevBtn.ToolTip = Strings.T("上一曲", "Previous");
            if (_mediaPlayBtn != null) _mediaPlayBtn.ToolTip = Strings.T("播放 / 暂停", "Play / Pause");
            if (_mediaNextBtn != null) _mediaNextBtn.ToolTip = Strings.T("下一曲", "Next");

            if (_miniSearchLabel != null) _miniSearchLabel.Text = Strings.T("聚焦", "Search");
            if (_miniSearchBtn != null) _miniSearchBtn.ToolTip = Strings.T("打开聚焦搜索", "Open Spotlight Search");
            if (_miniDockLabel != null) _miniDockLabel.Text = "Dock";
            if (_miniDockBtn != null) _miniDockBtn.ToolTip = Strings.T("显示 / 隐藏底部 Dock", "Show / Hide Dock");
            if (_miniTaskbarLabel != null) _miniTaskbarLabel.Text = Strings.T("原生托盘", "Taskbar");
            if (_miniTaskbarBtn != null) _miniTaskbarBtn.ToolTip = Strings.T("临时查看 Windows 原生任务栏", "Peek native Windows taskbar");
            if (_miniSettingsLabel != null) _miniSettingsLabel.Text = Strings.T("Kora 设置", "Settings");
            if (_miniSettingsBtn != null) _miniSettingsBtn.ToolTip = Strings.T("打开 Kora 设置与信任中心", "Open Kora Settings & Trust Center");
        }

        internal static Point ComputeTopRightPosition(double screenW, double screenH, double winW, double winH, double menuBarHeight)
        {
            double barBottom = Math.Max(0.0, menuBarHeight);
            double x = screenW - winW - 4.0;
            if (x < 4.0) x = 4.0;
            double maxX = Math.Max(4.0, screenW - winW - 4.0);
            if (x > maxX) x = maxX;

            double y = barBottom + 4.0;
            if (winH > 0.0 && y + winH > screenH - 8.0)
            {
                y = Math.Max(barBottom + 2.0, screenH - winH - 8.0);
            }
            return new Point(x, y);
        }

        internal static double ComputeCapsuleFillWidth(double trackInnerWidth, int displayPercent, double minKnobDiameter)
        {
            if (trackInnerWidth <= 0.0 || displayPercent <= 0) return 0.0;
            if (displayPercent >= 100) return trackInnerWidth;
            if (trackInnerWidth <= minKnobDiameter) return trackInnerWidth * (displayPercent / 100.0);
            return minKnobDiameter + (displayPercent / 100.0) * (trackInnerWidth - minKnobDiameter);
        }

        private void BuildUI()
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = BrushCardBg,
                BorderBrush = BrushCardBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(11),
                Margin = new Thickness(6),
                SnapsToDevicePixels = true
            };
            DropShadowEffect shadow = new DropShadowEffect
            {
                BlurRadius = 24,
                ShadowDepth = 6,
                Direction = 270,
                Opacity = 0.50,
                Color = Colors.Black
            };
            shadow.Freeze();
            card.Effect = shadow;

            StackPanel main = new StackPanel();

            // Row 1: Network & Bluetooth
            Grid topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _wifiTile = MakeTile(out _wifiIconBg, out _wifiGlyph, "\uE701", Strings.T("网络", "Network"), "—", out _wifiTitle, out _wifiSub, delegate
            {
                Hide();
                SystemControls.OpenSettingsUri(_lastNetIsWifi ? "ms-settings:network-wifi" : "ms-settings:network");
            });
            Grid.SetColumn(_wifiTile, 0);
            topGrid.Children.Add(_wifiTile);

            _btTile = MakeTile(out _btIconBg, out _btGlyph, "\uE702", Strings.T("蓝牙", "Bluetooth"), "—", out _btTitle, out _btSub, delegate
            {
                Hide();
                SystemControls.OpenSettingsUri("ms-settings:bluetooth");
            });
            Grid.SetColumn(_btTile, 2);
            topGrid.Children.Add(_btTile);

            main.Children.Add(topGrid);

            // Row 2: Live CPU & Memory cards with micro progress bars
            Grid statGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            statGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            statGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _cpuTile = MakeStatCard("CPU", "--%", Strings.T("处理器负载", "CPU Load"), out _cpuVal, out _cpuSub, out _cpuBarTrack, out _cpuBarFill, delegate
            {
                Hide();
                try { Process.Start(NativeMethods.GetSystemExePath("taskmgr.exe")); } catch { }
            });
            Grid.SetColumn(_cpuTile, 0);
            statGrid.Children.Add(_cpuTile);

            _ramTile = MakeStatCard(Strings.T("内存", "Memory"), "--%", "-- / -- GB", out _ramTitleLabel, out _ramVal, out _ramSub, out _ramBarTrack, out _ramBarFill, delegate
            {
                Hide();
                try { Process.Start(NativeMethods.GetSystemExePath("taskmgr.exe")); } catch { }
            });
            Grid.SetColumn(_ramTile, 2);
            statGrid.Children.Add(_ramTile);

            main.Children.Add(statGrid);

            // Row 2.5: Battery status strip (only shown on laptops with a battery)
            _batCard = BuildBatteryStrip();
            main.Children.Add(_batCard);

            // Row 3: Display Brightness Card (auto-collapsed on unsupported desktops)
            _brightCard = BuildBrightnessCard();
            main.Children.Add(_brightCard);

            // Row 4: Sound Card + Inline CoreAudio Output Device Switcher
            main.Children.Add(BuildSoundCard());

            // Row 5: Now Playing Media Card
            _mediaCard = BuildMediaCard();
            main.Children.Add(_mediaCard);

            // Row 6: Compact 4-icon quick row
            Grid actGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            for (int c = 0; c < 4; c++)
            {
                actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (c < 3) actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            }

            _miniSearchBtn = MakeMiniAction("\uE721", Strings.T("聚焦", "Search"), out _miniSearchLabel, delegate { Hide(); _openSpotlight(); });
            _miniDockBtn = MakeMiniAction("\uE7F4", "Dock", out _miniDockLabel, delegate { _toggleDock(); });
            _miniTaskbarBtn = MakeMiniAction("\uE8A7", Strings.T("原生托盘", "Taskbar"), out _miniTaskbarLabel, delegate { Hide(); _toggleNativeTaskbar(); });
            _miniSettingsBtn = MakeMiniAction("\uE713", Strings.T("Kora 设置", "Settings"), out _miniSettingsLabel, delegate
            {
                Hide();
                if (_openKoraSettings != null) _openKoraSettings();
                else SystemControls.OpenSettingsUri("ms-settings:");
            });

            Grid.SetColumn(_miniSearchBtn, 0); actGrid.Children.Add(_miniSearchBtn);
            Grid.SetColumn(_miniDockBtn, 2); actGrid.Children.Add(_miniDockBtn);
            Grid.SetColumn(_miniTaskbarBtn, 4); actGrid.Children.Add(_miniTaskbarBtn);
            Grid.SetColumn(_miniSettingsBtn, 6); actGrid.Children.Add(_miniSettingsBtn);

            main.Children.Add(actGrid);
            ApplyLocalizedChrome();
            ApplyMediaVisual(null);
            card.Child = main;
            Content = card;
        }

        private Border BuildBrightnessCard()
        {
            Border brightCard = new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = BrushTileNormal,
                BorderBrush = BrushTileBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(10, 9, 10, 10),
                Margin = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };
            bool rightPressed = false;
            brightCard.MouseLeave += delegate { rightPressed = false; };
            brightCard.MouseRightButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                rightPressed = true;
            };
            brightCard.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (rightPressed)
                {
                    e.Handled = true;
                    rightPressed = false;
                    Hide();
                    SystemControls.OpenSettingsUri("ms-settings:display");
                }
            };

            StackPanel stack = new StackPanel();

            Grid header = new Grid { Margin = new Thickness(2, 0, 2, 7) };
            _brightHeaderLabel = new TextBlock
            {
                Text = Strings.T("显示器", "Display"),
                Foreground = BrushTextPrimary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            header.Children.Add(_brightHeaderLabel);
            _brightPctText = new TextBlock
            {
                Text = "--%",
                Foreground = BrushTextSecondary,
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            header.Children.Add(_brightPctText);
            stack.Children.Add(header);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Path sunIcon = new Path
            {
                Data = GeomSun,
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                Stroke = BrushTextPrimary,
                StrokeThickness = 1.35,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Border sunBadge = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = BrushIconCircleInactive,
                Child = sunIcon
            };
            Grid.SetColumn(sunBadge, 0);
            row.Children.Add(sunBadge);

            _brightTrack = new Border
            {
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = BrushTrackBg,
                BorderBrush = BrushTrackBorder,
                BorderThickness = new Thickness(0.75),
                Cursor = Cursors.Hand,
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center
            };

            _brightTrackInner = new Grid();
            _brightFill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 100,
                CornerRadius = new CornerRadius(11.25),
                Background = BrushSliderFill
            };
            _brightThumb = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = Brushes.White,
                BorderBrush = BrushKnobBorder,
                BorderThickness = new Thickness(0.5),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 1.25, 0),
                IsHitTestVisible = false
            };
            _brightFill.Child = _brightThumb;
            _brightTrackInner.Children.Add(_brightFill);
            _brightTrack.Child = _brightTrackInner;
            _brightTrack.SizeChanged += delegate { UpdateBrightnessVisual(); };

            _brightTrack.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (_brightTrack.CaptureMouse())
                {
                    _draggingBright = true;
                }
                SetBrightnessFromPoint(e.GetPosition(_brightTrackInner));
            };
            _brightTrack.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_draggingBright)
                {
                    if (e.LeftButton != MouseButtonState.Pressed)
                    {
                        _draggingBright = false;
                        _brightTrack.ReleaseMouseCapture();
                        return;
                    }
                    SetBrightnessFromPoint(e.GetPosition(_brightTrackInner));
                }
            };
            _brightTrack.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (_draggingBright)
                {
                    e.Handled = true;
                    _draggingBright = false;
                    _brightTrack.ReleaseMouseCapture();
                    QueueBrightnessWrite(_currentBrightPct);
                }
            };
            _brightTrack.LostMouseCapture += delegate
            {
                if (_draggingBright)
                {
                    _draggingBright = false;
                    QueueBrightnessWrite(_currentBrightPct);
                }
            };
            _brightTrack.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                e.Handled = true;
                int next = _currentBrightPct + (e.Delta > 0 ? 5 : -5);
                if (next < 0) next = 0;
                if (next > 100) next = 100;
                _currentBrightPct = next;
                UpdateBrightnessVisual();
                QueueBrightnessWrite(next);
            };

            Grid.SetColumn(_brightTrack, 2);
            row.Children.Add(_brightTrack);

            stack.Children.Add(row);
            brightCard.Child = stack;
            return brightCard;
        }

        private Border BuildSoundCard()
        {
            Border volCard = new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = BrushTileNormal,
                BorderBrush = BrushTileBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(10, 9, 10, 9),
                Margin = new Thickness(0, 8, 0, 0)
            };
            bool volCardRightPressed = false;
            volCard.MouseLeave += delegate { volCardRightPressed = false; };
            volCard.MouseRightButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                volCardRightPressed = true;
            };
            volCard.MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (volCardRightPressed)
                {
                    e.Handled = true;
                    volCardRightPressed = false;
                    Hide();
                    SystemControls.OpenSettingsUri("ms-settings:sound");
                }
            };

            StackPanel volStack = new StackPanel();

            Grid volHeader = new Grid { Margin = new Thickness(2, 0, 2, 7) };
            _volHeaderLabel = new TextBlock
            {
                Text = Strings.T("声音", "Sound"),
                Foreground = BrushTextPrimary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            volHeader.Children.Add(_volHeaderLabel);
            _volPctText = new TextBlock
            {
                Text = "--%",
                Foreground = BrushTextSecondary,
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            volHeader.Children.Add(_volPctText);
            volStack.Children.Add(volHeader);

            Grid volControlRow = new Grid();
            volControlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            volControlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            volControlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _muteGlyph = new TextBlock
            {
                Text = "\uE767",
                FontFamily = IconFont,
                FontSize = 12,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _muteBtn = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = BrushAccentBlue,
                Cursor = Cursors.Hand,
                Child = _muteGlyph
            };
            AttachMuteButtonBehavior();
            Grid.SetColumn(_muteBtn, 0);
            volControlRow.Children.Add(_muteBtn);

            _volTrack = new Border
            {
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = BrushTrackBg,
                BorderBrush = BrushTrackBorder,
                BorderThickness = new Thickness(0.75),
                Cursor = Cursors.Hand,
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center
            };

            _volTrackInner = new Grid();
            _volFill = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 100,
                CornerRadius = new CornerRadius(11.25),
                Background = BrushSliderFill
            };
            _volThumb = new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = Brushes.White,
                BorderBrush = BrushKnobBorder,
                BorderThickness = new Thickness(0.5),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 1.25, 0),
                IsHitTestVisible = false
            };
            _volFill.Child = _volThumb;
            _volTrackInner.Children.Add(_volFill);
            _volTrack.Child = _volTrackInner;
            _volTrack.SizeChanged += delegate { UpdateVolumeVisual(); };

            _volTrack.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (_volTrack.CaptureMouse())
                {
                    _draggingVol = true;
                }
                SetVolumeFromPoint(e.GetPosition(_volTrackInner));
            };
            _volTrack.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_draggingVol)
                {
                    if (e.LeftButton != MouseButtonState.Pressed)
                    {
                        _draggingVol = false;
                        _volTrack.ReleaseMouseCapture();
                        return;
                    }
                    SetVolumeFromPoint(e.GetPosition(_volTrackInner));
                }
            };
            _volTrack.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (_draggingVol)
                {
                    e.Handled = true;
                    _draggingVol = false;
                    _volTrack.ReleaseMouseCapture();
                    QueueVolumeWrite(_currentVolPct);
                }
            };
            _volTrack.LostMouseCapture += delegate
            {
                if (_draggingVol)
                {
                    _draggingVol = false;
                    QueueVolumeWrite(_currentVolPct);
                }
            };
            _volTrack.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                e.Handled = true;
                AdjustVolumeFromControlCenter(e.Delta > 0 ? 4 : -4);
            };

            Grid.SetColumn(_volTrack, 2);
            volControlRow.Children.Add(_volTrack);
            volStack.Children.Add(volControlRow);

            // Inline Audio Output Device Switcher (collapsed until audio devices load)
            _audioDeviceSection = new StackPanel
            {
                Margin = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _audioDeviceSection.Children.Add(new Border
            {
                Height = 1,
                Background = BrushDivider,
                Margin = new Thickness(0, 0, 0, 5)
            });

            Grid devRow = new Grid();
            devRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            devRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            devRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _audioDeviceGlyph = new TextBlock
            {
                Text = "\uE7F5",
                FontFamily = IconFont,
                FontSize = 11.5,
                Foreground = BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            Grid.SetColumn(_audioDeviceGlyph, 0);
            devRow.Children.Add(_audioDeviceGlyph);

            _audioDeviceNameText = new TextBlock
            {
                Text = "",
                Foreground = BrushTextSecondary,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(_audioDeviceNameText, 1);
            devRow.Children.Add(_audioDeviceNameText);

            _audioChevronPath = new Path
            {
                Data = GeomChevronDown,
                Width = 10,
                Height = 9,
                Stretch = Stretch.Uniform,
                Stroke = BrushTextSecondary,
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 1, 0)
            };
            Grid.SetColumn(_audioChevronPath, 2);
            devRow.Children.Add(_audioChevronPath);

            _audioDeviceHeaderBtn = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = Brushes.Transparent,
                Padding = new Thickness(4, 4, 4, 4),
                Cursor = Cursors.Hand,
                Child = devRow
            };
            bool devHeaderPressed = false;
            _audioDeviceHeaderBtn.MouseEnter += delegate { _audioDeviceHeaderBtn.Background = BrushInsetRowHover; };
            _audioDeviceHeaderBtn.MouseLeave += delegate
            {
                devHeaderPressed = false;
                _audioDeviceHeaderBtn.Background = Brushes.Transparent;
            };
            _audioDeviceHeaderBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                devHeaderPressed = true;
                _audioDeviceHeaderBtn.Background = BrushInsetRowPressed;
            };
            _audioDeviceHeaderBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (devHeaderPressed)
                {
                    e.Handled = true;
                    devHeaderPressed = false;
                    _audioDeviceHeaderBtn.Background = _audioDeviceHeaderBtn.IsMouseOver ? BrushInsetRowHover : Brushes.Transparent;
                    SetAudioDeviceListExpanded(!_audioListExpanded, true);
                    if (_audioListExpanded) RefreshAudioDevicesAsync();
                }
            };
            _audioDeviceSection.Children.Add(_audioDeviceHeaderBtn);

            _audioDeviceListPanel = new StackPanel();
            ScrollViewer devScroll = new ScrollViewer
            {
                MaxHeight = 144,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _audioDeviceListPanel
            };
            _audioDeviceListBorder = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = BrushInsetBg,
                BorderBrush = BrushDivider,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 5, 0, 1),
                Visibility = Visibility.Collapsed,
                Child = devScroll
            };
            _audioDeviceSection.Children.Add(_audioDeviceListBorder);
            volStack.Children.Add(_audioDeviceSection);

            volCard.Child = volStack;
            return volCard;
        }

        private Border BuildMediaCard()
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _mediaBadgeIcon = new Path
            {
                Data = GeomMusicNote,
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                Stroke = BrushTextSecondary,
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _mediaBadge = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(8),
                Background = BrushMediaBadgeIdle,
                VerticalAlignment = VerticalAlignment.Center,
                Child = _mediaBadgeIcon
            };
            Grid.SetColumn(_mediaBadge, 0);
            row.Children.Add(_mediaBadge);

            StackPanel infoStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(9, 0, 8, 0)
            };
            _mediaTitleText = new TextBlock
            {
                Text = Strings.T("媒体控制", "Media"),
                Foreground = BrushTextPrimary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _mediaSourceText = new TextBlock
            {
                Text = Strings.T("未在播放", "Not Playing"),
                Foreground = BrushTextSecondary,
                FontSize = 10,
                Margin = new Thickness(0, 1, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            infoStack.Children.Add(_mediaTitleText);
            infoStack.Children.Add(_mediaSourceText);
            Grid.SetColumn(infoStack, 1);
            row.Children.Add(infoStack);

            StackPanel controls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _mediaPrevBtn = MakeMediaButton(GeomMediaPrev, 11, 11, delegate { SendMediaCommandAsync(SystemControls.SendMediaPrevious); });
            _mediaPlayBtn = MakeMediaButton(GeomMediaPlayPause, 12.5, 11, delegate { SendMediaCommandAsync(SystemControls.SendMediaPlayPause); });
            _mediaNextBtn = MakeMediaButton(GeomMediaNext, 11, 11, delegate { SendMediaCommandAsync(SystemControls.SendMediaNext); });
            _mediaPlayBtn.Margin = new Thickness(2, 0, 2, 0);

            controls.Children.Add(_mediaPrevBtn);
            controls.Children.Add(_mediaPlayBtn);
            controls.Children.Add(_mediaNextBtn);
            Grid.SetColumn(controls, 2);
            row.Children.Add(controls);

            Border card = new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = BrushTileNormal,
                BorderBrush = BrushTileBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(10, 8, 9, 8),
                Margin = new Thickness(0, 8, 0, 0),
                Child = row
            };
            return card;
        }

        private Border MakeMediaButton(Geometry iconGeometry, double iconW, double iconH, Action onClick)
        {
            Path icon = new Path
            {
                Data = iconGeometry,
                Width = iconW,
                Height = iconH,
                Stretch = Stretch.Uniform,
                Fill = BrushTextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Border btn = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = icon
            };
            bool pressed = false;
            btn.MouseEnter += delegate { btn.Background = BrushMediaBtnHover; };
            btn.MouseLeave += delegate
            {
                pressed = false;
                btn.Background = Brushes.Transparent;
            };
            btn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                btn.Background = BrushMediaBtnPressed;
            };
            btn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    btn.Background = btn.IsMouseOver ? BrushMediaBtnHover : Brushes.Transparent;
                    onClick();
                }
            };
            return btn;
        }

        private Border BuildBatteryStrip()
        {
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _batGlyph = new TextBlock
            {
                Text = "\uE83F",
                FontFamily = IconFont,
                FontSize = 12,
                Foreground = BrushAccentGreen,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            _batPctText = new TextBlock
            {
                Text = "电池 --%",
                Foreground = BrushTextPrimary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            left.Children.Add(_batGlyph);
            left.Children.Add(_batPctText);
            Grid.SetColumn(left, 0);
            row.Children.Add(left);

            _batDetailText = new TextBlock
            {
                Text = "",
                Foreground = BrushTextSecondary,
                FontSize = 10.5,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(_batDetailText, 1);
            row.Children.Add(_batDetailText);

            Border card = new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = BrushTileNormal,
                BorderBrush = BrushTileBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 8, 0, 0),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                Child = row
            };
            AttachTileBehavior(card, delegate
            {
                Hide();
                SystemControls.OpenSettingsUri("ms-settings:powersleep");
            });
            return card;
        }

        private void AttachMuteButtonBehavior()
        {
            bool pressed = false;
            _muteBtn.MouseEnter += delegate { UpdateMuteButtonBrush(true); };
            _muteBtn.MouseLeave += delegate
            {
                pressed = false;
                _muteBtn.Opacity = 1.0;
                UpdateMuteButtonBrush(false);
            };
            _muteBtn.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                _muteBtn.Opacity = 0.82;
            };
            _muteBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                _muteBtn.Opacity = 1.0;
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    ToggleMuteFromControlCenter();
                }
            };
        }

        private void ToggleMuteFromControlCenter()
        {
            if (_isClosed) return;
            if (_currentMuted)
            {
                _currentMuted = false;
                if (_currentVolPct == 0) _currentVolPct = 20;
            }
            else if (_currentVolPct == 0)
            {
                _currentVolPct = 20;
                _currentMuted = false;
            }
            else
            {
                _currentMuted = true;
            }
            UpdateVolumeVisual();

            Interlocked.Increment(ref _volumeWriteGen);
            lock (_volCmdLock)
            {
                _pendingVolOps.Add(-1);
            }
            KickVolumeWorker();
        }

        private void AdjustVolumeFromControlCenter(int deltaPercent)
        {
            if (_isClosed) return;
            int next = _currentVolPct + deltaPercent;
            if (next < 0) next = 0;
            if (next > 100) next = 100;
            _currentVolPct = next;
            if (next == 0) _currentMuted = true;
            else if (deltaPercent > 0) _currentMuted = false;
            UpdateVolumeVisual();
            QueueVolumeWrite(next);
        }

        private bool HasPendingVolumeOps()
        {
            lock (_volCmdLock)
            {
                return _pendingVolOps.Count > 0;
            }
        }

        private void QueueVolumeWrite(int pct)
        {
            if (_isClosed) return;
            int clamped = pct < 0 ? 0 : (pct > 100 ? 100 : pct);
            Interlocked.Increment(ref _volumeWriteGen);
            lock (_volCmdLock)
            {
                int count = _pendingVolOps.Count;
                if (count > 0 && _pendingVolOps[count - 1] >= 0)
                {
                    _pendingVolOps[count - 1] = clamped;
                }
                else
                {
                    _pendingVolOps.Add(clamped);
                }
            }
            KickVolumeWorker();
        }

        private void KickVolumeWorker()
        {
            if (_isClosed) return;
            if (Interlocked.CompareExchange(ref _volumeWorkerRunning, 1, 0) != 0)
                return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool didAnyOp = false;
                try
                {
                    while (!_isClosed)
                    {
                        int op;
                        lock (_volCmdLock)
                        {
                            if (_pendingVolOps.Count == 0) break;
                            op = _pendingVolOps[0];
                            _pendingVolOps.RemoveAt(0);
                        }
                        didAnyOp = true;
                        if (op == -1)
                        {
                            SystemControls.ToggleMute();
                        }
                        else
                        {
                            SystemControls.SetVolumePercent(op);
                        }
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _volumeWorkerRunning, 0);
                }

                if (!_isClosed && HasPendingVolumeOps())
                {
                    KickVolumeWorker();
                    return;
                }

                if (!_isClosed && didAnyOp)
                {
                    int genAtRead = Volatile.Read(ref _volumeWriteGen);
                    int volPct;
                    bool muted;
                    bool hasVol = SystemControls.TryGetVolume(out volPct, out muted);
                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_isClosed) return;
                            if (hasVol && !_draggingVol && !HasPendingVolumeOps() && genAtRead == Volatile.Read(ref _volumeWriteGen))
                            {
                                _currentVolPct = volPct;
                                _currentMuted = muted;
                                UpdateVolumeVisual();
                            }
                            if (_onVolumeChanged != null) _onVolumeChanged();
                        });
                    }
                    catch { }
                }
            });
        }

        private void UpdateMuteButtonBrush(bool hovered)
        {
            bool active = !_currentMuted && _currentVolPct > 0;
            if (active)
                _muteBtn.Background = hovered ? BrushAccentBlueHover : BrushAccentBlue;
            else
                _muteBtn.Background = hovered ? BrushIconCircleInactiveHover : BrushIconCircleInactive;
        }

        private void AttachTileBehavior(Border tile, Action onClick)
        {
            _hoverTiles.Add(tile);
            bool pressed = false;
            tile.MouseEnter += delegate { tile.Background = BrushTileHover; };
            tile.MouseLeave += delegate
            {
                pressed = false;
                tile.Background = BrushTileNormal;
            };
            tile.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                pressed = true;
                tile.Background = BrushTilePressed;
            };
            tile.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (pressed)
                {
                    e.Handled = true;
                    pressed = false;
                    tile.Background = tile.IsMouseOver ? BrushTileHover : BrushTileNormal;
                    onClick();
                }
            };
        }

        // --- Brightness Slider Logic (Coalesced Async WMI / DDC-CI Writes) ---
        private void SetBrightnessFromPoint(Point pt)
        {
            double w = _brightTrackInner != null ? _brightTrackInner.ActualWidth : 0;
            if (w <= 0) return;
            double ratio = pt.X / w;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            int pct = (int)Math.Round(ratio * 100.0);

            _currentBrightPct = pct;
            UpdateBrightnessVisual();
            QueueBrightnessWrite(pct);
        }

        private void QueueBrightnessWrite(int pct)
        {
            if (_isClosed) return;
            Interlocked.Exchange(ref _pendingBrightness, pct);
            KickBrightnessWorker();
        }

        private void KickBrightnessWorker()
        {
            if (_isClosed) return;
            if (Interlocked.CompareExchange(ref _brightnessWorkerRunning, 1, 0) != 0)
                return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    while (!_isClosed)
                    {
                        int target = Interlocked.Exchange(ref _pendingBrightness, -1);
                        if (target < 0) break;
                        SystemControls.SetBrightness(target);
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _brightnessWorkerRunning, 0);
                }

                // Close race where a drag updated _pendingBrightness right before worker exited
                if (!_isClosed && Volatile.Read(ref _pendingBrightness) >= 0)
                {
                    KickBrightnessWorker();
                }
            });
        }

        private void UpdateBrightnessVisual()
        {
            if (_brightTrackInner == null || _brightFill == null || _brightThumb == null || _brightPctText == null)
                return;

            double innerW = _brightTrackInner.ActualWidth;
            if (innerW > 0)
            {
                double fillW = ComputeCapsuleFillWidth(innerW, _currentBrightPct, 22.5);
                _brightFill.Width = fillW;
                _brightThumb.Visibility = fillW >= 20.0 ? Visibility.Visible : Visibility.Collapsed;
            }
            _brightPctText.Text = _currentBrightPct + "%";
        }

        private void RefreshBrightnessAsync()
        {
            if (_isClosed || _draggingBright) return;
            if (Volatile.Read(ref _pendingBrightness) >= 0 || Volatile.Read(ref _brightnessWorkerRunning) != 0)
                return;
            if (Interlocked.CompareExchange(ref _refreshingBrightness, 1, 0) != 0)
                return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (_isClosed) return;
                    int pct;
                    bool supported = SystemControls.TryGetBrightness(out pct);
                    if (_isClosed) return;
                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_isClosed) return;
                            ApplyBrightnessState(supported, pct);
                        });
                    }
                    catch { }
                }
                finally
                {
                    Interlocked.Exchange(ref _refreshingBrightness, 0);
                }
            });
        }

        private void ApplyBrightnessState(bool supported, int pct)
        {
            if (_brightCard == null) return;
            bool visibilityChanged = (_brightnessSupported != supported);
            _brightnessSupported = supported;

            if (!supported)
            {
                _brightCard.Visibility = Visibility.Collapsed;
                if (visibilityChanged && IsVisible) ReclampPositionToScreen();
                return;
            }

            _brightCard.Visibility = Visibility.Visible;
            if (!_draggingBright && Volatile.Read(ref _pendingBrightness) < 0)
            {
                _currentBrightPct = pct;
                UpdateBrightnessVisual();
            }
            if (visibilityChanged && IsVisible)
            {
                ReclampPositionToScreen();
                UpdateBrightnessVisual();
            }
        }

        // --- Volume Slider & Inline Audio Output Switcher ---
        private void SetVolumeFromPoint(Point pt)
        {
            double w = _volTrackInner.ActualWidth;
            if (w <= 0) return;
            double ratio = pt.X / w;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            int pct = (int)Math.Round(ratio * 100.0);

            _currentVolPct = pct;
            _currentMuted = (pct == 0);
            UpdateVolumeVisual();
            QueueVolumeWrite(pct);
        }

        private void UpdateVolumeVisual()
        {
            double innerW = _volTrackInner != null ? _volTrackInner.ActualWidth : 0;
            int displayPct = _currentMuted ? 0 : _currentVolPct;

            if (innerW > 0)
            {
                double fillW = ComputeCapsuleFillWidth(innerW, displayPct, 22.5);
                _volFill.Width = fillW;
                _volThumb.Visibility = fillW >= 20.0 ? Visibility.Visible : Visibility.Collapsed;
            }

            _volPctText.Text = (_currentMuted || _currentVolPct == 0) ? Strings.T("静音", "Muted") : (_currentVolPct + "%");
            _muteGlyph.Text = (_currentMuted || _currentVolPct == 0) ? "\uE74F"
                : (_currentVolPct < 35 ? "\uE993" : (_currentVolPct < 70 ? "\uE994" : "\uE995"));
            _muteGlyph.Foreground = (_currentMuted || _currentVolPct == 0) ? BrushTextSecondary : Brushes.White;
            UpdateMuteButtonBrush(_muteBtn != null && _muteBtn.IsMouseOver);
        }

        private static string PickAudioDeviceGlyph(string deviceName)
        {
            if (!string.IsNullOrEmpty(deviceName))
            {
                if (deviceName.IndexOf("Headphone", StringComparison.OrdinalIgnoreCase) >= 0
                    || deviceName.IndexOf("Headset", StringComparison.OrdinalIgnoreCase) >= 0
                    || deviceName.IndexOf("AirPods", StringComparison.OrdinalIgnoreCase) >= 0
                    || deviceName.IndexOf("Earbud", StringComparison.OrdinalIgnoreCase) >= 0
                    || deviceName.IndexOf("耳机", StringComparison.OrdinalIgnoreCase) >= 0
                    || deviceName.IndexOf("耳麦", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "\uE7F6";
                }
            }
            return "\uE7F5";
        }

        private void SetAudioDeviceListExpanded(bool expanded, bool reclamp)
        {
            _audioListExpanded = expanded;
            if (_audioDeviceListBorder != null)
            {
                _audioDeviceListBorder.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_audioChevronPath != null)
            {
                _audioChevronPath.Data = expanded ? GeomChevronUp : GeomChevronDown;
            }
            if (reclamp && IsVisible)
            {
                ReclampPositionToScreen();
            }
        }

        private void RefreshAudioDevicesAsync()
        {
            if (_isClosed || Volatile.Read(ref _switchingAudioDevice) != 0) return;
            if (Interlocked.CompareExchange(ref _refreshingAudioDevices, 1, 0) != 0)
                return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (_isClosed || Volatile.Read(ref _switchingAudioDevice) != 0) return;
                    List<AudioOutputDevice> list = SystemControls.GetAudioOutputDevices();
                    if (_isClosed || Volatile.Read(ref _switchingAudioDevice) != 0) return;
                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_isClosed || Volatile.Read(ref _switchingAudioDevice) != 0) return;
                            ApplyAudioDevicesVisual(list);
                        });
                    }
                    catch { }
                }
                finally
                {
                    Interlocked.Exchange(ref _refreshingAudioDevices, 0);
                }
            });
        }

        private void ApplyAudioDevicesVisual(List<AudioOutputDevice> devices)
        {
            _audioDevices = devices ?? new List<AudioOutputDevice>();
            if (_audioDeviceSection == null || _audioDeviceListPanel == null) return;

            bool wasVisible = (_audioDeviceSection.Visibility == Visibility.Visible);
            if (_audioDevices.Count == 0)
            {
                _audioDeviceSection.Visibility = Visibility.Collapsed;
                if (_audioListExpanded) SetAudioDeviceListExpanded(false, false);
                if (wasVisible && IsVisible) ReclampPositionToScreen();
                return;
            }

            AudioOutputDevice active = _audioDevices[0];
            for (int i = 0; i < _audioDevices.Count; i++)
            {
                if (_audioDevices[i].IsDefault)
                {
                    active = _audioDevices[i];
                    break;
                }
            }

            _audioDeviceSection.Visibility = Visibility.Visible;
            _audioDeviceGlyph.Text = PickAudioDeviceGlyph(active.Name);
            _audioDeviceNameText.Text = active.Name;

            RebuildAudioDeviceRows();
            if (!wasVisible && IsVisible)
            {
                ReclampPositionToScreen();
            }
        }

        private void RebuildAudioDeviceRows()
        {
            if (_audioDeviceListPanel == null) return;
            _audioDeviceListPanel.Children.Clear();

            for (int i = 0; i < _audioDevices.Count; i++)
            {
                AudioOutputDevice dev = _audioDevices[i];
                if (dev == null) continue;

                Grid rowGrid = new Grid();
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                Border iconBadge = new Border
                {
                    Width = 22,
                    Height = 22,
                    CornerRadius = new CornerRadius(11),
                    Background = dev.IsDefault ? BrushAccentBlue : BrushIconCircleInactive,
                    Margin = new Thickness(0, 0, 8, 0),
                    Child = new TextBlock
                    {
                        Text = PickAudioDeviceGlyph(dev.Name),
                        FontFamily = IconFont,
                        FontSize = 10.5,
                        Foreground = dev.IsDefault ? Brushes.White : BrushTextSecondary,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                Grid.SetColumn(iconBadge, 0);
                rowGrid.Children.Add(iconBadge);

                TextBlock nameTb = new TextBlock
                {
                    Text = dev.Name,
                    Foreground = dev.IsDefault ? BrushTextPrimary : BrushTextSecondary,
                    FontSize = 11,
                    FontWeight = dev.IsDefault ? FontWeights.SemiBold : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(nameTb, 1);
                rowGrid.Children.Add(nameTb);

                if (dev.IsDefault)
                {
                    Path check = new Path
                    {
                        Data = GeomCheckmark,
                        Width = 10,
                        Height = 9,
                        Stretch = Stretch.Uniform,
                        Stroke = BrushAccentBlue,
                        StrokeThickness = 1.6,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        StrokeLineJoin = PenLineJoin.Round,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(6, 0, 2, 0)
                    };
                    Grid.SetColumn(check, 2);
                    rowGrid.Children.Add(check);
                }

                Border itemRow = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    Background = Brushes.Transparent,
                    Padding = new Thickness(5, 5, 6, 5),
                    Cursor = Cursors.Hand,
                    ToolTip = dev.Name,
                    Child = rowGrid
                };

                string deviceId = dev.Id;
                bool rowPressed = false;
                itemRow.MouseEnter += delegate { itemRow.Background = BrushInsetRowHover; };
                itemRow.MouseLeave += delegate
                {
                    rowPressed = false;
                    itemRow.Background = Brushes.Transparent;
                };
                itemRow.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    rowPressed = true;
                    itemRow.Background = BrushInsetRowPressed;
                };
                itemRow.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    if (rowPressed)
                    {
                        e.Handled = true;
                        rowPressed = false;
                        itemRow.Background = itemRow.IsMouseOver ? BrushInsetRowHover : Brushes.Transparent;
                        SwitchAudioDeviceAsync(deviceId);
                    }
                };

                _audioDeviceListPanel.Children.Add(itemRow);
            }
        }

        private void SwitchAudioDeviceAsync(string deviceId)
        {
            if (_isClosed || string.IsNullOrEmpty(deviceId)) return;
            if (Interlocked.CompareExchange(ref _switchingAudioDevice, 1, 0) != 0)
                return;

            // Optimistic UI update so switching feels immediate
            for (int i = 0; i < _audioDevices.Count; i++)
            {
                _audioDevices[i].IsDefault = string.Equals(_audioDevices[i].Id, deviceId, StringComparison.OrdinalIgnoreCase);
            }
            ApplyAudioDevicesVisual(_audioDevices);

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (_isClosed) return;
                    SystemControls.SetDefaultAudioOutputDevice(deviceId);
                    List<AudioOutputDevice> updated = SystemControls.GetAudioOutputDevices();
                    int volPct;
                    bool muted;
                    int genAtSwitch = Volatile.Read(ref _volumeWriteGen);
                    bool hasVol = SystemControls.TryGetVolume(out volPct, out muted);
                    if (_isClosed) return;

                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_isClosed) return;
                            ApplyAudioDevicesVisual(updated);
                            if (hasVol && !_draggingVol && !HasPendingVolumeOps() && genAtSwitch == Volatile.Read(ref _volumeWriteGen))
                            {
                                _currentVolPct = volPct;
                                _currentMuted = muted;
                                UpdateVolumeVisual();
                            }
                            if (_onVolumeChanged != null) _onVolumeChanged();
                        });
                    }
                    catch { }
                }
                finally
                {
                    Interlocked.Exchange(ref _switchingAudioDevice, 0);
                }
            });
        }

        // --- Media Card Async Detection & WM_APPCOMMAND Controls ---
        private void RefreshMediaAsync()
        {
            if (_isClosed) return;
            if (Interlocked.CompareExchange(ref _refreshingMedia, 1, 0) != 0)
                return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (_isClosed) return;
                    ActiveMediaInfo info = SystemControls.DetectActiveMedia();
                    if (_isClosed) return;
                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_isClosed) return;
                            ApplyMediaVisual(info);
                        });
                    }
                    catch { }
                }
                finally
                {
                    Interlocked.Exchange(ref _refreshingMedia, 0);
                }
            });
        }

        private void ApplyMediaVisual(ActiveMediaInfo info)
        {
            _currentMedia = info;
            if (_mediaTitleText == null || _mediaSourceText == null || _mediaBadge == null || _mediaBadgeIcon == null)
                return;

            if (info != null && info.HasSource && !string.IsNullOrWhiteSpace(info.Title))
            {
                _mediaTitleText.Text = info.Title;
                _mediaSourceText.Text = !string.IsNullOrWhiteSpace(info.SourceApp)
                    ? info.SourceApp
                    : Strings.T("媒体控制", "Media");
                _mediaCard.ToolTip = info.Title + (string.IsNullOrWhiteSpace(info.SourceApp) ? "" : (" — " + info.SourceApp));
                _mediaBadge.Background = BrushAccentBlueTint;
                _mediaBadgeIcon.Stroke = BrushAccentBlue;
            }
            else
            {
                _mediaTitleText.Text = Strings.T("媒体控制", "Media");
                _mediaSourceText.Text = Strings.T("未在播放", "Not Playing");
                _mediaCard.ToolTip = null;
                _mediaBadge.Background = BrushMediaBadgeIdle;
                _mediaBadgeIcon.Stroke = BrushTextSecondary;
            }
        }

        private void SendMediaCommandAsync(Action command)
        {
            if (_isClosed || command == null) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (_isClosed) return;
                try { command(); } catch { }
                if (_isClosed) return;
                try
                {
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        if (!_isClosed && IsVisible && _mediaPostActionTimer != null)
                        {
                            _mediaPostActionTimer.Stop();
                            _mediaPostActionTimer.Start();
                        }
                    });
                }
                catch { }
            });
        }

        // --- Telemetry & Tile Helpers ---
        private void UpdateStatBarVisuals()
        {
            UpdateSingleStatBar(_cpuBarTrack, _cpuBarFill, _lastCpuPct);
            UpdateSingleStatBar(_ramBarTrack, _ramBarFill, _lastRamPct);
        }

        private static void UpdateSingleStatBar(Border track, Border fill, double pct)
        {
            if (track == null || fill == null) return;
            double w = track.ActualWidth;
            if (w <= 0) return;
            double clamped = pct < 0 ? 0 : (pct > 100 ? 100 : pct);
            fill.Width = clamped <= 0 ? 0 : Math.Max(4.0, w * (clamped / 100.0));
            if (clamped >= 88) fill.Background = BrushAccentHigh;
            else if (clamped >= 72) fill.Background = BrushAccentWarn;
            else fill.Background = BrushAccentBlue;
        }

        private Border MakeTile(out Border iconBg, out TextBlock glyphTb, string glyph, string title, string subtitle, out TextBlock titleTb, out TextBlock subTb, Action onClick)
        {
            glyphTb = new TextBlock
            {
                Text = glyph,
                FontFamily = IconFont,
                FontSize = 12.5,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBg = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Background = BrushIconCircleInactive,
                Margin = new Thickness(0, 0, 8, 0),
                Child = glyphTb
            };

            titleTb = new TextBlock
            {
                Text = title,
                Foreground = BrushTextPrimary,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold
            };
            subTb = new TextBlock
            {
                Text = subtitle,
                Foreground = BrushTextSecondary,
                FontSize = 10,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            StackPanel texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(titleTb);
            texts.Children.Add(subTb);

            Grid row = new Grid { VerticalAlignment = VerticalAlignment.Center };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(iconBg, 0);
            Grid.SetColumn(texts, 1);
            row.Children.Add(iconBg);
            row.Children.Add(texts);

            Border tile = new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = BrushTileNormal,
                BorderBrush = BrushTileBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(9, 8, 9, 8),
                Cursor = Cursors.Hand,
                Child = row
            };
            AttachTileBehavior(tile, onClick);
            return tile;
        }

        private Border MakeStatCard(string label, string val, string subLabel, out TextBlock valTb, out TextBlock subTb, out Border barTrack, out Border barFill, Action onClick)
        {
            TextBlock titleTb;
            Border card = MakeStatCard(label, val, subLabel, out titleTb, out valTb, out subTb, out barTrack, out barFill, onClick);
            titleTb.FontWeight = FontWeights.Medium;
            return card;
        }

        private Border MakeStatCard(string label, string val, string subLabel, out TextBlock titleTb, out TextBlock valTb, out TextBlock subTb, out Border barTrack, out Border barFill, Action onClick)
        {
            valTb = new TextBlock
            {
                Text = val,
                Foreground = BrushTextPrimary,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            titleTb = new TextBlock
            {
                Text = label,
                Foreground = BrushTextSecondary,
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid topRow = new Grid();
            topRow.Children.Add(titleTb);
            topRow.Children.Add(valTb);

            subTb = new TextBlock
            {
                Text = subLabel ?? string.Empty,
                Foreground = BrushTextMuted,
                FontSize = 9.5,
                Margin = new Thickness(0, 1, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            StackPanel stack = new StackPanel();
            stack.Children.Add(topRow);
            stack.Children.Add(subTb);

            barFill = new Border
            {
                Height = 3,
                Width = 0,
                CornerRadius = new CornerRadius(1.5),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = BrushAccentBlue
            };
            barTrack = new Border
            {
                Height = 3,
                CornerRadius = new CornerRadius(1.5),
                Background = BrushStatBarTrack,
                Margin = new Thickness(0, 6, 0, 0),
                ClipToBounds = true,
                Child = barFill
            };
            barTrack.SizeChanged += delegate { UpdateStatBarVisuals(); };
            stack.Children.Add(barTrack);

            Border b = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = BrushTileNormal,
                BorderBrush = BrushTileBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(10, 7, 10, 8),
                Cursor = Cursors.Hand,
                Child = stack
            };
            AttachTileBehavior(b, onClick);
            return b;
        }

        private Border MakeMiniAction(string glyph, string label, out TextBlock labelTb, Action onClick)
        {
            StackPanel stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = glyph,
                FontFamily = IconFont,
                FontSize = 12.5,
                Foreground = BrushTextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 3)
            });
            labelTb = new TextBlock
            {
                Text = label,
                FontSize = 10,
                Foreground = BrushTextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            stack.Children.Add(labelTb);

            Border b = new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = BrushTileNormal,
                BorderBrush = BrushTileBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(4, 7, 4, 6),
                Cursor = Cursors.Hand,
                Child = stack
            };
            AttachTileBehavior(b, onClick);
            return b;
        }

        private void PositionOnTargetMonitor(bool useActualSize)
        {
            if (_isClosed) return;

            NativeMethods.DisplayMonitorInfo mon = _hasMonitor ? _lastMonitor : NativeMethods.GetPrimaryMonitor();
            bool hasValidPx = (mon.BoundsPx.right > mon.BoundsPx.left && mon.BoundsPx.bottom > mon.BoundsPx.top);
            double monScaleX = (mon.DpiX >= 48.0) ? (mon.DpiX / 96.0) : 1.0;
            double monScaleY = (mon.DpiY >= 48.0) ? (mon.DpiY / 96.0) : 1.0;

            double monW = hasValidPx
                ? ((mon.BoundsPx.right - mon.BoundsPx.left) / monScaleX)
                : (mon.WidthDip > 100.0 ? mon.WidthDip : SystemParameters.PrimaryScreenWidth);
            double monH = hasValidPx
                ? ((mon.BoundsPx.bottom - mon.BoundsPx.top) / monScaleY)
                : (mon.HeightDip > 100.0 ? mon.HeightDip : SystemParameters.PrimaryScreenHeight);

            double winW = (useActualSize && ActualWidth > 0.0) ? ActualWidth : Width;
            double winH = useActualSize ? ActualHeight : (ActualHeight > 0.0 ? ActualHeight : DesiredSize.Height);
            Point localPos = ComputeTopRightPosition(monW, monH, winW, winH, _menuBarHeight);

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

                if (!sameDpi || !mon.IsPrimary)
                {
                    int targetPxW = Math.Max(1, (int)Math.Round(winW * monScaleX));
                    int targetPxH = winH > 0.0 ? Math.Max(1, (int)Math.Round(winH * monScaleY)) : 0;
                    int padPxX = (int)Math.Round(4.0 * monScaleX);
                    int minPxLeft = mon.BoundsPx.left + padPxX;
                    int maxPxLeft = Math.Max(minPxLeft, mon.BoundsPx.right - targetPxW - padPxX);
                    int targetPxLeft = mon.BoundsPx.left + (int)Math.Round(localPos.X * monScaleX);
                    if (targetPxLeft < minPxLeft) targetPxLeft = minPxLeft;
                    if (targetPxLeft > maxPxLeft) targetPxLeft = maxPxLeft;

                    int minPxTop = mon.BoundsPx.top + (int)Math.Round((Math.Max(0.0, _menuBarHeight) + 2.0) * monScaleY);
                    int targetPxTop = mon.BoundsPx.top + (int)Math.Round(localPos.Y * monScaleY);
                    if (targetPxH > 0)
                    {
                        int maxPxTop = Math.Max(minPxTop, mon.BoundsPx.bottom - targetPxH - (int)Math.Round(8.0 * monScaleY));
                        if (targetPxTop > maxPxTop) targetPxTop = maxPxTop;
                    }
                    if (targetPxTop < minPxTop) targetPxTop = minPxTop;

                    NativeMethods.SetWindowPos(
                        hwnd,
                        NativeMethods.HWND_TOPMOST,
                        targetPxLeft,
                        targetPxTop,
                        0,
                        0,
                        NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOSIZE);
                    return;
                }
            }

            if (mon.IsPrimary)
            {
                Left = localPos.X;
                Top = localPos.Y;
            }
            else
            {
                Left = mon.LeftDip + localPos.X;
                Top = mon.TopDip + localPos.Y;
            }
        }

        private void ReclampPositionToScreen()
        {
            if (_isClosed || !IsVisible) return;
            UpdateLayout();
            PositionOnTargetMonitor(true);
        }

        public void ShowAtTopRight()
        {
            ShowAtTopRight(30.0, NativeMethods.GetPrimaryMonitor());
        }

        private void ResetInteractiveButtonVisuals()
        {
            for (int i = 0; i < _hoverTiles.Count; i++) _hoverTiles[i].Background = BrushTileNormal;
            if (_muteBtn != null) _muteBtn.Opacity = 1.0;
            if (_audioDeviceHeaderBtn != null) _audioDeviceHeaderBtn.Background = Brushes.Transparent;
            if (_mediaPrevBtn != null) _mediaPrevBtn.Background = Brushes.Transparent;
            if (_mediaPlayBtn != null) _mediaPlayBtn.Background = Brushes.Transparent;
            if (_mediaNextBtn != null) _mediaNextBtn.Background = Brushes.Transparent;
        }

        public void ShowAtTopRight(double menuBarHeight)
        {
            ShowAtTopRight(menuBarHeight, NativeMethods.GetPrimaryMonitor());
        }

        public void ShowAtTopRight(double menuBarHeight, NativeMethods.DisplayMonitorInfo monitor)
        {
            if (monitor.WidthDip <= 100.0 || monitor.HeightDip <= 100.0)
            {
                monitor = NativeMethods.GetPrimaryMonitor();
            }

            _menuBarHeight = menuBarHeight > 0 ? menuBarHeight : 30.0;
            _lastMonitor = monitor;
            _hasMonitor = true;
            ResetInteractiveButtonVisuals();

            RefreshValues(true);
            PositionOnTargetMonitor(false);

            Show();
            Activate();
            ReclampPositionToScreen();

            UpdateVolumeVisual();
            if (_brightnessSupported) UpdateBrightnessVisual();
            UpdateStatBarVisuals();
        }

        public void SyncVolumeFromExternal()
        {
            if (IsVisible && !_draggingVol)
            {
                RefreshVolumeOnly();
            }
        }

        private void RefreshVolumeOnly()
        {
            if (_isClosed || _draggingVol || HasPendingVolumeOps() || Volatile.Read(ref _volumeWorkerRunning) != 0)
                return;
            if (Interlocked.CompareExchange(ref _refreshingVolume, 1, 0) != 0)
                return;

            int genAtStart = Volatile.Read(ref _volumeWriteGen);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (_isClosed) return;
                    int volPct;
                    bool muted;
                    if (!SystemControls.TryGetVolume(out volPct, out muted)) return;
                    if (_isClosed) return;
                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_isClosed || _draggingVol || HasPendingVolumeOps() || genAtStart != Volatile.Read(ref _volumeWriteGen))
                                return;
                            _currentVolPct = volPct;
                            _currentMuted = muted;
                            UpdateVolumeVisual();
                        });
                    }
                    catch { }
                }
                finally
                {
                    Interlocked.Exchange(ref _refreshingVolume, 0);
                }
            });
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
            if (msg == NativeMethods.WM_DPICHANGED && !_isClosed && IsVisible)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
                {
                    if (!_isClosed && IsVisible)
                    {
                        ReclampPositionToScreen();
                    }
                });
            }
            return IntPtr.Zero;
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
            if (_liveTimer != null) _liveTimer.Stop();
            if (_mediaPostActionTimer != null) _mediaPostActionTimer.Stop();
            base.OnClosed(e);
        }

        private void RefreshConnectivityAsync()
        {
            if (_isClosed) return;
            if (Interlocked.CompareExchange(ref _refreshingConnectivity, 1, 0) != 0)
                return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (_isClosed) return;
                    bool netUp, isWifi;
                    string netName = SystemControls.GetNetworkStatus(out netUp, out isWifi);
                    bool btOn = SystemControls.IsBluetoothEnabled();
                    if (_isClosed) return;
                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate
                        {
                            if (_isClosed) return;
                            ApplyConnectivityVisual(netUp, isWifi, netName, btOn);
                        });
                    }
                    catch { }
                }
                finally
                {
                    Interlocked.Exchange(ref _refreshingConnectivity, 0);
                }
            });
        }

        private void ApplyConnectivityVisual(bool netUp, bool isWifi, string netName, bool btOn)
        {
            _lastNetIsWifi = netUp && isWifi;
            _wifiTitle.Text = !netUp ? Strings.T("网络", "Network") : (isWifi ? "Wi-Fi" : Strings.T("以太网", "Ethernet"));
            _wifiGlyph.Text = !netUp ? "\uE871" : (isWifi ? "\uE701" : "\uE839");
            string displayNet = !netUp
                ? Strings.T("未连接", "Not Connected")
                : (netName == "以太网" ? Strings.T("以太网", "Ethernet") : netName);
            _wifiSub.Text = displayNet;
            _wifiTile.ToolTip = !netUp
                ? Strings.T("网络: 未连接（点击打开网络设置）", "Network: Disconnected (click for Network Settings)")
                : (_wifiTitle.Text + ": " + displayNet);
            _wifiIconBg.Background = netUp ? BrushAccentBlue : BrushIconCircleInactive;
            _wifiGlyph.Foreground = netUp ? Brushes.White : BrushTextSecondary;

            _btIconBg.Background = btOn ? BrushAccentBlue : BrushIconCircleInactive;
            _btGlyph.Foreground = btOn ? Brushes.White : BrushTextSecondary;
            _btSub.Text = btOn ? Strings.T("已开启", "On") : Strings.T("已关闭", "Off");
            _btTile.ToolTip = btOn
                ? Strings.T("蓝牙: 已开启（点击打开蓝牙设置）", "Bluetooth: On (click for Bluetooth Settings)")
                : Strings.T("蓝牙: 已关闭（点击打开蓝牙设置）", "Bluetooth: Off (click for Bluetooth Settings)");
        }

        private void RefreshValues(bool refreshSlowHardware)
        {
            _monitor.Update();

            if (refreshSlowHardware)
            {
                RefreshConnectivityAsync();
                RefreshBrightnessAsync();
                RefreshAudioDevicesAsync();
            }
            RefreshMediaAsync();

            _lastCpuPct = Math.Round(_monitor.CpuPercent);
            _cpuVal.Text = _lastCpuPct + "%";
            if (_cpuSub != null)
            {
                _cpuSub.Text = _lastCpuPct >= 88
                    ? Strings.T("高负载", "High Load")
                    : (_lastCpuPct >= 72 ? Strings.T("较繁忙", "Busy") : Strings.T("运行平稳", "Normal"));
            }

            _lastRamPct = _monitor.MemoryPercent;
            _ramVal.Text = _monitor.MemoryPercent + "%";
            if (_ramSub != null && _monitor.TotalMemoryGB > 0.1)
            {
                _ramSub.Text = _monitor.UsedMemoryGB.ToString("0.0") + " / " + _monitor.TotalMemoryGB.ToString("0") + " GB";
            }
            UpdateStatBarVisuals();

            if (_batCard != null)
            {
                if (_monitor.HasBattery)
                {
                    _batCard.Visibility = Visibility.Visible;
                    _batPctText.Text = Strings.T("电池 ", "Battery ") + _monitor.BatteryPercent + "%";
                    if (_monitor.IsCharging)
                    {
                        _batGlyph.Foreground = BrushAccentGreen;
                        _batDetailText.Text = _monitor.BatteryPercent >= 100
                            ? Strings.T("已充满", "Fully Charged")
                            : (_monitor.IsActivelyCharging ? Strings.T("正在充电", "Charging") : Strings.T("已接通电源", "Plugged In"));
                    }
                    else if (_monitor.IsBatterySaver)
                    {
                        _batGlyph.Foreground = BrushAccentWarn;
                        string rem = SystemMonitor.FormatBatteryRemainingLocalized(_monitor.BatteryLifeSeconds);
                        _batDetailText.Text = rem != null
                            ? (Strings.T("节能 · ", "Saver · ") + rem)
                            : Strings.T("节能模式", "Battery Saver");
                    }
                    else
                    {
                        _batGlyph.Foreground = _monitor.BatteryPercent <= 15 ? BrushAccentHigh : BrushTextPrimary;
                        string rem = SystemMonitor.FormatBatteryRemainingLocalized(_monitor.BatteryLifeSeconds);
                        _batDetailText.Text = rem != null
                            ? (Strings.T("剩余 ", "") + rem + Strings.T("", " left"))
                            : Strings.T("使用电池", "On Battery");
                    }
                }
                else
                {
                    _batCard.Visibility = Visibility.Collapsed;
                }
            }

            RefreshVolumeOnly();
        }
    }
}
