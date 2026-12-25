using System.Globalization;
using EgxSharp.Models;

namespace EgxSharp.Web.Services;

/// <summary>Small helpers the pages share. Dates come from the data, never from the clock.</summary>
public static class MarketData
{
    /// <summary>The newest bar we have for a security, or null when there is none.</summary>
    public static async Task<DailyBar?> GetLatestBarAsync(this EgxClient client, string symbol, CancellationToken ct = default)
    {
        var all = await client.GetDailyBarsAsync(symbol, DateOnly.MinValue, DateOnly.MaxValue, ct: ct);
        return all.Bars.Count == 0 ? null : all.Bars[^1];
    }

    /// <summary>First and last dates of a security's price history.</summary>
    public static async Task<(DateOnly First, DateOnly Last)?> GetPriceDateRangeAsync(this EgxClient client, string symbol, CancellationToken ct = default)
    {
        var all = await client.GetDailyBarsAsync(symbol, DateOnly.MinValue, DateOnly.MaxValue, ct: ct);
        return all.Bars.Count == 0 ? null : (all.Bars[0].Date, all.Bars[^1].Date);
    }

    /// <summary>All values of an index, oldest first.</summary>
    public static Task<IReadOnlyList<IndexValue>> GetAllIndexValuesAsync(this EgxClient client, string code, CancellationToken ct = default) =>
        client.GetIndexValuesAsync(code, DateOnly.MinValue, DateOnly.MaxValue, ct);

    /// <summary>Parses yyyy-MM-dd; null when missing or malformed.</summary>
    public static DateOnly? TryParseDate(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>The default window: six months back from the latest data date, clamped to the first date.</summary>
    public static DateOnly DefaultFrom(DateOnly first, DateOnly last)
    {
        var from = last.AddMonths(-6);
        return from < first ? first : from;
    }
}

/// <summary>Display formatting, culture-independent so pages read the same on any server.</summary>
public static class Fmt
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Price(decimal v) => v.ToString("N2", Inv);
    public static string Price(decimal? v) => v is null ? "—" : Price(v.Value);
    public static string Number(long v) => v.ToString("N0", Inv);
    public static string Number(decimal v) => v.ToString("N0", Inv);
    public static string Date(DateOnly d) => d.ToString("yyyy-MM-dd", Inv);
    public static string Date(DateOnly? d) => d is null ? "—" : Date(d.Value);
    public static string Ratio(decimal v) => v.ToString("0.####", Inv);
    public static string Percent(double v) => v.ToString("+0.00;-0.00;0.00", Inv) + "%";

    /// <summary>Splits "NetIncome" into "Net Income".</summary>
    public static string ItemName(string key)
    {
        var sb = new System.Text.StringBuilder(key.Length + 4);
        for (var i = 0; i < key.Length; i++)
        {
            if (i > 0 && char.IsUpper(key[i]) && !char.IsUpper(key[i - 1])) sb.Append(' ');
            sb.Append(key[i]);
        }
        return sb.ToString();
    }
}
