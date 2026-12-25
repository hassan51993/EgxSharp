using EgxSharp.Cleaning;
using EgxSharp.Import;
using EgxSharp.Providers.Files;

namespace EgxSharp.Tests;

public class PriceCsvImporterTests
{
    [Fact]
    public void Reads_an_english_export_with_price_vol_suffixes_and_named_months()
    {
        // Newest first, quoted numbers with thousands separators, K/M volume, an extra change column.
        var csv = "\"Date\",\"Price\",\"Open\",\"High\",\"Low\",\"Vol.\",\"Change %\"\n" +
                  "\"Jan 05, 2026\",\"1,234.50\",\"1,220.00\",\"1,240.00\",\"1,210.00\",\"1.25M\",\"1.2%\"\n" +
                  "\"Jan 04, 2026\",\"1,220.00\",\"1,200.00\",\"1,225.00\",\"1,195.00\",\"850K\",\"-0.4%\"\n";
        var r = PriceCsvImporter.Import(csv, "abc.ca");
        Assert.Equal(2, r.Bars.Count);
        Assert.Equal(new DateOnly(2026, 1, 4), r.Bars[0].Date);
        Assert.Equal("ABC", r.Bars[0].Symbol);
        Assert.Equal(1234.50m, r.Bars[1].Close);
        Assert.Equal(1_250_000, r.Bars[1].Volume);
        Assert.Equal(850_000, r.Bars[0].Volume);
        Assert.Equal("Price", r.ColumnMap["Close"]);
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Reads_an_arabic_export_with_arabic_indic_digits_and_day_first_dates()
    {
        var csv = "التاريخ;سعر الافتتاح;أعلى سعر;أدنى سعر;سعر الإغلاق;الكمية;قيمة التداول\n" +
                  "٠٤/٠١/٢٠٢٦;١٠٫٥٠;١١٫٠٠;١٠٫٢٠;١٠٫٨٠;١٢٣٬٤٥٦;١٣٣٣٣٢٤٫٨٠\n" +
                  "٠٥/٠١/٢٠٢٦;١٠٫٨٠;١١٫٢٠;١٠٫٧٠;١١٫١٠;٩٨٬٧٦٥;١٠٩٦٢٩١٫٥٠\n";
        var r = PriceCsvImporter.Import(csv, "XYZ");
        Assert.Equal(';', r.Delimiter);
        Assert.Equal(DecimalSeparator.Dot, r.DecimalUsed);
        Assert.Equal(2, r.Bars.Count);
        var first = r.Bars[0];
        Assert.Equal(new DateOnly(2026, 1, 4), first.Date);
        Assert.Equal(10.50m, first.Open);
        Assert.Equal(10.80m, first.Close);
        Assert.Equal(123_456, first.Volume);
        Assert.Equal(1333324.80m, first.Turnover);
        Assert.Equal(98_765, r.Bars[1].Volume);
    }

    [Fact]
    public void Reads_a_comma_decimal_export_with_dot_thousands()
    {
        var csv = "Datum;Open;High;Low;Close;Volume\n" +
                  "2026-01-04;1.220,00;1.240,50;1.210,00;1.234,50;98.765\n" +
                  "2026-01-05;10,80;11,20;10,70;11,10;1.500\n";
        var ex = Assert.Throws<FormatException>(() => PriceCsvImporter.Import(csv, "A"));
        Assert.Contains("Date", ex.Message);
        var r = PriceCsvImporter.Import(csv.Replace("Datum", "Date"), "A");
        Assert.Equal(DecimalSeparator.Comma, r.DecimalUsed);
        Assert.Equal(1234.50m, r.Bars[0].Close);
        Assert.Equal(98_765, r.Bars[0].Volume);
        Assert.Equal(1_500, r.Bars[1].Volume);
        Assert.Equal(11.10m, r.Bars[1].Close);
    }

    [Fact]
    public void Ambiguous_dates_follow_the_option_and_clear_dates_override_it()
    {
        var ambiguous = "Date,Close\n03/04/2026,10\n";
        Assert.Equal(new DateOnly(2026, 4, 3), PriceCsvImporter.Import(ambiguous, "A").Bars[0].Date);
        Assert.Equal(new DateOnly(2026, 3, 4), PriceCsvImporter.Import(ambiguous, "A", new PriceImportOptions { AmbiguousDateOrder = DateOrder.MonthFirst }).Bars[0].Date);

        // 04/25/2026 can only be month first, so the whole file is read month first.
        var us = "Date,Close\n04/25/2026,10\n03/04/2026,11\n";
        var r = PriceCsvImporter.Import(us, "A");
        Assert.Equal(DateOrder.MonthFirst, r.DateOrderUsed);
        Assert.Equal(new DateOnly(2026, 3, 4), r.Bars[0].Date);
    }

    [Fact]
    public void Close_only_file_fills_open_high_low_and_warns_about_volume()
    {
        var r = PriceCsvImporter.Import("Date,Close\n2026-01-04,10\n", "A");
        var b = Assert.Single(r.Bars);
        Assert.Equal((10m, 10m, 10m, 0L), (b.Open, b.High, b.Low, b.Volume));
        Assert.Contains(r.Warnings, w => w.Message.Contains("volume"));
    }

    [Fact]
    public void Bad_rows_are_skipped_with_warnings()
    {
        var csv = "Date\tClose\tVolume\n2026-01-04\t10\t100\nnot a date\t11\t100\n2026-01-06\t-\t100\n2026-01-07\t12\tabc\n";
        var r = PriceCsvImporter.Import(csv, "A");
        Assert.Equal('\t', r.Delimiter);
        Assert.Equal([new DateOnly(2026, 1, 4), new DateOnly(2026, 1, 7)], r.Bars.Select(b => b.Date));
        Assert.Equal(3, r.Warnings.Count);
        Assert.Equal(0, r.Bars[1].Volume);
    }

    [Fact]
    public void Missing_required_column_throws_with_the_columns_seen()
    {
        var ex = Assert.Throws<FormatException>(() => PriceCsvImporter.Import("Day,Volume\n2026-01-04,1\n", "A"));
        Assert.Contains("Close", ex.Message);
        Assert.Contains("Volume", ex.Message);
        Assert.Throws<FormatException>(() => PriceCsvImporter.Import("", "A"));
    }

    [Theory]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("12,5", 12.5)]
    [InlineData("12,500", 12500)]
    [InlineData("0,750", 0.75)]
    [InlineData("1.5K", 1500)]
    [InlineData("2B", 2000000000)]
    [InlineData(" 42 ", 42)]
    [InlineData("-3.5", -3.5)]
    public void Parses_numbers(string raw, double expected)
    {
        Assert.True(PriceCsvImporter.TryParseNumber(raw, out var v));
        Assert.Equal((decimal)expected, v);
    }

