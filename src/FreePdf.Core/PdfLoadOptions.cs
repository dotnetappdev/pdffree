namespace FreePdf
{
    /// <summary>Options for opening a document.</summary>
    public sealed class PdfLoadOptions
    {
        /// <summary>Password for encrypted documents, or null.</summary>
        public string? Password { get; set; }

        /// <summary>Upper limit on the input size in bytes. Default 512 MiB.</summary>
        public long MaxInputBytes { get; set; } = 512L * 1024 * 1024;
    }
}
