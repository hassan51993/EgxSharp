using EgxSharp.Indicators;

namespace EgxSharp.Tests;

public class IndicatorTests
{
    private const double Tol = 1e-9;

    [Fact]
    public void Sma_matches_hand_calculation()
    {
        var sma = TechnicalIndicators.Sma([1, 2, 3, 4, 5], 3);
        Assert.Equal([null, null, 2.0, 3.0, 4.0], sma);
    }

    [Fact]
    public void Ema_seeds_with_sma_then_smooths()
    {
        var ema = TechnicalIndicators.Ema([1, 2, 3, 4, 5], 3);
        Assert.Null(ema[1]);
        Assert.Equal(2.0, ema[2]!.Value, Tol);
        Assert.Equal(3.0, ema[3]!.Value, Tol); // 4*0.5 + 2*0.5
        Assert.Equal(4.0, ema[4]!.Value, Tol); // 5*0.5 + 3*0.5
    }

    [Fact]
    public void Short_input_gives_all_nulls_with_same_length()
    {
        Assert.All(TechnicalIndicators.Ema([1, 2], 5), v => Assert.Null(v));
        Assert.All(TechnicalIndicators.Rsi([1, 2, 3], 14), v => Assert.Null(v));
        Assert.Equal(2, TechnicalIndicators.Sma([1, 2], 5).Count);
    }

    [Fact]
    public void Rsi_extremes()
    {
        var up = Enumerable.Range(1, 30).Select(i => (double)i).ToList();
        Assert.Equal(100, TechnicalIndicators.Rsi(up)[^1]!.Value, Tol);
        var down = up.AsEnumerable().Reverse().ToList();
        Assert.Equal(0, TechnicalIndicators.Rsi(down)[^1]!.Value, Tol);
        var flat = Enumerable.Repeat(5.0, 30).ToList();
        Assert.Equal(50, TechnicalIndicators.Rsi(flat)[^1]!.Value, Tol);
    }

    [Fact]
    public void Rsi_first_value_with_period_2()
    {
        // changes: +1, -0.5 -> avg gain 0.5, avg loss 0.25 -> RS 2 -> RSI 66.67
        var rsi = TechnicalIndicators.Rsi([10, 11, 10.5], 2);
        Assert.Equal(100 - 100 / 3.0, rsi[2]!.Value, 1e-9);
        Assert.Null(rsi[1]);
    }

    [Fact]
    public void Rsi_stays_between_0_and_100()
    {
        var rng = new Random(1);
        var series = Enumerable.Range(0, 300).Select(_ => 50 + rng.NextDouble() * 10).ToList();
        Assert.All(TechnicalIndicators.Rsi(series).Where(v => v.HasValue), v => Assert.InRange(v!.Value, 0, 100));
    }

    [Fact]
    public void Macd_histogram_is_macd_minus_signal()
    {
        var rng = new Random(3);
        var series = Enumerable.Range(0, 120).Select(i => 100 + i * 0.1 + rng.NextDouble()).ToList();
        var m = TechnicalIndicators.Macd(series);
        Assert.Equal(series.Count, m.Macd.Count);
        Assert.Null(m.Macd[24]);
        Assert.NotNull(m.Macd[25]);
        Assert.Null(m.Signal[32]);
        Assert.NotNull(m.Signal[33]);
        for (var i = 33; i < series.Count; i++)
            Assert.Equal(m.Macd[i]!.Value - m.Signal[i]!.Value, m.Histogram[i]!.Value, Tol);
    }

    [Fact]
    public void Macd_rejects_fast_not_shorter_than_slow() =>
        Assert.Throws<ArgumentException>(() => TechnicalIndicators.Macd([1, 2, 3], 26, 12));

    [Fact]
    public void Bollinger_on_flat_series_collapses_and_widens_with_variance()
    {
        var flat = TechnicalIndicators.Bollinger(Enumerable.Repeat(10.0, 25).ToList(), 20);
        Assert.Equal(10, flat.Upper[^1]!.Value, Tol);
        Assert.Equal(10, flat.Lower[^1]!.Value, Tol);

        // values 1..4, period 4: mean 2.5, population sd sqrt(1.25)
        var b = TechnicalIndicators.Bollinger([1, 2, 3, 4], 4, 2);
        Assert.Equal(2.5, b.Middle[3]!.Value, Tol);
        Assert.Equal(2.5 + 2 * Math.Sqrt(1.25), b.Upper[3]!.Value, Tol);
        Assert.Equal(2.5 - 2 * Math.Sqrt(1.25), b.Lower[3]!.Value, Tol);
    }

    [Fact]
    public void Period_below_one_throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TechnicalIndicators.Sma([1], 0));
}
