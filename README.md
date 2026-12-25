# EgxSharp

**Clean Egyptian Exchange (EGX) market data for .NET: prices, indices, dividends, splits, financials, disclosures and technical indicators, behind one typed API.**

[![CI](https://github.com/hassan51993/EgxSharp/actions/workflows/ci.yml/badge.svg)](https://github.com/hassan51993/EgxSharp/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4.svg)](https://dotnet.microsoft.com/)
![Status: preview](https://img.shields.io/badge/status-0.x%20preview-orange.svg)

> **Work in progress. Not final. Not for production use yet.**
> Versions stay at 0.x until 1.0. APIs may change without notice.

Every EGX data source spells tickers differently (`COMI`, `COMI.CA`, `COMI.EGX`), skips days, repeats rows
and ignores splits. EgxSharp reads the data you are allowed to use, cleans it into one shape, adjusts it for
corporate actions, and computes indicators, so your app starts from numbers it can trust.

## Quick start

```bash
git clone https://github.com/hassan51993/EgxSharp && cd EgxSharp
dotnet test EgxSharp.slnx
dotnet run --project src/EgxSharp.Web --urls http://127.0.0.1:5080
```

No account, key or network is needed: the repo ships **synthetic** sample data (5 made-up companies, 2 made-up indices).

![EgxSharp demo site: candlestick chart with Bollinger Bands, volume and MACD on synthetic data](docs/images/demo-security.png)

## What you get

| | |
| --- | --- |
| **Library** `src/EgxSharp` | `EgxClient`: securities and sectors, daily prices and volumes, indices, dividends, splits, financial statements, disclosures, SMA / EMA / RSI / MACD / Bollinger |
| **Cleaning** | one bar per day, normalized tickers, impossible rows dropped, EGX Sunday–Thursday week, every fix reported |
| **Adjustment** | back-adjusted prices for splits, bonus issues and cash dividends |
| **API** `src/EgxSharp.Api` | ASP.NET Core Minimal API over the library, RFC 7807 errors |
| **Demo** `src/EgxSharp.Web` | Blazor site: search, candles, indicators, volume, financials, disclosures |
| **Tests** | unit and integration tests, run on every push |

## Examples

Copy, paste, run. These use the sample folder; point `FileDataSource` at your own data the same way.

### Prices, cleaned and adjusted

```csharp
using EgxSharp;
using EgxSharp.Models;
using EgxSharp.Providers.Files;

var client = EgxClient.FromSource(new FileDataSource("samples/data"));

var result = await client.GetDailyBarsAsync("SMPBK.CA", new(2026, 1, 1), new(2026, 6, 30), adjusted: true);
foreach (var bar in result.Bars.TakeLast(5))
    Console.WriteLine($"{bar.Date}  close {bar.Close}  volume {bar.Volume:N0}");
Console.WriteLine($"{result.Issues.Count} data issues found and reported");
```

### An index (EGX30 in your data, SAMPLE30 in the sample)

```csharp
var index = await client.GetIndexValuesAsync("SAMPLE30", new(2026, 1, 1), new(2026, 12, 31));
var change = index[^1].Close / index[0].Close - 1;
Console.WriteLine($"SAMPLE30 {index[0].Close} -> {index[^1].Close} ({change:P1})");
```

With your own folder, save the EGX30 history as `indices/EGX30.csv` and ask for `"EGX30"`.

### RSI and MACD

```csharp
var rsi = await client.GetIndicatorAsync("SMPBK", IndicatorKind.Rsi, new(2026, 6, 1), new(2026, 12, 24));
Console.WriteLine($"RSI(14) on {rsi.Dates[^1]}: {rsi.Lines["rsi"][^1]:F1}");

var macd = await client.GetIndicatorAsync("SMPBK", IndicatorKind.Macd, new(2026, 6, 1), new(2026, 12, 24));
Console.WriteLine($"MACD {macd.Lines["macd"][^1]:F2}, signal {macd.Lines["signal"][^1]:F2}");
```

### Dividends, splits, financials, disclosures

```csharp
var dividends = await client.GetDividendsAsync("SMPBK");
var splits = await client.GetSplitsAsync("SMPIN");
var income = await client.GetFinancialStatementsAsync("SMPBK", StatementType.Income, PeriodType.Annual);
var news = await client.GetDisclosuresAsync("SMPBK");
```

### The HTTP API

```bash
dotnet run --project src/EgxSharp.Api --urls http://127.0.0.1:5090
curl "http://127.0.0.1:5090/api/securities/SMPBK.CA/prices?from=2026-12-01&adjusted=true"
curl "http://127.0.0.1:5090/api/securities/SMPBK/indicators/macd?from=2026-06-01"
curl "http://127.0.0.1:5090/api/indices/SAMPLE30?from=2026-12-01"
```

### Dependency injection

```csharp
builder.Services.AddEgxSharpFromFolder("/path/to/data");
// inject EgxClient anywhere
```

## Data

**EgxSharp ships no market data.** It is a client: you bring data you are allowed to use, and you are
responsible for that source's terms. The data in `samples/data` is entirely made up.

| Source | Status |
| --- | --- |
| Your own CSV/JSON folder | supported, the default ([format](docs/data-folder.md), [import any export](docs/importing.md)) |
| EODHD | optional adapter, needs your own API token |
| EGX website | not used: terms of use not confirmed |
| Yahoo Finance | not included: personal use only |

See [docs/data-sources.md](docs/data-sources.md) and [DISCLAIMER.md](DISCLAIMER.md).

## Docs

[Getting started](docs/getting-started.md) · [Data folder format](docs/data-folder.md) · [Importing price files](docs/importing.md) ·
[Cleaning and adjustment](docs/cleaning.md) · [Market holidays](docs/holidays.md) · [Indicators](docs/indicators.md) · [HTTP API](docs/api.md) ·
[Data sources](docs/data-sources.md) · Arabic overview: [README.ar.md](README.ar.md)

## Contributing

Issues and pull requests are welcome. Start with [CONTRIBUTING.md](CONTRIBUTING.md) and the list of
[good first issues](docs/good-first-issues.md).

## License

[MIT](LICENSE). Not investment advice.
