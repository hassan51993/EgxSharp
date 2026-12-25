using EgxSharp.Cleaning;
using EgxSharp.Indicators;
using EgxSharp.Models;
using EgxSharp.Providers;
using EgxSharp.Symbols;

namespace EgxSharp;

public enum IndicatorKind { Sma, Ema, Rsi, Macd, Bollinger }

/// <summary>One indicator line, aligned with the bars it was computed from.</summary>
public sealed record IndicatorSeries(string Name, IReadOnlyList<DateOnly> Dates, IReadOnlyDictionary<string, IReadOnlyList<double?>> Lines);

/// <summary>
/// The single entry point: every data kind through one object, with cleaning and
/// price adjustment applied on the way out.
/// </summary>
public sealed class EgxClient
{
    /// <summary>Calendar days of history read before an indicator's start date.</summary>
    public const int WarmupDays = 300;

    private readonly ISecurityCatalog _catalog;
    private readonly IPriceProvider _prices;
    private readonly IIndexProvider _indices;
    private readonly ICorporateActionProvider _actions;
    private readonly IFundamentalsProvider _fundamentals;
    private readonly IDisclosureProvider _disclosures;
    private readonly IMarketCalendar? _calendar;

    public EgxClient(
        ISecurityCatalog catalog,
        IPriceProvider prices,
        IIndexProvider indices,
        ICorporateActionProvider actions,
        IFundamentalsProvider fundamentals,
        IDisclosureProvider disclosures,
        IMarketCalendar? calendar = null)
    {
        _catalog = catalog;
        _prices = prices;
        _indices = indices;
        _actions = actions;
        _fundamentals = fundamentals;
        _disclosures = disclosures;
        _calendar = calendar;
    }

    /// <summary>Uses one object that implements every interface, such as <see cref="Providers.Files.FileDataSource"/>.</summary>
    public static EgxClient FromSource<T>(T source)
        where T : ISecurityCatalog, IPriceProvider, IIndexProvider, ICorporateActionProvider, IFundamentalsProvider, IDisclosureProvider =>
        new(source, source, source, source, source, source, source as IMarketCalendar);

    public Task<IReadOnlyList<Security>> GetSecuritiesAsync(CancellationToken ct = default) => _catalog.GetSecuritiesAsync(ct);

    public Task<IReadOnlyList<SectorInfo>> GetSectorsAsync(CancellationToken ct = default) => _catalog.GetSectorsAsync(ct);

    /// <summary>Finds a security by ticker, provider spelling, alias, ISIN, or English/Arabic name.</summary>
    public async Task<Security?> FindSecurityAsync(string query, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        var all = await _catalog.GetSecuritiesAsync(ct);
        var q = query.Trim();
        var norm = SymbolNormalizer.Normalize(q);
        return all.FirstOrDefault(s => s.Symbol == norm)
            ?? all.FirstOrDefault(s => s.Aliases.Any(a => SymbolNormalizer.Normalize(a) == norm))
            ?? all.FirstOrDefault(s => string.Equals(s.Isin, q, StringComparison.OrdinalIgnoreCase))
            ?? all.FirstOrDefault(s => s.NameEn.Contains(q, StringComparison.OrdinalIgnoreCase)
                                     || (s.NameAr?.Contains(q, StringComparison.Ordinal) ?? false));
    }

