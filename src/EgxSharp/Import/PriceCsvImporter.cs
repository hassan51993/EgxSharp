using System.Globalization;
using System.Text;
using EgxSharp.Models;
using EgxSharp.Providers.Files;
using EgxSharp.Symbols;

namespace EgxSharp.Import;

public enum DateOrder
{
    /// <summary>dd/MM/yyyy, as usual in Egypt. Used when a date like 03/04/2026 could be read either way.</summary>
    DayFirst,
    /// <summary>MM/dd/yyyy, as in many US exports.</summary>
    MonthFirst,
}

public enum DecimalSeparator
{
    /// <summary>Decide from the file: "10,80" or "1.234,56" means comma, "10.80" or "1,234.56" means dot.</summary>
    Auto,
    Dot,
    Comma,
}

public sealed class PriceImportOptions
{
    public DateOrder AmbiguousDateOrder { get; init; } = DateOrder.DayFirst;
    public DecimalSeparator Decimal { get; init; } = DecimalSeparator.Auto;
}

public sealed record ImportWarning(int Row, string Message);

public sealed record PriceImportResult(
    IReadOnlyList<DailyBar> Bars,
    IReadOnlyList<ImportWarning> Warnings,
    IReadOnlyDictionary<string, string> ColumnMap,
    char Delimiter,
    DateOrder DateOrderUsed,
    DecimalSeparator DecimalUsed);

/// <summary>
/// Reads a daily price export with whatever column names it has (English or Arabic, for example
/// "Price"/"Close"/"سعر الإغلاق", "Vol."/"الكمية"), thousands separators, K/M/B suffixes, Arabic-Indic
/// digits and several date formats, and turns it into <see cref="DailyBar"/> rows. Use it on files you
/// are allowed to use; it reads text only and fetches nothing.
/// </summary>
public static class PriceCsvImporter
{
    private static readonly Dictionary<string, string[]> Aliases = new()
    {
        ["Date"] = ["date", "trade date", "trading date", "day", "التاريخ", "تاريخ", "اليوم"],
        ["Open"] = ["open", "opening", "open price", "افتتاح", "الافتتاح", "سعر الافتتاح", "فتح"],
        ["High"] = ["high", "high price", "max", "أعلى", "اعلى", "الأعلى", "الاعلى", "أعلى سعر", "اعلى سعر"],
        ["Low"] = ["low", "low price", "min", "أدنى", "ادنى", "الأدنى", "الادنى", "أدنى سعر", "ادنى سعر", "أقل سعر", "اقل سعر"],
        ["Close"] = ["close", "close price", "closing", "closing price", "price", "last", "last price", "إغلاق", "اغلاق", "الإغلاق", "الاغلاق", "سعر الإغلاق", "سعر الاغلاق", "آخر سعر", "اخر سعر", "السعر"],
        ["Volume"] = ["volume", "vol", "vol.", "shares", "traded volume", "الكمية", "كمية", "الحجم", "حجم", "حجم التداول", "كمية التداول", "عدد الأسهم", "عدد الاسهم"],
        ["Turnover"] = ["turnover", "value", "traded value", "القيمة", "قيمة", "قيمة التداول"],
    };

    private static readonly string[] IsoFormats = ["yyyy-MM-dd", "yyyy/MM/dd", "yyyy.MM.dd", "yyyyMMdd"];
    private static readonly string[] NamedMonthFormats = ["MMM dd, yyyy", "MMM d, yyyy", "dd MMM yyyy", "d MMM yyyy", "dd-MMM-yyyy", "d-MMM-yyyy", "MMMM dd, yyyy", "MMMM d, yyyy"];

