using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FreePdf.Pdfium;

namespace FreePdf
{
    /// <summary>Opens documents with the default engine (PDFium).</summary>
    public static class PdfFile
    {
        /// <summary>Opens a document from a stream.</summary>
        public static PdfDocument Load(Stream stream, PdfLoadOptions? options = null)
            => PdfDocument.Load(stream, PdfiumEngine.Shared, options);

        /// <summary>Opens a document from bytes.</summary>
        public static PdfDocument Load(byte[] data, PdfLoadOptions? options = null)
            => PdfDocument.Load(data, PdfiumEngine.Shared, options);

        /// <summary>Opens a document from a file path.</summary>
        public static PdfDocument Load(string path, PdfLoadOptions? options = null)
            => PdfDocument.Load(File.ReadAllBytes(path), PdfiumEngine.Shared, options);

        /// <summary>Opens a document from a stream asynchronously.</summary>
        public static Task<PdfDocument> LoadAsync(Stream stream, PdfLoadOptions? options = null, CancellationToken cancellationToken = default)
            => PdfDocument.LoadAsync(stream, PdfiumEngine.Shared, options, cancellationToken);
    }
}
