using System;
using System.Collections.Generic;
using System.IO;
using FreePdf.Layout.Elements;
using FreePdf.Layout.Writing;

namespace FreePdf.Layout
{
    /// <summary>
    /// A document described in code. Build one with <see cref="Create"/>, then call
    /// <see cref="GeneratePdf()"/>. A document can be generated any number of times.
    /// </summary>
    /// <example>
    /// <code>
    /// var pdf = Document.Create(doc => doc
    ///     .Title("Hello")
    ///     .Page(page =>
    ///     {
    ///         page.Size(PageSize.A4).Margin(2, Unit.Centimetre);
    ///         page.Header().Text("My report").FontSize(20).Bold();
    ///         page.Content().Column(col =>
    ///         {
    ///             col.Spacing(8);
    ///             col.Item().Text("First paragraph.");
    ///             col.Item().Text("Second paragraph.");
    ///         });
    ///         page.Footer().Text(t => { t.AlignCenter(); t.CurrentPageNumber(); t.Span(" / "); t.TotalPages(); });
    ///     }))
    ///     .GeneratePdf();
    /// </code>
    /// </example>
    public sealed class Document
    {
        private readonly DocumentDescriptor _descriptor;

        private Document(DocumentDescriptor descriptor) => _descriptor = descriptor;

        /// <summary>Describes a document.</summary>
        public static Document Create(Action<DocumentDescriptor> compose)
        {
            if (compose == null)
            {
                throw new ArgumentNullException(nameof(compose));
            }

            var descriptor = new DocumentDescriptor();
            compose(descriptor);
            return new Document(descriptor);
        }

        /// <summary>Lays the document out and returns the PDF file.</summary>
        /// <exception cref="DocumentLayoutException">Some content cannot fit on a page.</exception>
        public byte[] GeneratePdf()
        {
            using var ms = new MemoryStream();
            GeneratePdf(ms);
            return ms.ToArray();
        }

        /// <summary>Lays the document out and writes the PDF file to a stream.</summary>
        /// <inheritdoc cref="GeneratePdf()"/>
        public void GeneratePdf(Stream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            var pages = DocumentLayout.Run(_descriptor);
            PdfDocumentWriter.Write(_descriptor, pages, output);
        }

        /// <summary>Lays the document out and saves the PDF file.</summary>
        /// <inheritdoc cref="GeneratePdf()"/>
        public void GeneratePdf(string path)
        {
            using var file = File.Create(path);
            GeneratePdf(file);
        }

        /// <summary>The number of pages the document lays out to.</summary>
        public int CountPages() => DocumentLayout.Run(_descriptor).Count;
    }

    /// <summary>Thrown when content cannot be placed, for example an element taller than an empty page.</summary>
    public sealed class DocumentLayoutException : Exception
    {
        /// <summary>Creates the exception.</summary>
        public DocumentLayoutException(string message)
            : base(message)
        {
        }
    }

    /// <summary>Document-wide settings and its sections of pages.</summary>
    public sealed class DocumentDescriptor
    {
        internal List<PageDescriptor> Sections { get; } = new List<PageDescriptor>();

        internal TextStyle Style { get; private set; } = TextStyle.Base;

        internal string? TitleValue { get; private set; }

        internal string? AuthorValue { get; private set; }

        internal string? SubjectValue { get; private set; }

        internal string? KeywordsValue { get; private set; }

        internal string? CreatorValue { get; private set; }

        internal string? LanguageValue { get; private set; }

        internal DateTimeOffset? CreationDateValue { get; private set; }

        internal PdfAConformance? Conformance { get; private set; }

        internal EncryptionSettings? Encryption { get; private set; }

        internal List<Attachment> Attachments { get; } = new List<Attachment>();

        internal List<string> CustomXmpValue { get; } = new List<string>();

        /// <summary>The title shown by PDF viewers.</summary>
        public DocumentDescriptor Title(string title)
        {
            TitleValue = title;
            return this;
        }

        /// <summary>The author.</summary>
        public DocumentDescriptor Author(string author)
        {
            AuthorValue = author;
            return this;
        }

        /// <summary>The subject.</summary>
        public DocumentDescriptor Subject(string subject)
        {
            SubjectValue = subject;
            return this;
        }

        /// <summary>Keywords, comma-separated.</summary>
        public DocumentDescriptor Keywords(string keywords)
        {
            KeywordsValue = keywords;
            return this;
        }

        /// <summary>The application that created the content.</summary>
        public DocumentDescriptor Creator(string creator)
        {
            CreatorValue = creator;
            return this;
        }

        /// <summary>The document's language as a BCP 47 tag, such as <c>en-GB</c>; used by screen readers.</summary>
        public DocumentDescriptor Language(string language)
        {
            LanguageValue = language;
            return this;
        }

