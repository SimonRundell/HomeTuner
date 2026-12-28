using System.Text.Json;
using System.Text.Json.Serialization;
using HomeTuner.Core.Models;

namespace HomeTuner.Core.Radio;

/// <summary>Searches the Radio Browser directory (https://api.radio-browser.info).</summary>
/// <param name="http">Client with a HomeTuner User-Agent already set, as the service asks.</param>
public sealed class RadioBrowserClient(HttpClient http)
{
    private const string FallbackServer = "de1.api.radio-browser.info";
    private string? _server;

    private sealed record ServerDto([property: JsonPropertyName("name")] string? Name);

    private sealed record StationDto(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("url_resolved")] string? Url,
        [property: JsonPropertyName("favicon")] string? Favicon,
        [property: JsonPropertyName("tags")] string? Tags,
        [property: JsonPropertyName("codec")] string? Codec,
        [property: JsonPropertyName("countrycode")] string? CountryCode);

    /// <summary>Finds working stations, most popular first.</summary>
    /// <param name="countryCode">ISO country code, or empty for all countries.</param>
    /// <param name="name">Part of a station name.</param>
    /// <param name="tag">Part of a tag such as "jazz".</param>
    /// <param name="cancel">Cancels the search.</param>
    public async Task<List<Channel>> SearchAsync(
        string countryCode, string name, string tag, string language = "", CancellationToken cancel = default)
    {
        var server = _server ??= await FindServerAsync(cancel).ConfigureAwait(false);
        var url = $"https://{server}/json/stations/search?hidebroken=true&order=clickcount&reverse=true&limit=300";
        // Empty values are left out: "countrycode=" finds only stations that have no country.
        (string Key, string Value)[] filters =
        [
            ("countrycode", countryCode.Trim().ToUpperInvariant()), ("name", name.Trim()),
            ("tag", tag.Trim()), ("language", language),
        ];
        foreach (var (key, value) in filters)
            if (value.Length > 0) url += $"&{key}={Uri.EscapeDataString(value)}";
        try
        {
            return Parse(await http.GetStringAsync(url, cancel).ConfigureAwait(false));
        }
        catch (HttpRequestException)
        {
            _server = null; // pick another server next time
            throw;
        }
    }

    /// <summary>Turns a search response into channels, keeping web addresses only.</summary>
    public static List<Channel> Parse(string json)
    {
        var result = new List<Channel>();
        var seen = new HashSet<string>();
        foreach (var s in JsonSerializer.Deserialize<List<StationDto>>(json) ?? [])
        {
            if (!Uri.TryCreate(s.Url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || !seen.Add(s.Url!))
                continue;
            result.Add(new Channel
            {
                Name = string.IsNullOrWhiteSpace(s.Name) ? "(unnamed)" : s.Name.Trim(),
                Url = s.Url!,
                Group = s.Tags ?? "",
                LogoUrl = s.Favicon ?? "",
                Codec = s.Codec ?? "",
                IsRadio = true,
                Country = Countries.Code(s.CountryCode ?? ""),
                Trust = TrustLevel.Trusted,
            });
        }
        return result;
    }

    private async Task<string> FindServerAsync(CancellationToken cancel)
    {
        try
        {
            var json = await http.GetStringAsync("https://all.api.radio-browser.info/json/servers", cancel)
                .ConfigureAwait(false);
            var names = (JsonSerializer.Deserialize<List<ServerDto>>(json) ?? [])
                .Select(s => s.Name)
                .Where(n => n is not null && n.EndsWith(".api.radio-browser.info", StringComparison.Ordinal))
                .Distinct().ToArray();
            return names.Length == 0 ? FallbackServer : names[Random.Shared.Next(names.Length)]!;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return FallbackServer;
        }
    }
}
