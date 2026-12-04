using System.Globalization;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

public sealed class TableOptions
{
    public int Rows { get; set; } = 60;
    public bool Striped { get; set; } = true;
    public bool Landscape { get; set; }
}

public static class TableSample
{
    private static readonly CultureInfo Gb = CultureInfo.GetCultureInfo("en-GB"); // £ and 1,234.50, whatever the visitor's browser uses

    private static readonly string[] Regions = { "North", "South", "East", "West", "Central" };
    private static readonly string[] Products = { "Widgets", "Gadgets", "Sprockets", "Gizmos", "Doohickeys", "Thingamajigs" };

    public static byte[] Build(TableOptions o)
    {
        var random = new Random(42);
        var rows = Enumerable.Range(1, o.Rows).Select(i => (
            Id: i,
            Region: Regions[random.Next(Regions.Length)],
            Product: Products[random.Next(Products.Length)],
            Units: random.Next(5, 900),
            Price: Math.Round((decimal)(random.NextDouble() * 90 + 5), 2))).ToList();

        return Document.Create(doc => doc
            .Title("Sales report")
            .Page(page =>
            {
                page.Size(o.Landscape ? PageSize.A4.Landscape() : PageSize.A4).Margin(15, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(9));

                page.Header().PaddingBottom(10).Row(row =>
                {
                    row.RelativeItem().Text("Quarterly sales").FontSize(18).Bold();
                    row.AutoItem().AlignBottom().Text($"{o.Rows} orders").FontColor("#666666");
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(c => c
                        .ConstantColumn(40)
                        .RelativeColumn(2)
                        .RelativeColumn(3)
                        .RelativeColumn(2)
                        .RelativeColumn(2)
                        .RelativeColumn(2));

                    // The header row repeats at the top of every page the table runs onto.
                    table.Header(h =>
                    {
                        foreach (var (title, right) in new[] { ("#", false), ("Region", false), ("Product", false), ("Units", true), ("Price", true), ("Total", true) })
                        {
                            var cell = h.Cell().Background("#1F4E79").Padding(5);
                            var text = cell.Text(title).Bold().FontColor("#FFFFFF");
                            if (right)
                            {
                                text.AlignRight();
                            }
                        }
                    });

                    foreach (var r in rows)
                    {
                        var shade = o.Striped && r.Id % 2 == 0 ? "#F2F5F9" : "#FFFFFF";
                        IContainer Cell() => table.Cell().Background(shade).BorderBottom(0.5, "#DDDDDD").PaddingVertical(4).PaddingHorizontal(5);
                        Cell().Text(r.Id.ToString()).FontColor("#888888");
                        Cell().Text(r.Region);
                        Cell().Text(r.Product);
                        Cell().Text(r.Units.ToString("N0", Gb)).AlignRight();
                        Cell().Text(r.Price.ToString("C", Gb)).AlignRight();
                        Cell().Text((r.Units * r.Price).ToString("C", Gb)).AlignRight();
                    }

                    table.Cell(columnSpan: 5).PaddingVertical(6).Text("Total").Bold().AlignRight();
                    table.Cell().PaddingVertical(6).Text(rows.Sum(r => r.Units * r.Price).ToString("C", Gb)).Bold().AlignRight();
                });

                page.Footer().AlignRight().Text(t =>
                {
                    t.DefaultStyle(s => s.FontColor("#888888").FontSize(8));
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            }))
            .GeneratePdf();
    }
}
