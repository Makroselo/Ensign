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
    private const int PollIntervalSeconds = 2;
    private const int PingTimeoutMs = 800;
    private const int OfflineVerifyDelayMs = 500;

    private readonly AudioService _audio;
    private readonly Func<AppSettings> _getSettings;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _networkCheckLock = new(1, 1);

    private bool _isOnline;

    private bool _hasBattery;
    private bool _isPluggedIn;
    private bool _isBatteryEnough = true;
    private int _batteryPercent = 100;
    private string? _lastPowerLabel;

    private Task? _pollTask;

    public bool IsOnline => _isOnline;

    public string GetCurrentPowerLabel() =>
        !_hasBattery
            ? LocalizationService.Get("Power.DesktopAc")
            : _isPluggedIn
                ? LocalizationService.Format("Power.AcConnected", _batteryPercent)
                : LocalizationService.Format("Power.Battery", _batteryPercent);

    public event Action<bool>? NetworkStatusChanged;
    public event Action<string>? PowerStatusChanged;

    public SystemMonitorService(AudioService audio, Func<AppSettings> getSettings)
    {
        _audio = audio;
        _getSettings = getSettings;

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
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
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(PollIntervalSeconds));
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

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        TriggerImmediateNetworkCheck(delayMs: 50);
    }

    private void OnNetworkAddressChanged(object? sender, EventArgs e)
    {
        TriggerImmediateNetworkCheck(delayMs: 150);
    }

    private void TriggerImmediateNetworkCheck(int delayMs)
    {
        if (_cts.IsCancellationRequested)
            return;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delayMs, _cts.Token);
                await CheckNetworkTransitionAsync();
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
            }
        });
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
        try
        {
            await _networkCheckLock.WaitAsync(_cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            var settings = _getSettings();
            bool currentOnline = await CheckInternetAsync();

            if (currentOnline == _isOnline)
                return;

            if (currentOnline)
            {
                _isOnline = true;
                NetworkStatusChanged?.Invoke(true);

                if (settings.InternetMonitorEnabled)
                    _audio.EnqueueEventSound(settings, SystemEventsKeys.NetworkRestored);
                return;
            }

            // If OS reports no active network adapter at all, confirm immediately without extra ping delay.
            if (NetworkInterface.GetIsNetworkAvailable())
            {
                await Task.Delay(OfflineVerifyDelayMs, _cts.Token);
                if (await CheckInternetAsync())
                    return;
            }

            _isOnline = false;
            NetworkStatusChanged?.Invoke(false);

            if (settings.InternetMonitorEnabled)
                _audio.EnqueueEventSound(settings, SystemEventsKeys.NetworkLost);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _networkCheckLock.Release();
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
            ? LocalizationService.Get("Power.DesktopAc")
            : newPluggedIn
                ? LocalizationService.Format("Power.AcConnected", _batteryPercent)
                : LocalizationService.Format("Power.Battery", _batteryPercent);

        if (!string.Equals(label, _lastPowerLabel, StringComparison.Ordinal))
        {
            _lastPowerLabel = label;
            PowerStatusChanged?.Invoke(label);
        }
    }

    private static async Task<bool> CheckInternetAsync()
    {
        if (!NetworkInterface.GetIsNetworkAvailable())
            return false;

        var p1 = PingHostAsync("1.1.1.1", PingTimeoutMs);
        var p2 = PingHostAsync("8.8.8.8", PingTimeoutMs);

        var first = await Task.WhenAny(p1, p2);
        if (await first)
            return true;

        var second = first == p1 ? p2 : p1;
        return await second;
    }

    private static async Task<bool> PingHostAsync(string host, int timeoutMs)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, timeoutMs);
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
        NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;

        _cts.Cancel();
        try { _pollTask?.Wait(500); } catch { }
        _cts.Dispose();
        _networkCheckLock.Dispose();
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
