using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

// Event tickets, three to a page: the main ticket on the left, a tear-off stub with a QR code on the
// right, separated by a dashed line. KeepTogether stops a ticket from being split across pages.
public static class ScenarioTickets
{
    public static byte[] Build(ScenarioOptions o)
    {
        var tickets = Enumerable.Range(0, 3 * o.Size).Select(i => (
            Number: $"TKT-58{1200 + i * 37}",
            Block: (char)('A' + i / 8),
            Row: 12 + i / 4,
            Seat: 21 + i % 4 * 2)).ToList();

        return Document.Create(doc => doc
            .Title("Your tickets")
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(14, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(9));

                page.Content().Column(col =>
                {
                    col.Spacing(12);
                    foreach (var t in tickets)
                    {
                        col.Item().KeepTogether().Column(ticket =>
                        {
                            ticket.Item().Height(220).Border(1, "#111827").Row(row =>
                            {
                                // The ticket.
                                row.RelativeItem().Column(main =>
                                {
                                    main.Item().Background(o.Accent).Padding(12).Row(r =>
                                    {
                                        r.RelativeItem().Column(c =>
                                        {
                                            c.Item().Text("THE MIDNIGHT ORCHESTRA").FontSize(18).Bold().FontColor("#FFFFFF");
                                            c.Item().Text("World tour 2027 · with special guests").FontColor("#DCE6F2");
                                        });
                                        r.ConstantItem(36).Image(o.Logo);
                                    });
                                    main.Item().Padding(12).Row(r =>
                                    {
                                        r.Spacing(14);
                                        Field(r.RelativeItem(2), "Date", "Saturday 19 June 2027");
                                        Field(r.RelativeItem(), "Doors", "18:30");
                                        Field(r.RelativeItem(), "Show", "20:00");
                                    });
                                    main.Item().PaddingHorizontal(12).Row(r =>
                                    {
                                        r.Spacing(14);
                                        Field(r.RelativeItem(2), "Venue", "Harbourside Arena, Bristol");
                                        Field(r.RelativeItem(), "Price", "£64.50");
                                        Field(r.RelativeItem(), "Entrance", "North");
                                    });
                                    main.Item().Padding(12).Row(r =>
                                    {
                                        r.Spacing(8);
                                        foreach (var (label, value) in new[] { ("BLOCK", t.Block.ToString()), ("ROW", t.Row.ToString()), ("SEAT", t.Seat.ToString()) })
                                        {
                                            r.ConstantItem(70).Background("#F3F4F6").Padding(6).Column(c =>
                                            {
                                                c.Item().AlignCenter().Text(label).FontSize(7).FontColor("#6B7280");
                                                c.Item().AlignCenter().Text(value).FontSize(18).Bold();
                                            });
                                        }

                                        r.RelativeItem().AlignBottom().AlignRight().Text("No re-entry · Subject to terms at harbourside.example").FontSize(7).FontColor("#6B7280");
                                    });
                                });

                                // The tear-off line and the stub.
                                row.ConstantItem(1).LineVertical(1).LineColor("#6B7280").Dashed(5, 4);
                                row.ConstantItem(150).Padding(12).Column(stub =>
                                {
                                    stub.Spacing(6);
                                    stub.Item().Text("ADMIT ONE").Bold().FontSize(12).FontColor(o.Accent);
                                    stub.Item().AlignCenter().Width(104).QrCode($"https://tickets.example/scan/{t.Number}");
                                    stub.Item().AlignCenter().Text(t.Number).FontSize(8).FontFamily("Liberation Mono");
                                    stub.Item().AlignCenter().Text($"Block {t.Block} · Row {t.Row} · Seat {t.Seat}").FontSize(8);
                                });
                            });
                            ticket.Item().PaddingTop(6).LineHorizontal(0.75).LineColor("#9CA3AF").Dashed(6, 4);
                        });
                    }
                });
            }))
            .GeneratePdf();
    }

    private static void Field(IContainer container, string label, string value) => container.Column(c =>
    {
        c.Item().Text(label.ToUpperInvariant()).FontSize(7).FontColor("#6B7280");
        c.Item().Text(value).Bold();
    });
}
