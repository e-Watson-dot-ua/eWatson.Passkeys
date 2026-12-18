using System.Security.Cryptography;
using System.Text;

namespace eWatson.Passkeys.RegistrationCodes;

/// <summary>
/// A one-time code that lets a user register a passkey: the first administrator, or after a lost passkey.
/// Shown to the user once; the application stores only its <see cref="Hash"/>.
/// </summary>
/// <remarks>
/// How long a code is valid, where it is stored and which codes still work: the application decides.
/// </remarks>
public sealed class RegistrationCode
{
    /// <summary>The number of characters of a code, without the dashes.</summary>
    public const int Length = 12;

    // No look-alikes: no 0 O 1 I L U. 30^12 codes, about 59 bits, uniform over the alphabet.
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTVWXYZ";

    // Cyrillic letters that look like Latin ones (a Ukrainian keyboard layout), read as those.
    private const string Cyrillic = "АВЕКМНРСТХ";
    private const string Latin = "ABEKMHPCTX";

    private readonly string _normalized;

    private RegistrationCode(string normalized) => _normalized = normalized;

    /// <summary>
    /// Gets the code as the user sees it: three groups of four, <c>K7MX-Q2PD-4RHW</c>.
    /// </summary>
    public string Display => $"{_normalized[..4]}-{_normalized[4..8]}-{_normalized[8..]}";

    /// <summary>
    /// Gets the SHA-256 hash (32 bytes) to store instead of the code. Equal to <see cref="HashOf"/> of
    /// <see cref="Display"/>.
    /// </summary>
    public byte[] Hash => HashOfNormalized(_normalized);

    /// <summary>
    /// Makes a new code with a cryptographic random generator.
    /// </summary>
    public static RegistrationCode Generate() =>
        new(new string(RandomNumberGenerator.GetItems<char>(Alphabet, Length)));

    /// <summary>
    /// Hashes a code as the user typed it, to find the stored code by its hash.
    /// </summary>
    /// <remarks>
    /// Case, spaces and dashes do not matter; Cyrillic look-alikes (К, М, Х and others) count as Latin.
    /// Null counts as empty: its hash matches no generated code.
    /// </remarks>
    public static byte[] HashOf(string? typed) => HashOfNormalized(Normalize(typed));

    /// <summary>
    /// Never shows the code, so a code that reaches a log stays secret.
    /// </summary>
    public override string ToString() => "RegistrationCode(hidden)";

    private static string Normalize(string? typed)
    {
        var text = new StringBuilder();
        foreach (var c in (typed ?? string.Empty).ToUpperInvariant())
        {
            var index = Cyrillic.IndexOf(c, StringComparison.Ordinal);
            if (index >= 0)
            {
                text.Append(Latin[index]);
            }
            else if (c is not ('-' or ' '))
            {
                text.Append(c);
            }
        }

        return text.ToString();
    }

    private static byte[] HashOfNormalized(string normalized) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
}
