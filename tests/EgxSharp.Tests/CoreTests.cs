using EgxSharp.Cleaning;
using EgxSharp.Models;
using EgxSharp.Providers.Files;
using EgxSharp.Symbols;

namespace EgxSharp.Tests;

public class SymbolNormalizerTests
{
    [Theory]
    [InlineData("COMI", "COMI")]
    [InlineData(" comi ", "COMI")]
    [InlineData("COMI.CA", "COMI")]
    [InlineData("comi.egx", "COMI")]
    [InlineData("EGX:COMI", "COMI")]
    [InlineData("COMI.XCAI", "COMI")]
    public void Normalizes_provider_spellings(string input, string expected) =>
        Assert.Equal(expected, SymbolNormalizer.Normalize(input));

    [Fact]
    public void Suffix_alone_is_not_stripped_to_empty() => Assert.Equal(".CA", SymbolNormalizer.Normalize(".ca"));

    [Fact]
    public void Blank_throws() => Assert.ThrowsAny<ArgumentException>(() => SymbolNormalizer.Normalize("  "));

    [Fact]
    public void Formats_for_provider() => Assert.Equal("COMI.EGX", SymbolNormalizer.ToProvider("comi.ca", ".EGX"));
}

public class SimpleCsvTests
{
    private sealed class Row
    {
        public string Name { get; set; } = "";
        public decimal Price { get; set; }
        public DateOnly Date { get; set; }
        public decimal? Optional { get; set; }
        public long Volume { get; set; }
    }

    [Fact]
    public void Reads_by_header_case_insensitive_with_quotes_bom_and_blank_nullable()
    {
        var csv = "\uFEFFname,PRICE,date,optional,volume,extra\r\n\"Bank, \"\"A\"\"\",12.50,2026-01-04,,1000,x\n\nB,3,2026-01-05,1.5,2,y\n";
        var rows = SimpleCsv.Read<Row>(csv);
        Assert.Equal(2, rows.Count);
        Assert.Equal("Bank, \"A\"", rows[0].Name);
        Assert.Equal(12.50m, rows[0].Price);
        Assert.Equal(new DateOnly(2026, 1, 4), rows[0].Date);
        Assert.Null(rows[0].Optional);
        Assert.Equal(1.5m, rows[1].Optional);
        Assert.Equal(2, rows[1].Volume);
    }

    [Fact]
    public void Bad_number_reports_row_and_column()
    {
        var ex = Assert.Throws<FormatException>(() => SimpleCsv.Read<Row>("Name,Price\nA,abc\n"));
        Assert.Contains("row 2", ex.Message);
        Assert.Contains("Price", ex.Message);
    }

    [Fact]
    public void Empty_text_gives_no_rows() => Assert.Empty(SimpleCsv.Read<Row>(""));
}

public class PriceCleanerTests
{
    private static DailyBar Bar(int y, int m, int d, decimal close, long vol = 100, decimal? open = null, decimal? high = null, decimal? low = null) =>
        new("x.ca", new DateOnly(y, m, d), open ?? close, high ?? close + 1, low ?? close - 1, close, vol);

    [Fact]
    public void Sorts_normalizes_and_keeps_last_duplicate()
    {
        // 2026-01-04 is a Sunday, 2026-01-05 Monday.
        var r = PriceCleaner.Clean([Bar(2026, 1, 5, 11), Bar(2026, 1, 4, 10), Bar(2026, 1, 4, 10.5m)]);
        Assert.Equal([new DateOnly(2026, 1, 4), new DateOnly(2026, 1, 5)], r.Bars.Select(b => b.Date));
        Assert.Equal(10.5m, r.Bars[0].Close);
        Assert.All(r.Bars, b => Assert.Equal("X", b.Symbol));
        Assert.Contains(r.Issues, i => i.Kind == IssueKind.Duplicate);
    }

