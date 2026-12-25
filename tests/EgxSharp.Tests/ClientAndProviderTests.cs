using System.Net;
using System.Text;
using EgxSharp.Models;
using EgxSharp.Providers.Files;
using EgxSharp.Providers.Http;

namespace EgxSharp.Tests;

public class EgxClientTests
{
    private static EgxClient Sample() => EgxClient.FromSource(new FileDataSource(TestPaths.SampleData));

    [Theory]
    [InlineData("SMPBK")]
    [InlineData("smpbk.ca")]
    [InlineData("SMPBK.EGX")]
    [InlineData("Sample Bank")]
    [InlineData("بنك تجريبي")]
    public async Task Finds_security_by_ticker_alias_or_name(string query)
    {
        var s = await Sample().FindSecurityAsync(query);
        Assert.Equal("SMPBK", s?.Symbol);
    }

    [Fact]
    public async Task Unknown_or_blank_query_returns_null()
    {
        Assert.Null(await Sample().FindSecurityAsync("NOPE"));
        Assert.Null(await Sample().FindSecurityAsync(" "));
    }

    [Fact]
    public async Task Filters_by_sector()
    {
        var banks = await Sample().GetSecuritiesBySectorAsync("banks");
        Assert.Equal(["SMPBK"], banks.Select(b => b.Symbol));
    }

    [Fact]
    public async Task Adjusted_prices_remove_the_split_jump()
    {
        var c = Sample();
        var from = new DateOnly(2025, 9, 1);
        var to = new DateOnly(2025, 9, 30);
        var raw = (await c.GetDailyBarsAsync("SMPIN", from, to)).Bars;
        var adj = (await c.GetDailyBarsAsync("SMPIN", from, to, adjusted: true)).Bars;
        static decimal MaxJump(IReadOnlyList<DailyBar> b) =>
            b.Zip(b.Skip(1), (x, y) => Math.Abs(y.Close / x.Close - 1)).Max();
        Assert.True(MaxJump(raw) > 0.4m, "raw data should show the 2-for-1 split");
        Assert.True(MaxJump(adj) < 0.2m, "adjusted data should be smooth across the split");
        Assert.Equal(raw[^1].Close, adj[^1].Close);
    }

    [Fact]
    public async Task From_after_to_throws() =>
        await Assert.ThrowsAsync<ArgumentException>(() => Sample().GetDailyBarsAsync("SMPBK", new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 1)));

    [Fact]
    public async Task Indicator_series_aligns_with_bars()
    {
        var c = Sample();
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 6, 30);
        var bars = (await c.GetDailyBarsAsync("SMPTL", from, to, adjusted: true)).Bars;
        foreach (var kind in Enum.GetValues<IndicatorKind>())
        {
            var s = await c.GetIndicatorAsync("SMPTL", kind, from, to);
            Assert.Equal(bars.Count, s.Dates.Count);
            Assert.All(s.Lines.Values, line => Assert.Equal(bars.Count, line.Count));
        }
        var macd = await c.GetIndicatorAsync("SMPTL", IndicatorKind.Macd, from, to);
        Assert.Equal(["histogram", "macd", "signal"], macd.Lines.Keys.Order());
    }

    [Fact]
    public async Task Indicator_uses_warmup_history_so_range_starts_with_values()
    {
        var s = await Sample().GetIndicatorAsync("SMPTL", IndicatorKind.Sma, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 24), 20);
        Assert.Equal(new DateOnly(2026, 12, 1), s.Dates[0]);
        Assert.All(s.Lines["sma"], v => Assert.NotNull(v));
    }

    [Fact]
    public async Task Financials_filter_by_type_and_period()
    {
        var c = Sample();
        var q = await c.GetFinancialStatementsAsync("SMPFD", StatementType.Income, PeriodType.Quarterly);
        Assert.Equal(3, q.Count);
        Assert.All(q, s => Assert.Equal(PeriodType.Quarterly, s.Period));
        Assert.Contains("Revenue", q[0].Items.Keys);
    }

    [Fact]
    public async Task Volume_summary_adds_up()
    {
        var c = Sample();
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 1, 31);
        var bars = (await c.GetDailyBarsAsync("SMPBK", from, to)).Bars;
        var (vol, turnover, days) = await c.GetVolumeSummaryAsync("SMPBK", from, to);
        Assert.Equal(bars.Count, days);
        Assert.Equal(bars.Sum(b => b.Volume), vol);
        Assert.True(turnover > 0);
    }

    [Fact]
    public async Task Indices_and_disclosures_and_dividends()
    {
        var c = Sample();
        var idx = await c.GetIndexValuesAsync("sample30", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        Assert.NotEmpty(idx);
        Assert.All(idx, v => Assert.Equal("SAMPLE30", v.IndexCode));
        Assert.Equal(2, (await c.GetDividendsAsync("SMPBK.CA")).Count);
        var disc = await c.GetDisclosuresAsync("SMPBK");
        Assert.Equal(disc.OrderByDescending(d => d.Date), disc);
        Assert.All(disc, d => Assert.False(string.IsNullOrWhiteSpace(d.TitleAr)));
    }
}

