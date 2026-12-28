namespace HomeTuner.Core.Xtream;

/// <summary>A login for an Xtream Codes service. Holds a password: only ever store it encrypted.</summary>
public sealed class XtreamAccount
{
    /// <summary>Short identifier used in stored channel references.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    /// <summary>The user's name for the account.</summary>
    public string Name { get; set; } = "";
    /// <summary>Server address, such as "http://example.com:8080".</summary>
    public string Server { get; set; } = "";
    /// <summary>User name.</summary>
    public string UserName { get; set; } = "";
    /// <summary>Password.</summary>
    public string Password { get; set; } = "";
    /// <summary>Connections the provider allows at once, or 0 if not said.</summary>
    public int MaxConnections { get; set; }
}

/// <summary>Stored channel references and the real addresses made from them.</summary>
/// <remarks>
/// Favourites, history, My List and schedules keep "xtream://account/stream", which holds no
/// password. The real address is built only when playing or recording.
/// </remarks>
public static class XtreamAddress
{
    private const string Scheme = "xtream";

    /// <summary>The reference to store for a stream.</summary>
    public static string Reference(string accountId, string streamId) => $"{Scheme}://{accountId}/{streamId}";

    /// <summary>Reads a stored reference. Stream ids are digits only.</summary>
    public static bool TryParse(string url, out string accountId, out string streamId)
    {
        accountId = streamId = "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Scheme) return false;
        var id = uri.AbsolutePath.TrimStart('/');
        if (uri.Host.Length == 0 || id.Length == 0 || !id.All(char.IsAsciiDigit)) return false;
        (accountId, streamId) = (uri.Host, id);
        return true;
    }

    /// <summary>True for a stored account reference.</summary>
    public static bool IsReference(string url) => TryParse(url, out _, out _);

    /// <summary>Tidies what the user typed. Returns null if it is not a web address.</summary>
    public static string? NormaliseServer(string text)
    {
        text = text.Trim();
        if (!text.Contains("://")) text = "http://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return null;
        var path = uri.AbsolutePath;
        if (path.EndsWith(".php", StringComparison.OrdinalIgnoreCase)) path = path[..path.LastIndexOf('/')];
        return uri.GetLeftPart(UriPartial.Authority) + path.TrimEnd('/');
    }

    /// <summary>The real address of a live stream.</summary>
    public static string StreamUrl(XtreamAccount account, string streamId) =>
        $"{account.Server}/live/{Uri.EscapeDataString(account.UserName)}/{Uri.EscapeDataString(account.Password)}/{streamId}.ts";

    /// <summary>A player_api.php or xmltv.php address.</summary>
    public static string ApiUrl(XtreamAccount account, string page, string action = "") =>
        $"{account.Server}/{page}?username={Uri.EscapeDataString(account.UserName)}&password={Uri.EscapeDataString(account.Password)}"
        + (action.Length > 0 ? "&action=" + action : "");

    /// <summary>Removes the password and user name from text a server sent.</summary>
    public static string Scrub(string text, XtreamAccount account)
    {
        foreach (var secret in new[] { account.Password, account.UserName })
        {
            if (secret.Length < 3) continue;
            text = text.Replace(Uri.EscapeDataString(secret), "***").Replace(secret, "***");
        }
        return text;
    }
}
