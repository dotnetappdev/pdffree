using System;
using FreePdf.Engine;
using FreePdf.Pdfium.Interop;

namespace FreePdf.Pdfium
{
    /// <summary>
    /// <see cref="IPdfEngine"/> backed by Google's PDFium. PDFium is not thread-safe, so every call into it
    /// is serialised behind one process-wide lock; use several processes if you need parallel rendering.
    /// </summary>
    public sealed class PdfiumEngine : IPdfEngine
    {
        internal static readonly object NativeLock = new object();
        private static bool _initialised;

        /// <summary>The shared engine instance. The engine holds no per-instance state, so one is enough.</summary>
        public static PdfiumEngine Shared { get; } = new PdfiumEngine();

        /// <inheritdoc />
        public string Name => "PDFium";

        /// <inheritdoc />
        public IPdfEngineDocument Open(byte[] data, string? password)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            lock (NativeLock)
            {
                EnsureInitialised();
                return PdfiumDocument.Open(data, password);
            }
        }

        private static void EnsureInitialised()
        {
            if (_initialised)
            {
                return;
            }

            try
            {
                NativeMethods.FPDF_InitLibrary();
            }
            catch (DllNotFoundException ex)
            {
                throw new PlatformNotSupportedException(
                    "The native PDFium library could not be loaded. Make sure the app is built for a supported runtime (win/linux/osx, x64 or arm64).", ex);
            }

            _initialised = true;
        }
    }
}
