using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Ensign.Controls;
using Ensign.Models;
using Ensign.Services;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace Ensign;

public partial class MainWindow : Window
{
    private sealed record VoiceEventRow(string Key, string LabelKey, string Group);

    private static readonly VoiceEventRow[] VoiceEventDefinitions =
    [
        new(SystemEventsKeys.StartupOnline, "Event.StartupOnline", "Group.Basic"),
        new(SystemEventsKeys.StartupOffline, "Event.StartupOffline", "Group.Basic"),
        new(SystemEventsKeys.NetworkLost, "Event.NetworkLost", "Group.Basic"),
        new(SystemEventsKeys.NetworkRestored, "Event.NetworkRestored", "Group.Basic"),
        new(SystemEventsKeys.ScreenLock, "Event.ScreenLock", "Group.Basic"),
        new(SystemEventsKeys.ShutdownFarewell, "Event.ShutdownFarewell", "Group.Basic"),
        new(SystemEventsKeys.BatteryStartupLow, "Event.BatteryStartupLow", "Group.Battery"),
        new(SystemEventsKeys.BatteryLow, "Event.BatteryLow", "Group.Battery"),
        new(SystemEventsKeys.PowerPlugged, "Event.PowerPlugged", "Group.Battery"),
        new(SystemEventsKeys.PowerUnpluggedNormal, "Event.PowerUnpluggedNormal", "Group.Battery"),
        new(SystemEventsKeys.PowerUnpluggedEarly, "Event.PowerUnpluggedEarly", "Group.Battery")
    ];

    private static readonly SolidColorBrush OnlineBrush = CreateFrozenBrush(16, 185, 129);
    private static readonly SolidColorBrush OfflineBrush = CreateFrozenBrush(220, 53, 69);

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private readonly StorageService _storage = new();
    private readonly AudioService _audio;
    private readonly SystemMonitorService _monitor;
    private readonly DlcService _dlc;
    private readonly TrayService _tray;
    private readonly bool _hasBattery = SystemMonitorService.HasSystemBattery();

    private AppSettings _settings = new();
    private string _draftActivePackId = PresetIds.Cyclops;
    private bool _draftShowAllPackSounds;
    private Dictionary<string, string> _draftEventVoices = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _draftCustomVoices = new(StringComparer.OrdinalIgnoreCase);
    private bool _isInitializing = true;
    private bool _isImportMode;
    private string? _editingEventKey;
    private bool _isExiting;
    private bool _cleanedUp;
    private bool _farewellPlayed;
    private bool _dlcLoadedOnce;
    private int _heightAnimationVersion;
    private int _moreSettingsAnimVersion;
    private double _cachedChromeHeight;
    private bool _lightweightPromptChecked;
    private Style? _voiceComboItemStyle;
    private readonly Dictionary<string, RButton> _voiceTestButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Action<bool>> _voiceRowEditMorphs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SoundPackManifest> _dlcManifests = new(StringComparer.OrdinalIgnoreCase);
    private bool _autoImportFromDrag;
    private bool _isMoreSettingsExpanded;
    private CancellationTokenSource? _dragLeaveCts;
    private HwndSource? _shutdownHwndSource;

