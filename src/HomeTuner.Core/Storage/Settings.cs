namespace HomeTuner.Core.Storage;

/// <summary>One playlist source.</summary>
public sealed class PlaylistSource
{
    /// <summary>Friendly name.</summary>
    public string Name { get; set; } = "";
    /// <summary>Web address or local file path.</summary>
    public string Url { get; set; } = "";
    /// <summary>Groups to keep. Empty keeps every group.</summary>
    public List<string> Groups { get; set; } = [];
    /// <summary>Whether the playlist is loaded.</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>Contents of .config.json.</summary>
public sealed class AppConfig
{
    /// <summary>Playlists to load.</summary>
    public List<PlaylistSource> Playlists { get; set; } = [];
    /// <summary>ISO country code for the radio search.</summary>
    public string RadioCountryCode { get; set; } = "GB";
    /// <summary>Folder for recordings. Empty means Videos\HomeTuner.</summary>
    public string RecordingFolder { get; set; } = "";
    /// <summary>Age in hours after which a cached playlist is downloaded again.</summary>
    public int RefreshHours { get; set; } = 24;
}

/// <summary>Things the app remembers between runs.</summary>
public sealed class UserData
{
    /// <summary>Favourite channels.</summary>
    public List<Models.Channel> Favourites { get; set; } = [];
    /// <summary>Recently watched, newest first.</summary>
    public List<Models.Channel> Recent { get; set; } = [];
    /// <summary>Hosts the user trusts.</summary>
    public HashSet<string> TrustedHosts { get; set; } = [];
    /// <summary>Hosts the user blocked.</summary>
    public HashSet<string> BlockedHosts { get; set; } = [];
    /// <summary>Show unverified channels.</summary>
    public bool ShowUnverified { get; set; }
    /// <summary>Volume from 0 to 100.</summary>
    public int Volume { get; set; } = 80;

    /// <summary>Puts a channel at the top of the recent list, keeping at most 20.</summary>
    public void AddRecent(Models.Channel channel)
    {
        Recent.RemoveAll(c => c.Url == channel.Url);
        Recent.Insert(0, channel);
        if (Recent.Count > 20) Recent.RemoveRange(20, Recent.Count - 20);
    }

    /// <summary>Adds or removes a favourite.</summary>
    public void ToggleFavourite(Models.Channel channel)
    {
        if (Favourites.RemoveAll(c => c.Url == channel.Url) == 0) Favourites.Add(channel);
    }
}