        /// <summary>The creation date stored in the file. Set it to make output byte-for-byte reproducible.</summary>
        public DocumentDescriptor CreationDate(DateTimeOffset date)
        {
            CreationDateValue = date;
            return this;
        }

        /// <summary>
        /// Writes PDF/A, the ISO standard for archiving: XMP metadata, an sRGB output intent and
        /// only embedded fonts. Some content is then refused, such as CMYK JPEG images.
        /// </summary>
        /// <param name="conformance">PDF/A-3b (the default) allows attachments; PDF/A-2b does not.</param>
        public DocumentDescriptor PdfA(PdfAConformance conformance = PdfAConformance.PdfA3B)
        {
            Conformance = conformance;
            return this;
        }

        /// <summary>
        /// Encrypts the PDF with the standard security handler, so it opens only with a password.
        /// </summary>
        /// <param name="userPassword">
        /// The password that opens the document. An empty string lets anyone open it, while the
        /// <paramref name="permissions"/> still apply.
        /// </param>
        /// <param name="ownerPassword">
        /// The password that opens it with every permission, to change or remove the protection. Null (the
        /// default) uses a random owner password nobody knows, so the restrictions cannot be lifted.
        /// </param>
        /// <param name="permissions">What someone with the user password may do (default: everything).</param>
        /// <param name="algorithm">The cipher (default: AES-256).</param>
        /// <remarks>
        /// PDF/A does not allow encryption, so this cannot be combined with <see cref="PdfA"/>. Encrypted files
        /// differ on every run, even with a fixed <see cref="CreationDate"/>, because each is given a new key.
        /// </remarks>
        /// <example>
        /// <code>
        /// d.Encrypt("open-sesame", "owner-secret", PdfPermissions.Print | PdfPermissions.PrintHighQuality);
        /// </code>
        /// </example>
        public DocumentDescriptor Encrypt(string userPassword, string? ownerPassword = null,
            PdfPermissions permissions = PdfPermissions.All, PdfEncryption algorithm = PdfEncryption.Aes256)
        {
            if (userPassword == null)
            {
                throw new ArgumentNullException(nameof(userPassword), "Give a user password, or an empty string to open without one.");
            }

            if ((permissions & ~PdfPermissions.All) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(permissions), "Unknown permission flags.");
            }

            if (algorithm != PdfEncryption.Aes256 && algorithm != PdfEncryption.Aes128)
            {
                throw new ArgumentOutOfRangeException(nameof(algorithm));
            }

            if (algorithm == PdfEncryption.Aes128 && (!IsLatin1(userPassword) || !IsLatin1(ownerPassword)))
            {
                throw new ArgumentException("AES-128 passwords can only use Latin-1 characters; use AES-256 for others.", nameof(algorithm));
            }

            if (ownerPassword != null && ownerPassword.Length == 0)
            {
                throw new ArgumentException("The owner password cannot be empty; pass null for a random one.", nameof(ownerPassword));
            }

            Encryption = new EncryptionSettings(userPassword, ownerPassword, permissions, algorithm);
            return this;
        }

        private static bool IsLatin1(string? text)
        {
            foreach (var c in text ?? string.Empty)
            {
                if (c > 0xFF)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Embeds a file, listed in viewers' attachment panels. In PDF/A-3 it is also tied to the
        /// document with <paramref name="relationship"/>.
        /// </summary>
        /// <param name="fileName">The name shown for the file, such as <c>data.csv</c>.</param>
        /// <param name="content">The file's bytes.</param>
        /// <param name="mimeType">Its media type, such as <c>text/csv</c>.</param>
        /// <param name="description">An optional description.</param>
        /// <param name="relationship">How the file relates to the document.</param>
        /// <param name="modified">The file's modification date (default: the document's creation date).</param>
        public DocumentDescriptor Attach(string fileName, byte[] content, string mimeType = "application/octet-stream",
            string? description = null, AttachmentRelationship relationship = AttachmentRelationship.Data, DateTimeOffset? modified = null)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                throw new ArgumentException("An attachment needs a file name.", nameof(fileName));
            }

            if (string.IsNullOrWhiteSpace(mimeType) || mimeType.IndexOf('/') <= 0)
            {
                throw new ArgumentException("Give a media type such as text/xml.", nameof(mimeType));
            }

            if (Attachments.Exists(a => string.Equals(a.FileName, fileName, StringComparison.Ordinal)))
            {
                throw new ArgumentException($"There is already an attachment named '{fileName}'.", nameof(fileName));
            }

            Attachments.Add(new Attachment(fileName, content ?? throw new ArgumentNullException(nameof(content)), mimeType, description, relationship, modified));
            return this;
        }

        /// <summary>
        /// Adds <c>rdf:Description</c> elements to the XMP metadata written in PDF/A mode, for
        /// standards that need their own properties (Factur-X uses this). The XML is written as given.
        /// </summary>
        /// <param name="rdfDescriptions">One or more complete <c>rdf:Description</c> elements.</param>
        public DocumentDescriptor CustomXmp(string rdfDescriptions)
        {
            CustomXmpValue.Add(rdfDescriptions ?? throw new ArgumentNullException(nameof(rdfDescriptions)));
            return this;
        }

