using System;
using System.Collections.Generic;
using FreePdf.Layout.Elements;

namespace FreePdf.Layout
{
    /// <summary>Builds a paragraph from spans.</summary>
    public sealed class TextDescriptor
    {
        private readonly TextElement _element;
        private TextStyle _paragraphStyle = TextStyle.Default;

        internal TextDescriptor(TextElement element) => _element = element;

        /// <summary>Adds text in its own style.</summary>
        public TextSpanDescriptor Span(string? text) => Add(new TextRun(text ?? string.Empty, _paragraphStyle));

        /// <summary>Adds text followed by a line break.</summary>
        public TextSpanDescriptor Line(string? text) => Span((text ?? string.Empty) + "\n");

        /// <summary>Adds an empty line.</summary>
        public void EmptyLine() => Span("\n");

        /// <summary>Adds the number of the page this text is on.</summary>
        public TextSpanDescriptor CurrentPageNumber() => Add(new TextRun(string.Empty, _paragraphStyle, RunKind.PageNumber));

        /// <summary>Adds the total number of pages in the document.</summary>
        public TextSpanDescriptor TotalPages() => Add(new TextRun(string.Empty, _paragraphStyle, RunKind.TotalPages));

        /// <summary>A style that spans added after this call start from.</summary>
        public TextDescriptor DefaultStyle(Func<TextStyle, TextStyle> style)
        {
            _paragraphStyle = (style ?? throw new ArgumentNullException(nameof(style)))(TextStyle.Default);
            return this;
        }

        /// <summary>Aligns lines to the left (the default).</summary>
        public TextDescriptor AlignLeft() => Align(TextAlignment.Left);

        /// <summary>Centres each line.</summary>
        public TextDescriptor AlignCenter() => Align(TextAlignment.Center);

        /// <summary>Aligns lines to the right.</summary>
        public TextDescriptor AlignRight() => Align(TextAlignment.Right);

        /// <summary>Justifies lines (except the last line of each paragraph).</summary>
        public TextDescriptor Justify() => Align(TextAlignment.Justify);

        /// <summary>Sets the alignment from a value, such as one chosen at run time.</summary>
        public TextDescriptor Align(TextAlignment alignment)
        {
            _element.Alignment = alignment;
            return this;
        }

        private TextSpanDescriptor Add(TextRun run)
        {
            _element.Runs.Add(run);
            return new TextSpanDescriptor(this, run);
        }
    }

    /// <summary>Styles one span of text. Alignment methods apply to the whole paragraph.</summary>
    public sealed class TextSpanDescriptor
    {
        private readonly TextDescriptor _paragraph;
        private readonly TextRun _run;

        internal TextSpanDescriptor(TextDescriptor paragraph, TextRun run)
        {
            _paragraph = paragraph;
            _run = run;
        }

        /// <summary>Applies a whole style; properties it sets replace the span's.</summary>
        public TextSpanDescriptor Style(TextStyle style) => Change(s => (style ?? throw new ArgumentNullException(nameof(style))).InheritFrom(s));

        /// <inheritdoc cref="TextStyle.FontFamily"/>
        public TextSpanDescriptor FontFamily(string family) => Change(s => s.FontFamily(family));

        /// <inheritdoc cref="TextStyle.FontSize"/>
        public TextSpanDescriptor FontSize(double size) => Change(s => s.FontSize(size));

        /// <inheritdoc cref="TextStyle.Bold"/>
        public TextSpanDescriptor Bold(bool value = true) => Change(s => s.Bold(value));

        /// <inheritdoc cref="TextStyle.Italic"/>
        public TextSpanDescriptor Italic(bool value = true) => Change(s => s.Italic(value));

        /// <inheritdoc cref="TextStyle.FontColor(PdfColor)"/>
        public TextSpanDescriptor FontColor(PdfColor color) => Change(s => s.FontColor(color));

        /// <inheritdoc cref="TextStyle.FontColor(string)"/>
        public TextSpanDescriptor FontColor(string hex) => Change(s => s.FontColor(hex));

        /// <inheritdoc cref="TextStyle.BackgroundColor(string)"/>
        public TextSpanDescriptor BackgroundColor(string hex) => Change(s => s.BackgroundColor(hex));

        /// <inheritdoc cref="TextStyle.LineHeight"/>
        public TextSpanDescriptor LineHeight(double factor) => Change(s => s.LineHeight(factor));

        /// <inheritdoc cref="TextStyle.Underline"/>
        public TextSpanDescriptor Underline(bool value = true) => Change(s => s.Underline(value));

        /// <inheritdoc cref="TextStyle.Strikethrough"/>
        public TextSpanDescriptor Strikethrough(bool value = true) => Change(s => s.Strikethrough(value));

        /// <summary>Aligns the paragraph's lines to the left.</summary>
        public TextSpanDescriptor AlignLeft() => Paragraph(TextAlignment.Left);

        /// <summary>Centres the paragraph's lines.</summary>
        public TextSpanDescriptor AlignCenter() => Paragraph(TextAlignment.Center);

        /// <summary>Aligns the paragraph's lines to the right.</summary>
        public TextSpanDescriptor AlignRight() => Paragraph(TextAlignment.Right);

