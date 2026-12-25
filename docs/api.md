# HTTP API

`src/EgxSharp.Api` is an ASP.NET Core Minimal API over `EgxClient`. It serves whatever data folder
it is pointed at (`EgxSharp:DataDirectory`, default `samples/data`). It has no authentication, so run it
locally or behind your own gateway. Serving real market data publicly may count as redistribution;
see [data-sources.md](data-sources.md).

Dates are `yyyy-MM-dd`. `from` and `to` are optional; leaving them out means all data.
`{symbol}` accepts any spelling `FindSecurityAsync` accepts (ticker, `.CA`/`.EGX` alias, ISIN, name).

| Method and path | Query | Returns |
| --- | --- | --- |
| `GET /` | | name, work-in-progress notice, endpoint list |
| `GET /api/sectors` | | sectors |
| `GET /api/securities` | `sector`, `q` | securities; `q` matches ticker, name or alias |
| `GET /api/securities/{symbol}` | | one security |
| `GET /api/securities/{symbol}/prices` | `from`, `to`, `adjusted` | `{ symbol, adjusted, bars, issues }` |
| `GET /api/securities/{symbol}/volume` | `from`, `to` | `{ symbol, tradingDays, totalVolume, totalTurnover, averageDailyVolume }` |
| `GET /api/securities/{symbol}/dividends` | | dividends |
| `GET /api/securities/{symbol}/splits` | | splits |
| `GET /api/securities/{symbol}/financials` | `type`, `period` | statements, newest first |
| `GET /api/securities/{symbol}/disclosures` | | disclosures, newest first |
| `GET /api/securities/{symbol}/indicators/{kind}` | `period`, `from`, `to` | `{ symbol, indicator, period, dates, lines }` |
| `GET /api/indices` | | index codes |
| `GET /api/indices/{code}` | `from`, `to` | index values |

`kind` is `sma`, `ema`, `rsi`, `macd` or `bollinger`. `period` must be 1 to 500.
`type` is `Income`, `BalanceSheet` or `CashFlow`; `period` (financials) is `Annual` or `Quarterly`.

## Errors

Errors are RFC 7807 problem details (`application/problem+json`).

| Status | When |
| --- | --- |
| 400 | `from` after `to`, unknown indicator, period out of range, bad enum value |
| 404 | unknown symbol or index code |

## Examples

```bash
curl "http://127.0.0.1:5090/api/securities/SMPBK.CA/prices?from=2026-01-01&to=2026-01-31&adjusted=true"
curl "http://127.0.0.1:5090/api/securities/SMPTL/indicators/macd?from=2026-01-01"
curl "http://127.0.0.1:5090/api/securities/SMPBK/financials?type=Income&period=Annual"
```
