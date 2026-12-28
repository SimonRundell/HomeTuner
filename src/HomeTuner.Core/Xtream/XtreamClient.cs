using System.Text.Json;
using HomeTuner.Core.Models;
using HomeTuner.Core.Playlists;

namespace HomeTuner.Core.Xtream;

/// <summary>What the server said at login.</summary>
public sealed record XtreamLogin(string Status, DateTime? ExpiresUtc, int MaxConnections);

/// <summary>A problem with an account. The message never holds the address or login.</summary>
public sealed class XtreamException(string message) : Exception(message);

/// <summary>Talks to an Xtream Codes server. Live channels only.</summary>
public sealed class XtreamClient(HttpClient http)
{
    private const long MaxBytes = 60L * 1024 * 1024;

    /// <summary>Checks the login.</summary>
    /// <exception cref="XtreamException">Refused, unreachable or not an Xtream server.</exception>
    public async Task<XtreamLogin> LoginAsync(XtreamAccount account)
    {
        using var document = await GetAsync(account, "").ConfigureAwait(false);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("user_info", out var info))
            throw new XtreamException("That does not look like an Xtream server.");
        if (Text(info, "auth") == "0") throw new XtreamException("The server refused the user name or password.");
        var status = XtreamAddress.Scrub(Text(info, "status"), account);
        if (status.Length > 0 && !status.Equals("Active", StringComparison.OrdinalIgnoreCase))
            throw new XtreamException($"The account is not active: {status}.");
        DateTime? expires = long.TryParse(Text(info, "exp_date"), out var seconds) && seconds is > 0 and < 100_000_000_000
            ? DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime : null;
        _ = int.TryParse(Text(info, "max_connections"), out var max);
        return new XtreamLogin(status, expires, max);
    }

    /// <summary>The account's live channels, holding references rather than real addresses.</summary>
    /// <exception cref="XtreamException">The list could not be fetched.</exception>
    public async Task<List<Channel>> LiveChannelsAsync(XtreamAccount account)
    {
        var categories = new Dictionary<string, string>();
        using (var document = await GetAsync(account, "get_live_categories").ConfigureAwait(false))
            foreach (var item in Items(document))
                categories[Text(item, "category_id")] = Text(item, "category_name");

        using var streams = await GetAsync(account, "get_live_streams").ConfigureAwait(false);
        var result = new List<Channel>();
        foreach (var item in Items(streams))
        {
            var id = Text(item, "stream_id");
            if (id.Length == 0 || !id.All(char.IsAsciiDigit)) continue;
            var category = categories.GetValueOrDefault(Text(item, "category_id"), "");
            var name = Text(item, "name");
            if (Text(item, "is_adult") == "1" || IsAdult(category) || IsAdult(name)) continue;
            var logo = Text(item, "stream_icon");
            // A logo address carrying the login would end up saved, so it is dropped.
            if (XtreamAddress.Scrub(logo, account) != logo || !M3uParser.IsStreamAddress(logo)) logo = "";
            var tvgId = XtreamAddress.Scrub(Text(item, "epg_channel_id"), account);
            var dot = tvgId.LastIndexOf('.');
            result.Add(new Channel
            {
                Name = XtreamAddress.Scrub(name.Length > 0 ? name : "(unnamed)", account),
                Url = XtreamAddress.Reference(account.Id, id),
                // The account name comes first so that it can be picked in the group filter.
                Group = string.Join(';', new[] { account.Name, XtreamAddress.Scrub(category, account) }
                    .Select(g => g.Replace(';', ',')).Where(g => g.Length > 0)),
                LogoUrl = logo,
                TvgId = tvgId,
                Country = dot < 0 ? "" : Countries.Code(tvgId[(dot + 1)..]),
                IsEnglish = true, // unknown, and the user chose this account, so the filter must not hide it
                Trust = TrustLevel.Trusted,
            });
        }
        return result;
    }

    private static bool IsAdult(string text) =>
        text.Contains("adult", StringComparison.OrdinalIgnoreCase) || text.Contains("xxx", StringComparison.OrdinalIgnoreCase)
        || text.Contains("porn", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<JsonElement> Items(JsonDocument document) =>
        document.RootElement.ValueKind == JsonValueKind.Array
            ? document.RootElement.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object)
            : throw new XtreamException("The server sent an unexpected reply.");

    // Servers send numbers as text or text as numbers, so both are read as text.
    private static string Text(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString()!.Trim(),
                JsonValueKind.Number => value.GetRawText(),
                _ => "",
            }
            : "";

    private async Task<JsonDocument> GetAsync(XtreamAccount account, string action)
    {
        try
        {
            using var response = await http.GetAsync(XtreamAddress.ApiUrl(account, "player_api.php", action),
                HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            if ((int)response.StatusCode is 401 or 403)
                throw new XtreamException("The server refused the user name or password.");
            if (!response.IsSuccessStatusCode)
                throw new XtreamException($"The server answered with error {(int)response.StatusCode}.");
            await response.Content.LoadIntoBufferAsync(MaxBytes).ConfigureAwait(false);
            return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException
            or InvalidOperationException or UriFormatException)
        {
            // The original message may quote the address, password and all.
            throw new XtreamException("The server could not be reached.");
        }
        catch (JsonException)
        {
            throw new XtreamException("That does not look like an Xtream server.");
        }
    }
}
