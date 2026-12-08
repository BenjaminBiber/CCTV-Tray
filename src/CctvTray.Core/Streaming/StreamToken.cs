using System.Security.Cryptography;
using System.Text;

namespace CctvTray.Core.Streaming;

/// <summary>Erzeugt und prüft das geheime Token im Stream-Link (<c>/live/&lt;token&gt;/</c>).</summary>
public static class StreamToken
{
    /// <summary>Länge eines Tokens in Zeichen (16 Byte als Base64url ohne Padding).</summary>
    public const int Length = 22;

    /// <summary>Erzeugt ein neues Token aus 16 Zufallsbytes, kodiert als Base64url ohne Padding.</summary>
    /// <returns>Ein 22 Zeichen langes Token.</returns>
    public static string Create()
    {
        Span<byte> bytes = stackalloc byte[16];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Vergleicht ein angefragtes Token in konstanter Zeit mit dem erwarteten.</summary>
    /// <param name="expected">Das gültige Token.</param>
    /// <param name="candidate">Das Token aus der Anfrage, ggf. <c>null</c>.</param>
    /// <returns><c>true</c>, wenn beide übereinstimmen.</returns>
    public static bool Matches(string expected, string? candidate)
    {
        if (string.IsNullOrEmpty(expected) || candidate is null)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(candidate));
    }
}
