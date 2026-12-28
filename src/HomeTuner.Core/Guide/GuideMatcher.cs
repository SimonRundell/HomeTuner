using System.Text;
using System.Text.RegularExpressions;
using HomeTuner.Core.Models;
using HomeTuner.Core.Playlists;
using HomeTuner.Core.Xtream;

namespace HomeTuner.Core.Guide;

/// <summary>Pairs playlist channels with guide channels: by the user's choice, then code, then name.</summary>
public sealed partial class GuideMatcher
{
    private readonly Dictionary<string, GuideChannel> _byKey = [];
    private readonly Dictionary<(string Source, string Id), GuideChannel> _bySourceId = [];
    private readonly Dictionary<string, GuideChannel> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Country, string Name), GuideChannel> _byCountryName = [];
    private readonly Dictionary<string, List<GuideChannel>> _byName = [];

    /// <param name="channels">Guide channels, the preferred sources first.</param>
    public GuideMatcher(IEnumerable<GuideChannel> channels)
    {
        var all = channels.ToList();
        Channels = all;
        foreach (var channel in all)
        {
            _byKey.TryAdd(channel.Key, channel);
            _bySourceId.TryAdd((channel.Source, channel.Id), channel);
            _byId.TryAdd(channel.Id, channel);
        }
        // Display names first, so that a name made from an id never displaces a real one.
        foreach (var channel in all)
            foreach (var name in channel.Names) Index(channel, name);
        foreach (var channel in all)
        {
            var dot = channel.Id.LastIndexOf('.');
            Index(channel, (dot > 0 ? channel.Id[..dot] : channel.Id).Replace('.', ' '));
        }
    }

    /// <summary>All guide channels.</summary>
    public IReadOnlyList<GuideChannel> Channels { get; }

    /// <summary>Identifies a playlist channel in the user's saved choices.</summary>
    public static string ChannelKey(Channel channel) =>
        channel.TvgId.Length > 0 ? channel.TvgId : channel.Name + "|" + channel.Country;

    /// <summary>Returns the guide channel for a playlist channel, or null.</summary>
    /// <param name="channel">Playlist channel.</param>
    /// <param name="overrides">Guide keys the user picked, by <see cref="ChannelKey"/>.</param>
    public GuideChannel? Match(Channel channel, IReadOnlyDictionary<string, string> overrides)
    {
        if (channel.IsRadio) return null;
        if (overrides.TryGetValue(ChannelKey(channel), out var key) && _byKey.TryGetValue(key, out var chosen))
            return chosen;
        // An account's channels are described best by the account's own guide.
        if (channel.TvgId.Length > 0 && XtreamAddress.TryParse(channel.Url, out var account, out _)
            && _bySourceId.TryGetValue(("xtream:" + account, channel.TvgId), out var own))
            return own;
        if (channel.TvgId.Length > 0
            && (_byId.TryGetValue(channel.TvgId, out var found) || _byId.TryGetValue(M3uParser.BaseId(channel.TvgId), out found)))
            return found;
        var name = Normalise(channel.Name);
        if (name.Length == 0) return null;
        if (channel.Country.Length > 0)
            return _byCountryName.GetValueOrDefault((channel.Country, name))
                ?? _byCountryName.GetValueOrDefault(("", name));
        // With no country to go on, only an unambiguous name will do.
        return _byName.TryGetValue(name, out var list) && list.Count == 1 ? list[0] : null;
    }

    [GeneratedRegex(@"\([^)]*\)|\[[^\]]*\]")]
    private static partial Regex Notes();

    [GeneratedRegex(@"\b(hd|sd|fhd|uhd|4k)\b")]
    private static partial Regex Quality();

    /// <summary>Lower case letters and digits only, without quality notes. "+1" is kept.</summary>
    public static string Normalise(string name)
    {
        var text = Notes().Replace(name.ToLowerInvariant(), " ").Replace("+1", " plus1").Replace("&", " and ");
        text = Quality().Replace(text, " ");
        var result = new StringBuilder();
        foreach (var c in text)
            if (char.IsLetterOrDigit(c)) result.Append(c);
        return result.ToString();
    }

    private void Index(GuideChannel channel, string name)
    {
        var key = Normalise(name);
        if (key.Length == 0) return;
        _byCountryName.TryAdd((channel.Country, key), channel);
        if (!_byName.TryGetValue(key, out var list)) _byName[key] = list = [];
        if (!list.Contains(channel)) list.Add(channel);
    }
}
