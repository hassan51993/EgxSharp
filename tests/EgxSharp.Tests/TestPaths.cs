using EgxSharp.Samples;

namespace EgxSharp.Tests;

internal static class TestPaths
{
    /// <summary>The committed synthetic sample folder at the repo root (samples/data).</summary>
    public static string SampleData { get; } = Path.Combine(FindRepoRoot(), "samples", "data");

    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "EgxSharp.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Could not find EgxSharp.slnx above the test folder.");
    }

    /// <summary>A fresh temp folder; caller disposes to clean up.</summary>
    public static TempDir NewTemp() => new();

    public static TempDir NewGeneratedData(int seed = 7)
    {
        var t = new TempDir();
        SampleDataGenerator.Write(t.Path, seed);
        return t;
    }
}

internal sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "egxsharp-tests-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
