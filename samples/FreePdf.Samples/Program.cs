// Generates sample documents into the folder given on the command line (default: ./out).
//   dotnet run --project samples/FreePdf.Samples -- out
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using FreePdf.Documents;
using FreePdf.Layout;

var folder = args.Length > 0 ? args[0] : "out";
Directory.CreateDirectory(folder);
var enGb = CultureInfo.GetCultureInfo("en-GB");

// 1. An invoice with mixed tax rates, a line discount, shipping and a deposit.
Invoice.Create("INV-2026-0042")
    .Issued(new DateTime(2026, 12, 3)).DueInDays(30)
    .Seller(s => s.Name("Acme Studio Ltd").Address("1 High Street", "London EC1A 1AA", "United Kingdom")
        .Email("billing@acme.example").TaxId("GB 123 4567 89"))
    .Buyer(b => b.Name("Globex Corporation").Contact("Attn: Jane Doe")
        .Address("42 Market Street", "Springfield, IL 62701", "USA").Detail("Customer no.", "C-1007"))
    .Reference("PO-88812")
    .Currency("GBP", enGb).TaxRate(20)
    .Item("Website design and build", 1, 4500m)
    .Item(i => i.Description("Hosting").Detail("12 months, Jan–Dec 2027").Quantity(12, "months").UnitPrice(25m))
    .Item(i => i.Description("Support retainer").Detail("Priority response").Quantity(10.5m, "hrs").UnitPrice(80m).Discount(10))
    .Item(i => i.Description("Printed brochures (zero-rated)").Quantity(500).UnitPrice(0.9m).TaxRate(0))
    .Shipping(15m, taxRate: 20)
    .Paid(1000m)
    .Notes("Thank you for your business!")
    .PaymentTerms("Payment within 30 days of the invoice date.")
    .PaymentDetail("Sort code", "12-34-56").PaymentDetail("Account no.", "12345678").PaymentDetail("Reference", "INV-2026-0042")
    .Footer("Acme Studio Ltd · Registered in England and Wales no. 01234567")
    .GeneratePdf(Path.Combine(folder, "invoice.pdf"));

// 2. A quote in US English and dollars, with a custom accent colour on US Letter paper.
Quote.Create("Q-1001")
    .Issued(new DateTime(2026, 12, 3)).ValidUntil(new DateTime(2026, 12, 31))
    .Seller(s => s.Name("Northwind Consulting").Address("500 Pine St", "Seattle, WA 98101"))
    .Buyer(b => b.Name("Contoso Inc.").Address("1 Microsoft Way", "Redmond, WA 98052"))
    .Currency("USD", CultureInfo.GetCultureInfo("en-US")).TaxRate(10.1m)
    .Items(Enumerable.Range(1, 6), (n, i) => i.Description($"Workshop day {n}").Quantity(1, "day").UnitPrice(1200m))
    .Discount(5)
    .Theme(t => t.Accent("#0F766E").PageSize(PageSize.Letter))
    .GeneratePdf(Path.Combine(folder, "quote.pdf"));

// 3. A French receipt in euros on A5.
Receipt.Create("R-5531")
    .Issued(new DateTime(2026, 12, 3)).PaidOn(new DateTime(2026, 12, 3)).PaymentMethod("Visa •••• 4242")
    .Seller(s => s.Name("Corner Café").Address("12 rue de la Paix", "75002 Paris"))
    .Currency("EUR", CultureInfo.GetCultureInfo("fr-FR")).Labels(DocumentLabels.French).TaxRate(10)
    .Item("Café crème", 2, 3.2m).Item("Croissant", 3, 1.8m).Item("Jus d'orange", 1, 4.5m, taxRate: 5.5m)
    .Theme(t => t.Accent("#6D4C41").PageSize(PageSize.A5))
    .GeneratePdf(Path.Combine(folder, "receipt.pdf"));

