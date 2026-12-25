# Importing price files

Price exports come with different column names, number formats and date orders. `PriceCsvImporter`
reads them and writes the `prices/{SYMBOL}.csv` format that `FileDataSource` uses. It reads a local
file and fetches nothing; use it on files you are allowed to use.

## Command line

```bash
dotnet run --project tools/EgxSharp.Import -- export.csv COMI my-data
dotnet run --project tools/EgxSharp.Import -- export.csv COMI my-data --month-first
```

It prints the columns it matched, the delimiter, the decimal separator and date order it used, the date
range, and any rows it skipped.

## In code

```csharp
using EgxSharp.Import;

var result = await PriceCsvImporter.ImportFileAsync("export.csv", "COMI", "my-data");
foreach (var w in result.Warnings) Console.WriteLine($"row {w.Row}: {w.Message}");

// or, from text you already have
var parsed = PriceCsvImporter.Import(csvText, "COMI", new PriceImportOptions { AmbiguousDateOrder = DateOrder.MonthFirst });
```

## What it understands

| Field | Header names it matches (case-insensitive, units in brackets ignored) |
| --- | --- |
| Date (required) | Date, Trade Date, Day, التاريخ, تاريخ |
| Close (required) | Close, Closing Price, Price, Last, إغلاق, سعر الإغلاق, آخر سعر, السعر |
| Open | Open, Opening, افتتاح, سعر الافتتاح |
| High | High, Max, أعلى, أعلى سعر |
| Low | Low, Min, أدنى, أدنى سعر, أقل سعر |
| Volume | Volume, Vol., Shares, الكمية, الحجم, حجم التداول, عدد الأسهم |
| Turnover | Turnover, Value, القيمة, قيمة التداول |

- **Delimiters:** comma, semicolon, tab or pipe, detected from the header.
- **Numbers:** `1,234.56`, `1.234,56`, `12,5`, `1.5K`, `2M`, `3B`, quoted or not, and Arabic-Indic digits
  (`١٢٣٬٤٥٦٫٧٨`). The decimal separator is decided for the whole file from its price columns; set
  `PriceImportOptions.Decimal` to force it.
- **Dates:** `2026-01-04`, `2026/01/04`, `20260104`, `04/01/2026`, `4-1-2026`, `Jan 04, 2026`,
  `04 Jan 2026`, `04-Jan-2026`, with or without a time. When a date like `03/04/2026` could be read both ways,
  day first is the default (as in Egypt); a file with any date like `25/04/2026` or `04/25/2026` decides it.
- **Missing columns:** without Open/High/Low they are filled from the close; without Volume it is 0 and a
  warning says so.
- **Bad rows:** skipped, each with a warning and its row number.

The output is sorted by date. Duplicates are kept as they are, and the cleaner reports them when you read
the data.
