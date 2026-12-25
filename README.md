# EgxSharp

> **Work in progress. Not final. Not for production use yet.**
> Versions stay at 0.x until 1.0. APIs may change without notice.
>
> **تحت التطوير. مش نسخة نهائية. ومش للاستخدام في production لسه.**
> الإصدارات هتفضل 0.x لحد 1.0، والـ API ممكن يتغير.

EgxSharp is a .NET client library for Egyptian Exchange (EGX) data: daily prices and volumes,
index values, dividends and splits (with price adjustment), company and sector info,
financial statements, disclosures, and technical indicators (SMA, EMA, RSI, MACD, Bollinger Bands).

**EgxSharp ships no market data.** It reads data you are allowed to use (your own files, or a
provider account you hold) and cleans it into one shape. See [DISCLAIMER.md](DISCLAIMER.md).

Arabic README: [README.ar.md](README.ar.md) · Full docs: [docs/](docs/README.md)

## What is in the repo

| Path | What |
| --- | --- |
| `src/EgxSharp` | The library (NuGet package `EgxSharp`, not published yet) |
| `src/EgxSharp.Api` | ASP.NET Core Minimal API over the library |
| `src/EgxSharp.Web` | Blazor demo site (charts, indicators, financials, disclosures) |
| `tools/EgxSharp.SampleGen` | Writes the synthetic sample data folder |
| `samples/data` | **Synthetic** sample data: 5 made-up companies, 2 made-up indices |
| `tests/` | Unit and integration tests (xUnit) |

## Quick start

Needs the .NET 10 SDK.

```bash
dotnet build EgxSharp.slnx
dotnet test EgxSharp.slnx
dotnet run --project src/EgxSharp.Web --urls http://127.0.0.1:5080   # demo site
dotnet run --project src/EgxSharp.Api --urls http://127.0.0.1:5090   # API
```

Both read `samples/data` by default. Point them at your own folder with
`--EgxSharp:DataDirectory=/path/to/data`.

## Using the library

```csharp
using EgxSharp;
using EgxSharp.Providers.Files;

var client = EgxClient.FromSource(new FileDataSource("samples/data"));

var bank = await client.FindSecurityAsync("SMPBK.CA");   // ticker, alias, ISIN or name
var result = await client.GetDailyBarsAsync("SMPBK", new(2026, 1, 1), new(2026, 6, 30), adjusted: true);
foreach (var issue in result.Issues) Console.WriteLine($"{issue.Date}: {issue.Kind}");

var rsi = await client.GetIndicatorAsync("SMPBK", IndicatorKind.Rsi, new(2026, 1, 1), new(2026, 6, 30));
var statements = await client.GetFinancialStatementsAsync("SMPBK");
```

With dependency injection: `services.AddEgxSharpFromFolder(dataDir)` and inject `EgxClient`.

## Data sources

| Source | Status |
| --- | --- |
| Local CSV/JSON folder (`FileDataSource`) | Default. Your data, your responsibility. |
| EODHD (`EodhdProvider`) | Optional, off by default, needs your own API token. Prices, dividends, splits. Not yet verified against a live account. |
| EGX website | Not used. Terms of use not confirmed. |
| Yahoo Finance | Not included. Its data is for personal use only. |

The folder layout `FileDataSource` reads is documented in
[`FileDataSource.cs`](src/EgxSharp/Providers/Files/FileDataSource.cs).

## Cleaning rules

- One bar per day (the last duplicate wins), sorted by date, tickers normalized (`COMI.CA`, `COMI.EGX` to `COMI`).
- Rows with zero or negative prices, high below low, or negative volume are dropped and reported.
- The EGX trading week is Sunday to Thursday; Friday/Saturday dates and missing weekdays are reported.
- Adjusted prices back-adjust older bars for splits, bonus issues and cash dividends.
- Indicators read 300 extra calendar days before the start date so the range starts with values.

## API endpoints

`GET /` lists every endpoint. Main ones: `/api/securities`, `/api/securities/{symbol}/prices`,
`/indicators/{sma|ema|rsi|macd|bollinger}`, `/dividends`, `/splits`, `/financials`, `/disclosures`,
`/volume`, `/api/indices/{code}`. Errors use RFC 7807 problem details.

## License

[MIT](LICENSE). Not investment advice.
