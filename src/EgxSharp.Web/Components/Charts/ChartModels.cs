namespace EgxSharp.Web.Components.Charts;

/// <summary>One value on a date. A null value is a gap: lines break there.</summary>
public readonly record struct ChartPoint(DateOnly Date, double? Value);

public enum ChartSeriesKind
{
    /// <summary>A line through the points; nulls break the line.</summary>
    Line,
    /// <summary>Vertical bars from zero (or the bottom of the axis when zero is off-scale).</summary>
    Bars,
}

/// <summary>A named series drawn in one color.</summary>
public sealed record ChartSeries(string Name, string Color, IReadOnlyList<ChartPoint> Points)
{
    public ChartSeriesKind Kind { get; init; } = ChartSeriesKind.Line;
    public double StrokeWidth { get; init; } = 1.6;
    /// <summary>Bars only: color for values below zero. Defaults to <see cref="Color"/>.</summary>
    public string? NegativeColor { get; init; }
    /// <summary>Line only: draw dashed.</summary>
    public bool Dashed { get; init; }
    /// <summary>Show in the legend and the hover text.</summary>
    public bool ShowInLegend { get; init; } = true;
}

/// <summary>A point of a shaded band. Either bound being null is a gap.</summary>
public readonly record struct ChartBandPoint(DateOnly Date, double? Lower, double? Upper);

/// <summary>A shaded area between a lower and an upper line, such as Bollinger bands.</summary>
public sealed record ChartBand(string Name, string Color, IReadOnlyList<ChartBandPoint> Points)
{
    public double Opacity { get; init; } = 0.15;
}

/// <summary>One open-high-low-close candle.</summary>
public readonly record struct ChartCandle(DateOnly Date, double Open, double High, double Low, double Close);

/// <summary>A horizontal reference line, such as 30 and 70 on RSI.</summary>
public readonly record struct ChartLevel(double Value, string Color, string? Label = null);

public static class ChartColors
{
    public const string Price = "#1f5fbf";
    public const string Up = "#1a8f4c";
    public const string Down = "#c43c3c";
    public const string Overlay = "#e08a00";
    public const string Overlay2 = "#7a4fc9";
    public const string Band = "#7a4fc9";
    public const string Volume = "#8aa1bd";
    public const string Level = "#9aa3ad";
}
