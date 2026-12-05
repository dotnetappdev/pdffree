using System.Globalization;
using FreePdf.AspNetCore;
using FreePdf.Documents;
using FreePdf.Layout;

namespace FreePdf.Web;

/// <summary>
/// The PDFs this site shows, made with FreePdf when it starts. A real app would implement
/// <see cref="IPdfSourceProvider"/> over its storage and check the user may see each document.
/// </summary>
public sealed class SampleDocuments : IPdfSourceProvider
{
    private readonly Dictionary<string, byte[]> _documents = new(StringComparer.OrdinalIgnoreCase)
    {
        ["invoice"] = Invoice(),
        ["report"] = Report(),
    };

    public byte[]? Get(string id) => _documents.TryGetValue(id, out var pdf) ? pdf : null;

    public Task<Stream?> OpenAsync(string id, CancellationToken cancellationToken) =>
        Task.FromResult<Stream?>(Get(id) is byte[] pdf ? new MemoryStream(pdf, writable: false) : null);

    private static byte[] Invoice()
    {
        var lines = Enumerable.Range(1, 45).Select(n => new LineItem($"Consulting, week {n}", 37.5m, 85m) { Unit = "hrs", Detail = "Project Contoso" });
        return FreePdf.Documents.Invoice.Create("INV-2026-0100")
            .Issued(new DateTime(2026, 12, 5)).DueInDays(30)
            .Seller(s => s.Name("Northwind Studio Ltd").Address("12 Harbour Road", "Bristol BS1 5TT").TaxId("GB 123 4567 89"))
            .Buyer(b => b.Name("Contoso Ltd").Address("1 High Street", "Leeds LS1 4AP"))
            .Currency("GBP", CultureInfo.GetCultureInfo("en-GB")).TaxRate(20)
            .Items(lines)
            .PaymentTerms("Payment within 30 days.")
            .GeneratePdf();
    }

    private static byte[] Report() => Document.Create(d =>
    {
        d.Title("Quarterly report");
        for (var q = 1; q <= 4; q++)
        {
            var quarter = q;
            d.Page(p =>
            {
                p.Size(quarter == 3 ? PageSize.A4.Landscape() : PageSize.A4).Margin(2, Unit.Centimetre);
                p.Header().Text($"Quarterly report · Q{quarter} 2026").FontSize(10).FontColor("#666666");
                p.Content().Column(c =>
                {
                    c.Spacing(10);
                    c.Item().Text($"Quarter {quarter}").FontSize(28).Bold().FontColor("#1E3A5F");
                    c.Item().Text(quarter == 3 ? "A landscape page: the viewer keeps each page's own size and shape." : "Revenue grew in every region this quarter.");
                    c.Item().Height(160).Background(quarter % 2 == 0 ? "#DBEAFE" : "#DCFCE7").Padding(12).Text($"Chart placeholder for Q{quarter}").FontColor("#333333");
                });
                p.Footer().AlignCenter().Text(t => { t.Span("Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages(); });
            });
        }
    }).GeneratePdf();
}
