using HomeTuner.Core.Models;
using LibVLCSharp.Shared;

namespace HomeTuner.App.Playback;

/// <summary>Plays channels and local files.</summary>
/// <remarks>
/// LibVLC calls that can block run in order on a background task. <see cref="StateChanged"/>
/// is raised on a LibVLC thread, so handlers must post to the UI thread and not call back directly.
/// </remarks>
internal sealed class PlaybackService
{
    private readonly LibVLC _vlc;
    private Task _queue = Task.CompletedTask;

    public PlaybackService(LibVLC vlc)
    {
        _vlc = vlc;
        Player = new MediaPlayer(vlc) { EnableKeyInput = false, EnableMouseInput = false };
        Player.Opening += (_, _) => StateChanged?.Invoke(VLCState.Opening);
        Player.Playing += (_, _) => StateChanged?.Invoke(VLCState.Playing);
        Player.Stopped += (_, _) => StateChanged?.Invoke(VLCState.Stopped);
        Player.EndReached += (_, _) => StateChanged?.Invoke(VLCState.Ended);
        Player.EncounteredError += (_, _) => StateChanged?.Invoke(VLCState.Error);
    }

    /// <summary>The LibVLC player shown in the video view.</summary>
    public MediaPlayer Player { get; }

    /// <summary>Raised when the player changes state.</summary>
    public event Action<VLCState>? StateChanged;

    /// <summary>True while something is opening or playing.</summary>
    public bool IsActive => Player.State is VLCState.Opening or VLCState.Buffering or VLCState.Playing or VLCState.Paused;

    public void Play(Channel channel) => Enqueue(() =>
    {
        using var media = MediaFactory.Create(_vlc, channel);
        Player.Play(media);
    });

    public void PlayFile(string path) => Enqueue(() =>
    {
        using var media = new Media(_vlc, path, FromType.FromPath);
        Player.Play(media);
    });

    /// <summary>Some station addresses are small playlists. Plays the first entry of one.</summary>
    /// <returns>True if there was an entry to play.</returns>
    public bool PlaySubItem()
    {
        using var media = Player.Media;
        using var items = media?.SubItems;
        if (items is null || items.Count == 0) return false;
        var first = items[0]!;
        Enqueue(() =>
        {
            using (first) Player.Play(first);
        });
        return true;
    }

    public Task StopAsync()
    {
        Enqueue(Player.Stop);
        return _queue;
    }

    private void Enqueue(Action action) =>
        _queue = _queue.ContinueWith(_ => action(), CancellationToken.None,
            TaskContinuationOptions.None, TaskScheduler.Default);
}
