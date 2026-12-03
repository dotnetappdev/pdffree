using System;
using System.Runtime.InteropServices;
using FreePdf.Engine;
using FreePdf.Pdfium.Interop;

namespace FreePdf.Pdfium
{
    internal sealed unsafe class PdfiumDocument : IPdfEngineDocument
    {
        private IntPtr _document;
        private IntPtr _data;

        private PdfiumDocument(IntPtr document, IntPtr data, int pageCount)
        {
            _document = document;
            _data = data;
            PageCount = pageCount;
        }

        ~PdfiumDocument()
        {
            lock (PdfiumEngine.NativeLock)
            {
                Release();
            }
        }

        public int PageCount { get; }

        // Caller holds PdfiumEngine.NativeLock.
        public static PdfiumDocument Open(byte[] data, string? password)
        {
            // PDFium reads the buffer lazily for the document's whole lifetime, so it lives in unmanaged memory.
            var buffer = Marshal.AllocHGlobal(data.Length);
            Marshal.Copy(data, 0, buffer, data.Length);

            var document = NativeMethods.FPDF_LoadMemDocument(buffer, data.Length, password);
            if (document == IntPtr.Zero)
            {
                var error = NativeMethods.FPDF_GetLastError();
                Marshal.FreeHGlobal(buffer);
                switch (error)
                {
                    case NativeMethods.FPDF_ERR_PASSWORD:
                        throw new PdfPasswordException(password is null
                            ? "The document is encrypted and needs a password."
                            : "The password is incorrect.");
                    case NativeMethods.FPDF_ERR_SECURITY:
                        throw new PdfFormatException("The document uses an unsupported security handler.");
                    default:
                        throw new PdfFormatException($"The data is not a readable PDF (PDFium error {error}).");
                }
            }

            var pageCount = NativeMethods.FPDF_GetPageCount(document);
            return new PdfiumDocument(document, buffer, Math.Max(0, pageCount));
        }

        public PdfMetadata GetMetadata()
        {
            lock (PdfiumEngine.NativeLock)
            {
                ThrowIfDisposed();
                return new PdfMetadata(
                    NativeMethods.GetMetaText(_document, "Title"),
                    NativeMethods.GetMetaText(_document, "Author"),
                    NativeMethods.GetMetaText(_document, "Subject"),
                    NativeMethods.GetMetaText(_document, "Keywords"),
                    NativeMethods.GetMetaText(_document, "Creator"),
                    NativeMethods.GetMetaText(_document, "Producer"));
            }
        }

        public PdfSize GetPageSize(int pageIndex)
        {
            lock (PdfiumEngine.NativeLock)
            {
                ThrowIfDisposed();
                if (NativeMethods.FPDF_GetPageSizeByIndex(_document, pageIndex, out var w, out var h) == 0)
                {
                    throw new PdfFormatException($"Page {pageIndex} could not be read.");
                }

                return new PdfSize(w, h);
            }
        }

        public string ExtractText(int pageIndex)
        {
            lock (PdfiumEngine.NativeLock)
            {
                ThrowIfDisposed();
                var page = LoadPage(pageIndex);
                try
                {
                    var text = NativeMethods.FPDFText_LoadPage(page);
                    if (text == IntPtr.Zero)
                    {
                        return string.Empty;
                    }

                    try
                    {
                        var count = NativeMethods.FPDFText_CountChars(text);
                        if (count <= 0)
                        {
                            return string.Empty;
                        }

                        var chars = new char[count + 1];
                        int written;
                        fixed (char* p = chars)
                        {
                            written = NativeMethods.FPDFText_GetText(text, 0, count, p);
                        }

                        // "written" includes the terminating NUL.
                        return new string(chars, 0, Math.Max(0, Math.Min(written - 1, count)));
                    }
                    finally
                    {
                        NativeMethods.FPDFText_ClosePage(text);
                    }
                }
                finally
                {
                    NativeMethods.FPDF_ClosePage(page);
                }
            }
        }

        public void RenderPage(int pageIndex, PixelBuffer target, PdfColor background, bool renderAnnotations)
        {
            lock (PdfiumEngine.NativeLock)
            {
                ThrowIfDisposed();
                var page = LoadPage(pageIndex);
                try
                {
                    var bitmap = NativeMethods.FPDFBitmap_CreateEx(target.Width, target.Height, NativeMethods.FPDFBitmap_BGRA, target.Pixels, target.Stride);
                    if (bitmap == IntPtr.Zero)
                    {
                        throw new OutOfMemoryException("PDFium could not create the render bitmap.");
                    }

                    try
                    {
                        NativeMethods.FPDFBitmap_FillRect(bitmap, 0, 0, target.Width, target.Height, background.ToArgb());
                        var flags = renderAnnotations ? NativeMethods.FPDF_ANNOT : 0;
                        NativeMethods.FPDF_RenderPageBitmap(bitmap, page, 0, 0, target.Width, target.Height, 0, flags);
                    }
                    finally
                    {
                        NativeMethods.FPDFBitmap_Destroy(bitmap);
                    }
                }
                finally
                {
                    NativeMethods.FPDF_ClosePage(page);
                }
            }
        }

        public void Dispose()
        {
            lock (PdfiumEngine.NativeLock)
            {
                Release();
            }

            GC.SuppressFinalize(this);
        }

        private IntPtr LoadPage(int pageIndex)
        {
            var page = NativeMethods.FPDF_LoadPage(_document, pageIndex);
            if (page == IntPtr.Zero)
            {
                throw new PdfFormatException($"Page {pageIndex} could not be loaded.");
            }

            return page;
        }

        private void Release()
        {
            if (_document != IntPtr.Zero)
            {
                NativeMethods.FPDF_CloseDocument(_document);
                _document = IntPtr.Zero;
            }

            if (_data != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_data);
                _data = IntPtr.Zero;
            }
        }

        private void ThrowIfDisposed()
        {
            if (_document == IntPtr.Zero)
            {
                throw new ObjectDisposedException(nameof(PdfiumDocument));
            }
        }
    }
}
