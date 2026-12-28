namespace HomeTuner.Core.Models;

/// <summary>How far the stream host of a channel is trusted.</summary>
public enum TrustLevel
{
    /// <summary>Host is on the trusted list, or was trusted by the user.</summary>
    Trusted,
    /// <summary>Named (or private network) host that is not on the list.</summary>
    Unverified,
    /// <summary>Bare public IP address, or a host the user blocked.</summary>
    Blocked,
}

/// <summary>A TV channel or radio station.</summary>
public sealed record Channel
{
    /// <summary>Display name.</summary>
    public required string Name { get; init; }
    /// <summary>Stream address.</summary>
    public required string Url { get; init; }
    /// <summary>Group or tag used for filtering.</summary>
    public string Group { get; init; } = "";
    /// <summary>Logo image address, if any.</summary>
    public string LogoUrl { get; init; } = "";
    /// <summary>EPG identifier from the playlist.</summary>
    public string TvgId { get; init; } = "";
    /// <summary>User-Agent header the stream needs.</summary>
    public string UserAgent { get; init; } = "";
    /// <summary>Referer header the stream needs.</summary>
    public string Referrer { get; init; } = "";
    /// <summary>Audio codec, known for radio stations only.</summary>
    public string Codec { get; init; } = "";
    /// <summary>Two letter country code from the playlist or directory, or empty.</summary>
    public string Country { get; init; } = "";
    /// <summary>True if a playlist lists the channel as English.</summary>
    public bool IsEnglish { get; init; }
    /// <summary>True for radio stations.</summary>
    public bool IsRadio { get; init; }
    /// <summary>Trust level of the stream host.</summary>
    public TrustLevel Trust { get; init; } = TrustLevel.Unverified;

    /// <summary>Lower case host name of <see cref="Url"/>, or an empty string.</summary>
    public string Host => Uri.TryCreate(Url, UriKind.Absolute, out var uri) ? uri.IdnHost.ToLowerInvariant() : "";
}
