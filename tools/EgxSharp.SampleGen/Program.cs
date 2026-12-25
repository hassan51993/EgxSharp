// Writes the SYNTHETIC sample data folder used by the API, the demo site and the tests.
// Usage: dotnet run --project tools/EgxSharp.SampleGen -- [outputDir] [seed]
using EgxSharp.Samples;

var output = args.Length > 0 ? args[0] : Path.Combine("samples", "data");
var seed = args.Length > 1 && int.TryParse(args[1], out var s) ? s : 42;
SampleDataGenerator.Write(output, seed);
Console.WriteLine($"Synthetic sample data written to {Path.GetFullPath(output)} (seed {seed}).");
