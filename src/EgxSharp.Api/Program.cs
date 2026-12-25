using System.Text.Json.Serialization;
using EgxSharp;
using EgxSharp.Models;

var builder = WebApplication.CreateBuilder(args);

var configured = builder.Configuration["EgxSharp:DataDirectory"] ?? Path.Combine("..", "..", "samples", "data");
var dataDir = Path.IsPathRooted(configured) ? configured : Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, configured));
builder.Services.AddEgxSharpFromFolder(dataDir);
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
// Bad query values (for example ?type=Nope) answer 400, not 500, in every environment.
builder.Services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);

var app = builder.Build();
app.Logger.LogInformation("EgxSharp API reading data from {DataDirectory}", dataDir);
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapGet("/", () => Results.Ok(new
{
    name = "EgxSharp API",
    status = "Work in progress, not final, not for production use. / تحت التطوير، مش نسخة نهائية، ومش للاستخدام في production.",
    notice = "EgxSharp ships no market data. This API serves whatever data folder it is pointed at.",
    endpoints = new[]
    {
        "GET /api/securities?sector=&q=", "GET /api/securities/{symbol}", "GET /api/sectors",
        "GET /api/securities/{symbol}/prices?from=&to=&adjusted=", "GET /api/securities/{symbol}/volume?from=&to=",
        "GET /api/securities/{symbol}/dividends", "GET /api/securities/{symbol}/splits",
        "GET /api/securities/{symbol}/financials?type=&period=", "GET /api/securities/{symbol}/disclosures",
        "GET /api/securities/{symbol}/indicators/{kind}?period=&from=&to=", "GET /api/indices", "GET /api/indices/{code}?from=&to=", "GET /api/holidays?year=",
    },
}));

var api = app.MapGroup("/api");

api.MapGet("/sectors", (EgxClient c, CancellationToken ct) => c.GetSectorsAsync(ct));