// 4. A German business letter laid out for a window envelope (DIN 5008 form B).
Letter.Create()
    .Layout(LetterLayout.Din5008B).Culture("de-DE").Labels(DocumentLabels.German)
    .From(s => s.Name("Acme Studio GmbH").Address("Hauptstraße 1", "10115 Berlin"))
    .To(r => r.Name("Globex GmbH").Contact("Frau Erika Mustermann").Address("Marktplatz 42", "80331 München"))
    .Date(new DateTime(2026, 12, 3)).Reference("Ihr Zeichen", "EM/0815").Reference("Unser Zeichen", "AS/42")
    .Subject("Ihre Anfrage vom 28. November 2026")
    .Salutation("Sehr geehrte Frau Mustermann,")
    .Paragraph("vielen Dank für Ihre Anfrage. Gerne unterbreiten wir Ihnen das beigefügte Angebot.")
    .Closing("Mit freundlichen Grüßen")
    .Signatory("Anna Schmidt", "Geschäftsführerin")
    .Enclosures("Angebot AN-2026-017")
    .GeneratePdf(Path.Combine(folder, "letter-din5008.pdf"));

// 5. Free-form layout: anything the builders do, you can do yourself.
Document.Create(doc => doc
    .Title("Layout showcase")
    .Page(page =>
    {
        page.Size(PageSize.A4).Margin(2, Unit.Centimetre);
        page.Header().PaddingBottom(10).BorderBottom(1, "#1E88E5").PaddingBottom(4)
            .Text("FreePdf.Layout").FontSize(20).Bold().FontColor("#1E88E5");
        page.Content().Column(col =>
        {
            col.Spacing(10);
            col.Item().Text(t =>
            {
                t.Span("Mixed ");
                t.Span("bold").Bold();
                t.Span(", ");
                t.Span("italic").Italic();
                t.Span(" and ");
                t.Span("underlined").Underline();
                t.Span(" text, wrapped and justified when it runs long. ");
                t.Span(string.Concat(Enumerable.Repeat("Lorem ipsum dolor sit amet, consectetur adipiscing elit. ", 6)));
                t.Justify();
            });
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c => c.ConstantColumn(40).RelativeColumn().ConstantColumn(80));
                table.Header(h =>
                {
                    h.Cell().Background("#1E88E5").Padding(5).Text("#").Bold().FontColor("#FFFFFF");
                    h.Cell().Background("#1E88E5").Padding(5).Text("Item").Bold().FontColor("#FFFFFF");
                    h.Cell().Background("#1E88E5").Padding(5).Text("Price").Bold().FontColor("#FFFFFF").AlignRight();
                });
                for (var i = 1; i <= 80; i++)
                {
                    var shade = i % 2 == 0 ? "#FFFFFF" : "#F5F5F5";
                    table.Cell().Background(shade).Padding(5).Text(i.ToString(CultureInfo.InvariantCulture));
                    table.Cell().Background(shade).Padding(5).Text($"Row {i}: the header repeats on every page");
                    table.Cell().Background(shade).Padding(5).Text((i * 9.99m).ToString("0.00", CultureInfo.InvariantCulture)).AlignRight();
                }
            });
        });
        page.Footer().AlignCenter().Text(t =>
        {
            t.Span("Page ");
            t.CurrentPageNumber();
            t.Span(" of ");
            t.TotalPages();
        });
    }))
    .GeneratePdf(Path.Combine(folder, "layout-showcase.pdf"));

// 6. A password-protected PDF: AES-256, opened with "staff-2026"; readers may print it but not copy or change it.
//    The owner password ("hr-owner") lifts those restrictions. Invoices, quotes and letters take .Encrypt(...) too.
Document.Create(doc => doc
    .Title("Salary review 2027")
    .Encrypt("staff-2026", "hr-owner", PdfPermissions.Print | PdfPermissions.PrintHighQuality)
    .Page(page =>
    {
        page.Size(PageSize.A4).Margin(2, Unit.Centimetre);
        page.Content().Column(col =>
        {
            col.Spacing(8);
            col.Item().Text("Salary review 2027").FontSize(20).Bold();
            col.Item().Text("Confidential: open with the password sent to you separately.").FontColor("#B91C1C");
            col.Item().Text("Your new salary from 1 April 2027 is £48,500 a year.");
        });
    }))
    .GeneratePdf(Path.Combine(folder, "protected.pdf"));

Console.WriteLine($"Wrote samples to {Path.GetFullPath(folder)}");
