using EgxSharp.Models;

namespace EgxSharp.Providers;

/// <summary>
/// Each data kind sits behind its own interface, so a source can be swapped
/// (local files, EODHD, ...) without touching the code that uses it.
/// EgxSharp is a client: it never ships or redistributes market data.
/// </summary>
public interface ISecurityCatalog
{
    Task<IReadOnlyList<Security>> GetSecuritiesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SectorInfo>> GetSectorsAsync(CancellationToken ct = default);
}

public interface IPriceProvider
{
    Task<IReadOnlyList<DailyBar>> GetDailyBarsAsync(string symbol, DateOnly from, DateOnly to, CancellationToken ct = default);
}

public interface IIndexProvider
{
    Task<IReadOnlyList<string>> GetIndexCodesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<IndexValue>> GetIndexValuesAsync(string indexCode, DateOnly from, DateOnly to, CancellationToken ct = default);
}

public interface ICorporateActionProvider
{
    Task<IReadOnlyList<Dividend>> GetDividendsAsync(string symbol, CancellationToken ct = default);
    Task<IReadOnlyList<Split>> GetSplitsAsync(string symbol, CancellationToken ct = default);
}

public interface IFundamentalsProvider
{
    Task<IReadOnlyList<FinancialStatement>> GetFinancialStatementsAsync(string symbol, CancellationToken ct = default);
}

public interface IDisclosureProvider
{
    Task<IReadOnlyList<Disclosure>> GetDisclosuresAsync(string symbol, CancellationToken ct = default);
}

/// <summary>Known market closures, so the cleaner does not report them as missing trading days.</summary>
public interface IMarketCalendar
{
    Task<IReadOnlyList<MarketHoliday>> GetHolidaysAsync(CancellationToken ct = default);
}
