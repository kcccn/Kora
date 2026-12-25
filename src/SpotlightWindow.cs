using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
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
    internal class SpotlightWindow : ReusableWindow
    {
        private class ResultRowVisual
        {
            public Border Row;
            public TextBlock Subtitle;
            public Border EnterBadge;
            public Border RecentBadge;
        }

        private class MruStats
        {
            public int Count;
            public long LastSeq;
        }

        private const double DefaultCardWidth = 640.0;
        private const double ShadowMarginH = 24.0;
        private const double DefaultWindowWidth = DefaultCardWidth + ShadowMarginH * 2.0;

        private static readonly Brush BrushCardBg = CreateCardBackground();
        private static readonly Brush BrushTopSpecular = CreateTopSpecularBrush();
        private static readonly SolidColorBrush BrushCardBorder = CreateFrozenBrush(0x42, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushDivider = CreateFrozenBrush(0x1E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSelectedRow = CreateFrozenBrush(0xBA, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushSelectedRowBorder = CreateFrozenBrush(0x44, 0x5A, 0xC8, 0xFA);
        private static readonly SolidColorBrush BrushTitle = CreateFrozenBrush(0xF8, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSubtitle = CreateFrozenBrush(0x90, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSubtitleSelected = CreateFrozenBrush(0xDC, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSearchIcon = CreateFrozenBrush(0xB8, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushPlaceholder = CreateFrozenBrush(0x5E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushCaret = CreateFrozenBrush(0xFF, 0x38, 0x98, 0xFF);
        private static readonly SolidColorBrush BrushSelectionBg = CreateFrozenBrush(0x70, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushSectionHeader = CreateFrozenBrush(0x7A, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushKeycapBg = CreateFrozenBrush(0x16, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushKeycapBorder = CreateFrozenBrush(0x28, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushKeycapText = CreateFrozenBrush(0x8E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushEnterBadgeBg = CreateFrozenBrush(0x2E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushEnterBadgeBorder = CreateFrozenBrush(0x4E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushEnterBadgeText = CreateFrozenBrush(0xF6, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushRecentBadgeBg = CreateFrozenBrush(0x1E, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushRecentBadgeBorder = CreateFrozenBrush(0x3E, 0x5A, 0xC8, 0xFA);
        private static readonly SolidColorBrush BrushRecentBadgeText = CreateFrozenBrush(0xD4, 0x64, 0xD2, 0xFF);
        private static readonly SolidColorBrush BrushClearNormal = CreateFrozenBrush(0x22, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushClearHover = CreateFrozenBrush(0x3A, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushClearGlyph = CreateFrozenBrush(0xD8, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFallbackBorder = CreateFrozenBrush(0x30, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFooterBg = CreateFrozenBrush(0x2A, 0x00, 0x00, 0x00);
        private static readonly SolidColorBrush BrushFooterBorder = CreateFrozenBrush(0x18, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushFooterText = CreateFrozenBrush(0x7C, 0xFF, 0xFF, 0xFF);
        private static readonly DropShadowEffect CardShadow = CreateCardShadow();
        private static readonly FontFamily FontMain = new FontFamily("Segoe UI, Microsoft YaHei UI");
        private static readonly FontFamily FontGlyph = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        private static readonly Dictionary<string, SolidColorBrush> AccentBrushCache =
            new Dictionary<string, SolidColorBrush>(StringComparer.OrdinalIgnoreCase);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Brush CreateCardBackground()
        {
            LinearGradientBrush bg = new LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(0, 1)
            };
            bg.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xF2, 0x1C, 0x20, 0x2C), 0.0));
            bg.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0xEE, 0x14, 0x17, 0x20), 1.0));
            bg.Freeze();
            return bg;
        }

        private static Brush CreateTopSpecularBrush()
        {
            LinearGradientBrush sheen = new LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(1, 0)
            };
            sheen.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.0));
            sheen.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF), 0.5));
            sheen.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0));
            sheen.Freeze();
            return sheen;
        }

        private static DropShadowEffect CreateCardShadow()
        {
            DropShadowEffect shadow = new DropShadowEffect
            {
                BlurRadius = 28,
                ShadowDepth = 8,
                Direction = 270,
                Opacity = 0.56,
                Color = Colors.Black
            };
            shadow.Freeze();
            return shadow;
        }

        private static SolidColorBrush GetAccentBrush(string hex)
        {
            string key = string.IsNullOrWhiteSpace(hex) ? "#3B82F6" : hex.Trim();
            SolidColorBrush cached;
            if (AccentBrushCache.TryGetValue(key, out cached)) return cached;

            System.Windows.Media.Color c = System.Windows.Media.Color.FromRgb(0x3B, 0x82, 0xF6);
            try
            {
                object parsed = ColorConverter.ConvertFromString(key);
                if (parsed is System.Windows.Media.Color) c = (System.Windows.Media.Color)parsed;
            }
            catch { }

            SolidColorBrush created = CreateFrozenBrush(0xEE, c.R, c.G, c.B);
            AccentBrushCache[key] = created;
            return created;
        }

        private List<AppEntry> _allApps;
        private List<AppEntry> _builtInCommands = new List<AppEntry>();
        private AppConfig _config;
        private KoraRuntimeActions _runtimeActions;
        private string _searchEngine = "bing";
        private string _hotkeyDisplayText = "Alt+Space";
        private string _lastPersistedMruSignature = "";
        private TextBox _searchBox;
        private TextBlock _placeholderText;
        private Border _clearButton;
        private Border _shortcutHint;
        private TextBlock _shortcutHintText;
        private TextBlock _sectionHeader;
        private ScrollViewer _resultsScroll;
        private StackPanel _resultsPanel;
        private Border _resultsDivider;
        private Border _footerBar;
        private TextBlock _footerPathText;
        private TextBlock _footerPrimaryLabel;
        private FrameworkElement _footerRevealHint;
        private TextBlock _footerRevealLabel;
        private TextBlock _footerSelectLabel;
        private TextBlock _footerCloseLabel;
        private List<AppEntry> _currentResults = new List<AppEntry>();
        private readonly List<ResultRowVisual> _resultRows = new List<ResultRowVisual>();
        private readonly Dictionary<string, MruStats> _mru = new Dictionary<string, MruStats>(StringComparer.OrdinalIgnoreCase);
        private long _mruSeq;
        private int _selectedIndex;
        private int _pressedIndex = -1;
        private int _renderGeneration;
        private bool _suppressSearch;
        private bool _isImeComposing;
        private bool _hasMouseAnchor;
        private System.Windows.Point _lastMousePos;
        private bool _showingEmptyQuery;
        private NativeMethods.DisplayMonitorInfo _targetMonitor;
        private bool _hasTargetMonitor;
        private HwndSource _hwndSource;
        private volatile bool _isClosed;

        public SpotlightWindow(List<AppEntry> allApps)
        {
            _allApps = allApps ?? new List<AppEntry>();

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = DefaultWindowWidth;
            SizeToContent = SizeToContent.Height;
            FontFamily = FontMain;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            BuildUI();
            RebuildBuiltInCommands();
            ReloadLanguage();

            Deactivated += delegate
            {
                if (IsVisible) Hide();
            };

            IsVisibleChanged += delegate
            {
                if (!IsVisible)
                {
                    // Cancel any in-flight background icon updates for hidden results
                    Interlocked.Increment(ref _renderGeneration);
                    _pressedIndex = -1;
                    _isImeComposing = false;
                }
            };

            PreviewKeyDown += OnPreviewKeyDown;
            MouseLeftButtonUp += delegate { _pressedIndex = -1; };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            try
            {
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
            catch { }
        }

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_DPICHANGED && !_isClosed && IsVisible && _hasTargetMonitor)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
                {
                    if (!_isClosed && IsVisible && _hasTargetMonitor)
                    {
                        ApplyCenteredBounds(_targetMonitor);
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

        private void BuildUI()
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = BrushCardBg,
                BorderBrush = BrushCardBorder,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(ShadowMarginH, 18, ShadowMarginH, 28),
                Effect = CardShadow,
                SnapsToDevicePixels = true
            };

            StackPanel main = new StackPanel();

            // Subtle top specular highlight along the frosted macOS glass edge
            Border topSheen = new Border
            {
                Height = 1,
                Margin = new Thickness(20, 0, 20, 0),
                Background = BrushTopSpecular,
                IsHitTestVisible = false
            };
            main.Children.Add(topSheen);

            // Search row
            Grid searchRow = new Grid { Margin = new Thickness(18, 12, 16, 11) };
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock mag = new TextBlock
            {
                Text = "\uE721",
                FontFamily = FontGlyph,
                FontSize = 19,
                Foreground = BrushSearchIcon,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 13, 0),
                IsHitTestVisible = false
            };
            Grid.SetColumn(mag, 0);
            searchRow.Children.Add(mag);

            // Layered placeholder + transparent TextBox
            Grid inputHost = new Grid { VerticalAlignment = VerticalAlignment.Center };

            _placeholderText = new TextBlock
            {
                Text = "聚焦搜索 / 搜索应用与系统工具…",
                FontSize = 18,
                Foreground = BrushPlaceholder,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsHitTestVisible = false
            };
            inputHost.Children.Add(_placeholderText);

            _searchBox = new TextBox
            {
                FontSize = 19,
                Foreground = Brushes.White,
                CaretBrush = BrushCaret,
                SelectionBrush = BrushSelectionBg,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _searchBox.TextChanged += delegate
            {
                UpdateSearchChrome();
                if (!_suppressSearch) UpdateResults();
            };
            _searchBox.LostKeyboardFocus += delegate
            {
                _isImeComposing = false;
                UpdateSearchChrome();
            };

            // Hide placeholder immediately while CJK IME inline composition is active
            TextCompositionManager.AddPreviewTextInputStartHandler(_searchBox, delegate(object s, TextCompositionEventArgs e)
            {
                _isImeComposing = e.TextComposition != null && !string.IsNullOrEmpty(e.TextComposition.CompositionText);
                UpdateSearchChrome();
            });
            TextCompositionManager.AddPreviewTextInputUpdateHandler(_searchBox, delegate(object s, TextCompositionEventArgs e)
            {
                _isImeComposing = e.TextComposition != null && !string.IsNullOrEmpty(e.TextComposition.CompositionText);
                UpdateSearchChrome();
            });
            TextCompositionManager.AddPreviewTextInputHandler(_searchBox, delegate
            {
                _isImeComposing = false;
                UpdateSearchChrome();
            });

            inputHost.Children.Add(_searchBox);
            Grid.SetColumn(inputHost, 1);
            searchRow.Children.Add(inputHost);

            // Right side: clear button while typing, shortcut badge while empty
            Grid rightSlot = new Grid
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };

            _shortcutHintText = new TextBlock
            {
                Text = _hotkeyDisplayText,
                FontSize = 10.5,
                FontWeight = FontWeights.Medium,
                Foreground = BrushKeycapText
            };
            _shortcutHint = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = BrushKeycapBg,
                BorderBrush = BrushKeycapBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(7, 3, 7, 3),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Child = _shortcutHintText
            };
            rightSlot.Children.Add(_shortcutHint);

            _clearButton = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = BrushClearNormal,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Visibility = Visibility.Collapsed,
                ToolTip = "清空搜索",
                Child = new TextBlock
                {
                    Text = "\uE711",
                    FontFamily = FontGlyph,
                    FontSize = 9.5,
                    Foreground = BrushClearGlyph,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            _clearButton.MouseEnter += delegate { _clearButton.Background = BrushClearHover; };
            _clearButton.MouseLeave += delegate { _clearButton.Background = BrushClearNormal; };
            _clearButton.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _isImeComposing = false;
                _searchBox.Text = "";
                _searchBox.Focus();
                Keyboard.Focus(_searchBox);
            };
            rightSlot.Children.Add(_clearButton);

            Grid.SetColumn(rightSlot, 2);
            searchRow.Children.Add(rightSlot);

            main.Children.Add(searchRow);

            _resultsDivider = new Border
            {
                Height = 1,
                Margin = new Thickness(16, 0, 16, 6),
                Background = BrushDivider,
                Visibility = Visibility.Collapsed
            };
            main.Children.Add(_resultsDivider);

            _sectionHeader = new TextBlock
            {
                Text = "快速访问",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushSectionHeader,
                Margin = new Thickness(18, 0, 18, 4),
                Visibility = Visibility.Collapsed
            };
            main.Children.Add(_sectionHeader);

            _resultsPanel = new StackPanel
            {
                Margin = new Thickness(8, 0, 8, 2)
            };
            _resultsScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 430,
                Content = _resultsPanel
            };
            main.Children.Add(_resultsScroll);

            // Compact macOS-style footer action hint bar
            _footerBar = BuildFooterBar();
            main.Children.Add(_footerBar);

            card.Child = main;
            Content = card;
        }

        private Border BuildFooterBar()
        {
            Grid footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _footerPathText = new TextBlock
            {
                Text = "",
                FontSize = 11,
                Foreground = BrushFooterText,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(_footerPathText, 0);
            footerGrid.Children.Add(_footerPathText);

            StackPanel hints = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            hints.Children.Add(CreateFooterHint("\u21B5", Strings.T("打开", "Open"), out _footerPrimaryLabel));

            _footerRevealHint = CreateFooterHint("Ctrl+\u21B5", Strings.T("打开位置", "Reveal"), out _footerRevealLabel);
            _footerRevealHint.Visibility = Visibility.Collapsed;
            hints.Children.Add(_footerRevealHint);

            hints.Children.Add(CreateFooterHint("\u2191\u2193", Strings.T("选择", "Select"), out _footerSelectLabel));
            hints.Children.Add(CreateFooterHint("Esc", Strings.T("关闭", "Close"), out _footerCloseLabel));

            Grid.SetColumn(hints, 1);
            footerGrid.Children.Add(hints);

            return new Border
            {
                Background = BrushFooterBg,
                BorderBrush = BrushFooterBorder,
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 17, 17),
                Padding = new Thickness(16, 6, 14, 7),
                Margin = new Thickness(0, 6, 0, 0),
                Visibility = Visibility.Collapsed,
                Child = footerGrid
            };
        }

        private static FrameworkElement CreateFooterHint(string keyText, string actionText, out TextBlock actionLabel)
        {
            StackPanel sp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };

            Border keycap = new Border
            {
                CornerRadius = new CornerRadius(4),
                Background = BrushKeycapBg,
                BorderBrush = BrushKeycapBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(4.5, 1, 4.5, 1),
                Margin = new Thickness(0, 0, 4, 0),
                Child = new TextBlock
                {
                    Text = keyText,
                    FontSize = 10,
                    FontWeight = FontWeights.Medium,
                    Foreground = BrushKeycapText
                }
            };
            sp.Children.Add(keycap);

            actionLabel = new TextBlock
            {
                Text = actionText,
                FontSize = 10.5,
                Foreground = BrushFooterText,
                VerticalAlignment = VerticalAlignment.Center
            };
            sp.Children.Add(actionLabel);
            return sp;
        }

        private void UpdateSearchChrome()
        {
            bool hasText = !string.IsNullOrEmpty(_searchBox.Text);
            if (_placeholderText != null)
            {
                _placeholderText.Visibility = (hasText || _isImeComposing) ? Visibility.Collapsed : Visibility.Visible;
            }
            if (_clearButton != null)
            {
                _clearButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_shortcutHint != null)
            {
                _shortcutHint.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        public void ApplyConfig(AppConfig cfg)
        {
            ApplyConfig(cfg, _runtimeActions);
        }

        public void ApplyConfig(AppConfig cfg, KoraRuntimeActions actions)
        {
            if (actions != null)
            {
                _runtimeActions = actions;
            }

            if (cfg != null)
            {
                _config = cfg.Clone();
                _searchEngine = string.IsNullOrWhiteSpace(cfg.SearchEngine) ? "bing" : cfg.SearchEngine.Trim();
                _hotkeyDisplayText = cfg.SpotlightHotkeyEnabled
                    ? NativeMethods.FormatHotkeyDisplay(cfg.SpotlightHotkeyModifiers, cfg.SpotlightHotkeyKey)
                    : Strings.T("快捷键已关闭", "Hotkey Off");
                if (string.IsNullOrEmpty(_hotkeyDisplayText))
                {
                    _hotkeyDisplayText = "Alt+Space";
                }

                string incomingMruSig = ComputeMruSignature(cfg.SpotlightMruKeys);
                if (!string.Equals(incomingMruSig, _lastPersistedMruSignature, StringComparison.Ordinal))
                {
                    SeedMruFromKeys(cfg.SpotlightMruKeys);
                    _lastPersistedMruSignature = incomingMruSig;
                }
            }

            ReloadLanguage();
        }

        public void ReloadLanguage()
        {
            RebuildBuiltInCommands();
            if (_placeholderText != null)
            {
                _placeholderText.Text = Strings.T("聚焦搜索 / 搜索应用、命令与路径…", "Spotlight Search — apps, commands, URLs…");
            }
            if (_clearButton != null)
            {
                _clearButton.ToolTip = Strings.T("清空搜索", "Clear search");
            }
            if (_shortcutHintText != null)
            {
                if (_config != null && !_config.SpotlightHotkeyEnabled)
                {
                    _shortcutHintText.Text = Strings.T("快捷键已关闭", "Hotkey Off");
                }
                else
                {
                    _shortcutHintText.Text = _hotkeyDisplayText;
                }
            }
            if (_footerRevealLabel != null) _footerRevealLabel.Text = Strings.T("打开位置", "Reveal");
            if (_footerSelectLabel != null) _footerSelectLabel.Text = Strings.T("选择", "Select");
            if (_footerCloseLabel != null) _footerCloseLabel.Text = Strings.T("关闭", "Close");

            if (IsVisible)
            {
                UpdateResults();
            }
        }

        internal static string BuildWebSearchUrl(string engine, string query)
        {
            string encoded = Uri.EscapeDataString((query ?? "").Trim());
            string norm = (engine ?? "").Trim().ToLowerInvariant();
            if (norm == "google") return "https://www.google.com/search?q=" + encoded;
            if (norm == "duckduckgo") return "https://duckduckgo.com/?q=" + encoded;
            if (norm == "baidu") return "https://www.baidu.com/s?wd=" + encoded;
            return "https://www.bing.com/search?q=" + encoded;
        }

        internal static string GetSearchEngineDisplayName(string engine)
        {
            string norm = (engine ?? "").Trim().ToLowerInvariant();
            if (norm == "google") return "Google";
            if (norm == "duckduckgo") return "DuckDuckGo";
            if (norm == "baidu") return Strings.T("百度", "Baidu");
            return "Bing";
        }

        internal static bool TryParseDirectUrl(string query, out string normalizedUrl)
        {
            normalizedUrl = null;
            if (string.IsNullOrWhiteSpace(query)) return false;
            string trimmed = query.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                if (char.IsWhiteSpace(trimmed[i])) return false;
            }
            if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                && !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            Uri uri;
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out uri) || uri == null)
            {
                return false;
            }
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (string.IsNullOrWhiteSpace(uri.Host)) return false;
            normalizedUrl = uri.AbsoluteUri;
            return true;
        }

        internal static bool TryResolveExistingLocalPath(string query, out string fullPath, out bool isDirectory)
        {
            fullPath = null;
            isDirectory = false;
            if (string.IsNullOrWhiteSpace(query)) return false;
            string trimmed = query.Trim();
            if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"')
            {
                trimmed = trimmed.Substring(1, trimmed.Length - 2).Trim();
            }
            // Restrict to local drive-letter paths (C:\...) so typing \\ never triggers SMB network stalls
            if (trimmed.Length < 3 || !char.IsLetter(trimmed[0]) || trimmed[1] != ':'
                || (trimmed[2] != '\\' && trimmed[2] != '/'))
            {
                return false;
            }
            try
            {
                if (Directory.Exists(trimmed))
                {
                    fullPath = Path.GetFullPath(trimmed);
                    isDirectory = true;
                    return true;
                }
                if (File.Exists(trimmed))
                {
                    fullPath = Path.GetFullPath(trimmed);
                    isDirectory = false;
                    return true;
                }
            }
            catch { }
            return false;
        }

        private void RebuildBuiltInCommands()
        {
            List<AppEntry> cmds = new List<AppEntry>();

            cmds.Add(new AppEntry
            {
                Name = Strings.T("Kora 设置", "Kora Settings"),
                Subtitle = Strings.T("打开 Kora 偏好设置、语言与快捷键", "Open Kora preferences, language & hotkeys"),
                Keywords = "kora settings preferences config shezhi pianhao 设置 偏好 配置",
                Glyph = "\uE713",
                AccentHex = "#0A84FF",
                IsSpecial = true,
                ActionLabel = Strings.T("运行", "Run"),
                CustomAction = delegate
                {
                    if (_runtimeActions != null && _runtimeActions.OpenSettingsTab != null)
                    {
                        _runtimeActions.OpenSettingsTab(0);
                    }
                }
            });

            cmds.Add(new AppEntry
            {
                Name = Strings.T("信任与恢复中心", "Trust Center & Restore Windows Taskbar"),
                Subtitle = Strings.T("查看系统状态或一键恢复 Windows 原生任务栏", "Inspect trust status or restore native Windows taskbar"),
                Keywords = "trust restore windows taskbar recovery safe mode xinren huifu renwulan 信任 恢复 任务栏 安全模式",
                Glyph = "\uEA18",
                AccentHex = "#30D158",
                IsSpecial = true,
                ActionLabel = Strings.T("运行", "Run"),
                CustomAction = delegate
                {
                    if (_runtimeActions != null && _runtimeActions.OpenSettingsTab != null)
                    {
                        _runtimeActions.OpenSettingsTab(2);
                    }
                }
            });

            cmds.Add(new AppEntry
            {
                Name = Strings.T("锁定屏幕", "Lock Screen"),
                Subtitle = Strings.T("立即锁定 Windows 会话", "Lock your Windows session now"),
                Keywords = "lock screen suoping suoding 锁屏 锁定屏幕",
                Glyph = "\uE72E",
                AccentHex = "#6366F1",
                IsSpecial = true,
                ActionLabel = Strings.T("运行", "Run"),
                CustomAction = delegate { SystemControls.LockScreen(); }
            });

            cmds.Add(new AppEntry
            {
                Name = Strings.T("睡眠", "Sleep"),
                Subtitle = Strings.T("让电脑进入睡眠模式", "Put this PC to sleep"),
                Keywords = "sleep suspend shuimian xiumian 睡眠 待机",
                Glyph = "\uE708",
                AccentHex = "#8B5CF6",
                IsSpecial = true,
                ActionLabel = Strings.T("运行", "Run"),
                CustomAction = delegate { SystemControls.SleepSystem(); }
            });

            cmds.Add(new AppEntry
            {
                Name = Strings.T("清空废纸篓", "Empty Trash"),
                Subtitle = Strings.T("清空 Windows 回收站（将弹出系统确认框）", "Empty Windows Recycle Bin (with confirmation)"),
                Keywords = "empty trash recycle bin qingkong feizhilou huishouzhan 清空废纸篓 清空回收站",
                Glyph = "\uE74D",
                AccentHex = "#EF4444",
                IsSpecial = true,
                ActionLabel = Strings.T("运行", "Run"),
                CustomAction = delegate
                {
                    Thread t = new Thread(delegate()
                    {
                        NativeMethods.EmptyRecycleBin(IntPtr.Zero);
                    });
                    t.IsBackground = true;
                    t.SetApartmentState(ApartmentState.STA);
                    t.Start();
                }
            });

            _builtInCommands = cmds;
        }

        private static string ComputeMruSignature(List<string> keys)
        {
            if (keys == null || keys.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < keys.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(keys[i]))
                {
                    sb.Append(keys[i].Trim().ToLowerInvariant()).Append('\n');
                }
            }
            return sb.ToString();
        }

        private void SeedMruFromKeys(List<string> keys)
        {
            _mru.Clear();
            _mruSeq = 0;
            if (keys == null || keys.Count == 0) return;

            int total = keys.Count;
            for (int i = 0; i < total; i++)
            {
                string key = keys[i];
                if (string.IsNullOrWhiteSpace(key)) continue;
                string trimmed = key.Trim();
                if (_mru.ContainsKey(trimmed)) continue;
                _mru[trimmed] = new MruStats
                {
                    Count = 1,
                    LastSeq = total - i
                };
            }
            _mruSeq = total;
        }

        internal List<string> ExportMruKeys(int maxCount)
        {
            List<KeyValuePair<string, long>> ordered = new List<KeyValuePair<string, long>>();
            foreach (KeyValuePair<string, MruStats> kv in _mru)
            {
                if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value != null)
                {
                    ordered.Add(new KeyValuePair<string, long>(kv.Key, kv.Value.LastSeq));
                }
            }
            ordered.Sort(delegate(KeyValuePair<string, long> a, KeyValuePair<string, long> b)
            {
                return b.Value.CompareTo(a.Value);
            });

            int limit = maxCount > 0 ? maxCount : 24;
            List<string> keys = new List<string>(Math.Min(limit, ordered.Count));
            for (int i = 0; i < ordered.Count && keys.Count < limit; i++)
            {
                keys.Add(ordered[i].Key);
            }
            return keys;
        }

        private void PersistMruKeys()
        {
            if (_runtimeActions == null || _runtimeActions.ApplyConfig == null) return;
            List<string> keys = ExportMruKeys(24);
            string sig = ComputeMruSignature(keys);
            if (string.Equals(sig, _lastPersistedMruSignature, StringComparison.Ordinal)) return;

            AppConfig baseCfg = (_runtimeActions.GetConfig != null ? _runtimeActions.GetConfig() : null) ?? _config;
            AppConfig next = baseCfg != null ? baseCfg.Clone() : new AppConfig();
            next.SpotlightMruKeys = keys;
            _lastPersistedMruSignature = sig;
            _config = next.Clone();
            try
            {
                _runtimeActions.ApplyConfig(next);
            }
            catch { }
        }

        public void SetApps(List<AppEntry> allApps)
        {
            _allApps = allApps ?? new List<AppEntry>();
            if (IsVisible) UpdateResults();
        }

        internal void RecordLaunch(AppEntry entry)
        {
            if (entry == null || entry.IsSpecial) return;
            string key = AppIndexer.GetEntryKey(entry);
            if (string.IsNullOrEmpty(key)) return;

            _mruSeq++;
            MruStats stats;
            if (!_mru.TryGetValue(key, out stats))
            {
                stats = new MruStats();
                _mru[key] = stats;
            }
            stats.Count++;
            stats.LastSeq = _mruSeq;
        }

        internal int GetMruBoost(AppEntry entry)
        {
            if (entry == null || entry.IsSpecial || _mru.Count == 0) return 0;
            string key = AppIndexer.GetEntryKey(entry);
            if (string.IsNullOrEmpty(key)) return 0;

            MruStats stats;
            if (!_mru.TryGetValue(key, out stats)) return 0;

            int freqBonus = Math.Min(6, stats.Count * 2);
            long age = _mruSeq - stats.LastSeq;
            int recencyBonus = age <= 1 ? 3 : (age <= 5 ? 2 : (age <= 14 ? 1 : 0));
            return Math.Min(9, freqBonus + recencyBonus);
        }

        private bool IsRecentApp(AppEntry entry)
        {
            if (entry == null || entry.IsSpecial || _mru.Count == 0) return false;
            string key = AppIndexer.GetEntryKey(entry);
            return !string.IsNullOrEmpty(key) && _mru.ContainsKey(key);
        }

        internal int ComputeEffectiveScore(AppEntry entry, string query)
        {
            int baseScore = ScoreAppMatch(entry, query);
            if (baseScore <= 0) return 0;
            int boosted = baseScore + GetMruBoost(entry);
            return baseScore < 100 ? Math.Min(99, boosted) : boosted;
        }

        private static NativeMethods.DisplayMonitorInfo ResolveTargetMonitorForCursor()
        {
            try
            {
                NativeMethods.POINT pt;
                if (NativeMethods.GetCursorPos(out pt))
                {
                    NativeMethods.DisplayMonitorInfo mon = NativeMethods.GetMonitorAtPoint(pt.X, pt.Y);
                    if (mon.WidthDip > 100.0 && mon.HeightDip > 100.0)
                    {
                        return mon;
                    }
                }
            }
            catch { }
            return NativeMethods.GetPrimaryMonitor();
        }

        internal static NativeMethods.POINT ComputeCenteredOriginPx(
            NativeMethods.DisplayMonitorInfo monitor,
            out double widthDip,
            out double maxResultsHeight)
        {
            double monScaleX = (monitor.DpiX >= 48.0 && !double.IsNaN(monitor.DpiX) && !double.IsInfinity(monitor.DpiX))
                ? (monitor.DpiX / 96.0)
                : 1.0;
            double monScaleY = (monitor.DpiY >= 48.0 && !double.IsNaN(monitor.DpiY) && !double.IsInfinity(monitor.DpiY))
                ? (monitor.DpiY / 96.0)
                : 1.0;

            NativeMethods.RECT workPx = (monitor.WorkAreaPx.right > monitor.WorkAreaPx.left && monitor.WorkAreaPx.bottom > monitor.WorkAreaPx.top)
                ? monitor.WorkAreaPx
                : monitor.BoundsPx;

            double workW = (workPx.right > workPx.left) ? ((workPx.right - workPx.left) / monScaleX) : 1280.0;
            double workH = (workPx.bottom > workPx.top) ? ((workPx.bottom - workPx.top) / monScaleY) : 720.0;

            Rect local = ComputeCenteredLayout(new Rect(0.0, 0.0, workW, workH), out maxResultsHeight);
            widthDip = local.Width;

            NativeMethods.POINT originPx = new NativeMethods.POINT();
            originPx.X = workPx.left + (int)Math.Round(local.Left * monScaleX);
            originPx.Y = workPx.top + (int)Math.Round(local.Top * monScaleY);
            return originPx;
        }

        internal static Rect ComputeCenteredLayout(Rect workArea, out double maxResultsHeight)
        {
            double workLeft = workArea.Left;
            double workTop = workArea.Top;
            double workW = workArea.Width > 100.0 ? workArea.Width : 1280.0;
            double workH = workArea.Height > 100.0 ? workArea.Height : 720.0;

            double width = Math.Min(DefaultWindowWidth, Math.Max(360.0, workW - 16.0));
            double desiredLeft = workLeft + (workW - width) / 2.0;
            double left = Math.Max(workLeft + 8.0, Math.Min(workLeft + workW - width - 8.0, desiredLeft));

            double minTop = workTop + 36.0;
            double maxTop = Math.Max(minTop, workTop + workH - 360.0);
            double top = Math.Max(minTop, Math.Min(workTop + workH * 0.16, maxTop));

            maxResultsHeight = Math.Max(160.0, Math.Min(430.0, (workTop + workH) - top - 156.0));
            return new Rect(left, top, width, 0.0);
        }

        private void ApplyCenteredBounds(NativeMethods.DisplayMonitorInfo monitor)
        {
            double widthDip;
            double maxResultsHeight;
            NativeMethods.POINT originPx = ComputeCenteredOriginPx(monitor, out widthDip, out maxResultsHeight);

            Width = widthDip;
            if (_resultsScroll != null)
            {
                _resultsScroll.MaxHeight = maxResultsHeight;
            }

            double monScaleX = (monitor.DpiX >= 48.0) ? (monitor.DpiX / 96.0) : 1.0;
            double monScaleY = (monitor.DpiY >= 48.0) ? (monitor.DpiY / 96.0) : 1.0;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            PresentationSource src = PresentationSource.FromVisual(this);

            if (hwnd != IntPtr.Zero && src != null && src.CompositionTarget != null)
            {
                Matrix toDevice = src.CompositionTarget.TransformToDevice;
                bool sameDpi = Math.Abs(toDevice.M11 - monScaleX) < 0.02 && Math.Abs(toDevice.M22 - monScaleY) < 0.02;
                if (sameDpi)
                {
                    Matrix fromDevice = src.CompositionTarget.TransformFromDevice;
                    Left = Math.Round(originPx.X * fromDevice.M11);
                    Top = Math.Round(originPx.Y * fromDevice.M22);
                }
                else
                {
                    NativeMethods.MoveWindowOriginPhysical(hwnd, originPx.X, originPx.Y);
                }
                return;
            }

            if (hwnd != IntPtr.Zero)
            {
                NativeMethods.MoveWindowOriginPhysical(hwnd, originPx.X, originPx.Y);
                return;
            }

            // Before first HWND creation, convert physical origin against primary/system DPI
            // so CreateWindowEx places Spotlight directly on the target monitor.
            NativeMethods.DisplayMonitorInfo primary = NativeMethods.GetPrimaryMonitor();
            NativeMethods.RECT originRect = new NativeMethods.RECT();
            originRect.left = originPx.X;
            originRect.top = originPx.Y;
            double initLeft;
            double initTop;
            NativeMethods.ComputeOriginDipForDpi(originRect, primary.DpiX, primary.DpiY, out initLeft, out initTop);
            Left = Math.Round(initLeft);
            Top = Math.Round(initTop);
        }

        public void ShowCentered()
        {
            if (_isClosed) return;
            _targetMonitor = ResolveTargetMonitorForCursor();
            _hasTargetMonitor = (_targetMonitor.WidthDip > 100.0 && _targetMonitor.HeightDip > 100.0);

            ApplyCenteredBounds(_targetMonitor);

            // Avoid double UpdateResults() when clearing non-empty previous search text
            _isImeComposing = false;
            _suppressSearch = true;
            try { _searchBox.Text = ""; }
            finally { _suppressSearch = false; }
            UpdateSearchChrome();
            UpdateResults();

            Show();
            UpdateLayout();
            // Re-clamp with live PresentationSource DPI transform after first show or cross-monitor move
            ApplyCenteredBounds(_targetMonitor);
            Activate();
            _searchBox.Focus();
            Keyboard.Focus(_searchBox);

            // Reinforce focus after HWND activation completes when opened from global Alt+Space hotkey
            Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)delegate
            {
                if (!_isClosed && IsVisible && _searchBox != null)
                {
                    _searchBox.Focus();
                    Keyboard.Focus(_searchBox);
                }
            });
        }

        internal List<AppEntry> BuildRankedResultsForQuery(string rawQuery)
        {
            string q = (rawQuery ?? "").Trim();
            List<AppEntry> results = new List<AppEntry>();

            if (string.IsNullOrEmpty(q))
            {
                // Show recently launched apps first (sorted by most recent), then fill with top quick apps
                HashSet<string> addedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (_mru.Count > 0)
                {
                    List<KeyValuePair<long, AppEntry>> recents = new List<KeyValuePair<long, AppEntry>>();
                    for (int i = 0; i < _allApps.Count; i++)
                    {
                        AppEntry a = _allApps[i];
                        string key = AppIndexer.GetEntryKey(a);
                        MruStats stats;
                        if (!string.IsNullOrEmpty(key) && _mru.TryGetValue(key, out stats))
                        {
                            recents.Add(new KeyValuePair<long, AppEntry>(stats.LastSeq, a));
                        }
                    }
                    recents.Sort(delegate(KeyValuePair<long, AppEntry> x, KeyValuePair<long, AppEntry> y)
                    {
                        return y.Key.CompareTo(x.Key);
                    });
                    for (int i = 0; i < recents.Count && results.Count < 6; i++)
                    {
                        string key = AppIndexer.GetEntryKey(recents[i].Value);
                        if (addedKeys.Add(key))
                        {
                            results.Add(recents[i].Value);
                        }
                    }
                }

                for (int i = 0; i < _allApps.Count && results.Count < 6; i++)
                {
                    AppEntry a = _allApps[i];
                    string key = AppIndexer.GetEntryKey(a);
                    if (string.IsNullOrEmpty(key) || addedKeys.Add(key))
                    {
                        results.Add(a);
                    }
                }
                return results;
            }

            string directUrl;
            string localPath;
            bool localIsDir;
            if (TryParseDirectUrl(q, out directUrl))
            {
                string capturedUrl = directUrl;
                results.Add(new AppEntry
                {
                    Name = Strings.T("打开网址: ", "Open URL: ") + directUrl,
                    Subtitle = Strings.T("在默认浏览器中直接打开", "Open directly in default browser"),
                    Glyph = "\uE774",
                    AccentHex = "#0EA5E9",
                    IsSpecial = true,
                    ActionLabel = Strings.T("打开", "Open"),
                    CustomAction = delegate
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo(capturedUrl);
                            psi.UseShellExecute = true;
                            Process.Start(psi);
                        }
                        catch { }
                    }
                });
            }
            else if (TryResolveExistingLocalPath(q, out localPath, out localIsDir))
            {
                string capturedPath = localPath;
                bool capturedDir = localIsDir;
                results.Add(new AppEntry
                {
                    Name = (localIsDir ? Strings.T("打开文件夹: ", "Open Folder: ") : Strings.T("打开文件: ", "Open File: ")) + localPath,
                    Subtitle = localIsDir
                        ? Strings.T("在文件资源管理器中打开", "Open in File Explorer")
                        : Strings.T("使用默认应用打开本地文件", "Open local file with default app"),
                    Path = localPath,
                    ResolvedTarget = localPath,
                    Glyph = localIsDir ? "\uE8B7" : "\uE8A5",
                    AccentHex = "#38BDF8",
                    IsSpecial = true,
                    ActionLabel = Strings.T("打开", "Open"),
                    CustomAction = delegate
                    {
                        try
                        {
                            if (capturedDir)
                            {
                                Process.Start(NativeMethods.GetSystemExePath("explorer.exe"), "\"" + capturedPath.Replace("\"", "") + "\"");
                            }
                            else
                            {
                                ProcessStartInfo psi = new ProcessStartInfo(capturedPath);
                                psi.UseShellExecute = true;
                                Process.Start(psi);
                            }
                        }
                        catch { }
                    }
                });
            }

            List<KeyValuePair<int, AppEntry>> scored = new List<KeyValuePair<int, AppEntry>>();
            for (int i = 0; i < _allApps.Count; i++)
            {
                AppEntry a = _allApps[i];
                int score = ComputeEffectiveScore(a, q);
                if (score > 0)
                {
                    scored.Add(new KeyValuePair<int, AppEntry>(score, a));
                }
            }

            for (int i = 0; i < _builtInCommands.Count; i++)
            {
                AppEntry cmd = _builtInCommands[i];
                int score = ScoreAppMatch(cmd, q);
                if (score > 0)
                {
                    scored.Add(new KeyValuePair<int, AppEntry>(score, cmd));
                }
            }

            scored.Sort(delegate(KeyValuePair<int, AppEntry> x, KeyValuePair<int, AppEntry> y)
            {
                int cmp = y.Key.CompareTo(x.Key);
                if (cmp != 0) return cmp;
                int lenCmp = (x.Value.Name ?? "").Length.CompareTo((y.Value.Name ?? "").Length);
                if (lenCmp != 0) return lenCmp;
                return string.Compare(x.Value.Name, y.Value.Name, StringComparison.OrdinalIgnoreCase);
            });

            for (int i = 0; i < scored.Count && results.Count < 8; i++)
            {
                results.Add(scored[i].Value);
            }

            string searchUrl = BuildWebSearchUrl(_searchEngine, q);
            string engineName = GetSearchEngineDisplayName(_searchEngine);
            results.Add(new AppEntry
            {
                Name = Strings.T("搜索网页: ", "Search Web: ") + q,
                Subtitle = Strings.T("使用 " + engineName + " 在默认浏览器中搜索", "Search with " + engineName + " in default browser"),
                Glyph = "\uE774",
                AccentHex = "#0EA5E9",
                IsSpecial = true,
                ActionLabel = Strings.T("搜索", "Search"),
                CustomAction = delegate
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(searchUrl);
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                    catch { }
                }
            });

            return results;
        }

        private void UpdateResults()
        {
            string q = (_searchBox.Text ?? "").Trim();
            _showingEmptyQuery = string.IsNullOrEmpty(q);
            _currentResults = BuildRankedResultsForQuery(q);
            _selectedIndex = 0;
            RenderResults();
        }

        private static bool IsWordDelimiter(char c)
        {
            return c == ' ' || c == '-' || c == '_' || c == '(' || c == '.' || c == '/';
        }

        private static int FindBestTokenMatchScore(string text, string query, int wordStartScore, int midWordScore)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return 0;
            int best = 0;
            int pos = 0;
            while (pos < text.Length)
            {
                int idx = text.IndexOf(query, pos, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) break;
                if (idx == 0 || IsWordDelimiter(text[idx - 1]))
                {
                    return wordStartScore;
                }
                if (midWordScore > best) best = midWordScore;
                pos = idx + 1;
            }
            return best;
        }

        private static int ScoreMultiTokenQuery(string name, string proc, string kw, string query)
        {
            string[] tokens = query.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 2) return 0;

            bool allWordStart = true;
            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i];
                int nameHit = FindBestTokenMatchScore(name, tok, 2, 1);
                int kwHit = FindBestTokenMatchScore(kw, tok, 2, 1);
                int procHit = FindBestTokenMatchScore(proc, tok, 2, 1);
                int bestHit = Math.Max(nameHit, Math.Max(kwHit, procHit));
                if (bestHit == 0 && tok.Length >= 2 && MatchInitialsIndex(name, tok) >= 0)
                {
                    bestHit = 1;
                }
                if (bestHit == 0) return 0;
                if (bestHit < 2) allWordStart = false;
            }

            return allWordStart ? 68 : 48;
        }

        internal static int ScoreAppMatch(AppEntry entry, string query)
        {
            if (entry == null || string.IsNullOrWhiteSpace(query)) return 0;
            query = query.Trim();
            string name = entry.Name ?? "";
            string proc = entry.ProcessName ?? "";
            string kw = entry.Keywords ?? "";

            if (string.Equals(name, query, StringComparison.OrdinalIgnoreCase)) return 100;
            if (!string.IsNullOrEmpty(proc) && string.Equals(proc, query, StringComparison.OrdinalIgnoreCase)) return 95;
            if (name.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 90;
            if (!string.IsNullOrEmpty(proc) && proc.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 82;

            // Scan all occurrences so a later word-start match is never shadowed by an earlier mid-word substring
            int nameScore = FindBestTokenMatchScore(name, query, 78, 64);
            int kwScore = FindBestTokenMatchScore(kw, query, 74, 56);
            int best = Math.Max(nameScore, kwScore);
            if (best > 0) return best;

            if (!string.IsNullOrEmpty(proc) && proc.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                return 52;

            // Compact no-space keyword token match for spaced queries (e.g. "vs code" -> "vscode", "we chat" -> "wechat")
            if (query.IndexOf(' ') > 0)
            {
                string compactSpaced = query.Replace(" ", "");
                if (compactSpaced.Length > 0)
                {
                    int compactKwScore = FindBestTokenMatchScore(kw, compactSpaced, 70, 52);
                    if (compactKwScore > 0) return compactKwScore;
                }

                // Multi-word AND query match (e.g. "visual code", "adobe photo", "tencent meet")
                int multiScore = ScoreMultiTokenQuery(name, proc, kw, query);
                if (multiScore > 0) return multiScore;
            }

            // Strict contiguous word-initials / camelCase acronym match (e.g. "vsc" -> "Visual Studio Code", "ps" -> "PowerShell")
            if (query.Length >= 2)
            {
                int initialsIdx = MatchInitialsIndex(name, query);
                if (initialsIdx == 0) return 50;
                if (initialsIdx > 0) return 46;
            }

            // Compact no-space name match (e.g. "visualstudio" -> "Visual Studio Code")
            string compactQuery = query.Replace(" ", "");
            if (compactQuery.Length > 0)
            {
                string compactName = name.Replace(" ", "");
                if (compactName.IndexOf(compactQuery, StringComparison.OrdinalIgnoreCase) >= 0)
                    return 44;
            }

            return 0;
        }

        internal static string ExtractInitials(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            char[] buf = new char[text.Length];
            int len = 0;
            bool atWordStart = true;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == ' ' || c == '-' || c == '_' || c == '.' || c == '(' || c == ')' || c == '/')
                {
                    atWordStart = true;
                    continue;
                }
                bool isCamelBoundary = i > 0 && char.IsUpper(c) && char.IsLower(text[i - 1]);
                if (atWordStart || isCamelBoundary)
                {
                    buf[len++] = char.ToLowerInvariant(c);
                    atWordStart = false;
                }
            }
            return new string(buf, 0, len);
        }

        internal static int MatchInitialsIndex(string text, string query)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query)) return -1;
            string initials = ExtractInitials(text);
            if (initials.Length < query.Length) return -1;
            return initials.IndexOf(query, StringComparison.OrdinalIgnoreCase);
        }

        private void ApplyRowSelectionStyle(ResultRowVisual visual, bool selected)
        {
            if (visual == null) return;
            visual.Row.Background = selected ? BrushSelectedRow : Brushes.Transparent;
            visual.Row.BorderBrush = selected ? BrushSelectedRowBorder : Brushes.Transparent;
            if (visual.Subtitle != null)
            {
                visual.Subtitle.Foreground = selected ? BrushSubtitleSelected : BrushSubtitle;
            }
            if (visual.EnterBadge != null)
            {
                visual.EnterBadge.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            }
            if (visual.RecentBadge != null)
            {
                visual.RecentBadge.Visibility = selected ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        private void UpdateFooterForSelection()
        {
            if (_footerBar == null) return;
            if (_currentResults.Count == 0 || _selectedIndex < 0 || _selectedIndex >= _currentResults.Count)
            {
                _footerBar.Visibility = Visibility.Collapsed;
                return;
            }

            _footerBar.Visibility = Visibility.Visible;
            AppEntry selected = _currentResults[_selectedIndex];
            bool canReveal = AppIndexer.CanRevealInExplorer(selected);

            if (_footerPrimaryLabel != null)
            {
                _footerPrimaryLabel.Text = !string.IsNullOrEmpty(selected.ActionLabel)
                    ? selected.ActionLabel
                    : (selected.IsSpecial ? Strings.T("搜索", "Search") : Strings.T("打开", "Open"));
            }
            if (_footerRevealHint != null)
            {
                _footerRevealHint.Visibility = canReveal ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_footerPathText != null)
            {
                string detail = "";
                if (selected.IsSpecial)
                {
                    if (!string.IsNullOrEmpty(selected.ResolvedTarget))
                    {
                        detail = selected.ResolvedTarget;
                    }
                    else if (!string.IsNullOrEmpty(selected.Subtitle))
                    {
                        detail = selected.Subtitle;
                    }
                    else
                    {
                        detail = GetSearchEngineDisplayName(_searchEngine) + Strings.T(" 网页搜索", " Web Search");
                    }
                }
                else if (!string.IsNullOrEmpty(selected.ResolvedTarget) && selected.ResolvedTarget.IndexOf(":\\", StringComparison.Ordinal) == 1)
                {
                    detail = selected.ResolvedTarget;
                }
                else if (!string.IsNullOrEmpty(selected.Path) && selected.Path.IndexOf(":\\", StringComparison.Ordinal) == 1
                    && string.IsNullOrEmpty(selected.Aumid))
                {
                    detail = selected.Path;
                }
                else if (!string.IsNullOrEmpty(selected.Subtitle))
                {
                    detail = selected.Subtitle;
                }
                _footerPathText.Text = detail;
            }
        }

        private void UpdateSelectionVisual(int newIndex)
        {
            if (newIndex < 0 || newIndex >= _resultRows.Count) return;
            if (_selectedIndex >= 0 && _selectedIndex < _resultRows.Count)
            {
                ApplyRowSelectionStyle(_resultRows[_selectedIndex], false);
            }
            _selectedIndex = newIndex;
            ApplyRowSelectionStyle(_resultRows[_selectedIndex], true);
            _resultRows[_selectedIndex].Row.BringIntoView();
            UpdateFooterForSelection();
        }

        private static Image CreateCrispIconImage(ImageSource source)
        {
            Image img = new Image
            {
                Source = source,
                Width = 32,
                Height = 32,
                Stretch = Stretch.Uniform,
                SnapsToDevicePixels = true
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        private void RenderResults()
        {
            int gen = Interlocked.Increment(ref _renderGeneration);
            _pressedIndex = -1;
            _hasMouseAnchor = false;
            _resultsPanel.Children.Clear();
            _resultRows.Clear();

            bool hasResults = _currentResults.Count > 0;
            _resultsDivider.Visibility = hasResults ? Visibility.Visible : Visibility.Collapsed;

            if (hasResults)
            {
                if (_showingEmptyQuery)
                {
                    bool hasRecentInList = false;
                    for (int i = 0; i < _currentResults.Count; i++)
                    {
                        if (IsRecentApp(_currentResults[i]))
                        {
                            hasRecentInList = true;
                            break;
                        }
                    }
                    _sectionHeader.Text = hasRecentInList
                        ? Strings.T("最近使用与快速访问", "Recent & Quick Access")
                        : Strings.T("快速访问", "Quick Access");
                }
                else
                {
                    bool hasNonWebHit = _currentResults.Count > 1
                        || (!_currentResults[0].IsSpecial)
                        || (_currentResults[0].ActionLabel != Strings.T("搜索", "Search"));
                    _sectionHeader.Text = hasNonWebHit
                        ? Strings.T("最佳匹配", "Top Hits")
                        : Strings.T("网页搜索", "Web Search");
                }
                _sectionHeader.Visibility = Visibility.Visible;
            }
            else
            {
                _sectionHeader.Visibility = Visibility.Collapsed;
            }

            for (int i = 0; i < _currentResults.Count; i++)
            {
                int index = i;
                AppEntry entry = _currentResults[i];
                bool selected = (i == _selectedIndex);
                bool showRecentTag = _showingEmptyQuery && IsRecentApp(entry);

                Border row = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(10, 7, 10, 7),
                    Margin = new Thickness(2, 1, 2, 1),
                    Cursor = Cursors.Hand
                };

                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                Border iconHost = new Border
                {
                    Width = 32,
                    Height = 32,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };

                ImageSource cachedIcon;
                bool iconAttempted = entry.GetIconState(out cachedIcon);

                if (cachedIcon != null && !entry.IsSpecial)
                {
                    iconHost.Child = CreateCrispIconImage(cachedIcon);
                }
                else
                {
                    iconHost.CornerRadius = new CornerRadius(9);
                    iconHost.Background = GetAccentBrush(entry.AccentHex);
                    iconHost.BorderBrush = BrushFallbackBorder;
                    iconHost.BorderThickness = new Thickness(1);
                    iconHost.Child = new TextBlock
                    {
                        Text = entry.Glyph ?? "\uE737",
                        FontFamily = FontGlyph,
                        FontSize = 15,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };

                    if (!entry.IsSpecial && !iconAttempted)
                    {
                        AppEntry capturedEntry = entry;
                        Border capturedHost = iconHost;
                        StaWorkQueue.Enqueue(delegate
                        {
                            if (Volatile.Read(ref _renderGeneration) != gen) return;
                            ImageSource loaded = AppIndexer.GetIconLazy(capturedEntry);
                            if (loaded != null && Volatile.Read(ref _renderGeneration) == gen)
                            {
                                try
                                {
                                    Dispatcher.BeginInvoke((Action)delegate
                                    {
                                        if (Volatile.Read(ref _renderGeneration) != gen) return;
                                        capturedHost.Background = Brushes.Transparent;
                                        capturedHost.BorderBrush = null;
                                        capturedHost.BorderThickness = new Thickness(0);
                                        capturedHost.CornerRadius = new CornerRadius(0);
                                        capturedHost.Child = CreateCrispIconImage(loaded);
                                    });
                                }
                                catch { }
                            }
                        });
                    }
                }
                Grid.SetColumn(iconHost, 0);
                g.Children.Add(iconHost);

                StackPanel texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                texts.Children.Add(new TextBlock
                {
                    Text = entry.Name,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = BrushTitle,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });

                TextBlock subTb = null;
                if (!string.IsNullOrEmpty(entry.Subtitle))
                {
                    subTb = new TextBlock
                    {
                        Text = entry.Subtitle,
                        FontSize = 11.5,
                        Foreground = selected ? BrushSubtitleSelected : BrushSubtitle,
                        Margin = new Thickness(0, 1, 0, 0),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    };
                    texts.Children.Add(subTb);
                }
                Grid.SetColumn(texts, 1);
                g.Children.Add(texts);

                // Right-side badges (Enter hint on selected row; subtle Recent pill on unselected MRU rows)
                Grid rightBadges = new Grid
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 0, 0)
                };

                Border recentBadge = null;
                if (showRecentTag)
                {
                    recentBadge = new Border
                    {
                        CornerRadius = new CornerRadius(5),
                        Background = BrushRecentBadgeBg,
                        BorderBrush = BrushRecentBadgeBorder,
                        BorderThickness = new Thickness(0.75),
                        Padding = new Thickness(6, 2, 6, 2),
                        VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock
                        {
                            Text = Strings.T("最近", "Recent"),
                            FontSize = 10,
                            FontWeight = FontWeights.Medium,
                            Foreground = BrushRecentBadgeText
                        }
                    };
                    rightBadges.Children.Add(recentBadge);
                }

                string enterLabel = !string.IsNullOrEmpty(entry.ActionLabel)
                    ? entry.ActionLabel
                    : (entry.IsSpecial ? Strings.T("搜索", "Search") : Strings.T("打开", "Open"));
                Border enterBadge = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Background = BrushEnterBadgeBg,
                    BorderBrush = BrushEnterBadgeBorder,
                    BorderThickness = new Thickness(0.75),
                    Padding = new Thickness(7, 2.5, 7, 2.5),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = enterLabel + " \u21B5",
                        FontSize = 10.5,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = BrushEnterBadgeText
                    }
                };
                rightBadges.Children.Add(enterBadge);

                Grid.SetColumn(rightBadges, 2);
                g.Children.Add(rightBadges);

                row.Child = g;

                ResultRowVisual visual = new ResultRowVisual
                {
                    Row = row,
                    Subtitle = subTb,
                    EnterBadge = enterBadge,
                    RecentBadge = recentBadge
                };
                ApplyRowSelectionStyle(visual, selected);

                // Only switch selection on genuine pointer motion so a stationary parked cursor never hijacks keyboard selection
                row.MouseMove += delegate(object s, MouseEventArgs e)
                {
                    System.Windows.Point pt = e.GetPosition(this);
                    if (!_hasMouseAnchor)
                    {
                        _lastMousePos = pt;
                        _hasMouseAnchor = true;
                        return;
                    }
                    if (Math.Abs(pt.X - _lastMousePos.X) >= 3.0 || Math.Abs(pt.Y - _lastMousePos.Y) >= 3.0)
                    {
                        _lastMousePos = pt;
                        if (_selectedIndex != index)
                        {
                            UpdateSelectionVisual(index);
                        }
                    }
                };
                row.MouseLeftButtonDown += delegate
                {
                    _pressedIndex = index;
                };
                row.MouseLeave += delegate
                {
                    if (_pressedIndex == index)
                    {
                        _pressedIndex = -1;
                    }
                };
                row.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    if (_pressedIndex == index)
                    {
                        _pressedIndex = -1;
                        e.Handled = true;
                        if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0)
                        {
                            RevealOrLaunchSelected(index);
                        }
                        else
                        {
                            ExecuteSelected(index);
                        }
                    }
                };

                _resultRows.Add(visual);
                _resultsPanel.Children.Add(row);
            }

            if (_resultsScroll != null)
            {
                _resultsScroll.ScrollToTop();
            }
            UpdateFooterForSelection();
        }

        private void NavigateSelection(int targetIndex)
        {
            if (_currentResults.Count == 0) return;
            _hasMouseAnchor = false;
            UpdateSelectionVisual(targetIndex);
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Never hijack keys while CJK IME composition/candidate window is active
            if (e.Key == Key.ImeProcessed || e.Key == Key.DeadCharProcessed) return;

            ModifierKeys mods = Keyboard.Modifiers;

            if (e.Key == Key.Escape)
            {
                Hide();
                e.Handled = true;
            }
            else if (e.Key == Key.Down
                || (e.Key == Key.Tab && (mods & ModifierKeys.Shift) == 0)
                || (mods == ModifierKeys.Control && (e.Key == Key.N || e.Key == Key.J)))
            {
                if (_currentResults.Count > 0)
                {
                    NavigateSelection((_selectedIndex + 1) % _currentResults.Count);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Up
                || (e.Key == Key.Tab && (mods & ModifierKeys.Shift) != 0)
                || (mods == ModifierKeys.Control && (e.Key == Key.P || e.Key == Key.K)))
            {
                if (_currentResults.Count > 0)
                {
                    NavigateSelection((_selectedIndex - 1 + _currentResults.Count) % _currentResults.Count);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.PageUp
                || (e.Key == Key.Home && (mods == ModifierKeys.Control || (mods == ModifierKeys.None && string.IsNullOrEmpty(_searchBox.Text)))))
            {
                if (_currentResults.Count > 0)
                {
                    NavigateSelection(0);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.PageDown
                || (e.Key == Key.End && (mods == ModifierKeys.Control || (mods == ModifierKeys.None && string.IsNullOrEmpty(_searchBox.Text)))))
            {
                if (_currentResults.Count > 0)
                {
                    NavigateSelection(_currentResults.Count - 1);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                if ((mods & (ModifierKeys.Control | ModifierKeys.Shift)) != 0)
                {
                    RevealOrLaunchSelected(_selectedIndex);
                }
                else
                {
                    ExecuteSelected(_selectedIndex);
                }
                e.Handled = true;
            }
        }

        private void ExecuteSelected(int index)
        {
            if (index < 0 || index >= _currentResults.Count) return;
            AppEntry entry = _currentResults[index];
            bool shouldPersistMru = !entry.IsSpecial;
            RecordLaunch(entry);
            if (shouldPersistMru)
            {
                PersistMruKeys();
            }
            Hide();
            AppIndexer.Launch(entry, false);
        }

        private void RevealOrLaunchSelected(int index)
        {
            if (index < 0 || index >= _currentResults.Count) return;
            AppEntry entry = _currentResults[index];
            if (AppIndexer.CanRevealInExplorer(entry))
            {
                Hide();
                AppIndexer.RevealInExplorer(entry);
                return;
            }
            ExecuteSelected(index);
        }
    }
}
