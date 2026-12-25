using System.Globalization;
using System.Text;
using System.Text.Json;
using EgxSharp.Cleaning;
using EgxSharp.Models;
using EgxSharp.Providers.Files;

namespace EgxSharp.Samples;

/// <summary>
/// Writes a fully SYNTHETIC data folder in the <see cref="FileDataSource"/> layout.
/// Every company, ticker, price and statement here is made up, so the library, API and
/// demo site can run and be tested without any real market data or any account.
/// </summary>
public static class SampleDataGenerator
{
    public static readonly DateOnly DefaultStart = new(2024, 12, 1);
    public static readonly DateOnly DefaultEnd = new(2026, 12, 24);

    private sealed record Company(string Symbol, string NameEn, string NameAr, string Sector, decimal StartPrice, double Drift, double Vol, long BaseVolume);

    private static readonly Company[] Companies =
    [
        new("SMPBK", "Sample Bank (synthetic)", "بنك تجريبي (بيانات مصطنعة)", "BANKS", 80m, 0.0006, 0.018, 2_000_000),
        new("SMPRE", "Sample Real Estate (synthetic)", "عقارات تجريبية (بيانات مصطنعة)", "REALESTATE", 45m, 0.0004, 0.025, 3_500_000),
        new("SMPFD", "Sample Foods (synthetic)", "أغذية تجريبية (بيانات مصطنعة)", "FOOD", 22m, 0.0003, 0.015, 900_000),
        new("SMPTL", "Sample Telecom (synthetic)", "اتصالات تجريبية (بيانات مصطنعة)", "TELECOM", 31m, 0.0002, 0.017, 1_200_000),
        new("SMPIN", "Sample Industries (synthetic)", "صناعات تجريبية (بيانات مصطنعة)", "INDUSTRIALS", 12m, 0.0005, 0.03, 5_000_000),
    ];

    private static readonly SectorInfo[] Sectors =
    [
        new("BANKS", "Banks", "بنوك"),
        new("REALESTATE", "Real Estate", "عقارات"),
        new("FOOD", "Food, Beverages and Tobacco", "أغذية ومشروبات وتبغ"),
        new("TELECOM", "IT, Media and Communication", "اتصالات وإعلام وتكنولوجيا"),
        new("INDUSTRIALS", "Industrial Goods and Services", "سلع وخدمات صناعية"),
    ];

    public static void Write(string directory, int seed = 42, DateOnly? start = null, DateOnly? end = null)
    {
        var from = start ?? DefaultStart;
        var to = end ?? DefaultEnd;
        Directory.CreateDirectory(directory);
        Directory.CreateDirectory(Path.Combine(directory, "prices"));
        Directory.CreateDirectory(Path.Combine(directory, "indices"));
        Directory.CreateDirectory(Path.Combine(directory, "financials"));

        var rng = new Random(seed);
        var days = TradingDays(from, to).ToList();

        var securities = Companies.Select(c => new Security
        {
            Symbol = c.Symbol,
            NameEn = c.NameEn,
            NameAr = c.NameAr,
            Sector = c.Sector,
            Aliases = [c.Symbol + ".CA", c.Symbol + ".EGX"],
        }).ToList();
        WriteJson(Path.Combine(directory, "securities.json"), securities);
        WriteJson(Path.Combine(directory, "sectors.json"), Sectors);

        var splits = new List<Split> { new("SMPIN", new DateOnly(2025, 9, 14), 2m), new("SMPRE", new DateOnly(2026, 3, 15), 1.25m) };
        var dividends = new List<Dividend>
        {
            new("SMPBK", new DateOnly(2025, 4, 6), 2.5m, "EGP", new DateOnly(2025, 4, 13)),
            new("SMPBK", new DateOnly(2026, 4, 5), 3.0m, "EGP", new DateOnly(2026, 4, 12)),
            new("SMPFD", new DateOnly(2025, 6, 1), 0.75m, "EGP", new DateOnly(2025, 6, 8)),
            new("SMPTL", new DateOnly(2026, 5, 3), 1.1m, "EGP", new DateOnly(2026, 5, 10)),
        };

        var closesBySymbol = new Dictionary<string, List<decimal>>();
        foreach (var c in Companies)
        {
            var bars = SimulateBars(c, days, rng, splits.Where(s => s.Symbol == c.Symbol).ToList(), dividends.Where(d => d.Symbol == c.Symbol).ToList());
            closesBySymbol[c.Symbol] = bars.Select(b => b.Close).ToList();
            var sb = new StringBuilder("Date,Open,High,Low,Close,Volume,Turnover\n");
            foreach (var b in bars)
                sb.Append(CultureInfo.InvariantCulture, $"{b.Date:yyyy-MM-dd},{b.Open},{b.High},{b.Low},{b.Close},{b.Volume},{b.Turnover}\n");
            File.WriteAllText(Path.Combine(directory, "prices", c.Symbol + ".csv"), sb.ToString());
        }

        WriteIndex(directory, "SAMPLE30", 30_000m, days, closesBySymbol, Companies.Select(c => c.Symbol).ToArray());
        WriteIndex(directory, "SAMPLE70", 9_000m, days, closesBySymbol, ["SMPFD", "SMPTL", "SMPIN"]);

        var div = new StringBuilder("Symbol,ExDate,AmountPerShare,Currency,PaymentDate\n");
        foreach (var d in dividends) div.Append(CultureInfo.InvariantCulture, $"{d.Symbol},{d.ExDate:yyyy-MM-dd},{d.AmountPerShare},{d.Currency},{d.PaymentDate:yyyy-MM-dd}\n");
        File.WriteAllText(Path.Combine(directory, "dividends.csv"), div.ToString());

        var spl = new StringBuilder("Symbol,Date,Ratio\n");
        foreach (var s in splits) spl.Append(CultureInfo.InvariantCulture, $"{s.Symbol},{s.Date:yyyy-MM-dd},{s.Ratio}\n");
        File.WriteAllText(Path.Combine(directory, "splits.csv"), spl.ToString());

        foreach (var c in Companies)
            WriteJson(Path.Combine(directory, "financials", c.Symbol + ".json"), Statements(c, rng));

        WriteJson(Path.Combine(directory, "disclosures.json"), Disclosures());
        File.WriteAllText(Path.Combine(directory, "README.md"),
            "# Synthetic sample data\n\nEverything in this folder is made up by `SampleDataGenerator` (seed " + seed + ").\n" +
            "No company, ticker, price, statement or disclosure here is real. Do not use it for any decision.\n\n" +
            "كل البيانات في الفولدر ده مصطنعة ومش حقيقية، ومتستخدمهاش في أي قرار.\n");
    }

