using System.Text.RegularExpressions;
using HomeTuner.Core.Models;
using HomeTuner.Core.Xtream;

namespace HomeTuner.Core.Playlists;

/// <summary>Reads extended M3U playlists.</summary>
/// <remarks>
/// Playlists come from strangers, so only network stream addresses are accepted and only the
/// User-Agent and Referer options are read. Nothing else is ever passed to the player.
/// </remarks>
public static partial class M3uParser
{
    private static readonly string[] AllowedSchemes = ["http", "https", "rtsp", "rtmp"];

    [GeneratedRegex("([A-Za-z0-9-]+)=\"([^\"]*)\"")]
    private static partial Regex AttributePattern();

    /// <summary>Parses playlist text.</summary>
    /// <param name="reader">Source of the playlist.</param>
    /// <param name="keepAdult">Keep adult entries. Only for the user's own list.</param>
    /// <param name="readRadio">Honour radio="true". Never set this for a public playlist,
    /// because radio stations bypass the trust filter.</param>
    /// <param name="allowAccounts">Accept account references. Only for files the app wrote itself.</param>
    /// <returns>Channels in playlist order.</returns>
    public static List<Channel> Parse(TextReader reader, bool keepAdult = false, bool readRadio = false,
        bool allowAccounts = false)
    {
        var result = new List<Channel>();
        Channel? pending = null;
        while (reader.ReadLine() is { } raw)
        {
            var line = raw.Trim();
            if (line.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase))
            {
                pending = ParseInfo(line, readRadio);
            }
            else if (line.StartsWith("#EXTVLCOPT:", StringComparison.OrdinalIgnoreCase) && pending is not null)
            {
                var option = line["#EXTVLCOPT:".Length..];
                var split = option.IndexOf('=');
                if (split < 0) continue;
                var value = option[(split + 1)..].Trim();
                pending = option[..split].Trim().ToLowerInvariant() switch
                {
                    "http-user-agent" => pending with { UserAgent = value },
                    "http-referrer" => pending with { Referrer = value },
                    _ => pending,
                };
            }
            else if (line.Length > 0 && line[0] != '#' && pending is not null)
            {
                if ((IsStreamAddress(line) || allowAccounts && XtreamAddress.IsReference(line)) && (keepAdult || !IsAdult(pending)))
                {
                    result.Add(pending with { Url = line });
                }
                pending = null;
            }
        }
        return result;
    }

    /// <summary>True for an absolute address the player is allowed to open.</summary>
    public static bool IsStreamAddress(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && AllowedSchemes.Contains(uri.Scheme);

    private static Channel ParseInfo(string line, bool readRadio)
    {
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var end = 0;
        foreach (Match match in AttributePattern().Matches(line))
        {
            attributes[match.Groups[1].Value] = match.Groups[2].Value;
            end = match.Index + match.Length;
        }
        // The name follows the first comma after the last quoted attribute.
        var comma = line.IndexOf(',', end);
        var name = comma < 0 ? "" : line[(comma + 1)..].Trim();
        string Get(string key) => attributes.GetValueOrDefault(key, "");
        if (name.Length == 0) name = Get("tvg-name");
        if (name.Length == 0) name = "(unnamed)";
        return new Channel
        {
            Name = name,
            Url = "",
            Group = Get("group-title"),
            LogoUrl = Get("tvg-logo"),
            TvgId = Get("tvg-id"),
            Country = CountryOf(Get("tvg-id"), Get("tvg-country")),
            UserAgent = Get("http-user-agent"),
            Referrer = Get("http-referrer"),
            Codec = Get("codec"),
            IsRadio = readRadio && Get("radio").Equals("true", StringComparison.OrdinalIgnoreCase),
        };
    }

    /// <summary>A tvg-id without its feed suffix, so that "A.uk@SD" matches "A.uk".</summary>
    public static string BaseId(string tvgId) => tvgId.Split('@')[0];

    /// <summary>True if a tvg-id names no feed, or only a picture quality.</summary>
    public static bool IsMainFeed(string tvgId) =>
        tvgId.Split('@') is [_] or [_, "SD" or "HD" or "FHD" or "4K" or ""];

    // tvg-id ends in the country, as in "BBCOne.uk@SD"; some lists give tvg-country instead.
    private static string CountryOf(string tvgId, string tvgCountry)
    {
        var id = BaseId(tvgId);
        var dot = id.LastIndexOf('.');
        var code = dot < 0 ? "" : Countries.Code(id[(dot + 1)..]);
        return code.Length > 0 ? code : Countries.Code(tvgCountry);
    }

    private static bool IsAdult(Channel channel) =>
        channel.Group.Split(';').Any(g => g.Trim().Equals("XXX", StringComparison.OrdinalIgnoreCase)
                                       || g.Trim().Equals("Adult", StringComparison.OrdinalIgnoreCase))
        || channel.Name.Contains("xxx", StringComparison.OrdinalIgnoreCase)
        || channel.Name.Contains("porn", StringComparison.OrdinalIgnoreCase);
}
