using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Ensign.Models;

namespace Ensign.Services;

public enum AudioPreviewState
{
    Idle,
    Queued,
    Playing
}

/// <summary>
/// Non-blocking sequential audio playback queue supporting .wav, .mp3, .m4a, and .wma files.
/// </summary>
public sealed class AudioService : IDisposable
{
    private readonly StorageService _storage;
    private readonly Channel<(string Path, double Volume, string? PreviewKey)> _queue =
        Channel.CreateUnbounded<(string, double, string?)>();
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _workerTask;
    private readonly object _stateLock = new();
    private readonly List<string> _queuedPreviewKeys = new();
    private readonly HashSet<string> _cancelledPreviewKeys = new(StringComparer.OrdinalIgnoreCase);

    private string? _currentPreviewKey;
    private CancellationTokenSource? _currentItemCts;

    public event Action? PreviewStateChanged;

    public AudioService(StorageService storage)
    {
        _storage = storage;
        _workerTask = Task.Run(ProcessQueueAsync);
    }

    public AudioPreviewState GetPreviewState(string previewKey)
    {
        lock (_stateLock)
        {
            if (string.Equals(_currentPreviewKey, previewKey, StringComparison.OrdinalIgnoreCase))
                return AudioPreviewState.Playing;

            if (_queuedPreviewKeys.Any(k => string.Equals(k, previewKey, StringComparison.OrdinalIgnoreCase)))
                return AudioPreviewState.Queued;

            return AudioPreviewState.Idle;
        }
    }

    public bool EnqueueEventSound(AppSettings settings, string eventKey)
    {
        var path = ResolveAudioPath(settings, eventKey);
        if (path is null)
            return false;

        _queue.Writer.TryWrite((path, Math.Clamp(settings.Volume, 0.0, 1.0), null));
        return true;
    }

