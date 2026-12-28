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
    /// <summary>Every channel on this playlist is in English.</summary>
    public bool English { get; set; }
    /// <summary>Groups on this playlist whose channels are taken to be in English.</summary>
    public List<string> EnglishGroups { get; set; } = [];
    /// <summary>Whether the playlist is loaded.</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>One XMLTV guide file.</summary>
public sealed class GuideSource
{
    /// <summary>Name, unique among sources.</summary>
    public string Name { get; set; } = "";
    /// <summary>Web address or file path.</summary>
    public string Url { get; set; } = "";
    /// <summary>Country the guide covers, or empty.</summary>
    public string Country { get; set; } = "";
    /// <summary>Whether the guide is loaded.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>Set for an account's guide, whose address holds a password.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Private { get; set; }
    /// <summary>Name safe to show in messages.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string Label { get => _label ?? Name; set => _label = value; }
    private string? _label;
}

/// <summary>Contents of .config.json.</summary>
public sealed class AppConfig
{
    /// <summary>Playlists to load.</summary>
    public List<PlaylistSource> Playlists { get; set; } = [];
    /// <summary>TV guide files.</summary>
    public List<GuideSource> Guides { get; set; } = [];
    /// <summary>ISO country code for the radio search. Empty searches worldwide.</summary>
    public string RadioCountryCode { get; set; } = "";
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
    /// <summary>Show English channels and stations only.</summary>
    public bool EnglishOnly { get; set; } = true;
    /// <summary>Show only channels on trusted hosts.</summary>
    public bool TrustedOnly { get; set; }
    /// <summary>Radio country chosen in the window. Null means the configured one.</summary>
    public string? RadioCountry { get; set; }
    /// <summary>Guide channels picked by hand: playlist channel key to guide channel key.</summary>
    public Dictionary<string, string> GuideOverrides { get; set; } = [];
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
