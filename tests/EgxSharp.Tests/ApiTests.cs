using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EgxSharp.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("EgxSharp:DataDirectory", TestPaths.SampleData);
}

/// <summary>Integration tests: the real API over the committed synthetic sample folder.</summary>
public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _http = factory.CreateClient();

    private async Task<JsonElement> GetJson(string url)
    {
        var res = await _http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return await res.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Root_shows_educational_use_notice()
    {
        var root = await GetJson("/");
        var status = root.GetProperty("status").GetString();
        Assert.Contains("educational use only", status);
        Assert.DoesNotContain("Work in progress", status);
    }

    [Fact]
    public async Task Lists_and_filters_securities()
    {
        Assert.Equal(5, (await GetJson("/api/securities")).GetArrayLength());
        Assert.Equal(1, (await GetJson("/api/securities?sector=BANKS")).GetArrayLength());
        Assert.Equal(1, (await GetJson("/api/securities?q=smpfd.ca")).GetArrayLength());
        Assert.Equal(5, (await GetJson("/api/sectors")).GetArrayLength());
    }

    [Fact]
    public async Task Security_by_alias_and_unknown_is_404_problem()
    {
        Assert.Equal("SMPBK", (await GetJson("/api/securities/SMPBK.CA")).GetProperty("symbol").GetString());
        var res = await _http.GetAsync("/api/securities/NOPE");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/securities/NOPE/prices")).StatusCode);
    }

    [Fact]
    public async Task Prices_raw_and_adjusted()
    {
        var raw = await GetJson("/api/securities/SMPIN/prices?from=2025-09-01&to=2025-09-30");
        var adj = await GetJson("/api/securities/SMPIN/prices?from=2025-09-01&to=2025-09-30&adjusted=true");
        Assert.True(adj.GetProperty("adjusted").GetBoolean());
        var rawFirst = raw.GetProperty("bars")[0].GetProperty("close").GetDecimal();
        var adjFirst = adj.GetProperty("bars")[0].GetProperty("close").GetDecimal();
        Assert.True(adjFirst < rawFirst / 1.5m);
        Assert.True(raw.GetProperty("issues").ValueKind == JsonValueKind.Array);
    }

    [Fact]
    public async Task Bad_date_range_is_400()
    {
        var res = await _http.GetAsync("/api/securities/SMPBK/prices?from=2026-02-01&to=2026-01-01");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Corporate_actions_financials_disclosures_volume()
    {
        Assert.Equal(2, (await GetJson("/api/securities/SMPBK/dividends")).GetArrayLength());
        Assert.Equal(1, (await GetJson("/api/securities/SMPRE/splits")).GetArrayLength());
        var fin = await GetJson("/api/securities/SMPBK/financials?type=Income&period=Annual");
        Assert.Equal(3, fin.GetArrayLength());
        Assert.Equal("Income", fin[0].GetProperty("type").GetString());
        Assert.True((await GetJson("/api/securities/SMPBK/disclosures")).GetArrayLength() >= 2);
        var vol = await GetJson("/api/securities/SMPBK/volume?from=2026-01-01&to=2026-01-31");
        Assert.True(vol.GetProperty("totalVolume").GetInt64() > 0);
    }

    [Theory]
    [InlineData("sma", "sma")]
    [InlineData("EMA", "ema")]
    [InlineData("rsi", "rsi")]
    [InlineData("macd", "macd")]
    [InlineData("bollinger", "upper")]
    public async Task Indicators(string kind, string line)
    {
        var r = await GetJson($"/api/securities/SMPTL/indicators/{kind}?from=2026-01-01&to=2026-06-30");
        var dates = r.GetProperty("dates").GetArrayLength();
        Assert.True(dates > 50);
        Assert.Equal(dates, r.GetProperty("lines").GetProperty(line).GetArrayLength());
    }

    [Fact]
    public async Task Unknown_indicator_or_bad_period_is_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.GetAsync("/api/securities/SMPTL/indicators/vwap")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.GetAsync("/api/securities/SMPTL/indicators/sma?period=0")).StatusCode);
    }

    [Fact]
    public async Task Indices()
    {
        Assert.Equal(2, (await GetJson("/api/indices")).GetArrayLength());
        Assert.True((await GetJson("/api/indices/sample30?from=2026-01-01&to=2026-01-31")).GetArrayLength() > 10);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/api/indices/EGX99")).StatusCode);
    }
}
