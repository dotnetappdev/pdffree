namespace FreePdf
{
    /// <summary>Document information dictionary entries. Missing values are empty strings.</summary>
    public sealed class PdfMetadata
    {
        /// <summary>Creates metadata.</summary>
        public PdfMetadata(string title, string author, string subject, string keywords, string creator, string producer)
        {
            Title = title ?? string.Empty;
            Author = author ?? string.Empty;
            Subject = subject ?? string.Empty;
            Keywords = keywords ?? string.Empty;
            Creator = creator ?? string.Empty;
            Producer = producer ?? string.Empty;
        }

        /// <summary>Empty metadata.</summary>
        public static PdfMetadata Empty { get; } = new PdfMetadata(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);

        /// <summary>Document title.</summary>
        public string Title { get; }

        /// <summary>Document author.</summary>
        public string Author { get; }

        /// <summary>Document subject.</summary>
        public string Subject { get; }

        /// <summary>Document keywords.</summary>
        public string Keywords { get; }

        /// <summary>Application that created the original document.</summary>
        public string Creator { get; }

        /// <summary>Application that produced the PDF.</summary>
        public string Producer { get; }
    }
}
