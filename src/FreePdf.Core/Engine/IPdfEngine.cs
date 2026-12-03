namespace FreePdf.Engine
{
    /// <summary>
    /// A PDF parser/rasteriser back end. Applications normally use a ready-made engine
    /// (for example <c>FreePdf.Pdfium.PdfiumEngine</c>); implement this to plug in another one.
    /// </summary>
    public interface IPdfEngine
    {
        /// <summary>Engine name, for diagnostics.</summary>
        string Name { get; }

        /// <summary>Opens a document. The engine may keep a reference to <paramref name="data"/>; callers must not change it.</summary>
        /// <exception cref="PdfFormatException">The data is not a readable PDF.</exception>
        /// <exception cref="PdfPasswordException">The password is missing or wrong.</exception>
        IPdfEngineDocument Open(byte[] data, string? password);
    }
}
