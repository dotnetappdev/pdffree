using System;
using System.Runtime.InteropServices;

namespace FreePdf.Pdfium.Interop
{
    /// <summary>
    /// Minimal PDFium bindings. PDFium's "unsigned long" is 32-bit on Windows and pointer-sized elsewhere,
    /// so the few functions that use it have two declarations.
    /// </summary>
    internal static unsafe class NativeMethods
    {
        private const string Lib = "pdfium";

        public const int FPDFBitmap_BGRA = 4;
        public const int FPDF_ANNOT = 0x01;

        public const uint FPDF_ERR_SUCCESS = 0;
        public const uint FPDF_ERR_FILE = 2;
        public const uint FPDF_ERR_FORMAT = 3;
        public const uint FPDF_ERR_PASSWORD = 4;
        public const uint FPDF_ERR_SECURITY = 5;

        private static readonly bool IsWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern void FPDF_InitLibrary();

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi, BestFitMapping = false)]
        public static extern IntPtr FPDF_LoadMemDocument(IntPtr data, int size, [MarshalAs(UnmanagedType.LPStr)] string? password);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern void FPDF_CloseDocument(IntPtr document);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int FPDF_GetPageCount(IntPtr document);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int FPDF_GetPageSizeByIndex(IntPtr document, int pageIndex, out double width, out double height);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr FPDF_LoadPage(IntPtr document, int pageIndex);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern void FPDF_ClosePage(IntPtr page);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr FPDFBitmap_CreateEx(int width, int height, int format, IntPtr firstScan, int stride);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern void FPDFBitmap_Destroy(IntPtr bitmap);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr FPDFText_LoadPage(IntPtr page);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern void FPDFText_ClosePage(IntPtr textPage);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int FPDFText_CountChars(IntPtr textPage);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        public static extern int FPDFText_GetText(IntPtr textPage, int startIndex, int count, char* result);

        [DllImport(Lib, EntryPoint = "FPDF_GetLastError", CallingConvention = CallingConvention.Cdecl)]
        private static extern uint GetLastError32();

        [DllImport(Lib, EntryPoint = "FPDF_GetLastError", CallingConvention = CallingConvention.Cdecl)]
        private static extern UIntPtr GetLastErrorPtr();

        [DllImport(Lib, EntryPoint = "FPDF_GetMetaText", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi, BestFitMapping = false)]
        private static extern uint GetMetaText32(IntPtr document, [MarshalAs(UnmanagedType.LPStr)] string tag, void* buffer, uint length);

        [DllImport(Lib, EntryPoint = "FPDF_GetMetaText", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi, BestFitMapping = false)]
        private static extern UIntPtr GetMetaTextPtr(IntPtr document, [MarshalAs(UnmanagedType.LPStr)] string tag, void* buffer, UIntPtr length);

        public static uint FPDF_GetLastError() => IsWindows ? GetLastError32() : (uint)GetLastErrorPtr().ToUInt64();

        /// <summary>Reads a document-information entry (Title, Author, ...). Returns an empty string when absent.</summary>
        public static string GetMetaText(IntPtr document, string tag)
        {
            // First call returns the byte length of the UTF-16LE value including the terminator.
            ulong bytes = IsWindows
                ? GetMetaText32(document, tag, null, 0)
                : GetMetaTextPtr(document, tag, null, UIntPtr.Zero).ToUInt64();
            if (bytes <= 2 || bytes > int.MaxValue)
            {
                return string.Empty;
            }

            var chars = new char[(int)(bytes / 2)];
            fixed (char* p = chars)
            {
                if (IsWindows)
                {
                    GetMetaText32(document, tag, p, (uint)bytes);
                }
                else
                {
                    GetMetaTextPtr(document, tag, p, new UIntPtr(bytes));
                }
            }

            return new string(chars, 0, chars.Length - 1);
        }
    }
}