    public MainWindow()
    {
        InitializeComponent();
        _audio = new AudioService(_storage);
        _monitor = new SystemMonitorService(_audio, () => _settings);
        _dlc = new DlcService(_storage);
        _tray = new TrayService();

        _tray.ShowRequested += () => Dispatcher.InvokeAsync(ShowFromTray);
        _tray.ExitRequested += () => Dispatcher.InvokeAsync(ExitApplication);

        _audio.PreviewStateChanged += () => Dispatcher.InvokeAsync(UpdateVoiceTestButtons);
        _monitor.NetworkStatusChanged += OnNetworkStatusChanged;
        _monitor.PowerStatusChanged += OnPowerStatusChanged;
        SystemEvents.SessionEnding += OnSessionEnding;
        InitializeShutdownListener();

        LoadAndBindSettings();
        RefreshVoiceTab();
        _isInitializing = false;

        Closed += MainWindow_Closed;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowThemeHelper.ApplyDarkTitleBar(this, HideToTray);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
            HideToTray();
        }
    }

    public async System.Threading.Tasks.Task InitializeBackgroundAsync()
    {
        if (_settings.AutoUpdateEnabled && await AutoUpdater.CheckForUpdatesAsync(this))
        {
            return;
        }

        if (!_dlc.HasPackAudioFiles(PresetIds.Cyclops))
        {
            TxtDataPathInfo.Text = LocalizationService.Get("Pack.DownloadingDefault");
            try
            {
                var progress = new Progress<double>(p =>
                    TxtDataPathInfo.Text = LocalizationService.Format("Pack.DownloadingDefaultPct", $"{p:0}"));

                if (await _dlc.EnsureDefaultPackAsync(progress))
                {
                    RefreshVoiceTab();
                    TxtDataPathInfo.Text = string.Empty;
                }
                else
                {
                    TxtDataPathInfo.Text = LocalizationService.Get("Pack.DefaultNotFound");
                }
            }
            catch
            {
                TxtDataPathInfo.Text = LocalizationService.Get("Pack.DefaultError");
            }
        }

        await _monitor.StartAsync();
    }

    private void OnNetworkStatusChanged(bool isOnline)
    {
        Dispatcher.InvokeAsync(() =>
        {
            TxtNetworkStatus.Text = isOnline
                ? LocalizationService.Get("Network.Online")
                : LocalizationService.Get("Network.Offline");
            TxtNetworkStatus.Foreground = isOnline ? OnlineBrush : OfflineBrush;
        });
    }

    private void OnPowerStatusChanged(string label)
    {
        Dispatcher.InvokeAsync(() => TxtPowerStatus.Text = label);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isExiting)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        base.OnClosing(e);
    }

    private void HideToTray()
    {
        ShowInTaskbar = false;
        Hide();
    }

    public void ShowFromTray()
    {
        Opacity = 1;
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Topmost = true;
        Topmost = false;
        Activate();
        Focus();

        if (!_lightweightPromptChecked)
        {
            _lightweightPromptChecked = true;
            _ = CheckAndOfferLightweightSwitchAsync();
        }
    }

    public void BeginUpdateShutdown()
    {
        _isExiting = true;
        CleanupResources();
        Application.Current.Shutdown();
    }

    public void ExitApplication()
    {
        if (_isExiting)
            return;

        _isExiting = true;
        HideToTray();
        CleanupResources();
        Close();
        Application.Current.Shutdown();
    }

    private async System.Threading.Tasks.Task CheckAndOfferLightweightSwitchAsync()
    {
        if (!AutoUpdater.IsStandaloneBuild() || !AutoUpdater.IsDotNet10DesktopRuntimeInstalled())
            return;

        await System.Threading.Tasks.Task.Delay(350);
        if (!IsVisible)
            return;

        var result = MessageBox.Show(
            this,
            LocalizationService.Get("Update.LightweightBody"),
            LocalizationService.Get("Update.LightweightTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Information);

        if (result == MessageBoxResult.Yes)
        {
            await AutoUpdater.SwitchToLightweightAsync(this);
        }
    }

    private void InitializeShutdownListener()
    {
        const int wsPopup = unchecked((int)0x80000000);
        const int wsExToolWindow = 0x00000080;
        const int wsExNoActivate = 0x08000000;

        var parameters = new HwndSourceParameters("EnsignShutdownListener")
        {
            Width = 0,
            Height = 0,
            WindowStyle = wsPopup,
            ExtendedWindowStyle = wsExToolWindow | wsExNoActivate,
            ParentWindow = IntPtr.Zero
        };

        _shutdownHwndSource = new HwndSource(parameters);
        _shutdownHwndSource.AddHook(ShutdownWndProc);
    }

    private IntPtr ShutdownWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int wmQueryEndSession = 0x0011;
        const int wmEndSession = 0x0016;

        if (msg == wmQueryEndSession)
        {
            _isExiting = true;
            if (!_farewellPlayed && _settings.ShutdownFarewellEnabled)
            {
                ShutdownBlockReasonCreate(hwnd, LocalizationService.Get("Shutdown.BlockingReason"));
                try
                {
                    PlayFarewellOnce();
                }
                finally
                {
                    ShutdownBlockReasonDestroy(hwnd);
                }
            }

            handled = true;
            return new IntPtr(1);
        }

        if (msg == wmEndSession && wParam != IntPtr.Zero)
        {
            _isExiting = true;
            PlayFarewellOnce();
            CleanupResources();
            handled = true;
            return IntPtr.Zero;
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool ShutdownBlockReasonCreate(IntPtr hWnd, string pwszReason);

    [DllImport("user32.dll")]
    private static extern bool ShutdownBlockReasonDestroy(IntPtr hWnd);

    private void OnSessionEnding(object sender, SessionEndingEventArgs e)
    {
        _isExiting = true;
        PlayFarewellOnce();
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        CleanupResources();
        Application.Current.Shutdown();
    }

    private void CleanupResources()
    {
        if (_cleanedUp)
            return;

        _cleanedUp = true;
        SystemEvents.SessionEnding -= OnSessionEnding;
        _shutdownHwndSource?.RemoveHook(ShutdownWndProc);
        _shutdownHwndSource?.Dispose();
        _shutdownHwndSource = null;
        _tray.Dispose();
        _monitor.Dispose();
        _audio.Dispose();
    }

    private void PlayFarewellOnce()
    {
        if (_farewellPlayed || !_settings.ShutdownFarewellEnabled)
            return;

        _farewellPlayed = true;
        _audio.PlayBlocking(_settings, SystemEventsKeys.ShutdownFarewell);
    }

    private void LoadAndBindSettings()
    {
        _settings = _storage.LoadSettings();
        LocalizationService.SetLanguage(_settings.Language);

        BtnStartupNet.Activated = _settings.StartupInternetCheck;
        BtnNetMonitor.Activated = _settings.InternetMonitorEnabled;
        BtnScreenLock.Activated = _settings.ScreenLockEnabled;
        BtnShutdownFarewell.Activated = _settings.ShutdownFarewellEnabled;
        BtnBatteryStartupLow.Activated = _settings.BatteryStartupLowEnabled;
        BtnBatteryLow.Activated = _settings.BatteryLowEnabled;
        BtnPowerCable.Activated = _settings.PowerCableEnabled;
        PanelBatterySettings.Visibility = _hasBattery ? Visibility.Visible : Visibility.Collapsed;

        SliderBatteryThreshold.Value = Math.Clamp(_settings.BatteryThreshold, 10, 95);
        TxtBatteryThresholdValue.Text = $"{(int)SliderBatteryThreshold.Value}%";
        ChkRunAtStartup.IsChecked = _settings.RunAtStartup;
        ChkAutoUpdate.IsChecked = _settings.AutoUpdateEnabled;
        UpdateLanguageSegmentedControl(animate: false);
        StartupService.SyncStartupRegistration(_settings.RunAtStartup);
        ResetVoiceDraftFromSettings();
        ChkAllPackSounds.IsChecked = _draftShowAllPackSounds;

        ApplyLocalizedStrings();
    }

    private void ApplyLocalizedStrings()
    {
        TabSettings.Content = LocalizationService.Get("Tab.Settings");
        TabVoices.Content = LocalizationService.Get("Tab.Voices");
        TabDlc.Content = LocalizationService.Get("Tab.Dlc");

        TxtSystemSectionTitle.Text = LocalizationService.Get("Section.SystemNetwork");
        BtnStartupNet.Content = LocalizationService.Get("Btn.Startup");
        BtnNetMonitor.Content = LocalizationService.Get("Btn.NetMonitor");
        BtnScreenLock.Content = LocalizationService.Get("Btn.ScreenLock");
        BtnScreenLock.ToolTip = LocalizationService.Get("Btn.ScreenLockTooltip");
        BtnShutdownFarewell.Content = LocalizationService.Get("Btn.Farewell");

        TxtPowerSectionTitle.Text = LocalizationService.Get("Section.PowerBattery");
        BtnBatteryStartupLow.Content = LocalizationService.Get("Btn.BatteryStartupLow");
        BtnBatteryLow.Content = LocalizationService.Get("Btn.BatteryLow");
        BtnPowerCable.Content = LocalizationService.Get("Btn.PowerCable");
        TxtBatteryThresholdLabel.Text = LocalizationService.Get("Label.BatteryThreshold");

        ChkRunAtStartup.Content = LocalizationService.Get("More.RunAtStartup");
        ChkAutoUpdate.Content = LocalizationService.Get("More.AutoUpdate");
        BtnMoreSettings.ToolTip = LocalizationService.Get("More.Tooltip");

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        var versionText = version is not null
            ? $"{version.Major}.{version.Minor}.{version.Build}"
            : "0.1.0";
        TxtVersion.Text = LocalizationService.Format("Version.Format", versionText);

        TxtActivePackLabel.Text = LocalizationService.Get("Voices.Preset");
        BtnAddCustomSound.Content = LocalizationService.Get("Voices.AddSound");
        BtnOpenAudioFolder.Content = LocalizationService.Get("Voices.Folder");
        ChkAllPackSounds.Content = LocalizationService.Get("Voices.AllPackSounds");
        BtnVoiceRevert.Content = LocalizationService.Get("Voices.Revert");
        BtnVoiceSave.Content = LocalizationService.Get("Voices.Save");

        BtnRefreshDlc.Content = LocalizationService.Get("Dlc.Refresh");
        if (!_dlcLoadedOnce)
            TxtDlcStatus.Text = LocalizationService.Get("Dlc.HeaderDefault");

        TxtNetworkStatus.Text = _monitor.IsOnline
            ? LocalizationService.Get("Network.Online")
            : LocalizationService.Get("Network.Offline");
        TxtPowerStatus.Text = _monitor.GetCurrentPowerLabel();

        _tray.RefreshLanguage();
    }

    private void SaveCurrentSettings()
    {
        if (_isInitializing)
            return;

        _settings.StartupInternetCheck = BtnStartupNet.Activated;
        _settings.InternetMonitorEnabled = BtnNetMonitor.Activated;
        _settings.ScreenLockEnabled = BtnScreenLock.Activated;
        _settings.ShutdownFarewellEnabled = BtnShutdownFarewell.Activated;
        _settings.BatteryStartupLowEnabled = BtnBatteryStartupLow.Activated;
        _settings.BatteryLowEnabled = BtnBatteryLow.Activated;
        _settings.PowerCableEnabled = BtnPowerCable.Activated;
        _settings.BatteryThreshold = (int)SliderBatteryThreshold.Value;
        _settings.RunAtStartup = ChkRunAtStartup.IsChecked == true;
        _settings.AutoUpdateEnabled = ChkAutoUpdate.IsChecked == true;

        _storage.SaveSettings(_settings);
    }

    private void ResetVoiceDraftFromSettings()
    {
        _draftActivePackId = _settings.ActivePackId;
        _draftShowAllPackSounds = _settings.ShowAllPackSounds;
        _draftEventVoices = new Dictionary<string, string>(_settings.EventVoices, StringComparer.OrdinalIgnoreCase);
        _draftCustomVoices = new Dictionary<string, string>(_settings.CustomVoices, StringComparer.OrdinalIgnoreCase);
        UpdateVoiceActionButtons();
    }

    private AppSettings CreateVoiceDraftSettings() => new()
    {
        ActivePackId = _draftActivePackId,
        ShowAllPackSounds = _draftShowAllPackSounds,
        EventVoices = _draftEventVoices,
        CustomVoices = _draftCustomVoices
    };

    private void ApplyVoiceDraftToSettings()
    {
        _settings.ActivePackId = _draftActivePackId;
        _settings.ShowAllPackSounds = _draftShowAllPackSounds;
        _settings.EventVoices = new Dictionary<string, string>(_draftEventVoices, StringComparer.OrdinalIgnoreCase);
        _settings.CustomVoices = new Dictionary<string, string>(_draftCustomVoices, StringComparer.OrdinalIgnoreCase);
        _storage.SaveSettings(_settings);
        UpdateVoiceActionButtons();
    }

    private bool HasVoiceChangesFromSaved()
    {
        if (!string.Equals(_draftActivePackId, _settings.ActivePackId, StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (var def in GetVisibleVoiceDefinitions())
        {
            var savedVal = _settings.EventVoices.GetValueOrDefault(def.Key, "-");
            var draftVal = _draftEventVoices.GetValueOrDefault(def.Key, "-");
            if (!string.Equals(savedVal, draftVal, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private void CollapseAllPackSoundsIfUnneeded()
    {
        if (!_draftShowAllPackSounds && !_settings.ShowAllPackSounds)
            return;

        if (!AreAllVoicesWithinOwnCategories(CreateVoiceDraftSettings()))
            return;

        _isInitializing = true;
        _draftShowAllPackSounds = false;
        ChkAllPackSounds.IsChecked = false;
        _isInitializing = false;

        if (_settings.ShowAllPackSounds)
        {
            _settings.ShowAllPackSounds = false;
            _storage.SaveSettings(_settings);
        }
    }

    private bool AreAllVoicesWithinOwnCategories(AppSettings settings)
    {
        var scopedSettings = new AppSettings
        {
            ActivePackId = settings.ActivePackId,
            ShowAllPackSounds = false,
            EventVoices = settings.EventVoices,
            CustomVoices = settings.CustomVoices
        };

        foreach (var def in GetVisibleVoiceDefinitions())
        {
            var current = settings.EventVoices.GetValueOrDefault(def.Key, "-");
            if (string.IsNullOrWhiteSpace(current) || current == "-")
                continue;

            var scopedOptions = _dlc.GetAvailableAudioOptionsForEvent(scopedSettings, def.Key);
            var resolved = ResolveSelectedOption(scopedOptions, current, settings.ActivePackId);
            if (resolved.Value == "-")
                return false;
        }

        return true;
    }

    private void UpdateVoiceActionButtons()
    {
        bool hasChanges = HasVoiceChangesFromSaved();
        BtnVoiceRevert.IsEnabled = hasChanges;
        BtnVoiceSave.IsEnabled = hasChanges;
        BtnVoiceSave.Activated = hasChanges;
    }

    private async void TabButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not RButton clicked)
            return;

        if (clicked == TabSettings)
            TabSettings.RotateIconOnce();
        else if (clicked == TabVoices)
            TabVoices.AnimateVolumeWave();
        else if (clicked == TabDlc)
            TabDlc.AnimateDownloadBounce();

        await SwitchToTabAsync(clicked);
    }

    private async System.Threading.Tasks.Task SwitchToTabAsync(RButton targetTab, IReadOnlySet<string>? animatedVoiceKeys = null)
    {
        int currentIndex = GetActiveTabIndex();
        int targetIndex = GetTabIndex(targetTab);
        var targetView = GetTabView(targetTab);

        if (currentIndex == targetIndex && targetView.Visibility == Visibility.Visible)
            return;

        if (currentIndex == 1 && targetIndex != 1)
        {
            CollapseAllPackSoundsIfUnneeded();
        }

        double fromHeight = ActualHeight > 0 ? ActualHeight : Height;
        int direction = targetIndex >= currentIndex ? 1 : -1;

        TabSettings.Activated = targetTab == TabSettings;
        TabVoices.Activated = targetTab == TabVoices;
        TabDlc.Activated = targetTab == TabDlc;

        if (targetTab == TabVoices)
        {
            RefreshVoiceTab(animatedVoiceKeys);
            UpdateVoiceActionButtons();
        }

        ViewSettings.Visibility = targetTab == TabSettings ? Visibility.Visible : Visibility.Collapsed;
        ViewVoices.Visibility = targetTab == TabVoices ? Visibility.Visible : Visibility.Collapsed;
        ViewDlc.Visibility = targetTab == TabDlc ? Visibility.Visible : Visibility.Collapsed;

        AnimateTabTransition(targetView, direction);
        AnimateWindowHeightToContent(fromHeight);

        if (targetTab == TabDlc)
        {
            if (!_dlcLoadedOnce)
            {
                _dlcLoadedOnce = true;
                await LoadDlcCatalogAsync();
            }
            else
            {
                RefreshDlcActionButtons();
            }
        }
    }

    private int GetActiveTabIndex()
    {
        if (TabVoices.Activated) return 1;
        if (TabDlc.Activated) return 2;
        return 0;
    }

    private int GetTabIndex(RButton tab)
    {
        if (tab == TabVoices) return 1;
        if (tab == TabDlc) return 2;
        return 0;
    }

    private FrameworkElement GetTabView(RButton tab)
    {
        if (tab == TabVoices) return ViewVoices;
        if (tab == TabDlc) return ViewDlc;
        return ViewSettings;
    }

    private static void AnimateTabTransition(FrameworkElement view, int direction)
    {
        var translate = new TranslateTransform(direction * 26, 0);
        view.RenderTransform = translate;
        view.Opacity = 0.0;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var slideAnim = new DoubleAnimation(direction * 26, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = ease
        };
        var fadeAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = ease
        };
        Timeline.SetDesiredFrameRate(slideAnim, 120);
        Timeline.SetDesiredFrameRate(fadeAnim, 120);

        translate.BeginAnimation(TranslateTransform.XProperty, slideAnim);
        view.BeginAnimation(OpacityProperty, fadeAnim);
    }

    private void AnimateWindowHeightToContent(double? explicitFromHeight = null, double? explicitToHeight = null, Action? onCompleted = null)
    {
        if (!IsVisible || RootPanel.ActualWidth <= 0)
        {
            onCompleted?.Invoke();
            SizeToContent = SizeToContent.Height;
            return;
        }

        double fromHeight = explicitFromHeight ?? ActualHeight;
        double verticalMargin = RootPanel.Margin.Top + RootPanel.Margin.Bottom;
        if (SizeToContent == SizeToContent.Height)
            _cachedChromeHeight = Math.Max(0, ActualHeight - (RootPanel.ActualHeight + verticalMargin));
        double chromeHeight = _cachedChromeHeight;

        double toHeight;
        if (explicitToHeight.HasValue)
        {
            toHeight = explicitToHeight.Value;
        }
        else
        {
            RootPanel.Measure(new Size(RootPanel.ActualWidth, double.PositiveInfinity));
            toHeight = Math.Ceiling(RootPanel.DesiredSize.Height + chromeHeight);
        }

        if (double.IsNaN(fromHeight) || fromHeight <= 0 || Math.Abs(toHeight - fromHeight) < 1.5)
        {
            onCompleted?.Invoke();
            SizeToContent = SizeToContent.Height;
            return;
        }

        int version = ++_heightAnimationVersion;
        SizeToContent = SizeToContent.Manual;
        BeginAnimation(HeightProperty, null);

        var heightAnim = new DoubleAnimation(fromHeight, toHeight, TimeSpan.FromMilliseconds(210))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
        };
        Timeline.SetDesiredFrameRate(heightAnim, 120);
        heightAnim.Completed += (_, _) =>
        {
            if (version != _heightAnimationVersion)
                return;

            onCompleted?.Invoke();
            BeginAnimation(HeightProperty, null);
            SizeToContent = SizeToContent.Height;
        };

        BeginAnimation(HeightProperty, heightAnim);
    }

    private void RefreshVoiceTab(IReadOnlySet<string>? animatedKeys = null)
    {
        bool prevInit = _isInitializing;
        _isInitializing = true;

        var presets = _dlc.GetPresets();
        CmbActivePack.ItemsSource = presets;
        CmbActivePack.SelectedItem = presets.FirstOrDefault(
            p => string.Equals(p.Id, _draftActivePackId, StringComparison.OrdinalIgnoreCase)) ?? presets[0];
        ChkAllPackSounds.IsChecked = _draftShowAllPackSounds;

        BuildVoiceRows(animatedKeys);

        _isInitializing = prevInit;
    }

    private void BuildVoiceRows(IReadOnlySet<string>? animatedKeys = null, IReadOnlySet<string>? morphKeys = null, bool animateActionButtons = false)
    {
        bool prevInit = _isInitializing;
        _isInitializing = true;

        PanelVoiceRows.Children.Clear();
        _voiceTestButtons.Clear();
        _voiceRowEditMorphs.Clear();
        var draftSettings = CreateVoiceDraftSettings();
        var allPackOptions = _draftShowAllPackSounds
            ? _dlc.GetAvailableAudioOptionsForEvent(draftSettings, SystemEventsKeys.StartupOnline)
            : null;
        var textPrimaryBrush = (Brush)FindResource("TextPrimaryBrush");
        var textSecondaryBrush = (Brush)FindResource("TextSecondaryBrush");
        int rollIndex = 0;

        string? currentGroup = null;
        foreach (var def in GetVisibleVoiceDefinitions())
        {
            var options = allPackOptions ?? _dlc.GetAvailableAudioOptionsForEvent(draftSettings, def.Key);
            if (def.Group != currentGroup)
            {
                currentGroup = def.Group;
                PanelVoiceRows.Children.Add(new TextBlock
                {
                    Text = LocalizationService.Get(currentGroup),
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = textPrimaryBrush,
                    Margin = new Thickness(0, PanelVoiceRows.Children.Count == 0 ? 0 : 10, 0, 6)
                });
            }

            var rowGrid = new Grid { Height = 32, Margin = new Thickness(0, 0, 0, 6) };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock
            {
                Text = LocalizationService.Get(def.LabelKey),
                FontSize = 12,
                Foreground = textSecondaryBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(label, 0);

            if (_isImportMode)
            {
                bool isEditing = string.Equals(_editingEventKey, def.Key, StringComparison.OrdinalIgnoreCase);

                var dropBox = CreateDropZone(def.Key);
                dropBox.Visibility = isEditing ? Visibility.Collapsed : Visibility.Visible;
                dropBox.Opacity = isEditing ? 0.0 : 1.0;
                dropBox.IsHitTestVisible = !isEditing;

                var combo = new ComboBox
                {
                    Height = 32,
                    ItemsSource = options,
                    ItemContainerStyle = GetVoiceComboItemStyle(),
                    Visibility = isEditing ? Visibility.Visible : Visibility.Collapsed,
                    Opacity = isEditing ? 1.0 : 0.0,
                    IsHitTestVisible = isEditing
                };
                var selected = ResolveSelectedOption(options, _draftEventVoices.GetValueOrDefault(def.Key, "-"), _draftActivePackId);
                combo.SelectedItem = selected;

                bool canDelete = _dlc.IsCustomSound(selected.Value);
                var deleteScale = new ScaleTransform(isEditing ? 1.0 : 0.65, isEditing ? 1.0 : 0.65);
                var deleteBtn = new RButton
                {
                    Content = string.Empty,
                    UseAnimatedTrashIcon = true,
                    CompactLayout = true,
                    Height = 32,
                    Width = 36,
                    Padding = new Thickness(0),
                    Margin = new Thickness(0, 0, 6, 0),
                    AccentColor = Color.FromRgb(220, 53, 69),
                    Activated = canDelete,
                    HoldToConfirm = true,
                    HoldDurationMs = 650,
                    FillOpacity = 0.50,
                    IsEnabled = canDelete,
                    ToolTip = LocalizationService.Get("Voices.DeleteTooltip"),
                    Opacity = isEditing ? 1.0 : 0.0,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = deleteScale
                };

                var deleteWrapper = new Grid
                {
                    Width = isEditing ? 42.0 : 0.0,
                    ClipToBounds = true
                };
                deleteWrapper.Children.Add(deleteBtn);

                combo.SelectionChanged += (_, _) =>
                {
                    if (_isInitializing || combo.SelectedItem is not DlcService.AudioOption chosen)
                        return;

                    AssignSoundToEvent(def.Key, chosen.Value);
                    bool canDeleteChosen = _dlc.IsCustomSound(chosen.Value);
                    deleteBtn.IsEnabled = canDeleteChosen;
                    deleteBtn.Activated = canDeleteChosen;
                };

                bool isCompletingDelete = false;
                (TranslateTransform Translate, ScaleTransform Scale, FrameworkElement Element)? GetComboContentSiteTransforms()
                {
                    if (combo.Template?.FindName("ContentSite", combo) is not FrameworkElement site)
                        return null;

                    if (site.RenderTransform is TransformGroup group &&
                        group.Children.Count == 2 &&
                        group.Children[0] is ScaleTransform sc &&
                        group.Children[1] is TranslateTransform tr)
                    {
                        return (tr, sc, site);
                    }

                    var scale = new ScaleTransform(1.0, 1.0);
                    var translate = new TranslateTransform(0.0, 0.0);
                    var newGroup = new TransformGroup();
                    newGroup.Children.Add(scale);
                    newGroup.Children.Add(translate);
                    site.RenderTransformOrigin = new Point(0.5, 0.5);
                    site.RenderTransform = newGroup;
                    return (translate, scale, site);
                }

                deleteBtn.FillProgressChanged += p =>
                {
                    if (isCompletingDelete)
                        return;

                    var info = GetComboContentSiteTransforms();
                    if (info is null)
                        return;

                    var (tr, sc, site) = info.Value;
                    if (p <= 0.001)
                    {
                        tr.X = 0.0;
                        sc.ScaleX = 1.0;
                        sc.ScaleY = 1.0;
                        site.Opacity = 1.0;
                        return;
                    }

                    double comboW = combo.ActualWidth > 0 ? combo.ActualWidth : 180.0;
                    double siteW = site.ActualWidth > 0 ? site.ActualWidth : 40.0;
                    double travel = Math.Max(20.0, (comboW * 0.50) - (siteW * 0.5));
                    double ease = Math.Pow(p, 1.15);
                    tr.X = ease * travel;
                    double s = 1.0 - (0.12 * ease);
                    sc.ScaleX = s;
                    sc.ScaleY = s;
                    site.Opacity = 1.0 - (0.15 * p);
                };

                deleteBtn.HoldConfirmed += async (_, _) =>
                {
                    if (combo.SelectedItem is not DlcService.AudioOption chosen || !_dlc.DeleteCustomSound(chosen.Value))
                        return;

                    isCompletingDelete = true;

                    var siteInfo = GetComboContentSiteTransforms();
                    if (siteInfo is not null)
                    {
                        var (tr, sc, site) = siteInfo.Value;
                        double exitX = (combo.ActualWidth > 0 ? combo.ActualWidth : 180.0) + 20.0;
                        var exitEase = new ExponentialEase { EasingMode = EasingMode.EaseIn, Exponent = 4.5 };

                        var flyOut = new DoubleAnimation(tr.X, exitX, TimeSpan.FromMilliseconds(95)) { EasingFunction = exitEase };
                        var shrink = new DoubleAnimation(sc.ScaleX, 0.35, TimeSpan.FromMilliseconds(95)) { EasingFunction = exitEase };
                        var fadeOut = new DoubleAnimation(site.Opacity, 0.0, TimeSpan.FromMilliseconds(90)) { EasingFunction = exitEase };
                        Timeline.SetDesiredFrameRate(flyOut, 120);
                        Timeline.SetDesiredFrameRate(shrink, 120);
                        Timeline.SetDesiredFrameRate(fadeOut, 120);

                        tr.BeginAnimation(TranslateTransform.XProperty, flyOut);
                        sc.BeginAnimation(ScaleTransform.ScaleXProperty, shrink);
                        sc.BeginAnimation(ScaleTransform.ScaleYProperty, shrink);
                        site.BeginAnimation(OpacityProperty, fadeOut);
                    }

                    ClearDeletedSoundFromDictionary(_draftEventVoices, chosen.Value);
                    ClearDeletedSoundFromDictionary(_draftCustomVoices, chosen.Value);
                    ClearDeletedSoundFromDictionary(_settings.EventVoices, chosen.Value);
                    ClearDeletedSoundFromDictionary(_settings.CustomVoices, chosen.Value);

                    _storage.SaveSettings(_settings);
                    UpdateVoiceActionButtons();

                    var updatedSettings = CreateVoiceDraftSettings();
                    var updatedOptions = _draftShowAllPackSounds
                        ? _dlc.GetAvailableAudioOptionsForEvent(updatedSettings, SystemEventsKeys.StartupOnline)
                        : _dlc.GetAvailableAudioOptionsForEvent(updatedSettings, def.Key);
                    var updatedSelected = ResolveSelectedOption(
                        updatedOptions,
                        _draftEventVoices.GetValueOrDefault(def.Key, "-"),
                        _draftActivePackId);

                    await System.Threading.Tasks.Task.Delay(105);

                    bool wasInit = _isInitializing;
                    _isInitializing = true;
                    combo.ItemsSource = updatedOptions;
                    combo.SelectedItem = updatedSelected;
                    _isInitializing = wasInit;

                    if (siteInfo is not null)
                    {
                        var (tr, sc, site) = siteInfo.Value;
                        tr.BeginAnimation(TranslateTransform.XProperty, null);
                        tr.X = 0.0;
                        sc.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                        sc.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                        sc.ScaleX = 1.0;
                        sc.ScaleY = 1.0;
                        var fadeIn = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(150))
                        {
                            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                        };
                        Timeline.SetDesiredFrameRate(fadeIn, 120);
                        site.BeginAnimation(OpacityProperty, fadeIn);
                    }

                    await System.Threading.Tasks.Task.Delay(115);
                    isCompletingDelete = false;
                    bool canDeleteAfter = _dlc.IsCustomSound(updatedSelected.Value);
                    deleteBtn.IsEnabled = canDeleteAfter;
                    deleteBtn.Activated = canDeleteAfter;
                };

                var contentHost = new Grid { ClipToBounds = true };
                contentHost.Children.Add(dropBox);
                contentHost.Children.Add(combo);
                Grid.SetColumn(contentHost, 1);

                var editBtn = new RButton
                {
                    Content = LocalizationService.Get("Voices.Edit"),
                    CompactLayout = true,
                    Height = 32,
                    Width = 64,
                    Padding = new Thickness(6, 2, 6, 2),
                    FontSize = 11.5,
                    Activated = isEditing
                };

                int rowAnimVersion = 0;
                void MorphRowToEditState(bool editing)
                {
                    int ver = ++rowAnimVersion;
                    editBtn.Activated = editing;

                    var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
                    var easeInOut = new CubicEase { EasingMode = EasingMode.EaseInOut };

                    if (editing)
                    {
                        combo.Visibility = Visibility.Visible;
                        combo.IsHitTestVisible = true;
                        dropBox.IsHitTestVisible = false;

                        var comboFade = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(210)) { EasingFunction = easeOut };
                        Timeline.SetDesiredFrameRate(comboFade, 120);
                        combo.BeginAnimation(OpacityProperty, comboFade);

                        var dropFade = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(150)) { EasingFunction = easeOut };
                        Timeline.SetDesiredFrameRate(dropFade, 120);
                        dropFade.Completed += (_, _) =>
                        {
                            if (ver == rowAnimVersion)
                                dropBox.Visibility = Visibility.Collapsed;
                        };
                        dropBox.BeginAnimation(OpacityProperty, dropFade);

                        var widthAnim = new DoubleAnimation(42.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = easeOut };
                        Timeline.SetDesiredFrameRate(widthAnim, 120);
                        deleteWrapper.BeginAnimation(WidthProperty, widthAnim);

                        var delFade = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(190)) { EasingFunction = easeOut };
                        Timeline.SetDesiredFrameRate(delFade, 120);
                        deleteBtn.BeginAnimation(OpacityProperty, delFade);

                        var scaleAnim = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = easeOut };
                        Timeline.SetDesiredFrameRate(scaleAnim, 120);
                        deleteScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
                        deleteScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
                    }
                    else
                    {
                        dropBox.Visibility = Visibility.Visible;
                        dropBox.IsHitTestVisible = true;
                        combo.IsHitTestVisible = false;

                        var dropFade = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(210)) { EasingFunction = easeOut };
                        Timeline.SetDesiredFrameRate(dropFade, 120);
                        dropBox.BeginAnimation(OpacityProperty, dropFade);

                        var comboFade = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(150)) { EasingFunction = easeOut };
                        Timeline.SetDesiredFrameRate(comboFade, 120);
                        comboFade.Completed += (_, _) =>
                        {
                            if (ver == rowAnimVersion)
                                combo.Visibility = Visibility.Collapsed;
                        };
                        combo.BeginAnimation(OpacityProperty, comboFade);

                        var widthAnim = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(210)) { EasingFunction = easeInOut };
                        Timeline.SetDesiredFrameRate(widthAnim, 120);
                        deleteWrapper.BeginAnimation(WidthProperty, widthAnim);

                        var delFade = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(140)) { EasingFunction = easeOut };
                        Timeline.SetDesiredFrameRate(delFade, 120);
                        deleteBtn.BeginAnimation(OpacityProperty, delFade);

                        var scaleAnim = new DoubleAnimation(0.65, TimeSpan.FromMilliseconds(210)) { EasingFunction = easeInOut };
                        Timeline.SetDesiredFrameRate(scaleAnim, 120);
                        deleteScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
                        deleteScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
                    }
                }

                _voiceRowEditMorphs[def.Key] = MorphRowToEditState;

                editBtn.Click += (_, _) =>
                {
                    if (string.Equals(_editingEventKey, def.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        _editingEventKey = null;
                        MorphRowToEditState(false);
                        return;
                    }

                    var prevKey = _editingEventKey;
                    _editingEventKey = def.Key;
                    if (!string.IsNullOrWhiteSpace(prevKey) &&
                        _voiceRowEditMorphs.TryGetValue(prevKey, out var closePrev))
                    {
                        closePrev(false);
                    }

                    MorphRowToEditState(true);
                };

                var actionsPanel = new StackPanel { Orientation = Orientation.Horizontal };
                actionsPanel.Children.Add(deleteWrapper);
                actionsPanel.Children.Add(editBtn);
                Grid.SetColumn(actionsPanel, 3);

                if (animatedKeys is not null && animatedKeys.Contains(def.Key))
                {
                    AnimateVoiceControlRoll(contentHost, rollIndex);
                    AnimateVoiceControlRoll(actionsPanel, rollIndex);
                    rollIndex++;
                }

                rowGrid.Children.Add(label);
                rowGrid.Children.Add(contentHost);
                rowGrid.Children.Add(actionsPanel);
            }
            else
            {
                var combo = new ComboBox
                {
                    Height = 32,
                    ItemsSource = options,
                    ItemContainerStyle = GetVoiceComboItemStyle()
                };
                var selected = ResolveSelectedOption(options, _draftEventVoices.GetValueOrDefault(def.Key, "-"), _draftActivePackId);
                combo.SelectedItem = selected;
                combo.SelectionChanged += (_, _) =>
                {
                    if (_isInitializing || combo.SelectedItem is not DlcService.AudioOption chosen)
                        return;

                    AssignSoundToEvent(def.Key, chosen.Value);
                };

                var comboHost = new Border
                {
                    ClipToBounds = true,
                    Child = combo
                };
                if (animatedKeys is not null && animatedKeys.Contains(def.Key))
                {
                    AnimateVoiceControlRoll(combo, rollIndex++);
                }
                Grid.SetColumn(comboHost, 1);

                var testBtn = new RButton
                {
                    Content = LocalizationService.Get("Voices.Test"),
                    CompactLayout = true,
                    Height = 32,
                    Width = 64,
                    Padding = new Thickness(6, 2, 6, 2),
                    FontSize = 11.5
                };
                if (animateActionButtons && animatedKeys is not null && animatedKeys.Contains(def.Key))
                {
                    AnimateVoiceControlRoll(testBtn, Math.Max(0, rollIndex - 1));
                }
                _voiceTestButtons[def.Key] = testBtn;
                ApplyTestButtonState(testBtn, _audio.GetPreviewState(def.Key));
                testBtn.Click += (_, _) =>
                {
                    if (_audio.GetPreviewState(def.Key) != AudioPreviewState.Idle)
                    {
                        _audio.StopPreview(def.Key);
                        return;
                    }

                    var previewSettings = CreateVoiceDraftSettings();
                    if (!_audio.EnqueuePreviewSound(previewSettings, def.Key))
                    {
                        var expected = previewSettings.EventVoices.GetValueOrDefault(def.Key, "-");
                        TxtDataPathInfo.Text = LocalizationService.Format("Voices.SoundNotFound", expected, previewSettings.ActivePackId);
                    }
                    else
                    {
                        TxtDataPathInfo.Text = string.Empty;
                    }
                };
                Grid.SetColumn(testBtn, 3);

                rowGrid.Children.Add(label);
                rowGrid.Children.Add(comboHost);
                rowGrid.Children.Add(testBtn);
            }

            PanelVoiceRows.Children.Add(rowGrid);
        }

        _isInitializing = prevInit;
    }

    private Grid CreateDropZone(string eventKey)
    {
        var restStroke = new SolidColorBrush(Color.FromRgb(102, 102, 102));
        var activeStroke = new SolidColorBrush(Color.FromRgb(0, 168, 255));
        var restFill = new SolidColorBrush(Color.FromRgb(36, 36, 36));
        var activeFill = new SolidColorBrush(Color.FromRgb(30, 46, 60));

        var rect = new Rectangle
        {
            Stroke = restStroke,
            StrokeThickness = 1.5,
            StrokeDashArray = [4, 3],
            Fill = restFill,
            RadiusX = 5,
            RadiusY = 5
        };

        var plus = new TextBlock
        {
            Text = "\uE710",
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 14,
            Foreground = new SolidColorBrush(Color.FromRgb(161, 161, 170)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        var zone = new Grid
        {
            Height = 32,
            AllowDrop = true,
            Background = Brushes.Transparent,
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = LocalizationService.Get("Voices.DropTooltip")
        };
        zone.Children.Add(rect);
        zone.Children.Add(plus);

        zone.MouseEnter += (_, _) =>
        {
            rect.Stroke = activeStroke;
            rect.Fill = activeFill;
        };

        zone.MouseLeave += (_, _) =>
        {
            rect.Stroke = restStroke;
            rect.Fill = restFill;
        };

        zone.MouseLeftButtonUp += (_, _) => PickAudioFileForEvent(eventKey);

        zone.DragEnter += (_, e) =>
        {
            if (GetFirstDroppedAudioFile(e.Data) is not null)
            {
                rect.Stroke = activeStroke;
                rect.Fill = activeFill;
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        };

        zone.DragOver += (_, e) =>
        {
            e.Effects = GetFirstDroppedAudioFile(e.Data) is not null
                ? DragDropEffects.Copy
                : DragDropEffects.None;
            e.Handled = true;
        };

        zone.DragLeave += (_, _) =>
        {
            rect.Stroke = restStroke;
            rect.Fill = restFill;
        };

        zone.Drop += (_, e) =>
        {
            rect.Stroke = restStroke;
            rect.Fill = restFill;

            var file = GetFirstDroppedAudioFile(e.Data);
            if (file is not null)
            {
                ImportAndAssignToEvent(eventKey, file);
            }
            e.Handled = true;
        };

        return zone;
    }

    private void Window_PreviewDragEnter(object sender, DragEventArgs e)
    {
        if (GetFirstDroppedAudioFile(e.Data) is null)
            return;

        _dragLeaveCts?.Cancel();

        if (ViewVoices.Visibility != Visibility.Visible)
        {
            _ = SwitchToTabAsync(TabVoices);
        }

        if (!_isImportMode)
        {
            _autoImportFromDrag = true;
            _isImportMode = true;
            _editingEventKey = null;
            BtnAddCustomSound.Activated = true;
            BuildVoiceRows(GetVisibleVoiceKeys(), animateActionButtons: true);
        }
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (GetFirstDroppedAudioFile(e.Data) is null)
            return;

        _dragLeaveCts?.Cancel();
        e.Effects = DragDropEffects.Copy;
    }

    private async void Window_PreviewDragLeave(object sender, DragEventArgs e)
    {
        if (!_autoImportFromDrag)
            return;

        _dragLeaveCts?.Cancel();
        var cts = new CancellationTokenSource();
        _dragLeaveCts = cts;

        try
        {
            await System.Threading.Tasks.Task.Delay(90, cts.Token);
            if (_autoImportFromDrag && _isImportMode)
            {
                _autoImportFromDrag = false;
                _isImportMode = false;
                _editingEventKey = null;
                BtnAddCustomSound.Activated = false;
                BuildVoiceRows(GetVisibleVoiceKeys(), animateActionButtons: true);
            }
        }
        catch (System.Threading.Tasks.TaskCanceledException)
        {
        }
    }

    private void Window_PreviewDrop(object sender, DragEventArgs e)
    {
        _dragLeaveCts?.Cancel();
        if (!_autoImportFromDrag)
            return;

        _ = Dispatcher.InvokeAsync(() =>
        {
            if (_autoImportFromDrag && _isImportMode)
            {
                _autoImportFromDrag = false;
                _isImportMode = false;
                _editingEventKey = null;
                BtnAddCustomSound.Activated = false;
                BuildVoiceRows(GetVisibleVoiceKeys(), animateActionButtons: true);
            }
            else
            {
                _autoImportFromDrag = false;
            }
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private static string? GetFirstDroppedAudioFile(IDataObject data)
    {
        if (!data.GetDataPresent(DataFormats.FileDrop))
            return null;

        if (data.GetData(DataFormats.FileDrop) is not string[] files)
            return null;

        return files.FirstOrDefault(DlcService.IsSupportedAudioFile);
    }

    private void PickAudioFileForEvent(string eventKey)
    {
        var dialog = new OpenFileDialog
        {
            Title = LocalizationService.Get("Voices.PickTitle"),
            Filter = LocalizationService.Get("Voices.PickFilter"),
            Multiselect = false
        };

        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FileName))
        {
            ImportAndAssignToEvent(eventKey, dialog.FileName);
        }
    }

    private void ImportAndAssignToEvent(string eventKey, string sourceFile)
    {
        var relative = _dlc.ImportCustomSoundForEvent(eventKey, sourceFile);
        if (relative is null)
            return;

        AssignSoundToEvent(eventKey, relative);
        BuildVoiceRows();
    }

    private void AssignSoundToEvent(string eventKey, string chosen)
    {
        _draftEventVoices[eventKey] = chosen;
        _draftCustomVoices = new Dictionary<string, string>(_draftEventVoices, StringComparer.OrdinalIgnoreCase);

        if (!string.Equals(_draftActivePackId, PresetIds.Custom, StringComparison.OrdinalIgnoreCase))
        {
            _draftActivePackId = PresetIds.Custom;
            SwitchPresetComboToCustom();
        }

        UpdateVoiceActionButtons();
    }

    private static void ClearDeletedSoundFromDictionary(Dictionary<string, string> map, string deletedPath)
    {
        foreach (var key in map.Keys.ToList())
        {
            if (string.Equals(map[key], deletedPath, StringComparison.OrdinalIgnoreCase))
                map[key] = "-";
        }
    }

    private void UpdateVoiceTestButtons()
    {
        foreach (var (eventKey, btn) in _voiceTestButtons)
        {
            ApplyTestButtonState(btn, _audio.GetPreviewState(eventKey));
        }
    }

    private static void ApplyTestButtonState(RButton btn, AudioPreviewState state)
    {
        switch (state)
        {
            case AudioPreviewState.Playing:
                btn.Content = LocalizationService.Get("Voices.Stop");
                btn.AccentColor = Color.FromRgb(220, 53, 69);
                btn.Activated = true;
                break;
            case AudioPreviewState.Queued:
                btn.Content = LocalizationService.Get("Voices.Queued");
                btn.AccentColor = Color.FromRgb(245, 158, 11);
                btn.Activated = true;
                break;
            default:
                btn.Content = LocalizationService.Get("Voices.Test");
                btn.Activated = false;
                break;
        }
    }

    private Style GetVoiceComboItemStyle()
    {
        if (_voiceComboItemStyle is not null)
            return _voiceComboItemStyle;

        var template = new DataTemplate(typeof(DlcService.AudioOption));
        var factory = new FrameworkElementFactory(typeof(TextBlock));
        factory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(DlcService.AudioOption.DropdownDisplayName)));
        template.VisualTree = factory;

        var style = new Style(typeof(ComboBoxItem), (Style)FindResource(typeof(ComboBoxItem)));
        style.Setters.Add(new Setter(ContentControl.ContentTemplateProperty, template));
        _voiceComboItemStyle = style;
        return style;
    }

    private static DlcService.AudioOption ResolveSelectedOption(
        List<DlcService.AudioOption> options,
        string current,
        string activePackId)
    {
        if (string.IsNullOrWhiteSpace(current) || current == "-")
            return options[0];

        var exact = options.FirstOrDefault(o => string.Equals(o.Value, current, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
            return exact;

        if (!string.IsNullOrWhiteSpace(activePackId) &&
            !string.Equals(activePackId, PresetIds.Custom, StringComparison.OrdinalIgnoreCase))
        {
            var packPrefixed = $"{activePackId}/{current}".Replace('\\', '/');
            var packMatch = options.FirstOrDefault(o => string.Equals(o.Value, packPrefixed, StringComparison.OrdinalIgnoreCase));
            if (packMatch is not null)
                return packMatch;
        }

        var mp3Fallback = Path.ChangeExtension(current, ".mp3");
        var mp3Match = options.FirstOrDefault(o => string.Equals(o.Value, mp3Fallback, StringComparison.OrdinalIgnoreCase));
        if (mp3Match is not null)
            return mp3Match;

        var currentFileName = Path.GetFileName(current);
        var byFileName = options.FirstOrDefault(o =>
            string.Equals(Path.GetFileName(o.Value), currentFileName, StringComparison.OrdinalIgnoreCase));
        if (byFileName is not null)
            return byFileName;

        var currentBaseName = Path.GetFileNameWithoutExtension(current);
        var byBaseName = options.FirstOrDefault(o =>
            string.Equals(Path.GetFileNameWithoutExtension(o.Value), currentBaseName, StringComparison.OrdinalIgnoreCase));
        if (byBaseName is not null)
            return byBaseName;

        return options[0];
    }

    private void SwitchPresetComboToCustom()
    {
        if (CmbActivePack.ItemsSource is not IEnumerable<DlcService.PresetOption> presets)
            return;

        var custom = presets.FirstOrDefault(
            p => string.Equals(p.Id, PresetIds.Custom, StringComparison.OrdinalIgnoreCase));
        if (custom is null)
            return;

        _isInitializing = true;
        CmbActivePack.SelectedItem = custom;
        _isInitializing = false;
    }

    private static Brush CreateSkeletonShimmerBrush()
    {
        var transform = new TranslateTransform { X = -1.0 };
        var anim = new DoubleAnimation
        {
            From = -1.0,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(1100),
            RepeatBehavior = RepeatBehavior.Forever
        };
        transform.BeginAnimation(TranslateTransform.XProperty, anim);

        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0),
            RelativeTransform = transform
        };
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(42, 42, 42), 0.0));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(64, 64, 64), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(42, 42, 42), 1.0));
        return brush;
    }

    private Border CreateDlcSkeletonCard(Brush shimmerBrush)
    {
        var card = new Border
        {
            Background = (Brush)FindResource("SurfaceBgBrush"),
            BorderBrush = (Brush)FindResource("BorderRestBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });

        var info = new StackPanel();
        info.Children.Add(new Border
        {
            Height = 14,
            Width = 155,
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(4),
            Background = shimmerBrush
        });
        info.Children.Add(new Border
        {
            Height = 10,
            Width = 235,
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 7, 0, 0),
            Background = shimmerBrush
        });
        info.Children.Add(new Border
        {
            Height = 10,
            Width = 165,
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(0, 5, 0, 0),
            Background = shimmerBrush
        });
        Grid.SetColumn(info, 0);

        var actionSkeleton = new Border
        {
            Height = 32,
            CornerRadius = new CornerRadius(6),
            Background = shimmerBrush
        };
        Grid.SetColumn(actionSkeleton, 1);

        grid.Children.Add(info);
        grid.Children.Add(actionSkeleton);
        card.Child = grid;
        return card;
    }

    private List<Border> ShowDlcSkeletonCards(int count = 2)
    {
        PanelDlcList.Children.Clear();
        var shimmer = CreateSkeletonShimmerBrush();
        var cards = new List<Border>(count);
        for (int i = 0; i < count; i++)
        {
            var card = CreateDlcSkeletonCard(shimmer);
            cards.Add(card);
            PanelDlcList.Children.Add(card);
        }

        if (ViewDlc.Visibility == Visibility.Visible)
        {
            AnimateWindowHeightToContent();
        }

        return cards;
    }

    private async System.Threading.Tasks.Task LoadDlcCatalogAsync()
    {
        var skeletonCards = ShowDlcSkeletonCards();
        TxtDlcStatus.Text = LocalizationService.Get("Dlc.Loading");
        BtnRefreshDlc.IsEnabled = false;

        try
        {
            var fetchTask = _dlc.FetchCatalogAsync();
            var minSkeletonTask = System.Threading.Tasks.Task.Delay(260);
            await System.Threading.Tasks.Task.WhenAll(fetchTask, minSkeletonTask);
            var catalog = await fetchTask;
            var installed = _storage.LoadInstalledPacks();

            if (catalog.Count == 0)
            {
                PanelDlcList.Children.Clear();
                TxtDlcStatus.Text = LocalizationService.Get("Dlc.Empty");
                return;
            }

            TxtDlcStatus.Text = LocalizationService.Format("Dlc.Listed", catalog.Count);

            var surfaceBg = (Brush)FindResource("SurfaceBgBrush");
            var borderRest = (Brush)FindResource("BorderRestBrush");
            var textSecondary = (Brush)FindResource("TextSecondaryBrush");

            // Trim excess skeletons if catalog has fewer items than skeleton placeholders.
            while (PanelDlcList.Children.Count > catalog.Count)
            {
                PanelDlcList.Children.RemoveAt(PanelDlcList.Children.Count - 1);
            }

            for (int i = 0; i < catalog.Count; i++)
            {
                var pack = catalog[i];
                var existing = installed.FirstOrDefault(
                    p => string.Equals(p.Id, pack.Id, StringComparison.OrdinalIgnoreCase));

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });

                var info = new StackPanel();
                info.Children.Add(new TextBlock
                {
                    Text = $"{pack.Name}  (v{pack.Version})",
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold
                });
                info.Children.Add(new TextBlock
                {
                    Text = pack.Description,
                    FontSize = 11.5,
                    Foreground = textSecondary,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 8, 0)
                });
                Grid.SetColumn(info, 0);

                _dlcManifests[pack.Id] = pack;
                bool isIntegrityValid = existing is not null && _dlc.IsPackIntegrityValid(pack, existing);
                bool isUpToDate = existing is not null && isIntegrityValid && existing.Version == pack.Version;
                bool isCurrentlyActive = isUpToDate &&
                    string.Equals(_settings.ActivePackId, pack.Id, StringComparison.OrdinalIgnoreCase);

                var actionBtn = new RButton
                {
                    Content = existing is null
                        ? LocalizationService.Get("Dlc.Download")
                        : !isIntegrityValid
                            ? LocalizationService.Get("Dlc.Redownload")
                            : isUpToDate
                                ? LocalizationService.Get("Dlc.Apply")
                                : LocalizationService.Get("Dlc.Update"),
                    CompactLayout = true,
                    Height = 32,
                    AccentColor = existing is not null && !isIntegrityValid
                        ? Color.FromRgb(245, 158, 11)
                        : Color.FromRgb(16, 185, 129),
                    Activated = existing is not null && !isCurrentlyActive,
                    IsEnabled = !isCurrentlyActive,
                    Tag = pack.Id
                };
                actionBtn.Click += async (_, _) =>
                {
                    bool needsDownload = existing is null ||
                                         !_dlc.IsPackIntegrityValid(pack, existing) ||
                                         existing.Version != pack.Version;
                    if (!needsDownload)
                    {
                        actionBtn.IsEnabled = false;
                    }

                    try
                    {
                        if (needsDownload)
                        {
                            actionBtn.SetProgressMode(true);
                            var progress = new Progress<double>(p =>
                            {
                                actionBtn.AnimateFillProgress(p / 100.0);
                                TxtDlcStatus.Text = LocalizationService.Format("Dlc.Downloading", pack.Name, $"{p:0}");
                            });
                            await _dlc.DownloadAndInstallPackAsync(pack, progress);
                            existing = _storage.LoadInstalledPacks().FirstOrDefault(
                                p => string.Equals(p.Id, pack.Id, StringComparison.OrdinalIgnoreCase));

                            actionBtn.AnimateFillProgress(1.0, 90);
                            await System.Threading.Tasks.Task.Delay(120);
                            actionBtn.AccentColor = Color.FromRgb(16, 185, 129);
                            actionBtn.Content = LocalizationService.Get("Dlc.Apply");
                            actionBtn.Activated = true;
                            actionBtn.SetProgressMode(false);
                            TxtDlcStatus.Text = LocalizationService.Format("Dlc.Downloaded", pack.Name);
                            if (string.Equals(_settings.ActivePackId, pack.Id, StringComparison.OrdinalIgnoreCase))
                            {
                                RefreshVoiceTab();
                            }
                            await System.Threading.Tasks.Task.Delay(250);
                        }

                        if (!string.Equals(_settings.ActivePackId, pack.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            await SwitchToTabAsync(TabVoices);
                            await System.Threading.Tasks.Task.Delay(320);

                            if (ViewVoices.Visibility == Visibility.Visible)
                            {
                                if (_draftShowAllPackSounds || ChkAllPackSounds.IsChecked == true)
                                {
                                    _isInitializing = true;
                                    _draftShowAllPackSounds = false;
                                    ChkAllPackSounds.IsChecked = false;
                                    _isInitializing = false;
                                    BuildVoiceRows();
                                    await System.Threading.Tasks.Task.Delay(180);
                                }

                                var previousVoices = new Dictionary<string, string>(_draftEventVoices, StringComparer.OrdinalIgnoreCase);
                                _draftActivePackId = pack.Id;
                                var presets = _dlc.GetPresets();
                                var selectedPreset = presets.FirstOrDefault(
                                    p => string.Equals(p.Id, pack.Id, StringComparison.OrdinalIgnoreCase));
                                if (selectedPreset?.DefaultMappings is not null)
                                {
                                    _draftEventVoices = new Dictionary<string, string>(
                                        selectedPreset.DefaultMappings,
                                        StringComparer.OrdinalIgnoreCase);
                                }
                                else if (pack.DefaultMappings.Count > 0)
                                {
                                    _draftEventVoices = new Dictionary<string, string>(
                                        pack.DefaultMappings,
                                        StringComparer.OrdinalIgnoreCase);
                                }

                                var changedKeys = GetChangedVoiceKeys(previousVoices, _draftEventVoices);
                                RefreshVoiceTab(changedKeys);
                                UpdateVoiceActionButtons();
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        if (needsDownload)
                        {
                            actionBtn.SetProgressMode(false);
                        }
                        TxtDlcStatus.Text = LocalizationService.Format("Dlc.DownloadError", ex.Message);
                    }
                    finally
                    {
                        RefreshDlcActionButtons();
                    }
                };
                Grid.SetColumn(actionBtn, 1);

                grid.Children.Add(info);
                grid.Children.Add(actionBtn);

                if (i < skeletonCards.Count && skeletonCards[i].Child is UIElement skeletonContent)
                {
                    var card = skeletonCards[i];
                    card.Child = null;
                    grid.Opacity = 0.0;

                    var handoffHost = new Grid();
                    handoffHost.Children.Add(skeletonContent);
                    handoffHost.Children.Add(grid);
                    card.Child = handoffHost;

                    var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                    var duration = TimeSpan.FromMilliseconds(240);
                    var fadeOut = new DoubleAnimation(1.0, 0.0, duration) { EasingFunction = ease };
                    var fadeIn = new DoubleAnimation(0.0, 1.0, duration) { EasingFunction = ease };
                    fadeIn.Completed += (_, _) =>
                    {
                        handoffHost.Children.Clear();
                        grid.BeginAnimation(OpacityProperty, null);
                        grid.Opacity = 1.0;
                        card.Child = grid;
                    };

                    skeletonContent.BeginAnimation(OpacityProperty, fadeOut);
                    grid.BeginAnimation(OpacityProperty, fadeIn);
                }
                else
                {
                    var card = new Border
                    {
                        Background = surfaceBg,
                        BorderBrush = borderRest,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(10, 8, 10, 8),
                        Margin = new Thickness(0, 0, 0, 8),
                        Opacity = 0.0,
                        Child = grid
                    };
                    PanelDlcList.Children.Add(card);
                    card.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(240))
                    {
                        BeginTime = TimeSpan.FromMilliseconds(40),
                        EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                    });
                }
            }
        }
        catch
        {
            PanelDlcList.Children.Clear();
            TxtDlcStatus.Text = LocalizationService.Get("Dlc.FetchError");
        }
        finally
        {
            BtnRefreshDlc.IsEnabled = true;
            if (ViewDlc.Visibility == Visibility.Visible)
            {
                AnimateWindowHeightToContent();
            }
        }
    }

    private void RefreshDlcActionButtons()
    {
        var installed = _storage.LoadInstalledPacks();
        foreach (var child in PanelDlcList.Children)
        {
            if (child is not Border { Child: Grid cardGrid })
                continue;

            foreach (var element in cardGrid.Children)
            {
                if (element is not RButton { Tag: string packId } btn)
                    continue;

                if (_dlcManifests.TryGetValue(packId, out var manifest))
                {
                    var existing = installed.FirstOrDefault(
                        p => string.Equals(p.Id, packId, StringComparison.OrdinalIgnoreCase));
                    if (existing is not null && !_dlc.IsPackIntegrityValid(manifest, existing))
                    {
                        btn.Content = LocalizationService.Get("Dlc.Redownload");
                        btn.AccentColor = Color.FromRgb(245, 158, 11);
                        btn.Activated = true;
                        btn.IsEnabled = true;
                        continue;
                    }
                }

                bool isApplyBtn = string.Equals(btn.Content?.ToString(), LocalizationService.Get("Dlc.Apply"), StringComparison.OrdinalIgnoreCase);
                bool isCurrentlyActive = isApplyBtn &&
                    string.Equals(_settings.ActivePackId, packId, StringComparison.OrdinalIgnoreCase);

                btn.IsEnabled = !isCurrentlyActive;
                btn.Activated = isApplyBtn && !isCurrentlyActive;
            }
        }
    }

    private void CmbActivePack_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || CmbActivePack.SelectedItem is not DlcService.PresetOption preset)
            return;

        var previousVoices = new Dictionary<string, string>(_draftEventVoices, StringComparer.OrdinalIgnoreCase);
        _draftActivePackId = preset.Id;

        if (string.Equals(preset.Id, PresetIds.Custom, StringComparison.OrdinalIgnoreCase))
        {
            _draftEventVoices = new Dictionary<string, string>(_draftCustomVoices, StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            if (_draftShowAllPackSounds || ChkAllPackSounds.IsChecked == true)
            {
                _isInitializing = true;
                _draftShowAllPackSounds = false;
                ChkAllPackSounds.IsChecked = false;
                _isInitializing = false;
            }

            if (preset.DefaultMappings is not null)
            {
                _draftEventVoices = new Dictionary<string, string>(preset.DefaultMappings, StringComparer.OrdinalIgnoreCase);
            }
        }

        var changedKeys = GetChangedVoiceKeys(previousVoices, _draftEventVoices);
        if (changedKeys.Count == 0)
        {
            changedKeys = GetVisibleVoiceDefinitions()
                .Select(d => d.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        UpdateVoiceActionButtons();
        BuildVoiceRows(changedKeys);
    }

    private void ChkAllPackSounds_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
            return;

        _draftShowAllPackSounds = ChkAllPackSounds.IsChecked == true;
        UpdateVoiceActionButtons();
        BuildVoiceRows();
    }

    private void BtnVoiceRevert_Click(object sender, RoutedEventArgs e)
    {
        var previousVoices = new Dictionary<string, string>(_draftEventVoices, StringComparer.OrdinalIgnoreCase);
        _isImportMode = false;
        _editingEventKey = null;
        BtnAddCustomSound.Activated = false;
        ResetVoiceDraftFromSettings();
        var changedKeys = GetChangedVoiceKeys(previousVoices, _draftEventVoices);
        RefreshVoiceTab(changedKeys);
    }

    private void BtnVoiceSave_Click(object sender, RoutedEventArgs e)
    {
        if (HasVoiceChangesFromSaved())
            ApplyVoiceDraftToSettings();
    }

    private IEnumerable<VoiceEventRow> GetVisibleVoiceDefinitions() =>
        _hasBattery
            ? VoiceEventDefinitions
            : VoiceEventDefinitions.Where(d => d.Group != "Group.Battery");

    private HashSet<string> GetChangedVoiceKeys(
        IReadOnlyDictionary<string, string> previousVoices,
        IReadOnlyDictionary<string, string> currentVoices)
    {
        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in GetVisibleVoiceDefinitions())
        {
            var prev = previousVoices.GetValueOrDefault(def.Key, "-");
            var curr = currentVoices.GetValueOrDefault(def.Key, "-");
            if (!string.Equals(prev, curr, StringComparison.OrdinalIgnoreCase))
                changed.Add(def.Key);
        }
        return changed;
    }

    private static void AnimateMorphReveal(FrameworkElement target)
    {
        var scale = new ScaleTransform(0.94, 0.84);
        var translate = new TranslateTransform(6, 0);
        var group = new TransformGroup();
        group.Children.Add(scale);
        group.Children.Add(translate);

        target.RenderTransformOrigin = new Point(0.5, 0.5);
        target.RenderTransform = group;
        target.Opacity = 0.0;

        void Start()
        {
            var duration = TimeSpan.FromMilliseconds(210);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            var scaleX = new DoubleAnimation(0.94, 1.0, duration) { EasingFunction = ease };
            var scaleY = new DoubleAnimation(0.84, 1.0, duration) { EasingFunction = ease };
            var slide = new DoubleAnimation(6, 0, duration) { EasingFunction = ease };
            var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease };

            Timeline.SetDesiredFrameRate(scaleX, 120);
            Timeline.SetDesiredFrameRate(scaleY, 120);
            Timeline.SetDesiredFrameRate(slide, 120);
            Timeline.SetDesiredFrameRate(fade, 120);

            scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
            translate.BeginAnimation(TranslateTransform.XProperty, slide);
            target.BeginAnimation(OpacityProperty, fade);
        }

        if (target.IsLoaded)
        {
            Start();
            return;
        }

        RoutedEventHandler? onLoaded = null;
        onLoaded = (_, _) =>
        {
            target.Loaded -= onLoaded;
            Start();
        };
        target.Loaded += onLoaded;
    }

    private static void AnimateVoiceControlRoll(FrameworkElement target, int staggerIndex)
    {
        var translate = new TranslateTransform(0, 16);
        var scale = new ScaleTransform(1, 0.82);
        var group = new TransformGroup();
        group.Children.Add(scale);
        group.Children.Add(translate);

        target.RenderTransformOrigin = new Point(0.5, 0.5);
        target.RenderTransform = group;
        target.Opacity = 0.0;

        void StartAnimation()
        {
            var delay = TimeSpan.FromMilliseconds(staggerIndex * 28);
            var duration = TimeSpan.FromMilliseconds(240);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            var slideAnim = new DoubleAnimation(16, 0, duration)
            {
                BeginTime = delay,
                EasingFunction = ease
            };
            var scaleAnim = new DoubleAnimation(0.82, 1.0, duration)
            {
                BeginTime = delay,
                EasingFunction = ease
            };
            var fadeAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180))
            {
                BeginTime = delay,
                EasingFunction = ease
            };

            translate.BeginAnimation(TranslateTransform.YProperty, slideAnim);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
            target.BeginAnimation(OpacityProperty, fadeAnim);
        }

        if (target.IsLoaded)
        {
            StartAnimation();
            return;
        }

        RoutedEventHandler? onLoaded = null;
        onLoaded = (_, _) =>
        {
            target.Loaded -= onLoaded;
            StartAnimation();
        };
        target.Loaded += onLoaded;
    }

    private HashSet<string> GetVisibleVoiceKeys()
        => GetVisibleVoiceDefinitions()
            .Select(d => d.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private void BtnAddCustomSound_Click(object sender, RoutedEventArgs e)
    {
        _autoImportFromDrag = false;
        _isImportMode = !_isImportMode;
        if (!_isImportMode)
        {
            _editingEventKey = null;
        }
        BtnAddCustomSound.Activated = _isImportMode;
        BuildVoiceRows(GetVisibleVoiceKeys(), animateActionButtons: true);
    }

    private void BtnOpenAudioFolder_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = _storage.AudioRootPath,
            UseShellExecute = true
        });
    }

    private async void BtnRefreshDlc_Click(object sender, RoutedEventArgs e)
    {
        BtnRefreshDlc.RotateIconOnce();
        await LoadDlcCatalogAsync();
    }

    private void ToggleSetting_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not RButton button)
            return;

        button.Activated = !button.Activated;

        if (button == BtnStartupNet)
            button.AnimateSunrise();
        else if (button == BtnNetMonitor)
            button.AnimateWifiWave();
        else if (button == BtnScreenLock)
            button.AnimateLockToggle();
        else if (button == BtnShutdownFarewell)
            button.AnimatePowerPassThrough();
        else if (button == BtnBatteryStartupLow)
            button.AnimateBatteryFill();
        else if (button == BtnBatteryLow)
            button.AnimateBatteryFill();
        else if (button == BtnPowerCable)
            button.AnimateElectricSpark();

        SaveCurrentSettings();
    }

    private void SliderBatteryThreshold_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtBatteryThresholdValue is null)
            return;

        TxtBatteryThresholdValue.Text = $"{(int)e.NewValue}%";
        SaveCurrentSettings();
    }

    private void ChkRunAtStartup_Changed(object sender, RoutedEventArgs e)
    {
        SaveCurrentSettings();
        if (!_isInitializing)
        {
            StartupService.SetRunAtStartup(_settings.RunAtStartup);
        }
    }

    private void ChkAutoUpdate_Changed(object sender, RoutedEventArgs e)
    {
        SaveCurrentSettings();
    }

    private void LangTrackGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateLanguageSegmentedControl(animate: false);
    }

    private void LangSegment_Click(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || sender is not Button { Tag: string code })
            return;

        if (string.Equals(code, LocalizationService.CurrentLanguage, StringComparison.OrdinalIgnoreCase))
            return;

        LocalizationService.SetLanguage(code);
        _settings.Language = code;
        _storage.SaveSettings(_settings);
        UpdateLanguageSegmentedControl(animate: true);
        ApplyLocalizedStrings();
        RefreshVoiceTab();
        if (_dlcLoadedOnce)
            _ = LoadDlcCatalogAsync();
    }

    private void UpdateLanguageSegmentedControl(bool animate)
    {
        int index = LocalizationService.CurrentLanguage switch
        {
            LocalizationService.Turkish => 0,
            LocalizationService.English => 1,
            LocalizationService.German => 2,
            _ => 1
        };

        var activeBrush = new SolidColorBrush(Color.FromRgb(244, 244, 246));
        var mutedBrush = new SolidColorBrush(Color.FromRgb(156, 163, 175));
        activeBrush.Freeze();
        mutedBrush.Freeze();

        Button[] buttons = [BtnLangTr, BtnLangEn, BtnLangDe];
        for (int i = 0; i < buttons.Length; i++)
        {
            bool selected = i == index;
            buttons[i].Foreground = selected ? activeBrush : mutedBrush;
            buttons[i].FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }

        double totalWidth = LangTrackGrid.ActualWidth > 0 ? LangTrackGrid.ActualWidth : LangTrackGrid.Width;
        if (double.IsNaN(totalWidth) || totalWidth <= 0)
            totalWidth = 228;

        double segmentWidth = totalWidth / 3.0;
        LangPillIndicator.Width = segmentWidth;
        double targetX = index * segmentWidth;

        if (!animate || !IsVisible)
        {
            LangPillTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            LangPillTranslate.X = targetX;
            return;
        }

        var slideAnim = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Timeline.SetDesiredFrameRate(slideAnim, 120);
        LangPillTranslate.BeginAnimation(TranslateTransform.XProperty, slideAnim);
    }

    private void BtnMoreSettings_Click(object sender, RoutedEventArgs e)
    {
        _isMoreSettingsExpanded = !_isMoreSettingsExpanded;
        int animVersion = ++_moreSettingsAnimVersion;

        var chevronAnim = new DoubleAnimation(_isMoreSettingsExpanded ? 180 : 0, TimeSpan.FromMilliseconds(210))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
        };
        Timeline.SetDesiredFrameRate(chevronAnim, 120);
        MoreSettingsChevronRotate.BeginAnimation(RotateTransform.AngleProperty, chevronAnim);

        if (_isMoreSettingsExpanded)
        {
            bool wasCollapsed = PanelMoreSettings.Visibility != Visibility.Visible;
            PanelMoreSettings.Visibility = Visibility.Visible;
            PanelMoreSettings.IsHitTestVisible = true;
            PanelMoreSettings.Measure(new Size(RootPanel.ActualWidth > 0 ? RootPanel.ActualWidth : 462, double.PositiveInfinity));
            double offset = PanelMoreSettings.DesiredSize.Height > 0 ? PanelMoreSettings.DesiredSize.Height : 28;

            var footerSlide = wasCollapsed
                ? new DoubleAnimation(-offset, 0, TimeSpan.FromMilliseconds(210))
                : new DoubleAnimation(0, TimeSpan.FromMilliseconds(210));
            footerSlide.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut };
            Timeline.SetDesiredFrameRate(footerSlide, 120);
            FooterMoreSettingsTranslate.BeginAnimation(TranslateTransform.YProperty, footerSlide);

            var panelSlide = wasCollapsed
                ? new DoubleAnimation(-8, 0, TimeSpan.FromMilliseconds(180))
                : new DoubleAnimation(0, TimeSpan.FromMilliseconds(180));
            panelSlide.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            Timeline.SetDesiredFrameRate(panelSlide, 120);
            PanelMoreSettingsTranslate.BeginAnimation(TranslateTransform.YProperty, panelSlide);

            var fadeAnim = wasCollapsed
                ? new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180))
                : new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180));
            fadeAnim.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            Timeline.SetDesiredFrameRate(fadeAnim, 120);
            PanelMoreSettings.BeginAnimation(OpacityProperty, fadeAnim);

            AnimateWindowHeightToContent();
        }
        else
        {
            double offset = PanelMoreSettings.ActualHeight > 0
                ? PanelMoreSettings.ActualHeight + PanelMoreSettings.Margin.Top + PanelMoreSettings.Margin.Bottom
                : (PanelMoreSettings.DesiredSize.Height > 0 ? PanelMoreSettings.DesiredSize.Height : 28);

            PanelMoreSettings.IsHitTestVisible = false;

            var panelSlide = new DoubleAnimation(-8, TimeSpan.FromMilliseconds(150))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            Timeline.SetDesiredFrameRate(panelSlide, 120);
            PanelMoreSettingsTranslate.BeginAnimation(TranslateTransform.YProperty, panelSlide);

            var fadeAnim = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(150))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            Timeline.SetDesiredFrameRate(fadeAnim, 120);
            PanelMoreSettings.BeginAnimation(OpacityProperty, fadeAnim);

            var footerSlide = new DoubleAnimation(-offset, TimeSpan.FromMilliseconds(210))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            Timeline.SetDesiredFrameRate(footerSlide, 120);
            FooterMoreSettingsTranslate.BeginAnimation(TranslateTransform.YProperty, footerSlide);

            double verticalMargin = RootPanel.Margin.Top + RootPanel.Margin.Bottom;
            if (SizeToContent == SizeToContent.Height)
                _cachedChromeHeight = Math.Max(0, ActualHeight - (RootPanel.ActualHeight + verticalMargin));
            RootPanel.Measure(new Size(RootPanel.ActualWidth > 0 ? RootPanel.ActualWidth : 462, double.PositiveInfinity));
            double targetHeight = Math.Ceiling(RootPanel.DesiredSize.Height - offset + _cachedChromeHeight);

            AnimateWindowHeightToContent(null, targetHeight, () =>
            {
                if (animVersion != _moreSettingsAnimVersion || _isMoreSettingsExpanded)
                    return;

                PanelMoreSettings.Visibility = Visibility.Collapsed;
                PanelMoreSettings.BeginAnimation(OpacityProperty, null);
                PanelMoreSettings.Opacity = 1.0;
                PanelMoreSettingsTranslate.BeginAnimation(TranslateTransform.YProperty, null);
                PanelMoreSettingsTranslate.Y = 0;
                FooterMoreSettingsTranslate.BeginAnimation(TranslateTransform.YProperty, null);
                FooterMoreSettingsTranslate.Y = 0;
            });
        }
    }
}
