# Cleaning and adjustment

## Cleaning

`EgxClient.GetDailyBarsAsync` always runs `PriceCleaner.Clean` and returns `CleanResult`:
the clean bars plus a list of `DataIssue` (date, kind, message).

| Issue kind | What happened | What the cleaner does |
| --- | --- | --- |
| `InvalidPrice` | open, high, low or close is zero or negative | drops the row |
| `HighBelowLow` | high is lower than low | drops the row |
| `OutsideRange` | open or close outside the high–low range | widens high/low to fit, keeps the row |
| `NegativeVolume` | volume below zero | drops the row |
| `ZeroVolume` | no trades that day | keeps it (drops it with `DropZeroVolume = true`) |
| `Duplicate` | more than one bar for a date | keeps the last one |
| `WeekendDate` | date is a Friday or Saturday | keeps it, reports it |
| `MissingTradingDay` | a Sunday–Thursday with no bar | reports it (skip known holidays with `Holidays`) |

The Egyptian Exchange trades Sunday to Thursday.

```csharp
var options = new CleanOptions
{
    DropZeroVolume = true,
    Holidays = new HashSet<DateOnly> { new(2026, 1, 7) },
};
var result = await client.GetDailyBarsAsync("SMPBK", from, to, clean: options);
```

## Adjustment

With `adjusted: true`, older prices are scaled so a chart has no false jumps. The latest prices
stay as traded.

- **Split or bonus issue** with ratio `r` on date `d`: every bar before `d` has its prices divided by `r`
  and its volume multiplied by `r`.
- **Cash dividend** `D` with ex-date `d`: take the close `C` of the last bar before `d`. Every bar up to
  and including that bar has its prices multiplied by `1 − D / C`. Volume is unchanged.
  Dividends that are zero, negative, or not smaller than `C` are ignored.

Adjusted prices are rounded to 4 decimals.
