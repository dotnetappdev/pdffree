using System.Globalization;
using FreePdf.Documents;
using FreePdf.Layout;

namespace FreePdf.WinFormsDemo;

/// <summary>
/// PDFs to try the viewer with before opening your own. They are made with FreePdf when the demo starts;
/// the viewer treats them exactly like files from disk.
/// </summary>
internal static class ExampleDocuments
{
    private static readonly CultureInfo EnGb = CultureInfo.GetCultureInfo("en-GB");

    public static IReadOnlyList<(string Name, Func<byte[]> Build)> All { get; } = new (string, Func<byte[]>)[]
    {
        ("Invoice (3 pages)", Invoice),
        ("Quarterly report (with a landscape page)", Report),
        ("Business letter", Letter),
        ("Password-protected (password: secret)", Protected),
    };

    private static byte[] Invoice() => FreePdf.Documents.Invoice.Create("INV-2026-0100")
        .Issued(new DateTime(2026, 12, 6)).DueInDays(30)
        .Seller(s => s.Name("Northwind Studio Ltd").Address("12 Harbour Road", "Bristol BS1 5TT").TaxId("GB 123 4567 89"))
        .Buyer(b => b.Name("Contoso Ltd").Address("1 High Street", "Leeds LS1 4AP"))
        .Currency("GBP", EnGb).TaxRate(20)
        .Items(Enumerable.Range(1, 45).Select(n => new LineItem($"Consulting, week {n}", 37.5m, 85m) { Unit = "hrs", Detail = "Project Contoso" }))
        .PaymentTerms("Payment within 30 days.")
        .GeneratePdf();

    private static byte[] Report() => Document.Create(d =>
    {
        d.Title("Quarterly report 2026").Author("Northwind Studio Ltd");
        for (var q = 1; q <= 4; q++)
        {
            var quarter = q;
            var revenue = new[] { 412, 468, 455, 530 };
            d.Page(p =>
            {
                p.Size(quarter == 3 ? PageSize.A4.Landscape() : PageSize.A4).Margin(2, Unit.Centimetre);
                p.Header().Text($"Quarterly report 2026 · Q{quarter}").FontSize(10).FontColor("#666666");
                p.Content().Column(c =>
                {
                    c.Spacing(12);
                    c.Item().Text($"Quarter {quarter}").FontSize(28).Bold().FontColor("#1E3A5F");
                    c.Item().Text(quarter == 3
                        ? "This page is landscape: the viewer shows every page at its own size and shape."
                        : $"Revenue was £{revenue[quarter - 1]}k, against £{revenue[Math.Max(0, quarter - 2)]}k the quarter before.");
                    c.Item().Canvas(170, canvas =>
                    {
                        for (var i = 0; i < 4; i++)
                        {
                            var height = revenue[i] / 4.0;
                            canvas.Rectangle(20 + (i * 70), 160 - height, 44, height).Fill(i == quarter - 1 ? "#2563EB" : "#BFDBFE");
                            canvas.Text(30 + (i * 70), 165, $"Q{i + 1}").FontSize(9);
                        }
                    });
                });
                p.Footer().AlignCenter().Text(t => { t.Span("Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages(); });
            });
        }
    }).GeneratePdf();

    private static byte[] Letter() => FreePdf.Documents.Letter.Create()
        .From(f => f.Name("Northwind Studio Ltd").Address("12 Harbour Road", "Bristol BS1 5TT"))
        .To(t => t.Name("Ms Dana Whitfield").Address("Contoso Ltd", "1 High Street", "Leeds LS1 4AP"))
        .Date(new DateTime(2026, 12, 6))
        .Subject("Your new support plan")
        .Salutation("Dear Ms Whitfield,")
        .Paragraph("Thank you for renewing your support plan with us. From 1 January 2027 your team will have priority support on weekdays from 8am to 6pm, with a four-hour response time.")
        .Paragraph("Your account manager, Sam Lee, will call next week to arrange a review of the year ahead.")
        .Closing("Yours sincerely,")
        .Signatory("Sam Lee", "Head of Customer Success")
        .GeneratePdf();

    private static byte[] Protected() => Document.Create(d => d
        .Title("Salary review 2027")
        .Encrypt("secret", permissions: PdfPermissions.Print | PdfPermissions.PrintHighQuality)
        .Page(p =>
        {
            p.Size(PageSize.A4).Margin(2, Unit.Centimetre);
            p.Content().Column(c =>
            {
                c.Spacing(10);
                c.Item().Text("Salary review 2027").FontSize(24).Bold();
                c.Item().Text("You typed the right password. This file is encrypted with AES-256, and readers may print it but not copy its text or change it.");
            });
        })).GeneratePdf();
}
