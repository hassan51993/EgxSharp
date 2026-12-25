using EgxSharp.Models;
using EgxSharp.Symbols;

namespace EgxSharp.Cleaning;

public enum IssueKind
{
    Duplicate,
    InvalidPrice,
    HighBelowLow,
    OutsideRange,
    ZeroVolume,
    NegativeVolume,
    MissingTradingDay,
    WeekendDate,
}

public sealed record DataIssue(DateOnly Date, IssueKind Kind, string Message);

public sealed record CleanResult(IReadOnlyList<DailyBar> Bars, IReadOnlyList<DataIssue> Issues);

public sealed class CleanOptions
{
    /// <summary>Drop days with zero volume (no trades). Default false: keep them but report.</summary>
    public bool DropZeroVolume { get; init; }

    /// <summary>Report weekdays with no bar between the first and last date.</summary>
    public bool ReportGaps { get; init; } = true;

    /// <summary>Known market holidays, so they are not reported as gaps.</summary>
    public IReadOnlySet<DateOnly> Holidays { get; init; } = new HashSet<DateOnly>();
}

/// <summary>
/// Cleans daily bars: one bar per day, sorted, impossible rows removed, and a list of what was found.
/// The Egyptian Exchange trades Sunday to Thursday; Friday and Saturday are the weekend.
/// </summary>
public static class PriceCleaner
{
    public static bool IsEgxTradingWeekday(DateOnly d) => d.DayOfWeek is not (DayOfWeek.Friday or DayOfWeek.Saturday);

    public static CleanResult Clean(IEnumerable<DailyBar> bars, CleanOptions? options = null)
    {
        options ??= new CleanOptions();
        var issues = new List<DataIssue>();
        var byDate = new SortedDictionary<DateOnly, DailyBar>();

        foreach (var raw in bars)
        {
            var bar = raw with { Symbol = SymbolNormalizer.Normalize(raw.Symbol) };

            if (bar.Open <= 0 || bar.High <= 0 || bar.Low <= 0 || bar.Close <= 0)
            {
                issues.Add(new(bar.Date, IssueKind.InvalidPrice, "Price is zero or negative; row dropped."));
                continue;
            }
            if (bar.High < bar.Low)
            {
                issues.Add(new(bar.Date, IssueKind.HighBelowLow, "High is below low; row dropped."));
                continue;
            }
            if (bar.Open > bar.High || bar.Open < bar.Low || bar.Close > bar.High || bar.Close < bar.Low)
            {
                issues.Add(new(bar.Date, IssueKind.OutsideRange, "Open or close outside the high-low range; range widened."));
                bar = bar with
                {
                    High = Math.Max(bar.High, Math.Max(bar.Open, bar.Close)),
                    Low = Math.Min(bar.Low, Math.Min(bar.Open, bar.Close)),
                };
            }
            if (bar.Volume < 0)
            {
                issues.Add(new(bar.Date, IssueKind.NegativeVolume, "Negative volume; row dropped."));
                continue;
            }
            if (!IsEgxTradingWeekday(bar.Date))
                issues.Add(new(bar.Date, IssueKind.WeekendDate, "Date falls on an EGX weekend (Friday or Saturday)."));
            if (bar.Volume == 0)
            {
                issues.Add(new(bar.Date, IssueKind.ZeroVolume, options.DropZeroVolume ? "No trades; row dropped." : "No trades that day."));
                if (options.DropZeroVolume) continue;
            }
            if (byDate.ContainsKey(bar.Date))
                issues.Add(new(bar.Date, IssueKind.Duplicate, "More than one bar for this date; the last one was kept."));
            byDate[bar.Date] = bar;
        }

        if (options.ReportGaps && byDate.Count > 1)
        {
            var first = byDate.Keys.First();
            var last = byDate.Keys.Last();
            for (var d = first.AddDays(1); d < last; d = d.AddDays(1))
            {
                if (IsEgxTradingWeekday(d) && !byDate.ContainsKey(d) && !options.Holidays.Contains(d))
                    issues.Add(new(d, IssueKind.MissingTradingDay, "No bar on a trading weekday (could be a holiday)."));
            }
        }

        return new CleanResult(byDate.Values.ToList(), issues.OrderBy(i => i.Date).ToList());
    }
}
