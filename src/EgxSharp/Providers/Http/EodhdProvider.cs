using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using EgxSharp.Models;
using EgxSharp.Symbols;

namespace EgxSharp.Providers.Http;

public sealed class EodhdOptions
{
    public string ApiToken { get; set; } = "";
    public string BaseUrl { get; set; } = "https://eodhd.com/api/";
    /// <summary>EODHD's exchange code for the Egyptian Exchange.</summary>
    public string ExchangeSuffix { get; set; } = ".EGX";
}

/// <summary>
/// Optional adapter for EODHD (https://eodhd.com). Needs the user's own API token;
/// the token and the data are the user's, under EODHD's terms. Not used by default.
/// Endpoint shapes follow EODHD's public API (eod, div, splits) and are not yet
/// verified against a live account.
/// </summary>
public sealed class EodhdProvider : IPriceProvider, ICorporateActionProvider
{
    private readonly HttpClient _http;
    private readonly EodhdOptions _options;

    public EodhdProvider(HttpClient http, EodhdOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ApiToken))
            throw new ArgumentException("EODHD needs your own API token (EodhdOptions.ApiToken).", nameof(options));
        _http = http;
        _options = options;
        _http.BaseAddress ??= new Uri(options.BaseUrl);
    }

    public async Task<IReadOnlyList<DailyBar>> GetDailyBarsAsync(string symbol, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var sym = SymbolNormalizer.Normalize(symbol);
        var url = $"eod/{Uri.EscapeDataString(sym + _options.ExchangeSuffix)}?fmt=json&period=d&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&api_token={Uri.EscapeDataString(_options.ApiToken)}";
        var rows = await _http.GetFromJsonAsync<List<EodRow>>(url, ct) ?? [];
        return rows.Select(r => new DailyBar(sym, DateOnly.ParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture), r.Open, r.High, r.Low, r.Close, r.Volume)).ToList();
    }

    public async Task<IReadOnlyList<Dividend>> GetDividendsAsync(string symbol, CancellationToken ct = default)
    {
        var sym = SymbolNormalizer.Normalize(symbol);
        var url = $"div/{Uri.EscapeDataString(sym + _options.ExchangeSuffix)}?fmt=json&api_token={Uri.EscapeDataString(_options.ApiToken)}";
        var rows = await _http.GetFromJsonAsync<List<DivRow>>(url, ct) ?? [];
        return rows.Select(r => new Dividend(
                sym,
                DateOnly.ParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                r.Value,
                string.IsNullOrWhiteSpace(r.Currency) ? "EGP" : r.Currency!,
                string.IsNullOrWhiteSpace(r.PaymentDate) ? null : DateOnly.ParseExact(r.PaymentDate!, "yyyy-MM-dd", CultureInfo.InvariantCulture)))
            .ToList();
    }

    public async Task<IReadOnlyList<Split>> GetSplitsAsync(string symbol, CancellationToken ct = default)
    {
        var sym = SymbolNormalizer.Normalize(symbol);
        var url = $"splits/{Uri.EscapeDataString(sym + _options.ExchangeSuffix)}?fmt=json&api_token={Uri.EscapeDataString(_options.ApiToken)}";
        var rows = await _http.GetFromJsonAsync<List<SplitRow>>(url, ct) ?? [];
        return rows.Select(r => new Split(sym, DateOnly.ParseExact(r.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture), ParseRatio(r.Split)))
            .Where(s => s.Ratio > 0)
            .ToList();
    }

    /// <summary>EODHD writes splits as "new/old", for example "2.000000/1.000000".</summary>
    internal static decimal ParseRatio(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        var parts = text.Split('/');
        if (parts.Length != 2) return 0;
        if (!decimal.TryParse(parts[0], NumberStyles.Number, CultureInfo.InvariantCulture, out var n)) return 0;
        if (!decimal.TryParse(parts[1], NumberStyles.Number, CultureInfo.InvariantCulture, out var d) || d == 0) return 0;
        return n / d;
    }

    private sealed class EodRow
    {
        [JsonPropertyName("date")] public string Date { get; set; } = "";
        [JsonPropertyName("open")] public decimal Open { get; set; }
        [JsonPropertyName("high")] public decimal High { get; set; }
        [JsonPropertyName("low")] public decimal Low { get; set; }
        [JsonPropertyName("close")] public decimal Close { get; set; }
        [JsonPropertyName("volume")] public long Volume { get; set; }
    }

    private sealed class DivRow
    {
        [JsonPropertyName("date")] public string Date { get; set; } = "";
        [JsonPropertyName("value")] public decimal Value { get; set; }
        [JsonPropertyName("currency")] public string? Currency { get; set; }
        [JsonPropertyName("paymentDate")] public string? PaymentDate { get; set; }
    }

    private sealed class SplitRow
    {
        [JsonPropertyName("date")] public string Date { get; set; } = "";
        [JsonPropertyName("split")] public string? Split { get; set; }
    }
}
