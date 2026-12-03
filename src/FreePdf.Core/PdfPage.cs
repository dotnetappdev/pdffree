using FreePdf.Engine;

namespace FreePdf
{
    /// <summary>A page of a <see cref="PdfDocument"/>. Valid until the document is disposed.</summary>
    public sealed class PdfPage
    {
        private readonly PdfDocument _document;

        internal PdfPage(PdfDocument document, int index, PdfSize size)
        {
            _document = document;
            Index = index;
            Size = size;
        }

        /// <summary>Zero-based page index.</summary>
        public int Index { get; }

        /// <summary>Page size in points (1/72 inch).</summary>
        public PdfSize Size { get; }

        /// <summary>The document this page belongs to.</summary>
        public PdfDocument Document => _document;

        /// <summary>Plain text on the page.</summary>
        public string ExtractText() => _document.ExtractText(Index);

        /// <summary>
        /// Rasterises the page into caller-owned BGRA memory, scaled to fill it.
        /// Renderers (such as the SkiaSharp renderer) use this; most applications call an <see cref="IPdfRenderer"/> instead.
        /// </summary>
        public void RenderTo(PixelBuffer target, PdfColor background, bool renderAnnotations = true)
            => _document.Render(Index, target, background, renderAnnotations);
    }
}