    public bool EnqueuePreviewSound(AppSettings settings, string previewKey)
    {
        var path = ResolveAudioPath(settings, previewKey);
        if (path is null)
            return false;

        lock (_stateLock)
        {
            if (string.Equals(_currentPreviewKey, previewKey, StringComparison.OrdinalIgnoreCase) ||
                _queuedPreviewKeys.Any(k => string.Equals(k, previewKey, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            _cancelledPreviewKeys.Remove(previewKey);
            _queuedPreviewKeys.Add(previewKey);
        }

        PreviewStateChanged?.Invoke();
        _queue.Writer.TryWrite((path, Math.Clamp(settings.Volume, 0.0, 1.0), previewKey));
        return true;
    }

    public void StopPreview(string previewKey)
    {
        CancellationTokenSource? ctsToCancel = null;
        bool changed = false;

        lock (_stateLock)
        {
            if (string.Equals(_currentPreviewKey, previewKey, StringComparison.OrdinalIgnoreCase))
            {
                ctsToCancel = _currentItemCts;
            }
            else if (_queuedPreviewKeys.RemoveAll(k => string.Equals(k, previewKey, StringComparison.OrdinalIgnoreCase)) > 0)
            {
                _cancelledPreviewKeys.Add(previewKey);
                changed = true;
            }
        }

        ctsToCancel?.Cancel();
        if (changed)
            PreviewStateChanged?.Invoke();
    }

    public void EnqueueFile(string filePath, double volume = 1.0)
    {
        if (File.Exists(filePath))
        {
            _queue.Writer.TryWrite((filePath, Math.Clamp(volume, 0.0, 1.0), null));
        }
    }

    public async Task PlayEventAsync(AppSettings settings, string eventKey, TimeSpan? maxDuration = null)
    {
        var path = ResolveAudioPath(settings, eventKey);
        if (path is null)
            return;

        try
        {
            if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            {
                await Task.Run(() =>
                {
                    using var player = new SoundPlayer(path);
                    player.PlaySync();
                });
                return;
            }

            using var cts = new CancellationTokenSource(maxDuration ?? TimeSpan.FromSeconds(10));
            await PlayViaMediaPlayerAsync(path, Math.Clamp(settings.Volume, 0.0, 1.0), cts.Token);
        }
        catch
        {
            // Ignore audio device errors during shutdown.
        }
    }

    public void PlayBlocking(AppSettings settings, string eventKey)
    {
        var path = ResolveAudioPath(settings, eventKey);
        if (path is null)
            return;

        try
        {
            if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            {
                using var player = new SoundPlayer(path);
                player.PlaySync();
                return;
            }

            var dispatcher = Application.Current?.Dispatcher;
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            var playTask = PlayViaMediaPlayerAsync(path, Math.Clamp(settings.Volume, 0.0, 1.0), cts.Token);

            if (dispatcher is not null && dispatcher.CheckAccess())
            {
                var frame = new System.Windows.Threading.DispatcherFrame();
                playTask.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
                System.Windows.Threading.Dispatcher.PushFrame(frame);
                return;
            }

            playTask.GetAwaiter().GetResult();
        }
        catch
        {
            // Ignore audio device errors during shutdown.
        }
    }

    public bool EnqueueNamedSound(AppSettings settings, string fileName)
    {
        var path = ResolveFilePath(settings, fileName);
        if (path is null)
            return false;

        _queue.Writer.TryWrite((path, Math.Clamp(settings.Volume, 0.0, 1.0), null));
        return true;
    }

    public string? ResolveAudioPath(AppSettings settings, string eventKey)
    {
        if (!settings.EventVoices.TryGetValue(eventKey, out var fileName) || string.IsNullOrWhiteSpace(fileName) || fileName == "-")
            return null;

        return ResolveFilePath(settings, fileName);
    }

    private string? ResolveFilePath(AppSettings settings, string fileName)
    {

        var packDir = _storage.GetPackAudioDirectory(settings.ActivePackId);
        var packFile = Path.Combine(packDir, fileName);
        if (File.Exists(packFile))
            return packFile;

        var rootFile = Path.Combine(_storage.AudioRootPath, fileName);
        if (File.Exists(rootFile))
            return rootFile;

        // Fallback: search packDir first, then all of AudioRootPath ignoring '-' vs '_' differences.
        var normalizedTarget = NormalizeName(Path.GetFileNameWithoutExtension(fileName));

        if (Directory.Exists(packDir))
        {
            foreach (var candidate in Directory.EnumerateFiles(packDir, "*.*", SearchOption.AllDirectories))
            {
                if (NormalizeName(Path.GetFileNameWithoutExtension(candidate)) == normalizedTarget)
                    return candidate;
            }
        }

        if (Directory.Exists(_storage.AudioRootPath))
        {
            foreach (var candidate in Directory.EnumerateFiles(_storage.AudioRootPath, "*.*", SearchOption.AllDirectories))
            {
                if (NormalizeName(Path.GetFileNameWithoutExtension(candidate)) == normalizedTarget)
                    return candidate;
            }
        }

        return null;
    }

    private static string NormalizeName(string name) =>
        name.Replace('_', '-').Replace(" ", "-").ToLowerInvariant();

    private async Task ProcessQueueAsync()
    {
        try
        {
            await foreach (var (path, volume, previewKey) in _queue.Reader.ReadAllAsync(_cts.Token))
            {
                CancellationTokenSource? itemCts = null;
                if (previewKey is not null)
                {
                    lock (_stateLock)
                    {
                        if (_cancelledPreviewKeys.Remove(previewKey))
                            continue;

                        _queuedPreviewKeys.RemoveAll(k => string.Equals(k, previewKey, StringComparison.OrdinalIgnoreCase));
                        _currentPreviewKey = previewKey;
                        _currentItemCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                        itemCts = _currentItemCts;
                    }

                    PreviewStateChanged?.Invoke();
                }

                var itemCt = itemCts?.Token ?? _cts.Token;
                try
                {
                    if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                    {
                        using var player = new SoundPlayer(path);
                        using var reg = itemCt.Register(() =>
                        {
                            try { player.Stop(); } catch { }
                        });
                        await Task.Run(() => player.PlaySync(), CancellationToken.None);
                    }
                    else
                    {
                        await PlayViaMediaPlayerAsync(path, volume, itemCt);
                    }
                }
                catch
                {
                    // Ignore corrupted or unsupported audio files.
                }
                finally
                {
                    if (previewKey is not null)
                    {
                        lock (_stateLock)
                        {
                            _currentPreviewKey = null;
                            _currentItemCts?.Dispose();
                            _currentItemCts = null;
                        }

                        PreviewStateChanged?.Invoke();
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static async Task PlayViaMediaPlayerAsync(string path, double volume, CancellationToken ct)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted)
            return;

        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        MediaPlayer? activePlayer = null;

        await dispatcher.InvokeAsync(() =>
        {
            var player = new MediaPlayer
            {
                Volume = volume
            };
            activePlayer = player;

            void Cleanup()
            {
                player.MediaOpened -= OnOpened;
                player.MediaEnded -= OnEnded;
                player.MediaFailed -= OnFailed;
                player.Close();
                activePlayer = null;
            }

            void OnOpened(object? s, EventArgs e)
            {
                player.Play();
            }

            void OnEnded(object? s, EventArgs e)
            {
                Cleanup();
                tcs.TrySetResult(true);
            }

            void OnFailed(object? s, ExceptionEventArgs e)
            {
                Cleanup();
                tcs.TrySetResult(false);
            }

            player.MediaOpened += OnOpened;
            player.MediaEnded += OnEnded;
            player.MediaFailed += OnFailed;
            player.Open(new Uri(path, UriKind.Absolute));
        });

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            await tcs.Task.WaitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException)
        {
            await dispatcher.InvokeAsync(() =>
            {
                activePlayer?.Stop();
                activePlayer?.Close();
                activePlayer = null;
            });
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _queue.Writer.TryComplete();
        try { _workerTask.Wait(500); } catch { }
        _cts.Dispose();
    }
}