    private static IEnumerable<DateOnly> TradingDays(DateOnly from, DateOnly to)
    {
        for (var d = from; d <= to; d = d.AddDays(1))
            if (PriceCleaner.IsEgxTradingWeekday(d)) yield return d;
    }

    private static List<DailyBar> SimulateBars(Company c, List<DateOnly> days, Random rng, List<Split> splits, List<Dividend> dividends)
    {
        var bars = new List<DailyBar>(days.Count);
        var price = (double)c.StartPrice;
        foreach (var day in days)
        {
            foreach (var s in splits.Where(s => s.Date == day)) price /= (double)s.Ratio;
            foreach (var d in dividends.Where(d => d.ExDate == day)) price = Math.Max(0.5, price - (double)d.AmountPerShare);

            var open = price * (1 + Gaussian(rng) * c.Vol * 0.3);
            var close = Math.Max(0.5, open * (1 + c.Drift + Gaussian(rng) * c.Vol));
            var high = Math.Max(open, close) * (1 + Math.Abs(Gaussian(rng)) * c.Vol * 0.5);
            var low = Math.Min(open, close) * (1 - Math.Abs(Gaussian(rng)) * c.Vol * 0.5);
            var volume = (long)(c.BaseVolume * (0.5 + rng.NextDouble()));
            var o = R(open); var h = R(high); var l = R(low); var cl = R(close);
            bars.Add(new DailyBar(c.Symbol, day, o, Math.Max(h, Math.Max(o, cl)), Math.Min(l, Math.Min(o, cl)), cl, volume, Math.Round(cl * volume, 2)));
            price = close;
        }
        return bars;
    }

    private static void WriteIndex(string directory, string code, decimal baseValue, List<DateOnly> days, Dictionary<string, List<decimal>> closes, string[] members)
    {
        var sb = new StringBuilder("Date,Close,Open,High,Low\n");
        decimal? prevClose = null;
        for (var i = 0; i < days.Count; i++)
        {
            // Equal-weight index of daily returns, so splits and dividends in members don't jump the index.
            decimal ret = 0;
            if (i > 0)
            {
                foreach (var m in members) ret += closes[m][i] / closes[m][i - 1] - 1;
                ret /= members.Length;
                ret = Math.Clamp(ret, -0.08m, 0.08m);
            }
            var close = R((double)((prevClose ?? baseValue) * (1 + ret)));
            var open = prevClose ?? close;
            sb.Append(CultureInfo.InvariantCulture, $"{days[i]:yyyy-MM-dd},{close},{open},{Math.Max(open, close)},{Math.Min(open, close)}\n");
            prevClose = close;
        }
        File.WriteAllText(Path.Combine(directory, "indices", code + ".csv"), sb.ToString());
    }

