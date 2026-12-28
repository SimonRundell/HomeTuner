using System.Security.Cryptography;
using System.Text;
using HomeTuner.Core.Models;
using HomeTuner.Core.Storage;

namespace HomeTuner.Core.Playlists;

/// <summary>Result of loading all playlists.</summary>
/// <param name="Channels">Channels, without duplicate addresses.</param>
/// <param name="Warnings">Problems worth telling the user about.</param>
public sealed record PlaylistResult(List<Channel> Channels, List<string> Warnings);

/// <summary>Downloads playlists and keeps a cached copy for offline start.</summary>
/// <param name="http">Client used for downloads.</param>
/// <param name="cacheFolder">Where cached copies are kept.</param>
public sealed class PlaylistService(HttpClient http, string cacheFolder)
{
    private const long MaxBytes = 20 * 1024 * 1024;

    /// <summary>Loads every enabled playlist.</summary>
    /// <param name="sources">Configured playlists.</param>
    /// <param name="maxAge">Cached copies younger than this are used without downloading.
    /// Pass <see cref="TimeSpan.MaxValue"/> to use only the cache.</param>
    /// <param name="cancel">Cancels downloads.</param>
    public async Task<PlaylistResult> LoadAsync(
        IEnumerable<PlaylistSource> sources, TimeSpan maxAge, CancellationToken cancel = default)
    {
        var channels = new List<Channel>();
        var warnings = new List<string>();
        var englishUrls = new HashSet<string>();
        var englishIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources.Where(s => s.Enabled).ToList())
        {
            try
            {
                var text = await ReadAsync(source, maxAge, warnings, cancel).ConfigureAwait(false);
                if (text is null) continue;
                var groups = source.Groups.ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var channel in M3uParser.Parse(new StringReader(text)))
                {
                    if (groups.Count > 0 && !groups.Contains(channel.Group)) continue;
                    if (source.English || source.EnglishGroups.Contains(channel.Group, StringComparer.OrdinalIgnoreCase))
                    {
                        englishUrls.Add(channel.Url);
                        // A named feed such as "@English" says nothing about the channel's other feeds.
                        if (channel.TvgId.Length > 0 && M3uParser.IsMainFeed(channel.TvgId))
                            englishIds.Add(M3uParser.BaseId(channel.TvgId));
                    }
                    channels.Add(channel);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException
                or ArgumentException or NotSupportedException or InvalidOperationException)
            {
                warnings.Add($"{source.Name}: {ex.Message}");
            }
        }
        // Marked after every list is read, so an earlier copy gains what a later list says.
        var unique = channels.DistinctBy(c => c.Url)
            .Select(c => c with
            {
                IsEnglish = englishUrls.Contains(c.Url) || englishIds.Contains(M3uParser.BaseId(c.TvgId)),
            }).ToList();
        return new PlaylistResult(unique, warnings);
    }

    private async Task<string?> ReadAsync(
        PlaylistSource source, TimeSpan maxAge, List<string> warnings, CancellationToken cancel)
    {
        if (!Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) || uri.IsFile)
        {
            var path = uri?.IsFile == true ? uri.LocalPath : source.Url;
            return await File.ReadAllTextAsync(path, cancel).ConfigureAwait(false);
        }

        var name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.Url)))[..16];
        var cache = Path.Combine(cacheFolder, name + ".m3u");
        var cached = File.Exists(cache);
        var cacheOnly = maxAge == TimeSpan.MaxValue;
        if (cached && (cacheOnly || DateTime.UtcNow - File.GetLastWriteTimeUtc(cache) < maxAge))
            return await File.ReadAllTextAsync(cache, cancel).ConfigureAwait(false);
        if (cacheOnly) return null;

        try
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancel)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await response.Content.LoadIntoBufferAsync(MaxBytes).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
            if (!text.Contains("#EXTINF", StringComparison.OrdinalIgnoreCase))
                throw new HttpRequestException("the download was not a playlist");
            Directory.CreateDirectory(cacheFolder);
            await File.WriteAllTextAsync(cache, text, cancel).ConfigureAwait(false);
            return text;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancel.IsCancellationRequested)
        {
            if (!cached) throw new HttpRequestException(ex.Message, ex);
            warnings.Add($"{source.Name}: download failed, using the saved copy");
            return await File.ReadAllTextAsync(cache, cancel).ConfigureAwait(false);
        }
    }
}
