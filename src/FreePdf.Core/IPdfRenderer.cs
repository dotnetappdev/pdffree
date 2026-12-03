using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FreePdf
{
    /// <summary>Turns a page into an encoded image.</summary>
    public interface IPdfRenderer
    {
        /// <summary>Renders <paramref name="page"/> and writes the encoded image to <paramref name="output"/>.</summary>
        void RenderPage(PdfPage page, Stream output, RenderOptions? options = null);

        /// <summary>Asynchronous form of <see cref="RenderPage"/>.</summary>
        Task RenderPageAsync(PdfPage page, Stream output, RenderOptions? options = null, CancellationToken cancellationToken = default);
    }
}
