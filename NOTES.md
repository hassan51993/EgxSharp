# NOTES (for whoever continues this work)

Last updated: 2026-12-25 (UTC).

## State
- First release scope is built and tested locally: prices + volumes, indices, dividends/splits
  with price adjustment, company/sector catalog, financial statements, disclosures,
  technical indicators (SMA, EMA, RSI, MACD, Bollinger), Minimal API, Blazor demo site.
- Default data source is `FileDataSource` over a local folder. `samples/data` is SYNTHETIC
  (seed 42, regenerate with `dotnet run --project tools/EgxSharp.SampleGen -- samples/data`).
- Optional `EodhdProvider` (prices, dividends, splits) is tested only with a fake HTTP handler.
- Test suites: `tests/EgxSharp.Tests` (library unit tests + API integration tests) and
  `tests/EgxSharp.Web.Tests` (Blazor pages, server-rendered HTML).
- Version 0.1.0-preview.1. Not published to NuGet.
- Public on GitHub (hassan51993/EgxSharp). Merged: docs (#1), market holidays + 400 for bad query values (#2),
  English-only WIP notice (#3), launch README + contributing + issue templates (#4), CSV price importer (#5).
  The WIP notice was replaced by an educational-use-only notice (English only).
- CI: one ubuntu-latest job, path filters, cancel-in-progress. Green on main.

## Holds (need the maintainer's approval)
- CI runs only while the repo is public (standard runners are free there); never enable it on a private copy.
- Publishing to NuGet, creating any account (EODHD etc.), any spending.

## Open data-source questions
- EGX website terms (prices, indices, disclosures): not read; site did not respond during research.
- Index values (EGX30/EGX70): no confirmed free, terms-clean source yet.
- Dividends/splits: EODHD has endpoints; coverage of EGX not verified.
- Company/sector catalog: need a permitted source for the real list (names, ISINs, sectors).
- Financial statements: likely paid (EODHD fundamentals) or manual entry from published reports.
- Disclosures: EGX site, terms unknown.
- Yahoo Finance: left out (personal use only).

## Known gaps / next steps
1. Real data: import CSV files you are allowed to use (`tools/EgxSharp.Import`), or EODHD with your own account.
2. Holiday list: `holidays.csv` is supported, but no official list is shipped.
3. Blazor interactive controls are covered only through URL parameters in tests (no browser run).
4. Unknown symbols on the Blazor site return HTTP 200 with a friendly message (404 replaced the page in .NET 10).
5. Index providers beyond files; adapters for Twelve Data / Alpha Vantage after terms checks.
6. Starter tasks for contributors: docs/good-first-issues.md.

## How to run (local)
```
dotnet build EgxSharp.slnx
dotnet test EgxSharp.slnx
dotnet run --project src/EgxSharp.Web --urls http://127.0.0.1:5080
dotnet run --project src/EgxSharp.Api --urls http://127.0.0.1:5090
```
