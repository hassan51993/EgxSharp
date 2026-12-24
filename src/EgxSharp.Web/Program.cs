using EgxSharp;
using EgxSharp.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// Data folder: EgxSharp:DataDirectory (absolute, or relative to the content root).
// Default is the repository's synthetic sample data, two folders up from this project.
var configuredDir = builder.Configuration["EgxSharp:DataDirectory"];
var dataDir = string.IsNullOrWhiteSpace(configuredDir)
    ? Path.Combine(builder.Environment.ContentRootPath, "..", "..", "samples", "data")
    : Path.IsPathRooted(configuredDir)
        ? configuredDir
        : Path.Combine(builder.Environment.ContentRootPath, configuredDir);
dataDir = Path.GetFullPath(dataDir);

builder.Services.AddEgxSharpFromFolder(dataDir);
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

app.Logger.LogInformation("EgxSharp data folder: {DataDirectory}", dataDir);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// Off by default so a plain `dotnet run` over http works; turn on with EgxSharp:UseHttpsRedirection=true.
if (app.Configuration.GetValue("EgxSharp:UseHttpsRedirection", false))
{
    app.UseHttpsRedirection();
}

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

/// <summary>Exposed for WebApplicationFactory in tests.</summary>
public partial class Program { }