    public static PriceImportResult Import(string csvText, string symbol, PriceImportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(csvText);
        options ??= new PriceImportOptions();
        var sym = SymbolNormalizer.Normalize(symbol);
        var text = csvText.TrimStart('\uFEFF');
        var delimiter = DetectDelimiter(text);
        // Digits are normalized per cell, after splitting, so an Arabic thousands separator never splits a row.
        var rows = SimpleCsv.ParseRows(text, delimiter).Select(r => r.Select(NormalizeDigits).ToList()).ToList();
        if (rows.Count == 0) throw new FormatException("The file is empty.");

        var header = rows[0].Select(h => h.Trim()).ToList();
        var map = MapColumns(header);
        foreach (var required in new[] { "Date", "Close" })
            if (!map.ContainsKey(required))
                throw new FormatException($"No '{required}' column found. Columns seen: {string.Join(", ", header)}.");

        var dataRows = rows.Skip(1).Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        var dateCells = dataRows.Select(r => Cell(r, map["Date"])).ToList();
        var order = DecideDateOrder(dateCells, options.AmbiguousDateOrder);
        var priceCells = dataRows.SelectMany(r => new[] { "Open", "High", "Low", "Close", "Turnover" }
            .Where(map.ContainsKey).Select(f => Cell(r, map[f])));
        var dec = options.Decimal == DecimalSeparator.Auto ? DecideDecimal(priceCells) : options.Decimal;

        var bars = new List<DailyBar>();
        var warnings = new List<ImportWarning>();
        for (var i = 0; i < dataRows.Count; i++)
        {
            var rowNo = i + 2;
            var r = dataRows[i];
            if (!TryParseDate(Cell(r, map["Date"]), order, out var date))
            {
                warnings.Add(new(rowNo, $"Cannot read date '{Cell(r, map["Date"])}'; row skipped."));
                continue;
            }
            if (!TryParseNumber(Cell(r, map["Close"]), dec, out var close))
            {
                warnings.Add(new(rowNo, $"Cannot read close '{Cell(r, map["Close"])}'; row skipped."));
                continue;
            }
            var open = Optional(r, map, "Open", dec, rowNo, warnings) ?? close;
            var high = Optional(r, map, "High", dec, rowNo, warnings) ?? Math.Max(open, close);
            var low = Optional(r, map, "Low", dec, rowNo, warnings) ?? Math.Min(open, close);
            var volume = Optional(r, map, "Volume", dec, rowNo, warnings);
            var turnover = Optional(r, map, "Turnover", dec, rowNo, warnings);
            bars.Add(new DailyBar(sym, date, open, high, low, close, volume is null ? 0 : (long)Math.Round(volume.Value, MidpointRounding.AwayFromZero), turnover));
        }

        if (!map.ContainsKey("Volume"))
            warnings.Add(new(1, "No volume column found; volume set to 0."));

        return new PriceImportResult(bars.OrderBy(b => b.Date).ToList(), warnings, map.ToDictionary(kv => kv.Key, kv => header[kv.Value]), delimiter, order, dec);
    }

    /// <summary>Writes bars in the <see cref="FileDataSource"/> price format (Date,Open,High,Low,Close,Volume,Turnover).</summary>
    public static string ToFileDataSourceCsv(IEnumerable<DailyBar> bars)
    {
        var sb = new StringBuilder("Date,Open,High,Low,Close,Volume,Turnover\n");
        foreach (var b in bars.OrderBy(b => b.Date))
            sb.Append(CultureInfo.InvariantCulture, $"{b.Date:yyyy-MM-dd},{b.Open},{b.High},{b.Low},{b.Close},{b.Volume},{b.Turnover}\n");
        return sb.ToString();
    }

    /// <summary>Imports a file and writes it to {dataDirectory}/prices/{SYMBOL}.csv.</summary>
    public static async Task<PriceImportResult> ImportFileAsync(string inputPath, string symbol, string dataDirectory, PriceImportOptions? options = null, CancellationToken ct = default)
    {
        var result = Import(await File.ReadAllTextAsync(inputPath, ct), symbol, options);
        var dir = Path.Combine(dataDirectory, "prices");
        Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(Path.Combine(dir, SymbolNormalizer.Normalize(symbol) + ".csv"), ToFileDataSourceCsv(result.Bars), ct);
        return result;
    }

    internal static Dictionary<string, int> MapColumns(IReadOnlyList<string> header)
    {
        var map = new Dictionary<string, int>();
        for (var i = 0; i < header.Count; i++)
        {
            var h = CleanHeader(header[i]);
            foreach (var (field, names) in Aliases)
            {
                if (map.ContainsKey(field)) continue;
                if (names.Any(n => CleanHeader(n) == h)) { map[field] = i; break; }
            }
        }
        return map;
    }

    private static string CleanHeader(string h)
    {
        var s = h.Trim().ToLowerInvariant().Replace("\u0640", ""); // tatweel
        var unit = s.IndexOf('(');
        if (unit > 0) s = s[..unit].Trim(); // "Close (EGP)" -> "close"
        return s.Replace('_', ' ');
    }

    internal static char DetectDelimiter(string text)
    {
        var firstLine = text.Split('\n', 2)[0];
        var candidates = new[] { ',', ';', '\t', '|' };
        return candidates.OrderByDescending(c => firstLine.Count(ch => ch == c)).First();
    }

