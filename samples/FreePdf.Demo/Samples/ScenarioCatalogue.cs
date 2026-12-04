using System.Globalization;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

// A product catalogue: a grid of cards, three per row, that flows onto as many pages as it needs.
// Each card has a photo, a price, a Code 128 SKU and a QR code linking to the product page.
public static class ScenarioCatalogue
{
    private static readonly CultureInfo Gb = CultureInfo.GetCultureInfo("en-GB");
    private static readonly string[] Names = { "Aurora", "Nimbus", "Halo", "Lumen", "Beacon", "Ember", "Vega", "Orbit", "Prism" };
    private static readonly string[] Kinds = { "Desk Lamp", "Floor Lamp", "Pendant", "Wall Light", "Reading Lamp" };

    public static byte[] Build(ScenarioOptions o)
    {
        var random = new Random(11);
        var products = Enumerable.Range(0, 6 * o.Size).Select(i => (
            Name: $"{Names[i % Names.Length]} {Kinds[(i / Names.Length + i) % Kinds.Length]}",
            Sku: $"LMP-{2040 + i * 7:0000}",
            Price: 39m + random.Next(0, 26) * 10m,
            IsNew: random.Next(4) == 0,
            InStock: random.Next(6) != 0)).ToList();

        return Document.Create(doc => doc
            .Title("Lighting catalogue 2027")
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(14, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(8.5));

                page.Header().PaddingBottom(10).Row(row =>
                {
                    row.ConstantItem(30).Image(o.Logo);
                    row.RelativeItem().PaddingLeft(8).AlignMiddle().Text("Lighting catalogue 2027").FontSize(18).Bold().FontColor(o.Accent);
                    row.AutoItem().AlignMiddle().Text("Prices include VAT").FontColor("#6B7280");
                });

                page.Content().Column(col =>
                {
                    col.Spacing(10);
                    for (var start = 0; start < products.Count; start += 3)
                    {
                        var chunk = products.Skip(start).Take(3).ToList(); // three cards a row
                        col.Item().Row(row =>
                        {
                            row.Spacing(10);
                            foreach (var p in chunk)
                            {
                                row.RelativeItem().Border(0.75, "#E5E7EB").Column(card =>
                                {
                                    card.Item().Height(110).Background("#F9FAFB").Padding(6).AlignCenter().AlignMiddle().Image(o.Photo).FitArea();
                                    card.Item().Padding(8).Column(c =>
                                    {
                                        c.Spacing(3);
                                        c.Item().Row(r =>
                                        {
                                            r.RelativeItem().Text(p.Name).Bold().FontSize(10);
                                            if (p.IsNew)
                                            {
                                                r.AutoItem().Background(o.Accent).PaddingHorizontal(4).PaddingVertical(1).Text("NEW").FontSize(7).Bold().FontColor("#FFFFFF");
                                            }
                                        });
                                        c.Item().Text(p.Price.ToString("C0", Gb)).FontSize(14).Bold().FontColor(o.Accent);
                                        c.Item().Text(p.InStock ? "In stock · ships in 2 days" : "Back in stock in March")
                                            .FontColor(p.InStock ? "#15803D" : "#B45309");
                                        c.Item().PaddingTop(4).Row(r =>
                                        {
                                            r.RelativeItem().AlignBottom().Barcode(p.Sku).BarHeight(22).ShowText(true, 7);
                                            r.ConstantItem(40).PaddingLeft(6).QrCode($"https://shop.example/p/{p.Sku}");
                                        });
                                    });
                                });
                            }

                            // Keep the grid aligned on the last, shorter row.
                            for (var i = chunk.Count; i < 3; i++)
                            {
                                row.RelativeItem();
                            }
                        });
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.DefaultStyle(s => s.FontSize(7.5).FontColor("#6B7280"));
                    t.Span("shop.example · page ");
                    t.CurrentPageNumber();
                    t.Span(" of ");
                    t.TotalPages();
                });
            }))
            .GeneratePdf();
    }
}
