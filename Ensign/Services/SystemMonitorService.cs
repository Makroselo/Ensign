using System;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Ensign.Models;
using Microsoft.Win32;

namespace Ensign.Services;

/// <summary>
/// Monitors internet connectivity, battery/AC power state, and Windows session lock events.
/// </summary>
public sealed class SystemMonitorService : IDisposable
{
    private const int DisconnectDebounceTicks = 3;

    private readonly AudioService _audio;
    private readonly Func<AppSettings> _getSettings;
    private readonly CancellationTokenSource _cts = new();

    private bool _isOnline;
    private int _offlineDebounce = DisconnectDebounceTicks;

    private bool _hasBattery;
    private bool _isPluggedIn;
    private bool _isBatteryEnough = true;
    private int _batteryPercent = 100;

    private Task? _pollTask;

    public event Action<bool>? NetworkStatusChanged;
    public event Action<string>? PowerStatusChanged;

    public SystemMonitorService(AudioService audio, Func<AppSettings> getSettings)
    {
        _audio = audio;
        _getSettings = getSettings;

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
    }

    public async Task StartAsync()
    {
        ReadPowerState(notifyAudio: false);
        _isOnline = await CheckInternetAsync();
        NetworkStatusChanged?.Invoke(_isOnline);

        var settings = _getSettings();
        if (settings.StartupInternetCheck)
        {
            bool playedEasterEgg = _isOnline &&
                                   string.Equals(settings.ActivePackId, PresetIds.Cyclops, StringComparison.OrdinalIgnoreCase) &&
                                   Random.Shared.Next(100) < 5 &&
                                   _audio.EnqueueNamedSound(settings, "You_re_the_best_pilot_on_the_planet.mp3");

            if (!playedEasterEgg)
            {
                _audio.EnqueueEventSound(settings, _isOnline ? SystemEventsKeys.StartupOnline : SystemEventsKeys.StartupOffline);
            }
        }

        if (_hasBattery && settings.BatteryStartupLowEnabled && !_isBatteryEnough)
        {
            _audio.EnqueueEventSound(settings, SystemEventsKeys.BatteryStartupLow);
        }

        _pollTask = Task.Run(() => PollLoopAsync(_cts.Token));
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(token))
            {
                ReadPowerState(notifyAudio: true);
                await CheckNetworkTransitionAsync();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (_cts.IsCancellationRequested)
            return;

        await CheckNetworkTransitionAsync();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.StatusChange)
        {
            ReadPowerState(notifyAudio: true);
        }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock)
        {
            var settings = _getSettings();
            if (settings.ScreenLockEnabled)
            {
                _audio.EnqueueEventSound(settings, SystemEventsKeys.ScreenLock);
            }
        }
    }

    private async Task CheckNetworkTransitionAsync()
    {
        var settings = _getSettings();
        bool currentOnline = await CheckInternetAsync();

        if (currentOnline == _isOnline)
        {
            _offlineDebounce = DisconnectDebounceTicks;
            return;
        }

        if (currentOnline)
        {
            _isOnline = true;
            _offlineDebounce = DisconnectDebounceTicks;
            NetworkStatusChanged?.Invoke(true);

            if (settings.InternetMonitorEnabled)
                _audio.EnqueueEventSound(settings, SystemEventsKeys.NetworkRestored);
        }
        else
        {
            if (_offlineDebounce > 0)
            {
                _offlineDebounce--;
                return;
            }

            _isOnline = false;
            NetworkStatusChanged?.Invoke(false);

            if (settings.InternetMonitorEnabled)
                _audio.EnqueueEventSound(settings, SystemEventsKeys.NetworkLost);
        }
    }

    public static bool HasSystemBattery()
    {
        return GetSystemPowerStatus(out var status) && status.BatteryFlag is not 128 and not 255;
    }

    private void ReadPowerState(bool notifyAudio)
    {
        if (!GetSystemPowerStatus(out var status))
            return;

        _hasBattery = status.BatteryFlag is not 128 and not 255;
        bool newPluggedIn = status.ACLineStatus == 1;
        _batteryPercent = status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : 100;

        var settings = _getSettings();
        bool newEnough = !_hasBattery || _batteryPercent >= settings.BatteryThreshold;

        if (!notifyAudio)
        {
            _isPluggedIn = newPluggedIn;
            _isBatteryEnough = newEnough;
        }
        else
        {
            if (_hasBattery && settings.BatteryLowEnabled && newEnough != _isBatteryEnough)
            {
                if (!newEnough)
                {
                    _audio.EnqueueEventSound(settings, SystemEventsKeys.BatteryLow);
                }
                _isBatteryEnough = newEnough;
            }

            if (_hasBattery && settings.PowerCableEnabled && newPluggedIn != _isPluggedIn)
            {
                if (newPluggedIn)
                {
                    _audio.EnqueueEventSound(settings, SystemEventsKeys.PowerPlugged);
                }
                else
                {
                    var key = newEnough
                        ? SystemEventsKeys.PowerUnpluggedNormal
                        : SystemEventsKeys.PowerUnpluggedEarly;
                    _audio.EnqueueEventSound(settings, key);
                }
                _isPluggedIn = newPluggedIn;
            }
        }

        var label = !_hasBattery
            ? "Güç: Masaüstü (AC)"
            : newPluggedIn
                ? $"Güç: AC Bağlı • %{_batteryPercent}"
                : $"Güç: Pil • %{_batteryPercent}";

        PowerStatusChanged?.Invoke(label);
    }

    private static async Task<bool> CheckInternetAsync()
    {
        if (!NetworkInterface.GetIsNetworkAvailable())
            return false;

        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync("1.1.1.1", 1200);
            return reply.Status == IPStatus.Success;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;

        _cts.Cancel();
        try { _pollTask?.Wait(500); } catch { }
        _cts.Dispose();
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }
}
