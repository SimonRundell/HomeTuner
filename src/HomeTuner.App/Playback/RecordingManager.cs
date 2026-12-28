using HomeTuner.Core.Models;
using HomeTuner.Core.Scheduling;
using LibVLCSharp.Shared;

namespace HomeTuner.App.Playback;

/// <summary>One running recording.</summary>
/// <param name="Url">Address as stored (never one with a password in).</param>
/// <param name="Name">Name to show.</param>
/// <param name="ScheduleId">The timed recording that started it, if any.</param>
/// <param name="Service">The recorder.</param>
internal sealed record Recording(string Url, string Name, Guid? ScheduleId, RecordingService Service);

/// <summary>Runs up to <see cref="ScheduleRules.MaxAtOnce"/> recordings.</summary>
internal sealed class RecordingManager(LibVLC vlc)
{
    private readonly List<Recording> _active = [];
    private readonly List<Task> _closing = [];

    /// <summary>Recordings running now.</summary>
    public IReadOnlyList<Recording> Active => _active;

    /// <summary>Starts a recording.</summary>
    /// <param name="stored">Channel as stored.</param>
    /// <param name="playable">The same channel with its real address.</param>
    /// <returns>Null on success, otherwise the reason it could not start.</returns>
    public string? Start(Channel stored, Channel playable, string folder, TimeSpan? limit, Guid? scheduleId = null)
    {
        if (_active.Count >= ScheduleRules.MaxAtOnce) return "Two recordings are already running.";
        var service = new RecordingService(vlc);
        if (service.Start(playable, folder, limit) is { } problem) return problem;
        _active.Add(new Recording(stored.Url, stored.Name, scheduleId, service));
        return null;
    }

    /// <summary>Checks every recording and returns those that have ended, with why.</summary>
    public List<(Recording Recording, string Message)> Tick()
    {
        var ended = new List<(Recording, string)>();
        foreach (var recording in _active.ToList())
        {
            if (recording.Service.Tick() is not { } message) continue;
            _active.Remove(recording);
            _closing.Add(recording.Service.StopAsync());
            ended.Add((recording, message));
        }
        return ended;
    }

    /// <summary>Stops one recording.</summary>
    public Task StopAsync(Recording recording)
    {
        _active.Remove(recording);
        var task = recording.Service.StopAsync();
        _closing.Add(task);
        return task;
    }

    /// <summary>Stops everything. The task completes when every file is closed.</summary>
    public Task StopAllAsync()
    {
        foreach (var recording in _active.ToList()) _ = StopAsync(recording);
        return Task.WhenAll(_closing);
    }
}
