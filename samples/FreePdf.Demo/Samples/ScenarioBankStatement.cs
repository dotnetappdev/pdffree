using System.Globalization;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

// A multi-page bank statement: the header repeats on every page, the transactions table repeats its
// column headings, and each row carries a running balance. All names and numbers are made up.
public static class ScenarioBankStatement
{
    private static readonly CultureInfo Gb = CultureInfo.GetCultureInfo("en-GB");

    private static readonly (string Text, decimal Min, decimal Max)[] Debits =
    {
        ("Card payment · Tesco Stores 2291", 8, 95), ("Card payment · Shell Bristol Rd", 30, 80),
        ("Direct debit · Bristol Water", 28, 34), ("Direct debit · Octopus Energy", 90, 140),
        ("Card payment · Amazon UK", 6, 120), ("Contactless · Pret A Manger", 4, 12),
        ("Standing order · Rent Wingtip Lettings", 1150, 1150), ("Card payment · Trainline", 18, 140),
        ("Direct debit · Council Tax", 161, 161), ("Contactless · Costa Coffee", 3, 8),
    };

    public static byte[] Build(ScenarioOptions o)
    {
        var random = new Random(7);
        var date = new DateTime(2027, 1, 1);
        var opening = 2_418.52m;
        var balance = opening;
        var rows = new List<(DateTime Date, string Text, decimal? Out, decimal? In, decimal Balance)>();

        for (var i = 0; i < 25 * o.Size; i++)
        {
            date = date.AddDays(random.Next(0, 2));
            if (i % 12 == 3)
            {
                balance += 3_240.17m;
                rows.Add((date, "Salary · Northwind Studio Ltd", null, 3_240.17m, balance));
                continue;
            }

            var d = Debits[random.Next(Debits.Length)];
            var amount = Math.Round(d.Min + (decimal)random.NextDouble() * (d.Max - d.Min), 2);
            balance -= amount;
            rows.Add((date, d.Text, amount, null, balance));
        }

        var paidIn = rows.Sum(r => r.In ?? 0);
        var paidOut = rows.Sum(r => r.Out ?? 0);

        return Document.Create(doc => doc
            .Title("Current account statement").Author("Harbour Bank")
            .Page(page =>
            {
                page.Size(PageSize.A4).Margin(16, Unit.Millimetre);
                page.DefaultTextStyle(s => s.FontSize(8.5));

                // Repeats on every page.
                page.Header().PaddingBottom(10).Row(row =>
                {
                    row.ConstantItem(34).Image(o.Logo);
                    row.RelativeItem().PaddingLeft(8).AlignMiddle().Column(c =>
                    {
                        c.Item().Text("Harbour Bank").FontSize(16).Bold().FontColor(o.Accent);
                        c.Item().Text("Current account statement").FontColor("#6B7280");
                    });
                    row.AutoItem().AlignMiddle().Text(t =>
                    {
                        t.AlignRight();
                        t.Line("Sort code 30-96-26").FontColor("#6B7280");
                        t.Line("Account 41728830").FontColor("#6B7280");
                    });
                });

                page.Content().Column(col =>
                {
                    col.Spacing(12);

                    col.Item().Row(row =>
                    {
                        row.Spacing(12);
                        row.RelativeItem().Border(0.75, "#D1D5DB").Padding(10).Column(c =>
                        {
                            c.Item().Text("Ms Dana Whitfield").Bold();
                            c.Item().Text("Flat 3, 17 Orchard Lane");
                            c.Item().Text("Kingsbridge KB4 7QT");
                        });
                        row.RelativeItem().Background("#F3F4F6").Padding(10).Column(c =>
                        {
                            c.Spacing(3);
                            Summary(c, "Statement period", $"{rows[0].Date.ToString("d MMM", Gb)} – {rows[rows.Count - 1].Date.ToString("d MMM yyyy", Gb)}");
                            Summary(c, "Opening balance", opening.ToString("C", Gb));
                            Summary(c, "Money in", paidIn.ToString("C", Gb), "#15803D");
                            Summary(c, "Money out", paidOut.ToString("C", Gb), "#B91C1C");
                            c.Item().BorderTop(1, o.Accent).PaddingTop(4).Row(r =>
                            {
                                r.RelativeItem().Text("Closing balance").Bold();
                                r.AutoItem().Text(balance.ToString("C", Gb)).Bold();
                            });
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c => c.ConstantColumn(58).RelativeColumn().ConstantColumn(64).ConstantColumn(64).ConstantColumn(70));
                        table.Header(h =>
                        {
                            foreach (var (title, right) in new[] { ("Date", false), ("Description", false), ("Money out", true), ("Money in", true), ("Balance", true) })
                            {
                                var text = h.Cell().Background(o.Accent).PaddingVertical(5).PaddingHorizontal(4).Text(title).Bold().FontColor("#FFFFFF");
                                if (right) text.AlignRight();
                            }
                        });

                        for (var i = 0; i < rows.Count; i++)
                        {
                            var r = rows[i];
                            var shade = i % 2 == 1 ? "#F9FAFB" : "#FFFFFF";
                            IContainer Cell() => table.Cell().Background(shade).BorderBottom(0.5, "#E5E7EB").PaddingVertical(3.5).PaddingHorizontal(4);
                            Cell().Text(r.Date.ToString("dd MMM", Gb));
                            Cell().Text(r.Text);
                            Cell().Text(r.Out?.ToString("N2", Gb) ?? "").AlignRight();
                            Cell().Text(r.In?.ToString("N2", Gb) ?? "").FontColor("#15803D").Bold(r.In != null).AlignRight();
                            Cell().Text(r.Balance.ToString("N2", Gb)).FontColor(r.Balance < 0 ? "#B91C1C" : "#111827").AlignRight();
                        }
                    });

                    col.Item().Background("#EFF6FF").BorderLeft(3, o.Accent).Padding(8)
                        .Text("Your deposit is protected up to £85,000 by the Financial Services Compensation Scheme. Harbour Bank is a fictional bank for the FreePdf demo.")
                        .FontColor("#374151");
                });

                page.Footer().PaddingTop(6).BorderTop(0.5, "#D1D5DB").PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Text("Harbour Bank plc · Registered in England no. 00000000").FontSize(7).FontColor("#9CA3AF");
                    row.AutoItem().Text(t =>
                    {
                        t.DefaultStyle(s => s.FontSize(7).FontColor("#6B7280"));
                        t.Span("Page ");
                        t.CurrentPageNumber();
                        t.Span(" of ");
                        t.TotalPages();
                    });
                });
            }))
            .GeneratePdf();
    }

    private static void Summary(ColumnDescriptor c, string label, string value, string color = "#111827") =>
        c.Item().Row(r =>
        {
            r.RelativeItem().Text(label).FontColor("#4B5563");
            r.AutoItem().Text(value).FontColor(color);
        });
}
