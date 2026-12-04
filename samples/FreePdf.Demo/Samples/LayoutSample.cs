using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

public sealed class LayoutOptions
{
    public string Accent { get; set; } = "#6A1B9A";
    public bool Borders { get; set; } = true;
    public byte[] Logo { get; set; } = Array.Empty<byte>();
    public byte[] Photo { get; set; } = Array.Empty<byte>();
}

public static class LayoutSample
{
    public static byte[] Build(LayoutOptions o) => Document.Create(doc => doc
        .Title("Product sheet")
        .Page(page =>
        {
            page.Size(PageSize.A4).Margin(18, Unit.Millimetre);
            page.DefaultTextStyle(s => s.FontSize(10).LineHeight(1.35));

            page.Header().BorderBottom(2, o.Accent).PaddingBottom(8).Row(row =>
            {
                row.ConstantItem(42).Image(o.Logo);
                row.RelativeItem().PaddingLeft(10).AlignMiddle().Column(c =>
                {
                    c.Item().Text("Aurora Desk Lamp").FontSize(20).Bold();
                    c.Item().Text("Product sheet · Model AL-200").FontColor("#777777");
                });
                row.AutoItem().AlignMiddle().Background(o.Accent).PaddingVertical(4).PaddingHorizontal(10)
                    .Text("NEW").Bold().FontColor("#FFFFFF");
            });

            page.Content().PaddingTop(14).Column(col =>
            {
                col.Spacing(14);

                // A row: a photo on the left, text on the right.
                col.Item().Row(row =>
                {
                    row.Spacing(14);
                    row.RelativeItem(5).Image(o.Photo);
                    row.RelativeItem(4).Column(c =>
                    {
                        c.Spacing(6);
                        c.Item().Text("Light where you need it").FontSize(14).Bold().FontColor(o.Accent);
                        c.Item().Text("A warm, even light with a 3-step dimmer and a head that tilts 120°. " +
                                      "The weighted aluminium base keeps it steady on any desk.");
                        foreach (var point in new[] { "800 lumens, 2700–5000 K", "USB-C charging port", "5-year warranty" })
                        {
                            c.Item().Row(r =>
                            {
                                r.ConstantItem(14).Text("●").FontColor(o.Accent);
                                r.RelativeItem().Text(point);
                            });
                        }
                    });
                });

                // Three equal cards.
                col.Item().Row(row =>
                {
                    row.Spacing(10);
                    foreach (var (value, label) in new[] { ("12 W", "Power"), ("1.4 kg", "Weight"), ("A++", "Energy class") })
                    {
                        var card = row.RelativeItem().Background("#F6F1FA");
                        if (o.Borders)
                        {
                            card = card.Border(1, o.Accent);
                        }

                        card.Padding(10).Column(c =>
                        {
                            c.Item().AlignCenter().Text(value).FontSize(18).Bold();
                            c.Item().AlignCenter().Text(label).FontColor("#777777");
                        });
                    }
                });

                col.Item().Text("Specifications").FontSize(13).Bold();
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(c => c.ConstantColumn(140).RelativeColumn());
                    foreach (var (k, v) in new[] { ("Dimensions", "38 × 18 × 52 cm"), ("Materials", "Aluminium, ABS, linen shade"), ("Cable", "1.8 m, braided"), ("In the box", "Lamp, USB-C power adapter, manual") })
                    {
                        t.Cell().BorderBottom(0.5, "#DDDDDD").PaddingVertical(5).Text(k).FontColor("#777777");
                        t.Cell().BorderBottom(0.5, "#DDDDDD").PaddingVertical(5).Text(v);
                    }
                });

                col.Item().Hyperlink("https://github.com/dotnetappdev/pdffree").Text("Made with FreePdf — click to visit the project").Underline().FontColor(o.Accent);
            });

            page.Footer().AlignCenter().Text("aurora.example · +44 117 496 0000").FontSize(8).FontColor("#999999");
        }))
        .GeneratePdf();
}
