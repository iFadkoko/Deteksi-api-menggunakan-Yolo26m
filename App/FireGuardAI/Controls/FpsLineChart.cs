using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace FireGuardAI.Controls;

/// <summary>
/// Lightweight, pixel-snapped real-time 3-zone FPS line chart rendered via OnRender.
/// Strictly enforces FigCraft v2 threshold bands:
///   &lt; 5 FPS  : Critical (#EF4444)
///   5 - 30   : Caution  (#EAB308)
///   &gt;= 30    : Nominal  (#22C55E)
/// </summary>
public sealed class FpsLineChart : FrameworkElement
{
    private const double CritThreshold = 5.0;
    private const double OkThreshold = 30.0;

    private static readonly Typeface MonoTypeface = new(
        new FontFamily("Cascadia Mono, Consolas, Courier New"),
        FontStyles.Normal,
        FontWeights.Medium,
        FontStretches.Normal);

    private static readonly Typeface MonoBoldTypeface = new(
        new FontFamily("Cascadia Mono, Consolas, Courier New"),
        FontStyles.Normal,
        FontWeights.SemiBold,
        FontStretches.Normal);

    private static readonly Brush PlotBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x09, 0x09, 0x0B)));
    private static readonly Brush TagBackdropBrush = Freeze(new SolidColorBrush(Color.FromArgb(0xDC, 0x09, 0x09, 0x0B)));
    private static readonly Brush CritBandBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x16, 0xEF, 0x44, 0x44)));
    private static readonly Brush WarnBandBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x14, 0xEA, 0xB3, 0x08)));
    private static readonly Brush OkBandBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x12, 0x22, 0xC5, 0x5E)));

    private static readonly Brush CritColorBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44)));
    private static readonly Brush WarnColorBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xEA, 0xB3, 0x08)));
    private static readonly Brush OkColorBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E)));

    private static readonly Brush MutedTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x82, 0x82, 0x8C)));
    private static readonly Brush PrimaryTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF5)));

    private static readonly Pen BorderPen = FreezePen(new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x28)), 1.0);
    private static readonly Pen SubtleGridPen = FreezePen(new SolidColorBrush(Color.FromArgb(0x24, 0x52, 0x52, 0x5C)), 1.0);
    private static readonly Pen CritDashPen = FreezeDashedPen(Color.FromRgb(0xEF, 0x44, 0x44), 1.0, [4.0, 3.0]);
    private static readonly Pen OkDashPen = FreezeDashedPen(Color.FromRgb(0x22, 0xC5, 0x5E), 1.0, [4.0, 3.0]);

    private static readonly Pen CritLinePen = FreezeLinePen(Color.FromRgb(0xEF, 0x44, 0x44), 2.0);
    private static readonly Pen WarnLinePen = FreezeLinePen(Color.FromRgb(0xEA, 0xB3, 0x08), 2.0);
    private static readonly Pen OkLinePen = FreezeLinePen(Color.FromRgb(0x22, 0xC5, 0x5E), 2.0);

    private INotifyCollectionChanged? _subscribedCollection;

    public static readonly DependencyProperty FpsSamplesProperty =
        DependencyProperty.Register(
            nameof(FpsSamples),
            typeof(IEnumerable<double>),
            typeof(FpsLineChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnFpsSamplesChanged));

    public static readonly DependencyProperty CompactModeProperty =
        DependencyProperty.Register(
            nameof(CompactMode),
            typeof(bool),
            typeof(FpsLineChart),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaxDisplayFpsProperty =
        DependencyProperty.Register(
            nameof(MaxDisplayFps),
            typeof(double),
            typeof(FpsLineChart),
            new FrameworkPropertyMetadata(60.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty WindowSecondsProperty =
        DependencyProperty.Register(
            nameof(WindowSeconds),
            typeof(int),
            typeof(FpsLineChart),
            new FrameworkPropertyMetadata(60, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable<double>? FpsSamples
    {
        get => (IEnumerable<double>?)GetValue(FpsSamplesProperty);
        set => SetValue(FpsSamplesProperty, value);
    }

    public bool CompactMode
    {
        get => (bool)GetValue(CompactModeProperty);
        set => SetValue(CompactModeProperty, value);
    }

    public double MaxDisplayFps
    {
        get => (double)GetValue(MaxDisplayFpsProperty);
        set => SetValue(MaxDisplayFpsProperty, value);
    }

    public int WindowSeconds
    {
        get => (int)GetValue(WindowSecondsProperty);
        set => SetValue(WindowSecondsProperty, value);
    }

    public FpsLineChart()
    {
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        ClipToBounds = true;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachCollection(FpsSamples as INotifyCollectionChanged);
        InvalidateVisual();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        DetachCollection();
    }

    private static void OnFpsSamplesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FpsLineChart chart) return;
        chart.DetachCollection();
        if (e.NewValue is INotifyCollectionChanged notify)
        {
            chart.AttachCollection(notify);
        }
        chart.InvalidateVisual();
    }

    private void AttachCollection(INotifyCollectionChanged? collection)
    {
        if (ReferenceEquals(_subscribedCollection, collection)) return;
        DetachCollection();
        if (collection != null)
        {
            collection.CollectionChanged += OnSamplesCollectionChanged;
            _subscribedCollection = collection;
        }
    }

    private void DetachCollection()
    {
        if (_subscribedCollection != null)
        {
            _subscribedCollection.CollectionChanged -= OnSamplesCollectionChanged;
            _subscribedCollection = null;
        }
    }

    private void OnSamplesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (Dispatcher.CheckAccess())
        {
            InvalidateVisual();
        }
        else
        {
            Dispatcher.BeginInvoke(InvalidateVisual);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 48 || height < 44) return;

        bool compact = CompactMode;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // Snapshot samples safely without mutating caller collection.
        var samples = ExtractSamples(FpsSamples);
        double maxSample = 0.0;
        for (int i = 0; i < samples.Count; i++)
        {
            if (samples[i] > maxSample) maxSample = samples[i];
        }

        double baseMax = Math.Max(60.0, MaxDisplayFps);
        double paddedMax = maxSample > baseMax * 0.90
            ? Math.Ceiling((maxSample * 1.15) / 15.0) * 15.0
            : Math.Ceiling(maxSample / 15.0) * 15.0;
        double effectiveMax = Math.Max(baseMax, paddedMax);

        double leftPad = compact ? 26.0 : 32.0;
        double topPad = compact ? 4.0 : 6.0;
        double rightPad = 2.0;
        double bottomPad = compact ? 6.0 : 20.0;

        double plotWidth = width - leftPad - rightPad;
        double plotHeight = height - topPad - bottomPad;
        if (plotWidth < 24 || plotHeight < 24) return;

        var plotRect = new Rect(
            Math.Floor(leftPad),
            Math.Floor(topPad),
            Math.Floor(plotWidth),
            Math.Floor(plotHeight));

        // Reserve a clean right-side gutter inside the plot for zone tags so the trace & live dot never collide with labels.
        double labelGutter = compact ? 36.0 : 78.0;
        double drawLeft = plotRect.Left + 3.0;
        double drawRight = plotRect.Width > labelGutter + 40.0
            ? plotRect.Right - labelGutter
            : plotRect.Right - 4.0;
        double drawSpan = Math.Max(1.0, drawRight - drawLeft);

        double FpsToY(double fps)
        {
            double clamped = Math.Clamp(fps, 0.0, effectiveMax);
            return plotRect.Bottom - (clamped / effectiveMax) * plotRect.Height;
        }

        double yOk = FpsToY(OkThreshold);
        double yCrit = FpsToY(CritThreshold);
        double yMid15 = FpsToY(15.0);

        // 1. Plot background & 3 horizontal threshold tint bands (clipped to plotRect).
        dc.PushClip(new RectangleGeometry(plotRect));

        dc.DrawRectangle(PlotBgBrush, null, plotRect);

        // >= 30 FPS green band
        if (yOk > plotRect.Top)
        {
            dc.DrawRectangle(OkBandBrush, null, new Rect(plotRect.Left, plotRect.Top, plotRect.Width, yOk - plotRect.Top));
        }

        // 5..30 FPS yellow band
        if (yCrit > yOk)
        {
            dc.DrawRectangle(WarnBandBrush, null, new Rect(plotRect.Left, yOk, plotRect.Width, yCrit - yOk));
        }

        // 0..5 FPS red band
        if (plotRect.Bottom > yCrit)
        {
            dc.DrawRectangle(CritBandBrush, null, new Rect(plotRect.Left, yCrit, plotRect.Width, plotRect.Bottom - yCrit));
        }

        // 2. Subtle vertical & horizontal structural hairlines.
        if (!compact)
        {
            for (int q = 1; q <= 3; q++)
            {
                double vx = Math.Floor(drawLeft + drawSpan * (q / 4.0)) + 0.5;
                dc.DrawLine(SubtleGridPen, new Point(vx, plotRect.Top), new Point(vx, plotRect.Bottom));
            }

            if (yCrit - yOk >= 24.0)
            {
                double y15Snap = Math.Floor(yMid15) + 0.5;
                dc.DrawLine(SubtleGridPen, new Point(plotRect.Left, y15Snap), new Point(plotRect.Right, y15Snap));
            }
        }

        // 3. Dashed threshold guide lines at 30 FPS (Green) and 5 FPS (Red).
        double yOkSnap = Math.Floor(yOk) + 0.5;
        double yCritSnap = Math.Floor(yCrit) + 0.5;
        dc.DrawLine(OkDashPen, new Point(plotRect.Left, yOkSnap), new Point(plotRect.Right, yOkSnap));
        dc.DrawLine(CritDashPen, new Point(plotRect.Left, yCritSnap), new Point(plotRect.Right, yCritSnap));

        // 4. Threshold-interpolated multi-segment FPS polyline + crisp 5x5 live dot (inset left of zone tags).
        if (samples.Count > 0)
        {
            if (samples.Count == 1)
            {
                double f0 = samples[0];
                double y0 = FpsToY(f0);
                var pen = GetZonePen(f0);
                dc.DrawLine(pen, new Point(drawLeft, y0), new Point(drawRight, y0));
                DrawLiveDot(dc, drawRight, y0, f0);
            }
            else
            {
                int n = samples.Count;
                for (int i = 0; i < n - 1; i++)
                {
                    double x0 = drawLeft + (i / (double)(n - 1)) * drawSpan;
                    double x1 = drawLeft + ((i + 1) / (double)(n - 1)) * drawSpan;
                    double f0 = samples[i];
                    double f1 = samples[i + 1];

                    DrawThresholdSplitSegment(dc, x0, f0, x1, f1, FpsToY);
                }

                double fLast = samples[n - 1];
                DrawLiveDot(dc, drawRight, FpsToY(fLast), fLast);
            }
        }
        else
        {
            var emptyText = CreateText("AWAITING FPS TELEMETRY", 9.5, MutedTextBrush, dpi, bold: false);
            dc.DrawText(
                emptyText,
                new Point(
                    drawLeft + (drawSpan - emptyText.Width) / 2.0,
                    plotRect.Top + (plotRect.Height - emptyText.Height) / 2.0));
        }

        // 5. Right-side zone tags with opaque 0px micro-backdrop & strict vertical padding (zero border or trace overlap).
        DrawZoneTag(
            dc,
            compact ? ">=30" : "OK >=30 FPS",
            OkColorBrush,
            plotRect.Right - 6.0,
            plotRect.Top,
            yOk,
            preferTop: true,
            dpi);

        DrawZoneTag(
            dc,
            compact ? "5-30" : "WARN 5-30",
            WarnColorBrush,
            plotRect.Right - 6.0,
            yOk,
            yCrit,
            preferTop: true,
            dpi);

        DrawCritZoneTag(
            dc,
            compact ? "<5" : "CRIT <5",
            CritColorBrush,
            plotRect.Right - 6.0,
            yCrit,
            plotRect.Bottom,
            dpi);

        dc.Pop(); // End plotRect clip.

        // 6. Sharp 1px plot border (0px corners, half-pixel snapped).
        var borderRect = new Rect(
            plotRect.Left + 0.5,
            plotRect.Top + 0.5,
            Math.Max(0, plotRect.Width - 1.0),
            Math.Max(0, plotRect.Height - 1.0));
        dc.DrawRectangle(null, BorderPen, borderRect);

        // 7. Left Y-axis tabular monospace labels (with vertical collision guard).
        DrawYAxisLabels(dc, plotRect, effectiveMax, yOk, yMid15, yCrit, compact, dpi);

        // 8. Bottom X-axis labels in full mode (aligned to trace span).
        if (!compact)
        {
            DrawXAxisLabels(dc, plotRect, drawLeft, drawRight, Math.Max(10, WindowSeconds), dpi);
        }
    }

    private static List<double> ExtractSamples(IEnumerable<double>? source)
    {
        var list = new List<double>(64);
        if (source == null) return list;

        try
        {
            foreach (double v in source)
            {
                if (double.IsNaN(v) || double.IsInfinity(v)) continue;
                list.Add(Math.Max(0.0, v));
            }
        }
        catch
        {
            // Ignore transient enumeration races during rapid collection updates.
        }
        return list;
    }

    private static void DrawThresholdSplitSegment(
        DrawingContext dc,
        double x0,
        double f0,
        double x1,
        double f1,
        Func<double, double> fpsToY)
    {
        // Collect exact crossing parameters t in (0, 1) for 5.0 and 30.0 FPS.
        Span<double> splits = stackalloc double[4];
        int count = 0;
        splits[count++] = 0.0;

        double df = f1 - f0;
        if (Math.Abs(df) > 1e-6)
        {
            double tCrit = (CritThreshold - f0) / df;
            if (tCrit > 0.0 && tCrit < 1.0) splits[count++] = tCrit;

            double tOk = (OkThreshold - f0) / df;
            if (tOk > 0.0 && tOk < 1.0) splits[count++] = tOk;
        }

        splits[count++] = 1.0;

        // Sort small span (at most 4 elements).
        for (int i = 1; i < count; i++)
        {
            double key = splits[i];
            int j = i - 1;
            while (j >= 0 && splits[j] > key)
            {
                splits[j + 1] = splits[j];
                j--;
            }
            splits[j + 1] = key;
        }

        for (int i = 0; i < count - 1; i++)
        {
            double ta = splits[i];
            double tb = splits[i + 1];
            if (tb - ta <= 1e-6) continue;

            double xa = x0 + (x1 - x0) * ta;
            double xb = x0 + (x1 - x0) * tb;
            double fa = f0 + df * ta;
            double fb = f0 + df * tb;
            double fMid = 0.5 * (fa + fb);

            dc.DrawLine(GetZonePen(fMid), new Point(xa, fpsToY(fa)), new Point(xb, fpsToY(fb)));
        }
    }

    private static void DrawLiveDot(DrawingContext dc, double x, double y, double fps)
    {
        var brush = GetZoneBrush(fps);
        var rect = new Rect(Math.Round(x - 2.5), Math.Round(y - 2.5), 5.0, 5.0);
        dc.DrawRectangle(brush, null, rect);
    }

    private static void DrawZoneTag(
        DrawingContext dc,
        string label,
        Brush brush,
        double rightX,
        double bandTop,
        double bandBottom,
        bool preferTop,
        double dpi)
    {
        double bandH = bandBottom - bandTop;
        var ft = CreateText(label, 9.0, brush, dpi, bold: true);
        if (bandH < ft.Height + 4.0) return;

        double y = preferTop
            ? bandTop + 4.0
            : bandTop + (bandH - ft.Height) / 2.0;

        if (y + ft.Height > bandBottom - 2.0)
        {
            y = bandBottom - ft.Height - 2.0;
        }

        double x = Math.Round(rightX - ft.Width);
        double ry = Math.Round(y);
        dc.DrawRectangle(TagBackdropBrush, null, new Rect(x - 3.0, ry - 1.0, ft.Width + 6.0, ft.Height + 2.0));
        dc.DrawText(ft, new Point(x, ry));
    }

    private static void DrawCritZoneTag(
        DrawingContext dc,
        string label,
        Brush brush,
        double rightX,
        double bandTop,
        double bandBottom,
        double dpi)
    {
        var ft = CreateText(label, 9.0, brush, dpi, bold: true);
        double bandH = bandBottom - bandTop;
        double y = bandH >= ft.Height + 4.0
            ? bandTop + (bandH - ft.Height) / 2.0
            : bandBottom - ft.Height - 2.0;

        double x = Math.Round(rightX - ft.Width);
        double ry = Math.Round(y);
        dc.DrawRectangle(TagBackdropBrush, null, new Rect(x - 3.0, ry - 1.0, ft.Width + 6.0, ft.Height + 2.0));
        dc.DrawText(ft, new Point(x, ry));
    }

    private static void DrawYAxisLabels(
        DrawingContext dc,
        Rect plotRect,
        double effectiveMax,
        double yOk,
        double yMid15,
        double yCrit,
        bool compact,
        double dpi)
    {
        double rightEdge = plotRect.Left - 5.0;
        double fontSize = compact ? 9.0 : 9.5;

        // Bottom "0" label anchored cleanly to bottom edge.
        var ft0 = CreateText("0", fontSize, MutedTextBrush, dpi, bold: false);
        double y0 = Math.Round(plotRect.Bottom - ft0.Height + 1.0);
        dc.DrawText(ft0, new Point(rightEdge - ft0.Width, y0));

        // "5" label in red, guarded so it never overlaps "0".
        var ft5 = CreateText("5", fontSize, CritColorBrush, dpi, bold: true);
        double y5Ideal = yCrit - ft5.Height / 2.0;
        double y5 = Math.Round(Math.Min(y5Ideal, y0 - ft5.Height - 1.0));
        dc.DrawText(ft5, new Point(rightEdge - ft5.Width, y5));

        // Top max label (e.g. "60", "75", "90").
        string maxLabel = ((int)Math.Round(effectiveMax)).ToString(CultureInfo.InvariantCulture);
        var ftMax = CreateText(maxLabel, fontSize, MutedTextBrush, dpi, bold: false);
        double yMax = Math.Round(plotRect.Top - 1.0);
        dc.DrawText(ftMax, new Point(rightEdge - ftMax.Width, yMax));

        // "30" label in green, guarded against top max & bottom "5".
        var ft30 = CreateText("30", fontSize, OkColorBrush, dpi, bold: true);
        double y30 = Math.Round(Math.Clamp(yOk - ft30.Height / 2.0, yMax + ftMax.Height + 1.0, y5 - ft30.Height - 1.0));
        dc.DrawText(ft30, new Point(rightEdge - ft30.Width, y30));

        // Optional "15" label in full mode if vertical spacing allows.
        if (!compact)
        {
            var ft15 = CreateText("15", fontSize, MutedTextBrush, dpi, bold: false);
            double y15 = Math.Round(yMid15 - ft15.Height / 2.0);
            if (y15 > y30 + ft30.Height + 2.0 && y15 + ft15.Height < y5 - 2.0)
            {
                dc.DrawText(ft15, new Point(rightEdge - ft15.Width, y15));
            }
        }
    }

    private static void DrawXAxisLabels(DrawingContext dc, Rect plotRect, double drawLeft, double drawRight, int windowSeconds, double dpi)
    {
        double y = Math.Round(plotRect.Bottom + 4.0);
        double span = Math.Max(1.0, drawRight - drawLeft);
        int q1 = (int)Math.Round(windowSeconds * 0.75);
        int q2 = (int)Math.Round(windowSeconds * 0.50);
        int q3 = (int)Math.Round(windowSeconds * 0.25);

        var tStart = CreateText($"-{windowSeconds}s", 9.5, MutedTextBrush, dpi, bold: false);
        dc.DrawText(tStart, new Point(plotRect.Left, y));

        var tQ1 = CreateText($"-{q1}s", 9.5, MutedTextBrush, dpi, bold: false);
        dc.DrawText(tQ1, new Point(drawLeft + span * 0.25 - tQ1.Width / 2.0, y));

        var tQ2 = CreateText($"-{q2}s", 9.5, MutedTextBrush, dpi, bold: false);
        dc.DrawText(tQ2, new Point(drawLeft + span * 0.50 - tQ2.Width / 2.0, y));

        var tQ3 = CreateText($"-{q3}s", 9.5, MutedTextBrush, dpi, bold: false);
        dc.DrawText(tQ3, new Point(drawLeft + span * 0.75 - tQ3.Width / 2.0, y));

        var tNow = CreateText("NOW", 9.5, PrimaryTextBrush, dpi, bold: true);
        dc.DrawText(tNow, new Point(Math.Min(plotRect.Right - tNow.Width, drawRight - tNow.Width / 2.0), y));
    }

    private static FormattedText CreateText(string text, double size, Brush brush, double dpi, bool bold)
    {
        return new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            bold ? MonoBoldTypeface : MonoTypeface,
            size,
            brush,
            dpi);
    }

    private static Pen GetZonePen(double fps)
    {
        if (fps < CritThreshold) return CritLinePen;
        if (fps < OkThreshold) return WarnLinePen;
        return OkLinePen;
    }

    private static Brush GetZoneBrush(double fps)
    {
        if (fps < CritThreshold) return CritColorBrush;
        if (fps < OkThreshold) return WarnColorBrush;
        return OkColorBrush;
    }

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static Pen FreezePen(SolidColorBrush brush, double thickness)
    {
        brush.Freeze();
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    private static Pen FreezeDashedPen(Color color, double thickness, double[] dashes)
    {
        var brush = Freeze(new SolidColorBrush(color));
        var pen = new Pen(brush, thickness)
        {
            DashStyle = new DashStyle(dashes, 0)
        };
        pen.Freeze();
        return pen;
    }

    private static Pen FreezeLinePen(Color color, double thickness)
    {
        var brush = Freeze(new SolidColorBrush(color));
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Flat,
            EndLineCap = PenLineCap.Flat,
            LineJoin = PenLineJoin.Miter
        };
        pen.Freeze();
        return pen;
    }
}