    /// <summary>Turns Arabic-Indic and Eastern Arabic-Indic digits and Arabic separators into ASCII.</summary>
    internal static string NormalizeDigits(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            sb.Append(ch switch
            {
                >= '\u0660' and <= '\u0669' => (char)('0' + (ch - '\u0660')),
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (ch - '\u06F0')),
                '\u066B' => '.', // Arabic decimal separator
                '\u066C' => ',', // Arabic thousands separator
                '\u060C' => ',', // Arabic comma
                _ => ch,
            });
        }
        return sb.ToString();
    }

    internal static bool TryParseNumber(string raw, out decimal value) => TryParseNumber(raw, DecimalSeparator.Auto, out value);

    internal static bool TryParseNumber(string raw, DecimalSeparator dec, out decimal value)
    {
        value = 0;
        var s = raw.Trim().Replace("\u00A0", "").Replace(" ", "").Replace("'", "");
        if (s.Length == 0 || s is "-" or "--" or "N/A" or "n/a") return false;
        decimal multiplier = 1;
        switch (char.ToUpperInvariant(s[^1]))
        {
            case 'K': multiplier = 1_000m; s = s[..^1]; break;
            case 'M': multiplier = 1_000_000m; s = s[..^1]; break;
            case 'B': multiplier = 1_000_000_000m; s = s[..^1]; break;
        }
        s = s.TrimEnd('%');
        if (dec == DecimalSeparator.Auto) dec = GuessOne(s);
        s = dec == DecimalSeparator.Comma ? s.Replace(".", "").Replace(',', '.') : s.Replace(",", "");
        if (!decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var v)) return false;
        value = v * multiplier;
        return true;
    }

    /// <summary>Best guess for one number on its own: "1.234,56" and "12,5" are comma-decimal, "12,500" is not.</summary>
    private static DecimalSeparator GuessOne(string s)
    {
        var lastComma = s.LastIndexOf(',');
        var lastDot = s.LastIndexOf('.');
        if (lastComma > lastDot && lastDot >= 0) return DecimalSeparator.Comma;
        if (lastComma >= 0 && lastDot < 0 && (s.Length - lastComma - 1 != 3 || s.TrimStart('-').StartsWith("0,"))) return DecimalSeparator.Comma;
        return DecimalSeparator.Dot;
    }

    /// <summary>Decides the file's decimal separator from its price cells; dot when nothing tells.</summary>
    internal static DecimalSeparator DecideDecimal(IEnumerable<string> cells)
    {
        int comma = 0, dot = 0;
        foreach (var raw in cells)
        {
            var s = raw.Trim().TrimEnd('%', 'K', 'k', 'M', 'm', 'B', 'b');
            var lastComma = s.LastIndexOf(',');
            var lastDot = s.LastIndexOf('.');
            if (lastComma < 0 && lastDot < 0) continue;
            var tail = s.Length - Math.Max(lastComma, lastDot) - 1;
            if (lastComma > lastDot) { if (lastDot >= 0 || tail != 3) comma++; }
            else if (lastDot > lastComma) { if (lastComma >= 0 || tail != 3) dot++; }
        }
        return comma > dot ? DecimalSeparator.Comma : DecimalSeparator.Dot;
    }

    internal static DateOrder DecideDateOrder(IEnumerable<string> cells, DateOrder fallback)
    {
        foreach (var c in cells)
        {
            var parts = c.Trim().Split('/', '-', '.');
            if (parts.Length != 3 || parts[0].Length == 4) continue;
            if (int.TryParse(parts[0], out var a) && a > 12) return DateOrder.DayFirst;
            if (int.TryParse(parts[1], out var b) && b > 12) return DateOrder.MonthFirst;
        }
        return fallback;
    }

    internal static bool TryParseDate(string raw, DateOrder order, out DateOnly date)
    {
        var s = raw.Trim();
        var space = s.IndexOf(' ');
        if (space > 0 && s.Contains(':')) s = s[..space]; // drop a time part
        var inv = CultureInfo.InvariantCulture;
        if (DateOnly.TryParseExact(s, IsoFormats, inv, DateTimeStyles.None, out date)) return true;
        if (DateOnly.TryParseExact(s, NamedMonthFormats, inv, DateTimeStyles.AllowWhiteSpaces, out date)) return true;
        string[] numeric = order == DateOrder.DayFirst
            ? ["dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "d.M.yyyy"]
            : ["MM/dd/yyyy", "M/d/yyyy", "MM-dd-yyyy", "M-d-yyyy", "MM.dd.yyyy", "M.d.yyyy"];
        return DateOnly.TryParseExact(s, numeric, inv, DateTimeStyles.None, out date);
    }

    private static string Cell(List<string> row, int index) => index < row.Count ? row[index] : "";

    private static decimal? Optional(List<string> row, Dictionary<string, int> map, string field, DecimalSeparator dec, int rowNo, List<ImportWarning> warnings)
    {
        if (!map.TryGetValue(field, out var idx)) return null;
        var raw = Cell(row, idx);
        if (string.IsNullOrWhiteSpace(raw) || raw.Trim() is "-" or "--") return null;
        if (TryParseNumber(raw, dec, out var v)) return v;
        warnings.Add(new(rowNo, $"Cannot read {field.ToLowerInvariant()} '{raw}'; left empty."));
        return null;
    }
}
