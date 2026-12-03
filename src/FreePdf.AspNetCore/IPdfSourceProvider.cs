using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FreePdf.AspNetCore
{
    /// <summary>
    /// Finds the PDF for an id used in a FreePdf URL. Implement this to load from disk, a database or blob storage,
    /// and check the current user may see it. Return null for "not found".
    /// </summary>
    public interface IPdfSourceProvider
    {
        /// <summary>Opens the PDF with the given id, or returns null.</summary>
        Task<Stream?> OpenAsync(string id, CancellationToken cancellationToken);
    }
}
