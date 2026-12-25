# Getting started

## Requirements

- .NET 10 SDK.
- Nothing else. No account, key or network access is needed to build, test or run the demo,
  because everything runs on the synthetic data in `samples/data`.

## Build and test

```bash
git clone https://github.com/hassan51993/EgxSharp
cd EgxSharp
dotnet build EgxSharp.slnx
dotnet test EgxSharp.slnx
```

## Run the demo site and the API

```bash
dotnet run --project src/EgxSharp.Web --urls http://127.0.0.1:5080
dotnet run --project src/EgxSharp.Api --urls http://127.0.0.1:5090
```

Open http://127.0.0.1:5080 for the site, and http://127.0.0.1:5090 for the list of API endpoints.

Both read `samples/data` by default. To use your own folder:

```bash
dotnet run --project src/EgxSharp.Api -- --EgxSharp:DataDirectory=/path/to/my-data
```

The folder layout is in [data-folder.md](data-folder.md).

## Use the library in your code

The package is not on NuGet yet, so reference the project:

```bash
dotnet add reference path/to/EgxSharp/src/EgxSharp/EgxSharp.csproj
```

```csharp
using EgxSharp;
using EgxSharp.Models;
using EgxSharp.Providers.Files;

var client = EgxClient.FromSource(new FileDataSource("samples/data"));

// Find a security by ticker, provider spelling (SMPBK.CA, SMPBK.EGX), ISIN or name.
var security = await client.FindSecurityAsync("SMPBK.CA");

// Daily bars, cleaned. adjusted: true back-adjusts for splits and dividends.
var result = await client.GetDailyBarsAsync("SMPBK", new(2026, 1, 1), new(2026, 6, 30), adjusted: true);
Console.WriteLine($"{result.Bars.Count} bars, {result.Issues.Count} data issues");

// Indicators on closing prices.
var macd = await client.GetIndicatorAsync("SMPBK", IndicatorKind.Macd, new(2026, 1, 1), new(2026, 6, 30));
var histogram = macd.Lines["histogram"];

// Everything else.
var dividends = await client.GetDividendsAsync("SMPBK");
var annualIncome = await client.GetFinancialStatementsAsync("SMPBK", StatementType.Income, PeriodType.Annual);
var disclosures = await client.GetDisclosuresAsync("SMPBK");
var index = await client.GetIndexValuesAsync("SAMPLE30", new(2026, 1, 1), new(2026, 12, 31));
```

### With dependency injection

```csharp
builder.Services.AddEgxSharpFromFolder("/path/to/data");
// then inject EgxClient anywhere
```

### Bring your own source

Each data kind is an interface in `EgxSharp.Providers`: `ISecurityCatalog`, `IPriceProvider`,
`IIndexProvider`, `ICorporateActionProvider`, `IFundamentalsProvider`, `IDisclosureProvider`.
Implement the ones you have and pass them to the `EgxClient` constructor. For example, prices
from EODHD and everything else from files:

```csharp
var files = new FileDataSource("my-data");
var eodhd = new EodhdProvider(new HttpClient(), new EodhdOptions { ApiToken = "your token" });
var client = new EgxClient(files, eodhd, files, eodhd, files, files);
```

## Regenerate the sample data

```bash
dotnet run --project tools/EgxSharp.SampleGen -- samples/data 42
```

The second argument is the random seed. The same seed always gives the same files.