    [Fact]
    public void Drops_impossible_rows()
    {
        var r = PriceCleaner.Clean([
            Bar(2026, 1, 4, 0),
            Bar(2026, 1, 5, 10, high: 5, low: 9),
            Bar(2026, 1, 6, 10, vol: -1),
            Bar(2026, 1, 7, 10),
        ], new CleanOptions { ReportGaps = false });
        Assert.Single(r.Bars);
        Assert.Contains(r.Issues, i => i.Kind == IssueKind.InvalidPrice);
        Assert.Contains(r.Issues, i => i.Kind == IssueKind.HighBelowLow);
        Assert.Contains(r.Issues, i => i.Kind == IssueKind.NegativeVolume);
    }

    [Fact]
    public void Widens_range_when_close_is_outside()
    {
        var r = PriceCleaner.Clean([Bar(2026, 1, 4, 20, open: 10, high: 15, low: 9)]);
        Assert.Equal(20, r.Bars[0].High);
        Assert.Contains(r.Issues, i => i.Kind == IssueKind.OutsideRange);
    }

    [Fact]
    public void Reports_gaps_on_trading_weekdays_only_and_skips_holidays()
    {
        // Thu 2026-01-01 .. Thu 2026-01-08. Fri/Sat are the EGX weekend.
        var holiday = new DateOnly(2026, 1, 7);
        var r = PriceCleaner.Clean([Bar(2026, 1, 1, 10), Bar(2026, 1, 8, 10)], new CleanOptions { Holidays = new HashSet<DateOnly> { holiday } });
        var gaps = r.Issues.Where(i => i.Kind == IssueKind.MissingTradingDay).Select(i => i.Date).ToList();
        Assert.Equal([new DateOnly(2026, 1, 4), new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 6)], gaps);
    }

    [Fact]
    public void Flags_weekend_dates_and_zero_volume()
    {
        var r = PriceCleaner.Clean([Bar(2026, 1, 2, 10), Bar(2026, 1, 4, 10, vol: 0)], new CleanOptions { DropZeroVolume = true });
        Assert.Contains(r.Issues, i => i.Kind == IssueKind.WeekendDate && i.Date == new DateOnly(2026, 1, 2));
        Assert.Single(r.Bars);
    }

    [Theory]
    [InlineData(2026, 1, 2, false)] // Friday
    [InlineData(2026, 1, 3, false)] // Saturday
    [InlineData(2026, 1, 4, true)]  // Sunday
    [InlineData(2026, 1, 8, true)]  // Thursday
    public void Egx_week_is_sunday_to_thursday(int y, int m, int d, bool trading) =>
        Assert.Equal(trading, PriceCleaner.IsEgxTradingWeekday(new DateOnly(y, m, d)));
}

public class PriceAdjusterTests
{
    private static List<DailyBar> Bars(params (int day, decimal close)[] rows) =>
        rows.Select(r => new DailyBar("A", new DateOnly(2026, 1, r.day), r.close, r.close, r.close, r.close, 1000)).ToList();

    [Fact]
    public void Split_halves_older_prices_and_doubles_older_volume()
    {
        var bars = Bars((4, 100), (5, 100), (6, 50));
        var adj = PriceAdjuster.Adjust(bars, [new Split("A", new DateOnly(2026, 1, 6), 2m)]);
        Assert.Equal([50m, 50m, 50m], adj.Select(b => b.Close));
        Assert.Equal([2000L, 2000L, 1000L], adj.Select(b => b.Volume));
    }

    [Fact]
    public void Bonus_issue_one_for_four()
    {
        var adj = PriceAdjuster.Adjust(Bars((4, 125), (5, 100)), [new Split("A", new DateOnly(2026, 1, 5), 1.25m)]);
        Assert.Equal(100m, adj[0].Close);
    }

    [Fact]
    public void Dividend_scales_prices_before_ex_date()
    {
        var adj = PriceAdjuster.Adjust(Bars((4, 100), (5, 95)), dividends: [new Dividend("A", new DateOnly(2026, 1, 5), 5m)]);
        Assert.Equal(95m, adj[0].Close);
        Assert.Equal(95m, adj[1].Close);
    }

    [Fact]
    public void Ignores_bad_actions_and_empty_input()
    {
        Assert.Empty(PriceAdjuster.Adjust([], [new Split("A", new DateOnly(2026, 1, 1), 2)]));
        var bars = Bars((4, 10), (5, 10));
        var adj = PriceAdjuster.Adjust(bars, [new Split("A", new DateOnly(2026, 1, 5), 0)], [new Dividend("A", new DateOnly(2026, 1, 5), 50)]);
        Assert.Equal([10m, 10m], adj.Select(b => b.Close));
    }
}

