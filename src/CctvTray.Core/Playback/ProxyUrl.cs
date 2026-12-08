using System.Globalization;

namespace CctvTray.Core.Playback;

/// <summary>
/// Bildet Stream-URLs auf den virtuellen Proxy-Host ab und zurück
/// (<c>contracts/stream-proxy.md</c>). Das Gegenstück in JavaScript ist <c>proxy-url.js</c>.
/// </summary>
public static class ProxyUrl
{
    /// <summary>Host der Proxy-Adressen.</summary>
    public const string ProxyHost = "proxy.cctv.invalid";

    /// <summary>Ursprung (Schema und Host) der Proxy-Adressen.</summary>
    public const string ProxyOrigin = "https://" + ProxyHost;

    /// <summary>
    /// Bildet eine Original-URL auf die Proxy-Adresse ab:
    /// <c>https://proxy.cctv.invalid/{scheme}/{authority}/{path}?{query}</c>.
    /// </summary>
    /// <param name="original">Absolute <c>http</c>- oder <c>https</c>-URL.</param>
    /// <returns>Die Proxy-Adresse; ein Fragment der Original-URL entfällt.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="original"/> ist <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Die URL ist nicht absolut oder weder <c>http</c> noch <c>https</c>.</exception>
    public static Uri ToProxy(Uri original)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (!original.IsAbsoluteUri || !IsSupportedScheme(original.Scheme))
        {
            throw new ArgumentException("Nur absolute http- und https-URLs können abgebildet werden.", nameof(original));
        }

        // PathAndQuery liefert Pfad und Query unverändert (bereits percent-encoded) und beginnt mit "/".
        var pathAndQuery = original.PathAndQuery.AsSpan(1);
        return new Uri($"{ProxyOrigin}/{original.Scheme}/{GetAuthority(original)}/{pathAndQuery}", UriKind.Absolute);
    }

    /// <summary>
    /// Bildet eine Proxy-Adresse auf die Original-URL zurück; Umkehrung von <see cref="ToProxy"/>.
    /// </summary>
    /// <param name="proxyUrl">Die Adresse, die die WebView angefragt hat.</param>
    /// <param name="original">Die Original-URL, sonst <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, wenn <paramref name="proxyUrl"/> dem URL-Schema entspricht.</returns>
    public static bool TryParse(Uri? proxyUrl, out Uri? original)
    {
        original = null;
        if (proxyUrl is null
            || !proxyUrl.IsAbsoluteUri
            || proxyUrl.Scheme != Uri.UriSchemeHttps
            || !string.Equals(proxyUrl.Host, ProxyHost, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Pfad: /{scheme}/{authority}[/{rest}]
        var path = proxyUrl.AbsolutePath;
        var schemeEnd = path.IndexOf('/', 1);
        if (path.Length < 2 || schemeEnd < 0)
        {
            return false;
        }

        var scheme = path[1..schemeEnd];
        if (!IsSupportedScheme(scheme))
        {
            return false;
        }

        var authorityEnd = path.IndexOf('/', schemeEnd + 1);
        var authority = authorityEnd < 0 ? path[(schemeEnd + 1)..] : path[(schemeEnd + 1)..authorityEnd];
        var rest = authorityEnd < 0 ? "/" : path[authorityEnd..];
        if (!IsValidAuthority(authority))
        {
            return false;
        }

        if (!Uri.TryCreate($"{scheme}://{authority}{rest}{proxyUrl.Query}", UriKind.Absolute, out var parsed)
            || !string.Equals(GetAuthority(parsed), authority, StringComparison.Ordinal))
        {
            return false;
        }

        original = parsed;
        return true;
    }

    /// <summary>
    /// Liefert die Authority (<c>host[:port]</c>) einer URL in der Form, wie sie in Proxy-Adressen
    /// und in der <see cref="ProxyWhitelist"/> steht: Host kleingeschrieben, IDN als Punycode,
    /// IPv6 in eckigen Klammern, Standardport weggelassen.
    /// </summary>
    /// <param name="url">Absolute URL.</param>
    public static string GetAuthority(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);

        var host = url.HostNameType == UriHostNameType.IPv6
            ? $"[{url.DnsSafeHost}]"
            : url.IdnHost;
        host = host.ToLowerInvariant();
        return url.IsDefaultPort ? host : host + ":" + url.Port.ToString(CultureInfo.InvariantCulture);
    }

    private static bool IsSupportedScheme(string scheme) =>
        scheme == Uri.UriSchemeHttp || scheme == Uri.UriSchemeHttps;

    private static bool IsValidAuthority(string authority) =>
        authority.Length > 0 && authority.IndexOfAny(['@', '?', '#', '%', '\\']) < 0;
}
