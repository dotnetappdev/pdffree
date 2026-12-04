using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using FreePdf.Layout.Barcodes;
using FreePdf.Layout.Elements;
using FreePdf.Layout.Images;

namespace FreePdf.Layout
{
    /// <summary>The fluent methods for building document content.</summary>
    public static class ContainerExtensions
    {
        private static readonly ConditionalWeakTable<byte[], ImageData> ImageCache = new ConditionalWeakTable<byte[], ImageData>();

        // ---- Spacing and decoration ---------------------------------------------------------

        /// <summary>Space on all four sides.</summary>
        public static IContainer Padding(this IContainer container, double all, Unit unit = Unit.Point)
        {
            var p = all.NonNegative(unit, nameof(all));
            return Decorate(container, inner => new PaddingElement(inner, p, p, p, p));
        }

        /// <summary>Space on the left and right.</summary>
        public static IContainer PaddingHorizontal(this IContainer container, double value, Unit unit = Unit.Point)
        {
            var p = value.NonNegative(unit, nameof(value));
            return Decorate(container, inner => new PaddingElement(inner, p, 0, p, 0));
        }

        /// <summary>Space above and below.</summary>
        public static IContainer PaddingVertical(this IContainer container, double value, Unit unit = Unit.Point)
        {
            var p = value.NonNegative(unit, nameof(value));
            return Decorate(container, inner => new PaddingElement(inner, 0, p, 0, p));
        }

        /// <summary>Space on the left.</summary>
        public static IContainer PaddingLeft(this IContainer container, double value, Unit unit = Unit.Point)
        {
            var p = value.NonNegative(unit, nameof(value));
            return Decorate(container, inner => new PaddingElement(inner, p, 0, 0, 0));
        }

        /// <summary>Space above.</summary>
        public static IContainer PaddingTop(this IContainer container, double value, Unit unit = Unit.Point)
        {
            var p = value.NonNegative(unit, nameof(value));
            return Decorate(container, inner => new PaddingElement(inner, 0, p, 0, 0));
        }

        /// <summary>Space on the right.</summary>
        public static IContainer PaddingRight(this IContainer container, double value, Unit unit = Unit.Point)
        {
            var p = value.NonNegative(unit, nameof(value));
            return Decorate(container, inner => new PaddingElement(inner, 0, 0, p, 0));
        }

        /// <summary>Space below.</summary>
        public static IContainer PaddingBottom(this IContainer container, double value, Unit unit = Unit.Point)
        {
            var p = value.NonNegative(unit, nameof(value));
            return Decorate(container, inner => new PaddingElement(inner, 0, 0, 0, p));
        }

        /// <summary>Fills the area behind the content.</summary>
        public static IContainer Background(this IContainer container, PdfColor color) =>
            Decorate(container, inner => new BackgroundElement(inner, color));

        /// <summary>Fills the area behind the content with a hex colour such as <c>#F5F5F5</c>.</summary>
        public static IContainer Background(this IContainer container, string hexColor) => container.Background(PdfColor.FromHex(hexColor));

        /// <summary>A border on all four sides.</summary>
        public static IContainer Border(this IContainer container, double width, PdfColor color, Unit unit = Unit.Point)
        {
            var w = width.NonNegative(unit, nameof(width));
            return Decorate(container, inner => new BorderElement(inner, w, w, w, w, color));
        }

        /// <summary>A border on all four sides, as hex.</summary>
        public static IContainer Border(this IContainer container, double width, string hexColor = "#000000") => container.Border(width, PdfColor.FromHex(hexColor));

        /// <summary>A border along the top.</summary>
        public static IContainer BorderTop(this IContainer container, double width, string hexColor = "#000000") =>
            Decorate(container, inner => new BorderElement(inner, 0, width.NonNegative(Unit.Point, nameof(width)), 0, 0, PdfColor.FromHex(hexColor)));

        /// <summary>A border along the bottom.</summary>
        public static IContainer BorderBottom(this IContainer container, double width, string hexColor = "#000000") =>
            Decorate(container, inner => new BorderElement(inner, 0, 0, 0, width.NonNegative(Unit.Point, nameof(width)), PdfColor.FromHex(hexColor)));

