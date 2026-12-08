namespace CctvTray.Core.Discovery;

/// <summary>Normalisiert Stream-URLs für die Duplikatprüfung (data-model.md › Camera, „Normalisierung“).</summary>
public static class UrlNormalizer
{
    private static readonly string[] DroppedParameters = ["session", "cookieCheck", "token"];

    /// <summary>
    /// Schema und Host klein, Standard-Port und Fragment weg, Query-Parameter
    /// <c>session</c>, <c>cookieCheck</c>, <c>token</c> und <c>_HLS_*</c> entfernt.
    /// </summary>
    /// <param name="url">Absolute URL.</param>
    /// <returns>Normalisierte URL als String.</returns>
    public static string Normalize(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!url.IsAbsoluteUri)
        {
            throw new ArgumentException("Die URL muss absolut sein.", nameof(url));
        }

        var authority = url.IsDefaultPort ? url.Host.ToLowerInvariant() : $"{url.Host.ToLowerInvariant()}:{url.Port}";
        var kept = url.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(part => !IsDropped(part.Split('=', 2)[0]));
        var query = string.Join('&', kept);

        return $"{url.Scheme.ToLowerInvariant()}://{authority}{url.AbsolutePath}{(query.Length > 0 ? "?" + query : "")}";
    }

    private static bool IsDropped(string name) =>
        DroppedParameters.Contains(name, StringComparer.Ordinal) || name.StartsWith("_HLS_", StringComparison.Ordinal);
}