public class FileDataSourceTests
{
    [Fact]
    public async Task Missing_folder_and_files_return_empty()
    {
        using var t = TestPaths.NewTemp();
        var src = new FileDataSource(Path.Combine(t.Path, "nothing-here"));
        Assert.Empty(await src.GetSecuritiesAsync());
        Assert.Empty(await src.GetDailyBarsAsync("ABC", DateOnly.MinValue, DateOnly.MaxValue));
        Assert.Empty(await src.GetIndexCodesAsync());
        Assert.Empty(await src.GetDividendsAsync("ABC"));
        Assert.Empty(await src.GetFinancialStatementsAsync("ABC"));
        Assert.Empty(await src.GetDisclosuresAsync("ABC"));
    }

    [Fact]
    public async Task Path_traversal_is_refused()
    {
        using var t = TestPaths.NewTemp();
        Directory.CreateDirectory(Path.Combine(t.Path, "prices"));
        await File.WriteAllTextAsync(Path.Combine(t.Path, "secret.csv"), "Date,Open,High,Low,Close,Volume\n2026-01-04,1,1,1,1,1\n");
        var src = new FileDataSource(t.Path);
        Assert.Empty(await src.GetDailyBarsAsync("../secret", DateOnly.MinValue, DateOnly.MaxValue));
        Assert.Empty(await src.GetIndexValuesAsync("../../etc/passwd", DateOnly.MinValue, DateOnly.MaxValue));
    }

    [Fact]
    public async Task Reads_committed_sample_folder()
    {
        var src = new FileDataSource(TestPaths.SampleData);
        var secs = await src.GetSecuritiesAsync();
        Assert.Equal(5, secs.Count);
        Assert.All(secs, s => Assert.Contains("synthetic", s.NameEn));
        Assert.Equal(5, (await src.GetSectorsAsync()).Count);
        Assert.Equal(["SAMPLE30", "SAMPLE70"], await src.GetIndexCodesAsync());

        var bars = await src.GetDailyBarsAsync("smpbk.ca", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        Assert.NotEmpty(bars);
        Assert.All(bars, b => Assert.InRange(b.Date, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)));
        Assert.Equal(bars.OrderBy(b => b.Date), bars);

        Assert.Equal(2, (await src.GetDividendsAsync("SMPBK")).Count);
        Assert.Single(await src.GetSplitsAsync("SMPIN"));
        var fin = await src.GetFinancialStatementsAsync("SMPBK");
        Assert.True(fin.Count >= 9);
        Assert.Equal(fin.OrderByDescending(f => f.PeriodEnd).Select(f => f.PeriodEnd), fin.Select(f => f.PeriodEnd));
        Assert.NotEmpty(await src.GetDisclosuresAsync("SMPBK"));
    }

    [Fact]
    public async Task Generator_is_deterministic_for_a_seed()
    {
        using var a = TestPaths.NewGeneratedData(11);
        using var b = TestPaths.NewGeneratedData(11);
        var fa = await File.ReadAllTextAsync(Path.Combine(a.Path, "prices", "SMPTL.csv"));
        var fb = await File.ReadAllTextAsync(Path.Combine(b.Path, "prices", "SMPTL.csv"));
        Assert.Equal(fa, fb);
    }

    [Fact]
    public async Task Generated_prices_are_clean()
    {
        using var t = TestPaths.NewGeneratedData();
        var src = new FileDataSource(t.Path);
        foreach (var s in await src.GetSecuritiesAsync())
        {
            var raw = await src.GetDailyBarsAsync(s.Symbol, DateOnly.MinValue, DateOnly.MaxValue);
            var r = PriceCleaner.Clean(raw);
            Assert.Equal(raw.Count, r.Bars.Count);
            Assert.DoesNotContain(r.Issues, i => i.Kind is IssueKind.InvalidPrice or IssueKind.HighBelowLow or IssueKind.WeekendDate or IssueKind.Duplicate);
        }
    }
}