        /// <summary>A border along the left.</summary>
        public static IContainer BorderLeft(this IContainer container, double width, string hexColor = "#000000") =>
            Decorate(container, inner => new BorderElement(inner, width.NonNegative(Unit.Point, nameof(width)), 0, 0, 0, PdfColor.FromHex(hexColor)));

        /// <summary>A border along the right.</summary>
        public static IContainer BorderRight(this IContainer container, double width, string hexColor = "#000000") =>
            Decorate(container, inner => new BorderElement(inner, 0, 0, width.NonNegative(Unit.Point, nameof(width)), 0, PdfColor.FromHex(hexColor)));

        // ---- Alignment and size -------------------------------------------------------------

        /// <summary>Content takes only the width it needs, at the left.</summary>
        public static IContainer AlignLeft(this IContainer container) => Decorate(container, inner => new AlignElement(inner, HAlign.Left, VAlign.None));

        /// <summary>Content takes only the width it needs, centred.</summary>
        public static IContainer AlignCenter(this IContainer container) => Decorate(container, inner => new AlignElement(inner, HAlign.Center, VAlign.None));

        /// <summary>Content takes only the width it needs, at the right.</summary>
        public static IContainer AlignRight(this IContainer container) => Decorate(container, inner => new AlignElement(inner, HAlign.Right, VAlign.None));

        /// <summary>Content sits at the top of the space it is given (the default).</summary>
        public static IContainer AlignTop(this IContainer container) => Decorate(container, inner => new AlignElement(inner, HAlign.None, VAlign.Top));

        /// <summary>Content is centred vertically in the space it is given, such as a table row.</summary>
        public static IContainer AlignMiddle(this IContainer container) => Decorate(container, inner => new AlignElement(inner, HAlign.None, VAlign.Middle));

        /// <summary>Content sits at the bottom of the space it is given.</summary>
        public static IContainer AlignBottom(this IContainer container) => Decorate(container, inner => new AlignElement(inner, HAlign.None, VAlign.Bottom));

        /// <summary>A fixed width.</summary>
        public static IContainer Width(this IContainer container, double width, Unit unit = Unit.Point)
        {
            var w = width.NonNegative(unit, nameof(width));
            return Decorate(container, inner => new ConstrainedElement(inner, w, w, null, null));
        }

        /// <summary>At least this wide.</summary>
        public static IContainer MinWidth(this IContainer container, double width, Unit unit = Unit.Point)
        {
            var w = width.NonNegative(unit, nameof(width));
            return Decorate(container, inner => new ConstrainedElement(inner, w, null, null, null));
        }

        /// <summary>At most this wide.</summary>
        public static IContainer MaxWidth(this IContainer container, double width, Unit unit = Unit.Point)
        {
            var w = width.NonNegative(unit, nameof(width));
            return Decorate(container, inner => new ConstrainedElement(inner, null, w, null, null));
        }

        /// <summary>A fixed height.</summary>
        public static IContainer Height(this IContainer container, double height, Unit unit = Unit.Point)
        {
            var h = height.NonNegative(unit, nameof(height));
            return Decorate(container, inner => new ConstrainedElement(inner, null, null, h, h));
        }

        /// <summary>At least this tall.</summary>
        public static IContainer MinHeight(this IContainer container, double height, Unit unit = Unit.Point)
        {
            var h = height.NonNegative(unit, nameof(height));
            return Decorate(container, inner => new ConstrainedElement(inner, null, null, h, null));
        }

        /// <summary>At most this tall per page.</summary>
        public static IContainer MaxHeight(this IContainer container, double height, Unit unit = Unit.Point)
        {
            var h = height.NonNegative(unit, nameof(height));
            return Decorate(container, inner => new ConstrainedElement(inner, null, null, null, h));
        }

        // ---- Pagination ---------------------------------------------------------------------

        /// <summary>Moves the content to the next page rather than splitting it (unless it is taller than a page).</summary>
        public static IContainer KeepTogether(this IContainer container) => Decorate(container, inner => new KeepTogetherElement(inner));

