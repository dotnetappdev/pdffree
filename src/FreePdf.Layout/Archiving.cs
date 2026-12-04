using System;

namespace FreePdf.Layout
{
    /// <summary>The PDF/A (ISO 19005) level to write. Both are level B: the page looks the same in years to come.</summary>
    public enum PdfAConformance
    {
        /// <summary>PDF/A-2b (ISO 19005-2). Attachments are not allowed.</summary>
        PdfA2B,

        /// <summary>PDF/A-3b (ISO 19005-3): PDF/A-2b plus attachments of any type, as e-invoices (ZUGFeRD, Factur-X) need.</summary>
        PdfA3B,
    }

    /// <summary>How an attachment relates to the document (PDF/A-3 <c>/AFRelationship</c>).</summary>
    public enum AttachmentRelationship
    {
        /// <summary>Data the document was made from or that goes with it, such as a spreadsheet.</summary>
        Data,

        /// <summary>The original the document was converted from.</summary>
        Source,

        /// <summary>Another representation of the same content, such as an e-invoice's XML.</summary>
        Alternative,

        /// <summary>Supplementary material.</summary>
        Supplement,

        /// <summary>No stated relationship.</summary>
        Unspecified,
    }

    /// <summary>A file embedded in the PDF.</summary>
    internal sealed class Attachment
    {
        public Attachment(string fileName, byte[] content, string mimeType, string? description, AttachmentRelationship relationship, DateTimeOffset? modified)
        {
            FileName = fileName;
            Content = content;
            MimeType = mimeType;
            Description = description;
            Relationship = relationship;
            Modified = modified;
        }

        public string FileName { get; }

        public byte[] Content { get; }

        public string MimeType { get; }

        public string? Description { get; }

        public AttachmentRelationship Relationship { get; }

        public DateTimeOffset? Modified { get; }
    }
}
