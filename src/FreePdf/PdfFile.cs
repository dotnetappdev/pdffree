using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FreePdf.Skia;

namespace FreePdf
{
    /// <summary>Opens documents with FreePdf's own engine.</summary>
    public static class PdfFile
    {
        /// <summary>Opens a document from a stream.</summary>
        public static PdfDocument Load(Stream stream, PdfLoadOptions? options = null)
            => PdfDocument.Load(stream, FreePdfEngine.Shared, options);

        /// <summary>Opens a document from bytes.</summary>
        public static PdfDocument Load(byte[] data, PdfLoadOptions? options = null)
            => PdfDocument.Load(data, FreePdfEngine.Shared, options);

        /// <summary>Opens a document from a file path.</summary>
        public static PdfDocument Load(string path, PdfLoadOptions? options = null)
            => PdfDocument.Load(File.ReadAllBytes(path), FreePdfEngine.Shared, options);

        /// <summary>Opens a document from a stream asynchronously.</summary>
        public static Task<PdfDocument> LoadAsync(Stream stream, PdfLoadOptions? options = null, CancellationToken cancellationToken = default)
            => PdfDocument.LoadAsync(stream, FreePdfEngine.Shared, options, cancellationToken);
    }
}