        /// <summary>Justifies the paragraph.</summary>
        public TextSpanDescriptor Justify() => Paragraph(TextAlignment.Justify);

        /// <summary>Sets the paragraph's alignment from a value, such as one chosen at run time.</summary>
        public TextSpanDescriptor Align(TextAlignment alignment) => Paragraph(alignment);

        private TextSpanDescriptor Paragraph(TextAlignment alignment)
        {
            _paragraph.Align(alignment);
            return this;
        }

        private TextSpanDescriptor Change(Func<TextStyle, TextStyle> change)
        {
            _run.Style = change(_run.Style);
            return this;
        }
    }

    /// <summary>Builds a column.</summary>
    public sealed class ColumnDescriptor
    {
        internal List<Element> Items { get; } = new List<Element>();

        internal double SpacingValue { get; private set; }

        /// <summary>Vertical space between items.</summary>
        public ColumnDescriptor Spacing(double value, Unit unit = Unit.Point)
        {
            SpacingValue = value.NonNegative(unit, nameof(value));
            return this;
        }

        /// <summary>Adds an item and returns its container.</summary>
        public IContainer Item()
        {
            var slot = new Container();
            Items.Add(new SlotElement(slot));
            return slot;
        }
    }

    /// <summary>Builds a row.</summary>
    public sealed class RowDescriptor
    {
        internal List<SizeSpec> Specs { get; } = new List<SizeSpec>();

        internal List<Element> Items { get; } = new List<Element>();

        internal double SpacingValue { get; private set; }

        /// <summary>Horizontal space between items.</summary>
        public RowDescriptor Spacing(double value, Unit unit = Unit.Point)
        {
            SpacingValue = value.NonNegative(unit, nameof(value));
            return this;
        }

        /// <summary>An item that shares the remaining width with other relative items, by weight.</summary>
        public IContainer RelativeItem(double weight = 1) => weight > 0
            ? Add(SizeKind.Relative, weight)
            : throw new ArgumentOutOfRangeException(nameof(weight), "The weight must be positive.");

        /// <summary>An item with a fixed width.</summary>
        public IContainer ConstantItem(double width, Unit unit = Unit.Point) => Add(SizeKind.Constant, width.NonNegative(unit, nameof(width)));

        /// <summary>An item as wide as its content.</summary>
        public IContainer AutoItem() => Add(SizeKind.Auto, 0);

        private IContainer Add(SizeKind kind, double value)
        {
            var slot = new Container();
            Specs.Add(new SizeSpec(kind, value));
            Items.Add(new SlotElement(slot));
            return slot;
        }
    }

    /// <summary>Defines the columns of a table.</summary>
    public sealed class TableColumnsDescriptor
    {
        internal List<SizeSpec> Columns { get; } = new List<SizeSpec>();

        /// <summary>A column that shares the remaining width with other relative columns, by weight.</summary>
        public TableColumnsDescriptor RelativeColumn(double weight = 1)
        {
            if (weight <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(weight), "The weight must be positive.");
            }

            Columns.Add(new SizeSpec(SizeKind.Relative, weight));
            return this;
        }

