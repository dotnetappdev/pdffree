using System;

namespace FreePdf.Layout
{
    /// <summary>The cipher a password-protected PDF is encrypted with (the PDF standard security handler).</summary>
    public enum PdfEncryption
    {
        /// <summary>
        /// AES with a 256-bit key (PDF 2.0, security handler revision 6). Opens in Adobe Acrobat and Reader X
        /// and later, and in current browsers and viewers. The recommended choice.
        /// </summary>
        Aes256,

        /// <summary>
        /// AES with a 128-bit key (PDF 1.6, revision 4), for older readers. Its password check is weaker than
        /// <see cref="Aes256"/>'s, so use it only when a reader cannot open AES-256 files.
        /// </summary>
        Aes128,
    }

    /// <summary>
    /// What someone who opens the PDF with the user password may do. Someone with the owner password may do
    /// everything. Viewers are trusted to honour these flags: they are a request, not a lock.
    /// </summary>
    [Flags]
    public enum PdfPermissions
    {
        /// <summary>Nothing beyond viewing the pages.</summary>
        None = 0,

        /// <summary>Print the document (at low quality unless <see cref="PrintHighQuality"/> is also given).</summary>
        Print = 1 << 2,

        /// <summary>Change the document's contents.</summary>
        Modify = 1 << 3,

        /// <summary>Copy or extract text and images.</summary>
        CopyContent = 1 << 4,

        /// <summary>Add or change comments and fill in form fields.</summary>
        Annotate = 1 << 5,

        /// <summary>Fill in form fields, even when <see cref="Annotate"/> is not given.</summary>
        FillForms = 1 << 8,

        /// <summary>Extract text and images for accessibility, such as screen readers.</summary>
        Accessibility = 1 << 9,

        /// <summary>Insert, rotate or delete pages and create bookmarks and thumbnails.</summary>
        Assemble = 1 << 10,

        /// <summary>Print at full quality.</summary>
        PrintHighQuality = 1 << 11,

        /// <summary>Everything.</summary>
        All = Print | Modify | CopyContent | Annotate | FillForms | Accessibility | Assemble | PrintHighQuality,
    }

    /// <summary>The passwords, permissions and cipher of an encrypted PDF.</summary>
    internal sealed class EncryptionSettings
    {
        public EncryptionSettings(string userPassword, string? ownerPassword, PdfPermissions permissions, PdfEncryption algorithm)
        {
            UserPassword = userPassword;
            OwnerPassword = ownerPassword;
            Permissions = permissions;
            Algorithm = algorithm;
        }

        public string UserPassword { get; }

        public string? OwnerPassword { get; }

        public PdfPermissions Permissions { get; }

        public PdfEncryption Algorithm { get; }
    }
}
