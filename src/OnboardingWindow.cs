using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Kora
{
    /// <summary>
    /// First-run macOS Sequoia-styled welcome sheet.
    /// Defaults strictly to Safe Mode (Keep Taskbar / zero OS mutations)
    /// and never mutates the supplied AppConfig unless explicitly confirmed.
    /// </summary>
    internal class OnboardingWindow : Window
    {
        private const uint MOD_ALT = NativeMethods.MOD_ALT;
        private const uint MOD_SHIFT = NativeMethods.MOD_SHIFT;
        private const uint VK_SPACE = NativeMethods.VK_SPACE;

        private static readonly FontFamily FontMain = new FontFamily("Segoe UI, Microsoft YaHei UI");

        // Opaque calm macOS Sequoia dark materials (zero background bleed-through)
        private static readonly Brush BrushSheetBg = CreateVerticalGradient(
            Color.FromRgb(0x20, 0x20, 0x22),
            Color.FromRgb(0x1C, 0x1C, 0x1E));
        private static readonly Brush BrushSheetBorder = CreateVerticalGradient(
            Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF),
            Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF));
        private static readonly Brush BrushTopSheen = CreateTopSheenBrush();

        private static readonly SolidColorBrush BrushCardFill = CreateFrozenBrush(0xFF, 0x26, 0x26, 0x29);
        private static readonly SolidColorBrush BrushCardHover = CreateFrozenBrush(0xFF, 0x2C, 0x2C, 0x30);
        private static readonly SolidColorBrush BrushCardSelectedFill = CreateFrozenBrush(0xFF, 0x24, 0x29, 0x33);
        private static readonly SolidColorBrush BrushCardHairline = CreateFrozenBrush(0x1C, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushInsetGroupBg = CreateFrozenBrush(0xFF, 0x28, 0x28, 0x2B);
        private static readonly SolidColorBrush BrushInsetBorder = CreateFrozenBrush(0x1A, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushRowDivider = CreateFrozenBrush(0x16, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushSegTrackBg = CreateFrozenBrush(0xFF, 0x1B, 0x1B, 0x1E);
        private static readonly SolidColorBrush BrushSegTrackBorder = CreateFrozenBrush(0x14, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSegActiveBg = CreateFrozenBrush(0xFF, 0x3F, 0x3F, 0x45);
        private static readonly SolidColorBrush BrushSegActiveBorder = CreateFrozenBrush(0x24, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSegHoverBg = CreateFrozenBrush(0x14, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushToggleOffBg = CreateFrozenBrush(0xFF, 0x3A, 0x3A, 0x3C);
        private static readonly SolidColorBrush BrushAccentBlue = CreateFrozenBrush(0xFF, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushAccentBlueHover = CreateFrozenBrush(0xFF, 0x26, 0x93, 0xFF);
        private static readonly SolidColorBrush BrushAccentBluePressed = CreateFrozenBrush(0xFF, 0x00, 0x6F, 0xE0);
        private static readonly SolidColorBrush BrushLinkBlue = CreateFrozenBrush(0xFF, 0x40, 0x9C, 0xFF);
        private static readonly SolidColorBrush BrushAmber = CreateFrozenBrush(0xFF, 0xFF, 0x9F, 0x0A);

        private static readonly SolidColorBrush BrushTextPrimary = CreateFrozenBrush(0xFF, 0xF5, 0xF5, 0xF7);
        private static readonly SolidColorBrush BrushTextSecondary = CreateFrozenBrush(0xFF, 0x98, 0x98, 0x9D);
        private static readonly SolidColorBrush BrushTextCaption = CreateFrozenBrush(0xFF, 0x8E, 0x8E, 0x93);
        private static readonly SolidColorBrush BrushTextMuted = CreateFrozenBrush(0xFF, 0x7C, 0x7C, 0x82);
        private static readonly SolidColorBrush BrushTextSubtleHover = CreateFrozenBrush(0xFF, 0xE5, 0xE5, 0xEA);
        private static readonly SolidColorBrush BrushWhite = CreateFrozenBrush(0xFF, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushQuietHover = CreateFrozenBrush(0x18, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushBtnSecBg = CreateFrozenBrush(0xFF, 0x2A, 0x2A, 0x2E);
        private static readonly SolidColorBrush BrushBtnSecHover = CreateFrozenBrush(0xFF, 0x35, 0x35, 0x3A);
        private static readonly SolidColorBrush BrushBtnSecPressed = CreateFrozenBrush(0xFF, 0x23, 0x23, 0x26);
        private static readonly SolidColorBrush BrushBtnSecBorder = CreateFrozenBrush(0x1C, 0xFF, 0xFF, 0xFF);

        private static readonly DropShadowEffect SheetShadow = CreateDropShadow(30, 10, 0.56);
        private static readonly DropShadowEffect IconShadow = CreateDropShadow(14, 4, 0.42);
        private static readonly DropShadowEffect ThumbShadow = CreateDropShadow(4, 1, 0.34);

        // Kora Shell vector icon brushes (faithful to assets/kora.svg)
        private static readonly Brush BrushLogoBg = CreateVerticalGradient(
            Color.FromRgb(0x1C, 0x20, 0x29),
            Color.FromRgb(0x0F, 0x12, 0x18));
        private static readonly Brush BrushLogoRim = CreateVerticalGradient(
            Color.FromArgb(0x3D, 0xFF, 0xFF, 0xFF),
            Color.FromArgb(0x0D, 0xFF, 0xFF, 0xFF));
        private static readonly Brush BrushLogoShellBack = CreateDiagonalGradient(
            Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF),
            Color.FromArgb(0xD1, 0xCB, 0xD5, 0xE1));
        private static readonly Brush BrushLogoShellFront = CreateDiagonalGradient(
            Color.FromRgb(0x38, 0xBD, 0xF8),
            Color.FromRgb(0x63, 0x66, 0xF1));
        private static readonly SolidColorBrush BrushLogoTopBar = CreateFrozenBrush(0x38, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushLogoFrontRim = CreateFrozenBrush(0x57, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushLogoDock = CreateFrozenBrush(0x47, 0xFF, 0xFF, 0xFF);

        // Mini desktop preview illustration brushes
        private static readonly Brush BrushPreviewSky = CreatePreviewWallpaperBrush();
        private static readonly Brush BrushPreviewGlowCyan = CreateRadialGlowBrush(
            Color.FromArgb(0x5A, 0x38, 0xBD, 0xF8),
            Color.FromArgb(0x00, 0x38, 0xBD, 0xF8));
        private static readonly Brush BrushPreviewGlowIndigo = CreateRadialGlowBrush(
            Color.FromArgb(0x60, 0x63, 0x66, 0xF1),
            Color.FromArgb(0x00, 0x63, 0x66, 0xF1));
        private static readonly Brush BrushPreviewGlowViolet = CreateRadialGlowBrush(
            Color.FromArgb(0x40, 0xA8, 0x55, 0xF7),
            Color.FromArgb(0x00, 0xA8, 0x55, 0xF7));
        private static readonly RectangleGeometry PreviewClipGeometry = CreatePreviewClipGeometry();

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush CreateVerticalGradient(Color top, Color bottom)
        {
            LinearGradientBrush lgb = new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0, 1));
            lgb.Freeze();
            return lgb;
        }

        private static LinearGradientBrush CreateDiagonalGradient(Color start, Color end)
        {
            LinearGradientBrush lgb = new LinearGradientBrush(start, end, new Point(0, 0), new Point(1, 1));
            lgb.Freeze();
            return lgb;
        }

        private static Brush CreateTopSheenBrush()
        {
            LinearGradientBrush sheen = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0)
            };
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.0));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF), 0.5));
            sheen.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0));
            sheen.Freeze();
            return sheen;
        }

        private static Brush CreatePreviewWallpaperBrush()
        {
            LinearGradientBrush bg = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0x0E, 0x16, 0x28), 0.0));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0x1B, 0x25, 0x42), 0.52));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0x22, 0x1B, 0x36), 1.0));
            bg.Freeze();
            return bg;
        }

        private static Brush CreateRadialGlowBrush(Color center, Color edge)
        {
            RadialGradientBrush rgb = new RadialGradientBrush(center, edge);
            rgb.Freeze();
            return rgb;
        }

        private static RectangleGeometry CreatePreviewClipGeometry()
        {
            RectangleGeometry geo = new RectangleGeometry(new Rect(0, 0, 176, 110), 7, 7);
            geo.Freeze();
            return geo;
        }

        private static DropShadowEffect CreateDropShadow(double blur, double depth, double opacity)
        {
            DropShadowEffect shadow = new DropShadowEffect
            {
                BlurRadius = blur,
                ShadowDepth = depth,
                Direction = 270,
                Opacity = opacity,
                Color = Colors.Black
            };
            shadow.Freeze();
            return shadow;
        }

        private sealed class HotkeyOption
        {
            public bool Enabled;
            public uint Modifiers;
            public uint Vk;
            public string LabelZh;
            public string LabelEn;
            public Border Segment;
            public TextBlock LabelText;
        }

        private sealed class PillSwitchVisual
        {
            public Border Track;
            public Border Thumb;
        }

        private readonly AppConfig _config;
        private readonly Func<uint, uint, bool> _testHotkeyAvailable;
        private readonly string _initialLanguage;

        // Selection state (only written to _config on Confirm / ApplySelectionToConfig)
        private string _selectedLanguage;
        private bool _immersiveMode;
        private bool _koraManagedMethod;
        private bool _hideSecondaryMonitors;
        private bool _trayProxyEnabled;
        private int _selectedHotkeyIndex;
        private bool _confirmed;

        private readonly List<HotkeyOption> _hotkeyOptions = new List<HotkeyOption>();

        // Visual refs
        private Border _cardKeepOuter;
        private Border _cardKeepInner;
        private Border _cardHideOuter;
        private Border _cardHideInner;

        private Border _hideOptionsCard;
        private Border _segNativeMethod;
        private TextBlock _segNativeMethodText;
        private Border _segKoraMethod;
        private TextBlock _segKoraMethodText;
        private TextBlock _taskbarSettingsLink;

        private PillSwitchVisual _switchSecondary;
        private PillSwitchVisual _switchTrayProxy;

        private TextBlock _hotkeyConflictText;

        public OnboardingWindow(AppConfig config, Func<uint, uint, bool> testHotkeyAvailable)
        {
            _config = config ?? new AppConfig();
            _testHotkeyAvailable = testHotkeyAvailable;
            _initialLanguage = Strings.CurrentLanguage;
            _selectedLanguage = Strings.NormalizeLanguage(_config.Language);

            // Safe Mode ("Keep Taskbar") selected by default
            _immersiveMode = _config.HidePrimaryTaskbar;
            _koraManagedMethod = string.Equals(
                _config.TaskbarHideMethod,
                AppConfig.MethodKoraManagedAutoHide,
                StringComparison.OrdinalIgnoreCase);
            _hideSecondaryMonitors = _config.HideSecondaryTaskbars;
            _trayProxyEnabled = _config.TrayProxyEnabled;

            InitHotkeyOptions();
            _selectedHotkeyIndex = FindInitialHotkeyIndex(_config);

            Title = Strings.T("欢迎使用 Kora", "Welcome to Kora");
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Width = 500; // 460 DIP sheet + 20 DIP shadow margin on left & right
            SizeToContent = SizeToContent.Height;
            MaxHeight = Math.Max(460.0, SystemParameters.WorkArea.Height - 24.0);
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = FontMain;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            ApplyDarkScrollBarTheme();
            BuildUI();

            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    CancelAndClose();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter)
                {
                    ConfirmAndLaunch();
                    e.Handled = true;
                }
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    int dark = 1;
                    NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
                }
            }
            catch { }
        }

        protected override void OnClosed(EventArgs e)
        {
            if (!_confirmed)
            {
                Strings.SetLanguage(_initialLanguage);
            }
            base.OnClosed(e);
        }

        private void ApplyDarkScrollBarTheme()
        {
            try
            {
                string xaml =
                    "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                    "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                    "<Style TargetType='ScrollBar'>" +
                    "<Setter Property='Width' Value='6'/>" +
                    "<Setter Property='MinWidth' Value='6'/>" +
                    "<Setter Property='Background' Value='Transparent'/>" +
                    "<Setter Property='Template'>" +
                    "<Setter.Value>" +
                    "<ControlTemplate TargetType='ScrollBar'>" +
                    "<Grid Background='Transparent' Margin='1,4,1,4'>" +
                    "<Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                    "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                    "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                    "<Track.Thumb>" +
                    "<Thumb>" +
                    "<Thumb.Template>" +
                    "<ControlTemplate TargetType='Thumb'>" +
                    "<Border x:Name='Bar' Background='#34FFFFFF' CornerRadius='3'/>" +
                    "<ControlTemplate.Triggers>" +
                    "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bar' Property='Background' Value='#5CFFFFFF'/></Trigger>" +
                    "<Trigger Property='IsDragging' Value='True'><Setter TargetName='Bar' Property='Background' Value='#80FFFFFF'/></Trigger>" +
                    "</ControlTemplate.Triggers>" +
                    "</ControlTemplate>" +
                    "</Thumb.Template>" +
                    "</Thumb>" +
                    "</Track.Thumb>" +
                    "</Track>" +
                    "</Grid>" +
                    "</ControlTemplate>" +
                    "</Setter.Value>" +
                    "</Setter>" +
                    "</Style>" +
                    "</ResourceDictionary>";

                ResourceDictionary dict = XamlReader.Parse(xaml) as ResourceDictionary;
                if (dict != null)
                {
                    Resources.MergedDictionaries.Add(dict);
                }
            }
            catch { }
        }

        private void InitHotkeyOptions()
        {
            _hotkeyOptions.Clear();
            _hotkeyOptions.Add(new HotkeyOption
            {
                Enabled = true,
                Modifiers = MOD_ALT,
                Vk = VK_SPACE,
                LabelZh = "Alt+Space",
                LabelEn = "Alt+Space"
            });
            _hotkeyOptions.Add(new HotkeyOption
            {
                Enabled = true,
                Modifiers = MOD_ALT | MOD_SHIFT,
                Vk = VK_SPACE,
                LabelZh = "Alt+Shift+Space",
                LabelEn = "Alt+Shift+Space"
            });
            _hotkeyOptions.Add(new HotkeyOption
            {
                Enabled = false,
                Modifiers = 0u,
                Vk = 0u,
                LabelZh = "关闭",
                LabelEn = "Off"
            });
        }

        private int FindInitialHotkeyIndex(AppConfig cfg)
        {
            if (!cfg.SpotlightHotkeyEnabled)
            {
                return _hotkeyOptions.Count - 1;
            }
            for (int i = 0; i < _hotkeyOptions.Count; i++)
            {
                HotkeyOption opt = _hotkeyOptions[i];
                if (opt.Enabled && opt.Modifiers == cfg.SpotlightHotkeyModifiers && opt.Vk == cfg.SpotlightHotkeyKey)
                {
                    return i;
                }
            }
            return 0;
        }

        private void BuildUI()
        {
            Title = Strings.T("欢迎使用 Kora", "Welcome to Kora");

            Border rootSheet = new Border
            {
                Width = 460,
                CornerRadius = new CornerRadius(16),
                Background = BrushSheetBg,
                BorderBrush = BrushSheetBorder,
                BorderThickness = new Thickness(0.75),
                Margin = new Thickness(20),
                SnapsToDevicePixels = true,
                Effect = SheetShadow
            };

            Grid shell = new Grid();
            shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Top chrome + hero
            shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body
            shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // Subtle top specular highlight
            Border topSheen = new Border
            {
                Height = 1,
                Margin = new Thickness(22, 0, 22, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Background = BrushTopSheen,
                IsHitTestVisible = false
            };
            shell.Children.Add(topSheen);

            // Top utility bar + Hero header (draggable)
            Grid topArea = BuildTopAndHero();
            Grid.SetRow(topArea, 0);
            shell.Children.Add(topArea);

            // Scrollable body (invisible scrollbar on normal screens; prevents clipping on tiny screens)
            ScrollViewer bodyScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = Math.Max(240.0, SystemParameters.WorkArea.Height - 280.0),
                Padding = new Thickness(28, 0, 28, 0)
            };

            StackPanel body = new StackPanel();
            body.Children.Add(BuildModePickerGrid());
            body.Children.Add(BuildHideTaskbarOptionsCard());
            body.Children.Add(BuildSpotlightRow());
            body.Children.Add(BuildFootnote());

            bodyScroll.Content = body;
            Grid.SetRow(bodyScroll, 1);
            shell.Children.Add(bodyScroll);

            // Classic Apple sheet footer
            Grid footer = BuildFooter();
            Grid.SetRow(footer, 2);
            shell.Children.Add(footer);

            rootSheet.Child = shell;
            Content = rootSheet;

            UpdateModeVisuals();
            UpdateHotkeyVisuals();
        }

        private Grid BuildTopAndHero()
        {
            Grid top = new Grid
            {
                Background = Brushes.Transparent
            };
            top.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            // Quiet top-right utility controls (no boxy borders)
            StackPanel utilBar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 14, 14, 0)
            };

            TextBlock langLabel = new TextBlock
            {
                Text = Strings.IsEnglish ? "中文" : "EN",
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = BrushTextCaption,
                VerticalAlignment = VerticalAlignment.Center
            };
            Border langBtn = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = Brushes.Transparent,
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = langLabel
            };
            langBtn.MouseEnter += delegate
            {
                langBtn.Background = BrushQuietHover;
                langLabel.Foreground = BrushTextSubtleHover;
            };
            langBtn.MouseLeave += delegate
            {
                langBtn.Background = Brushes.Transparent;
                langLabel.Foreground = BrushTextCaption;
            };
            langBtn.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _selectedLanguage = Strings.IsEnglish ? "zh-CN" : "en-US";
                Strings.SetLanguage(_selectedLanguage);
                BuildUI();
            };
            utilBar.Children.Add(langBtn);

            Line closeL1, closeL2;
            UIElement closeGlyph = BuildCloseCrossGlyph(out closeL1, out closeL2);
            Border closeBtn = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = closeGlyph
            };
            closeBtn.MouseEnter += delegate
            {
                closeBtn.Background = BrushQuietHover;
                closeL1.Stroke = BrushTextPrimary;
                closeL2.Stroke = BrushTextPrimary;
            };
            closeBtn.MouseLeave += delegate
            {
                closeBtn.Background = Brushes.Transparent;
                closeL1.Stroke = BrushTextCaption;
                closeL2.Stroke = BrushTextCaption;
            };
            closeBtn.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                CancelAndClose();
            };
            utilBar.Children.Add(closeBtn);

            // Centered Apple Setup Assistant hero header
            StackPanel hero = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(28, 28, 28, 20)
            };

            Border iconHolder = new Border
            {
                Width = 56,
                Height = 56,
                HorizontalAlignment = HorizontalAlignment.Center,
                Effect = IconShadow,
                Child = BuildKoraLogoVector(56)
            };
            hero.Children.Add(iconHolder);

            hero.Children.Add(new TextBlock
            {
                Text = Strings.T("欢迎使用 Kora", "Welcome to Kora"),
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushTextPrimary,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 14, 0, 5)
            });

            hero.Children.Add(new TextBlock
            {
                Text = Strings.T("轻盈的桌面体验，随时可还原。", "A calmer desktop, always reversible."),
                FontSize = 13,
                Foreground = BrushTextSecondary,
                TextAlignment = TextAlignment.Center
            });

            top.Children.Add(hero);
            top.Children.Add(utilBar);
            return top;
        }

        private static UIElement BuildCloseCrossGlyph(out Line line1, out Line line2)
        {
            Canvas canvas = new Canvas
            {
                Width = 10,
                Height = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            line1 = new Line
            {
                X1 = 1.5,
                Y1 = 1.5,
                X2 = 8.5,
                Y2 = 8.5,
                Stroke = BrushTextCaption,
                StrokeThickness = 1.35,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            line2 = new Line
            {
                X1 = 8.5,
                Y1 = 1.5,
                X2 = 1.5,
                Y2 = 8.5,
                Stroke = BrushTextCaption,
                StrokeThickness = 1.35,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            canvas.Children.Add(line1);
            canvas.Children.Add(line2);
            return canvas;
        }

        /// <summary>
        /// Faithfully recreates assets/kora.svg in crisp WPF vector primitives
        /// (512x512 viewBox scaled cleanly into a Viewbox).
        /// </summary>
        private static UIElement BuildKoraLogoVector(double size)
        {
            Canvas svg = new Canvas
            {
                Width = 512,
                Height = 512
            };

            // Squircle container
            Rectangle bgRect = new Rectangle
            {
                Width = 472,
                Height = 472,
                RadiusX = 112,
                RadiusY = 112,
                Fill = BrushLogoBg
            };
            Canvas.SetLeft(bgRect, 20);
            Canvas.SetTop(bgRect, 20);
            svg.Children.Add(bgRect);

            Rectangle rimRect = new Rectangle
            {
                Width = 470,
                Height = 470,
                RadiusX = 111,
                RadiusY = 111,
                Stroke = BrushLogoRim,
                StrokeThickness = 2
            };
            Canvas.SetLeft(rimRect, 21);
            Canvas.SetTop(rimRect, 21);
            svg.Children.Add(rimRect);

            // Top menu bar hairline
            Rectangle menuLine = new Rectangle
            {
                Width = 216,
                Height = 14,
                RadiusX = 7,
                RadiusY = 7,
                Fill = BrushLogoTopBar
            };
            Canvas.SetLeft(menuLine, 148);
            Canvas.SetTop(menuLine, 88);
            svg.Children.Add(menuLine);

            // Back translucent shell disc (cx=232, cy=242, r=96)
            Ellipse backDisc = new Ellipse
            {
                Width = 192,
                Height = 192,
                Fill = BrushLogoShellBack,
                Opacity = 0.92
            };
            Canvas.SetLeft(backDisc, 136);
            Canvas.SetTop(backDisc, 146);
            svg.Children.Add(backDisc);

            // Front luminous overlapping shell disc (cx=284, cy=272, r=88)
            Ellipse frontDisc = new Ellipse
            {
                Width = 176,
                Height = 176,
                Fill = BrushLogoShellFront,
                Opacity = 0.86
            };
            Canvas.SetLeft(frontDisc, 196);
            Canvas.SetTop(frontDisc, 184);
            svg.Children.Add(frontDisc);

            Ellipse frontRim = new Ellipse
            {
                Width = 174,
                Height = 174,
                Stroke = BrushLogoFrontRim,
                StrokeThickness = 2
            };
            Canvas.SetLeft(frontRim, 197);
            Canvas.SetTop(frontRim, 185);
            svg.Children.Add(frontRim);

            // Bottom Dock capsule
            Rectangle dockCapsule = new Rectangle
            {
                Width = 128,
                Height = 18,
                RadiusX = 9,
                RadiusY = 9,
                Fill = BrushLogoDock
            };
            Canvas.SetLeft(dockCapsule, 192);
            Canvas.SetTop(dockCapsule, 408);
            svg.Children.Add(dockCapsule);

            return new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Child = svg
            };
        }

        private Grid BuildModePickerGrid()
        {
            Grid grid = new Grid
            {
                Margin = new Thickness(0, 0, 0, 14)
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border keepCard = BuildModeCard(
                true,
                Strings.T("保留任务栏", "Keep Taskbar"),
                Strings.T("不改系统设置", "Zero system changes"),
                out _cardKeepOuter,
                out _cardKeepInner,
                delegate
                {
                    _immersiveMode = false;
                    UpdateModeVisuals();
                });
            Grid.SetColumn(keepCard, 0);
            grid.Children.Add(keepCard);

            Border hideCard = BuildModeCard(
                false,
                Strings.T("隐藏任务栏", "Hide Taskbar"),
                Strings.T("退出自动恢复", "Restores on exit"),
                out _cardHideOuter,
                out _cardHideInner,
                delegate
                {
                    _immersiveMode = true;
                    UpdateModeVisuals();
                });
            Grid.SetColumn(hideCard, 2);
            grid.Children.Add(hideCard);

            return grid;
        }

        private Border BuildModeCard(
            bool keepTaskbar,
            string title,
            string caption,
            out Border outerRing,
            out Border innerCard,
            Action onSelect)
        {
            StackPanel stack = new StackPanel();

            Viewbox preview = BuildDesktopPreview(keepTaskbar);
            stack.Children.Add(preview);

            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushTextPrimary,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 10, 0, 2)
            });

            stack.Children.Add(new TextBlock
            {
                Text = caption,
                FontSize = 11.5,
                Foreground = BrushTextCaption,
                TextAlignment = TextAlignment.Center
            });

            innerCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = BrushCardFill,
                BorderBrush = BrushCardHairline,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 9, 9, 11),
                Child = stack
            };

            outerRing = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(2),
                BorderBrush = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = innerCard
            };

            Border capturedInner = innerCard;
            outerRing.MouseEnter += delegate
            {
                bool isSelected = keepTaskbar ? !_immersiveMode : _immersiveMode;
                if (!isSelected)
                {
                    capturedInner.Background = BrushCardHover;
                }
            };
            outerRing.MouseLeave += delegate
            {
                bool isSelected = keepTaskbar ? !_immersiveMode : _immersiveMode;
                if (!isSelected)
                {
                    capturedInner.Background = BrushCardFill;
                }
            };
            outerRing.MouseLeftButtonUp += delegate
            {
                if (onSelect != null) onSelect();
            };

            return outerRing;
        }

        /// <summary>
        /// Draws a crisp 16:10 dark macOS-style desktop preview illustrating
        /// Menu Bar + Dock with or without the native Windows taskbar strip intact.
        /// </summary>
        private static Viewbox BuildDesktopPreview(bool keepTaskbar)
        {
            Canvas c = new Canvas
            {
                Width = 176,
                Height = 110,
                Clip = PreviewClipGeometry
            };

            // Wallpaper base
            Rectangle wall = new Rectangle
            {
                Width = 176,
                Height = 110,
                Fill = BrushPreviewSky
            };
            c.Children.Add(wall);

            // Soft aurora glows
            Ellipse g1 = new Ellipse { Width = 148, Height = 104, Fill = BrushPreviewGlowCyan };
            Canvas.SetLeft(g1, 56);
            Canvas.SetTop(g1, -18);
            c.Children.Add(g1);

            Ellipse g2 = new Ellipse { Width = 152, Height = 102, Fill = BrushPreviewGlowIndigo };
            Canvas.SetLeft(g2, -26);
            Canvas.SetTop(g2, 26);
            c.Children.Add(g2);

            Ellipse g3 = new Ellipse { Width = 120, Height = 76, Fill = BrushPreviewGlowViolet };
            Canvas.SetLeft(g3, 62);
            Canvas.SetTop(g3, 46);
            c.Children.Add(g3);

            // Top macOS menu bar
            Rectangle topBar = new Rectangle
            {
                Width = 176,
                Height = 10,
                Fill = CreateFrozenBrush(0xC2, 0x10, 0x12, 0x18)
            };
            c.Children.Add(topBar);

            Rectangle topBarBorder = new Rectangle
            {
                Width = 176,
                Height = 0.75,
                Fill = CreateFrozenBrush(0x20, 0xFF, 0xFF, 0xFF)
            };
            Canvas.SetTop(topBarBorder, 10);
            c.Children.Add(topBarBorder);

            Ellipse appleDot = new Ellipse
            {
                Width = 3.2,
                Height = 3.2,
                Fill = CreateFrozenBrush(0xDC, 0xFF, 0xFF, 0xFF)
            };
            Canvas.SetLeft(appleDot, 7);
            Canvas.SetTop(appleDot, 3.4);
            c.Children.Add(appleDot);

            AddMiniPill(c, 14, 4.1, 11, 1.8, CreateFrozenBrush(0x88, 0xFF, 0xFF, 0xFF));
            AddMiniPill(c, 28, 4.1, 8, 1.8, CreateFrozenBrush(0x52, 0xFF, 0xFF, 0xFF));
            AddMiniPill(c, 147, 4.1, 5, 1.8, CreateFrozenBrush(0x78, 0xFF, 0xFF, 0xFF));
            AddMiniPill(c, 155, 4.1, 5, 1.8, CreateFrozenBrush(0x78, 0xFF, 0xFF, 0xFF));
            AddMiniPill(c, 163, 4.1, 7, 1.8, CreateFrozenBrush(0xA4, 0xFF, 0xFF, 0xFF));

            // Minimal translucent floating app window
            double winTop = keepTaskbar ? 19 : 21;
            double winHeight = keepTaskbar ? 46 : 56;
            Rectangle appWin = new Rectangle
            {
                Width = 104,
                Height = winHeight,
                RadiusX = 5,
                RadiusY = 5,
                Fill = CreateFrozenBrush(0xCC, 0x1D, 0x1E, 0x24),
                Stroke = CreateFrozenBrush(0x26, 0xFF, 0xFF, 0xFF),
                StrokeThickness = 0.8
            };
            Canvas.SetLeft(appWin, 36);
            Canvas.SetTop(appWin, winTop);
            c.Children.Add(appWin);

            // Mini window sidebar divider & traffic lights
            Rectangle winSide = new Rectangle
            {
                Width = 0.7,
                Height = winHeight - 2,
                Fill = CreateFrozenBrush(0x16, 0xFF, 0xFF, 0xFF)
            };
            Canvas.SetLeft(winSide, 62);
            Canvas.SetTop(winSide, winTop + 1);
            c.Children.Add(winSide);

            AddTrafficDot(c, 42, winTop + 5.2, Color.FromRgb(0xFF, 0x5F, 0x57));
            AddTrafficDot(c, 47.4, winTop + 5.2, Color.FromRgb(0xFE, 0xBC, 0x2E));
            AddTrafficDot(c, 52.8, winTop + 5.2, Color.FromRgb(0x28, 0xC8, 0x40));

            // Quiet skeleton rows inside mini window
            SolidColorBrush skelStrong = CreateFrozenBrush(0x26, 0xFF, 0xFF, 0xFF);
            SolidColorBrush skelSoft = CreateFrozenBrush(0x16, 0xFF, 0xFF, 0xFF);
            AddMiniPill(c, 42, winTop + 15, 14, 2.2, skelSoft);
            AddMiniPill(c, 42, winTop + 21, 11, 2.2, skelSoft);
            AddMiniPill(c, 42, winTop + 27, 13, 2.2, skelSoft);

            AddMiniPill(c, 69, winTop + 11, 34, 3.2, skelStrong);
            AddMiniPill(c, 69, winTop + 19, 60, 2.2, skelSoft);
            AddMiniPill(c, 69, winTop + 25, 48, 2.2, skelSoft);
            if (!keepTaskbar)
            {
                AddMiniPill(c, 69, winTop + 31, 54, 2.2, skelSoft);
            }

            // Kora Dock capsule
            double dockWidth = keepTaskbar ? 70 : 76;
            double dockHeight = keepTaskbar ? 13 : 14;
            double dockLeft = (176 - dockWidth) / 2.0;
            double dockTop = keepTaskbar ? 74 : 89;

            Rectangle dockBg = new Rectangle
            {
                Width = dockWidth,
                Height = dockHeight,
                RadiusX = dockHeight / 2.0,
                RadiusY = dockHeight / 2.0,
                Fill = CreateFrozenBrush(0xB4, 0x24, 0x26, 0x30),
                Stroke = CreateFrozenBrush(0x42, 0xFF, 0xFF, 0xFF),
                StrokeThickness = 0.8
            };
            Canvas.SetLeft(dockBg, dockLeft);
            Canvas.SetTop(dockBg, dockTop);
            c.Children.Add(dockBg);

            Color[] dockColors = new Color[]
            {
                Color.FromRgb(0x0A, 0x84, 0xFF),
                Color.FromRgb(0x30, 0xD1, 0x58),
                Color.FromRgb(0xFF, 0x9F, 0x0A),
                Color.FromRgb(0xBF, 0x5A, 0xF2),
                Color.FromRgb(0x5A, 0xC8, 0xFA)
            };
            double iconSize = keepTaskbar ? 7.2 : 7.8;
            double iconGap = keepTaskbar ? 4.4 : 4.8;
            double totalIconsW = dockColors.Length * iconSize + (dockColors.Length - 1) * iconGap;
            double iconStartX = dockLeft + (dockWidth - totalIconsW) / 2.0;
            double iconY = dockTop + (dockHeight - iconSize) / 2.0;
            for (int i = 0; i < dockColors.Length; i++)
            {
                Rectangle ic = new Rectangle
                {
                    Width = iconSize,
                    Height = iconSize,
                    RadiusX = 2.0,
                    RadiusY = 2.0,
                    Fill = CreateFrozenBrush(0xFF, dockColors[i].R, dockColors[i].G, dockColors[i].B)
                };
                Canvas.SetLeft(ic, iconStartX + i * (iconSize + iconGap));
                Canvas.SetTop(ic, iconY);
                c.Children.Add(ic);
            }

            // Native Windows 11 taskbar strip (ONLY on Keep Taskbar preview)
            if (keepTaskbar)
            {
                Rectangle taskbarBg = new Rectangle
                {
                    Width = 176,
                    Height = 15,
                    Fill = CreateFrozenBrush(0xF5, 0x16, 0x18, 0x1F)
                };
                Canvas.SetTop(taskbarBg, 95);
                c.Children.Add(taskbarBg);

                Rectangle taskbarTopEdge = new Rectangle
                {
                    Width = 176,
                    Height = 0.85,
                    Fill = CreateFrozenBrush(0x3A, 0xFF, 0xFF, 0xFF)
                };
                Canvas.SetTop(taskbarTopEdge, 95);
                c.Children.Add(taskbarTopEdge);

                // Centered 4-pane Windows Start logo + subtle taskbar icons
                SolidColorBrush winBlue = CreateFrozenBrush(0xFF, 0x38, 0xBD, 0xF8);
                double wx = 69.5;
                double wy = 99.2;
                AddSquare(c, wx, wy, 3.0, 0.5, winBlue);
                AddSquare(c, wx + 3.7, wy, 3.0, 0.5, winBlue);
                AddSquare(c, wx, wy + 3.7, 3.0, 0.5, winBlue);
                AddSquare(c, wx + 3.7, wy + 3.7, 3.0, 0.5, winBlue);

                AddSquare(c, 81.5, 99.6, 6.0, 1.3, CreateFrozenBrush(0x74, 0xFF, 0xFF, 0xFF));
                AddSquare(c, 91.0, 99.6, 6.0, 1.3, CreateFrozenBrush(0x52, 0xFF, 0xFF, 0xFF));
                AddSquare(c, 100.5, 99.6, 6.0, 1.3, CreateFrozenBrush(0x52, 0xFF, 0xFF, 0xFF));

                // Subtle bottom-right system tray & clock strokes
                AddMiniPill(c, 152, 101.6, 4.5, 1.8, CreateFrozenBrush(0x66, 0xFF, 0xFF, 0xFF));
                AddMiniPill(c, 159, 100.2, 10, 1.7, CreateFrozenBrush(0x78, 0xFF, 0xFF, 0xFF));
                AddMiniPill(c, 161, 103.0, 8, 1.5, CreateFrozenBrush(0x4E, 0xFF, 0xFF, 0xFF));
            }

            // Crisp rounded outer bezel
            Rectangle bezel = new Rectangle
            {
                Width = 175,
                Height = 109,
                RadiusX = 6.5,
                RadiusY = 6.5,
                Stroke = CreateFrozenBrush(0x28, 0xFF, 0xFF, 0xFF),
                StrokeThickness = 1
            };
            Canvas.SetLeft(bezel, 0.5);
            Canvas.SetTop(bezel, 0.5);
            c.Children.Add(bezel);

            return new Viewbox
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Child = c
            };
        }

        private static void AddMiniPill(Canvas c, double x, double y, double w, double h, Brush fill)
        {
            Rectangle r = new Rectangle
            {
                Width = w,
                Height = h,
                RadiusX = h / 2.0,
                RadiusY = h / 2.0,
                Fill = fill
            };
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            c.Children.Add(r);
        }

        private static void AddSquare(Canvas c, double x, double y, double size, double radius, Brush fill)
        {
            Rectangle r = new Rectangle
            {
                Width = size,
                Height = size,
                RadiusX = radius,
                RadiusY = radius,
                Fill = fill
            };
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            c.Children.Add(r);
        }

        private static void AddTrafficDot(Canvas c, double x, double y, Color color)
        {
            Ellipse dot = new Ellipse
            {
                Width = 3.2,
                Height = 3.2,
                Fill = CreateFrozenBrush(0xE8, color.R, color.G, color.B)
            };
            Canvas.SetLeft(dot, x);
            Canvas.SetTop(dot, y);
            c.Children.Add(dot);
        }

        private Border BuildHideTaskbarOptionsCard()
        {
            _hideOptionsCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = BrushInsetGroupBg,
                BorderBrush = BrushInsetBorder,
                BorderThickness = new Thickness(0.75),
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed
            };

            StackPanel rows = new StackPanel();

            // Row 1: Hide Method segmented pill + quiet Settings link when Native Auto-Hide is active
            StackPanel methodRowStack = new StackPanel
            {
                Margin = new Thickness(14, 10, 10, 10)
            };

            Grid methodTop = new Grid();
            methodTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            methodTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock methodLabel = new TextBlock
            {
                Text = Strings.T("隐藏方式", "Method"),
                FontSize = 13,
                Foreground = BrushTextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(methodLabel, 0);
            methodTop.Children.Add(methodLabel);

            Border methodTrack = CreateSegmentedTrack();
            StackPanel methodSegs = new StackPanel { Orientation = Orientation.Horizontal };

            _segNativeMethod = CreateSegmentPill(
                Strings.T("配合系统自动隐藏", "Native Auto-Hide"),
                out _segNativeMethodText,
                delegate
                {
                    _immersiveMode = true;
                    _koraManagedMethod = false;
                    UpdateModeVisuals();
                },
                delegate { return !_koraManagedMethod; });
            _segKoraMethod = CreateSegmentPill(
                Strings.T("由 Kora 接管", "Kora Managed"),
                out _segKoraMethodText,
                delegate
                {
                    _immersiveMode = true;
                    _koraManagedMethod = true;
                    UpdateModeVisuals();
                },
                delegate { return _koraManagedMethod; });

            methodSegs.Children.Add(_segNativeMethod);
            methodSegs.Children.Add(_segKoraMethod);
            methodTrack.Child = methodSegs;
            Grid.SetColumn(methodTrack, 1);
            methodTop.Children.Add(methodTrack);
            methodRowStack.Children.Add(methodTop);

            _taskbarSettingsLink = new TextBlock
            {
                Text = Strings.T("系统设置 ↗", "Settings ↗"),
                FontSize = 11.5,
                Foreground = BrushLinkBlue,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 6, 4, 0),
                Cursor = Cursors.Hand
            };
            _taskbarSettingsLink.MouseEnter += delegate { _taskbarSettingsLink.TextDecorations = TextDecorations.Underline; };
            _taskbarSettingsLink.MouseLeave += delegate { _taskbarSettingsLink.TextDecorations = null; };
            _taskbarSettingsLink.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                OpenUriSafe("ms-settings:taskbar");
            };
            methodRowStack.Children.Add(_taskbarSettingsLink);
            rows.Children.Add(methodRowStack);

            rows.Children.Add(CreateInsetDivider());

            // Row 2: Hide secondary displays toggle (OFF by default)
            rows.Children.Add(BuildToggleRow(
                Strings.T("同时隐藏副屏", "Hide secondary displays"),
                out _switchSecondary,
                delegate
                {
                    _immersiveMode = true;
                    _hideSecondaryMonitors = !_hideSecondaryMonitors;
                    UpdateModeVisuals();
                }));

            rows.Children.Add(CreateInsetDivider());

            // Row 3: Menu bar tray proxy toggle (OFF by default)
            rows.Children.Add(BuildToggleRow(
                Strings.T("顶部栏托盘代理", "Menu bar tray proxy"),
                out _switchTrayProxy,
                delegate
                {
                    _immersiveMode = true;
                    _trayProxyEnabled = !_trayProxyEnabled;
                    UpdateModeVisuals();
                }));

            _hideOptionsCard.Child = rows;
            return _hideOptionsCard;
        }

        private Grid BuildToggleRow(string label, out PillSwitchVisual toggleVisual, Action onToggle)
        {
            Grid row = new Grid
            {
                MinHeight = 42,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock txt = new TextBlock
            {
                Text = label,
                FontSize = 13,
                Foreground = BrushTextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 12, 0)
            };
            Grid.SetColumn(txt, 0);
            row.Children.Add(txt);

            toggleVisual = CreatePillSwitch();
            toggleVisual.Track.Margin = new Thickness(0, 0, 12, 0);
            Grid.SetColumn(toggleVisual.Track, 1);
            row.Children.Add(toggleVisual.Track);

            row.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (onToggle != null) onToggle();
            };

            return row;
        }

        private static PillSwitchVisual CreatePillSwitch()
        {
            Border thumb = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = BrushWhite,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0),
                Effect = ThumbShadow
            };
            Border track = new Border
            {
                Width = 38,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = BrushToggleOffBg,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Child = thumb
            };
            return new PillSwitchVisual
            {
                Track = track,
                Thumb = thumb
            };
        }

        private static void ApplyPillSwitchState(PillSwitchVisual visual, bool isOn)
        {
            if (visual == null) return;
            visual.Track.Background = isOn ? BrushAccentBlue : BrushToggleOffBg;
            visual.Thumb.Margin = isOn ? new Thickness(18, 0, 0, 0) : new Thickness(2, 0, 0, 0);
        }

        private static Border CreateInsetDivider()
        {
            return new Border
            {
                Height = 0.75,
                Background = BrushRowDivider,
                Margin = new Thickness(14, 0, 0, 0)
            };
        }

        private static Border CreateSegmentedTrack()
        {
            return new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = BrushSegTrackBg,
                BorderBrush = BrushSegTrackBorder,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static Border CreateSegmentPill(
            string text,
            out TextBlock labelText,
            Action onClick,
            Func<bool> isActive)
        {
            TextBlock lbl = new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            labelText = lbl;

            Border seg = new Border
            {
                CornerRadius = new CornerRadius(5.5),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0.75),
                Padding = new Thickness(9, 4, 9, 4),
                Cursor = Cursors.Hand,
                Child = lbl
            };

            seg.MouseEnter += delegate
            {
                if (isActive == null || !isActive())
                {
                    seg.Background = BrushSegHoverBg;
                    lbl.Foreground = BrushTextSubtleHover;
                }
            };
            seg.MouseLeave += delegate
            {
                if (isActive == null || !isActive())
                {
                    seg.Background = Brushes.Transparent;
                    lbl.Foreground = BrushTextSecondary;
                }
            };
            seg.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (onClick != null) onClick();
            };

            return seg;
        }

        private static void ApplySegmentVisual(Border seg, TextBlock lbl, bool active)
        {
            if (seg == null || lbl == null) return;
            seg.Background = active ? BrushSegActiveBg : Brushes.Transparent;
            seg.BorderBrush = active ? BrushSegActiveBorder : Brushes.Transparent;
            lbl.Foreground = active ? BrushTextPrimary : BrushTextSecondary;
        }

        private StackPanel BuildSpotlightRow()
        {
            StackPanel wrapper = new StackPanel();

            Border rowCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = BrushInsetGroupBg,
                BorderBrush = BrushInsetBorder,
                BorderThickness = new Thickness(0.75),
                MinHeight = 44,
                Padding = new Thickness(14, 7, 10, 7)
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock title = new TextBlock
            {
                Text = Strings.T("聚焦搜索", "Spotlight"),
                FontSize = 13,
                Foreground = BrushTextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(title, 0);
            grid.Children.Add(title);

            Border track = CreateSegmentedTrack();
            StackPanel segs = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < _hotkeyOptions.Count; i++)
            {
                int idx = i;
                HotkeyOption opt = _hotkeyOptions[idx];
                TextBlock lbl;
                Border seg = CreateSegmentPill(
                    Strings.T(opt.LabelZh, opt.LabelEn),
                    out lbl,
                    delegate
                    {
                        _selectedHotkeyIndex = idx;
                        UpdateHotkeyVisuals();
                    },
                    delegate { return _selectedHotkeyIndex == idx; });
                opt.Segment = seg;
                opt.LabelText = lbl;
                segs.Children.Add(seg);
            }
            track.Child = segs;
            Grid.SetColumn(track, 1);
            grid.Children.Add(track);

            rowCard.Child = grid;
            wrapper.Children.Add(rowCard);

            // Conflict-only quiet amber note (completely hidden when healthy or disabled)
            _hotkeyConflictText = new TextBlock
            {
                FontSize = 11.5,
                Foreground = BrushAmber,
                Margin = new Thickness(14, 6, 14, 0),
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            wrapper.Children.Add(_hotkeyConflictText);

            return wrapper;
        }

        private TextBlock BuildFootnote()
        {
            return new TextBlock
            {
                Text = Strings.T(
                    "按 Ctrl+Alt+Shift+R 随时恢复 · 仅本地运行",
                    "Press Ctrl+Alt+Shift+R anytime to restore · Local only"),
                FontSize = 11.5,
                Foreground = BrushTextMuted,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 18, 0, 18)
            };
        }

        private Grid BuildFooter()
        {
            Grid footer = new Grid
            {
                Margin = new Thickness(28, 0, 28, 24)
            };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border quitBtn = CreateSheetButton(
                Strings.T("退出", "Quit"),
                false,
                CancelAndClose);
            Grid.SetColumn(quitBtn, 0);
            footer.Children.Add(quitBtn);

            Border continueBtn = CreateSheetButton(
                Strings.T("开始使用", "Continue"),
                true,
                ConfirmAndLaunch);
            Grid.SetColumn(continueBtn, 2);
            footer.Children.Add(continueBtn);

            return footer;
        }

        private Border CreateSheetButton(string text, bool isPrimary, Action onClick)
        {
            SolidColorBrush normalBg = isPrimary ? BrushAccentBlue : BrushBtnSecBg;
            SolidColorBrush hoverBg = isPrimary ? BrushAccentBlueHover : BrushBtnSecHover;
            SolidColorBrush pressedBg = isPrimary ? BrushAccentBluePressed : BrushBtnSecPressed;
            Brush borderBrush = isPrimary ? Brushes.Transparent : BrushBtnSecBorder;

            TextBlock label = new TextBlock
            {
                Text = text,
                FontSize = 13,
                FontWeight = isPrimary ? FontWeights.SemiBold : FontWeights.Medium,
                Foreground = isPrimary ? BrushWhite : BrushTextSubtleHover,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border btn = new Border
            {
                Height = 36,
                MinWidth = isPrimary ? 104 : 78,
                CornerRadius = new CornerRadius(9),
                Background = normalBg,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(isPrimary ? 0 : 0.75),
                Padding = isPrimary ? new Thickness(22, 0, 22, 0) : new Thickness(16, 0, 16, 0),
                Cursor = Cursors.Hand,
                Child = label
            };

            bool isPressed = false;
            btn.MouseEnter += delegate { btn.Background = isPressed ? pressedBg : hoverBg; };
            btn.MouseLeave += delegate
            {
                isPressed = false;
                btn.Background = normalBg;
            };
            btn.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                isPressed = true;
                btn.Background = pressedBg;
            };
            btn.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                bool trigger = isPressed;
                isPressed = false;
                btn.Background = hoverBg;
                if (trigger && onClick != null) onClick();
            };

            return btn;
        }

        private void UpdateModeVisuals()
        {
            if (_cardKeepOuter != null && _cardKeepInner != null)
            {
                bool keepSelected = !_immersiveMode;
                _cardKeepOuter.BorderBrush = keepSelected ? BrushAccentBlue : Brushes.Transparent;
                _cardKeepInner.BorderBrush = keepSelected ? Brushes.Transparent : BrushCardHairline;
                _cardKeepInner.Background = keepSelected ? BrushCardSelectedFill : BrushCardFill;
            }

            if (_cardHideOuter != null && _cardHideInner != null)
            {
                bool hideSelected = _immersiveMode;
                _cardHideOuter.BorderBrush = hideSelected ? BrushAccentBlue : Brushes.Transparent;
                _cardHideInner.BorderBrush = hideSelected ? Brushes.Transparent : BrushCardHairline;
                _cardHideInner.Background = hideSelected ? BrushCardSelectedFill : BrushCardFill;
            }

            if (_hideOptionsCard != null)
            {
                _hideOptionsCard.Visibility = _immersiveMode ? Visibility.Visible : Visibility.Collapsed;
            }

            ApplySegmentVisual(_segNativeMethod, _segNativeMethodText, !_koraManagedMethod);
            ApplySegmentVisual(_segKoraMethod, _segKoraMethodText, _koraManagedMethod);

            if (_taskbarSettingsLink != null)
            {
                _taskbarSettingsLink.Visibility = !_koraManagedMethod ? Visibility.Visible : Visibility.Collapsed;
            }

            ApplyPillSwitchState(_switchSecondary, _hideSecondaryMonitors);
            ApplyPillSwitchState(_switchTrayProxy, _trayProxyEnabled);
        }

        private void UpdateHotkeyVisuals()
        {
            for (int i = 0; i < _hotkeyOptions.Count; i++)
            {
                HotkeyOption opt = _hotkeyOptions[i];
                ApplySegmentVisual(opt.Segment, opt.LabelText, i == _selectedHotkeyIndex);
            }

            if (_hotkeyConflictText == null) return;
            if (_selectedHotkeyIndex < 0 || _selectedHotkeyIndex >= _hotkeyOptions.Count)
            {
                _hotkeyConflictText.Visibility = Visibility.Collapsed;
                return;
            }

            HotkeyOption current = _hotkeyOptions[_selectedHotkeyIndex];
            if (!current.Enabled)
            {
                _hotkeyConflictText.Visibility = Visibility.Collapsed;
                return;
            }

            bool available = true;
            if (_testHotkeyAvailable != null)
            {
                try
                {
                    available = _testHotkeyAvailable(current.Modifiers, current.Vk);
                }
                catch
                {
                    available = true;
                }
            }

            if (available)
            {
                _hotkeyConflictText.Visibility = Visibility.Collapsed;
            }
            else
            {
                _hotkeyConflictText.Text = Strings.T(
                    "该快捷键已被其他应用占用，建议切换或关闭。",
                    "This shortcut is already in use — try another or turn it off.");
                _hotkeyConflictText.Visibility = Visibility.Visible;
            }
        }

        private void ConfirmAndLaunch()
        {
            ApplySelectionToConfig();
            _confirmed = true;
            TrySetDialogResultAndClose(true);
        }

        private void CancelAndClose()
        {
            _confirmed = false;
            TrySetDialogResultAndClose(false);
        }

        internal void ApplySelectionToConfig()
        {
            _config.OnboardingCompleted = true;
            _config.Language = Strings.NormalizeLanguage(_selectedLanguage);

            if (!_immersiveMode)
            {
                _config.HidePrimaryTaskbar = false;
                _config.TaskbarHideMethod = AppConfig.MethodUserAutoHideEphemeral;
                _config.HideSecondaryTaskbars = false;
                _config.TrayProxyEnabled = false;
            }
            else
            {
                _config.HidePrimaryTaskbar = true;
                _config.TaskbarHideMethod = _koraManagedMethod
                    ? AppConfig.MethodKoraManagedAutoHide
                    : AppConfig.MethodUserAutoHideEphemeral;
                _config.HideSecondaryTaskbars = _hideSecondaryMonitors;
                _config.TrayProxyEnabled = _trayProxyEnabled;
            }

            if (_selectedHotkeyIndex >= 0 && _selectedHotkeyIndex < _hotkeyOptions.Count)
            {
                HotkeyOption opt = _hotkeyOptions[_selectedHotkeyIndex];
                if (opt.Enabled)
                {
                    _config.SpotlightHotkeyEnabled = true;
                    _config.SpotlightHotkeyModifiers = opt.Modifiers;
                    _config.SpotlightHotkeyKey = opt.Vk;
                }
                else
                {
                    _config.SpotlightHotkeyEnabled = false;
                }
            }

            _config.Normalize();
        }

        private void TrySetDialogResultAndClose(bool result)
        {
            try
            {
                DialogResult = result;
            }
            catch (InvalidOperationException)
            {
                Close();
            }
        }

        private static void OpenUriSafe(string uri)
        {
            if (string.IsNullOrWhiteSpace(uri)) return;
            try
            {
                Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("OnboardingUri", ex.Message);
            }
        }
    }
}