    [Fact]
    public void Dot_decimal_file_reads_three_decimals_as_decimals()
    {
        var r = PriceCsvImporter.Import("Date,Close,Volume\n2026-01-04,1.25,100\n2026-01-05,12.375,200\n", "A");
        Assert.Equal(DecimalSeparator.Dot, r.DecimalUsed);
        Assert.Equal(12.375m, r.Bars[1].Close);
    }

    [Fact]
    public void Decimal_option_overrides_detection()
    {
        var r = PriceCsvImporter.Import("Date;Close\n2026-01-04;12.500\n", "A", new PriceImportOptions { Decimal = DecimalSeparator.Comma });
        Assert.Equal(12500m, r.Bars[0].Close);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("N/A")]
    [InlineData("abc")]
    public void Rejects_non_numbers(string raw) => Assert.False(PriceCsvImporter.TryParseNumber(raw, out _));

    [Theory]
    [InlineData("2026-01-04")]
    [InlineData("2026/01/04")]
    [InlineData("20260104")]
    [InlineData("04/01/2026")]
    [InlineData("4-1-2026")]
    [InlineData("Jan 04, 2026")]
    [InlineData("04 Jan 2026")]
    [InlineData("04-Jan-2026")]
    [InlineData("2026-01-04 00:00:00")]
    public void Parses_dates_day_first(string raw)
    {
        Assert.True(PriceCsvImporter.TryParseDate(raw, DateOrder.DayFirst, out var d));
        Assert.Equal(new DateOnly(2026, 1, 4), d);
    }

    [Fact]
    public void Header_matching_ignores_case_units_and_tatweel()
    {
        var map = PriceCsvImporter.MapColumns(["DATE", "Close (EGP)", "الكميـــة", "Value"]);
        Assert.Equal(0, map["Date"]);
        Assert.Equal(1, map["Close"]);
        Assert.Equal(2, map["Volume"]);
        Assert.Equal(3, map["Turnover"]);
    }

    [Fact]
    public async Task Imported_file_round_trips_through_FileDataSource_and_the_cleaner()
    {
        using var t = TestPaths.NewTemp();
        var input = Path.Combine(t.Path, "export.csv");
        await File.WriteAllTextAsync(input, "Date,Price,Open,High,Low,Vol.\n05/01/2026,11,10,11.5,9.8,2K\n04/01/2026,10,9.5,10.2,9.4,1K\n04/01/2026,10,9.5,10.2,9.4,1K\n");
        var dataDir = Path.Combine(t.Path, "data");
        var r = await PriceCsvImporter.ImportFileAsync(input, "new.ca", dataDir);
        Assert.Equal(3, r.Bars.Count);
        Assert.True(File.Exists(Path.Combine(dataDir, "prices", "NEW.csv")));

        var client = EgxClient.FromSource(new FileDataSource(dataDir));
        var cleaned = await client.GetDailyBarsAsync("NEW", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        Assert.Equal(2, cleaned.Bars.Count);
        Assert.Contains(cleaned.Issues, i => i.Kind == IssueKind.Duplicate);
        Assert.Equal(2000, cleaned.Bars[1].Volume);
    }

    [Fact]
    public void Writer_output_is_readable_by_SimpleCsv_header()
    {
        var csv = PriceCsvImporter.ToFileDataSourceCsv([new("A", new DateOnly(2026, 1, 4), 1, 2, 0.5m, 1.5m, 10, null)]);
        Assert.Equal("Date,Open,High,Low,Close,Volume,Turnover\n2026-01-04,1,2,0.5,1.5,10,\n", csv);
    }
}
