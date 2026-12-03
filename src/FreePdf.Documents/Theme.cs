using System;
using FreePdf.Layout;
using Layout = FreePdf.Layout;

namespace FreePdf.Documents
{
    /// <summary>How a business document looks: colours, font, page size and logo.</summary>
    public sealed class DocumentTheme
    {
        internal PdfColor AccentColor { get; private set; } = PdfColor.FromHex("#1F4E79");

        internal PdfColor TextColor { get; private set; } = PdfColor.FromHex("#222222");

        internal PdfColor MutedColor { get; private set; } = PdfColor.FromHex("#6B7280");

        internal PdfColor LineColor { get; private set; } = PdfColor.FromHex("#D1D5DB");

        internal PdfColor StripeColor { get; private set; } = PdfColor.FromHex("#F3F4F6");

        internal string Family { get; private set; } = FontManager.Sans;

        internal double Size { get; private set; } = 9.5;

        internal PageSize Page { get; private set; } = Layout.PageSize.A4;

        internal double MarginPoints { get; private set; } = 15 * 72 / 25.4;

        internal bool Stripes { get; private set; } = true;

        /// <summary>The colour for titles, the table header and the total.</summary>
        public DocumentTheme Accent(string hex)
        {
            AccentColor = PdfColor.FromHex(hex);
            return this;
        }

        /// <summary>The main text colour.</summary>
        public DocumentTheme Text(string hex)
        {
            TextColor = PdfColor.FromHex(hex);
            return this;
        }

        /// <summary>The colour for labels and secondary text.</summary>
        public DocumentTheme Muted(string hex)
        {
            MutedColor = PdfColor.FromHex(hex);
            return this;
        }

        /// <summary>The colour of rules and borders.</summary>
        public DocumentTheme Lines(string hex)
        {
            LineColor = PdfColor.FromHex(hex);
            return this;
        }

        /// <summary>Shade every other table row (default on).</summary>
        public DocumentTheme StripedRows(bool striped = true, string hex = "#F3F4F6")
        {
            Stripes = striped;
            StripeColor = PdfColor.FromHex(hex);
            return this;
        }

        /// <summary>The font family (default <see cref="FontManager.Sans"/>); register custom fonts with <see cref="FontManager"/>.</summary>
        public DocumentTheme Font(string family, double size = 9.5)
        {
            Family = family ?? throw new ArgumentNullException(nameof(family));
            Size = size > 0 ? size : throw new ArgumentOutOfRangeException(nameof(size));
            return this;
        }

        /// <summary>The page size (default A4; use <see cref="PageSize.Letter"/> in North America).</summary>
        public DocumentTheme PageSize(Layout.PageSize size)
        {
            Page = size;
            return this;
        }

        /// <summary>The page margin on all sides (default 15 mm).</summary>
        public DocumentTheme Margin(double value, Unit unit = Unit.Millimetre)
        {
            MarginPoints = unit switch
            {
                Unit.Millimetre => value * 72 / 25.4,
                Unit.Centimetre => value * 72 / 2.54,
                Unit.Inch => value * 72,
                _ => value,
            };
            return this;
        }

        internal TextStyle Base(TextStyle s) => s.FontFamily(Family).FontSize(Size).FontColor(TextColor);
    }
}
