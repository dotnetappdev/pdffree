# Changelog

All notable changes are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/), and versions follow [SemVer](VERSIONING.md).

## [0.1.0] - Unreleased

### Added
- `FreePdf.Core`: `PdfDocument`, `PdfPage`, `PdfSize`, `PdfColor`, `PdfMetadata`, `RenderOptions`, `PdfLoadOptions`, `IPdfRenderer`, and the `IPdfEngine` engine abstraction.
- `FreePdf.Parsing`: FreePdf's own PDF reader. It covers the file structure (xref streams, object streams, repair), filters, the standard security handler (RC4, AES-128, AES-256), fonts (TrueType, CFF, Type 1, Type 3, CMaps, ToUnicode), colour spaces, functions, shadings, patterns, images, a content-stream interpreter and text extraction. The Liberation fonts stand in for the standard 14 fonts.
- `FreePdf.Skia`: `FreePdfEngine` (draws pages with SkiaSharp, including transparency groups and annotation appearances), `SkiaPdfRenderer` (PNG/JPEG/WebP, `SKBitmap`) and `SkiaPdfWriter.ImagesToPdf`.
- `FreePdf`: `PdfFile` and `PdfConverter` convenience APIs.
- `FreePdf.AspNetCore`: `AddFreePdf`, `MapFreePdf` endpoints, `IPdfSourceProvider`, `FileSystemPdfSourceProvider`, and the `<pdf-page>` tag helper.
- `FreePdf.Blazor`: `PdfViewer` component with page and zoom controls.

### Removed
- The PDFium-based engine (`FreePdf.Pdfium`) that existed during development. FreePdf no longer depends on any PDF library.
