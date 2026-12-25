using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EgxSharp.Cleaning;
using EgxSharp.Models;
using EgxSharp.Providers.Files;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EgxSharp.Tests;

public class HolidayTests
{
    // Sun 2026-01-04 .. Thu 2026-01-08, with Wed 2026-01-07 missing (a holiday in this test).
    private static async Task<TempDir> FolderWithGapAsync(string? holidaysCsv)
    {
        var t = TestPaths.NewTemp();
        Directory.CreateDirectory(Path.Combine(t.Path, "prices"));
        await File.WriteAllTextAsync(Path.Combine(t.Path, "prices", "AAA.csv"),
            "Date,Open,High,Low,Close,Volume\n2026-01-04,10,11,9,10,100\n2026-01-05,10,11,9,10,100\n2026-01-06,10,11,9,10,100\n2026-01-08,10,11,9,10,100\n");
        if (holidaysCsv is not null)
            await File.WriteAllTextAsync(Path.Combine(t.Path, "holidays.csv"), holidaysCsv);
        return t;
    }

    [Fact]
    public async Task Reads_holidays_sorted_and_deduplicated()
    {
        using var t = await FolderWithGapAsync("Date,Name,NameAr\n2026-04-12,Sham El-Nessim,شم النسيم\n2026-01-07,Coptic Christmas,عيد الميلاد المجيد\n2026-01-07,Duplicate,\n");
        var holidays = await new FileDataSource(t.Path).GetHolidaysAsync();
        Assert.Equal([new DateOnly(2026, 1, 7), new DateOnly(2026, 4, 12)], holidays.Select(h => h.Date));
        Assert.Equal("Coptic Christmas", holidays[0].Name);
        Assert.Equal("عيد الميلاد المجيد", holidays[0].NameAr);
    }

    [Fact]
    public async Task Missing_file_means_no_holidays()
    {
        using var t = await FolderWithGapAsync(null);
        Assert.Empty(await new FileDataSource(t.Path).GetHolidaysAsync());
    }

    [Fact]
    public async Task Client_does_not_report_a_known_holiday_as_a_gap()
    {
        using var withHoliday = await FolderWithGapAsync("Date,Name\n2026-01-07,Holiday\n");
        using var without = await FolderWithGapAsync(null);
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 1, 31);

        var a = await EgxClient.FromSource(new FileDataSource(withHoliday.Path)).GetDailyBarsAsync("AAA", from, to);
        var b = await EgxClient.FromSource(new FileDataSource(without.Path)).GetDailyBarsAsync("AAA", from, to);

        Assert.DoesNotContain(a.Issues, i => i.Kind == IssueKind.MissingTradingDay);
        Assert.Contains(b.Issues, i => i.Kind == IssueKind.MissingTradingDay && i.Date == new DateOnly(2026, 1, 7));
    }

    [Fact]
    public async Task Caller_holidays_are_merged_with_the_calendar()
    {
        using var t = await FolderWithGapAsync("Date,Name\n2026-04-12,Other day\n");
        var client = EgxClient.FromSource(new FileDataSource(t.Path));
        var r = await client.GetDailyBarsAsync("AAA", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31),
            clean: new CleanOptions { Holidays = new HashSet<DateOnly> { new(2026, 1, 7) }, DropZeroVolume = true });
        Assert.DoesNotContain(r.Issues, i => i.Kind == IssueKind.MissingTradingDay);
    }

    [Fact]
    public async Task Client_without_calendar_returns_no_holidays()
    {
        var src = new FileDataSource(TestPaths.SampleData);
        var client = new EgxClient(src, src, src, src, src, src);
        Assert.Empty(await client.GetHolidaysAsync());
    }

    private sealed class HolidayApiFactory(string dir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseSetting("EgxSharp:DataDirectory", dir);
    }

    [Fact]
    public async Task Api_lists_holidays_and_filters_by_year()
    {
        using var t = await FolderWithGapAsync("Date,Name\n2025-12-25,A\n2026-01-07,B\n");
        await using var factory = new HolidayApiFactory(t.Path);
        var http = factory.CreateClient();
        var all = await http.GetFromJsonAsync<JsonElement>("/api/holidays");
        Assert.Equal(2, all.GetArrayLength());
        var y2026 = await http.GetFromJsonAsync<JsonElement>("/api/holidays?year=2026");
        Assert.Equal("2026-01-07", y2026[0].GetProperty("date").GetString());
        Assert.Equal(1, y2026.GetArrayLength());
    }

    [Fact]
    public async Task Api_bad_enum_value_is_400()
    {
        await using var factory = new HolidayApiFactory(TestPaths.SampleData);
        var res = await factory.CreateClient().GetAsync("/api/securities/SMPBK/financials?type=Nope");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var res2 = await factory.CreateClient().GetAsync("/api/securities/SMPBK/prices?from=not-a-date");
        Assert.Equal(HttpStatusCode.BadRequest, res2.StatusCode);
    }
}
