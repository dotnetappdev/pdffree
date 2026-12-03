using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FreePdf.Engine;

namespace FreePdf
{
    /// <summary>An open PDF document. Dispose it when finished. Instances are safe to use from several threads.</summary>
    public sealed class PdfDocument : IDisposable
    {
        private readonly IPdfEngineDocument _inner;
        private readonly object _gate = new object();
        private readonly PdfPage?[] _pages;
        private PdfMetadata? _metadata;
        private bool _disposed;

        private PdfDocument(IPdfEngineDocument inner)
        {
            _inner = inner;
            _pages = new PdfPage?[inner.PageCount];
        }

        /// <summary>Number of pages.</summary>
        public int PageCount => _pages.Length;

        /// <summary>Document metadata.</summary>
        public PdfMetadata Metadata
        {
            get
            {
                lock (_gate)
                {
                    ThrowIfDisposed();
                    return _metadata ??= _inner.GetMetadata();
                }
            }
        }

        /// <summary>Opens a document from bytes.</summary>
        /// <exception cref="PdfFormatException">The data is not a readable PDF.</exception>
        public static PdfDocument Load(byte[] data, IPdfEngine engine, PdfLoadOptions? options = null)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (engine is null)
            {
                throw new ArgumentNullException(nameof(engine));
            }

            options ??= new PdfLoadOptions();
            if (data.LongLength > options.MaxInputBytes)
            {
                throw new PdfFormatException($"The document is larger than the {options.MaxInputBytes}-byte limit.");
            }

            if (data.Length < 8)
            {
                throw new PdfFormatException("The data is too short to be a PDF.");
            }

            return new PdfDocument(engine.Open(data, options.Password));
        }

        /// <summary>Opens a document from a stream. The stream is read to the end and can be closed afterwards.</summary>
        public static PdfDocument Load(Stream stream, IPdfEngine engine, PdfLoadOptions? options = null)
        {
            if (stream is null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            options ??= new PdfLoadOptions();
            return Load(ReadAll(stream, options.MaxInputBytes), engine, options);
        }

        /// <summary>Opens a document from a stream, reading it asynchronously.</summary>
        public static async Task<PdfDocument> LoadAsync(Stream stream, IPdfEngine engine, PdfLoadOptions? options = null, CancellationToken cancellationToken = default)
        {
            if (stream is null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            options ??= new PdfLoadOptions();
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, 0, chunk.Length, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > options.MaxInputBytes)
                {
                    throw new PdfFormatException($"The document is larger than the {options.MaxInputBytes}-byte limit.");
                }

                buffer.Write(chunk, 0, read);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Load(buffer.ToArray(), engine, options);
        }

        /// <summary>Gets a page by zero-based index.</summary>
        public PdfPage GetPage(int index)
        {
            if (index < 0 || index >= _pages.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, $"Page index must be between 0 and {_pages.Length - 1}.");
            }

            lock (_gate)
            {
                ThrowIfDisposed();
                return _pages[index] ??= new PdfPage(this, index, _inner.GetPageSize(index));
            }
        }

        /// <summary>Releases the native document.</summary>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _inner.Dispose();
            }
        }

        internal string ExtractText(int index)
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                return _inner.ExtractText(index);
            }
        }

        internal void Render(int index, PixelBuffer target, PdfColor background, bool annotations)
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                _inner.RenderPage(index, target, background, annotations);
            }
        }

        private static byte[] ReadAll(Stream stream, long limit)
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (buffer.Length + read > limit)
                {
                    throw new PdfFormatException($"The document is larger than the {limit}-byte limit.");
                }

                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(PdfDocument));
            }
        }
    }
}
