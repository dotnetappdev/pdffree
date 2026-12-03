using System;

namespace FreePdf.Engine
{
    /// <summary>An open document inside an <see cref="IPdfEngine"/>. Page indexes are already validated by the caller.</summary>
    public interface IPdfEngineDocument : IDisposable
    {
        /// <summary>Number of pages.</summary>
        int PageCount { get; }

        /// <summary>Document metadata.</summary>
        PdfMetadata GetMetadata();

        /// <summary>Page size in points.</summary>
        PdfSize GetPageSize(int pageIndex);

        /// <summary>Plain text on the page in reading order.</summary>
        string ExtractText(int pageIndex);

        /// <summary>Rasterises the page to fill <paramref name="target"/> exactly.</summary>
        void RenderPage(int pageIndex, PixelBuffer target, PdfColor background, bool renderAnnotations);
    }
}
