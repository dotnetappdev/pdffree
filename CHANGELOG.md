# Changelog

All notable changes are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/), and versions follow [SemVer](VERSIONING.md).

## [0.1.0] - Unreleased

### Added
- `FreePdf.Core`: `PdfDocument`, `PdfPage`, `PdfSize`, `PdfColor`, `PdfMetadata`, `RenderOptions`, `PdfLoadOptions`, `IPdfRenderer`, and the `IPdfEngine` engine abstraction.
- `FreePdf.Parsing`: FreePdf's own PDF reader. It covers the file structure (xref streams, object streams, repair), filters, the standard security handler (RC4, AES-128, AES-256), fonts (TrueType, CFF, Type 1, Type 3, CMaps, ToUnicode), colour spaces, functions, shadings, patterns, images, a content-stream interpreter and text extraction. The Liberation fonts stand in for the standard 14 fonts.
- `FreePdf.Skia`: `FreePdfEngine` (draws pages with SkiaSharp, including transparency groups and annotation appearances), `SkiaPdfRenderer` (PNG/JPEG/WebP, `SKBitmap`) and `SkiaPdfWriter.ImagesToPdf`.
- `FreePdf.Layout`: create PDFs from code with a fluent API.
  - **Content:** text with spans, wrapping, alignment, justification, kerning, underline and strikethrough; columns, rows (relative, constant and auto widths) and tables with column spans and header rows that repeat on every page; JPEG and PNG images (with alpha); lines and hyperlinks.
  - **Pages:** headers, footers, background and foreground layers, page numbers and page counts, page breaks, `KeepTogether` and `EnsureSpace`.
  - **Output:** FreePdf's own PDF writer, embedding TrueType subsets with ToUnicode maps. Fonts register through `FontManager`.
- `FreePdf.Documents`: fluent `Invoice`, `Quote`, `CreditNote`, `Receipt` and `Letter` (standard and DIN 5008 forms A and B).
  - **Totals:** `CalculateTotals()` gives per-line rounding, discounts, shipping and tax per rate.
  - **Formatting:** currency and date formats follow the culture; labels in English, German, French and Spanish; themes.
- `FreePdf.Core`: `PdfColor.FromHex` and `PdfColor.Black`.
- `FreePdf.Parsing`: `BundledFonts`, which gives access to the bundled Liberation fonts.
- `FreePdf`: `PdfFile` and `PdfConverter` convenience APIs. The package now includes `FreePdf.Layout` and `FreePdf.Documents`.
- `FreePdf.AspNetCore`: `AddFreePdf`, `MapFreePdf` endpoints, `IPdfSourceProvider`, `FileSystemPdfSourceProvider`, and the `<pdf-page>` tag helper.
- `FreePdf.Blazor`: `PdfViewer` component with page and zoom controls.

### Removed
- The PDFium-based engine (`FreePdf.Pdfium`) that existed during development. FreePdf no longer depends on any PDF library.
