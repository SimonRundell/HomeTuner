using System.Security.Cryptography;
using System.Text;
using System.Xml;
using HomeTuner.Core.Models;
using HomeTuner.Core.Storage;

namespace HomeTuner.Core.Guide;

/// <summary>The loaded guide.</summary>
public sealed class GuideData(GuideMatcher matcher, Dictionary<string, List<Programme>> programmes,
    IReadOnlyDictionary<string, string> overrides, List<string> warnings)
{
    private readonly Dictionary<Channel, GuideChannel?> _matches = [];

    /// <summary>An empty guide.</summary>
    public static GuideData Empty { get; } = new(new GuideMatcher([]), [], new Dictionary<string, string>(), []);

    /// <summary>Problems met while loading.</summary>
    public List<string> Warnings { get; } = warnings;

    /// <summary>All guide channels, for choosing one by hand.</summary>
    public IReadOnlyList<GuideChannel> Channels => matcher.Channels;

    /// <summary>The guide channel matched to a playlist channel, or null.</summary>
    public GuideChannel? Match(Channel channel)
    {
        if (!_matches.TryGetValue(channel, out var match)) _matches[channel] = match = matcher.Match(channel, overrides);
        return match;
    }

    /// <summary>Programmes for a playlist channel in time order. Empty if there is no guide for it.</summary>
    public IReadOnlyList<Programme> For(Channel channel) =>
        Match(channel) is { } match && programmes.TryGetValue(match.Key, out var list) ? list : [];

    /// <summary>The programme on at a time and the one after it.</summary>
    public (Programme? Now, Programme? Next) NowNext(Channel channel, DateTime utc)
    {
        var list = For(channel);
        var now = list.FirstOrDefault(p => p.StartUtc <= utc && utc < p.StopUtc);
        return (now, list.FirstOrDefault(p => p.StartUtc > utc));
    }
}

/// <summary>Downloads guide files, keeps copies and picks out the programmes that are needed.</summary>
/// <param name="http">Client used for downloads.</param>
/// <param name="cacheFolder">Where copies are kept.</param>
public sealed class GuideService(HttpClient http, string cacheFolder)
{
    private const long MaxDownload = 80L * 1024 * 1024;

    /// <summary>Loads the guide for the channels given.</summary>
    /// <param name="sources">Guide files. Sources marked private are not kept on disk.</param>
    /// <param name="channels">Channels that may need programmes.</param>
    /// <param name="overrides">Guide keys the user picked.</param>
    /// <param name="maxAge">Copies younger than this are used without downloading.</param>
    /// <param name="utcNow">Current time.</param>
    public async Task<GuideData> LoadAsync(IReadOnlyList<GuideSource> sources, IReadOnlyList<Channel> channels,
        IReadOnlyDictionary<string, string> overrides, TimeSpan maxAge, DateTime utcNow)
    {
        var warnings = new List<string>();
        var files = new List<(GuideSource Source, string Path)>();
        var guideChannels = new List<GuideChannel>();
        try
        {
            foreach (var source in sources.Where(s => s.Enabled))
            {
                try
                {
                    var path = await FetchAsync(source, maxAge, warnings).ConfigureAwait(false);
                    var found = await Task.Run(() => XmltvReader.ReadChannels(path, source.Name, Countries.Code(source.Country)))
                        .ConfigureAwait(false);
                    files.Add((source, path));
                    guideChannels.AddRange(found);
                }
                catch (Exception ex) when (IsExpected(ex))
                {
                    warnings.Add($"Guide {source.Label}: {(source.Private ? "could not be loaded" : ex.Message)}");
                }
            }

            return await Task.Run(() =>
            {
                var matcher = new GuideMatcher(guideChannels);
                var wanted = channels.Select(c => matcher.Match(c, overrides)).OfType<GuideChannel>()
                    .GroupBy(m => m.Source).ToDictionary(g => g.Key, g => g.Select(m => m.Id).ToHashSet());
                var programmes = new Dictionary<string, List<Programme>>();
                foreach (var (source, path) in files)
                {
                    if (!wanted.TryGetValue(source.Name, out var ids)) continue;
                    try
                    {
                        foreach (var (id, list) in XmltvReader.ReadProgrammes(path, ids, utcNow.AddHours(-3), utcNow.AddDays(4)))
                            programmes[source.Name + "|" + id] = list;
                    }
                    catch (Exception ex) when (IsExpected(ex))
                    {
                        warnings.Add($"Guide {source.Label}: {(source.Private ? "is damaged" : ex.Message)}");
                    }
                }
                return new GuideData(matcher, programmes, new Dictionary<string, string>(overrides), warnings);
            }).ConfigureAwait(false);
        }
        finally
        {
            // A provider's guide may hold addresses with the password in, so it is not left behind.
            foreach (var (source, path) in files.Where(f => f.Source.Private))
                File.Delete(path);
        }
    }

    private static bool IsExpected(Exception ex) => ex is IOException or UnauthorizedAccessException
        or HttpRequestException or TaskCanceledException or XmlException or InvalidDataException or UriFormatException
        or InvalidOperationException;

    private async Task<string> FetchAsync(GuideSource source, TimeSpan maxAge, List<string> warnings)
    {
        var uri = new Uri(source.Url);
        if (uri.IsFile) return uri.LocalPath;
        // The query is left out of the file name: it can hold a password.
        var name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.Name + "|" + uri.GetLeftPart(UriPartial.Path))))[..16];
        var path = Path.Combine(cacheFolder, name + ".xmltv");
        if (File.Exists(path) && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < maxAge) return path;
        Directory.CreateDirectory(cacheFolder);
        var temp = path + ".tmp";
        try
        {
            using (var cancel = new CancellationTokenSource(TimeSpan.FromMinutes(3)))
            using (var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancel.Token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > MaxDownload) throw new IOException("the guide file is too large");
                await using var input = await response.Content.ReadAsStreamAsync(cancel.Token).ConfigureAwait(false);
                await using var output = File.Create(temp);
                var buffer = new byte[81920];
                int read;
                while ((read = await input.ReadAsync(buffer, cancel.Token).ConfigureAwait(false)) > 0)
                {
                    if (output.Length + read > MaxDownload) throw new IOException("the guide file is too large");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancel.Token).ConfigureAwait(false);
                }
            }
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (IsExpected(ex) && File.Exists(path))
        {
            warnings.Add($"Guide {source.Label}: download failed, using the saved copy");
        }
        finally
        {
            File.Delete(temp);
        }
        return path;
    }
}
