# Changelog

All notable changes are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/), and versions follow [SemVer](VERSIONING.md).

## [0.1.0] - Unreleased

### Added
- `FreePdf.Core`: `PdfDocument`, `PdfPage`, `PdfSize`, `PdfColor`, `PdfMetadata`, `RenderOptions`, `PdfLoadOptions`, `IPdfRenderer`, and the `IPdfEngine` engine abstraction.
- `FreePdf.Pdfium`: PDFium engine (open from bytes or a stream, page sizes, text extraction, metadata, rasterising, password errors).
- `FreePdf.Skia`: `SkiaPdfRenderer` (PNG/JPEG/WebP, `SKBitmap`) and `SkiaPdfWriter.ImagesToPdf`.
- `FreePdf`: `PdfFile` and `PdfConverter` convenience APIs.
- `FreePdf.AspNetCore`: `AddFreePdf`, `MapFreePdf` endpoints, `IPdfSourceProvider`, `FileSystemPdfSourceProvider`, and the `<pdf-page>` tag helper.
- `FreePdf.Blazor`: `PdfViewer` component with page and zoom controls.