        /// <summary>The text style every page starts from (default: 11pt Liberation Sans, black).</summary>
        public DocumentDescriptor DefaultTextStyle(Func<TextStyle, TextStyle> style)
        {
            Style = (style ?? throw new ArgumentNullException(nameof(style)))(TextStyle.Default).InheritFrom(Style);
            return this;
        }

        /// <summary>
        /// Adds a section: a page template whose content flows over as many pages as it needs. Each
        /// section starts on a new page.
        /// </summary>
        public DocumentDescriptor Page(Action<PageDescriptor> page)
        {
            var descriptor = new PageDescriptor();
            (page ?? throw new ArgumentNullException(nameof(page)))(descriptor);
            Sections.Add(descriptor);
            return this;
        }
    }

    /// <summary>A page template: size, margins, header, content and footer.</summary>
    public sealed class PageDescriptor
    {
        internal PageSize SizeValue { get; private set; } = PageSize.A4;

        internal double Left { get; private set; } = 50;

        internal double Top { get; private set; } = 50;

        internal double Right { get; private set; } = 50;

        internal double Bottom { get; private set; } = 50;

        internal PdfColor? Color { get; private set; }

        internal Func<TextStyle, TextStyle>? Style { get; private set; }

        internal Container HeaderSlot { get; } = new Container();

        internal Container ContentSlot { get; } = new Container();

        internal Container FooterSlot { get; } = new Container();

        internal Container BackgroundSlot { get; } = new Container();

        internal Container ForegroundSlot { get; } = new Container();

        /// <summary>The page size (default A4).</summary>
        public PageDescriptor Size(PageSize size)
        {
            SizeValue = size;
            return this;
        }

        /// <summary>The page size.</summary>
        public PageDescriptor Size(double width, double height, Unit unit = Unit.Point) => Size(new PageSize(width, height, unit));

        /// <summary>All four margins (default 50pt).</summary>
        public PageDescriptor Margin(double all, Unit unit = Unit.Point)
        {
            Left = Top = Right = Bottom = all.NonNegative(unit, nameof(all));
            return this;
        }

        /// <summary>Left and right margins.</summary>
        public PageDescriptor MarginHorizontal(double value, Unit unit = Unit.Point)
        {
            Left = Right = value.NonNegative(unit, nameof(value));
            return this;
        }

        /// <summary>Top and bottom margins.</summary>
        public PageDescriptor MarginVertical(double value, Unit unit = Unit.Point)
        {
            Top = Bottom = value.NonNegative(unit, nameof(value));
            return this;
        }

        /// <summary>The left margin.</summary>
        public PageDescriptor MarginLeft(double value, Unit unit = Unit.Point)
        {
            Left = value.NonNegative(unit, nameof(value));
            return this;
        }

        /// <summary>The top margin.</summary>
        public PageDescriptor MarginTop(double value, Unit unit = Unit.Point)
        {
            Top = value.NonNegative(unit, nameof(value));
            return this;
        }

        /// <summary>The right margin.</summary>
        public PageDescriptor MarginRight(double value, Unit unit = Unit.Point)
        {
            Right = value.NonNegative(unit, nameof(value));
            return this;
        }

        /// <summary>The bottom margin.</summary>
        public PageDescriptor MarginBottom(double value, Unit unit = Unit.Point)
        {
            Bottom = value.NonNegative(unit, nameof(value));
            return this;
        }

        /// <summary>Fills the whole page with a colour.</summary>
        public PageDescriptor PageColor(PdfColor color)
        {
            Color = color;
            return this;
        }

        /// <summary>Fills the whole page with a hex colour.</summary>
        public PageDescriptor PageColor(string hex) => PageColor(PdfColor.FromHex(hex));

        /// <summary>The text style for this section, on top of the document's.</summary>
        public PageDescriptor DefaultTextStyle(Func<TextStyle, TextStyle> style)
        {
            Style = style ?? throw new ArgumentNullException(nameof(style));
            return this;
        }

        /// <summary>Repeated at the top of every page, inside the margins.</summary>
        public IContainer Header() => HeaderSlot;

        /// <summary>The main content, which flows from page to page.</summary>
        public IContainer Content() => ContentSlot;

        /// <summary>Repeated at the bottom of every page, inside the margins.</summary>
        public IContainer Footer() => FooterSlot;

        /// <summary>Drawn behind everything on every page, over the whole page (ignoring margins).</summary>
        public IContainer Background() => BackgroundSlot;

        /// <summary>Drawn in front of everything on every page, over the whole page; useful for watermarks.</summary>
        public IContainer Foreground() => ForegroundSlot;
    }
}
