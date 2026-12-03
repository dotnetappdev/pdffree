using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using FreePdf.Layout.Elements;
using FreePdf.Layout.Fonts;
using FreePdf.Layout.Images;

namespace FreePdf.Layout.Writing
{
    /// <summary>Fonts, images and transparency states shared by every page of one document.</summary>
    internal sealed class DocumentResources
    {
        public Dictionary<FontFace, FontUsage> Fonts { get; } = new Dictionary<FontFace, FontUsage>();

        public Dictionary<ImageData, string> Images { get; } = new Dictionary<ImageData, string>();

        public Dictionary<byte, string> Alphas { get; } = new Dictionary<byte, string>();
    }

    /// <summary>The glyphs of one font that a document uses, and the text each glyph stands for.</summary>
    internal sealed class FontUsage
    {
        public FontUsage(FontFace face, string resourceName)
        {
            Face = face;
            ResourceName = resourceName;
        }

        public FontFace Face { get; }

        public string ResourceName { get; }

        public SortedDictionary<int, string> Glyphs { get; } = new SortedDictionary<int, string>();
    }

    internal readonly struct LinkArea
    {
        public LinkArea(Box box, string uri)
        {
            Box = box;
            Uri = uri;
        }

        public Box Box { get; }

        public string Uri { get; }
    }

    /// <summary>Builds one page's content stream. Callers use top-left page coordinates in points.</summary>
    internal sealed class DrawContext
    {
        private readonly StringBuilder _content = new StringBuilder();
        private readonly DocumentResources _resources;

        public DrawContext(DocumentResources resources, double pageWidth, double pageHeight)
        {
            _resources = resources;
            PageWidth = pageWidth;
            PageHeight = pageHeight;
        }

        public double PageWidth { get; }

        public double PageHeight { get; }

        public List<LinkArea> Links { get; } = new List<LinkArea>();

        public HashSet<string> UsedFonts { get; } = new HashSet<string>();

        public HashSet<string> UsedImages { get; } = new HashSet<string>();

        public HashSet<string> UsedAlphas { get; } = new HashSet<string>();

        public string Content => _content.ToString();

        public void Save() => _content.Append("q\n");

        public void Restore() => _content.Append("Q\n");

        public void Clip(Box box) => _content.Append(Rect(box)).Append(" re W n\n");

        public void FillRect(Box box, PdfColor color)
        {
            if (color.Alpha == 0 || box.Width <= 0 || box.Height <= 0)
            {
                return;
            }

            Save();
            SetFill(color);
            _content.Append(Rect(box)).Append(" re f\n");
            Restore();
        }

        public void Line(double x1, double y1, double x2, double y2, double width, PdfColor color)
        {
            if (color.Alpha == 0 || width <= 0)
            {
                return;
            }

            Save();
            SetStroke(color);
            _content.Append(F(width)).Append(" w 0 J\n")
                .Append(F(x1)).Append(' ').Append(F(PageHeight - y1)).Append(" m ")
                .Append(F(x2)).Append(' ').Append(F(PageHeight - y2)).Append(" l S\n");
            Restore();
        }

        public void Image(ImageData image, Box box)
        {
            if (!_resources.Images.TryGetValue(image, out var name))
            {
                name = "Im" + (_resources.Images.Count + 1).ToString(CultureInfo.InvariantCulture);
                _resources.Images.Add(image, name);
            }

            UsedImages.Add(name);
            _content.Append("q ").Append(F(box.Width)).Append(" 0 0 ").Append(F(box.Height)).Append(' ')
                .Append(F(box.X)).Append(' ').Append(F(PageHeight - box.Y - box.Height)).Append(" cm /").Append(name).Append(" Do Q\n");
        }

        public void AddLink(Box box, string uri) => Links.Add(new LinkArea(box, uri));

        /// <summary>The resource name for a font, registering it on first use.</summary>
        public FontUsage Font(FontFace face)
        {
            if (!_resources.Fonts.TryGetValue(face, out var usage))
            {
                usage = new FontUsage(face, "F" + (_resources.Fonts.Count + 1).ToString(CultureInfo.InvariantCulture));
                _resources.Fonts.Add(face, usage);
            }

            UsedFonts.Add(usage.ResourceName);
            return usage;
        }

        public void SetFill(PdfColor color)
        {
            _content.Append(F(color.Red / 255.0)).Append(' ').Append(F(color.Green / 255.0)).Append(' ').Append(F(color.Blue / 255.0)).Append(" rg\n");
            SetAlpha(color.Alpha);
        }

        public void SetStroke(PdfColor color)
        {
            _content.Append(F(color.Red / 255.0)).Append(' ').Append(F(color.Green / 255.0)).Append(' ').Append(F(color.Blue / 255.0)).Append(" RG\n");
            SetAlpha(color.Alpha);
        }

        public void Raw(string operators) => _content.Append(operators);

        /// <summary>A PDF y coordinate for a top-left y.</summary>
        public double FlipY(double y) => PageHeight - y;

        public static string F(double v) => Units.F(v);

        private void SetAlpha(byte alpha)
        {
            if (alpha == 255)
            {
                return;
            }

            if (!_resources.Alphas.TryGetValue(alpha, out var name))
            {
                name = "A" + alpha.ToString(CultureInfo.InvariantCulture);
                _resources.Alphas.Add(alpha, name);
            }

            UsedAlphas.Add(name);
            _content.Append('/').Append(name).Append(" gs\n");
        }

        private string Rect(Box box) =>
            F(box.X) + " " + F(PageHeight - box.Y - box.Height) + " " + F(box.Width) + " " + F(box.Height);
    }
}
