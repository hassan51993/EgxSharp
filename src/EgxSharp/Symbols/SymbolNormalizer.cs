namespace EgxSharp.Symbols;

/// <summary>
/// Turns the different spellings providers use ("COMI.CA" on Yahoo, "COMI.EGX" on EODHD,
/// " comi ") into one normalized ticker ("COMI").
/// </summary>
public static class SymbolNormalizer
{
    private static readonly string[] KnownSuffixes = [".CA", ".EGX", ".XCAI", ".CAI", ".EG"];

    public static string Normalize(string symbol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        var s = symbol.Trim().ToUpperInvariant();
        if (s.StartsWith("EGX:", StringComparison.Ordinal))
            s = s[4..];
        foreach (var suffix in KnownSuffixes)
        {
            if (s.EndsWith(suffix, StringComparison.Ordinal) && s.Length > suffix.Length)
            {
                s = s[..^suffix.Length];
                break;
            }
        }
        return s;
    }

    /// <summary>Formats a normalized ticker for a given provider.</summary>
    public static string ToProvider(string symbol, string providerSuffix) =>
        Normalize(symbol) + providerSuffix;
}
