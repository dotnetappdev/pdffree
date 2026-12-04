using System.Globalization;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

public sealed class ShapesOptions
{
    public string Accent { get; set; } = "#1E88E5";
    public double Stroke { get; set; } = 2;
    public bool Dashed { get; set; }
    public bool Transparent { get; set; } = true;
}

// Every canvas shape on page 1, and charts drawn with them on page 2.
// Canvas coordinates are points from the top-left corner; angles are degrees clockwise from 12 o'clock.
public static class ShapesSample
{
    private static readonly string[] Palette = { "#1E88E5", "#43A047", "#FB8C00", "#8E24AA", "#E53935", "#00ACC1" };

    public static byte[] Build(ShapesOptions o)
    {
        var fill = o.Transparent ? o.Accent + "66" : o.Accent; // 8-digit hex adds transparency
        return Document.Create(doc => doc
            .Title("Shapes and charts")
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(15, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(9));
                page.Header().PaddingBottom(8).Text("Shapes and charts").FontSize(20).Bold().FontColor(o.Accent);
                page.Footer().AlignCenter().Text(t => { t.Span("Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages(); });

                page.Content().Column(col =>
                {
                    col.Spacing(10);
                    col.Item().Text("Shapes").FontSize(13).Bold();

                    // A grid of shapes: each cell is a small canvas with a caption.
                    var shapes = new (string Name, Action<CanvasDescriptor> Draw)[]
                    {
                        ("Line", c => Style(c.Line(10, c.Height - 10, c.Width - 10, 10).Cap(LineCap.Round), o, null)),
                        ("Rectangle", c => Style(c.Rectangle(10, 12, c.Width - 20, c.Height - 24), o, fill)),
                        ("Rounded rectangle", c => Style(c.Rectangle(10, 12, c.Width - 20, c.Height - 24, cornerRadius: 14), o, fill)),
                        ("Circle", c => Style(c.Circle(c.Width / 2, c.Height / 2, c.Height / 2 - 6), o, fill)),
                        ("Ellipse", c => Style(c.Ellipse(c.Width / 2, c.Height / 2, c.Width / 2 - 8, c.Height / 2 - 14), o, fill)),
                        ("Triangle", c => Style(c.RegularPolygon(c.Width / 2, c.Height / 2 + 6, c.Height / 2, 3), o, fill)),
                        ("Hexagon", c => Style(c.RegularPolygon(c.Width / 2, c.Height / 2, c.Height / 2 - 4, 6, rotation: 30), o, fill)),
                        ("Star", c => Style(c.Star(c.Width / 2, c.Height / 2 + 2, c.Height / 2, c.Height / 4.6, 5), o, fill).Join(LineJoin.Round)),
                        ("Polygon", c => Style(c.Polygon((10, 60), (40, 10), (80, 30), (c.Width - 10, 8), (c.Width - 30, 70), (50, 55)), o, fill)),
                        ("Polyline", c => Style(c.Polyline((8, 60), (30, 25), (55, 45), (80, 12), (105, 38), (c.Width - 8, 18)), o, null).Join(LineJoin.Round).Cap(LineCap.Round)),
                        ("Arc", c => Style(c.Arc(c.Width / 2, c.Height / 2 + 8, c.Height / 2, -120, 240), o, null).Cap(LineCap.Round)),
                        ("Pie slice", c => Style(c.Pie(c.Width / 2, c.Height / 2, c.Height / 2 - 4, 30, 270), o, fill)),
                        ("Ring segment", c => Style(c.RingSegment(c.Width / 2, c.Height / 2, c.Height / 2 - 4, c.Height / 4, 300, 240), o, fill)),
                        ("Bézier curve", c => Style(c.Path(p => p.MoveTo(8, c.Height - 10).CurveTo(c.Width * 0.3, -20, c.Width * 0.6, c.Height + 20, c.Width - 8, 10)), o, null)),
                        ("Path with arcs", c => Style(c.Path(p => p
                            .MoveTo(15, c.Height - 10).LineTo(15, 30)
                            .ArcTo(40, 30, 25, 270, 180).LineTo(c.Width - 15, 30 - 25 + 25)
                            .QuadraticCurveTo(c.Width - 15, c.Height - 10, c.Width / 2, c.Height - 10).Close()), o, fill)),
                        ("Even-odd hole", c =>
                        {
                            var cx = c.Width / 2;
                            var cy = c.Height / 2;
                            Style(c.Path(p => p
                                .MoveTo(cx - 40, cy - 30).LineTo(cx + 40, cy - 30).LineTo(cx + 40, cy + 30).LineTo(cx - 40, cy + 30).Close()
                                .ArcTo(cx, cy, 18, 0, 360).Close()), o, fill).EvenOdd();
                        }),
                    };

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols => cols.RelativeColumn().RelativeColumn().RelativeColumn().RelativeColumn());
                        foreach (var (name, draw) in shapes)
                        {
                            table.Cell().Padding(4).Border(0.5, "#E5E7EB").Padding(6).Column(cell =>
                            {
                                cell.Item().Canvas(80, draw);
                                cell.Item().PaddingTop(4).AlignCenter().Text(name).FontColor("#4B5563");
                            });
                        }
                    });

                    col.Item().PageBreak();
                    col.Item().Text("Charts drawn with shapes").FontSize(13).Bold();

                    col.Item().Row(row =>
                    {
                        row.Spacing(12);
                        row.RelativeItem().Border(0.5, "#E5E7EB").Padding(10).Column(c =>
                        {
                            c.Item().Text("Pie chart: sales by region").Bold();
                            c.Item().Canvas(170, canvas => PieChart(canvas, new[] { ("North", 34.0), ("South", 22.0), ("East", 18.0), ("West", 26.0) }, donut: false));
                        });
                        row.RelativeItem().Border(0.5, "#E5E7EB").Padding(10).Column(c =>
                        {
                            c.Item().Text("Doughnut chart: traffic sources").Bold();
                            c.Item().Canvas(170, canvas => PieChart(canvas, new[] { ("Search", 46.0), ("Direct", 21.0), ("Social", 17.0), ("Email", 9.0), ("Other", 7.0) }, donut: true));
                        });
                    });

                    col.Item().Border(0.5, "#E5E7EB").Padding(10).Column(c =>
                    {
                        c.Item().Text("Line and area chart: monthly visitors (thousands)").Bold();
                        c.Item().Canvas(190, canvas => LineChart(canvas, o.Accent,
                            new[] { 12.0, 15, 14, 19, 23, 22, 28, 31, 29, 35, 38, 44 },
                            new[] { 9.0, 10, 12, 12, 15, 17, 18, 21, 24, 23, 27, 30 }));
                    });

                    col.Item().Row(row =>
                    {
                        row.Spacing(12);
                        row.RelativeItem().Border(0.5, "#E5E7EB").Padding(10).Column(c =>
                        {
                            c.Item().Text("Gauge: customer satisfaction").Bold();
                            c.Item().Canvas(150, canvas => Gauge(canvas, 0.78, o.Accent));
                        });
                        row.RelativeItem().Border(0.5, "#E5E7EB").Padding(10).Column(c =>
                        {
                            c.Item().Text("Radar chart: product comparison").Bold();
                            c.Item().Canvas(150, canvas => Radar(canvas,
                                new[] { "Speed", "Price", "Quality", "Support", "Design", "Range" },
                                new[] { 0.9, 0.6, 0.8, 0.7, 0.95, 0.5 },
                                new[] { 0.6, 0.85, 0.65, 0.8, 0.55, 0.75 }));
                        });
                    });
                });
            }))
            .GeneratePdf();
    }

    private static ShapeDescriptor Style(ShapeDescriptor shape, ShapesOptions o, string? fill)
    {
        if (fill != null) shape.Fill(fill);
        shape.Stroke(o.Accent, o.Stroke);
        if (o.Dashed) shape.Dashed(6, 3);
        return shape;
    }

    // Slices from 12 o'clock, clockwise, with a legend on the right.
    private static void PieChart(CanvasDescriptor c, (string Label, double Value)[] data, bool donut)
    {
        var total = data.Sum(d => d.Value);
        var r = c.Height / 2 - 4;
        double cx = r + 4, cy = c.Height / 2, angle = 0;
        for (var i = 0; i < data.Length; i++)
        {
            var sweep = 360 * data[i].Value / total;
            var slice = donut ? c.RingSegment(cx, cy, r, r * 0.55, angle, sweep) : c.Pie(cx, cy, r, angle, sweep);
            slice.Fill(Palette[i % Palette.Length]).Stroke("#FFFFFF", 1.5);

            // The percentage in the middle of the slice.
            var mid = (angle + sweep / 2) * Math.PI / 180;
            var labelRadius = donut ? r * 0.78 : r * 0.62;
            c.Text(cx + labelRadius * Math.Sin(mid), cy - labelRadius * Math.Cos(mid), $"{data[i].Value / total:0%}", TextAnchor.Center)
                .FontSize(7.5).Bold().FontColor("#FFFFFF");
            angle += sweep;
        }

        if (donut)
        {
            c.Text(cx, cy - 7, "12.4k", TextAnchor.Center).FontSize(14).Bold();
            c.Text(cx, cy + 9, "visits", TextAnchor.Center).FontSize(7.5).FontColor("#6B7280");
        }

        for (var i = 0; i < data.Length; i++)
        {
            var y = 20 + i * 18;
            c.Rectangle(2 * r + 22, y - 5, 10, 10, 2).Fill(Palette[i % Palette.Length]);
            c.Text(2 * r + 38, y, data[i].Label, TextAnchor.MiddleLeft);
        }
    }

    // Axes, gridlines, a filled area under one series and a dashed second series with point markers.
    private static void LineChart(CanvasDescriptor c, string accent, double[] series, double[] previous)
    {
        const double left = 30, top = 10, bottom = 22;
        var right = c.Width - 70;
        var plotHeight = c.Height - top - bottom;
        var max = 50.0;
        double X(int i) => left + (right - left) * i / (series.Length - 1);
        double Y(double v) => top + plotHeight * (1 - v / max);

        for (var v = 0; v <= max; v += 10)
        {
            c.Line(left, Y(v), right, Y(v)).Stroke(v == 0 ? "#6B7280" : "#E5E7EB", v == 0 ? 1 : 0.5);
            c.Text(left - 4, Y(v), v.ToString(CultureInfo.InvariantCulture), TextAnchor.MiddleRight).FontSize(7).FontColor("#6B7280");
        }

        var months = CultureInfo.GetCultureInfo("en-GB").DateTimeFormat.AbbreviatedMonthNames;
        for (var i = 0; i < series.Length; i++)
        {
            c.Text(X(i), c.Height - bottom + 5, months[i], TextAnchor.TopCenter).FontSize(7).FontColor("#6B7280");
        }

        var points = series.Select((v, i) => (X(i), Y(v))).ToList();
        c.Polygon(points.Append((X(series.Length - 1), Y(0))).Append((X(0), Y(0)))).Fill(accent + "33");
        c.Polyline(previous.Select((v, i) => (X(i), Y(v)))).Stroke("#9CA3AF", 1.5).Dashed(4, 3);
        c.Polyline(points).Stroke(accent, 2.5).Join(LineJoin.Round).Cap(LineCap.Round);
        foreach (var (x, y) in points)
        {
            c.Circle(x, y, 3).Fill("#FFFFFF").Stroke(accent, 1.5);
        }

        c.Line(right + 12, 20, right + 28, 20).Stroke(accent, 2.5);
        c.Text(right + 32, 20, "2027", TextAnchor.MiddleLeft);
        c.Line(right + 12, 36, right + 28, 36).Stroke("#9CA3AF", 1.5).Dashed(4, 3);
        c.Text(right + 32, 36, "2026", TextAnchor.MiddleLeft);
    }

    // A 240° gauge with coloured bands, a needle and the value in the middle.
    private static void Gauge(CanvasDescriptor c, double value, string accent)
    {
        double cx = c.Width / 2, cy = c.Height * 0.62, r = c.Height * 0.52;
        c.Arc(cx, cy, r, -120, 240).Stroke("#E5E7EB", 16);
        c.Arc(cx, cy, r, -120, 240 * value).Stroke(accent, 16);
        for (var i = 0; i <= 10; i++)
        {
            var a = (-120 + 24 * i) * Math.PI / 180;
            c.Line(cx + (r - 14) * Math.Sin(a), cy - (r - 14) * Math.Cos(a), cx + (r - 20) * Math.Sin(a), cy - (r - 20) * Math.Cos(a)).Stroke("#9CA3AF", 1);
        }

        var needle = (-120 + 240 * value) * Math.PI / 180;
        c.Polygon(
            (cx + (r - 24) * Math.Sin(needle), cy - (r - 24) * Math.Cos(needle)),
            (cx + 5 * Math.Cos(needle), cy + 5 * Math.Sin(needle)),
            (cx - 5 * Math.Cos(needle), cy - 5 * Math.Sin(needle))).Fill("#111827");
        c.Circle(cx, cy, 6).Fill("#111827");
        c.Text(cx, cy + 14, $"{value:0%}", TextAnchor.TopCenter).FontSize(16).Bold();
    }

    // A radar (spider) chart: a hexagonal grid, spokes, and two translucent series.
    private static void Radar(CanvasDescriptor c, string[] axes, double[] a, double[] b)
    {
        double cx = c.Width / 2, cy = c.Height / 2 + 2, r = c.Height / 2 - 14;
        (double, double) At(int i, double f) { var t = 2 * Math.PI * i / axes.Length; return (cx + r * f * Math.Sin(t), cy - r * f * Math.Cos(t)); }

        foreach (var ring in new[] { 0.25, 0.5, 0.75, 1.0 })
        {
            c.RegularPolygon(cx, cy, r * ring, axes.Length).Stroke("#E5E7EB", 0.75);
        }

        for (var i = 0; i < axes.Length; i++)
        {
            var (x, y) = At(i, 1);
            c.Line(cx, cy, x, y).Stroke("#E5E7EB", 0.75);
            var (lx, ly) = At(i, 1.13);
            c.Text(lx, ly, axes[i], TextAnchor.Center).FontSize(7).FontColor("#4B5563");
        }

        c.Polygon(a.Select((v, i) => At(i, v))).Fill(Palette[0] + "55").Stroke(Palette[0], 1.5);
        c.Polygon(b.Select((v, i) => At(i, v))).Fill(Palette[2] + "55").Stroke(Palette[2], 1.5);
    }
}
