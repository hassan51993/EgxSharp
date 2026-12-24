using EgxSharp.Models;

namespace EgxSharp.Cleaning;

/// <summary>
/// Back-adjusts historical prices so a chart has no false jumps on split, bonus or dividend days.
/// The most recent prices stay as traded; older prices are scaled down.
/// </summary>
public static class PriceAdjuster
{
    public static IReadOnlyList<DailyBar> Adjust(
        IReadOnlyList<DailyBar> bars,
        IEnumerable<Split>? splits = null,
        IEnumerable<Dividend>? dividends = null)
    {
        if (bars.Count == 0) return bars;
        var sorted = bars.OrderBy(b => b.Date).ToList();
        var priceFactor = new decimal[sorted.Count];
        var volumeFactor = new decimal[sorted.Count];
        Array.Fill(priceFactor, 1m);
        Array.Fill(volumeFactor, 1m);

        foreach (var s in splits ?? [])
        {
            if (s.Ratio <= 0) continue;
            for (var i = 0; i < sorted.Count && sorted[i].Date < s.Date; i++)
            {
                priceFactor[i] /= s.Ratio;
                volumeFactor[i] *= s.Ratio;
            }
        }

        foreach (var d in dividends ?? [])
        {
            // Factor uses the close of the last trading day before the ex-date.
            var prevIndex = sorted.FindLastIndex(b => b.Date < d.ExDate);
            if (prevIndex < 0) continue;
            var prevClose = sorted[prevIndex].Close;
            if (prevClose <= 0 || d.AmountPerShare <= 0 || d.AmountPerShare >= prevClose) continue;
            var factor = 1m - d.AmountPerShare / prevClose;
            for (var i = 0; i <= prevIndex; i++) priceFactor[i] *= factor;
        }

        var result = new List<DailyBar>(sorted.Count);
        for (var i = 0; i < sorted.Count; i++)
        {
            var b = sorted[i];
            var f = priceFactor[i];
            result.Add(b with
            {
                Open = Round(b.Open * f),
                High = Round(b.High * f),
                Low = Round(b.Low * f),
                Close = Round(b.Close * f),
                Volume = (long)Math.Round(b.Volume * volumeFactor[i], MidpointRounding.AwayFromZero),
            });
        }
        return result;
    }

    private static decimal Round(decimal v) => Math.Round(v, 4, MidpointRounding.AwayFromZero);
}
