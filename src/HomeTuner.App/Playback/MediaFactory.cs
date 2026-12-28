using HomeTuner.Core.Models;
using LibVLCSharp.Shared;

namespace HomeTuner.App.Playback;

/// <summary>Builds LibVLC media objects with the request headers a stream needs.</summary>
internal static class MediaFactory
{
    /// <summary>Creates media for a channel. The caller disposes it.</summary>
    public static Media Create(LibVLC vlc, Channel channel)
    {
        var media = new Media(vlc, new Uri(channel.Url));
        media.AddOption(":network-caching=1500");
        if (channel.UserAgent.Length > 0) media.AddOption($":http-user-agent={channel.UserAgent}");
        if (channel.Referrer.Length > 0) media.AddOption($":http-referrer={channel.Referrer}");
        return media;
    }
}
