using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace EgxSharp.Web.Components.Charts;

/// <summary>
/// A small, dependency-free chart drawn as inline SVG. The x axis is by trading day
/// (the position of each date among all dates given), so weekends and holidays leave no holes.
/// </summary>
public partial class SvgChart
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Parameter] public IReadOnlyList<ChartSeries> Series { get; set; } = [];
    [Parameter] public IReadOnlyList<ChartBand> Bands { get; set; } = [];
    [Parameter] public IReadOnlyList<ChartCandle> Candles { get; set; } = [];
    [Parameter] public IReadOnlyList<ChartLevel> Levels { get; set; } = [];

    /// <summary>Fixed axis bounds (for example 0 and 100 for RSI). Null means fit the data.</summary>
    [Parameter] public double? YMin { get; set; }
    [Parameter] public double? YMax { get; set; }
    [Parameter] public bool IncludeZero { get; set; }

    [Parameter] public int Width { get; set; } = 960;
    [Parameter] public int Height { get; set; } = 300;
    [Parameter] public bool ShowXAxis { get; set; } = true;
    [Parameter] public bool ShowLegend { get; set; } = true;
    [Parameter] public string Title { get; set; } = "Chart";
    [Parameter] public string CandleName { get; set; } = "Price";

    /// <summary>Formats y-axis labels and hover values. Null picks a format from the value size.</summary>
    [Parameter] public Func<double, string>? ValueFormat { get; set; }

    private const double PadLeft = 70, PadRight = 14, PadTop = 12;
    private double PadBottom => ShowXAxis ? 26 : 8;

    private List<DateOnly> _dates = [];
    private Dictionary<DateOnly, int> _index = [];
    private double _min, _max;
    private bool _hasData;

    private double PlotWidth => Width - PadLeft - PadRight;
    private double PlotHeight => Height - PadTop - PadBottom;
    private double Step => _dates.Count == 0 ? 1 : PlotWidth / _dates.Count;

    protected override void OnParametersSet()
    {
        var dates = new SortedSet<DateOnly>();
        var values = new List<double>();

        foreach (var s in Series)
            foreach (var p in s.Points)
            {
                dates.Add(p.Date);
                if (p.Value is { } v && double.IsFinite(v)) values.Add(v);
            }
        foreach (var b in Bands)
            foreach (var p in b.Points)
            {
                dates.Add(p.Date);
                if (p.Lower is { } lo && double.IsFinite(lo)) values.Add(lo);
                if (p.Upper is { } hi && double.IsFinite(hi)) values.Add(hi);
            }
        foreach (var c in Candles)
        {
            dates.Add(c.Date);
            values.Add(c.Low);
            values.Add(c.High);
        }

        _dates = dates.ToList();
        _index = _dates.Select((d, i) => (d, i)).ToDictionary(x => x.d, x => x.i);
        _hasData = _dates.Count > 0 && values.Count > 0;
        if (!_hasData) return;

        if (IncludeZero || Series.Any(s => s.Kind == ChartSeriesKind.Bars)) values.Add(0);
        values.AddRange(Levels.Select(l => l.Value));

        var min = YMin ?? values.Min();
        var max = YMax ?? values.Max();
        if (max <= min)
        {
            var pad = Math.Abs(max) * 0.05 + 1;
            min -= pad;
            max += pad;
        }
        else if (YMin is null || YMax is null)
        {
            var pad = (max - min) * 0.05;
            if (YMin is null && !(min == 0 && values.All(v => v >= 0))) min -= pad;
            if (YMax is null) max += pad;
        }
        _min = min;
        _max = max;
    }

    private double X(int i) => PadLeft + (i + 0.5) * Step;

    private double Y(double v) => PadTop + (_max - v) / (_max - _min) * PlotHeight;

    private double Baseline => Y(Math.Clamp(0, _min, _max));

    private static string F(double v) => v.ToString("0.##", Inv);

    private string Format(double v)
    {
        if (ValueFormat is not null) return ValueFormat(v);
        var scale = Math.Max(Math.Abs(_max), Math.Abs(_min));
        if (scale >= 1_000_000_000) return (v / 1_000_000_000).ToString("0.##", Inv) + "B";
        if (scale >= 1_000_000) return (v / 1_000_000).ToString("0.##", Inv) + "M";
        if (scale >= 1_000) return v.ToString("N0", Inv);
        return v.ToString("N2", Inv);
    }

    private IEnumerable<double> YTicks()
    {
        var range = _max - _min;
        var rough = range / 5;
        var mag = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        var norm = rough / mag;
        var step = (norm < 1.5 ? 1 : norm < 3 ? 2 : norm < 7 ? 5 : 10) * mag;
        for (var t = Math.Ceiling(_min / step) * step; t <= _max + step * 1e-9; t += step)
            yield return Math.Abs(t) < step * 1e-9 ? 0 : t;
    }

    private IEnumerable<int> XTickIndexes()
    {
        var n = _dates.Count;
        if (n == 0) yield break;
        var count = Math.Min(n, Math.Max(2, Width / 140));
        var last = -1;
        for (var k = 0; k < count; k++)
        {
            var i = count == 1 ? 0 : (int)Math.Round(k * (n - 1) / (double)(count - 1));
            if (i != last) yield return i;
            last = i;
        }
    }

    private string DateLabel(DateOnly d)
    {
        var span = _dates.Count > 1 ? _dates[^1].DayNumber - _dates[0].DayNumber : 0;
        return d.ToString(span > 400 ? "MMM yyyy" : "dd MMM yy", Inv);
    }

    /// <summary>Path for one line series, broken at null values.</summary>
    private string LinePath(ChartSeries s)
    {
        var sb = new StringBuilder();
        var pen = false;
        foreach (var p in s.Points.OrderBy(p => p.Date))
        {
            if (p.Value is not { } v || !double.IsFinite(v) || !_index.TryGetValue(p.Date, out var i))
            {
                pen = false;
                continue;
            }
            sb.Append(pen ? " L" : " M").Append(F(X(i))).Append(' ').Append(F(Y(v)));
            pen = true;
        }
        return sb.ToString().Trim();
    }

    /// <summary>One closed polygon per unbroken run of band points.</summary>
    private IEnumerable<string> BandPolygons(ChartBand band)
    {
        var run = new List<(int I, double Lo, double Hi)>();
        foreach (var p in band.Points.OrderBy(p => p.Date))
        {
            if (p.Lower is { } lo && p.Upper is { } hi && double.IsFinite(lo) && double.IsFinite(hi) && _index.TryGetValue(p.Date, out var i))
            {
                run.Add((i, lo, hi));
                continue;
            }
            if (run.Count > 1) yield return Polygon(run);
            run.Clear();
        }
        if (run.Count > 1) yield return Polygon(run);

        string Polygon(List<(int I, double Lo, double Hi)> r)
        {
            var pts = r.Select(x => $"{F(X(x.I))},{F(Y(x.Hi))}")
                .Concat(Enumerable.Reverse(r).Select(x => $"{F(X(x.I))},{F(Y(x.Lo))}"));
            return string.Join(' ', pts);
        }
    }

    /// <summary>Hover text for one date: the date and every value shown on it.</summary>
    private string HoverText(int i)
    {
        var d = _dates[i];
        var sb = new StringBuilder(d.ToString("yyyy-MM-dd ddd", Inv));
        foreach (var c in Candles.Where(c => c.Date == d))
            sb.Append('\n').Append(CandleName).Append(": O ").Append(Format(c.Open)).Append(" H ").Append(Format(c.High))
              .Append(" L ").Append(Format(c.Low)).Append(" C ").Append(Format(c.Close));
        foreach (var s in Series.Where(s => s.ShowInLegend))
        {
            var p = s.Points.FirstOrDefault(p => p.Date == d);
            if (p.Date == d && p.Value is { } v) sb.Append('\n').Append(s.Name).Append(": ").Append(Format(v));
        }
        foreach (var b in Bands)
        {
            var p = b.Points.FirstOrDefault(p => p.Date == d);
            if (p.Date == d && p.Lower is { } lo && p.Upper is { } hi)
                sb.Append('\n').Append(b.Name).Append(": ").Append(Format(lo)).Append(" – ").Append(Format(hi));
        }
        return sb.ToString();
    }

    /// <summary>
    /// SVG &lt;text&gt; written as markup: Razor treats a literal &lt;text&gt; tag inside code blocks as its own
    /// transition tag and would drop it.
    /// </summary>
    private static MarkupString SvgText(double x, double y, string content, string anchor = "start", string cssClass = "chart-label") =>
        new($"<text x=\"{F(x)}\" y=\"{F(y)}\" text-anchor=\"{anchor}\" class=\"{cssClass}\">{WebUtility.HtmlEncode(content)}</text>");
}
