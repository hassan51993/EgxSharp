# Data sources

EgxSharp is a client. It ships no market data, and the only data in the repository is synthetic.
You are responsible for the terms of any source you connect.

| Source | In EgxSharp | Terms in short |
| --- | --- | --- |
| Your own CSV/JSON files | `FileDataSource` (default) | your data, your responsibility |
| [EODHD](https://eodhd.com) | `EodhdProvider` (optional, prices, dividends, splits) | needs your own API token; the free plan is for personal use and limited to 20 calls a day |
| EGX website | not supported | terms of use not confirmed; no scraping until they are |
| Yahoo Finance | not supported | data is for personal use only |
| Other APIs (Twelve Data, Alpha Vantage, Finnhub) | not yet | official APIs with your own key; adapters may come later |
| [EGX indices dataset on Mendeley Data](https://data.mendeley.com/datasets/7chdr568x7/2) | not supported | listed as CC BY 4.0, but its page says the data was bought from EGID, so the right to relicense it is unclear |
| investing.com, stockanalysis.com and similar sites | not supported | websites, not data APIs; their terms do not allow automated collection |

As of December 2026 we have not found a free source of EGX data that needs no account and whose
terms clearly allow automated use and reuse. If you know one, please open an issue with a link to
its terms.

`EodhdProvider` is tested only against recorded responses, not a live account. Its exchange suffix
for Egypt is `.EGX`.

## Redistribution

Pointing the API or the demo site at real data and opening it to the public may count as
redistributing that data. Keep real-data deployments private unless your source allows it.
