namespace EgxSharp.Models;

/// <summary>A listed security on the Egyptian Exchange.</summary>
public sealed record Security
{
    /// <summary>Normalized ticker, for example "COMI" (no ".CA" or ".EGX" suffix).</summary>
    public required string Symbol { get; init; }
    public string? Isin { get; init; }
    public required string NameEn { get; init; }
    public string? NameAr { get; init; }
    public string? Sector { get; init; }
    public string Currency { get; init; } = "EGP";
    public bool IsActive { get; init; } = true;
    /// <summary>Other spellings providers use for the same security.</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];
}

/// <summary>One trading day for one security. Prices are in the security's currency.</summary>
public sealed record DailyBar(
    string Symbol,
    DateOnly Date,
    decimal Open,
    decimal High,
    decimal Low,
    decimal Close,
    long Volume,
    decimal? Turnover = null);

/// <summary>One trading day for an index such as EGX30.</summary>
public sealed record IndexValue(string IndexCode, DateOnly Date, decimal Close, decimal? Open = null, decimal? High = null, decimal? Low = null);

public sealed record Dividend(string Symbol, DateOnly ExDate, decimal AmountPerShare, string Currency = "EGP", DateOnly? PaymentDate = null);

/// <summary>
/// A split or bonus issue. Ratio is new shares per old share: a 2-for-1 split is 2,
/// a 1-for-4 bonus issue (one free share per four held) is 1.25.
/// </summary>
public sealed record Split(string Symbol, DateOnly Date, decimal Ratio);

public enum StatementType { Income, BalanceSheet, CashFlow }

public enum PeriodType { Annual, Quarterly }

public sealed record FinancialStatement
{
    public required string Symbol { get; init; }
    public required StatementType Type { get; init; }
    public required PeriodType Period { get; init; }
    public required DateOnly PeriodEnd { get; init; }
    public string Currency { get; init; } = "EGP";
    /// <summary>Line items, for example "Revenue" or "NetIncome", in the statement currency.</summary>
    public IReadOnlyDictionary<string, decimal> Items { get; init; } = new Dictionary<string, decimal>();
}

public sealed record Disclosure
{
    public required string Symbol { get; init; }
    public required DateOnly Date { get; init; }
    public required string Title { get; init; }
    public string? TitleAr { get; init; }
    public string? Category { get; init; }
    public string? SourceUrl { get; init; }
}

public sealed record SectorInfo(string Code, string NameEn, string? NameAr = null);

/// <summary>A day the exchange is closed although it is a Sunday-to-Thursday weekday.</summary>
public sealed record MarketHoliday(DateOnly Date, string Name, string? NameAr = null);
