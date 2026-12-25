using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace NPK.CreditCalculator.App.Controls;

/// <summary>Кольцевая диаграмма структуры платежей: основной долг, проценты, комиссия.</summary>
public sealed class DonutChart : FrameworkElement
{
    public static readonly DependencyProperty PrincipalProperty = DependencyProperty.Register(
        nameof(Principal), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty InterestProperty = DependencyProperty.Register(
        nameof(Interest), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CommissionProperty = DependencyProperty.Register(
        nameof(Commission), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RingThicknessProperty = DependencyProperty.Register(
        nameof(RingThickness), typeof(double), typeof(DonutChart),
        new FrameworkPropertyMetadata(26d, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Principal { get => (double)GetValue(PrincipalProperty); set => SetValue(PrincipalProperty, value); }
    public double Interest { get => (double)GetValue(InterestProperty); set => SetValue(InterestProperty, value); }
    public double Commission { get => (double)GetValue(CommissionProperty); set => SetValue(CommissionProperty, value); }
    public double RingThickness { get => (double)GetValue(RingThicknessProperty); set => SetValue(RingThicknessProperty, value); }

    private static readonly Brush TrackBrush = Freeze(new SolidColorBrush(Color.FromRgb(238, 241, 245)));
    private static readonly Brush PrincipalBrush = Freeze(new SolidColorBrush(Color.FromRgb(24, 138, 141)));
    private static readonly Brush InterestBrush = Freeze(new SolidColorBrush(Color.FromRgb(217, 164, 65)));
    private static readonly Brush CommissionBrush = Freeze(new SolidColorBrush(Color.FromRgb(224, 122, 95)));
    private static readonly Brush TextBrush = Freeze(new SolidColorBrush(Color.FromRgb(20, 33, 61)));
    private static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(102, 112, 133)));

    public DonutChart()
    {
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0) return;

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var size = Math.Min(width, height);
        var thickness = Math.Min(RingThickness, size / 4);
        var radius = (size - thickness) / 2 - 2;
        var center = new Point(width / 2, height / 2);

        dc.DrawEllipse(null, new Pen(TrackBrush, thickness), center, radius, radius);

        var total = Principal + Interest + Commission;
        if (total > 0)
        {
            var startAngle = -90d;
            foreach (var (segmentValue, brush) in new[] { (Principal, PrincipalBrush), (Interest, InterestBrush), (Commission, CommissionBrush) })
            {
                if (segmentValue <= 0) continue;
                var sweep = 360d * segmentValue / total;
                DrawArc(dc, center, radius, thickness, startAngle, sweep, brush);
                startAngle += sweep;
            }
        }

        var principalShare = total > 0 ? Math.Round(Principal / total * 100) : 0;
        var caption = MakeText("Доля долга", 11, MutedBrush, dpi);
        var value = MakeText($"{principalShare:0}%", 24, TextBrush, dpi, FontWeights.SemiBold);
        dc.DrawText(caption, new Point(center.X - caption.Width / 2, center.Y - caption.Height - 1));
        dc.DrawText(value, new Point(center.X - value.Width / 2, center.Y - 2));
    }

    private static void DrawArc(DrawingContext dc, Point center, double radius, double thickness,
        double startAngle, double sweepAngle, Brush brush)
    {
        var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        if (sweepAngle >= 359.99)
        {
            dc.DrawEllipse(null, pen, center, radius, radius);
            return;
        }

        var start = PointOnCircle(center, radius, startAngle);
        var end = PointOnCircle(center, radius, startAngle + sweepAngle);
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.ArcTo(end, new Size(radius, radius), 0, sweepAngle > 180, SweepDirection.Clockwise, true, false);
        }
        geometry.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private static Point PointOnCircle(Point center, double radius, double angleDegrees)
    {
        var rad = angleDegrees * Math.PI / 180d;
        return new Point(center.X + radius * Math.Cos(rad), center.Y + radius * Math.Sin(rad));
    }

    private static FormattedText MakeText(string text, double size, Brush brush, double dpi, FontWeight? weight = null)
        => new(text, CultureInfo.GetCultureInfo("ru-RU"), FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight ?? FontWeights.Normal, FontStretches.Normal),
            size, brush, dpi);

    private static Brush Freeze(Brush brush)
    {
        if (brush.CanFreeze) brush.Freeze();
        return brush;
    }
}

/// <summary>Горизонтальная столбчатая диаграмма для сравнения предложений.</summary>
public sealed class BarChart : FrameworkElement
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items), typeof(IEnumerable<ChartItem>), typeof(BarChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable<ChartItem>? Items
    {
        get => (IEnumerable<ChartItem>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    private static readonly Brush TrackBrush = Freeze(new SolidColorBrush(Color.FromRgb(241, 244, 248)));
    private static readonly Brush TextBrush = Freeze(new SolidColorBrush(Color.FromRgb(23, 43, 77)));
    private static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(102, 112, 133)));

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var items = Items?.ToList();
        if (items is null || items.Count == 0 || ActualWidth <= 0 || ActualHeight <= 0)
        {
            if (ActualHeight > 0)
            {
                var dpiEmpty = VisualTreeHelper.GetDpi(this).PixelsPerDip;
                var empty = MakeText("Недостаточно данных для построения диаграммы", 12, MutedBrush, dpiEmpty);
                dc.DrawText(empty, new Point(0, Math.Max(0, ActualHeight / 2 - empty.Height / 2)));
            }
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var labelWidth = Math.Min(218, ActualWidth * 0.36);
        var valueWidth = 92d;
        var barLeft = labelWidth + 10;
        var barRight = ActualWidth - valueWidth - 8;
        var barArea = Math.Max(20, barRight - barLeft);
        var rowHeight = ActualHeight / items.Count;
        var barHeight = Math.Min(18, Math.Max(8, rowHeight * 0.38));
        var max = items.Max(i => i.Value);
        if (max <= 0) max = 1;

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var centerY = rowHeight * index + rowHeight / 2;

            var label = MakeText(item.Label, 12, TextBrush, dpi, item.IsHighlighted ? FontWeights.SemiBold : FontWeights.Normal);
            label.MaxTextWidth = labelWidth;
            label.MaxLineCount = 1;
            label.Trimming = TextTrimming.CharacterEllipsis;
            dc.DrawText(label, new Point(0, centerY - label.Height / 2));

            var trackRect = new Rect(barLeft, centerY - barHeight / 2, barArea, barHeight);
            dc.DrawRoundedRectangle(TrackBrush, null, trackRect, barHeight / 2, barHeight / 2);

            var valueWidthPx = Math.Max(barHeight, barArea * item.Value / max);
            var fill = item.Fill ?? new SolidColorBrush(Color.FromRgb(24, 138, 141));
            dc.DrawRoundedRectangle(fill, null, new Rect(barLeft, centerY - barHeight / 2, valueWidthPx, barHeight), barHeight / 2, barHeight / 2);

            var value = MakeText(item.ValueText, 12, TextBrush, dpi, FontWeights.SemiBold);
            dc.DrawText(value, new Point(barRight + 8, centerY - value.Height / 2));
        }
    }

    private static FormattedText MakeText(string text, double size, Brush brush, double dpi, FontWeight? weight = null)
        => new(text, CultureInfo.GetCultureInfo("ru-RU"), FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight ?? FontWeights.Normal, FontStretches.Normal),
            size, brush, dpi);

    private static Brush Freeze(Brush brush)
    {
        if (brush.CanFreeze) brush.Freeze();
        return brush;
    }
}

public sealed class ChartItem
{
    public string Label { get; set; } = string.Empty;
    public double Value { get; set; }
    public string ValueText { get; set; } = string.Empty;
    public Brush? Fill { get; set; }
    public bool IsHighlighted { get; set; }
}
