using System.Text.RegularExpressions;
using HomeTuner.Core.Models;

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
    /// <returns>Channels in playlist order, without adult entries.</returns>
    public static List<Channel> Parse(TextReader reader)
    {
        var result = new List<Channel>();
        Channel? pending = null;
        while (reader.ReadLine() is { } raw)
        {
            var line = raw.Trim();
            if (line.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase))
            {
                pending = ParseInfo(line);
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
                if (Uri.TryCreate(line, UriKind.Absolute, out var uri)
                    && AllowedSchemes.Contains(uri.Scheme) && !IsAdult(pending))
                {
                    result.Add(pending with { Url = line });
                }
                pending = null;
            }
        }
        return result;
    }

    private static Channel ParseInfo(string line)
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
            UserAgent = Get("http-user-agent"),
            Referrer = Get("http-referrer"),
        };
    }

    private static bool IsAdult(Channel channel) =>
        channel.Group.Split(';').Any(g => g.Trim().Equals("XXX", StringComparison.OrdinalIgnoreCase)
                                       || g.Trim().Equals("Adult", StringComparison.OrdinalIgnoreCase))
        || channel.Name.Contains("xxx", StringComparison.OrdinalIgnoreCase)
        || channel.Name.Contains("porn", StringComparison.OrdinalIgnoreCase);
}
