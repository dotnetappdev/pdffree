# FreePdf

Open, view, convert and create PDFs from .NET Framework and .NET, with **FreePdf's own engine**: the parser, renderer, layout engine, QR and barcode encoders are all written in C#, and SkiaSharp draws the pages. It uses no other PDF library and no native PDF code.

- **Read:** pages, text, metadata, attachments and encrypted files (RC4, AES-128, AES-256).
- **Render:** draw pages as PNG, JPEG or WebP, or onto an `SKBitmap`.
- **Create:** a fluent layout API with text, tables, rows and columns, images, QR codes and barcodes, headers and footers. It writes PDF/A-2b and PDF/A-3b.
- **Business documents:** invoices, quotes, receipts, credit notes and letters, including DIN 5008 and official letters with payment slips.
  - ZUGFeRD 2 / Factur-X e-invoices.
  - SEPA payment QR codes.
- **Web:** ASP.NET Core endpoints and a tag helper, and a Blazor `<PdfViewer>`.

```csharp
using FreePdf.Documents;

byte[] pdf = Invoice.Create("INV-0042")
    .Seller(s => s.Name("Acme Ltd").Address("1 High Street", "London"))
    .Buyer(b => b.Name("Globex Corporation").Address("42 Market Street", "Springfield"))
    .Currency("GBP").TaxRate(20)
    .Item(i => i.Description("Consulting").Quantity(8, "hrs").UnitPrice(120m))
    .GeneratePdf();
```

## Packages

| Package | What it is |
|---|---|
| `FreePdf` | **Start here.** Everything below, wired up |
| `FreePdf.Core` | API and abstractions only; no dependencies |
| `FreePdf.Parsing` | The PDF reader (fully managed) |
| `FreePdf.Skia` | The renderer, built on SkiaSharp |
| `FreePdf.Layout` | Fluent layout API for creating PDFs, with shapes and charts on a canvas, PDF/A and password protection (AES-256) |
| `FreePdf.Documents` | Invoices, e-invoices, quotes, receipts, credit notes, purchase orders and letters |
| `FreePdf.AspNetCore` | ASP.NET Core integration: page endpoints and the `<pdf-viewer>` and `<pdf-page>` tag helpers for Razor Pages and MVC |
| `FreePdf.Blazor` | `<PdfViewer>` component (server and WebAssembly) |
| `FreePdf.WinForms` | `PdfViewer` Windows Forms control and `PdfPage.ToBitmap()` |

Targets: netstandard2.0, net462, net8.0 and net10.0 (ASP.NET Core and Blazor: net8.0 and net10.0; WinForms: net462, net8.0-windows and net10.0-windows). The net462 and netstandard2.0 builds run on .NET Framework 4.6.2+, including ASP.NET Web Forms and MVC 5.

## Links

- [Live demo](https://dotnetappdev.github.io/pdffree/): every example runs in your browser.
- [Documentation and source](https://github.com/dotnetappdev/pdffree)
- [Changelog](https://github.com/dotnetappdev/pdffree/blob/main/CHANGELOG.md)
- [Versioning and compatibility](https://github.com/dotnetappdev/pdffree/blob/main/VERSIONING.md)

MIT licence.
