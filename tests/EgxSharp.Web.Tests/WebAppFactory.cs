using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EgxSharp.Web.Tests;

/// <summary>Runs the demo site in memory over the repository's synthetic sample data.</summary>
public class WebAppFactory : WebApplicationFactory<Program>
{
    /// <summary>The folder handed to the site as EgxSharp:DataDirectory.</summary>
    protected virtual string DataDirectory => RepoPaths.SampleData;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("EgxSharp:DataDirectory", DataDirectory);
    }
}

/// <summary>A site whose data folder is empty, to prove the configured folder is the one used.</summary>
public sealed class EmptyDataWebAppFactory : WebAppFactory
{
    private readonly string _dir = Directory.CreateTempSubdirectory("egxsharp-empty-").FullName;

    protected override string DataDirectory => _dir;

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_dir); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

public static class RepoPaths
{
    /// <summary>The repository root: the first folder above the test assembly that holds EgxSharp.slnx.</summary>
    public static string Root { get; } = FindRoot();

    public static string SampleData => Path.Combine(Root, "samples", "data");

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "EgxSharp.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Could not find EgxSharp.slnx above " + AppContext.BaseDirectory);
    }
}
