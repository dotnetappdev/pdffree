using FreePdf.Parsing.Fonts;
using FreePdf.Parsing.Graphics;

namespace FreePdf.Parsing.Content
{
    /// <summary>The graphics state stack entry (ISO 32000-2, 8.4).</summary>
    public sealed class GraphicsState
    {
        /// <summary>Current transformation matrix (user space to the processor's device space).</summary>
        public PdfMatrix Ctm { get; set; } = PdfMatrix.Identity;

        /// <summary>Line width.</summary>
        public double LineWidth { get; set; } = 1;

        /// <summary>Line cap (0 butt, 1 round, 2 square).</summary>
        public int LineCap { get; set; }

        /// <summary>Line join (0 miter, 1 round, 2 bevel).</summary>
        public int LineJoin { get; set; }

        /// <summary>Miter limit.</summary>
        public double MiterLimit { get; set; } = 10;

        /// <summary>Dash lengths (empty for solid).</summary>
        public double[] DashArray { get; set; } = new double[0];

        /// <summary>Dash phase.</summary>
        public double DashPhase { get; set; }

        /// <summary>Stroking colour space.</summary>
        public PdfColorSpace StrokeColorSpace { get; set; } = PdfColorSpace.Gray;

        /// <summary>Stroking colour components.</summary>
        public double[] StrokeColor { get; set; } = { 0 };

        /// <summary>Stroking pattern, when the stroke colour space is Pattern.</summary>
        public PdfPattern? StrokePattern { get; set; }

        /// <summary>Non-stroking colour space.</summary>
        public PdfColorSpace FillColorSpace { get; set; } = PdfColorSpace.Gray;

        /// <summary>Non-stroking colour components.</summary>
        public double[] FillColor { get; set; } = { 0 };

        /// <summary>Non-stroking pattern, when the fill colour space is Pattern.</summary>
        public PdfPattern? FillPattern { get; set; }

        /// <summary>Stroking alpha (CA).</summary>
        public double StrokeAlpha { get; set; } = 1;

        /// <summary>Non-stroking alpha (ca).</summary>
        public double FillAlpha { get; set; } = 1;

        /// <summary>Blend mode name.</summary>
        public string BlendMode { get; set; } = "Normal";

        /// <summary>Current font.</summary>
        public PdfFont? Font { get; set; }

        /// <summary>Font size.</summary>
        public double FontSize { get; set; } = 1;

        /// <summary>Character spacing (Tc).</summary>
        public double CharSpacing { get; set; }

        /// <summary>Word spacing (Tw).</summary>
        public double WordSpacing { get; set; }

        /// <summary>Horizontal scaling as a factor (Tz/100).</summary>
        public double HorizontalScaling { get; set; } = 1;

        /// <summary>Leading (TL).</summary>
        public double Leading { get; set; }

        /// <summary>Text rise (Ts).</summary>
        public double Rise { get; set; }

        /// <summary>Text rendering mode (Tr).</summary>
        public int RenderMode { get; set; }

        /// <summary>Whether colour operators are ignored (uncoloured Type 3 glyphs and tiling patterns).</summary>
        public bool ColorLocked { get; set; }

        /// <summary>Returns a copy.</summary>
        public GraphicsState Clone() => (GraphicsState)MemberwiseClone();

        /// <summary>The fill colour as RGB.</summary>
        public void GetFillRgb(out double r, out double g, out double b) => FillColorSpace.ToRgb(FillColor, out r, out g, out b);

        /// <summary>The stroke colour as RGB.</summary>
        public void GetStrokeRgb(out double r, out double g, out double b) => StrokeColorSpace.ToRgb(StrokeColor, out r, out g, out b);
    }
}