public class EodhdProviderTests
{
    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(respond(request));
        }
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public void Requires_a_token() =>
        Assert.Throws<ArgumentException>(() => new EodhdProvider(new HttpClient(), new EodhdOptions()));

    [Fact]
    public async Task Maps_eod_rows_and_builds_the_request()
    {
        var handler = new FakeHandler(_ => Json("""[{"date":"2026-01-04","open":10,"high":11,"low":9.5,"close":10.5,"adjusted_close":10.5,"volume":1234}]"""));
        var p = new EodhdProvider(new HttpClient(handler), new EodhdOptions { ApiToken = "my token" });
        var bars = await p.GetDailyBarsAsync("comi.ca", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var bar = Assert.Single(bars);
        Assert.Equal(new DailyBar("COMI", new DateOnly(2026, 1, 4), 10, 11, 9.5m, 10.5m, 1234), bar);
        var url = handler.Requests.Single().AbsoluteUri;
        Assert.Contains("/api/eod/COMI.EGX", url);
        Assert.Contains("from=2026-01-01", url);
        Assert.Contains("api_token=my%20token", url);
    }

    [Fact]
    public async Task Maps_dividends_and_splits()
    {
        var handler = new FakeHandler(r => r.RequestUri!.AbsolutePath.Contains("/div/")
            ? Json("""[{"date":"2026-04-05","value":1.5,"currency":"EGP","paymentDate":"2026-04-12"},{"date":"2025-04-06","value":1,"currency":null,"paymentDate":null}]""")
            : Json("""[{"date":"2025-09-14","split":"2.000000/1.000000"},{"date":"2024-01-01","split":"bad"}]"""));
        var p = new EodhdProvider(new HttpClient(handler), new EodhdOptions { ApiToken = "t" });
        var divs = await p.GetDividendsAsync("COMI");
        Assert.Equal(2, divs.Count);
        Assert.Equal(new DateOnly(2026, 4, 12), divs[0].PaymentDate);
        Assert.Equal("EGP", divs[1].Currency);
        var split = Assert.Single(await p.GetSplitsAsync("COMI"));
        Assert.Equal(2m, split.Ratio);
    }

    [Theory]
    [InlineData("2.000000/1.000000", 2)]
    [InlineData("5/4", 1.25)]
    [InlineData("1/0", 0)]
    [InlineData("x", 0)]
    [InlineData(null, 0)]
    public void Parses_split_ratio(string? text, double expected) =>
        Assert.Equal((decimal)expected, EodhdProvider.ParseRatio(text));

    [Fact]
    public async Task Http_errors_surface()
    {
        var p = new EodhdProvider(new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized))), new EodhdOptions { ApiToken = "t" });
        await Assert.ThrowsAsync<HttpRequestException>(() => p.GetDailyBarsAsync("COMI", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2)));
    }
}
