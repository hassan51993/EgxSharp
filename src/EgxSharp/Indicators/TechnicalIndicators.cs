namespace EgxSharp.Indicators;

public sealed record MacdResult(IReadOnlyList<double?> Macd, IReadOnlyList<double?> Signal, IReadOnlyList<double?> Histogram);

public sealed record BollingerResult(IReadOnlyList<double?> Middle, IReadOnlyList<double?> Upper, IReadOnlyList<double?> Lower);

/// <summary>
/// Indicators computed from a price series (oldest first). Every output has the same length as
/// the input; positions without enough history are null.
/// </summary>
public static class TechnicalIndicators
{
    public static IReadOnlyList<double?> Sma(IReadOnlyList<double> values, int period)
    {
        Guard(period);
        var result = new double?[values.Count];
        double sum = 0;
        for (var i = 0; i < values.Count; i++)
        {
            sum += values[i];
            if (i >= period) sum -= values[i - period];
            if (i >= period - 1) result[i] = sum / period;
        }
        return result;
    }

    /// <summary>Exponential moving average seeded with the SMA of the first <paramref name="period"/> values.</summary>
    public static IReadOnlyList<double?> Ema(IReadOnlyList<double> values, int period)
    {
        Guard(period);
        var result = new double?[values.Count];
        if (values.Count < period) return result;
        var k = 2.0 / (period + 1);
        double seed = 0;
        for (var i = 0; i < period; i++) seed += values[i];
        double ema = seed / period;
        result[period - 1] = ema;
        for (var i = period; i < values.Count; i++)
        {
            ema = values[i] * k + ema * (1 - k);
            result[i] = ema;
        }
        return result;
    }

    /// <summary>Relative Strength Index with Wilder's smoothing (default period 14).</summary>
    public static IReadOnlyList<double?> Rsi(IReadOnlyList<double> values, int period = 14)
    {
        Guard(period);
        var result = new double?[values.Count];
        if (values.Count <= period) return result;
        double gain = 0, loss = 0;
        for (var i = 1; i <= period; i++)
        {
            var change = values[i] - values[i - 1];
            if (change > 0) gain += change; else loss -= change;
        }
        double avgGain = gain / period, avgLoss = loss / period;
        result[period] = ToRsi(avgGain, avgLoss);
        for (var i = period + 1; i < values.Count; i++)
        {
            var change = values[i] - values[i - 1];
            var g = change > 0 ? change : 0;
            var l = change < 0 ? -change : 0;
            avgGain = (avgGain * (period - 1) + g) / period;
            avgLoss = (avgLoss * (period - 1) + l) / period;
            result[i] = ToRsi(avgGain, avgLoss);
        }
        return result;
    }

    public static MacdResult Macd(IReadOnlyList<double> values, int fast = 12, int slow = 26, int signal = 9)
    {
        Guard(fast); Guard(slow); Guard(signal);
        if (fast >= slow) throw new ArgumentException("Fast period must be shorter than slow period.");
        var fastEma = Ema(values, fast);
        var slowEma = Ema(values, slow);
        var macd = new double?[values.Count];
        for (var i = 0; i < values.Count; i++)
            if (fastEma[i] is { } f && slowEma[i] is { } s) macd[i] = f - s;

        var start = Array.FindIndex(macd, v => v.HasValue);
        var signalLine = new double?[values.Count];
        var hist = new double?[values.Count];
        if (start >= 0)
        {
            var macdValues = macd.Skip(start).Select(v => v!.Value).ToList();
            var sig = Ema(macdValues, signal);
            for (var j = 0; j < sig.Count; j++)
            {
                signalLine[start + j] = sig[j];
                if (sig[j] is { } sv) hist[start + j] = macd[start + j]!.Value - sv;
            }
        }
        return new MacdResult(macd, signalLine, hist);
    }

    /// <summary>Bollinger Bands: SMA plus and minus <paramref name="width"/> population standard deviations.</summary>
    public static BollingerResult Bollinger(IReadOnlyList<double> values, int period = 20, double width = 2)
    {
        Guard(period);
        var middle = Sma(values, period);
        var upper = new double?[values.Count];
        var lower = new double?[values.Count];
        for (var i = period - 1; i < values.Count; i++)
        {
            var mean = middle[i]!.Value;
            double sq = 0;
            for (var j = i - period + 1; j <= i; j++) sq += (values[j] - mean) * (values[j] - mean);
            var sd = Math.Sqrt(sq / period);
            upper[i] = mean + width * sd;
            lower[i] = mean - width * sd;
        }
        return new BollingerResult(middle, upper, lower);
    }

    private static double ToRsi(double avgGain, double avgLoss)
    {
        if (avgLoss == 0) return avgGain == 0 ? 50 : 100;
        var rs = avgGain / avgLoss;
        return 100 - 100 / (1 + rs);
    }

    private static void Guard(int period)
    {
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(period), "Period must be at least 1.");
    }
}
