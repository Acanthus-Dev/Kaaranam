using System.Text.RegularExpressions;

namespace Kaaranam.Masking;

/// <summary>Removes secrets from text, at every masking level.</summary>
internal sealed class SecretScrubber
{
    // Longer text is cut before scrubbing, so that a huge message cannot keep the expressions busy.
    private const int MaxLength = 16_384;

    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(100);

    internal static readonly string[] DefaultFields =
    [
        "password", "pwd", "secret", "token", "access_token", "refresh_token", "id_token", "api_key", "apikey",
        "client_secret", "authorization", "cookie", "pin", "otp", "cvv", "cardNumber", "aadhaar", "aadhaarNumber",
        "pan", "ssn",
    ];

    // Hidden under any prefix, such as "NewPassword" or "x-api-key". Short names, such as "pin", must match exactly.
    private static readonly string[] DistinctNames =
        ["password", "passwd", "pwd", "secret", "token", "api_key", "apikey", "api-key", "cardnumber", "aadhaar", "aadhaarnumber"];

    private static readonly (Regex Expression, string Replacement)[] BuiltIn =
    [
        (Create(@"-----BEGIN [^-\r\n]*-----[\s\S]*?(?:-----END [^-\r\n]*-----|\z)"), Masker.Hidden),
        // Also encrypted tokens with five parts, and the start of a token that was cut off.
        (Create(@"eyJ[A-Za-z0-9_-]{5,}(?:\.[A-Za-z0-9_-]*){0,4}"), Masker.Hidden),
        (Create(@"\b(authorization|cookie)(?<q>[""']?\s*[:=]\s*)[^\r\n]+"), "$1${q}" + Masker.Hidden),
        (Create(@"\b(Bearer|Basic)(?:\s+|%20|\+)[^\s,;""'<>]+"), "$1 " + Masker.Hidden),
        (Create(@"\b(Password|Pwd|AccountKey|SharedAccessKey|SharedAccessSignature|AccessKey|Secret|sig)\s*=\s*(?:""(?:[^""]|"""")*(?:""|\z)|'(?:[^']|'')*(?:'|\z)|[^;\r\n&]+)"), "$1=" + Masker.Hidden),
        (Create(@"(://[^\s/:@]*:)[^\s/@]+@"), "$1" + Masker.Hidden + "@"),
    ];

    private readonly HashSet<string> _fields = new(DefaultFields, StringComparer.OrdinalIgnoreCase);
    private readonly Regex _namedFields;
    private readonly List<Regex> _patterns = [];

    public SecretScrubber(IEnumerable<string>? extraFields = null, IEnumerable<string>? extraPatterns = null)
    {
        foreach (string field in extraFields ?? [])
        {
            if (!string.IsNullOrWhiteSpace(field))
            {
                _fields.Add(field.Trim());
            }
        }

        string distinct = string.Join('|', DistinctNames.Select(Regex.Escape));
        string exact = string.Join('|', _fields.OrderByDescending(f => f.Length).Select(Regex.Escape));
        _namedFields = Create(
            $@"(?<name>(?:[\w.\-]*(?:{distinct})|(?<![\w\-])(?:{exact})))(?<sep>\\?[""']?\s*[:=]\s*)(?:""(?:[^""\\]|\\.)*(?:""|\\?\z)|\\""[\s\S]*?(?:\\""|\z)|'[^']*(?:'|\z)|[^\s,;&}}\]]+)");

        foreach (string pattern in extraPatterns ?? [])
        {
            try
            {
                _patterns.Add(Create(pattern));
            }
            catch (ArgumentException)
            {
                InvalidPatterns.Add(pattern);
            }
        }
    }

    public List<string> InvalidPatterns { get; } = [];

    public string Scrub(string text)
    {
        if (text.Length > MaxLength)
        {
            text = text[..MaxLength];
        }

        try
        {
            foreach ((Regex expression, string replacement) in BuiltIn)
            {
                text = expression.Replace(text, replacement);
            }

            text = _namedFields.Replace(text, "${name}${sep}" + Masker.Hidden);

            foreach (Regex pattern in _patterns)
            {
                text = pattern.Replace(text, _ => Masker.Hidden);
            }

            return text;
        }
        catch (RegexMatchTimeoutException)
        {
            return Masker.Hidden;
        }
    }

    /// <summary>Whether a field with this name holds a secret. Accepts paths, such as <c>$.user.password</c>.</summary>
    public bool IsSecretField(string name)
    {
        foreach (string part in name.Split(['.', '[', ']', '\'', '"', '$'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (_fields.Contains(part) ||
                DistinctNames.Any(distinct => part.EndsWith(distinct, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    private static Regex Create(string pattern) =>
        new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
}
