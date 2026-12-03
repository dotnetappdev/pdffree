using System;

namespace FreePdf.Layout
{
    /// <summary>How text looks. Immutable: every method returns a new style.</summary>
    /// <remarks>
    /// Properties left unset are inherited from the enclosing default style (the page's, the
    /// document's, or one set with <c>DefaultTextStyle</c> on a container).
    /// </remarks>
    public sealed class TextStyle
    {
        /// <summary>A style with nothing set.</summary>
        public static TextStyle Default { get; } = new TextStyle();

        internal static TextStyle Base { get; } = new TextStyle
        {
            Family = FontManager.Sans,
            Size = 11,
            IsBold = false,
            IsItalic = false,
            ForeColor = PdfColor.Black,
            LineHeightFactor = 1.2,
            IsUnderline = false,
            IsStrikethrough = false,
        };

        internal string? Family { get; private set; }

        internal double? Size { get; private set; }

        internal bool? IsBold { get; private set; }

        internal bool? IsItalic { get; private set; }

        internal PdfColor? ForeColor { get; private set; }

        internal PdfColor? Highlight { get; private set; }

        internal double? LineHeightFactor { get; private set; }

        internal bool? IsUnderline { get; private set; }

        internal bool? IsStrikethrough { get; private set; }

        /// <summary>The font family: <see cref="FontManager.Sans"/>, <see cref="FontManager.Serif"/>, <see cref="FontManager.Mono"/> or a registered family.</summary>
        public TextStyle FontFamily(string family) => With(s => s.Family = family ?? throw new ArgumentNullException(nameof(family)));

        /// <summary>The font size in points.</summary>
        public TextStyle FontSize(double size) => size > 0 && size < 10000
            ? With(s => s.Size = size)
            : throw new ArgumentOutOfRangeException(nameof(size), "The font size must be positive.");

        /// <summary>Bold (or not).</summary>
        public TextStyle Bold(bool value = true) => With(s => s.IsBold = value);

        /// <summary>Italic (or not).</summary>
        public TextStyle Italic(bool value = true) => With(s => s.IsItalic = value);

        /// <summary>The text colour.</summary>
        public TextStyle FontColor(PdfColor color) => With(s => s.ForeColor = color);

        /// <summary>The text colour as hex, such as <c>#333333</c>.</summary>
        public TextStyle FontColor(string hex) => FontColor(PdfColor.FromHex(hex));

        /// <summary>A background colour behind the text.</summary>
        public TextStyle BackgroundColor(PdfColor color) => With(s => s.Highlight = color);

        /// <summary>A background colour behind the text, as hex.</summary>
        public TextStyle BackgroundColor(string hex) => BackgroundColor(PdfColor.FromHex(hex));

        /// <summary>Line height as a multiple of the font size (default 1.2).</summary>
        public TextStyle LineHeight(double factor) => factor > 0
            ? With(s => s.LineHeightFactor = factor)
            : throw new ArgumentOutOfRangeException(nameof(factor), "The line height must be positive.");

        /// <summary>Underlined (or not).</summary>
        public TextStyle Underline(bool value = true) => With(s => s.IsUnderline = value);

        /// <summary>Struck through (or not).</summary>
        public TextStyle Strikethrough(bool value = true) => With(s => s.IsStrikethrough = value);

        /// <summary>This style with every unset property taken from <paramref name="parent"/>.</summary>
        internal TextStyle InheritFrom(TextStyle parent) => new TextStyle
        {
            Family = Family ?? parent.Family,
            Size = Size ?? parent.Size,
            IsBold = IsBold ?? parent.IsBold,
            IsItalic = IsItalic ?? parent.IsItalic,
            ForeColor = ForeColor ?? parent.ForeColor,
            Highlight = Highlight ?? parent.Highlight,
            LineHeightFactor = LineHeightFactor ?? parent.LineHeightFactor,
            IsUnderline = IsUnderline ?? parent.IsUnderline,
            IsStrikethrough = IsStrikethrough ?? parent.IsStrikethrough,
        };

        private TextStyle With(Action<TextStyle> change)
        {
            var copy = (TextStyle)MemberwiseClone();
            change(copy);
            return copy;
        }
    }
}
