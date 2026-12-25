using EgxSharp.Cleaning;
using EgxSharp.Models;
using EgxSharp.Web.Components.Charts;
using EgxSharp.Web.Services;
using Microsoft.AspNetCore.Components;

namespace EgxSharp.Web.Components.Pages;

public partial class SecurityDetail
{
    [Parameter] public string Symbol { get; set; } = "";

    // Optional starting state from the address, e.g. ?overlay=bollinger&lower=macd&chart=candles&adjusted=false&from=2026-01-01&to=2026-06-30
    [SupplyParameterFromQuery(Name = "overlay")] public string? QueryOverlay { get; set; }
    [SupplyParameterFromQuery(Name = "lower")] public string? QueryLower { get; set; }
    [SupplyParameterFromQuery(Name = "chart")] public string? QueryChart { get; set; }
    [SupplyParameterFromQuery(Name = "adjusted")] public bool? QueryAdjusted { get; set; }
    [SupplyParameterFromQuery(Name = "from")] public string? QueryFrom { get; set; }
    [SupplyParameterFromQuery(Name = "to")] public string? QueryTo { get; set; }

    private static readonly IReadOnlyList<ChartLevel> _rsiLevels =
    [
        new(70, ChartColors.Down, "70"),
        new(30, ChartColors.Up, "30"),
    ];
    private static readonly IReadOnlyList<ChartLevel> _zeroLevel = [new(0, ChartColors.Level)];

    private bool _loading = true;
    private string? _loadedFor;
    private EgxSharp.Models.Security? _security;
    private SectorInfo? _sector;
    private DateOnly _firstDate, _lastDate;

    private DateOnly From { get; set; }
    private DateOnly To { get; set; }
    private bool Adjusted { get; set; } = true;
    private string ChartType { get; set; } = "line";
    private string Overlay { get; set; } = "none";
    private string Lower { get; set; } = "rsi";
    private string Preset { get; set; } = "6m";

    private string? _error;
    private CleanResult? _result;
    private (long Volume, decimal Turnover, int Days) _volume;
    private IReadOnlyList<ChartSeries> _priceSeries = [];
    /// <summary>The price series without the close line, for candlestick mode.</summary>
    private IReadOnlyList<ChartSeries> _overlaySeries = [];
    private IReadOnlyList<ChartBand> _priceBands = [];
    private IReadOnlyList<ChartCandle> _candles = [];
    private IReadOnlyList<ChartSeries> _volumeSeries = [];
    private IReadOnlyList<ChartSeries> _lowerSeries = [];

    private IReadOnlyList<Dividend> _dividends = [];
    private IReadOnlyList<Split> _splits = [];
    private IReadOnlyList<FinancialStatement> _financials = [];
    private IReadOnlyList<Disclosure> _disclosures = [];

    private string Here => "security/" + Uri.EscapeDataString(Symbol);

    protected override async Task OnParametersSetAsync()
    {
        if (_loadedFor == Symbol) return;
        _loadedFor = Symbol;
        _loading = true;
        _security = null;
        _result = null;
        _error = null;

        _security = await Egx.FindSecurityAsync(Symbol);
        if (_security is null)
        {
            _loading = false;
            return;
        }

        var sym = _security.Symbol;
        var sectors = await Egx.GetSectorsAsync();
        _sector = sectors.FirstOrDefault(x => string.Equals(x.Code, _security.Sector, StringComparison.OrdinalIgnoreCase));
        _dividends = await Egx.GetDividendsAsync(sym);
        _splits = await Egx.GetSplitsAsync(sym);
        _financials = await Egx.GetFinancialStatementsAsync(sym);
        _disclosures = await Egx.GetDisclosuresAsync(sym);

        var range = await Egx.GetPriceDateRangeAsync(sym);
        if (range is { } r)
        {
            (_firstDate, _lastDate) = r;
            To = _lastDate;
            From = MarketData.DefaultFrom(_firstDate, _lastDate);
            Preset = "6m";
            ApplyQuery();
            await LoadPricesAsync();
        }
        else
        {
            _result = new CleanResult([], []);
        }
        _loading = false;
    }

    private void ApplyQuery()
    {
        if (QueryOverlay is "none" or "sma" or "ema" or "bollinger") Overlay = QueryOverlay;
        if (QueryLower is "rsi" or "macd") Lower = QueryLower;
        if (QueryChart is "line" or "candles") ChartType = QueryChart;
        if (QueryAdjusted is { } adj) Adjusted = adj;
        if (MarketData.TryParseDate(QueryFrom) is { } f) { From = Clamp(f); Preset = ""; }
        if (MarketData.TryParseDate(QueryTo) is { } t) { To = Clamp(t); Preset = ""; }

        DateOnly Clamp(DateOnly d) => d < _firstDate ? _firstDate : d > _lastDate ? _lastDate : d;
    }

    private async Task ApplyPresetAsync()
    {
        if (_lastDate == default) return;
        To = _lastDate;
        From = Preset switch
        {
            "1m" => _lastDate.AddMonths(-1),
            "3m" => _lastDate.AddMonths(-3),
            "6m" => _lastDate.AddMonths(-6),
            "1y" => _lastDate.AddYears(-1),
            "all" => _firstDate,
            _ => From,
        };
        if (From < _firstDate) From = _firstDate;
        await LoadPricesAsync();
    }

