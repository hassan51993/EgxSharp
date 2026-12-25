using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using EgxSharp.Models;
using EgxSharp.Symbols;

namespace EgxSharp.Providers.Files;

/// <summary>
/// Reads every data kind from a local folder the user controls. Layout:
/// <code>
/// securities.json        list of Security
/// sectors.json           list of SectorInfo
/// prices/{SYMBOL}.csv    Date,Open,High,Low,Close,Volume[,Turnover]
/// indices/{CODE}.csv     Date,Close[,Open,High,Low]
/// dividends.csv          Symbol,ExDate,AmountPerShare[,Currency,PaymentDate]
/// splits.csv             Symbol,Date,Ratio
/// financials/{SYMBOL}.json  list of FinancialStatement
/// disclosures.json       list of Disclosure
/// holidays.csv           Date,Name[,NameAr]
/// </code>
/// Missing files simply return empty lists.
/// </summary>
public sealed class FileDataSource :
    ISecurityCatalog, IPriceProvider, IIndexProvider, ICorporateActionProvider, IFundamentalsProvider, IDisclosureProvider, IMarketCalendar
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _root;

    public FileDataSource(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        _root = rootDirectory;
    }

    public string RootDirectory => _root;

    public async Task<IReadOnlyList<Security>> GetSecuritiesAsync(CancellationToken ct = default)
    {
        var list = await ReadJsonAsync<List<Security>>(Path.Combine(_root, "securities.json"), ct) ?? [];
        return list.Select(s => s with { Symbol = SymbolNormalizer.Normalize(s.Symbol) }).ToList();
    }

    public async Task<IReadOnlyList<SectorInfo>> GetSectorsAsync(CancellationToken ct = default) =>
        await ReadJsonAsync<List<SectorInfo>>(Path.Combine(_root, "sectors.json"), ct) ?? [];

    public async Task<IReadOnlyList<DailyBar>> GetDailyBarsAsync(string symbol, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var sym = SymbolNormalizer.Normalize(symbol);
        var path = SafeFile("prices", sym + ".csv");
        if (path is null) return [];
        var rows = await ReadCsvAsync<PriceRow>(path, ct);
        return rows
            .Where(r => r.Date >= from && r.Date <= to)
            .Select(r => new DailyBar(sym, r.Date, r.Open, r.High, r.Low, r.Close, r.Volume, r.Turnover))
            .OrderBy(b => b.Date)
            .ToList();
    }

    public Task<IReadOnlyList<string>> GetIndexCodesAsync(CancellationToken ct = default)
    {
        var dir = Path.Combine(_root, "indices");
        IReadOnlyList<string> codes = Directory.Exists(dir)
            ? Directory.GetFiles(dir, "*.csv").Select(f => Path.GetFileNameWithoutExtension(f).ToUpperInvariant()).Order().ToList()
            : [];
        return Task.FromResult(codes);
    }

    public async Task<IReadOnlyList<IndexValue>> GetIndexValuesAsync(string indexCode, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(indexCode);
        var code = indexCode.Trim().ToUpperInvariant();
        var path = SafeFile("indices", code + ".csv");
        if (path is null) return [];
        var rows = await ReadCsvAsync<IndexRow>(path, ct);
        return rows
            .Where(r => r.Date >= from && r.Date <= to)
            .Select(r => new IndexValue(code, r.Date, r.Close, r.Open, r.High, r.Low))
            .OrderBy(v => v.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<Dividend>> GetDividendsAsync(string symbol, CancellationToken ct = default)
    {
        var sym = SymbolNormalizer.Normalize(symbol);
        var path = Path.Combine(_root, "dividends.csv");
        if (!File.Exists(path)) return [];
        var rows = await ReadCsvAsync<DividendRow>(path, ct);
        return rows
            .Where(r => SymbolNormalizer.Normalize(r.Symbol) == sym)
            .Select(r => new Dividend(sym, r.ExDate, r.AmountPerShare, string.IsNullOrWhiteSpace(r.Currency) ? "EGP" : r.Currency!, r.PaymentDate))
            .OrderBy(d => d.ExDate)
            .ToList();
    }

    public async Task<IReadOnlyList<Split>> GetSplitsAsync(string symbol, CancellationToken ct = default)
    {
        var sym = SymbolNormalizer.Normalize(symbol);
        var path = Path.Combine(_root, "splits.csv");
        if (!File.Exists(path)) return [];
        var rows = await ReadCsvAsync<SplitRow>(path, ct);
        return rows
            .Where(r => SymbolNormalizer.Normalize(r.Symbol) == sym)
            .Select(r => new Split(sym, r.Date, r.Ratio))
            .OrderBy(s => s.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<FinancialStatement>> GetFinancialStatementsAsync(string symbol, CancellationToken ct = default)
    {
        var sym = SymbolNormalizer.Normalize(symbol);
        var path = SafeFile("financials", sym + ".json");
        if (path is null) return [];
        var list = await ReadJsonAsync<List<FinancialStatement>>(path, ct) ?? [];
        return list.Select(s => s with { Symbol = sym }).OrderByDescending(s => s.PeriodEnd).ToList();
    }

    public async Task<IReadOnlyList<Disclosure>> GetDisclosuresAsync(string symbol, CancellationToken ct = default)
    {
        var sym = SymbolNormalizer.Normalize(symbol);
        var list = await ReadJsonAsync<List<Disclosure>>(Path.Combine(_root, "disclosures.json"), ct) ?? [];
        return list.Where(d => SymbolNormalizer.Normalize(d.Symbol) == sym)
            .Select(d => d with { Symbol = sym })
            .OrderByDescending(d => d.Date)
            .ToList();
    }

    public async Task<IReadOnlyList<MarketHoliday>> GetHolidaysAsync(CancellationToken ct = default)
    {
        var path = Path.Combine(_root, "holidays.csv");
        if (!File.Exists(path)) return [];
        var rows = await ReadCsvAsync<HolidayRow>(path, ct);
        return rows
            .GroupBy(r => r.Date)
            .Select(g => g.First())
            .Select(r => new MarketHoliday(r.Date, r.Name, string.IsNullOrWhiteSpace(r.NameAr) ? null : r.NameAr))
            .OrderBy(h => h.Date)
            .ToList();
    }

    /// <summary>Builds a path inside the data folder and refuses anything that escapes it.</summary>
    private string? SafeFile(string folder, string fileName)
    {
        if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || fileName.Contains(".."))
            return null;
        var dir = Path.GetFullPath(Path.Combine(_root, folder));
        var full = Path.GetFullPath(Path.Combine(dir, fileName));
        if (!full.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return null;
        return File.Exists(full) ? full : null;
    }

    private static async Task<T?> ReadJsonAsync<T>(string path, CancellationToken ct)
    {
        if (!File.Exists(path)) return default;
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, Json, ct);
    }

    private static async Task<List<T>> ReadCsvAsync<T>(string path, CancellationToken ct) where T : new()
    {
        var text = await File.ReadAllTextAsync(path, ct);
        return SimpleCsv.Read<T>(text);
    }

    private sealed class PriceRow
    {
        public DateOnly Date { get; set; }
        public decimal Open { get; set; }
        public decimal High { get; set; }
        public decimal Low { get; set; }
        public decimal Close { get; set; }
        public long Volume { get; set; }
        public decimal? Turnover { get; set; }
    }

    private sealed class IndexRow
    {
        public DateOnly Date { get; set; }
        public decimal Close { get; set; }
        public decimal? Open { get; set; }
        public decimal? High { get; set; }
        public decimal? Low { get; set; }
    }

    private sealed class DividendRow
    {
        public string Symbol { get; set; } = "";
        public DateOnly ExDate { get; set; }
        public decimal AmountPerShare { get; set; }
        public string? Currency { get; set; }
        public DateOnly? PaymentDate { get; set; }
    }

    private sealed class HolidayRow
    {
        public DateOnly Date { get; set; }
        public string Name { get; set; } = "";
        public string? NameAr { get; set; }
    }

    private sealed class SplitRow
    {
        public string Symbol { get; set; } = "";
        public DateOnly Date { get; set; }
        public decimal Ratio { get; set; }
    }
}
