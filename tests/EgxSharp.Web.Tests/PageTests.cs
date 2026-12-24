using System.Net;

namespace EgxSharp.Web.Tests;

public class PageTests(WebAppFactory factory) : IClassFixture<WebAppFactory>
{
    private const string BannerAr = "تحت التطوير، مش نسخة نهائية، ومش للاستخدام في production. البيانات المعروضة مصطنعة.";
    private const string BannerEn = "Work in progress, not final, not for production use. Data shown is synthetic.";

    private async Task<(HttpStatusCode Status, string Html)> GetAsync(string url)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(url);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Home_lists_securities_and_shows_the_banner()
    {
        var (status, html) = await GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("SMPBK", html);
        Assert.Contains("SMPIN", html);
        Assert.Contains(BannerEn, html);
        Assert.Contains(BannerAr, html);
        Assert.Contains("href=\"security/SMPBK\"", html);
    }

    [Fact]
    public async Task Security_page_renders_charts()
    {
        var (status, html) = await GetAsync("/security/SMPBK");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("<svg", html);
        Assert.Contains("Sample Bank (synthetic)", html);
        Assert.Contains("Recent bars", html);
        Assert.Contains("Dividends", html);
        Assert.Contains("Financial statements", html);
        Assert.Contains(BannerEn, html);
    }

    [Fact]
    public async Task Security_page_resolves_an_alias()
    {
        var (status, html) = await GetAsync("/security/SMPBK.CA");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Sample Bank (synthetic)", html);
        Assert.Contains("resolved to <strong>SMPBK</strong>", html);
        Assert.Contains("<svg", html);
    }

    [Fact]
    public async Task Unknown_security_shows_a_friendly_message()
    {
        var (status, html) = await GetAsync("/security/NOPE");

        // The page answers with its own friendly message (status 200) rather than the generic 404 page.
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Security not found", html);
        Assert.Contains("NOPE", html);
        Assert.DoesNotContain("<svg", html);
    }

    [Fact]
    public async Task Index_page_renders_a_chart()
    {
        var (status, html) = await GetAsync("/indices/SAMPLE30");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("<svg", html);
        Assert.Contains("SAMPLE30", html);
        Assert.Contains("Last 20 values", html);
    }

    [Fact]
    public async Task Indices_list_shows_both_indices()
    {
        var (status, html) = await GetAsync("/indices");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("SAMPLE30", html);
        Assert.Contains("SAMPLE70", html);
    }

    [Fact]
    public async Task Unknown_index_shows_a_friendly_message()
    {
        var (status, html) = await GetAsync("/indices/NOPE");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Index not found", html);
    }

    [Fact]
    public async Task Default_range_ends_at_the_latest_data_date()
    {
        // The sample data ends on 2026-12-24; the page must take that from the data, not the clock.
        var (_, html) = await GetAsync("/security/SMPBK");

        Assert.Contains("Last bar 2026-12-24", html);
        Assert.Contains("value=\"2026-12-24\"", html);
        Assert.Contains("value=\"2026-06-24\"", html);
    }
}

public class DataDirectoryTests(EmptyDataWebAppFactory factory) : IClassFixture<EmptyDataWebAppFactory>
{
    [Fact]
    public async Task Configured_data_directory_is_used()
    {
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync("/");

        Assert.DoesNotContain("security/SMPBK", html);
        Assert.Contains("0 of 0 securities", html);
    }
}

public class ChartOptionTests(WebAppFactory factory) : IClassFixture<WebAppFactory>
{
    [Fact]
    public async Task Candles_bollinger_and_macd_render_from_the_address()
    {
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync("/security/SMPIN?chart=candles&overlay=bollinger&lower=macd&adjusted=false");

        Assert.Contains("Bollinger(20, 2)", html);
        Assert.Contains("<polygon", html);      // the band
        Assert.Contains("MACD(12, 26, 9)", html);
        Assert.Contains("Histogram", html);
        Assert.Contains("(as traded)", html);
        Assert.Equal(3, CountOf(html, "<svg"));
    }

    [Fact]
    public async Task Date_range_from_the_address_is_used()
    {
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync("/security/SMPBK?from=2026-01-04&to=2026-01-29&overlay=sma");

        Assert.Contains("value=\"2026-01-04\"", html);
        Assert.Contains("value=\"2026-01-29\"", html);
        Assert.Contains("Last bar 2026-01-29", html);
        Assert.Contains("SMA(20)", html);
    }

    [Fact]
    public async Task Split_is_listed_with_its_meaning()
    {
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync("/security/SMPRE");

        Assert.Contains("Bonus issue: 1 free share per 4 held", html);
    }

    private static int CountOf(string text, string part)
    {
        var count = 0;
        for (var i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + part.Length, StringComparison.Ordinal))
            count++;
        return count;
    }
}