    public async Task<IReadOnlyList<Security>> GetSecuritiesBySectorAsync(string sector, CancellationToken ct = default)
    {
        var all = await _catalog.GetSecuritiesAsync(ct);
        return all.Where(s => string.Equals(s.Sector, sector, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>Daily bars, cleaned. With <paramref name="adjusted"/> true, older prices are back-adjusted for splits and dividends.</summary>
    public async Task<CleanResult> GetDailyBarsAsync(string symbol, DateOnly from, DateOnly to, bool adjusted = false, CleanOptions? clean = null, CancellationToken ct = default)
    {
        if (from > to) throw new ArgumentException("'from' must be on or before 'to'.");
        var sym = await ResolveSymbolAsync(symbol, ct);
        var raw = await _prices.GetDailyBarsAsync(sym, from, to, ct);
        var cleaned = PriceCleaner.Clean(raw, await WithHolidaysAsync(clean, ct));
        if (!adjusted || cleaned.Bars.Count == 0) return cleaned;
        var splits = await _actions.GetSplitsAsync(sym, ct);
        var dividends = await _actions.GetDividendsAsync(sym, ct);
        return cleaned with { Bars = PriceAdjuster.Adjust(cleaned.Bars, splits, dividends) };
    }

    public Task<IReadOnlyList<string>> GetIndexCodesAsync(CancellationToken ct = default) => _indices.GetIndexCodesAsync(ct);

    public Task<IReadOnlyList<IndexValue>> GetIndexValuesAsync(string indexCode, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        _indices.GetIndexValuesAsync(indexCode, from, to, ct);

    public async Task<IReadOnlyList<Dividend>> GetDividendsAsync(string symbol, CancellationToken ct = default) =>
        await _actions.GetDividendsAsync(await ResolveSymbolAsync(symbol, ct), ct);

    public async Task<IReadOnlyList<Split>> GetSplitsAsync(string symbol, CancellationToken ct = default) =>
        await _actions.GetSplitsAsync(await ResolveSymbolAsync(symbol, ct), ct);

    public async Task<IReadOnlyList<FinancialStatement>> GetFinancialStatementsAsync(string symbol, StatementType? type = null, PeriodType? period = null, CancellationToken ct = default)
    {
        var list = await _fundamentals.GetFinancialStatementsAsync(await ResolveSymbolAsync(symbol, ct), ct);
        return list.Where(s => (type is null || s.Type == type) && (period is null || s.Period == period)).ToList();
    }

    public async Task<IReadOnlyList<Disclosure>> GetDisclosuresAsync(string symbol, CancellationToken ct = default) =>
        await _disclosures.GetDisclosuresAsync(await ResolveSymbolAsync(symbol, ct), ct);

    /// <summary>Total volume and turnover over a date range.</summary>
    public async Task<(long Volume, decimal Turnover, int Days)> GetVolumeSummaryAsync(string symbol, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var bars = (await GetDailyBarsAsync(symbol, from, to, ct: ct)).Bars;
        return (bars.Sum(b => b.Volume), bars.Sum(b => b.Turnover ?? b.Close * b.Volume), bars.Count);
    }

    /// <summary>Computes an indicator on closing prices.</summary>
    public async Task<IndicatorSeries> GetIndicatorAsync(string symbol, IndicatorKind kind, DateOnly from, DateOnly to, int? period = null, bool adjusted = true, CancellationToken ct = default)
    {
        // Read extra history before 'from' so the first requested days already have values, then trim.
        var warmupFrom = from.DayNumber > WarmupDays ? from.AddDays(-WarmupDays) : DateOnly.MinValue;
        var all = (await GetDailyBarsAsync(symbol, warmupFrom, to, adjusted, ct: ct)).Bars;
        var closes = all.Select(b => (double)b.Close).ToList();
        var dates = all.Select(b => b.Date).ToList();
        var skip = dates.FindIndex(d => d >= from);
        if (skip < 0) skip = dates.Count;
        IReadOnlyDictionary<string, IReadOnlyList<double?>> lines = kind switch
        {
            IndicatorKind.Sma => One("sma", TechnicalIndicators.Sma(closes, period ?? 20)),
            IndicatorKind.Ema => One("ema", TechnicalIndicators.Ema(closes, period ?? 20)),
            IndicatorKind.Rsi => One("rsi", TechnicalIndicators.Rsi(closes, period ?? 14)),
            IndicatorKind.Macd => Macd(TechnicalIndicators.Macd(closes)),
            IndicatorKind.Bollinger => Boll(TechnicalIndicators.Bollinger(closes, period ?? 20)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        var trimmed = lines.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<double?>)kv.Value.Skip(skip).ToList());
        return new IndicatorSeries(kind.ToString().ToLowerInvariant(), dates.Skip(skip).ToList(), trimmed);

        static Dictionary<string, IReadOnlyList<double?>> One(string n, IReadOnlyList<double?> v) => new() { [n] = v };
        static Dictionary<string, IReadOnlyList<double?>> Macd(MacdResult r) => new() { ["macd"] = r.Macd, ["signal"] = r.Signal, ["histogram"] = r.Histogram };
        static Dictionary<string, IReadOnlyList<double?>> Boll(BollingerResult r) => new() { ["middle"] = r.Middle, ["upper"] = r.Upper, ["lower"] = r.Lower };
    }

    /// <summary>Known market closures from the calendar, if one was given; otherwise empty.</summary>
    public async Task<IReadOnlyList<MarketHoliday>> GetHolidaysAsync(CancellationToken ct = default) =>
        _calendar is null ? [] : await _calendar.GetHolidaysAsync(ct);

    /// <summary>Adds the calendar's holidays to the options' own list, so they are not reported as gaps.</summary>
    private async Task<CleanOptions?> WithHolidaysAsync(CleanOptions? clean, CancellationToken ct)
    {
        if (_calendar is null) return clean;
        var holidays = await _calendar.GetHolidaysAsync(ct);
        if (holidays.Count == 0) return clean;
        var merged = new HashSet<DateOnly>(holidays.Select(h => h.Date));
        if (clean is not null) merged.UnionWith(clean.Holidays);
        return new CleanOptions
        {
            DropZeroVolume = clean?.DropZeroVolume ?? false,
            ReportGaps = clean?.ReportGaps ?? true,
            Holidays = merged,
        };
    }

    private async Task<string> ResolveSymbolAsync(string symbol, CancellationToken ct)
    {
        var found = await FindSecurityAsync(symbol, ct);
        return found?.Symbol ?? SymbolNormalizer.Normalize(symbol);
    }
}
