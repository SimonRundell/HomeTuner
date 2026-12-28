using HomeTuner.Core.Models;
using HomeTuner.Core.Recording;
using LibVLCSharp.Shared;

namespace HomeTuner.App.Playback;

/// <summary>Records one stream to disk with a second, hidden LibVLC player.</summary>
/// <remarks>Call <see cref="Tick"/> about once a second from the owner's thread.</remarks>
internal sealed class RecordingService(LibVLC vlc)
{
    private const int MaxReconnects = 3;
    private static readonly TimeSpan StallLimit = TimeSpan.FromSeconds(30);

    private MediaPlayer? _player;
    private string _folder = "";
    private string _path = "";
    private DateTime _started, _startedUtc, _lastGrowth;
    private TimeSpan? _limit;
    private long _lastLength;
    private int _part;
    private string _previousPath = "";
    private Task _closing = Task.CompletedTask;

    /// <summary>Channel being recorded, or null.</summary>
    public Channel? Current { get; private set; }

    /// <summary>Time since the recording began.</summary>
    public TimeSpan Elapsed => Current is null ? TimeSpan.Zero : DateTime.UtcNow - _startedUtc;

    /// <summary>Starts recording.</summary>
    /// <param name="channel">Stream to record.</param>
    /// <param name="folder">Destination folder, created if needed.</param>
    /// <param name="limit">Stop automatically after this long, or null.</param>
    /// <returns>Null on success, otherwise the reason it could not start.</returns>
    public string? Start(Channel channel, string folder, TimeSpan? limit)
    {
        if (Current is not null) return "A recording is already running.";
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return "The recording folder cannot be used: " + ex.Message;
        }
        if (FreeSpace(folder) < RecordingPlan.MinimumToStart) return "Less than 2 GB free on the recording drive.";

        (Current, _folder, _limit, _started, _part) = (channel, folder, limit, DateTime.Now, 0);
        _startedUtc = DateTime.UtcNow;
        StartPart();
        return null;
    }

    /// <summary>Checks time limit, disk space and stream health.</summary>
    /// <returns>A message if the recording has just ended by itself, otherwise null.</returns>
    public string? Tick()
    {
        if (Current is null || _player is null) return null;
        if (_limit is { } limit && Elapsed >= limit) return End("Recording finished.");
        if (FreeSpace(_folder) < RecordingPlan.MinimumToContinue) return End("Recording stopped: the drive is nearly full.");

        var length = File.Exists(_path) ? new FileInfo(_path).Length : 0;
        if (length > _lastLength) (_lastLength, _lastGrowth) = (length, DateTime.UtcNow);

        var dropped = _player.State is VLCState.Ended or VLCState.Error || DateTime.UtcNow - _lastGrowth > StallLimit;
        if (!dropped) return null;

        // A stream that is not live sends the same thing again on reconnecting. Keep one copy and finish.
        if (_player.State == VLCState.Ended && _part > 1 && RecordingPlan.IsSameRecording(_previousPath, _path))
        {
            var duplicate = _path;
            ClosePart();
            Current = null;
            _closing = _closing.ContinueWith(_ => File.Delete(duplicate), TaskScheduler.Default);
            return "Recording finished: the stream ended.";
        }
        if (_part > MaxReconnects) return End("Recording stopped: the stream kept dropping.");
        ClosePart();
        _previousPath = _path;
        StartPart();
        return null;
    }

    /// <summary>Stops recording. The task completes when the file is closed.</summary>
    public Task StopAsync()
    {
        ClosePart();
        Current = null;
        return _closing;
    }

    private string End(string message)
    {
        var saved = File.Exists(_path) && new FileInfo(_path).Length > 0 || _part > 1;
        _ = StopAsync();
        return saved ? message : "Nothing was recorded: the stream did not deliver any data.";
    }

    private void StartPart()
    {
        _part++;
        _path = RecordingPlan.NextPath(_folder, Current!, _started, _part);
        (_lastLength, _lastGrowth) = (0, DateTime.UtcNow);
        File.Create(_path).Dispose(); // claims the name, so a second recording cannot choose it
        using var media = MediaFactory.Create(vlc, Current!);
        media.AddOption(RecordingPlan.SoutOption(_path, Current!));
        media.AddOption(":sout-all");
        media.AddOption(":sout-keep");
        _player = new MediaPlayer(media);
        _player.Play();
    }

    private void ClosePart()
    {
        if (_player is not { } player) return;
        var path = _path;
        _player = null;
        var previous = _closing;
        _closing = Task.Run(async () =>
        {
            await previous;
            player.Stop();
            player.Dispose();
            if (File.Exists(path) && new FileInfo(path).Length == 0) File.Delete(path);
        });
    }

    private static long FreeSpace(string folder)
    {
        try
        {
            return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return long.MaxValue; // network shares cannot be measured this way
        }
    }
}
