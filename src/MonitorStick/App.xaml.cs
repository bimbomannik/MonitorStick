using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using MonitorStick.Core;
using MonitorStick.Interop;
using MonitorStick.Services;
using MonitorStick.UI;

namespace MonitorStick;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\MonitorStick_SingleInstance_Mutex";

    private static readonly TimeSpan SaveDebounceInterval = TimeSpan.FromMilliseconds(450);
    private static readonly TimeSpan WorkingSetTrimDelay = TimeSpan.FromSeconds(30);
    private static readonly int[] ReapplyDelaysMs = [1200, 3500];

    private Mutex? _singleInstanceMutex;
    private bool _ownsMutex;
    private bool _eventsSubscribed;

    private MonitorDisplayService? _displayService;
    private MonitorStateController? _stateController;
    private SettingsStore? _settingsStore;
    private AutostartService? _autostartService;
    private GammaRangeService? _gammaRangeService;
    private GammaRangeState _gammaRangeState;
    private bool _isGammaRangeTransitionInProgress;
    private bool _isExiting;
    private AppSettings? _settings;
    private AppStrings? _strings;
    private TrayIconHost? _trayIconHost;
    private ControlPanelViewModel? _viewModel;
    private ControlPanelWindow? _controlPanelWindow;
    private IReadOnlyList<MonitorInfo> _activeMonitors = [];

    private DispatcherTimer? _saveDebounceTimer;
    private DispatcherTimer? _workingSetTrimTimer;
    private bool _hasPendingSave;
    private CancellationTokenSource? _reapplyCts;
    private MonitorAdjustment? _lastSunArcAdjustment;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (GammaRangeService.TryHandleElevatedCommand(e.Args, out int elevatedExitCode))
        {
            Shutdown(elevatedExitCode);
            return;
        }

        _singleInstanceMutex = new Mutex(initiallyOwned: true, MutexName, out _ownsMutex);
        if (!_ownsMutex)
        {
            Shutdown();
            return;
        }

        _displayService = new MonitorDisplayService();
        _stateController = new MonitorStateController();
        _settingsStore = new SettingsStore();
        _autostartService = new AutostartService();
        _gammaRangeService = new GammaRangeService();

        _saveDebounceTimer = new DispatcherTimer { Interval = SaveDebounceInterval };
        _saveDebounceTimer.Tick += OnSaveDebounceTick;

        _workingSetTrimTimer = new DispatcherTimer { Interval = WorkingSetTrimDelay };
        _workingSetTrimTimer.Tick += OnWorkingSetTrimTick;

        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        SessionEnding += OnAppSessionEnding;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        _eventsSubscribed = true;

        bool isRegistryUnlocked = _gammaRangeService.IsRegistryUnlocked();
        _settings = _settingsStore.Load(extendedRange: isRegistryUnlocked);
        _gammaRangeState = _gammaRangeService.GetState(_settings.PendingGammaUnlockUtc);

        AppLanguage initialLanguage = AppLanguageHelper.ParseCode(_settings.Language)
            ?? AppLanguageHelper.DetectDefault();
        _strings = new AppStrings(initialLanguage);
        _stateController.SetExtendedRangeEnabled(_gammaRangeState.IsExtendedActive());
        _stateController.LoadStates(_settings.IsSynced, _settings.Monitors);

        if (_gammaRangeState != GammaRangeState.PendingRestart && _settings.PendingGammaUnlockUtc.HasValue)
        {
            _settings.PendingGammaUnlockUtc = null;
            ScheduleSaveSettings();
        }

        IReadOnlyList<Preset> initialPresets = _settings.Presets ?? BuiltInPresets.All.ToList();

        _viewModel = new ControlPanelViewModel(
            initialSynced: _settings.IsSynced,
            initialAlwaysOnTop: _settings.AlwaysOnTopWidget,
            initialAutostart: _autostartService.IsEnabled(),
            onAdjustmentChanged: OnMonitorAdjustmentChanged,
            onSyncChanged: OnSyncChanged,
            onAlwaysOnTopChanged: OnAlwaysOnTopChanged,
            onAutostartChanged: OnAutostartChanged,
            onSunArcChanged: OnSunArcChanged,
            strings: _strings,
            initialGammaRangeState: _gammaRangeState,
            onExtendedRangeToggleRequested: OnExtendedRangeToggleRequested,
            initialPresets: initialPresets,
            onPresetsChanged: OnPresetsChanged);

        // Po startu aplikujeme hned a znovu opožděně (1,2 s / 3,5 s), aby nás nepřepsal start Windows ICM / GPU ovladače.
        ScheduleReapply();

        _trayIconHost = new TrayIconHost(_strings, _gammaRangeState, initialPresets);
        _trayIconHost.TogglePanelRequested += ToggleControlPanel;
        _trayIconHost.PresetSelected += ApplyPreset;
        _trayIconHost.ToggleExtendedRangeRequested += OnTrayToggleExtendedRangeRequested;
        _trayIconHost.LanguageSelected += OnLanguageSelected;
        _trayIconHost.ExitRequested += Shutdown;

        if (_settings.AlwaysOnTopWidget)
        {
            EnsureControlPanelWindow().ShowAsPopupOrWidget(_settings.WidgetLeft, _settings.WidgetTop);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _isExiting = true;
        CancelReapply();

        if (_saveDebounceTimer is not null)
        {
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Tick -= OnSaveDebounceTick;
            _saveDebounceTimer = null;
        }

        if (_workingSetTrimTimer is not null)
        {
            _workingSetTrimTimer.Stop();
            _workingSetTrimTimer.Tick -= OnWorkingSetTrimTick;
            _workingSetTrimTimer = null;
        }

        if (_eventsSubscribed)
        {
            AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
            DispatcherUnhandledException -= OnDispatcherUnhandledException;
            SessionEnding -= OnAppSessionEnding;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            _eventsSubscribed = false;
        }

        if (_ownsMutex)
        {
            FlushSaveSettings();
        }

        _controlPanelWindow?.CloseForShutdown();
        _controlPanelWindow = null;

        _viewModel?.Dispose();
        _viewModel = null;

        _trayIconHost?.Dispose();
        _trayIconHost = null;

        SafeRestoreAll();
        _displayService = null;

        if (_singleInstanceMutex is not null)
        {
            if (_ownsMutex)
            {
                _singleInstanceMutex.ReleaseMutex();
                _ownsMutex = false;
            }

            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        base.OnExit(e);
    }

    private bool RefreshMonitorsAndApply()
    {
        if (_displayService is null || _stateController is null)
        {
            return true;
        }

        _activeMonitors = _displayService.GetActiveMonitors();
        _stateController.RegisterMonitors(_activeMonitors.Select(m => m.DeviceName));

        bool allSucceeded = true;
        foreach (MonitorInfo monitor in _activeMonitors)
        {
            MonitorAdjustment adjustment = _stateController.GetAdjustment(monitor.DeviceName);
            if (!_displayService.ApplyAdjustment(monitor.DeviceName, adjustment, _stateController.IsExtendedRangeEnabled))
            {
                allSucceeded = false;
            }
        }

        _viewModel?.RefreshMonitors(_activeMonitors, _stateController.GetAdjustment);
        return allSucceeded;
    }

    private void ScheduleReapply()
    {
        CancelReapply();

        var cts = new CancellationTokenSource();
        _reapplyCts = cts;

        bool initialOk = RefreshMonitorsAndApply();
        _ = RunDelayedReapplyAsync(cts.Token, needsExtraRetry: !initialOk);
    }

    private async Task RunDelayedReapplyAsync(CancellationToken cancellationToken, bool needsExtraRetry)
    {
        try
        {
            int previousDelay = 0;
            foreach (int delayMs in ReapplyDelaysMs)
            {
                await Task.Delay(delayMs - previousDelay, cancellationToken).ConfigureAwait(false);
                previousDelay = delayMs;

                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                bool ok = await Dispatcher.InvokeAsync(RefreshMonitorsAndApply, DispatcherPriority.Normal, cancellationToken);
                needsExtraRetry = !ok;
            }

            if (needsExtraRetry)
            {
                await Task.Delay(1500, cancellationToken).ConfigureAwait(false);
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                await Dispatcher.InvokeAsync(RefreshMonitorsAndApply, DispatcherPriority.Normal, cancellationToken);
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                await Dispatcher.InvokeAsync(
                    () =>
                    {
                        if (_controlPanelWindow is not { IsVisible: true })
                        {
                            ScheduleWorkingSetTrim();
                        }
                    },
                    DispatcherPriority.Background,
                    cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Nahrazeno novějším ScheduleReapply() nebo ukončením aplikace.
        }
    }

    private void CancelReapply()
    {
        if (_reapplyCts is null)
        {
            return;
        }

        _reapplyCts.Cancel();
        _reapplyCts.Dispose();
        _reapplyCts = null;
    }

    private void OnMonitorAdjustmentChanged(string deviceName, MonitorAdjustment adjustment)
    {
        if (_displayService is null || _stateController is null || _viewModel is null)
        {
            return;
        }

        _lastSunArcAdjustment = null;
        var updates = _stateController.SetAdjustment(deviceName, adjustment);
        _displayService.ApplyMany(updates, _stateController.IsExtendedRangeEnabled);
        _viewModel.SyncFromController(_stateController.GetAdjustment, _stateController.IsSynced);
        ScheduleSaveSettings();
    }

    private void OnSyncChanged(bool isSynced)
    {
        if (_displayService is null || _stateController is null || _viewModel is null)
        {
            return;
        }

        _lastSunArcAdjustment = null;
        string? sourceDevice = _activeMonitors.Count > 0 ? _activeMonitors[0].DeviceName : null;
        var updates = _stateController.SetSynced(isSynced, sourceDevice);
        if (updates.Count > 0)
        {
            _displayService.ApplyMany(updates, _stateController.IsExtendedRangeEnabled);
        }

        _viewModel.SyncFromController(_stateController.GetAdjustment, _stateController.IsSynced);
        ScheduleSaveSettings();
    }

    private void OnAlwaysOnTopChanged(bool isAlwaysOnTop)
    {
        if (_settings is null)
        {
            return;
        }

        _settings.AlwaysOnTopWidget = isAlwaysOnTop;
        if (isAlwaysOnTop)
        {
            CancelWorkingSetTrim();
        }

        if (isAlwaysOnTop || _controlPanelWindow is not null)
        {
            EnsureControlPanelWindow().ApplyPinMode(isAlwaysOnTop, _settings.WidgetLeft, _settings.WidgetTop);
        }

        ScheduleSaveSettings();
    }

    private void OnAutostartChanged(bool enabled)
    {
        if (_autostartService is null || _viewModel is null)
        {
            return;
        }

        try
        {
            _autostartService.SetEnabled(enabled, strings: _strings);
        }
        catch (Exception ex)
        {
            _viewModel.SetAutostartSilently(_autostartService.IsEnabled());
            _trayIconHost?.ShowInfoBalloon(_strings?.TrayAutostartTitle ?? "MonitorStick — Autostart", ex.Message);
        }
    }

    private void OnTrayToggleExtendedRangeRequested()
    {
        if (_gammaRangeState == GammaRangeState.PendingRestart)
        {
            OnRestartNowRequested();
            return;
        }

        OnExtendedRangeToggleRequested(_gammaRangeState == GammaRangeState.Locked);
    }

    private async void OnExtendedRangeToggleRequested(bool enable)
    {
        if (_isExiting
            || _isGammaRangeTransitionInProgress
            || _gammaRangeService is null
            || _stateController is null
            || _displayService is null
            || _viewModel is null
            || _settings is null)
        {
            return;
        }

        _isGammaRangeTransitionInProgress = true;
        _viewModel.SetGammaRangeBusy(true);
        try
        {
            // Uvolní aktuální WPF TwoWay setter, aby se i synchronní chyba (např. dotnet run) mohla vizuálně vrátit zpět.
            await Task.Yield();
            if (_isExiting || _gammaRangeService is null)
            {
                return;
            }

            GammaRangeChangeResult result = enable
                ? await _gammaRangeService.RequestUnlockAsync(_strings)
                : await _gammaRangeService.RequestLockAsync(_strings);

            if (_isExiting
                || _gammaRangeService is null
                || _stateController is null
                || _displayService is null
                || _viewModel is null
                || _settings is null)
            {
                return;
            }

            if (result.Status == GammaRangeChangeStatus.Succeeded)
            {
                _settings.PendingGammaUnlockUtc = enable
                    ? DateTimeOffset.UtcNow
                    : null;

                _gammaRangeState = _gammaRangeService.GetState(_settings.PendingGammaUnlockUtc);
                var clampedUpdates = _stateController.SetExtendedRangeEnabled(_gammaRangeState.IsExtendedActive());
                if (clampedUpdates.Count > 0)
                {
                    _lastSunArcAdjustment = null;
                    _displayService.ApplyMany(clampedUpdates, _stateController.IsExtendedRangeEnabled);
                }

                _viewModel.SetGammaRangeStateSilently(_gammaRangeState);
                _viewModel.SyncFromController(_stateController.GetAdjustment, _stateController.IsSynced);
                _trayIconHost?.UpdateGammaRangeState(_gammaRangeState);
                ScheduleSaveSettings();
                return;
            }

            _viewModel.SetGammaRangeStateSilently(_gammaRangeState);
            _trayIconHost?.UpdateGammaRangeState(_gammaRangeState);

            if (result.Status == GammaRangeChangeStatus.Failed)
            {
                string title = _strings?.TrayGammaRangeTitle ?? "MonitorStick — Brightness range";
                string message = result.ErrorMessage ?? _strings?.GammaRangeError ?? "Could not update the Windows brightness range setting.";
                _trayIconHost?.ShowInfoBalloon(title, message);
            }
        }
        catch (Exception)
        {
            if (!_isExiting)
            {
                _viewModel?.SetGammaRangeStateSilently(_gammaRangeState);
                _trayIconHost?.UpdateGammaRangeState(_gammaRangeState);
                string title = _strings?.TrayGammaRangeTitle ?? "MonitorStick — Brightness range";
                string message = _strings?.GammaRangeError ?? "Could not update the Windows brightness range setting.";
                _trayIconHost?.ShowInfoBalloon(title, message);
            }
        }
        finally
        {
            _isGammaRangeTransitionInProgress = false;
            if (!_isExiting)
            {
                _viewModel?.SetGammaRangeBusy(false);
            }
        }
    }

    private void OnRestartNowRequested()
    {
        if (_isExiting || _strings is null)
        {
            return;
        }

        MessageBoxResult confirm = _controlPanelWindow is { IsVisible: true } owner
            ? System.Windows.MessageBox.Show(
                owner,
                _strings.RestartConfirmMessage,
                _strings.RestartConfirmTitle,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No)
            : System.Windows.MessageBox.Show(
                _strings.RestartConfirmMessage,
                _strings.RestartConfirmTitle,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        FlushSaveSettings();
        if (!GammaRangeService.RequestSystemRestart())
        {
            _trayIconHost?.ShowInfoBalloon(_strings.TrayGammaRangeTitle, _strings.RestartFailedError);
        }
    }

    private void OnLanguageSelected(AppLanguage language)
    {
        if (_strings is null || _settings is null)
        {
            return;
        }

        _strings.Language = language;
        _settings.Language = AppLanguageHelper.ToCode(language);
        ScheduleSaveSettings();
    }

    private void OnWidgetPositionChanged(double left, double top)
    {
        if (_settings is null || !double.IsFinite(left) || !double.IsFinite(top))
        {
            return;
        }

        _settings.WidgetLeft = left;
        _settings.WidgetTop = top;
        ScheduleSaveSettings();
    }

    private void OnSunArcChanged(double progress)
    {
        if (_displayService is null || _stateController is null)
        {
            return;
        }

        double brightnessSpan = 100.0 - _stateController.MinBrightnessPercent;
        int brightness = (int)Math.Round(100.0 - progress * brightnessSpan);
        int warmth = (int)Math.Round(progress * 75.0);
        var adjustment = GammaRampCalculator.Clamp(new MonitorAdjustment(brightness, warmth), _stateController.IsExtendedRangeEnabled);

        if (_lastSunArcAdjustment == adjustment)
        {
            return;
        }

        _lastSunArcAdjustment = adjustment;
        var sunPreset = new Preset("sun-arc", "Sun", adjustment);
        var updates = _stateController.ApplyPreset(sunPreset);
        _displayService.ApplyMany(updates, _stateController.IsExtendedRangeEnabled);
        _viewModel?.SyncFromController(_stateController.GetAdjustment, _stateController.IsSynced, updateSunProgress: false);
        ScheduleSaveSettings();
    }

    private void OnPresetsChanged(IReadOnlyList<Preset> presets)
    {
        if (_settings is null)
        {
            return;
        }

        _settings.Presets = presets.ToList();
        _trayIconHost?.UpdatePresets(presets);
        ScheduleSaveSettings();
    }

    private void ApplyPreset(Preset preset)
    {
        if (_displayService is null || _stateController is null)
        {
            return;
        }

        _lastSunArcAdjustment = null;
        var updates = _stateController.ApplyPreset(preset);
        _displayService.ApplyMany(updates, _stateController.IsExtendedRangeEnabled);
        _viewModel?.SyncFromController(_stateController.GetAdjustment, _stateController.IsSynced);
        ScheduleSaveSettings();
    }

    private ControlPanelWindow EnsureControlPanelWindow()
    {
        if (_controlPanelWindow is not null)
        {
            return _controlPanelWindow;
        }

        _controlPanelWindow = new ControlPanelWindow(
            _viewModel!,
            onPresetSelected: ApplyPreset,
            onExitRequested: Shutdown,
            onWidgetPositionChanged: OnWidgetPositionChanged,
            onRestartNowRequested: OnRestartNowRequested,
            onHiddenToTray: ScheduleWorkingSetTrim);

        return _controlPanelWindow;
    }

    private void ToggleControlPanel()
    {
        if (_settings is null || _viewModel is null)
        {
            return;
        }

        if (_controlPanelWindow is { IsVisible: true } visibleWindow)
        {
            visibleWindow.Hide();
            ScheduleWorkingSetTrim();
            return;
        }

        if (_controlPanelWindow is not null
            && DateTime.UtcNow - _controlPanelWindow.LastDeactivatedUtc < TimeSpan.FromMilliseconds(250))
        {
            return;
        }

        CancelWorkingSetTrim();
        EnsureControlPanelWindow().ShowAsPopupOrWidget(_settings.WidgetLeft, _settings.WidgetTop);
    }

    private void ScheduleWorkingSetTrim()
    {
        if (_isExiting || _controlPanelWindow is { IsVisible: true } || _workingSetTrimTimer is null)
        {
            return;
        }

        _workingSetTrimTimer.Stop();
        _workingSetTrimTimer.Start();
    }

    private void CancelWorkingSetTrim()
    {
        _workingSetTrimTimer?.Stop();
    }

    private void OnWorkingSetTrimTick(object? sender, EventArgs e)
    {
        _workingSetTrimTimer?.Stop();
        TrimWorkingSet();
    }

    private void TrimWorkingSet()
    {
        if (_isExiting || _controlPanelWindow is { IsVisible: true })
        {
            return;
        }

        try
        {
            GC.Collect(2, GCCollectionMode.Optimized, blocking: false);
            using Process currentProcess = Process.GetCurrentProcess();
            Kernel32.SetProcessWorkingSetSize(currentProcess.Handle, new IntPtr(-1), new IntPtr(-1));
        }
        catch
        {
            // Trimování pracovní sady je jen best-effort optimalizace.
        }
    }

    private void ScheduleSaveSettings()
    {
        _hasPendingSave = true;
        if (_saveDebounceTimer is null)
        {
            FlushSaveSettings();
            return;
        }

        _saveDebounceTimer.Stop();
        _saveDebounceTimer.Start();
    }

    private void OnSaveDebounceTick(object? sender, EventArgs e)
    {
        _saveDebounceTimer?.Stop();
        FlushSaveSettings();
    }

    private void FlushSaveSettings()
    {
        if (!_hasPendingSave || _settingsStore is null || _stateController is null || _settings is null)
        {
            return;
        }

        try
        {
            _settings.IsSynced = _stateController.IsSynced;
            _settings.Monitors = new Dictionary<string, MonitorAdjustment>(
                _stateController.GetSnapshot(),
                StringComparer.OrdinalIgnoreCase);

            _settingsStore.Save(_settings, _stateController.IsExtendedRangeEnabled);
            _hasPendingSave = false;
        }
        catch
        {
            // Ukládání při ukončení nesmí zablokovat obnovení gamma ramp.
        }
    }

    private void SafeRestoreAll()
    {
        try
        {
            _displayService?.RestoreAll();
        }
        catch
        {
            // Bezpečnostní guard při ukončení nebo pádu.
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(ScheduleReapply);
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            Dispatcher.BeginInvoke(ScheduleReapply);
        }
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionUnlock
            or SessionSwitchReason.ConsoleConnect
            or SessionSwitchReason.RemoteConnect)
        {
            Dispatcher.BeginInvoke(ScheduleReapply);
        }
    }

    private void OnAppSessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        FlushSaveSettings();
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        SafeRestoreAll();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        SafeRestoreAll();
    }
}
