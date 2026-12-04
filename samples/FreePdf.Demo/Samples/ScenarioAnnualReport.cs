using System.Globalization;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

// An annual report: a full-colour cover page, then KPI tiles, a bar-and-line chart and a doughnut drawn on canvases,
// two-column text and a financial table with subtotals. Two Page() sections give the cover its own
// margins and colour. The company and figures are made up.
public static class ScenarioAnnualReport
{
    private static readonly CultureInfo Gb = CultureInfo.GetCultureInfo("en-GB");

    public static byte[] Build(ScenarioOptions o)
    {
        var quarters = new[] { ("Q1", 18.4), ("Q2", 21.9), ("Q3", 24.6), ("Q4", 29.3) };
        var segments = new[]
        {
            ("Consumer", 31.2, 26.4), ("Enterprise", 41.7, 33.9), ("Public sector", 12.6, 11.8), ("Licensing", 8.7, 6.1),
            ("Services", 9.9, 8.8), ("Hardware", 4.3, 5.2), ("Education", 2.8, 2.1), ("Healthcare", 3.6, 2.4),
        }.Take(3 + o.Size).ToArray();

        return Document.Create(doc => doc
            .Title("Annual Report 2026").Author("Contoso Group plc")
            // The cover: no margins, a solid page colour.
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(0).PageColor(o.Accent);
                page.Content().PaddingHorizontal(22, Unit.Millimetre).PaddingTop(80, Unit.Millimetre).Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Width(48).Image(o.Logo);
                    col.Item().PaddingTop(20).Text("Contoso Group plc").FontSize(16).FontColor("#FFFFFF");
                    col.Item().Text("Annual Report 2026").FontSize(40).Bold().FontColor("#FFFFFF");
                    col.Item().Width(80).LineHorizontal(3).LineColor("#FFFFFF");
                    col.Item().PaddingTop(10).Text("Growing responsibly in every market we serve").FontSize(14).Italic().FontColor("#DCE6F2");
                });
                page.Footer().PaddingHorizontal(22, Unit.Millimetre).PaddingBottom(15, Unit.Millimetre)
                    .Text("contoso-group.example/investors · A fictional company for the FreePdf demo").FontSize(9).FontColor("#DCE6F2");
            })
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(18, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(9.5).LineHeight(1.4));
                page.Header().BorderBottom(1, o.Accent).PaddingBottom(4).Row(row =>
                {
                    row.RelativeItem().Text("Contoso Group plc · Annual Report 2026").FontColor("#6B7280").FontSize(8);
                    row.AutoItem().Text(t => { t.DefaultStyle(s => s.FontSize(8).FontColor("#6B7280")); t.CurrentPageNumber(); });
                });

                page.Content().PaddingTop(12).Column(col =>
                {
                    col.Spacing(16);
                    col.Item().Text("2026 at a glance").FontSize(22).Bold().FontColor(o.Accent);

                    // KPI tiles.
                    col.Item().Row(row =>
                    {
                        row.Spacing(10);
                        foreach (var (label, value, change, up) in new[]
                        {
                            ("Revenue", "£94.2m", "+18%", true), ("Operating profit", "£15.7m", "+24%", true),
                            ("Customers", "12,480", "+9%", true), ("Carbon intensity", "41 t/£m", "−12%", true),
                        })
                        {
                            row.RelativeItem().Background("#F3F4F6").BorderTop(3, o.Accent).Padding(10).Column(c =>
                            {
                                c.Item().Text(label).FontSize(8).FontColor("#6B7280");
                                c.Item().Text(value).FontSize(17).Bold();
                                c.Item().Text($"{change} on 2025").FontSize(8).FontColor(up ? "#15803D" : "#B91C1C");
                            });
                        }
                    });

                    // Charts drawn on canvases: rounded bars with a margin line, and a doughnut of the segments.
                    col.Item().Row(row =>
                    {
                        row.Spacing(10);
                        row.RelativeItem(3).Border(0.75, "#E5E7EB").Padding(12).Column(chart =>
                        {
                            chart.Item().PaddingBottom(6).Text("Quarterly revenue (£m) and operating margin").Bold();
                            chart.Item().Canvas(140, c =>
                            {
                                const double bottom = 16, top = 14;
                                var plot = c.Height - top - bottom;
                                var slot = c.Width / quarters.Length;
                                var margins = new[] { 14.0, 15.5, 16.8, 19.2 };
                                var linePoints = new List<(double X, double Y)>();
                                for (var i = 0; i < quarters.Length; i++)
                                {
                                    var (label, value) = quarters[i];
                                    var h = plot * value / 30;
                                    var x = slot * i + slot * 0.2;
                                    // A bar with only its top corners rounded: a path of lines and arcs.
                                    double w = slot * 0.6, r = 4, baseY = c.Height - bottom, topY = baseY - h;
                                    c.Path(p => p.MoveTo(x, baseY).LineTo(x, topY + r)
                                        .ArcTo(x + r, topY + r, r, 270, 90).LineTo(x + w - r, topY)
                                        .ArcTo(x + w - r, topY + r, r, 0, 90).LineTo(x + w, baseY).Close()).Fill(o.Accent);
                                    c.Text(x + slot * 0.3, c.Height - bottom - h - 2, value.ToString("0.0", Gb), TextAnchor.BottomCenter).FontSize(8).Bold();
                                    c.Text(x + slot * 0.3, c.Height - bottom + 3, label, TextAnchor.TopCenter).FontSize(8).FontColor("#6B7280");
                                    linePoints.Add((x + slot * 0.3, top + plot * (1 - margins[i] / 25)));
                                }

                                c.Line(0, c.Height - bottom, c.Width, c.Height - bottom).Stroke("#9CA3AF", 0.75);
                                c.Polyline(linePoints).Stroke("#F59E0B", 2).Join(LineJoin.Round);
                                foreach (var (x, y) in linePoints)
                                {
                                    c.Circle(x, y, 3).Fill("#FFFFFF").Stroke("#F59E0B", 1.5);
                                }

                                c.Line(0, 4, 14, 4).Stroke("#F59E0B", 2);
                                c.Text(18, 4, "Operating margin, 14% to 19%", TextAnchor.MiddleLeft).FontSize(7).FontColor("#B45309");
                            });
                        });
                        row.RelativeItem(2).Border(0.75, "#E5E7EB").Padding(12).Column(chart =>
                        {
                            chart.Item().PaddingBottom(6).Text("Revenue by segment").Bold();
                            chart.Item().Canvas(140, c =>
                            {
                                var colors = new[] { o.Accent, "#3B82F6", "#93C5FD", "#F59E0B", "#10B981", "#A78BFA", "#F472B6", "#94A3B8" };
                                var total = segments.Sum(s => s.Item2);
                                double cx = c.Width / 2, cy = c.Height / 2, angle = 0;
                                for (var i = 0; i < segments.Length; i++)
                                {
                                    var sweep = 360 * segments[i].Item2 / total;
                                    c.RingSegment(cx, cy, 64, 38, angle, sweep).Fill(colors[i % colors.Length]).Stroke("#FFFFFF", 1.5);
                                    angle += sweep;
                                }

                                c.Text(cx, cy - 6, $"£{total.ToString("0.0", Gb)}m", TextAnchor.Center).FontSize(12).Bold();
                                c.Text(cx, cy + 9, "revenue", TextAnchor.Center).FontSize(7).FontColor("#6B7280");
                            });
                        });
                    });

                    // Two columns of text.
                    col.Item().Row(row =>
                    {
                        row.Spacing(16);
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("Chair's statement").Bold().FontSize(12).FontColor(o.Accent);
                            c.Item().Text("2026 was our strongest year yet. Revenue grew in every quarter, led by enterprise contracts in the UK and Germany, and we opened two new offices. We invested more than ever in our people and in the products our customers rely on, and we did it while cutting the carbon intensity of our operations for the fifth year running.").Justify();
                        });
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("Outlook").Bold().FontSize(12).FontColor(o.Accent);
                            c.Item().Text("We enter 2027 with a record order book and a strong balance sheet. The board expects revenue growth in the mid-teens, with margins improving as recent investments mature. We will keep returning capital to shareholders while funding growth, and we propose a final dividend of 6.2p per share.").Justify();
                        });
                    });

                    // A financial table with subtotals.
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c => c.RelativeColumn(3).RelativeColumn().RelativeColumn().RelativeColumn());
                        table.Header(h =>
                        {
                            h.Cell().BorderBottom(1.5, o.Accent).PaddingVertical(4).Text("Revenue by segment (£m)").Bold();
                            h.Cell().BorderBottom(1.5, o.Accent).PaddingVertical(4).Text("2026").Bold().AlignRight();
                            h.Cell().BorderBottom(1.5, o.Accent).PaddingVertical(4).Text("2025").Bold().AlignRight();
                            h.Cell().BorderBottom(1.5, o.Accent).PaddingVertical(4).Text("Change").Bold().AlignRight();
                        });
                        foreach (var (name, now, before) in segments)
                        {
                            var change = (now - before) / before;
                            table.Cell().BorderBottom(0.5, "#E5E7EB").PaddingVertical(3).Text(name);
                            table.Cell().BorderBottom(0.5, "#E5E7EB").PaddingVertical(3).Text(now.ToString("0.0", Gb)).AlignRight();
                            table.Cell().BorderBottom(0.5, "#E5E7EB").PaddingVertical(3).Text(before.ToString("0.0", Gb)).FontColor("#6B7280").AlignRight();
                            table.Cell().BorderBottom(0.5, "#E5E7EB").PaddingVertical(3).Text(change.ToString("+0%;−0%", Gb)).FontColor(change >= 0 ? "#15803D" : "#B91C1C").AlignRight();
                        }

                        var total = segments.Sum(s => s.Item2);
                        var totalBefore = segments.Sum(s => s.Item3);
                        table.Cell().Background("#F3F4F6").PaddingVertical(4).PaddingLeft(2).Text("Total").Bold();
                        table.Cell().Background("#F3F4F6").PaddingVertical(4).Text(total.ToString("0.0", Gb)).Bold().AlignRight();
                        table.Cell().Background("#F3F4F6").PaddingVertical(4).Text(totalBefore.ToString("0.0", Gb)).Bold().AlignRight();
                        table.Cell().Background("#F3F4F6").PaddingVertical(4).Text(((total - totalBefore) / totalBefore).ToString("+0%;−0%", Gb)).Bold().AlignRight();
                    });
                });
            }))
            .GeneratePdf();
    }
}
