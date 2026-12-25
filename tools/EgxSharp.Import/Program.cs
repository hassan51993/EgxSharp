// Imports a daily price export (any column names, English or Arabic) into an EgxSharp data folder.
// Usage: dotnet run --project tools/EgxSharp.Import -- <input.csv> <SYMBOL> <dataDirectory> [--month-first]
// Use only files you are allowed to use. This tool reads a local file and fetches nothing.
using EgxSharp.Import;

if (args.Length < 3)
{
    Console.Error.WriteLine("Usage: EgxSharp.Import <input.csv> <SYMBOL> <dataDirectory> [--month-first]");
    return 2;
}

var options = new PriceImportOptions
{
    AmbiguousDateOrder = args.Contains("--month-first") ? DateOrder.MonthFirst : DateOrder.DayFirst,
};

try
{
    var result = await PriceCsvImporter.ImportFileAsync(args[0], args[1], args[2], options);
    Console.WriteLine($"Imported {result.Bars.Count} bars for {args[1].ToUpperInvariant()} into {Path.GetFullPath(Path.Combine(args[2], "prices"))}.");
    Console.WriteLine($"Columns: {string.Join(", ", result.ColumnMap.Select(kv => $"{kv.Key} <- \"{kv.Value}\""))}");
    Console.WriteLine($"Delimiter: '{(result.Delimiter == '\t' ? "\\t" : result.Delimiter.ToString())}', decimal: {result.DecimalUsed}, date order: {result.DateOrderUsed}");
    if (result.Bars.Count > 0)
        Console.WriteLine($"Range: {result.Bars[0].Date:yyyy-MM-dd} to {result.Bars[^1].Date:yyyy-MM-dd}");
    foreach (var w in result.Warnings.Take(20))
        Console.WriteLine($"  row {w.Row}: {w.Message}");
    if (result.Warnings.Count > 20)
        Console.WriteLine($"  ... and {result.Warnings.Count - 20} more warnings");
    return 0;
}
catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Import failed: {ex.Message}");
    return 1;
}
