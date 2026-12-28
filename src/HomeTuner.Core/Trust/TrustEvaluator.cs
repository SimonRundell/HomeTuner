using System.Net;
using System.Net.Sockets;
using HomeTuner.Core.Models;

namespace HomeTuner.Core.Trust;

/// <summary>Gives each stream host a trust level. A sensible guard, not a legal check.</summary>
/// <param name="patterns">Exact host names, or "*.domain" for any subdomain of a domain.</param>
/// <param name="userTrusted">Hosts the user chose to trust.</param>
/// <param name="userBlocked">Hosts the user chose to block.</param>
public sealed class TrustEvaluator(
    IEnumerable<string> patterns, ICollection<string> userTrusted, ICollection<string> userBlocked)
{
    // Anyone can rent a name under these, so wildcard patterns on them are ignored.
    private static readonly string[] SharedSuffixes =
        ["akamaized.net", "cloudfront.net", "amazonaws.com", "streamlock.net", "github.io", "githubusercontent.com"];

    private readonly List<string> _patterns = patterns.Select(p => p.Trim().ToLowerInvariant()).ToList();

    /// <summary>Evaluates a host name. User choices win over everything else.</summary>
    /// <param name="host">Host name or IP address, without port.</param>
    public TrustLevel Evaluate(string host)
    {
        host = host.Trim('[', ']').TrimEnd('.').ToLowerInvariant();
        if (host.Length == 0) return TrustLevel.Blocked;
        if (userBlocked.Contains(host)) return TrustLevel.Blocked;
        if (userTrusted.Contains(host)) return TrustLevel.Trusted;
        if (IPAddress.TryParse(host, out var address))
            return IsPrivate(address) ? TrustLevel.Unverified : TrustLevel.Blocked;
        return _patterns.Any(p => Matches(p, host)) ? TrustLevel.Trusted : TrustLevel.Unverified;
    }

    private static bool Matches(string pattern, string host)
    {
        if (!pattern.StartsWith("*.")) return pattern == host;
        var domain = pattern[2..];
        if (!domain.Contains('.') || SharedSuffixes.Any(s => domain == s || domain.EndsWith("." + s))) return false;
        return host.EndsWith("." + domain);
    }

    private static bool IsPrivate(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return true;
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal;
        var b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31)
            || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
    }
}
