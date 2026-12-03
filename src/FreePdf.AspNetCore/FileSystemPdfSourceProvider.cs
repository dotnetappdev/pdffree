using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FreePdf.AspNetCore
{
    /// <summary>Serves "{id}.pdf" files from one folder. Ids with path characters are rejected.</summary>
    public sealed class FileSystemPdfSourceProvider : IPdfSourceProvider
    {
        private readonly string _root;

        /// <summary>Creates a provider for <paramref name="rootFolder"/>.</summary>
        public FileSystemPdfSourceProvider(string rootFolder)
        {
            _root = Path.GetFullPath(rootFolder ?? throw new ArgumentNullException(nameof(rootFolder)));
        }

        /// <inheritdoc />
        public Task<Stream?> OpenAsync(string id, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains("..", StringComparison.Ordinal))
            {
                return Task.FromResult<Stream?>(null);
            }

            var path = Path.GetFullPath(Path.Combine(_root, id + ".pdf"));
            if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal) || !File.Exists(path))
            {
                return Task.FromResult<Stream?>(null);
            }

            return Task.FromResult<Stream?>(File.OpenRead(path));
        }
    }
}