    private async Task ReloadAsync()
    {
        Preset = "";
        await LoadPricesAsync();
    }

    private async Task LoadPricesAsync()
    {
        if (_security is null) return;
        if (From > To)
        {
            _error = "The start date is after the end date. / تاريخ البداية بعد تاريخ النهاية.";
            return;
        }
        _error = null;
        var sym = _security.Symbol;

        _result = await Egx.GetDailyBarsAsync(sym, From, To, Adjusted);
        _volume = await Egx.GetVolumeSummaryAsync(sym, From, To);
        var bars = _result.Bars;

        _candles = bars.Select(b => new ChartCandle(b.Date, (double)b.Open, (double)b.High, (double)b.Low, (double)b.Close)).ToList();
        var series = new List<ChartSeries>
        {
            new("Close", ChartColors.Price, bars.Select(b => new ChartPoint(b.Date, (double)b.Close)).ToList()) { StrokeWidth = 1.8 },
        };
        var bands = new List<ChartBand>();

        // Indicators start from earlier data so the line is warmed up at the first visible date.
        var warmFrom = From.AddDays(-200);
        if (warmFrom < _firstDate) warmFrom = _firstDate;

        switch (Overlay)
        {
            case "sma":
                series.Add(new("SMA(20)", ChartColors.Overlay, Slice(await Egx.GetIndicatorAsync(sym, IndicatorKind.Sma, warmFrom, To, 20, Adjusted), "sma")));
                break;
            case "ema":
                series.Add(new("EMA(20)", ChartColors.Overlay, Slice(await Egx.GetIndicatorAsync(sym, IndicatorKind.Ema, warmFrom, To, 20, Adjusted), "ema")));
                break;
            case "bollinger":
                var bb = await Egx.GetIndicatorAsync(sym, IndicatorKind.Bollinger, warmFrom, To, 20, Adjusted);
                var lower = Slice(bb, "lower");
                var upper = Slice(bb, "upper");
                bands.Add(new("Bollinger(20, 2)", ChartColors.Band,
                    lower.Zip(upper, (lo, hi) => new ChartBandPoint(lo.Date, lo.Value, hi.Value)).ToList()));
                series.Add(new("Middle (SMA 20)", ChartColors.Band, Slice(bb, "middle")) { Dashed = true, StrokeWidth = 1.2 });
                break;
        }
        _priceSeries = series;
        _overlaySeries = series.Skip(1).ToList();
        _priceBands = bands;

        // Volume is shown as traded: adjustment changes prices, the summary above is raw too.
        var rawBars = Adjusted ? (await Egx.GetDailyBarsAsync(sym, From, To)).Bars : bars;
        _volumeSeries =
        [
            new("Volume", ChartColors.Volume, rawBars.Select(b => new ChartPoint(b.Date, b.Volume)).ToList()) { Kind = ChartSeriesKind.Bars },
        ];

        if (Lower == "macd")
        {
            var m = await Egx.GetIndicatorAsync(sym, IndicatorKind.Macd, warmFrom, To, adjusted: Adjusted);
            _lowerSeries =
            [
                new("Histogram", ChartColors.Up, Slice(m, "histogram")) { Kind = ChartSeriesKind.Bars, NegativeColor = ChartColors.Down },
                new("MACD", ChartColors.Price, Slice(m, "macd")),
                new("Signal", ChartColors.Overlay, Slice(m, "signal")),
            ];
        }
        else
        {
            var rsi = await Egx.GetIndicatorAsync(sym, IndicatorKind.Rsi, warmFrom, To, 14, Adjusted);
            _lowerSeries = [new("RSI(14)", ChartColors.Overlay2, Slice(rsi, "rsi"))];
        }
    }

    /// <summary>Takes one indicator line, keeping only dates inside the selected range.</summary>
    private List<ChartPoint> Slice(IndicatorSeries series, string line)
    {
        var values = series.Lines[line];
        var points = new List<ChartPoint>();
        for (var i = 0; i < series.Dates.Count; i++)
        {
            if (series.Dates[i] < From || series.Dates[i] > To) continue;
            points.Add(new ChartPoint(series.Dates[i], values[i]));
        }
        return points;
    }

    private static string TypeName(StatementType t) => t switch
    {
        StatementType.Income => "Income statement",
        StatementType.BalanceSheet => "Balance sheet",
        StatementType.CashFlow => "Cash flow",
        _ => t.ToString(),
    };

    private static string SplitMeaning(decimal ratio)
    {
        if (ratio == Math.Round(ratio) && ratio > 1) return $"{ratio:0}-for-1 split";
        if (ratio > 1)
        {
            var perShares = 1 / (ratio - 1);
            if (Math.Abs(perShares - Math.Round(perShares)) < 0.0001m)
                return $"Bonus issue: 1 free share per {Math.Round(perShares):0} held";
            return $"{Fmt.Ratio(ratio)} new shares per old share";
        }
        return ratio < 1 ? $"Reverse split ({Fmt.Ratio(ratio)} new per old)" : "No change";
    }

    private static bool IsSafeLink(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;
}