        /// <summary>Starts a new page first unless at least this much height is left.</summary>
        public static IContainer EnsureSpace(this IContainer container, double height, Unit unit = Unit.Point)
        {
            var h = height.NonNegative(unit, nameof(height));
            return Decorate(container, inner => new EnsureSpaceElement(inner, h));
        }

        /// <summary>Content after this starts on a new page.</summary>
        public static void PageBreak(this IContainer container) => Slot(container).Set(new PageBreakElement());

        // ---- Behaviour ----------------------------------------------------------------------

        /// <summary>Makes the content a link to a web address.</summary>
        public static IContainer Hyperlink(this IContainer container, string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new ArgumentException("A URL is required.", nameof(url));
            }

            return Decorate(container, inner => new HyperlinkElement(inner, url));
        }

        /// <summary>Sets the text style that text inside inherits.</summary>
        public static IContainer DefaultTextStyle(this IContainer container, Func<TextStyle, TextStyle> style)
        {
            if (style == null)
            {
                throw new ArgumentNullException(nameof(style));
            }

            return Decorate(container, inner => new TextStyleElement(inner, style));
        }

        /// <summary>Content added to the returned container appears only when <paramref name="condition"/> is true.</summary>
        public static IContainer ShowIf(this IContainer container, bool condition) => condition ? container : new Container();

        /// <summary>Fills the container with a method, so a document can be split into readable parts.</summary>
        public static void Compose(this IContainer container, Action<IContainer> compose)
        {
            if (compose == null)
            {
                throw new ArgumentNullException(nameof(compose));
            }

            compose(container);
        }

        /// <summary>Fills the container with a reusable component.</summary>
        public static void Component(this IContainer container, IComponent component)
        {
            if (component == null)
            {
                throw new ArgumentNullException(nameof(component));
            }

            component.Compose(container);
        }

        // ---- Content ------------------------------------------------------------------------

        /// <summary>A paragraph of text in one style. Use <c>\n</c> for line breaks.</summary>
        public static TextSpanDescriptor Text(this IContainer container, string? text)
        {
            var element = Slot(container).Set(new TextElement(new List<TextRun>(), TextAlignment.Left));
            var descriptor = new TextDescriptor(element);
            return descriptor.Span(text ?? string.Empty);
        }

        /// <summary>A paragraph made of spans in different styles, page numbers and so on.</summary>
        public static void Text(this IContainer container, Action<TextDescriptor> content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            var element = Slot(container).Set(new TextElement(new List<TextRun>(), TextAlignment.Left));
            content(new TextDescriptor(element));
        }

        /// <summary>Items stacked vertically. The column splits across pages between (and within) items.</summary>
        public static void Column(this IContainer container, Action<ColumnDescriptor> content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            var descriptor = new ColumnDescriptor();
            content(descriptor);
            Slot(container).Set(new ColumnElement(descriptor.Items, descriptor.SpacingValue));
        }

        /// <summary>Items side by side, with relative, constant or automatic widths.</summary>
        public static void Row(this IContainer container, Action<RowDescriptor> content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            var descriptor = new RowDescriptor();
            content(descriptor);
            Slot(container).Set(new RowElement(descriptor.Specs, descriptor.Items, descriptor.SpacingValue));
        }

        /// <summary>A table. Header rows repeat on every page; rows are kept whole where possible.</summary>
        public static void Table(this IContainer container, Action<TableDescriptor> content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            var descriptor = new TableDescriptor();
            content(descriptor);
            Slot(container).Set(descriptor.Build());
        }

        /// <summary>A JPEG or PNG image. By default it fills the available width.</summary>
        public static ImageDescriptor Image(this IContainer container, byte[] imageData)
        {
            if (imageData == null)
            {
                throw new ArgumentNullException(nameof(imageData));
            }

            var data = ImageCache.GetValue(imageData, ImageData.Load);
            return new ImageDescriptor(Slot(container).Set(new ImageElement(data)));
        }

        /// <summary>A JPEG or PNG image read from a stream.</summary>
        public static ImageDescriptor Image(this IContainer container, Stream imageData)
        {
            if (imageData == null)
            {
                throw new ArgumentNullException(nameof(imageData));
            }

            using var ms = new MemoryStream();
            imageData.CopyTo(ms);
            return container.Image(ms.ToArray());
        }