    private static List<FinancialStatement> Statements(Company c, Random rng)
    {
        var list = new List<FinancialStatement>();
        var revenue = (decimal)(c.BaseVolume * 3) * (0.8m + (decimal)rng.NextDouble() * 0.4m);
        foreach (var year in new[] { 2023, 2024, 2025 })
        {
            revenue *= 1.1m + (decimal)rng.NextDouble() * 0.2m;
            var net = revenue * (0.08m + (decimal)rng.NextDouble() * 0.1m);
            var end = new DateOnly(year, 12, 31);
            list.Add(new FinancialStatement
            {
                Symbol = c.Symbol, Type = StatementType.Income, Period = PeriodType.Annual, PeriodEnd = end,
                Items = new Dictionary<string, decimal> { ["Revenue"] = Math.Round(revenue), ["OperatingIncome"] = Math.Round(net * 1.4m), ["NetIncome"] = Math.Round(net) },
            });
            list.Add(new FinancialStatement
            {
                Symbol = c.Symbol, Type = StatementType.BalanceSheet, Period = PeriodType.Annual, PeriodEnd = end,
                Items = new Dictionary<string, decimal> { ["TotalAssets"] = Math.Round(revenue * 2.5m), ["TotalLiabilities"] = Math.Round(revenue * 1.5m), ["TotalEquity"] = Math.Round(revenue) },
            });
            list.Add(new FinancialStatement
            {
                Symbol = c.Symbol, Type = StatementType.CashFlow, Period = PeriodType.Annual, PeriodEnd = end,
                Items = new Dictionary<string, decimal> { ["OperatingCashFlow"] = Math.Round(net * 1.2m), ["CapitalExpenditure"] = Math.Round(-net * 0.5m), ["FreeCashFlow"] = Math.Round(net * 0.7m) },
            });
        }
        foreach (var (q, month, day) in new[] { (1, 3, 31), (2, 6, 30), (3, 9, 30) })
        {
            var qRev = revenue / 4 * (0.9m + (decimal)rng.NextDouble() * 0.2m);
            list.Add(new FinancialStatement
            {
                Symbol = c.Symbol, Type = StatementType.Income, Period = PeriodType.Quarterly, PeriodEnd = new DateOnly(2026, month, day),
                Items = new Dictionary<string, decimal> { ["Revenue"] = Math.Round(qRev), ["NetIncome"] = Math.Round(qRev * 0.1m) },
            });
        }
        return list;
    }

    private static List<Disclosure> Disclosures() =>
    [
        new() { Symbol = "SMPBK", Date = new DateOnly(2026, 3, 1), Title = "Board approves annual results (synthetic)", TitleAr = "مجلس الإدارة يعتمد النتائج السنوية (مصطنع)", Category = "Results" },
        new() { Symbol = "SMPBK", Date = new DateOnly(2026, 3, 20), Title = "General assembly approves cash dividend (synthetic)", TitleAr = "الجمعية العامة توافق على توزيع نقدي (مصطنع)", Category = "Dividends" },
        new() { Symbol = "SMPRE", Date = new DateOnly(2026, 2, 10), Title = "Bonus share issue announced (synthetic)", TitleAr = "إعلان توزيع أسهم مجانية (مصطنع)", Category = "Corporate action" },
        new() { Symbol = "SMPIN", Date = new DateOnly(2025, 8, 20), Title = "Stock split approved (synthetic)", TitleAr = "الموافقة على تجزئة السهم (مصطنع)", Category = "Corporate action" },
        new() { Symbol = "SMPFD", Date = new DateOnly(2026, 11, 12), Title = "Q3 results published (synthetic)", TitleAr = "نشر نتائج الربع الثالث (مصطنع)", Category = "Results" },
        new() { Symbol = "SMPTL", Date = new DateOnly(2026, 10, 5), Title = "New board member appointed (synthetic)", TitleAr = "تعيين عضو مجلس إدارة جديد (مصطنع)", Category = "Governance" },
    ];

    private static double Gaussian(Random rng)
    {
        var u1 = 1.0 - rng.NextDouble();
        var u2 = rng.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
    }

    private static decimal R(double v) => Math.Round((decimal)v, 2, MidpointRounding.AwayFromZero);

    private static void WriteJson<T>(string path, T value) =>
        File.WriteAllText(path, JsonSerializer.Serialize(value, FileDataSource.Json));
}
