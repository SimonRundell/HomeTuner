using System.Text;
using HomeTuner.Core.Models;
using HomeTuner.Core.Xtream;

namespace HomeTuner.Core.Playlists;

/// <summary>The user's own channels and stations, kept in an M3U file.</summary>
/// <remarks>
/// Entries here were chosen by the user, so the trust filter does not apply to them. The player
/// still only accepts network stream addresses, as for any other playlist.
/// </remarks>
public sealed class MyList
{
    private readonly string _path;
    private readonly List<Channel> _items = [];

    /// <summary>Loads the list. A missing file gives an empty list.</summary>
    /// <param name="path">M3U file that holds the list.</param>
    /// <exception cref="IOException">The file exists but cannot be read.</exception>
    public MyList(string path)
    {
        _path = path;
        if (!File.Exists(path)) return;
        using var reader = new StreamReader(path);
        AddRange(M3uParser.Parse(reader, keepAdult: true, readRadio: true, allowAccounts: true));
    }

    /// <summary>Entries in the order they were added.</summary>
    public IReadOnlyList<Channel> Items => _items;

    /// <summary>True if an address is on the list.</summary>
    public bool Contains(string url) => _items.Any(c => c.Url == url);

    /// <summary>Adds an entry unless its address is already there or is not a stream address.</summary>
    /// <returns>True if it was added.</returns>
    public bool Add(Channel channel)
    {
        if (!IsUsable(channel.Url) || Contains(channel.Url)) return false;
        _items.Add(channel with { Trust = TrustLevel.Trusted });
        return true;
    }

    /// <summary>Replaces the entry that has <paramref name="url"/>, keeping its place.</summary>
    /// <returns>False if there is no such entry, or the new address is unusable or already used.</returns>
    public bool Replace(string url, Channel channel)
    {
        var index = _items.FindIndex(c => c.Url == url);
        if (index < 0 || !IsUsable(channel.Url)) return false;
        if (channel.Url != url && Contains(channel.Url)) return false;
        _items[index] = channel with { Trust = TrustLevel.Trusted };
        return true;
    }

    /// <summary>Removes the entry with an address.</summary>
    public void Remove(string url) => _items.RemoveAll(c => c.Url == url);

    /// <summary>Adds the entries of an M3U file.</summary>
    /// <returns>How many were new.</returns>
    public int Import(string path)
    {
        using var reader = new StreamReader(path);
        return AddRange(M3uParser.Parse(reader, readRadio: true));
    }

    /// <summary>Saves through a temporary file so a crash cannot leave half a list.</summary>
    public void Save()
    {
        var text = new StringBuilder("#EXTM3U\n");
        foreach (var c in _items)
        {
            text.Append("#EXTINF:-1");
            Attribute(text, "tvg-id", c.TvgId);
            Attribute(text, "tvg-logo", c.LogoUrl);
            Attribute(text, "group-title", c.Group);
            Attribute(text, "codec", c.Codec);
            Attribute(text, "radio", c.IsRadio ? "true" : "");
            text.Append(',').Append(Clean(c.Name)).Append('\n');
            if (c.UserAgent.Length > 0) text.Append("#EXTVLCOPT:http-user-agent=").Append(OneLine(c.UserAgent)).Append('\n');
            if (c.Referrer.Length > 0) text.Append("#EXTVLCOPT:http-referrer=").Append(OneLine(c.Referrer)).Append('\n');
            text.Append(c.Url).Append('\n');
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, text.ToString());
        File.Move(temp, _path, overwrite: true);
    }

    private static bool IsUsable(string url) => M3uParser.IsStreamAddress(url) || XtreamAddress.IsReference(url);

    private int AddRange(IEnumerable<Channel> channels)
    {
        var seen = _items.Select(c => c.Url).ToHashSet();
        var before = _items.Count;
        _items.AddRange(channels.Where(c => seen.Add(c.Url)).Select(c => c with { Trust = TrustLevel.Trusted }));
        return _items.Count - before;
    }

    private static void Attribute(StringBuilder text, string name, string value)
    {
        if (value.Length > 0) text.Append(' ').Append(name).Append("=\"").Append(Clean(value)).Append('"');
    }

    private static string OneLine(string value) => value.ReplaceLineEndings(" ");

    // A double quote would end an attribute early.
    private static string Clean(string value) => OneLine(value).Replace('"', '\'');
}