        /// <summary>A column with a fixed width.</summary>
        public TableColumnsDescriptor ConstantColumn(double width, Unit unit = Unit.Point)
        {
            Columns.Add(new SizeSpec(SizeKind.Constant, width.NonNegative(unit, nameof(width))));
            return this;
        }
    }

    /// <summary>Adds cells to a table or its header. Cells fill rows left to right.</summary>
    public class TableCellsDescriptor
    {
        internal List<(Container Slot, int Span)> Cells { get; } = new List<(Container, int)>();

        /// <summary>Adds a cell spanning <paramref name="columnSpan"/> columns and returns its container.</summary>
        public IContainer Cell(int columnSpan = 1)
        {
            if (columnSpan < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(columnSpan), "A cell spans at least one column.");
            }

            var slot = new Container();
            Cells.Add((slot, columnSpan));
            return slot;
        }
    }

    /// <summary>Builds a table.</summary>
    public sealed class TableDescriptor : TableCellsDescriptor
    {
        private readonly TableColumnsDescriptor _columns = new TableColumnsDescriptor();
        private readonly TableCellsDescriptor _header = new TableCellsDescriptor();

        /// <summary>Defines the columns. Required before the table is laid out.</summary>
        public TableDescriptor ColumnsDefinition(Action<TableColumnsDescriptor> columns)
        {
            (columns ?? throw new ArgumentNullException(nameof(columns)))(_columns);
            return this;
        }

        /// <summary>Header cells, repeated at the top of every page the table spans.</summary>
        public TableDescriptor Header(Action<TableCellsDescriptor> header)
        {
            (header ?? throw new ArgumentNullException(nameof(header)))(_header);
            return this;
        }

        internal TableElement Build()
        {
            if (_columns.Columns.Count == 0)
            {
                throw new InvalidOperationException("Define the table's columns with ColumnsDefinition.");
            }

            return new TableElement(_columns.Columns, Rows(_header.Cells), Rows(Cells));
        }

        private List<List<TableCell>> Rows(List<(Container Slot, int Span)> cells)
        {
            var count = _columns.Columns.Count;
            var rows = new List<List<TableCell>>();
            var row = new List<TableCell>();
            var column = 0;
            foreach (var (slot, span) in cells)
            {
                var s = Math.Min(span, count);
                if (column + s > count)
                {
                    rows.Add(row);
                    row = new List<TableCell>();
                    column = 0;
                }

                row.Add(new TableCell(slot, column, s));
                column += s;
            }

            if (row.Count > 0)
            {
                rows.Add(row);
            }

            return rows;
        }
    }

    /// <summary>Sets how an image is sized.</summary>
    public sealed class ImageDescriptor
    {
        private readonly ImageElement _element;

        internal ImageDescriptor(ImageElement element) => _element = element;

        /// <summary>Fills the available width (the default).</summary>
        public ImageDescriptor FitWidth() => Set(ImageScaling.FitWidth);

        /// <summary>Fills the available height without exceeding the width.</summary>
        public ImageDescriptor FitHeight() => Set(ImageScaling.FitHeight);

        /// <summary>As large as fits in the available width and remaining page height.</summary>
        public ImageDescriptor FitArea() => Set(ImageScaling.FitArea);

        /// <summary>At the image's own size (its DPI, or 96 DPI), shrunk only if it does not fit.</summary>
        public ImageDescriptor OriginalSize() => Set(ImageScaling.Natural);

        private ImageDescriptor Set(ImageScaling scaling)
        {
            _element.Scaling = scaling;
            return this;
        }
    }

    /// <summary>Styles a line.</summary>
    public sealed class LineDescriptor
    {
        private readonly LineElement _element;

        internal LineDescriptor(LineElement element) => _element = element;

        /// <summary>The line colour.</summary>
        public LineDescriptor LineColor(PdfColor color)
        {
            _element.Color = color;
            return this;
        }

        /// <summary>The line colour as hex.</summary>
        public LineDescriptor LineColor(string hex) => LineColor(PdfColor.FromHex(hex));

        /// <summary>Draws the line as dashes, such as a cut line on a tear-off slip.</summary>
        /// <param name="dash">The length of each dash in points.</param>
        /// <param name="gap">The space between dashes in points.</param>
        public LineDescriptor Dashed(double dash = 4, double gap = 3)
        {
            _element.Dash = dash > 0 ? dash : throw new ArgumentOutOfRangeException(nameof(dash), "The dash length must be positive.");
            _element.Gap = gap > 0 ? gap : throw new ArgumentOutOfRangeException(nameof(gap), "The gap must be positive.");
            return this;
        }
    }

    /// <summary>Styles a QR code.</summary>
    public sealed class QrCodeDescriptor
    {
        private readonly QrCodeElement _element;

        internal QrCodeDescriptor(QrCodeElement element) => _element = element;

        /// <summary>The colour of the dark modules (default black). Keep it dark and the background light.</summary>
        public QrCodeDescriptor Color(PdfColor color)
        {
            _element.Color = color;
            return this;
        }

        /// <summary>The colour of the dark modules as hex, such as <c>#1E3A8A</c>.</summary>
        public QrCodeDescriptor Color(string hex) => Color(PdfColor.FromHex(hex));

        /// <summary>Fills the code's square, quiet zone included, with a colour (default: transparent).</summary>
        public QrCodeDescriptor Background(PdfColor color)
        {
            _element.Background = color;
            return this;
        }

        /// <summary>Fills the code's square with a hex colour.</summary>
        public QrCodeDescriptor Background(string hex) => Background(PdfColor.FromHex(hex));

        /// <summary>The light margin around the code in modules (default 4, as the standard asks). 0 to 20.</summary>
        public QrCodeDescriptor QuietZone(int modules)
        {
            if (modules < 0 || modules > 20)
            {
                throw new ArgumentOutOfRangeException(nameof(modules), "Use 0 to 20 modules.");
            }

            _element.QuietZone = modules;
            return this;
        }
    }

    /// <summary>Styles a Code 128 barcode.</summary>
    public sealed class BarcodeDescriptor
    {
        private readonly Code128Element _element;

        internal BarcodeDescriptor(Code128Element element) => _element = element;

        /// <summary>The bar colour (default black).</summary>
        public BarcodeDescriptor Color(PdfColor color)
        {
            _element.Color = color;
            return this;
        }

        /// <summary>The bar colour as hex.</summary>
        public BarcodeDescriptor Color(string hex) => Color(PdfColor.FromHex(hex));

        /// <summary>The height of the bars (default 40 points), not counting the text.</summary>
        public BarcodeDescriptor BarHeight(double height, Unit unit = Unit.Point)
        {
            _element.BarHeight = height.NonNegative(unit, nameof(height));
            return this;
        }

        /// <summary>Whether to print the text under the bars (default true), and at what size.</summary>
        public BarcodeDescriptor ShowText(bool show = true, double fontSize = 9)
        {
            _element.ShowText = show;
            _element.FontSize = fontSize > 0 ? fontSize : throw new ArgumentOutOfRangeException(nameof(fontSize));
            return this;
        }
    }
}
