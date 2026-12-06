using System.Windows;
using System.Windows.Media;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace SubHub.Desktop.Themes;

public static class ChartStyle
{
    public static SolidColorPaint Accent => Paint("Accent");
    public static SolidColorPaint Legend => Paint("Muted");
    public static SolidColorPaint TooltipText => Paint("Ink");
    public static SolidColorPaint TooltipBackground => Paint("Raised");

    internal static SolidColorPaint AccentStroke => Paint("Accent", 3);
    internal static SolidColorPaint AccentFill => new(Accent.Color.WithAlpha(46));

    internal static Axis Axis(string[]? labels = null) => new()
    {
        Labels = labels,
        LabelsPaint = Paint("Muted"),
        SeparatorsPaint = Paint("Line", 1)
    };

    private static SolidColorPaint Paint(string resource, float strokeWidth = 0)
    {
        var color = ((SolidColorBrush)Application.Current.FindResource(resource)).Color;
        var skColor = new SKColor(color.R, color.G, color.B, color.A);
        return strokeWidth > 0 ? new(skColor, strokeWidth) : new(skColor);
    }
}