        /// <summary>A JPEG or PNG image file.</summary>
        public static ImageDescriptor Image(this IContainer container, string path) => container.Image(File.ReadAllBytes(path));

        /// <summary>
        /// A QR code, square and as wide as the container (put it in a <c>Width</c> or a row's
        /// <c>ConstantItem</c> to size it). Drawn as vectors, so it stays sharp at any zoom.
        /// </summary>
        /// <param name="container">The container to fill.</param>
        /// <param name="text">The text or URL to encode.</param>
        /// <param name="errorCorrection">How much damage the code survives; higher levels make denser codes.</param>
        public static QrCodeDescriptor QrCode(this IContainer container, string text, QrErrorCorrection errorCorrection = QrErrorCorrection.Medium) =>
            new QrCodeDescriptor(Slot(container).Set(new QrCodeElement(Barcodes.QrCode.Encode(text, errorCorrection))));

        /// <summary>A Code 128 barcode across the container's width, with the text underneath unless turned off.</summary>
        /// <param name="container">The container to fill.</param>
        /// <param name="text">Printable ASCII text to encode.</param>
        public static BarcodeDescriptor Barcode(this IContainer container, string text) =>
            new BarcodeDescriptor(Slot(container).Set(new Code128Element(Code128.Encode(text))));

        /// <summary>A horizontal rule across the available width.</summary>
        public static LineDescriptor LineHorizontal(this IContainer container, double thickness = 1, Unit unit = Unit.Point) =>
            new LineDescriptor(Slot(container).Set(new LineElement(false, thickness.NonNegative(unit, nameof(thickness)))));

        /// <summary>A vertical rule as tall as the space it is given, such as a row.</summary>
        public static LineDescriptor LineVertical(this IContainer container, double thickness = 1, Unit unit = Unit.Point) =>
            new LineDescriptor(Slot(container).Set(new LineElement(true, thickness.NonNegative(unit, nameof(thickness)))));

        /// <summary>
        /// A drawing surface as wide as the container and <paramref name="height"/> tall, for shapes, charts and diagrams.
        /// See <see cref="CanvasDescriptor"/> for the shapes. Like a picture, a canvas is never split across pages.
        /// </summary>
        /// <example><code>col.Item().Canvas(120, c => c.Circle(60, 60, 50).Fill("#1E88E5"));</code></example>
        /// <param name="container">The container to fill.</param>
        /// <param name="height">The canvas height.</param>
        /// <param name="draw">Draws the shapes. <see cref="CanvasDescriptor.Width"/> tells it how wide the canvas turned out.</param>
        /// <param name="unit">The unit of <paramref name="height"/>.</param>
        public static void Canvas(this IContainer container, double height, Action<CanvasDescriptor> draw, Unit unit = Unit.Point) =>
            Slot(container).Set(new CanvasElement(null, height.NonNegative(unit, nameof(height)), draw ?? throw new ArgumentNullException(nameof(draw))));

        /// <summary>A drawing surface of a fixed size, for shapes, charts and diagrams. See <see cref="CanvasDescriptor"/>.</summary>
        /// <param name="container">The container to fill.</param>
        /// <param name="width">The canvas width; it shrinks if the container is narrower.</param>
        /// <param name="height">The canvas height.</param>
        /// <param name="draw">Draws the shapes.</param>
        /// <param name="unit">The unit of <paramref name="width"/> and <paramref name="height"/>.</param>
        public static void Canvas(this IContainer container, double width, double height, Action<CanvasDescriptor> draw, Unit unit = Unit.Point) =>
            Slot(container).Set(new CanvasElement(width.NonNegative(unit, nameof(width)), height.NonNegative(unit, nameof(height)), draw ?? throw new ArgumentNullException(nameof(draw))));

        internal static Container Slot(IContainer container) =>
            container as Container ?? throw new ArgumentException("Use containers provided by FreePdf.Layout.", nameof(container));

        private static IContainer Decorate(IContainer container, Func<Container, Element> create)
        {
            var inner = new Container();
            Slot(container).Set(create(inner));
            return inner;
        }
    }
}