api.MapGet("/securities", async (EgxClient c, string? sector, string? q, CancellationToken ct) =>
{
    IEnumerable<Security> list = await c.GetSecuritiesAsync(ct);
    if (!string.IsNullOrWhiteSpace(sector))
        list = list.Where(s => string.Equals(s.Sector, sector, StringComparison.OrdinalIgnoreCase));
    if (!string.IsNullOrWhiteSpace(q))
    {
        var term = q.Trim();
        list = list.Where(s => s.Symbol.Contains(term, StringComparison.OrdinalIgnoreCase)
                               || s.NameEn.Contains(term, StringComparison.OrdinalIgnoreCase)
                               || (s.NameAr?.Contains(term, StringComparison.Ordinal) ?? false)
                               || s.Aliases.Any(a => a.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }
    return Results.Ok(list.ToList());
});

api.MapGet("/securities/{symbol}", async (EgxClient c, string symbol, CancellationToken ct) =>
    await c.FindSecurityAsync(symbol, ct) is { } s ? Results.Ok(s) : NotFound($"Unknown symbol '{symbol}'."));

api.MapGet("/securities/{symbol}/prices", async (EgxClient c, string symbol, DateOnly? from, DateOnly? to, bool? adjusted, CancellationToken ct) =>
{
    if (await c.FindSecurityAsync(symbol, ct) is not { } s) return NotFound($"Unknown symbol '{symbol}'.");
    if (Range(from, to) is { } bad) return bad;
    var r = await c.GetDailyBarsAsync(s.Symbol, from ?? DateOnly.MinValue, to ?? DateOnly.MaxValue, adjusted ?? false, ct: ct);
    return Results.Ok(new { symbol = s.Symbol, adjusted = adjusted ?? false, bars = r.Bars, issues = r.Issues });
});

api.MapGet("/securities/{symbol}/volume", async (EgxClient c, string symbol, DateOnly? from, DateOnly? to, CancellationToken ct) =>
{
    if (await c.FindSecurityAsync(symbol, ct) is not { } s) return NotFound($"Unknown symbol '{symbol}'.");
    if (Range(from, to) is { } bad) return bad;
    var (volume, turnover, days) = await c.GetVolumeSummaryAsync(s.Symbol, from ?? DateOnly.MinValue, to ?? DateOnly.MaxValue, ct);
    return Results.Ok(new { symbol = s.Symbol, tradingDays = days, totalVolume = volume, totalTurnover = turnover, averageDailyVolume = days == 0 ? 0 : volume / days });
});

api.MapGet("/securities/{symbol}/dividends", async (EgxClient c, string symbol, CancellationToken ct) =>
    await c.FindSecurityAsync(symbol, ct) is { } s ? Results.Ok(await c.GetDividendsAsync(s.Symbol, ct)) : NotFound($"Unknown symbol '{symbol}'."));

api.MapGet("/securities/{symbol}/splits", async (EgxClient c, string symbol, CancellationToken ct) =>
    await c.FindSecurityAsync(symbol, ct) is { } s ? Results.Ok(await c.GetSplitsAsync(s.Symbol, ct)) : NotFound($"Unknown symbol '{symbol}'."));

api.MapGet("/securities/{symbol}/financials", async (EgxClient c, string symbol, StatementType? type, PeriodType? period, CancellationToken ct) =>
    await c.FindSecurityAsync(symbol, ct) is { } s ? Results.Ok(await c.GetFinancialStatementsAsync(s.Symbol, type, period, ct)) : NotFound($"Unknown symbol '{symbol}'."));

api.MapGet("/securities/{symbol}/disclosures", async (EgxClient c, string symbol, CancellationToken ct) =>
    await c.FindSecurityAsync(symbol, ct) is { } s ? Results.Ok(await c.GetDisclosuresAsync(s.Symbol, ct)) : NotFound($"Unknown symbol '{symbol}'."));

api.MapGet("/securities/{symbol}/indicators/{kind}", async (EgxClient c, string symbol, string kind, int? period, DateOnly? from, DateOnly? to, CancellationToken ct) =>
{
    if (await c.FindSecurityAsync(symbol, ct) is not { } s) return NotFound($"Unknown symbol '{symbol}'.");
    if (!Enum.TryParse<IndicatorKind>(kind, ignoreCase: true, out var k) || !Enum.IsDefined(k))
        return Results.Problem($"Unknown indicator '{kind}'. Use sma, ema, rsi, macd or bollinger.", statusCode: 400);
    if (period is < 1 or > 500) return Results.Problem("period must be between 1 and 500.", statusCode: 400);
    if (Range(from, to) is { } bad) return bad;
    var series = await c.GetIndicatorAsync(s.Symbol, k, from ?? DateOnly.MinValue, to ?? DateOnly.MaxValue, period, ct: ct);
    return Results.Ok(new { symbol = s.Symbol, indicator = series.Name, period, dates = series.Dates, lines = series.Lines });
});

api.MapGet("/holidays", async (EgxClient c, int? year, CancellationToken ct) =>
{
    var list = await c.GetHolidaysAsync(ct);
    return Results.Ok(year is null ? list : list.Where(h => h.Date.Year == year).ToList());
});

api.MapGet("/indices", (EgxClient c, CancellationToken ct) => c.GetIndexCodesAsync(ct));

api.MapGet("/indices/{code}", async (EgxClient c, string code, DateOnly? from, DateOnly? to, CancellationToken ct) =>
{
    if (Range(from, to) is { } bad) return bad;
    var codes = await c.GetIndexCodesAsync(ct);
    if (!codes.Contains(code.Trim().ToUpperInvariant())) return NotFound($"Unknown index '{code}'.");
    return Results.Ok(await c.GetIndexValuesAsync(code, from ?? DateOnly.MinValue, to ?? DateOnly.MaxValue, ct));
});

app.Run();

static IResult NotFound(string detail) => Results.Problem(detail, statusCode: 404);

static IResult? Range(DateOnly? from, DateOnly? to) =>
    from is { } f && to is { } t && f > t ? Results.Problem("'from' must be on or before 'to'.", statusCode: 400) : null;

public partial class Program;
