using System.Globalization;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

// Shipping labels, four to an A4 sheet (2 × 2). Each label has a black service band, a large routing
// code, the addresses and a Code 128 tracking barcode. Fixed heights make exactly two rows fit a page.
public static class ScenarioShippingLabels
{
    private static readonly (string Name, string Street, string Town, string Postcode)[] Recipients =
    {
        ("Ms Dana Whitfield", "400 Science Park", "Cambridge", "CB4 0WS"),
        ("Mr Sam Okafor", "Flat 3, 17 Orchard Lane", "Kingsbridge", "KB4 7QT"),
        ("Priya Shah", "27 Linden Avenue", "Stockport", "SK4 2DN"),
        ("A. Henderson", "14 Warrender Park Road", "Edinburgh", "EH9 1EF"),
        ("Contoso Outdoor Co.", "Unit 9 Riverside Park", "Leeds", "LS11 5QR"),
        ("Tom Brennan", "8 Elm Close", "Harrogate", "HG1 4PL"),
    };

    public static byte[] Build(ScenarioOptions o)
    {
        var labels = Enumerable.Range(0, 4 * o.Size).Select(i => (
            To: Recipients[i % Recipients.Length],
            Tracking: $"HB{48217736 + i * 113:00000000}GB",
            Weight: 0.4 + i % 5 * 0.85,
            Express: i % 3 == 0)).ToList();

        return Document.Create(doc => doc
            .Title("Shipping labels")
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(8, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(9));

                page.Content().Column(col =>
                {
                    col.Spacing(8, Unit.Millimetre);
                    for (var start = 0; start < labels.Count; start += 2)
                    {
                        var pair = labels.Skip(start).Take(2).ToList(); // two labels a row
                        col.Item().Row(row =>
                        {
                            row.Spacing(8, Unit.Millimetre);
                            foreach (var l in pair)
                            {
                                row.RelativeItem().Height(132, Unit.Millimetre).Border(1.5, "#000000").Column(label =>
                                {
                                    label.Item().Background(l.Express ? "#000000" : o.Accent).Padding(8).Row(r =>
                                    {
                                        r.RelativeItem().Text(l.Express ? "EXPRESS 24" : "STANDARD 48").FontSize(18).Bold().FontColor("#FFFFFF");
                                        r.AutoItem().AlignMiddle().Text($"{l.Weight.ToString("0.0", CultureInfo.InvariantCulture)} kg").FontSize(12).Bold().FontColor("#FFFFFF");
                                    });
                                    label.Item().Padding(8).Row(r =>
                                    {
                                        r.RelativeItem().Column(c =>
                                        {
                                            c.Item().Text("FROM").FontSize(7).FontColor("#6B7280");
                                            c.Item().Text("Northwind Studio Ltd, 12 Harbour Road, Bristol BS1 5TT").FontSize(8);
                                        });
                                        r.ConstantItem(30).Image(o.Logo);
                                    });
                                    label.Item().PaddingHorizontal(8).LineHorizontal(0.75);
                                    label.Item().Padding(8).Column(c =>
                                    {
                                        c.Item().Text("DELIVER TO").FontSize(7).FontColor("#6B7280");
                                        c.Item().Text(l.To.Name).FontSize(14).Bold();
                                        c.Item().Text(l.To.Street).FontSize(12);
                                        c.Item().Text(l.To.Town.ToUpperInvariant()).FontSize(12);
                                        c.Item().Text(l.To.Postcode).FontSize(22).Bold();
                                    });
                                    label.Item().PaddingHorizontal(8).Row(r =>
                                    {
                                        r.ConstantItem(90).Border(2, "#000000").Padding(4).Column(c =>
                                        {
                                            c.Item().AlignCenter().Text("ROUTE").FontSize(7);
                                            c.Item().AlignCenter().Text(l.To.Postcode.Split(' ')[0]).FontSize(20).Bold();
                                        });
                                        r.RelativeItem().PaddingLeft(8).AlignMiddle().Text(t =>
                                        {
                                            t.Line("Signature required").Bold(l.Express);
                                            t.Line("Leave with neighbour: no").FontColor("#6B7280");
                                        });
                                    });
                                    label.Item().Padding(8).AlignCenter().Barcode(l.Tracking).BarHeight(44).ShowText(true, 9);
                                });
                            }

                            if (pair.Count == 1)
                            {
                                row.RelativeItem();
                            }
                        });
                    }
                });
            }))
            .GeneratePdf();
    }
}
