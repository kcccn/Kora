using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Kora
{
    /// <summary>
    /// Authentic macOS Sequoia System Settings window for Kora.
    /// Opaque calm dark materials (~700x500 visible DIPs), custom macOS controls,
    /// progressive disclosure, live Win32 system introspection, and SemVer update checks.
    /// </summary>
    internal class SettingsWindow : ReusableWindow
    {
        private const uint MOD_ALT = NativeMethods.MOD_ALT;
        private const uint MOD_CONTROL = NativeMethods.MOD_CONTROL;
        private const uint MOD_SHIFT = NativeMethods.MOD_SHIFT;
        private const uint MOD_WIN = 0x0008u;
        private const uint VK_SPACE = NativeMethods.VK_SPACE;

        private const string GitHubRepoUrl = "https://github.com/kcccn/Kora";
        private const string OfficialSiteUrl = "https://kcccn.github.io/Kora/";
        private const string PrivacyPolicyUrl = "https://github.com/kcccn/Kora/blob/main/PRIVACY.md";
        private const string ReleasesApiUrl = "https://api.github.com/repos/kcccn/Kora/releases/latest";
        private const string ReleasesPageUrl = "https://github.com/kcccn/Kora/releases";
        private const string FallbackAppVersion = "1.1.0";

        private static readonly FontFamily FontMain = new FontFamily("Segoe UI, Microsoft YaHei UI");

        // Opaque macOS Sequoia dark materials (zero background bleed-through)
        private static readonly SolidColorBrush BrushSidebarBg = CreateFrozenBrush(0xFF, 0x22, 0x22, 0x24);
        private static readonly SolidColorBrush BrushCanvasBg = CreateFrozenBrush(0xFF, 0x1B, 0x1B, 0x1D);
        private static readonly SolidColorBrush BrushCardBg = CreateFrozenBrush(0xFF, 0x26, 0x26, 0x29);
        private static readonly SolidColorBrush BrushCardBorder = CreateFrozenBrush(0x1A, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushWindowBorder = CreateFrozenBrush(0x26, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSidebarDivider = CreateFrozenBrush(0x18, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushRowDivider = CreateFrozenBrush(0x14, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushNavSelected = CreateFrozenBrush(0x1E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushNavHover = CreateFrozenBrush(0x0E, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushRowHover = CreateFrozenBrush(0x0D, 0xFF, 0xFF, 0xFF);

        // macOS Sequoia sidebar icon badge colors
        private static readonly SolidColorBrush BrushBadgeGeneral = CreateFrozenBrush(0xFF, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushBadgeDock = CreateFrozenBrush(0xFF, 0x5E, 0x5C, 0xE6);
        private static readonly SolidColorBrush BrushBadgeSystem = CreateFrozenBrush(0xFF, 0x30, 0xD1, 0x58);
        private static readonly SolidColorBrush BrushBadgeAbout = CreateFrozenBrush(0xFF, 0x63, 0x63, 0x66);

        // Traffic light window controls
        private static readonly SolidColorBrush BrushTrafficClose = CreateFrozenBrush(0xFF, 0xFF, 0x5F, 0x57);
        private static readonly SolidColorBrush BrushTrafficCloseGlyph = CreateFrozenBrush(0xFF, 0x4D, 0x00, 0x00);
        private static readonly SolidColorBrush BrushTrafficMin = CreateFrozenBrush(0xFF, 0xFE, 0xBC, 0x2E);
        private static readonly SolidColorBrush BrushTrafficMinGlyph = CreateFrozenBrush(0xFF, 0x66, 0x43, 0x00);
        private static readonly SolidColorBrush BrushTrafficDisabled = CreateFrozenBrush(0xFF, 0x3A, 0x3A, 0x3D);
        private static readonly SolidColorBrush BrushTrafficRim = CreateFrozenBrush(0x28, 0x00, 0x00, 0x00);

        // macOS system accents & status colors
        private static readonly SolidColorBrush BrushAccentBlue = CreateFrozenBrush(0xFF, 0x0A, 0x84, 0xFF);
        private static readonly SolidColorBrush BrushAccentBlueHover = CreateFrozenBrush(0xFF, 0x26, 0x93, 0xFF);
        private static readonly SolidColorBrush BrushAccentBluePressed = CreateFrozenBrush(0xFF, 0x00, 0x6E, 0xE0);
        private static readonly SolidColorBrush BrushAccentGreen = CreateFrozenBrush(0xFF, 0x30, 0xD1, 0x58);
        private static readonly SolidColorBrush BrushAccentAmber = CreateFrozenBrush(0xFF, 0xFF, 0x9F, 0x0A);
        private static readonly SolidColorBrush BrushAccentRed = CreateFrozenBrush(0xFF, 0xFF, 0x45, 0x3A);
        private static readonly SolidColorBrush BrushStatusGray = CreateFrozenBrush(0xFF, 0x6E, 0x6E, 0x73);
        private static readonly SolidColorBrush BrushLinkBlue = CreateFrozenBrush(0xFF, 0x5A, 0xC8, 0xFA);

        // Controls (Toggle, Segmented Control, Push Buttons)
        private static readonly SolidColorBrush BrushToggleOff = CreateFrozenBrush(0xFF, 0x3A, 0x3A, 0x3C);
        private static readonly SolidColorBrush BrushSegTrack = CreateFrozenBrush(0xFF, 0x1C, 0x1C, 0x1F);
        private static readonly SolidColorBrush BrushSegTrackBorder = CreateFrozenBrush(0x16, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSegActive = CreateFrozenBrush(0xFF, 0x3C, 0x3C, 0x42);
        private static readonly SolidColorBrush BrushSegActiveBorder = CreateFrozenBrush(0x24, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushSegHover = CreateFrozenBrush(0x0E, 0xFF, 0xFF, 0xFF);

        private static readonly SolidColorBrush BrushBtnBg = CreateFrozenBrush(0xFF, 0x36, 0x36, 0x3A);
        private static readonly SolidColorBrush BrushBtnHover = CreateFrozenBrush(0xFF, 0x44, 0x44, 0x49);
        private static readonly SolidColorBrush BrushBtnPressed = CreateFrozenBrush(0xFF, 0x50, 0x50, 0x56);
        private static readonly SolidColorBrush BrushBtnBorder = CreateFrozenBrush(0x20, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushDangerHover = CreateFrozenBrush(0xFF, 0x44, 0x2B, 0x2B);
        private static readonly SolidColorBrush BrushDangerPressed = CreateFrozenBrush(0xFF, 0x52, 0x2E, 0x2E);

        // Opaque subtle alert / toast surfaces
        private static readonly SolidColorBrush BrushAmberSurface = CreateFrozenBrush(0xFF, 0x2C, 0x24, 0x1A);
        private static readonly SolidColorBrush BrushAmberBorder = CreateFrozenBrush(0x72, 0xFF, 0x9F, 0x0A);
        private static readonly SolidColorBrush BrushGreenSurface = CreateFrozenBrush(0xFF, 0x1D, 0x2A, 0x21);
        private static readonly SolidColorBrush BrushGreenBorder = CreateFrozenBrush(0x62, 0x30, 0xD1, 0x58);

        // Typography
        private static readonly SolidColorBrush BrushWhite = CreateFrozenBrush(0xFF, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushTextPrimary = CreateFrozenBrush(0xFF, 0xF5, 0xF5, 0xF7);
        private static readonly SolidColorBrush BrushTextSecondary = CreateFrozenBrush(0xFF, 0x98, 0x98, 0x9D);
        private static readonly SolidColorBrush BrushTextMuted = CreateFrozenBrush(0xFF, 0x6E, 0x6E, 0x73);
        private static readonly SolidColorBrush BrushFooterSep = CreateFrozenBrush(0xFF, 0x48, 0x48, 0x4A);

        // Authentic Kora Shell vector logo brushes (matching assets/kora.svg)
        private static readonly Brush BrushLogoBg = CreateLogoBgBrush();
        private static readonly Brush BrushLogoRim = CreateLogoRimBrush();
        private static readonly Brush BrushLogoShellBack = CreateLogoShellBackBrush();
        private static readonly Brush BrushLogoShellFront = CreateLogoShellFrontBrush();
        private static readonly SolidColorBrush BrushLogoTopBar = CreateFrozenBrush(0x38, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushLogoFrontRim = CreateFrozenBrush(0x57, 0xFF, 0xFF, 0xFF);
        private static readonly SolidColorBrush BrushLogoDockPill = CreateFrozenBrush(0x47, 0xFF, 0xFF, 0xFF);

        // Effects
        private static readonly DropShadowEffect WindowShadow = CreateShadow(24, 8, 0.48);
        private static readonly DropShadowEffect ThumbShadow = CreateShadow(3, 1, 0.28);
        private static readonly DropShadowEffect LogoHeroShadow = CreateShadow(18, 5, 0.42);

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static DropShadowEffect CreateShadow(double blur, double depth, double opacity)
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

        private static Brush CreateLogoBgBrush()
        {
            LinearGradientBrush lgb = new LinearGradientBrush(
                Color.FromRgb(0x1C, 0x20, 0x29),
                Color.FromRgb(0x0F, 0x12, 0x18),
                new Point(0, 0),
                new Point(0, 1));
            lgb.Freeze();
            return lgb;
        }

        private static Brush CreateLogoRimBrush()
        {
            LinearGradientBrush lgb = new LinearGradientBrush(
                Color.FromArgb(0x3D, 0xFF, 0xFF, 0xFF),
                Color.FromArgb(0x0D, 0xFF, 0xFF, 0xFF),
                new Point(0, 0),
                new Point(0, 1));
            lgb.Freeze();
            return lgb;
        }

        private static Brush CreateLogoShellBackBrush()
        {
            LinearGradientBrush lgb = new LinearGradientBrush(
                Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF),
                Color.FromArgb(0xD1, 0xCB, 0xD5, 0xE1),
                new Point(0, 0),
                new Point(1, 1));
            lgb.Freeze();
            return lgb;
        }

        private static Brush CreateLogoShellFrontBrush()
        {
            LinearGradientBrush lgb = new LinearGradientBrush(
                Color.FromRgb(0x38, 0xBD, 0xF8),
                Color.FromRgb(0x63, 0x66, 0xF1),
                new Point(0, 0),
                new Point(1, 1));
            lgb.Freeze();
            return lgb;
        }

        private sealed class ToggleControl
        {
            public Border Track;
            public Border Thumb;
            public bool IsOn;
            public bool IsEnabledState;

            public void SetState(bool isOn, bool enabled)
            {
                IsOn = isOn;
                IsEnabledState = enabled;
                Track.Background = isOn ? BrushAccentBlue : BrushToggleOff;
                Thumb.Margin = isOn ? new Thickness(18, 0, 0, 0) : new Thickness(2, 0, 0, 0);
                Track.Opacity = enabled ? 1.0 : 0.42;
                Track.Cursor = enabled ? Cursors.Hand : Cursors.Arrow;
            }
        }

        private sealed class SegmentItem
        {
            public string Value;
            public Border Pill;
            public TextBlock Label;
            public bool IsSelected;
        }

        private sealed class HotkeySegmentItem
        {
            public bool Enabled;
            public uint Modifiers;
            public uint Vk;
            public Border Pill;
            public TextBlock Label;
            public bool IsSelected;
        }

        private sealed class StatusDotRow
        {
            public Grid Root;
            public Border Dot;
            public TextBlock ValueText;

            public void SetStatus(string text, SolidColorBrush color, bool filled, string tooltip)
            {
                ValueText.Text = text;
                if (filled)
                {
                    Dot.Background = color;
                    Dot.BorderBrush = Brushes.Transparent;
                    Dot.BorderThickness = new Thickness(0);
                }
                else
                {
                    Dot.Background = Brushes.Transparent;
                    Dot.BorderBrush = color;
                    Dot.BorderThickness = new Thickness(1.5);
                }
                Root.ToolTip = string.IsNullOrWhiteSpace(tooltip) ? null : tooltip;
            }
        }

        private readonly KoraRuntimeActions _actions;
        private int _activeTab;
        private string _renderedLanguage;
        private bool _positionedOnce;
        private bool _suppressEvents;
        private bool _capturingHotkey;
        private bool _draggingSlider;
        private int _checkingUpdates;
        private volatile bool _isClosed;

        private string _feedbackMessage;
        private bool _feedbackIsSuccess;
        private string _updateStatusMessage;
        private bool _updateStatusIsPositive;
        private string _updateReleaseUrl;
        private string _updateReleaseTag;

        // Top-level layout refs
        private readonly Border[] _navButtons = new Border[4];
        private readonly Border[] _navIconBadges = new Border[4];
        private readonly TextBlock[] _navLabels = new TextBlock[4];
        private System.Windows.Shapes.Path _systemShieldCheckPath;
        private TextBlock _paneTitleText;
        private ScrollViewer _contentScroll;
        private StackPanel _contentHost;

        private Border _readOnlyBanner;
        private Border _feedbackBanner;
        private Border _feedbackDot;
        private TextBlock _feedbackText;

        // Tab 0 — General
        private readonly List<SegmentItem> _langSegments = new List<SegmentItem>();
        private ToggleControl _tglLaunchAtLogin;
        private ToggleControl _tglSpotlightEnabled;
        private StackPanel _pnlHotkeySection;
        private readonly List<HotkeySegmentItem> _hotkeySegments = new List<HotkeySegmentItem>();
        private Border _btnCaptureHotkey;
        private TextBlock _txtCaptureHotkey;
        private StackPanel _pnlHotkeyAlert;
        private Border _hotkeyAlertDot;
        private TextBlock _txtHotkeyAlert;
        private readonly List<SegmentItem> _searchEngineSegments = new List<SegmentItem>();

        // Tab 1 — Desktop & Dock
        private ToggleControl _tglMenuBarEnabled;
        private ToggleControl _tglMenuBarAllMonitors;
        private ToggleControl _tglReserveWorkArea;
        private ToggleControl _tglAdaptiveColor;
        private ToggleControl _tglDockEnabled;
        private readonly List<SegmentItem> _dockMonitorModeSegments = new List<SegmentItem>();
        private Border _segDockMonitorMode;
        private ToggleControl _tglDockAutoHide;
        private ToggleControl _tglDockMagnification;
        private ToggleControl _tglDockWindowPreviews;
        private Slider _sldIconSize;
        private TextBlock _txtIconSizeVal;

        // Tab 2 — System & Recovery
        private Border _crashBanner;
        private TextBlock _txtCrashSummary;
        private StatusDotRow _stPrimaryTaskbar;
        private StatusDotRow _stSecondaryTaskbar;
        private StatusDotRow _stTopWorkArea;
        private StatusDotRow _stTrayProxy;
        private StatusDotRow _stRecoveryHotkey;

        private ToggleControl _tglHidePrimaryTaskbar;
        private StackPanel _pnlTaskbarMethodSection;
        private readonly List<SegmentItem> _taskbarMethodSegments = new List<SegmentItem>();
        private TextBlock _lnkSystemTaskbarSettings;
        private ToggleControl _tglHideSecondary;
        private StackPanel _pnlTrayProxySection;
        private ToggleControl _tglTrayProxy;

        // Tab 3 — About
        private TextBlock _txtAboutVersion;
        private Border _btnCheckUpdates;
        private TextBlock _txtCheckUpdates;
        private TextBlock _txtUpdateStatus;
        private TextBlock _lnkUpdateRelease;
        private ToggleControl _tglDebugLogging;
        private ToggleControl _tglRedactTooltips;

        public SettingsWindow(KoraRuntimeActions actions)
        {
            _actions = actions ?? new KoraRuntimeActions();
            HideFromAltTab = false;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Topmost = false;

            // 700x500 visible window card + 14px margin on each side for soft drop shadow
            Rect work = SystemParameters.WorkArea;
            double targetW = Math.Min(728.0, Math.Max(660.0, work.Width - 20.0));
            double targetH = Math.Min(528.0, Math.Max(468.0, work.Height - 20.0));
            Width = targetW;
            Height = targetH;

            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = FontMain;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            ApplyDarkControlResources();
            BuildShellUI();

            PreviewKeyDown += OnSettingsPreviewKeyDown;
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
            _isClosed = true;
            base.OnClosed(e);
        }

        public void ShowOnTab(int tabIndex)
        {
            if (_isClosed) return;
            int clamped = tabIndex < 0 ? 0 : (tabIndex > 3 ? 3 : tabIndex);
            _capturingHotkey = false;
            _activeTab = clamped;

            string currentLang = Strings.IsEnglish ? "en-US" : "zh-CN";
            if (!string.Equals(_renderedLanguage, currentLang, StringComparison.Ordinal))
            {
                BuildShellUI();
            }
            else
            {
                RenderActiveTab();
            }

            RefreshLiveValues();
            EnsureOnScreen();

            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Show();

            bool prevTopmost = Topmost;
            try
            {
                Topmost = true;
                Activate();
                Focus();
            }
            catch { }
            finally
            {
                Topmost = prevTopmost;
            }
        }

        public void ReloadLanguage()
        {
            if (_isClosed) return;
            _capturingHotkey = false;
            BuildShellUI();
            RefreshLiveValues();
        }

        public void RefreshLiveValues()
        {
            if (_isClosed) return;

            AppConfig cfg = GetConfigSafe();
            TrustStatusSnapshot status = GetTrustStatusSafe();

            _suppressEvents = true;
            try
            {
                UpdateSidebarSelection(status);

                if (_readOnlyBanner != null)
                {
                    bool readOnly = cfg.IsReadOnlySchema || ConfigStore.IsReadOnlySchema;
                    _readOnlyBanner.Visibility = readOnly ? Visibility.Visible : Visibility.Collapsed;
                }

                UpdateFeedbackBanner();

                if (_activeTab == 0)
                {
                    SyncTabGeneral(cfg);
                }
                else if (_activeTab == 1)
                {
                    SyncTabDesktopAndDock(cfg);
                }
                else if (_activeTab == 2)
                {
                    SyncTabSystemAndRecovery(cfg, status);
                }
                else if (_activeTab == 3)
                {
                    SyncTabAbout(cfg, status);
                }
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void EnsureOnScreen()
        {
            Rect work = SystemParameters.WorkArea;
            if (!_positionedOnce
                || Left + Width < work.Left + 40
                || Left > work.Right - 40
                || Top + Height < work.Top + 40
                || Top > work.Bottom - 40)
            {
                Left = work.Left + Math.Max(0.0, (work.Width - Width) / 2.0);
                Top = work.Top + Math.Max(0.0, (work.Height - Height) / 2.0);
                _positionedOnce = true;
            }
        }

        private AppConfig GetConfigSafe()
        {
            AppConfig cfg = null;
            if (_actions.GetConfig != null)
            {
                try { cfg = _actions.GetConfig(); } catch { }
            }
            AppConfig result = cfg != null ? cfg.Clone() : new AppConfig();
            result.Normalize();
            return result;
        }

        private TrustStatusSnapshot GetTrustStatusSafe()
        {
            TrustStatusSnapshot snap = null;
            if (_actions.GetTrustStatus != null)
            {
                try { snap = _actions.GetTrustStatus(); } catch { }
            }
            if (snap == null)
            {
                snap = new TrustStatusSnapshot
                {
                    PrimaryTaskbarStatus = Strings.T("未改动", "Untouched"),
                    SecondaryTaskbarStatus = Strings.T("未改动", "Untouched"),
                    AppBarStatus = Strings.T("未占用", "Not reserved"),
                    TrayProxyStatus = Strings.T("未启用", "Disabled"),
                    SpotlightHotkeyStatus = FormatHotkeyDisplay(MOD_ALT, VK_SPACE),
                    PanicHotkeyStatus = "Ctrl+Alt+Shift+R",
                    WatchdogStatus = Strings.T("未运行", "Not running"),
                    DataDirectory = ConfigStore.GetDataDirectory(),
                    LocalFilesSummary = string.Empty,
                    HasLeftoverCrashJournal = false,
                    CrashJournalSummary = string.Empty,
                    IsTaskbarModifiedByKora = false,
                    IsWindowsAutoHideEnabled = false,
                    AppVersion = FallbackAppVersion
                };
            }
            return snap;
        }

        private void ApplyConfigMutation(Action<AppConfig> mutate)
        {
            if (_suppressEvents || mutate == null) return;
            AppConfig cfg = GetConfigSafe();
            mutate(cfg);
            cfg.Normalize();

            if (_actions.ApplyConfig != null)
            {
                try
                {
                    _actions.ApplyConfig(cfg);
                }
                catch (Exception ex)
                {
                    NativeMethods.LogDebug("SettingsApply", ex.Message);
                }
            }
            RefreshLiveValues();
        }

        private void SetFeedback(string message, bool isSuccess)
        {
            _feedbackMessage = message;
            _feedbackIsSuccess = isSuccess;
            UpdateFeedbackBanner();
        }

        private void UpdateFeedbackBanner()
        {
            if (_feedbackBanner == null || _feedbackText == null || _feedbackDot == null) return;
            if (string.IsNullOrWhiteSpace(_feedbackMessage))
            {
                _feedbackBanner.Visibility = Visibility.Collapsed;
                return;
            }
            _feedbackBanner.Visibility = Visibility.Visible;
            _feedbackBanner.Background = _feedbackIsSuccess ? BrushGreenSurface : BrushAmberSurface;
            _feedbackBanner.BorderBrush = _feedbackIsSuccess ? BrushGreenBorder : BrushAmberBorder;
            _feedbackDot.Background = _feedbackIsSuccess ? BrushAccentGreen : BrushAccentAmber;
            _feedbackText.Text = _feedbackMessage;
        }

        private void ApplyDarkControlResources()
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
                    "<Grid Background='Transparent' Margin='0,4,2,4'>" +
                    "<Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                    "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                    "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                    "<Track.Thumb>" +
                    "<Thumb>" +
                    "<Thumb.Template>" +
                    "<ControlTemplate TargetType='Thumb'>" +
                    "<Border x:Name='Bar' Background='#2EFFFFFF' CornerRadius='2'/>" +
                    "<ControlTemplate.Triggers>" +
                    "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bar' Property='Background' Value='#58FFFFFF'/></Trigger>" +
                    "<Trigger Property='IsDragging' Value='True'><Setter TargetName='Bar' Property='Background' Value='#78FFFFFF'/></Trigger>" +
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
                    "<Style TargetType='Slider'>" +
                    "<Setter Property='Height' Value='20'/>" +
                    "<Setter Property='IsMoveToPointEnabled' Value='True'/>" +
                    "<Setter Property='Template'>" +
                    "<Setter.Value>" +
                    "<ControlTemplate TargetType='Slider'>" +
                    "<Grid VerticalAlignment='Center'>" +
                    "<Border Height='3' CornerRadius='1.5' Background='#FF3A3A3E' VerticalAlignment='Center'/>" +
                    "<Track x:Name='PART_Track'>" +
                    "<Track.DecreaseRepeatButton>" +
                    "<RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>" +
                    "<RepeatButton.Template>" +
                    "<ControlTemplate TargetType='RepeatButton'>" +
                    "<Border Height='3' CornerRadius='1.5' Background='#FF0A84FF' VerticalAlignment='Center'/>" +
                    "</ControlTemplate>" +
                    "</RepeatButton.Template>" +
                    "</RepeatButton>" +
                    "</Track.DecreaseRepeatButton>" +
                    "<Track.IncreaseRepeatButton>" +
                    "<RepeatButton Command='Slider.IncreaseLarge' Opacity='0' Focusable='False'/>" +
                    "</Track.IncreaseRepeatButton>" +
                    "<Track.Thumb>" +
                    "<Thumb Width='14' Height='14' Cursor='Hand'>" +
                    "<Thumb.Template>" +
                    "<ControlTemplate TargetType='Thumb'>" +
                    "<Border Background='#FFFFFFFF' BorderBrush='#30000000' BorderThickness='1' CornerRadius='7'/>" +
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
            catch (Exception ex)
            {
                NativeMethods.LogDebug("SettingsTheme", ex.Message);
            }
        }

        // =====================================================================
        // Window Shell & Authentic macOS Sequoia Sidebar
        // =====================================================================
        private void BuildShellUI()
        {
            _renderedLanguage = Strings.IsEnglish ? "en-US" : "zh-CN";
            Title = Strings.T("Kora 设置", "Kora Settings");

            Border outerCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = BrushCanvasBg,
                BorderBrush = BrushWindowBorder,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(14),
                SnapsToDevicePixels = true,
                Effect = WindowShadow
            };

            Grid shell = new Grid();
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(194) });
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border sidebar = BuildSidebar();
            Grid.SetColumn(sidebar, 0);
            shell.Children.Add(sidebar);

            Grid rightPane = new Grid();
            rightPane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border header = BuildRightHeader();
            Grid.SetRow(header, 0);
            rightPane.Children.Add(header);

            _contentScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(20, 2, 20, 18)
            };

            _contentHost = new StackPanel();
            _contentScroll.Content = _contentHost;
            Grid.SetRow(_contentScroll, 1);
            rightPane.Children.Add(_contentScroll);

            Grid.SetColumn(rightPane, 1);
            shell.Children.Add(rightPane);

            outerCard.Child = shell;
            Content = outerCard;

            RenderActiveTab();
        }

        private Border BuildSidebar()
        {
            Border sidebar = new Border
            {
                Background = BrushSidebarBg,
                CornerRadius = new CornerRadius(13, 0, 0, 13),
                BorderBrush = BrushSidebarDivider,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(9, 12, 9, 14)
            };

            StackPanel root = new StackPanel();

            // Top draggable strip with authentic macOS traffic lights
            Border topBar = new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(4, 2, 4, 12)
            };
            topBar.MouseLeftButtonDown += OnDragWindowMouseDown;

            StackPanel trafficLights = BuildTrafficLights();
            topBar.Child = trafficLights;
            root.Children.Add(topBar);

            // Calm brand identity row: real Kora Shell vector logo + "Kora" (zero subtitle clutter)
            Border brandRow = new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(6, 2, 6, 14)
            };
            brandRow.MouseLeftButtonDown += OnDragWindowMouseDown;

            StackPanel brandStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            UIElement miniLogo = CreateKoraLogo(24, false);
            FrameworkElement miniLogoFe = miniLogo as FrameworkElement;
            if (miniLogoFe != null)
            {
                miniLogoFe.Margin = new Thickness(0, 0, 9, 0);
                miniLogoFe.VerticalAlignment = VerticalAlignment.Center;
            }
            brandStack.Children.Add(miniLogo);
            brandStack.Children.Add(new TextBlock
            {
                Text = "Kora",
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushTextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });
            brandRow.Child = brandStack;
            root.Children.Add(brandRow);

            // 4 Sequoia navigation rows
            SolidColorBrush[] badgeColors = new SolidColorBrush[]
            {
                BrushBadgeGeneral,
                BrushBadgeDock,
                BrushBadgeSystem,
                BrushBadgeAbout
            };
            string[] titles = new string[]
            {
                Strings.T("通用", "General"),
                Strings.T("桌面与程序坞", "Desktop & Dock"),
                Strings.T("系统与恢复", "System & Recovery"),
                Strings.T("关于", "About")
            };

            _systemShieldCheckPath = null;

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Border iconBadge = new Border
                {
                    Width = 20,
                    Height = 20,
                    CornerRadius = new CornerRadius(5),
                    Background = badgeColors[idx],
                    Margin = new Thickness(0, 0, 9, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = CreateSidebarIconGlyph(idx)
                };

                TextBlock label = new TextBlock
                {
                    Text = titles[idx],
                    FontSize = 13,
                    FontWeight = FontWeights.Normal,
                    Foreground = BrushTextPrimary,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };

                Grid row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(iconBadge, 0);
                Grid.SetColumn(label, 1);
                row.Children.Add(iconBadge);
                row.Children.Add(label);

                Border navBtn = new Border
                {
                    Height = 32,
                    CornerRadius = new CornerRadius(7),
                    Background = Brushes.Transparent,
                    Padding = new Thickness(8, 0, 8, 0),
                    Margin = new Thickness(0, 0, 0, 2),
                    Cursor = Cursors.Hand,
                    Child = row
                };

                navBtn.MouseEnter += delegate
                {
                    if (_activeTab != idx) navBtn.Background = BrushNavHover;
                };
                navBtn.MouseLeave += delegate
                {
                    if (_activeTab != idx) navBtn.Background = Brushes.Transparent;
                };
                navBtn.MouseLeftButtonUp += delegate
                {
                    if (_activeTab != idx)
                    {
                        _capturingHotkey = false;
                        _activeTab = idx;
                        RenderActiveTab();
                        RefreshLiveValues();
                    }
                };

                _navButtons[idx] = navBtn;
                _navIconBadges[idx] = iconBadge;
                _navLabels[idx] = label;
                root.Children.Add(navBtn);
            }

            sidebar.Child = root;
            return sidebar;
        }

        private StackPanel BuildTrafficLights()
        {
            StackPanel strip = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent
            };

            // Close dot (#FF5F57) with crisp vector 'x' on hover
            UIElement closeGlyph = CreateCloseDotGlyph();
            closeGlyph.Visibility = Visibility.Hidden;
            Border closeDot = new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                Background = BrushTrafficClose,
                BorderBrush = BrushTrafficRim,
                BorderThickness = new Thickness(0.5),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                ToolTip = Strings.T("关闭", "Close"),
                Child = closeGlyph
            };
            closeDot.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _capturingHotkey = false;
                Hide();
            };

            // Minimize dot (#FEBC2E) with crisp vector '-' on hover
            UIElement minGlyph = CreateMinDotGlyph();
            minGlyph.Visibility = Visibility.Hidden;
            Border minDot = new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                Background = BrushTrafficMin,
                BorderBrush = BrushTrafficRim,
                BorderThickness = new Thickness(0.5),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                ToolTip = Strings.T("最小化", "Minimize"),
                Child = minGlyph
            };
            minDot.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _capturingHotkey = false;
                WindowState = WindowState.Minimized;
            };

            // Disabled zoom dot (non-resizable preferences sheet)
            Border zoomDot = new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                Background = BrushTrafficDisabled,
                BorderBrush = BrushSidebarDivider,
                BorderThickness = new Thickness(0.5)
            };

            strip.MouseEnter += delegate
            {
                closeGlyph.Visibility = Visibility.Visible;
                minGlyph.Visibility = Visibility.Visible;
            };
            strip.MouseLeave += delegate
            {
                closeGlyph.Visibility = Visibility.Hidden;
                minGlyph.Visibility = Visibility.Hidden;
            };

            strip.Children.Add(closeDot);
            strip.Children.Add(minDot);
            strip.Children.Add(zoomDot);
            return strip;
        }

        private static UIElement CreateCloseDotGlyph()
        {
            Canvas c = new Canvas { Width = 10, Height = 10 };
            System.Windows.Shapes.Path x = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 3,3 L 7,7 M 7,3 L 3,7"),
                Stroke = BrushTrafficCloseGlyph,
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            c.Children.Add(x);
            return new Viewbox { Width = 8, Height = 8, Child = c, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        private static UIElement CreateMinDotGlyph()
        {
            Canvas c = new Canvas { Width = 10, Height = 10 };
            System.Windows.Shapes.Path dash = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 2.5,5 L 7.5,5"),
                Stroke = BrushTrafficMinGlyph,
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            c.Children.Add(dash);
            return new Viewbox { Width = 8, Height = 8, Child = c, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        private UIElement CreateSidebarIconGlyph(int index)
        {
            Canvas c = new Canvas { Width = 24, Height = 24 };

            if (index == 0)
            {
                // Crisp symmetric 8-tooth macOS gear
                double[] angles = new double[] { 0.0, 45.0, 90.0, 135.0 };
                for (int i = 0; i < angles.Length; i++)
                {
                    Rectangle tooth = new Rectangle
                    {
                        Width = 3.8,
                        Height = 17.6,
                        RadiusX = 1.4,
                        RadiusY = 1.4,
                        Fill = BrushWhite,
                        RenderTransformOrigin = new Point(0.5, 0.5),
                        RenderTransform = new RotateTransform(angles[i])
                    };
                    Canvas.SetLeft(tooth, 10.1);
                    Canvas.SetTop(tooth, 3.2);
                    c.Children.Add(tooth);
                }

                Ellipse ring = new Ellipse { Width = 13.0, Height = 13.0, Fill = BrushWhite };
                Canvas.SetLeft(ring, 5.5);
                Canvas.SetTop(ring, 5.5);
                c.Children.Add(ring);

                Ellipse hole = new Ellipse { Width = 5.6, Height = 5.6, Fill = BrushBadgeGeneral };
                Canvas.SetLeft(hole, 9.2);
                Canvas.SetTop(hole, 9.2);
                c.Children.Add(hole);
            }
            else if (index == 1)
            {
                // Desktop frame + Dock capsule
                Rectangle frame = new Rectangle
                {
                    Width = 18.0,
                    Height = 14.4,
                    RadiusX = 2.8,
                    RadiusY = 2.8,
                    Fill = Brushes.Transparent,
                    Stroke = BrushWhite,
                    StrokeThickness = 2.0
                };
                Canvas.SetLeft(frame, 3.0);
                Canvas.SetTop(frame, 4.8);
                c.Children.Add(frame);

                Rectangle dockPill = new Rectangle
                {
                    Width = 10.6,
                    Height = 2.6,
                    RadiusX = 1.3,
                    RadiusY = 1.3,
                    Fill = BrushWhite
                };
                Canvas.SetLeft(dockPill, 6.7);
                Canvas.SetTop(dockPill, 13.8);
                c.Children.Add(dockPill);
            }
            else if (index == 2)
            {
                // Rounded Apple-style shield with checkmark
                System.Windows.Shapes.Path shield = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 12,3.2 L 19.2,6.2 L 19.2,11.8 C 19.2,16.1 16.2,19.4 12,20.8 C 7.8,19.4 4.8,16.1 4.8,11.8 L 4.8,6.2 Z"),
                    Fill = BrushWhite
                };
                c.Children.Add(shield);

                _systemShieldCheckPath = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 8.6,12.1 L 11.0,14.5 L 15.6,9.7"),
                    Stroke = BrushBadgeSystem,
                    StrokeThickness = 2.1,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round
                };
                c.Children.Add(_systemShieldCheckPath);
            }
            else
            {
                // Info circle (i)
                Ellipse circle = new Ellipse
                {
                    Width = 16.4,
                    Height = 16.4,
                    Fill = Brushes.Transparent,
                    Stroke = BrushWhite,
                    StrokeThickness = 1.9
                };
                Canvas.SetLeft(circle, 3.8);
                Canvas.SetTop(circle, 3.8);
                c.Children.Add(circle);

                Ellipse dot = new Ellipse { Width = 2.4, Height = 2.4, Fill = BrushWhite };
                Canvas.SetLeft(dot, 10.8);
                Canvas.SetTop(dot, 7.2);
                c.Children.Add(dot);

                Rectangle stem = new Rectangle
                {
                    Width = 2.2,
                    Height = 5.8,
                    RadiusX = 1.1,
                    RadiusY = 1.1,
                    Fill = BrushWhite
                };
                Canvas.SetLeft(stem, 10.9);
                Canvas.SetTop(stem, 10.9);
                c.Children.Add(stem);
            }

            return new Viewbox
            {
                Width = 13,
                Height = 13,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = c
            };
        }

        private static UIElement CreateKoraLogo(double size, bool withShadow)
        {
            Canvas canvas = new Canvas { Width = 512, Height = 512 };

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
            canvas.Children.Add(bgRect);

            Rectangle rimRect = new Rectangle
            {
                Width = 470,
                Height = 470,
                RadiusX = 111,
                RadiusY = 111,
                Fill = Brushes.Transparent,
                Stroke = BrushLogoRim,
                StrokeThickness = 2
            };
            Canvas.SetLeft(rimRect, 21);
            Canvas.SetTop(rimRect, 21);
            canvas.Children.Add(rimRect);

            // Top menu bar hairline
            Rectangle topBar = new Rectangle
            {
                Width = 216,
                Height = 14,
                RadiusX = 7,
                RadiusY = 7,
                Fill = BrushLogoTopBar
            };
            Canvas.SetLeft(topBar, 148);
            Canvas.SetTop(topBar, 88);
            canvas.Children.Add(topBar);

            // Back frosted disc
            Ellipse backDisc = new Ellipse
            {
                Width = 192,
                Height = 192,
                Fill = BrushLogoShellBack,
                Opacity = 0.92
            };
            Canvas.SetLeft(backDisc, 136);
            Canvas.SetTop(backDisc, 146);
            canvas.Children.Add(backDisc);

            // Front translucent cyan-indigo disc
            Ellipse frontDisc = new Ellipse
            {
                Width = 176,
                Height = 176,
                Fill = BrushLogoShellFront,
                Opacity = 0.86
            };
            Canvas.SetLeft(frontDisc, 196);
            Canvas.SetTop(frontDisc, 184);
            canvas.Children.Add(frontDisc);

            Ellipse frontRim = new Ellipse
            {
                Width = 174,
                Height = 174,
                Fill = Brushes.Transparent,
                Stroke = BrushLogoFrontRim,
                StrokeThickness = 2
            };
            Canvas.SetLeft(frontRim, 197);
            Canvas.SetTop(frontRim, 185);
            canvas.Children.Add(frontRim);

            // Bottom dock capsule
            Rectangle dockPill = new Rectangle
            {
                Width = 128,
                Height = 18,
                RadiusX = 9,
                RadiusY = 9,
                Fill = BrushLogoDockPill
            };
            Canvas.SetLeft(dockPill, 192);
            Canvas.SetTop(dockPill, 408);
            canvas.Children.Add(dockPill);

            Viewbox vb = new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Child = canvas
            };
            if (withShadow)
            {
                vb.Effect = LogoHeroShadow;
            }
            return vb;
        }

        private Border BuildRightHeader()
        {
            Border header = new Border
            {
                Padding = new Thickness(20, 16, 20, 12),
                Background = Brushes.Transparent
            };
            header.MouseLeftButtonDown += OnDragWindowMouseDown;

            _paneTitleText = new TextBlock
            {
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushTextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Child = _paneTitleText;
            return header;
        }

        private void OnDragWindowMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void UpdateSidebarSelection(TrustStatusSnapshot status)
        {
            for (int i = 0; i < 4; i++)
            {
                if (_navButtons[i] != null)
                {
                    _navButtons[i].Background = (_activeTab == i) ? BrushNavSelected : Brushes.Transparent;
                }
                if (_navLabels[i] != null)
                {
                    _navLabels[i].FontWeight = (_activeTab == i) ? FontWeights.SemiBold : FontWeights.Normal;
                    _navLabels[i].Foreground = (_activeTab == i) ? BrushWhite : BrushTextPrimary;
                }
            }

            SolidColorBrush sysColor = status.HasLeftoverCrashJournal ? BrushAccentAmber : BrushBadgeSystem;
            if (_navIconBadges[2] != null)
            {
                _navIconBadges[2].Background = sysColor;
            }
            if (_systemShieldCheckPath != null)
            {
                _systemShieldCheckPath.Stroke = sysColor;
            }
        }

        private void RenderActiveTab()
        {
            if (_contentHost == null) return;
            _contentHost.Children.Clear();
            if (_contentScroll != null) _contentScroll.ScrollToTop();

            string[] titles = new string[]
            {
                Strings.T("通用", "General"),
                Strings.T("桌面与程序坞", "Desktop & Dock"),
                Strings.T("系统与恢复", "System & Recovery"),
                Strings.T("关于", "About")
            };
            if (_paneTitleText != null)
            {
                _paneTitleText.Text = titles[_activeTab];
            }

            // Read-only forward-schema banner (hidden unless SchemaVersion > 1)
            _readOnlyBanner = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = BrushAmberSurface,
                BorderBrush = BrushAmberBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 10),
                Visibility = Visibility.Collapsed,
                Child = new TextBlock
                {
                    Text = Strings.T(
                        "配置文件版本较新，当前为只读模式",
                        "Newer settings schema detected; running read-only"),
                    FontSize = 12,
                    Foreground = BrushTextPrimary,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            _contentHost.Children.Add(_readOnlyBanner);

            // Transient feedback toast (appears ONLY after user triggers an action)
            _feedbackBanner = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = BrushGreenSurface,
                BorderBrush = BrushGreenBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 10),
                Visibility = Visibility.Collapsed
            };
            Grid fbGrid = new Grid();
            fbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _feedbackDot = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(4),
                Background = BrushAccentGreen,
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_feedbackDot, 0);
            fbGrid.Children.Add(_feedbackDot);

            _feedbackText = new TextBlock
            {
                FontSize = 12,
                Foreground = BrushTextPrimary,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_feedbackText, 1);
            fbGrid.Children.Add(_feedbackText);

            TextBlock fbDismiss = new TextBlock
            {
                Text = "×",
                FontSize = 14,
                Foreground = BrushTextSecondary,
                Padding = new Thickness(8, 0, 2, 0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            fbDismiss.MouseEnter += delegate { fbDismiss.Foreground = BrushWhite; };
            fbDismiss.MouseLeave += delegate { fbDismiss.Foreground = BrushTextSecondary; };
            fbDismiss.MouseLeftButtonUp += delegate
            {
                _feedbackMessage = null;
                UpdateFeedbackBanner();
            };
            Grid.SetColumn(fbDismiss, 2);
            fbGrid.Children.Add(fbDismiss);

            _feedbackBanner.Child = fbGrid;
            _contentHost.Children.Add(_feedbackBanner);

            if (_activeTab == 0)
            {
                BuildTabGeneral(_contentHost);
            }
            else if (_activeTab == 1)
            {
                BuildTabDesktopAndDock(_contentHost);
            }
            else if (_activeTab == 2)
            {
                BuildTabSystemAndRecovery(_contentHost);
            }
            else
            {
                BuildTabAbout(_contentHost);
            }
        }

        // =====================================================================
        // TAB 0 — 通用 (General)
        // =====================================================================
        private void BuildTabGeneral(StackPanel host)
        {
            // Group 1: Language + Launch at Login
            Border cardGeneral = CreateGroupCard();
            StackPanel g1 = new StackPanel();

            _langSegments.Clear();
            g1.Children.Add(CreateSettingRow(
                Strings.T("语言", "Language"),
                null,
                CreateSegmentedControl(
                    _langSegments,
                    new string[] { "auto", "zh-CN", "en-US" },
                    new string[] { Strings.T("自动", "Auto"), "中文", "EN" },
                    delegate(string val)
                    {
                        Strings.SetLanguage(val);
                        ApplyConfigMutation(delegate(AppConfig cfg) { cfg.Language = val; });
                        ReloadLanguage();
                    })));

            g1.Children.Add(CreateInsetDivider());

            _tglLaunchAtLogin = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.LaunchAtLogin = isOn; });
            });
            g1.Children.Add(CreateSettingRow(
                Strings.T("开机自动启动", "Launch at Login"),
                null,
                _tglLaunchAtLogin.Track));

            cardGeneral.Child = g1;
            host.Children.Add(cardGeneral);

            // Group 2: Spotlight
            host.Children.Add(CreateSectionHeader(Strings.T("聚焦搜索", "Spotlight"), false));

            Border cardSpot = CreateGroupCard();
            StackPanel g2 = new StackPanel();

            _tglSpotlightEnabled = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.SpotlightEnabled = isOn; });
            });
            g2.Children.Add(CreateSettingRow(
                Strings.T("启用聚焦搜索", "Enable Spotlight"),
                null,
                _tglSpotlightEnabled.Track));

            g2.Children.Add(CreateInsetDivider());

            // Shortcut row: clean segmented presets + Custom button + conditional amber warning ONLY on conflict
            _pnlHotkeySection = new StackPanel { Margin = new Thickness(14, 10, 14, 10) };

            _pnlHotkeySection.Children.Add(new TextBlock
            {
                Text = Strings.T("快捷键", "Shortcut"),
                FontSize = 13,
                Foreground = BrushTextPrimary,
                Margin = new Thickness(0, 0, 0, 8)
            });

            WrapPanel hkControls = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _hotkeySegments.Clear();
            Border hkSegTrack = new Border
            {
                Height = 28,
                CornerRadius = new CornerRadius(7),
                Background = BrushSegTrack,
                BorderBrush = BrushSegTrackBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(2),
                Margin = new Thickness(0, 0, 8, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel hkSegPanel = new StackPanel { Orientation = Orientation.Horizontal };
            AddHotkeySegment(hkSegPanel, true, MOD_ALT, VK_SPACE, "Alt+Space");
            AddHotkeySegment(hkSegPanel, true, MOD_ALT | MOD_SHIFT, VK_SPACE, "Alt+Shift+Space");
            AddHotkeySegment(hkSegPanel, true, MOD_CONTROL | MOD_SHIFT, VK_SPACE, "Ctrl+Shift+Space");
            AddHotkeySegment(hkSegPanel, false, 0u, 0u, Strings.T("关闭", "Off"));
            hkSegTrack.Child = hkSegPanel;
            hkControls.Children.Add(hkSegTrack);

            _txtCaptureHotkey = new TextBlock
            {
                Text = Strings.T("自定义", "Custom"),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = BrushTextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _btnCaptureHotkey = new Border
            {
                Height = 28,
                CornerRadius = new CornerRadius(6),
                Background = BrushBtnBg,
                BorderBrush = BrushBtnBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 0, 0, 2),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = _txtCaptureHotkey
            };
            _btnCaptureHotkey.MouseEnter += delegate
            {
                if (!_capturingHotkey) _btnCaptureHotkey.Background = BrushBtnHover;
            };
            _btnCaptureHotkey.MouseLeave += delegate
            {
                UpdateHotkeyVisuals(GetConfigSafe());
            };
            _btnCaptureHotkey.MouseLeftButtonUp += delegate
            {
                _capturingHotkey = !_capturingHotkey;
                UpdateHotkeyVisuals(GetConfigSafe());
            };
            hkControls.Children.Add(_btnCaptureHotkey);
            _pnlHotkeySection.Children.Add(hkControls);

            // Inline warning/capture hint — COLLAPSED unless conflict or capturing!
            _pnlHotkeyAlert = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 0),
                Visibility = Visibility.Collapsed
            };
            _hotkeyAlertDot = new Border
            {
                Width = 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = BrushAccentAmber,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _txtHotkeyAlert = new TextBlock
            {
                FontSize = 11,
                Foreground = BrushAccentAmber,
                VerticalAlignment = VerticalAlignment.Center
            };
            _pnlHotkeyAlert.Children.Add(_hotkeyAlertDot);
            _pnlHotkeyAlert.Children.Add(_txtHotkeyAlert);
            _pnlHotkeySection.Children.Add(_pnlHotkeyAlert);

            g2.Children.Add(_pnlHotkeySection);
            g2.Children.Add(CreateInsetDivider());

            // Default Search Engine
            _searchEngineSegments.Clear();
            g2.Children.Add(CreateSettingRow(
                Strings.T("默认搜索引擎", "Search Engine"),
                null,
                CreateSegmentedControl(
                    _searchEngineSegments,
                    new string[] { "bing", "google", "duckduckgo", "baidu" },
                    new string[] { "Bing", "Google", "DuckDuckGo", Strings.T("百度", "Baidu") },
                    delegate(string engine)
                    {
                        ApplyConfigMutation(delegate(AppConfig cfg) { cfg.SearchEngine = engine; });
                    })));

            cardSpot.Child = g2;
            host.Children.Add(cardSpot);
        }

        private void AddHotkeySegment(Panel parent, bool enabled, uint mods, uint vk, string label)
        {
            TextBlock tb = new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                FontWeight = FontWeights.Normal,
                Foreground = BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Border pill = new Border
            {
                Height = 22,
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 0, 8, 0),
                Cursor = Cursors.Hand,
                Child = tb
            };
            HotkeySegmentItem item = new HotkeySegmentItem
            {
                Enabled = enabled,
                Modifiers = mods,
                Vk = vk,
                Pill = pill,
                Label = tb,
                IsSelected = false
            };
            pill.MouseEnter += delegate
            {
                if (!item.IsSelected) pill.Background = BrushSegHover;
            };
            pill.MouseLeave += delegate
            {
                if (!item.IsSelected) pill.Background = Brushes.Transparent;
            };
            pill.MouseLeftButtonUp += delegate
            {
                if (_suppressEvents) return;
                _capturingHotkey = false;
                ApplyConfigMutation(delegate(AppConfig cfg)
                {
                    cfg.SpotlightHotkeyEnabled = enabled;
                    if (enabled)
                    {
                        cfg.SpotlightHotkeyModifiers = mods;
                        cfg.SpotlightHotkeyKey = vk;
                    }
                });
            };
            _hotkeySegments.Add(item);
            parent.Children.Add(pill);
        }

        private void SyncTabGeneral(AppConfig cfg)
        {
            UpdateSegmentedSelection(_langSegments, cfg.Language);
            if (_tglLaunchAtLogin != null) _tglLaunchAtLogin.SetState(cfg.LaunchAtLogin, true);
            if (_tglSpotlightEnabled != null) _tglSpotlightEnabled.SetState(cfg.SpotlightEnabled, true);
            if (_pnlHotkeySection != null) _pnlHotkeySection.Opacity = cfg.SpotlightEnabled ? 1.0 : 0.45;
            UpdateSegmentedSelection(_searchEngineSegments, cfg.SearchEngine);
            UpdateHotkeyVisuals(cfg);
        }

        private void UpdateHotkeyVisuals(AppConfig cfg)
        {
            bool matchedPreset = false;
            for (int i = 0; i < _hotkeySegments.Count; i++)
            {
                HotkeySegmentItem item = _hotkeySegments[i];
                bool selected;
                if (!item.Enabled)
                {
                    selected = !cfg.SpotlightHotkeyEnabled;
                }
                else
                {
                    selected = cfg.SpotlightHotkeyEnabled
                        && cfg.SpotlightHotkeyModifiers == item.Modifiers
                        && cfg.SpotlightHotkeyKey == item.Vk;
                }
                if (selected) matchedPreset = true;
                bool activeVisual = selected && !_capturingHotkey;
                item.IsSelected = activeVisual;
                item.Pill.Background = activeVisual ? BrushSegActive : Brushes.Transparent;
                item.Pill.BorderBrush = activeVisual ? BrushSegActiveBorder : Brushes.Transparent;
                item.Label.Foreground = activeVisual ? BrushWhite : BrushTextSecondary;
                item.Label.FontWeight = activeVisual ? FontWeights.Medium : FontWeights.Normal;
            }

            if (_btnCaptureHotkey != null && _txtCaptureHotkey != null)
            {
                if (_capturingHotkey)
                {
                    _btnCaptureHotkey.Background = BrushAccentBlue;
                    _btnCaptureHotkey.BorderBrush = BrushAccentBlue;
                    _txtCaptureHotkey.Foreground = BrushWhite;
                    _txtCaptureHotkey.Text = Strings.T("请按键…", "Press…");
                }
                else if (cfg.SpotlightHotkeyEnabled && !matchedPreset)
                {
                    _btnCaptureHotkey.Background = BrushSegActive;
                    _btnCaptureHotkey.BorderBrush = BrushAccentBlue;
                    _txtCaptureHotkey.Foreground = BrushWhite;
                    _txtCaptureHotkey.Text = FormatHotkeyDisplay(cfg.SpotlightHotkeyModifiers, cfg.SpotlightHotkeyKey);
                }
                else
                {
                    _btnCaptureHotkey.Background = BrushBtnBg;
                    _btnCaptureHotkey.BorderBrush = BrushBtnBorder;
                    _txtCaptureHotkey.Foreground = BrushTextPrimary;
                    _txtCaptureHotkey.Text = Strings.T("自定义", "Custom");
                }
            }

            if (_pnlHotkeyAlert == null || _hotkeyAlertDot == null || _txtHotkeyAlert == null) return;

            if (_capturingHotkey)
            {
                _hotkeyAlertDot.Background = BrushLinkBlue;
                _txtHotkeyAlert.Foreground = BrushLinkBlue;
                _txtHotkeyAlert.Text = Strings.T("按下修饰键 + 按键，Esc 取消", "Press modifier + key, Esc to cancel");
                _pnlHotkeyAlert.Visibility = Visibility.Visible;
                return;
            }

            if (!cfg.SpotlightEnabled || !cfg.SpotlightHotkeyEnabled)
            {
                _pnlHotkeyAlert.Visibility = Visibility.Collapsed;
                return;
            }

            bool available = true;
            if (_actions.TestHotkeyAvailable != null)
            {
                try
                {
                    available = _actions.TestHotkeyAvailable(cfg.SpotlightHotkeyModifiers, cfg.SpotlightHotkeyKey);
                }
                catch
                {
                    available = true;
                }
            }

            if (!available)
            {
                string display = FormatHotkeyDisplay(cfg.SpotlightHotkeyModifiers, cfg.SpotlightHotkeyKey);
                _hotkeyAlertDot.Background = BrushAccentAmber;
                _txtHotkeyAlert.Foreground = BrushAccentAmber;
                _txtHotkeyAlert.Text = string.Format(
                    Strings.T("{0} 已被其他应用占用", "{0} is already in use"),
                    display);
                _pnlHotkeyAlert.Visibility = Visibility.Visible;
            }
            else
            {
                _pnlHotkeyAlert.Visibility = Visibility.Collapsed;
            }
        }

        private void OnSettingsPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_capturingHotkey)
            {
                Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;
                if (key == Key.Escape)
                {
                    _capturingHotkey = false;
                    UpdateHotkeyVisuals(GetConfigSafe());
                    e.Handled = true;
                    return;
                }

                if (IsModifierKey(key))
                {
                    e.Handled = true;
                    return;
                }

                uint mods = GetCurrentWin32Modifiers();
                if (mods == 0u)
                {
                    if (_pnlHotkeyAlert != null && _hotkeyAlertDot != null && _txtHotkeyAlert != null)
                    {
                        _hotkeyAlertDot.Background = BrushAccentAmber;
                        _txtHotkeyAlert.Foreground = BrushAccentAmber;
                        _txtHotkeyAlert.Text = Strings.T(
                            "请同时按住 Ctrl / Alt / Shift / Win",
                            "Hold at least one modifier (Ctrl / Alt / Shift / Win)");
                        _pnlHotkeyAlert.Visibility = Visibility.Visible;
                    }
                    e.Handled = true;
                    return;
                }

                int vkInt = KeyInterop.VirtualKeyFromKey(key);
                if (vkInt > 0)
                {
                    uint vk = (uint)vkInt;
                    _capturingHotkey = false;
                    ApplyConfigMutation(delegate(AppConfig cfg)
                    {
                        cfg.SpotlightHotkeyEnabled = true;
                        cfg.SpotlightHotkeyModifiers = mods;
                        cfg.SpotlightHotkeyKey = vk;
                    });
                }
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Escape)
            {
                Hide();
                e.Handled = true;
            }
        }

        private static bool IsModifierKey(Key key)
        {
            return key == Key.LeftCtrl || key == Key.RightCtrl
                || key == Key.LeftAlt || key == Key.RightAlt
                || key == Key.LeftShift || key == Key.RightShift
                || key == Key.LWin || key == Key.RWin
                || key == Key.System;
        }

        private static uint GetCurrentWin32Modifiers()
        {
            uint mods = 0u;
            ModifierKeys mk = Keyboard.Modifiers;
            if ((mk & ModifierKeys.Alt) != 0) mods |= MOD_ALT;
            if ((mk & ModifierKeys.Control) != 0) mods |= MOD_CONTROL;
            if ((mk & ModifierKeys.Shift) != 0) mods |= MOD_SHIFT;
            if ((mk & ModifierKeys.Windows) != 0
                || Keyboard.IsKeyDown(Key.LWin)
                || Keyboard.IsKeyDown(Key.RWin))
            {
                mods |= MOD_WIN;
            }
            return mods;
        }

        // =====================================================================
        // TAB 1 — 桌面与程序坞 (Desktop & Dock)
        // =====================================================================
        private void BuildTabDesktopAndDock(StackPanel host)
        {
            host.Children.Add(CreateSectionHeader(Strings.T("顶部菜单栏", "Menu Bar"), true));

            Border cardBar = CreateGroupCard();
            StackPanel g1 = new StackPanel();

            _tglMenuBarEnabled = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.MenuBarEnabled = isOn; });
            });
            g1.Children.Add(CreateSettingRow(
                Strings.T("显示菜单栏", "Show Menu Bar"),
                null,
                _tglMenuBarEnabled.Track));

            g1.Children.Add(CreateInsetDivider());

            _tglMenuBarAllMonitors = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.MenuBarAllMonitors = isOn; });
            });
            g1.Children.Add(CreateSettingRow(
                Strings.T("所有显示器显示菜单栏", "Show on All Displays"),
                null,
                _tglMenuBarAllMonitors.Track));

            g1.Children.Add(CreateInsetDivider());

            _tglReserveWorkArea = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.ReserveTopWorkArea = isOn; });
            });
            g1.Children.Add(CreateSettingRow(
                Strings.T("为菜单栏预留工作区", "Reserve Top Work Area"),
                null,
                _tglReserveWorkArea.Track));

            g1.Children.Add(CreateInsetDivider());

            _tglAdaptiveColor = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.AdaptiveColorSampling = isOn; });
            });
            g1.Children.Add(CreateSettingRow(
                Strings.T("根据窗口自动变色", "Adaptive Menu Bar Color"),
                null,
                _tglAdaptiveColor.Track));

            cardBar.Child = g1;
            host.Children.Add(cardBar);

            host.Children.Add(CreateSectionHeader(Strings.T("程序坞", "Dock"), false));

            Border cardDock = CreateGroupCard();
            StackPanel g2 = new StackPanel();

            _tglDockEnabled = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.DockEnabled = isOn; });
            });
            g2.Children.Add(CreateSettingRow(
                Strings.T("显示程序坞", "Show Dock"),
                null,
                _tglDockEnabled.Track));

            g2.Children.Add(CreateInsetDivider());

            _dockMonitorModeSegments.Clear();
            _segDockMonitorMode = CreateSegmentedControl(
                _dockMonitorModeSegments,
                new string[] { AppConfig.DockMonitorPrimary, AppConfig.DockMonitorFollowCursor },
                new string[] { Strings.T("主屏", "Primary"), Strings.T("跟随鼠标", "Follow Cursor") },
                delegate(string mode)
                {
                    ApplyConfigMutation(delegate(AppConfig cfg) { cfg.DockMonitorMode = mode; });
                });
            g2.Children.Add(CreateSettingRow(
                Strings.T("显示位置", "Display"),
                null,
                _segDockMonitorMode));

            g2.Children.Add(CreateInsetDivider());

            _tglDockAutoHide = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.DockSmartAutoHide = isOn; });
            });
            g2.Children.Add(CreateSettingRow(
                Strings.T("智能自动隐藏", "Smart Auto-Hide"),
                null,
                _tglDockAutoHide.Track));

            g2.Children.Add(CreateInsetDivider());

            _tglDockMagnification = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.DockMagnification = isOn; });
            });
            g2.Children.Add(CreateSettingRow(
                Strings.T("图标悬停放大", "Hover Magnification"),
                null,
                _tglDockMagnification.Track));

            g2.Children.Add(CreateInsetDivider());

            _tglDockWindowPreviews = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.DockWindowPreviews = isOn; });
            });
            g2.Children.Add(CreateSettingRow(
                Strings.T("窗口缩略图预览", "Window Previews"),
                null,
                _tglDockWindowPreviews.Track));

            g2.Children.Add(CreateInsetDivider());

            // Icon Size row (inline sleek slider + tabular numeric readout)
            StackPanel sizeControl = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            _sldIconSize = new Slider
            {
                Width = 148,
                Minimum = AppConfig.MinDockBaseIconSize,
                Maximum = AppConfig.MaxDockBaseIconSize,
                Value = AppConfig.DefaultDockBaseIconSize,
                TickFrequency = 2.0,
                IsSnapToTickEnabled = true,
                VerticalAlignment = VerticalAlignment.Center
            };
            Action commitIconSize = delegate
            {
                if (_suppressEvents || _sldIconSize == null) return;
                int rounded = (int)Math.Round(_sldIconSize.Value);
                AppConfig current = GetConfigSafe();
                if ((int)Math.Round(current.DockBaseIconSize) == rounded) return;
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.DockBaseIconSize = rounded; });
            };
            _sldIconSize.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler(delegate
            {
                _draggingSlider = true;
            }));
            _sldIconSize.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(delegate
            {
                _draggingSlider = false;
                commitIconSize();
            }));
            _sldIconSize.ValueChanged += delegate(object sender, RoutedPropertyChangedEventArgs<double> e)
            {
                int rounded = (int)Math.Round(e.NewValue);
                if (_txtIconSizeVal != null) _txtIconSizeVal.Text = rounded + " px";
                if (!_suppressEvents && !_draggingSlider && Mouse.LeftButton != MouseButtonState.Pressed)
                {
                    commitIconSize();
                }
            };
            _sldIconSize.PreviewMouseLeftButtonUp += delegate
            {
                if (!_suppressEvents && !_draggingSlider)
                {
                    commitIconSize();
                }
            };

            _txtIconSizeVal = new TextBlock
            {
                Text = "46 px",
                FontSize = 12,
                Foreground = BrushTextSecondary,
                Width = 40,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            sizeControl.Children.Add(_sldIconSize);
            sizeControl.Children.Add(_txtIconSizeVal);

            g2.Children.Add(CreateSettingRow(
                Strings.T("图标大小", "Icon Size"),
                null,
                sizeControl));

            g2.Children.Add(CreateInsetDivider());

            Border resetDockBtn = CreateButton(
                Strings.T("恢复默认", "Reset Default"),
                ButtonKind.Secondary,
                delegate
                {
                    ApplyConfigMutation(delegate(AppConfig cfg)
                    {
                        cfg.PinnedDockItems = new List<PinnedDockItem>();
                    });
                    SetFeedback(Strings.T("已恢复默认固定应用", "Pinned apps reset to default"), true);
                });
            g2.Children.Add(CreateSettingRow(
                Strings.T("固定应用", "Pinned Apps"),
                null,
                resetDockBtn));

            cardDock.Child = g2;
            host.Children.Add(cardDock);
        }

        private void SyncTabDesktopAndDock(AppConfig cfg)
        {
            if (_tglMenuBarEnabled != null) _tglMenuBarEnabled.SetState(cfg.MenuBarEnabled, true);
            if (_tglMenuBarAllMonitors != null) _tglMenuBarAllMonitors.SetState(cfg.MenuBarAllMonitors, cfg.MenuBarEnabled);
            if (_tglReserveWorkArea != null) _tglReserveWorkArea.SetState(cfg.ReserveTopWorkArea, cfg.MenuBarEnabled);
            if (_tglAdaptiveColor != null) _tglAdaptiveColor.SetState(cfg.AdaptiveColorSampling, cfg.MenuBarEnabled);

            if (_tglDockEnabled != null) _tglDockEnabled.SetState(cfg.DockEnabled, true);
            UpdateSegmentedSelection(_dockMonitorModeSegments, cfg.DockMonitorMode);
            if (_segDockMonitorMode != null)
            {
                _segDockMonitorMode.IsHitTestVisible = cfg.DockEnabled;
                _segDockMonitorMode.Opacity = cfg.DockEnabled ? 1.0 : 0.42;
            }
            if (_tglDockAutoHide != null) _tglDockAutoHide.SetState(cfg.DockSmartAutoHide, cfg.DockEnabled);
            if (_tglDockMagnification != null) _tglDockMagnification.SetState(cfg.DockMagnification, cfg.DockEnabled);
            if (_tglDockWindowPreviews != null) _tglDockWindowPreviews.SetState(cfg.DockWindowPreviews, cfg.DockEnabled);

            if (_sldIconSize != null)
            {
                double clamped = Math.Max(AppConfig.MinDockBaseIconSize, Math.Min(AppConfig.MaxDockBaseIconSize, cfg.DockBaseIconSize));
                _sldIconSize.Value = clamped;
                _sldIconSize.IsEnabled = cfg.DockEnabled;
                _sldIconSize.Opacity = cfg.DockEnabled ? 1.0 : 0.42;
                if (_txtIconSizeVal != null) _txtIconSizeVal.Text = ((int)Math.Round(clamped)) + " px";
            }
        }

        // =====================================================================
        // TAB 2 — 系统与恢复 (System & Recovery)
        // =====================================================================
        private void BuildTabSystemAndRecovery(StackPanel host)
        {
            // Conditional compact amber banner ONLY when leftover crash journal exists
            _crashBanner = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = BrushAmberSurface,
                BorderBrush = BrushAmberBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 10),
                Visibility = Visibility.Collapsed
            };
            Grid crashGrid = new Grid();
            crashGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            crashGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            crashGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border crashDot = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(4),
                Background = BrushAccentAmber,
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(crashDot, 0);
            crashGrid.Children.Add(crashDot);

            _txtCrashSummary = new TextBlock
            {
                Text = Strings.T("上次未正常退出，已切换至安全模式", "Previous session ended unexpectedly; started in Safe Mode"),
                FontSize = 12,
                Foreground = BrushTextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(_txtCrashSummary, 1);
            crashGrid.Children.Add(_txtCrashSummary);

            Border crashRestoreBtn = CreateButton(
                Strings.T("一键恢复", "Restore"),
                ButtonKind.Primary,
                OnRestoreWindowsNow);
            Grid.SetColumn(crashRestoreBtn, 2);
            crashGrid.Children.Add(crashRestoreBtn);

            _crashBanner.Child = crashGrid;
            host.Children.Add(_crashBanner);

            // Group 1 — Current Status (with quiet Refresh link on section header)
            Grid statusHeader = new Grid { Margin = new Thickness(6, 2, 6, 6) };
            statusHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statusHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            statusHeader.Children.Add(new TextBlock
            {
                Text = Strings.T("当前状态", "Current Status"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            });

            TextBlock refreshLink = new TextBlock
            {
                Text = Strings.T("刷新", "Refresh"),
                FontSize = 12,
                Foreground = BrushAccentBlue,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            refreshLink.MouseEnter += delegate { refreshLink.Foreground = BrushLinkBlue; };
            refreshLink.MouseLeave += delegate { refreshLink.Foreground = BrushAccentBlue; };
            refreshLink.MouseLeftButtonUp += delegate
            {
                RefreshLiveValues();
                SetFeedback(Strings.T("状态已刷新", "Status refreshed"), true);
            };
            Grid.SetColumn(refreshLink, 1);
            statusHeader.Children.Add(refreshLink);
            host.Children.Add(statusHeader);

            Border statusCard = CreateGroupCard();
            StackPanel st = new StackPanel();

            _stPrimaryTaskbar = CreateStatusDotRow(Strings.T("主屏任务栏", "Primary Taskbar"));
            st.Children.Add(_stPrimaryTaskbar.Root);
            st.Children.Add(CreateInsetDivider());

            _stSecondaryTaskbar = CreateStatusDotRow(Strings.T("副屏任务栏", "Secondary Taskbars"));
            st.Children.Add(_stSecondaryTaskbar.Root);
            st.Children.Add(CreateInsetDivider());

            _stTopWorkArea = CreateStatusDotRow(Strings.T("顶部工作区", "Top Work Area"));
            st.Children.Add(_stTopWorkArea.Root);
            st.Children.Add(CreateInsetDivider());

            _stTrayProxy = CreateStatusDotRow(Strings.T("系统托盘代理", "Tray Proxy"));
            st.Children.Add(_stTrayProxy.Root);
            st.Children.Add(CreateInsetDivider());

            _stRecoveryHotkey = CreateStatusDotRow(Strings.T("恢复热键", "Recovery Hotkey"));
            st.Children.Add(_stRecoveryHotkey.Root);

            statusCard.Child = st;
            host.Children.Add(statusCard);

            // Group 2 — Taskbar Takeover (progressive disclosure when ON)
            host.Children.Add(CreateSectionHeader(Strings.T("任务栏接管", "Taskbar Takeover"), false));

            Border sysCard = CreateGroupCard();
            StackPanel sys = new StackPanel();

            _tglHidePrimaryTaskbar = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.HidePrimaryTaskbar = isOn; });
            });
            sys.Children.Add(CreateSettingRow(
                Strings.T("隐藏原生任务栏", "Hide Native Taskbar"),
                null,
                _tglHidePrimaryTaskbar.Track));

            // Progressive disclosure block for taskbar method & secondary taskbars
            _pnlTaskbarMethodSection = new StackPanel { Visibility = Visibility.Collapsed };
            _pnlTaskbarMethodSection.Children.Add(CreateInsetDivider());

            _taskbarMethodSegments.Clear();
            Border methodSeg = CreateSegmentedControl(
                _taskbarMethodSegments,
                new string[] { AppConfig.MethodUserAutoHideEphemeral, AppConfig.MethodKoraManagedAutoHide },
                new string[] { Strings.T("配合系统自动隐藏", "System Auto-Hide"), Strings.T("Kora 接管", "Kora Managed") },
                delegate(string method)
                {
                    ApplyConfigMutation(delegate(AppConfig cfg) { cfg.TaskbarHideMethod = method; });
                });

            _lnkSystemTaskbarSettings = new TextBlock
            {
                Text = Strings.T("系统设置 ↗", "System Settings ↗"),
                FontSize = 11,
                Foreground = BrushLinkBlue,
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 2, 0, 0)
            };
            _lnkSystemTaskbarSettings.MouseEnter += delegate { _lnkSystemTaskbarSettings.TextDecorations = TextDecorations.Underline; };
            _lnkSystemTaskbarSettings.MouseLeave += delegate { _lnkSystemTaskbarSettings.TextDecorations = null; };
            _lnkSystemTaskbarSettings.MouseLeftButtonUp += delegate { OpenWindowsTaskbarSettings(); };

            _pnlTaskbarMethodSection.Children.Add(CreateSettingRowWithSubElement(
                Strings.T("隐藏方式", "Hide Method"),
                _lnkSystemTaskbarSettings,
                methodSeg));

            _pnlTaskbarMethodSection.Children.Add(CreateInsetDivider());

            _tglHideSecondary = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.HideSecondaryTaskbars = isOn; });
            });
            _pnlTaskbarMethodSection.Children.Add(CreateSettingRow(
                Strings.T("隐藏副屏任务栏", "Hide Secondary Taskbars"),
                null,
                _tglHideSecondary.Track));

            sys.Children.Add(_pnlTaskbarMethodSection);

            // Tray proxy row (shown when HidePrimaryTaskbar is ON, or if already enabled)
            _pnlTrayProxySection = new StackPanel { Visibility = Visibility.Collapsed };
            _pnlTrayProxySection.Children.Add(CreateInsetDivider());
            _tglTrayProxy = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.TrayProxyEnabled = isOn; });
            });
            _pnlTrayProxySection.Children.Add(CreateSettingRow(
                Strings.T("顶部栏托盘代理", "Menu Bar Tray Proxy"),
                null,
                _tglTrayProxy.Track));
            sys.Children.Add(_pnlTrayProxySection);

            sysCard.Child = sys;
            host.Children.Add(sysCard);

            // Group 3 — Quick Actions
            host.Children.Add(CreateSectionHeader(Strings.T("一键操作", "Quick Actions"), false));

            Border actionCard = CreateGroupCard();
            StackPanel act = new StackPanel();

            Border btnRestore = CreateButton(Strings.T("立即恢复", "Restore"), ButtonKind.Primary, OnRestoreWindowsNow);
            btnRestore.MinWidth = 74;
            act.Children.Add(CreateSettingRow(
                Strings.T("恢复 Windows 原状", "Restore Windows Defaults"),
                null,
                btnRestore));
            act.Children.Add(CreateInsetDivider());

            Border btnExit = CreateButton(Strings.T("退出", "Exit"), ButtonKind.Secondary, delegate
            {
                if (_actions.ExitAndRestore != null) _actions.ExitAndRestore();
            });
            btnExit.MinWidth = 74;
            act.Children.Add(CreateSettingRow(
                Strings.T("退出并彻底还原", "Exit & Restore All"),
                null,
                btnExit));
            act.Children.Add(CreateInsetDivider());

            Border btnReset = CreateButton(Strings.T("重置", "Reset"), ButtonKind.Secondary, OnResetAllSettings);
            btnReset.MinWidth = 74;
            act.Children.Add(CreateSettingRow(
                Strings.T("重置设置", "Reset Settings"),
                null,
                btnReset));
            act.Children.Add(CreateInsetDivider());

            Border btnPurge = CreateButton(Strings.T("清除…", "Clear…"), ButtonKind.DangerText, OnPurgeUserData);
            btnPurge.MinWidth = 74;
            act.Children.Add(CreateSettingRow(
                Strings.T("清除本地数据", "Clear Local Data"),
                null,
                btnPurge));

            actionCard.Child = act;
            host.Children.Add(actionCard);
        }

        private void SyncTabSystemAndRecovery(AppConfig cfg, TrustStatusSnapshot status)
        {
            if (_crashBanner != null)
            {
                _crashBanner.Visibility = status.HasLeftoverCrashJournal ? Visibility.Visible : Visibility.Collapsed;
                if (_txtCrashSummary != null)
                {
                    _txtCrashSummary.Text = Strings.T(
                        "上次未正常退出，已自动切换至安全模式",
                        "Previous session ended unexpectedly; started in Safe Mode");
                    _crashBanner.ToolTip = string.IsNullOrWhiteSpace(status.CrashJournalSummary)
                        ? null
                        : status.CrashJournalSummary;
                }
            }

            // 1. Primary Taskbar
            if (_stPrimaryTaskbar != null)
            {
                string raw = status.PrimaryTaskbarStatus ?? string.Empty;
                bool isUntouched = !status.IsTaskbarModifiedByKora
                    && (string.IsNullOrWhiteSpace(raw)
                        || raw.StartsWith("未修改", StringComparison.Ordinal)
                        || raw.StartsWith("未改动", StringComparison.Ordinal)
                        || raw.StartsWith("Untouched", StringComparison.OrdinalIgnoreCase));
                if (status.HasLeftoverCrashJournal)
                {
                    _stPrimaryTaskbar.SetStatus(Strings.T("待恢复", "Needs Restore"), BrushAccentAmber, true, raw);
                }
                else if (status.IsTaskbarModifiedByKora || !isUntouched)
                {
                    _stPrimaryTaskbar.SetStatus(Strings.T("已隐藏", "Hidden"), BrushAccentBlue, true, raw);
                }
                else
                {
                    _stPrimaryTaskbar.SetStatus(Strings.T("未改动", "Untouched"), BrushAccentGreen, true, raw);
                }
            }

            // 2. Secondary Taskbars
            if (_stSecondaryTaskbar != null)
            {
                string raw = status.SecondaryTaskbarStatus ?? string.Empty;
                bool hidden = raw.StartsWith("已隐藏", StringComparison.Ordinal)
                    || raw.StartsWith("Hidden", StringComparison.OrdinalIgnoreCase);
                if (hidden)
                {
                    _stSecondaryTaskbar.SetStatus(Strings.T("已隐藏", "Hidden"), BrushAccentBlue, true, raw);
                }
                else
                {
                    _stSecondaryTaskbar.SetStatus(Strings.T("未改动", "Untouched"), BrushAccentGreen, true, raw);
                }
            }

            // 3. Top Work Area
            if (_stTopWorkArea != null)
            {
                string raw = status.AppBarStatus ?? string.Empty;
                bool reserved = raw.IndexOf("已预留", StringComparison.Ordinal) >= 0
                    || (raw.IndexOf("reserved", StringComparison.OrdinalIgnoreCase) >= 0
                        && raw.IndexOf("not reserved", StringComparison.OrdinalIgnoreCase) < 0);
                if (reserved)
                {
                    _stTopWorkArea.SetStatus(Strings.T("已预留 30px", "Reserved 30px"), BrushAccentBlue, true, raw);
                }
                else
                {
                    _stTopWorkArea.SetStatus(Strings.T("未占用", "Not Reserved"), BrushStatusGray, false, raw);
                }
            }

            // 4. Tray Proxy
            if (_stTrayProxy != null)
            {
                string raw = status.TrayProxyStatus ?? string.Empty;
                bool active = raw.StartsWith("运行中", StringComparison.Ordinal)
                    || raw.StartsWith("Active", StringComparison.OrdinalIgnoreCase);
                if (active)
                {
                    Match m = Regex.Match(raw, "\\d+");
                    string text = m.Success
                        ? Strings.T("运行中 (" + m.Value + ")", "Active (" + m.Value + ")")
                        : Strings.T("运行中", "Active");
                    _stTrayProxy.SetStatus(text, BrushAccentBlue, true, raw);
                }
                else
                {
                    _stTrayProxy.SetStatus(Strings.T("未启用", "Off"), BrushStatusGray, false, raw);
                }
            }

            // 5. Recovery Hotkey
            if (_stRecoveryHotkey != null)
            {
                string raw = status.PanicHotkeyStatus ?? string.Empty;
                if (!cfg.PanicHotkeyEnabled
                    || string.Equals(raw, "已禁用", StringComparison.Ordinal)
                    || string.Equals(raw, "Disabled", StringComparison.OrdinalIgnoreCase))
                {
                    _stRecoveryHotkey.SetStatus(Strings.T("已关闭", "Off"), BrushStatusGray, false, raw);
                }
                else if (raw.IndexOf("冲突", StringComparison.Ordinal) >= 0
                    || raw.IndexOf("Conflict", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _stRecoveryHotkey.SetStatus(
                        Strings.T("Ctrl+Alt+Shift+R (冲突)", "Ctrl+Alt+Shift+R (Conflict)"),
                        BrushAccentAmber,
                        true,
                        raw);
                }
                else
                {
                    _stRecoveryHotkey.SetStatus("Ctrl+Alt+Shift+R", BrushAccentGreen, true, raw);
                }
            }

            // Taskbar takeover progressive disclosure
            if (_tglHidePrimaryTaskbar != null) _tglHidePrimaryTaskbar.SetState(cfg.HidePrimaryTaskbar, true);
            if (_pnlTaskbarMethodSection != null)
            {
                _pnlTaskbarMethodSection.Visibility = cfg.HidePrimaryTaskbar ? Visibility.Visible : Visibility.Collapsed;
            }
            if (_pnlTrayProxySection != null)
            {
                _pnlTrayProxySection.Visibility = (cfg.HidePrimaryTaskbar || cfg.TrayProxyEnabled)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            UpdateSegmentedSelection(_taskbarMethodSegments, cfg.TaskbarHideMethod);

            bool isManaged = string.Equals(
                cfg.TaskbarHideMethod,
                AppConfig.MethodKoraManagedAutoHide,
                StringComparison.OrdinalIgnoreCase);
            if (_lnkSystemTaskbarSettings != null)
            {
                _lnkSystemTaskbarSettings.Visibility = isManaged ? Visibility.Collapsed : Visibility.Visible;
                _lnkSystemTaskbarSettings.ToolTip = status.IsWindowsAutoHideEnabled
                    ? Strings.T("Windows 任务栏自动隐藏已开启", "Windows Taskbar Auto-Hide is enabled")
                    : Strings.T("打开 Windows 任务栏设置以开启自动隐藏", "Open Windows Taskbar Settings to enable Auto-Hide");
            }

            if (_tglHideSecondary != null) _tglHideSecondary.SetState(cfg.HideSecondaryTaskbars, cfg.HidePrimaryTaskbar);
            if (_tglTrayProxy != null) _tglTrayProxy.SetState(cfg.TrayProxyEnabled, true);
        }

        private void OnRestoreWindowsNow()
        {
            bool verified = false;
            if (_actions.RestoreWindowsDefaultsNow != null)
            {
                try { verified = _actions.RestoreWindowsDefaultsNow(); } catch { verified = false; }
            }

            RefreshLiveValues();
            if (verified)
            {
                SetFeedback(Strings.T("已恢复 Windows 原生任务栏并切回安全模式", "Windows taskbar restored; returned to Safe Mode"), true);
            }
            else
            {
                SetFeedback(Strings.T("已尝试恢复，请稍候点击“刷新”确认状态", "Restore attempted; click Refresh shortly to verify"), false);
            }
        }

        private void OnResetAllSettings()
        {
            MessageBoxResult res = MessageBox.Show(
                this,
                Strings.T(
                    "确定将全部 Kora 设置重置为默认值，并恢复 Windows 原生任务栏吗？",
                    "Reset all Kora settings to defaults and restore the native Windows taskbar?"),
                Strings.T("重置设置", "Reset Settings"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (res != MessageBoxResult.Yes) return;

            if (_actions.ResetSettingsAndRestore != null)
            {
                try { _actions.ResetSettingsAndRestore(); } catch { }
            }

            Strings.SetLanguage(GetConfigSafe().Language);
            SetFeedback(Strings.T("已重置全部设置并恢复默认状态", "All settings reset and Windows defaults restored"), true);
            ReloadLanguage();
        }

        private void OnPurgeUserData()
        {
            MessageBoxResult res = MessageBox.Show(
                this,
                Strings.T(
                    "此操作将恢复 Windows 原生任务栏、移除开机自启项，并删除本地配置与日志目录 (%LOCALAPPDATA%\\Kora)。\n\n是否继续？",
                    "This will restore the native Windows taskbar, remove any autostart entry, and delete local config and log files under %LOCALAPPDATA%\\Kora.\n\nContinue?"),
                Strings.T("清除本地数据", "Clear Local Data"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (res != MessageBoxResult.Yes) return;

            bool actionFailed = false;
            if (_actions.PurgeUserDataAndReset != null)
            {
                try { _actions.PurgeUserDataAndReset(); }
                catch { actionFailed = true; }
            }
            else
            {
                actionFailed = true;
            }

            TrustStatusSnapshot afterStatus = GetTrustStatusSafe();
            string dataDir = !string.IsNullOrWhiteSpace(afterStatus.DataDirectory)
                ? afterStatus.DataDirectory
                : ConfigStore.GetDataDirectory();
            bool filesStillPresent = false;
            try
            {
                filesStillPresent = File.Exists(ConfigStore.GetSettingsPath())
                    || File.Exists(ConfigStore.GetJournalPath())
                    || (Directory.Exists(dataDir) && Directory.GetFileSystemEntries(dataDir).Length > 0);
            }
            catch { }

            bool restoreFailed = afterStatus.IsTaskbarModifiedByKora || afterStatus.HasLeftoverCrashJournal;
            bool autostartStillSet = ConfigStore.IsAutostartEnabled();
            bool verified = !actionFailed && !restoreFailed && !filesStillPresent && !autostartStillSet;

            Strings.SetLanguage(GetConfigSafe().Language);
            if (verified)
            {
                SetFeedback(Strings.T("已清理全部本地数据与自启项，Windows 任务栏已恢复", "Local data cleared and Windows taskbar restored"), true);
                ReloadLanguage();
            }
            else if (restoreFailed)
            {
                SetFeedback(Strings.T("未能确认任务栏恢复，已中止清理以保留回滚记录", "Could not verify taskbar restore; cleanup aborted to preserve rollback data"), false);
                RefreshLiveValues();
            }
            else
            {
                SetFeedback(Strings.T("部分本地文件未能移除，请打开数据目录检查", "Some local files remain; open data folder to inspect"), false);
                ReloadLanguage();
            }
        }

        private void OpenWindowsTaskbarSettings()
        {
            if (_actions.OpenWindowsTaskbarSettings != null)
            {
                try
                {
                    _actions.OpenWindowsTaskbarSettings();
                    return;
                }
                catch { }
            }
            OpenUriSafe("ms-settings:taskbar");
        }

        // =====================================================================
        // TAB 3 — 关于 (About — macOS "About This Mac" style)
        // =====================================================================
        private void BuildTabAbout(StackPanel host)
        {
            // Centered Hero block directly on dark canvas
            StackPanel hero = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 18)
            };

            UIElement heroLogo = CreateKoraLogo(64, true);
            FrameworkElement heroLogoFe = heroLogo as FrameworkElement;
            if (heroLogoFe != null)
            {
                heroLogoFe.HorizontalAlignment = HorizontalAlignment.Center;
            }
            hero.Children.Add(heroLogo);

            hero.Children.Add(new TextBlock
            {
                Text = "Kora",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushTextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 2)
            });

            _txtAboutVersion = new TextBlock
            {
                Text = Strings.T("版本 " + FallbackAppVersion + " · MIT 许可", "Version " + FallbackAppVersion + " · MIT License"),
                FontSize = 12,
                Foreground = BrushTextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            hero.Children.Add(_txtAboutVersion);

            hero.Children.Add(new TextBlock
            {
                Text = Strings.T("仅本地运行，无数据上传", "Runs locally only · No data uploaded"),
                FontSize = 11.5,
                Foreground = BrushTextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            });

            host.Children.Add(hero);

            // Group 1 — Clean macOS disclosure & toggle rows
            Border card = CreateGroupCard();
            StackPanel g = new StackPanel();

            // Row 1: Check for Updates (inline status + button)
            StackPanel updateRight = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            _txtUpdateStatus = new TextBlock
            {
                FontSize = 11.5,
                Foreground = BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                Visibility = Visibility.Collapsed
            };
            updateRight.Children.Add(_txtUpdateStatus);

            _lnkUpdateRelease = new TextBlock
            {
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = BrushLinkBlue,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                Visibility = Visibility.Collapsed
            };
            _lnkUpdateRelease.MouseEnter += delegate { _lnkUpdateRelease.TextDecorations = TextDecorations.Underline; };
            _lnkUpdateRelease.MouseLeave += delegate { _lnkUpdateRelease.TextDecorations = null; };
            _lnkUpdateRelease.MouseLeftButtonUp += delegate
            {
                OpenUriSafe(string.IsNullOrWhiteSpace(_updateReleaseUrl) ? ReleasesPageUrl : _updateReleaseUrl);
            };
            updateRight.Children.Add(_lnkUpdateRelease);

            _txtCheckUpdates = new TextBlock
            {
                Text = Strings.T("检查", "Check"),
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = BrushTextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _btnCheckUpdates = new Border
            {
                Height = 27,
                MinWidth = 60,
                CornerRadius = new CornerRadius(6),
                Background = BrushBtnBg,
                BorderBrush = BrushBtnBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 0, 12, 0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = _txtCheckUpdates
            };
            bool checkPressed = false;
            _btnCheckUpdates.MouseEnter += delegate
            {
                if (Volatile.Read(ref _checkingUpdates) == 0)
                {
                    _btnCheckUpdates.Background = checkPressed ? BrushBtnPressed : BrushBtnHover;
                }
            };
            _btnCheckUpdates.MouseLeave += delegate
            {
                checkPressed = false;
                _btnCheckUpdates.Background = BrushBtnBg;
            };
            _btnCheckUpdates.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (Volatile.Read(ref _checkingUpdates) == 0)
                {
                    checkPressed = true;
                    _btnCheckUpdates.Background = BrushBtnPressed;
                }
            };
            _btnCheckUpdates.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                bool trigger = checkPressed;
                checkPressed = false;
                _btnCheckUpdates.Background = BrushBtnBg;
                if (trigger) StartCheckForUpdatesAsync();
            };
            updateRight.Children.Add(_btnCheckUpdates);

            g.Children.Add(CreateSettingRow(
                Strings.T("检查更新", "Check for Updates"),
                null,
                updateRight));

            g.Children.Add(CreateInsetDivider());

            // Row 2: Export Diagnostics (disclosure row)
            g.Children.Add(CreateDisclosureRow(
                Strings.T("导出诊断报告", "Export Diagnostics"),
                OnExportDiagnostics));

            g.Children.Add(CreateInsetDivider());

            // Row 3: Open Data Folder (disclosure row)
            g.Children.Add(CreateDisclosureRow(
                Strings.T("打开数据目录", "Open Data Folder"),
                OnOpenDataDirectory));

            g.Children.Add(CreateInsetDivider());

            // Row 4: Debug Logging
            _tglDebugLogging = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.DebugLogging = isOn; });
            });
            g.Children.Add(CreateSettingRow(
                Strings.T("调试日志", "Debug Logging"),
                null,
                _tglDebugLogging.Track));

            g.Children.Add(CreateInsetDivider());

            // Row 5: Log Redaction
            _tglRedactTooltips = CreateMacToggle(delegate(bool isOn)
            {
                ApplyConfigMutation(delegate(AppConfig cfg) { cfg.RedactTrayTooltips = isOn; });
            });
            g.Children.Add(CreateSettingRow(
                Strings.T("日志脱敏", "Redact Log Tooltips"),
                null,
                _tglRedactTooltips.Track));

            card.Child = g;
            host.Children.Add(card);

            // Quiet centered footer links
            StackPanel footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 16, 0, 2)
            };
            footer.Children.Add(CreateQuietFooterLink("GitHub", GitHubRepoUrl));
            footer.Children.Add(CreateFooterSeparator());
            footer.Children.Add(CreateQuietFooterLink(Strings.T("官网", "Website"), OfficialSiteUrl));
            footer.Children.Add(CreateFooterSeparator());
            footer.Children.Add(CreateQuietFooterLink(Strings.T("隐私政策", "Privacy Policy"), PrivacyPolicyUrl));
            host.Children.Add(footer);
        }

        private void SyncTabAbout(AppConfig cfg, TrustStatusSnapshot status)
        {
            string ver = !string.IsNullOrWhiteSpace(status.AppVersion) ? status.AppVersion : FallbackAppVersion;
            if (_txtAboutVersion != null)
            {
                _txtAboutVersion.Text = Strings.T("版本 " + ver + " · MIT 许可", "Version " + ver + " · MIT License");
            }
            if (_tglDebugLogging != null) _tglDebugLogging.SetState(cfg.DebugLogging, true);
            if (_tglRedactTooltips != null) _tglRedactTooltips.SetState(cfg.RedactTrayTooltips, true);
            RenderUpdateStatusVisuals();
        }

        private void RenderUpdateStatusVisuals()
        {
            if (_txtUpdateStatus == null || _lnkUpdateRelease == null) return;
            bool busy = Volatile.Read(ref _checkingUpdates) != 0;

            if (_txtCheckUpdates != null)
            {
                _txtCheckUpdates.Text = busy
                    ? Strings.T("检查中…", "Checking…")
                    : Strings.T("检查", "Check");
            }
            if (_btnCheckUpdates != null)
            {
                _btnCheckUpdates.Opacity = busy ? 0.55 : 1.0;
            }

            if (!string.IsNullOrWhiteSpace(_updateReleaseTag))
            {
                _txtUpdateStatus.Visibility = Visibility.Collapsed;
                _lnkUpdateRelease.Text = string.Format(Strings.T("新版本 {0} ↗", "New {0} ↗"), _updateReleaseTag);
                _lnkUpdateRelease.Visibility = Visibility.Visible;
            }
            else if (!string.IsNullOrWhiteSpace(_updateStatusMessage))
            {
                _lnkUpdateRelease.Visibility = Visibility.Collapsed;
                _txtUpdateStatus.Text = _updateStatusMessage;
                _txtUpdateStatus.Foreground = _updateStatusIsPositive ? BrushAccentGreen : BrushTextSecondary;
                _txtUpdateStatus.Visibility = Visibility.Visible;
            }
            else
            {
                _txtUpdateStatus.Visibility = Visibility.Collapsed;
                _lnkUpdateRelease.Visibility = Visibility.Collapsed;
            }
        }

        private void StartCheckForUpdatesAsync()
        {
            if (Interlocked.CompareExchange(ref _checkingUpdates, 1, 0) != 0) return;

            TrustStatusSnapshot snap = GetTrustStatusSafe();
            string currentVer = !string.IsNullOrWhiteSpace(snap.AppVersion) ? snap.AppVersion : FallbackAppVersion;
            _updateStatusMessage = Strings.T("正在检查…", "Checking…");
            _updateStatusIsPositive = false;
            _updateReleaseTag = null;
            _updateReleaseUrl = null;
            RenderUpdateStatusVisuals();

            ThreadPool.QueueUserWorkItem(delegate
            {
                string statusMsg;
                bool isPositive = false;
                string releaseTag = null;
                string releaseUrl = null;

                try
                {
                    try
                    {
                        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
                    }
                    catch { }

                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ReleasesApiUrl);
                    req.Method = "GET";
                    req.UserAgent = "Kora/" + currentVer;
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 8000;
                    req.ReadWriteTimeout = 8000;

                    string body;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (Stream stream = resp.GetResponseStream())
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        body = reader.ReadToEnd();
                    }

                    string tag;
                    string url;
                    if (TryParseLatestReleaseJson(body, out tag, out url))
                    {
                        int cmp = CompareSemVer(tag, currentVer);
                        if (cmp > 0)
                        {
                            statusMsg = string.Format(Strings.T("发现新版本 {0}", "New version {0}"), tag);
                            isPositive = false;
                            releaseTag = tag;
                            releaseUrl = url;
                        }
                        else
                        {
                            statusMsg = Strings.T("已是最新", "Up to date");
                            isPositive = true;
                        }
                    }
                    else
                    {
                        statusMsg = Strings.T("解析失败", "Parse failed");
                    }
                }
                catch (WebException wex)
                {
                    HttpStatusCode? errCode = null;
                    using (WebResponse rawResp = wex.Response)
                    {
                        HttpWebResponse errResp = rawResp as HttpWebResponse;
                        if (errResp != null)
                        {
                            errCode = errResp.StatusCode;
                        }
                    }

                    if (errCode.HasValue && errCode.Value == HttpStatusCode.NotFound)
                    {
                        statusMsg = Strings.T("已是最新", "Up to date");
                        isPositive = true;
                    }
                    else
                    {
                        statusMsg = Strings.T("无法连接 GitHub", "Connection failed");
                    }
                }
                catch
                {
                    statusMsg = Strings.T("检查失败", "Check failed");
                }
                finally
                {
                    Interlocked.Exchange(ref _checkingUpdates, 0);
                }

                if (_isClosed) return;
                try
                {
                    Dispatcher.BeginInvoke((Action)delegate
                    {
                        if (_isClosed) return;
                        _updateStatusMessage = statusMsg;
                        _updateStatusIsPositive = isPositive;
                        _updateReleaseTag = releaseTag;
                        _updateReleaseUrl = releaseUrl;
                        RenderUpdateStatusVisuals();
                    });
                }
                catch { }
            });
        }

        private void OnExportDiagnostics()
        {
            string exportedPath = null;
            if (_actions.ExportDiagnosticsReport != null)
            {
                try { exportedPath = _actions.ExportDiagnosticsReport(); } catch { }
            }

            if (!string.IsNullOrWhiteSpace(exportedPath))
            {
                SetFeedback(Strings.T("已导出脱敏诊断报告", "Diagnostics report exported"), true);
                try
                {
                    if (File.Exists(exportedPath))
                    {
                        string explorer = NativeMethods.GetSystemExePath("explorer.exe");
                        Process.Start(new ProcessStartInfo(explorer, "/select,\"" + exportedPath + "\"")
                        {
                            UseShellExecute = false
                        });
                    }
                }
                catch { }
            }
            else
            {
                SetFeedback(Strings.T("导出诊断报告失败", "Failed to export diagnostics"), false);
            }
        }

        private void OnOpenDataDirectory()
        {
            TrustStatusSnapshot status = GetTrustStatusSafe();
            string dir = !string.IsNullOrWhiteSpace(status.DataDirectory)
                ? status.DataDirectory
                : ConfigStore.GetDataDirectory();
            try
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string explorer = NativeMethods.GetSystemExePath("explorer.exe");
                Process.Start(new ProcessStartInfo(explorer, "\"" + dir + "\"")
                {
                    UseShellExecute = false
                });
            }
            catch (Exception ex)
            {
                NativeMethods.LogDebug("OpenDataDir", ex.Message);
            }
        }

        // =====================================================================
        // Authentic macOS Reusable Controls & Pure Static Helpers
        // =====================================================================
        private enum ButtonKind
        {
            Primary,
            Secondary,
            DangerText
        }

        private TextBlock CreateSectionHeader(string text, bool isFirst)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushTextSecondary,
                Margin = new Thickness(6, isFirst ? 2 : 14, 6, 6)
            };
        }

        private Border CreateGroupCard()
        {
            return new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = BrushCardBg,
                BorderBrush = BrushCardBorder,
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };
        }

        private Border CreateInsetDivider()
        {
            return new Border
            {
                Height = 1,
                Background = BrushRowDivider,
                Margin = new Thickness(14, 0, 14, 0)
            };
        }

        private Grid CreateSettingRow(string title, string subtitle, UIElement rightControl)
        {
            UIElement subEl = null;
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                subEl = new TextBlock
                {
                    Text = subtitle,
                    FontSize = 11,
                    Foreground = BrushTextSecondary,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0)
                };
            }
            return CreateSettingRowWithSubElement(title, subEl, rightControl);
        }

        private Grid CreateSettingRowWithSubElement(string title, UIElement subElement, UIElement rightControl)
        {
            Grid row = new Grid
            {
                MinHeight = 40,
                Margin = new Thickness(14, 0, 14, 0)
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel
            {
                Margin = new Thickness(0, 8, 12, 8),
                VerticalAlignment = VerticalAlignment.Center
            };
            left.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                Foreground = BrushTextPrimary
            });
            if (subElement != null) left.Children.Add(subElement);

            Grid.SetColumn(left, 0);
            row.Children.Add(left);

            if (rightControl != null)
            {
                FrameworkElement fe = rightControl as FrameworkElement;
                if (fe != null) fe.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(rightControl, 1);
                row.Children.Add(rightControl);
            }

            return row;
        }

        private Border CreateDisclosureRow(string title, Action onClick)
        {
            Grid row = new Grid
            {
                MinHeight = 40,
                Margin = new Thickness(14, 0, 14, 0)
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                Foreground = BrushTextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            Canvas chevronCanvas = new Canvas { Width = 12, Height = 12 };
            chevronCanvas.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 4,2.5 L 8,6 L 4,9.5"),
                Stroke = BrushTextMuted,
                StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            });
            Viewbox chevron = new Viewbox
            {
                Width = 11,
                Height = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Child = chevronCanvas
            };
            Grid.SetColumn(chevron, 1);
            row.Children.Add(chevron);

            Border container = new Border
            {
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = row
            };
            container.MouseEnter += delegate { container.Background = BrushRowHover; };
            container.MouseLeave += delegate { container.Background = Brushes.Transparent; };
            container.MouseLeftButtonUp += delegate
            {
                if (onClick != null) onClick();
            };
            return container;
        }

        private StatusDotRow CreateStatusDotRow(string label)
        {
            Grid row = new Grid
            {
                Height = 35,
                Margin = new Thickness(14, 0, 14, 0),
                Background = Brushes.Transparent
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 13,
                Foreground = BrushTextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            StackPanel right = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            Border dot = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = BrushAccentGreen,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock valueText = new TextBlock
            {
                FontSize = 12.5,
                Foreground = BrushTextSecondary,
                VerticalAlignment = VerticalAlignment.Center
            };
            right.Children.Add(dot);
            right.Children.Add(valueText);
            Grid.SetColumn(right, 1);
            row.Children.Add(right);

            return new StatusDotRow
            {
                Root = row,
                Dot = dot,
                ValueText = valueText
            };
        }

        private ToggleControl CreateMacToggle(Action<bool> onChanged)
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
                Background = BrushToggleOff,
                Cursor = Cursors.Hand,
                Child = thumb
            };
            ToggleControl ctrl = new ToggleControl
            {
                Track = track,
                Thumb = thumb,
                IsOn = false,
                IsEnabledState = true
            };
            track.MouseLeftButtonUp += delegate
            {
                if (!ctrl.IsEnabledState || _suppressEvents) return;
                bool next = !ctrl.IsOn;
                ctrl.SetState(next, true);
                if (onChanged != null) onChanged(next);
            };
            return ctrl;
        }

        private Border CreateSegmentedControl(List<SegmentItem> store, string[] values, string[] labels, Action<string> onSelected)
        {
            Border container = new Border
            {
                Height = 28,
                CornerRadius = new CornerRadius(7),
                Background = BrushSegTrack,
                BorderBrush = BrushSegTrackBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(2)
            };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < values.Length; i++)
            {
                string val = values[i];
                TextBlock tb = new TextBlock
                {
                    Text = labels[i],
                    FontSize = 12,
                    FontWeight = FontWeights.Normal,
                    Foreground = BrushTextSecondary,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Border pill = new Border
                {
                    Height = 22,
                    CornerRadius = new CornerRadius(5),
                    Background = Brushes.Transparent,
                    BorderBrush = Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(9, 0, 9, 0),
                    Cursor = Cursors.Hand,
                    Child = tb
                };
                SegmentItem item = new SegmentItem
                {
                    Value = val,
                    Pill = pill,
                    Label = tb,
                    IsSelected = false
                };
                pill.MouseEnter += delegate
                {
                    if (!item.IsSelected) pill.Background = BrushSegHover;
                };
                pill.MouseLeave += delegate
                {
                    if (!item.IsSelected) pill.Background = Brushes.Transparent;
                };
                pill.MouseLeftButtonUp += delegate
                {
                    if (_suppressEvents) return;
                    if (onSelected != null) onSelected(val);
                };
                store.Add(item);
                sp.Children.Add(pill);
            }
            container.Child = sp;
            return container;
        }

        private static void UpdateSegmentedSelection(List<SegmentItem> items, string activeValue)
        {
            for (int i = 0; i < items.Count; i++)
            {
                SegmentItem item = items[i];
                bool selected = string.Equals(item.Value, activeValue, StringComparison.OrdinalIgnoreCase);
                item.IsSelected = selected;
                item.Pill.Background = selected ? BrushSegActive : Brushes.Transparent;
                item.Pill.BorderBrush = selected ? BrushSegActiveBorder : Brushes.Transparent;
                item.Label.Foreground = selected ? BrushWhite : BrushTextSecondary;
                item.Label.FontWeight = selected ? FontWeights.Medium : FontWeights.Normal;
            }
        }

        private Border CreateButton(string text, ButtonKind kind, Action onClick)
        {
            SolidColorBrush normalBg;
            SolidColorBrush hoverBg;
            SolidColorBrush pressedBg;
            SolidColorBrush borderBrush;
            SolidColorBrush fg;
            Thickness borderThickness;
            FontWeight weight;

            if (kind == ButtonKind.Primary)
            {
                normalBg = BrushAccentBlue;
                hoverBg = BrushAccentBlueHover;
                pressedBg = BrushAccentBluePressed;
                borderBrush = Brushes.Transparent;
                borderThickness = new Thickness(0);
                fg = BrushWhite;
                weight = FontWeights.Medium;
            }
            else if (kind == ButtonKind.DangerText)
            {
                normalBg = BrushBtnBg;
                hoverBg = BrushDangerHover;
                pressedBg = BrushDangerPressed;
                borderBrush = BrushBtnBorder;
                borderThickness = new Thickness(1);
                fg = BrushAccentRed;
                weight = FontWeights.Medium;
            }
            else
            {
                normalBg = BrushBtnBg;
                hoverBg = BrushBtnHover;
                pressedBg = BrushBtnPressed;
                borderBrush = BrushBtnBorder;
                borderThickness = new Thickness(1);
                fg = BrushTextPrimary;
                weight = FontWeights.Normal;
            }

            Border btn = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = normalBg,
                BorderBrush = borderBrush,
                BorderThickness = borderThickness,
                Padding = new Thickness(12, 0, 12, 0),
                Height = 27,
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 12,
                    FontWeight = weight,
                    Foreground = fg,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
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

        private TextBlock CreateQuietFooterLink(string text, string url)
        {
            TextBlock link = new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                Foreground = BrushTextSecondary,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            link.MouseEnter += delegate
            {
                link.Foreground = BrushTextPrimary;
                link.TextDecorations = TextDecorations.Underline;
            };
            link.MouseLeave += delegate
            {
                link.Foreground = BrushTextSecondary;
                link.TextDecorations = null;
            };
            link.MouseLeftButtonUp += delegate { OpenUriSafe(url); };
            return link;
        }

        private TextBlock CreateFooterSeparator()
        {
            return new TextBlock
            {
                Text = "·",
                FontSize = 11.5,
                Foreground = BrushFooterSep,
                Margin = new Thickness(10, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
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
                NativeMethods.LogDebug("SettingsUri", ex.Message);
            }
        }

        internal static string FormatHotkeyDisplay(uint modifiers, uint vk)
        {
            List<string> parts = new List<string>();
            if ((modifiers & MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((modifiers & MOD_ALT) != 0) parts.Add("Alt");
            if ((modifiers & MOD_SHIFT) != 0) parts.Add("Shift");
            if ((modifiers & MOD_WIN) != 0) parts.Add("Win");
            parts.Add(FormatVirtualKey(vk));
            return string.Join(" + ", parts.ToArray());
        }

        private static string FormatVirtualKey(uint vk)
        {
            if (vk == VK_SPACE) return "Space";
            if (vk >= 0x30u && vk <= 0x39u) return ((char)vk).ToString();
            if (vk >= 0x41u && vk <= 0x5Au) return ((char)vk).ToString();
            if (vk >= 0x70u && vk <= 0x7Bu) return "F" + (vk - 0x6Fu);
            Key k = KeyInterop.KeyFromVirtualKey((int)vk);
            return k != Key.None ? k.ToString() : ("VK_" + vk.ToString("X"));
        }

        internal static bool TryParseLatestReleaseJson(string json, out string tagName, out string htmlUrl)
        {
            tagName = null;
            htmlUrl = ReleasesPageUrl;
            if (string.IsNullOrWhiteSpace(json)) return false;

            Match tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
            if (!tagMatch.Success) return false;
            tagName = tagMatch.Groups[1].Value.Trim();
            if (string.IsNullOrWhiteSpace(tagName)) return false;

            MatchCollection urlMatches = Regex.Matches(json, "\"html_url\"\\s*:\\s*\"([^\"]+)\"");
            for (int i = 0; i < urlMatches.Count; i++)
            {
                string candidate = urlMatches[i].Groups[1].Value.Replace("\\/", "/").Trim();
                if (candidate.StartsWith("https://github.com/kcccn/Kora/releases/", StringComparison.OrdinalIgnoreCase))
                {
                    htmlUrl = candidate;
                    break;
                }
            }
            return true;
        }

        internal static int CompareSemVer(string remoteTag, string currentVersion)
        {
            int[] a = ParseSemVerParts(remoteTag);
            int[] b = ParseSemVerParts(currentVersion);
            for (int i = 0; i < 3; i++)
            {
                if (a[i] != b[i]) return a[i] > b[i] ? 1 : -1;
            }
            return 0;
        }

        private static int[] ParseSemVerParts(string ver)
        {
            int[] parts = new int[3];
            if (string.IsNullOrWhiteSpace(ver)) return parts;
            string clean = ver.Trim();
            if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                clean = clean.Substring(1);
            }
            int dash = clean.IndexOf('-');
            if (dash >= 0) clean = clean.Substring(0, dash);
            int plus = clean.IndexOf('+');
            if (plus >= 0) clean = clean.Substring(0, plus);

            string[] tokens = clean.Split('.');
            for (int i = 0; i < tokens.Length && i < 3; i++)
            {
                int parsed;
                if (int.TryParse(tokens[i], out parsed) && parsed >= 0)
                {
                    parts[i] = parsed;
                }
            }
            return parts;
        }
    }
}
