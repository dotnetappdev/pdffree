using System;

namespace FreePdf.Parsing.Graphics
{
    /// <summary>A shading (gradient). Types 1 (function), 2 (axial) and 3 (radial) are evaluated; mesh types 4-7 are recognised but not drawn.</summary>
    public sealed class PdfShading
    {
        private PdfShading()
        {
        }

        /// <summary>ShadingType.</summary>
        public int Type { get; private set; }

        /// <summary>Colour space.</summary>
        public PdfColorSpace ColorSpace { get; private set; } = PdfColorSpace.Gray;

        /// <summary>Coordinates (axial: x0 y0 x1 y1; radial: x0 y0 r0 x1 y1 r1).</summary>
        public double[] Coords { get; private set; } = new double[0];

        /// <summary>Parametric domain.</summary>
        public double[] Domain { get; private set; } = { 0, 1 };

        /// <summary>Whether to extend before the start.</summary>
        public bool ExtendStart { get; private set; }

        /// <summary>Whether to extend past the end.</summary>
        public bool ExtendEnd { get; private set; }

        /// <summary>Type 1 matrix.</summary>
        public PdfMatrix Matrix { get; private set; } = PdfMatrix.Identity;

        /// <summary>Optional bounding box in shading space.</summary>
        public PdfRectangle? BBox { get; private set; }

        /// <summary>The colour function, if any.</summary>
        public PdfFunction? Function { get; private set; }

        /// <summary>Reads a shading dictionary or stream.</summary>
        public static PdfShading? Create(PdfObject? obj, PdfDictionary? resources)
        {
            var dict = obj as PdfDictionary ?? (obj as PdfStream)?.Dictionary;
            if (dict == null)
            {
                return null;
            }

            var shading = new PdfShading
            {
                Type = dict.GetInt("ShadingType"),
                ColorSpace = PdfColorSpace.Create(dict.Get("ColorSpace"), resources),
                Coords = dict.GetArray("Coords")?.ToNumbers() ?? new double[0],
                Function = PdfFunction.Create(dict.Get("Function")),
                Matrix = PdfMatrix.FromArray(dict.GetArray("Matrix")),
                BBox = PdfRectangle.FromArray(dict.GetArray("BBox")),
            };

            if (dict.GetArray("Domain")?.ToNumbers() is double[] domain && domain.Length >= 2)
            {
                shading.Domain = domain;
            }
            else if (shading.Type == 1)
            {
                shading.Domain = new double[] { 0, 1, 0, 1 };
            }

            if (dict.GetArray("Extend") is PdfArray extend && extend.Count >= 2)
            {
                shading.ExtendStart = extend[0] is PdfBoolean a && a.Value;
                shading.ExtendEnd = extend[1] is PdfBoolean b && b.Value;
            }

            return shading;
        }

        /// <summary>RGB colour at parameter t (types 2 and 3) .</summary>
        public void ColorAt(double t, out double r, out double g, out double b) => ColorAt(new[] { t }, out r, out g, out b);

        /// <summary>RGB colour for function inputs.</summary>
        public void ColorAt(double[] input, out double r, out double g, out double b)
        {
            var comps = Function != null ? Function.Evaluate(input) : input;
            ColorSpace.ToRgb(comps, out r, out g, out b);
        }
    }

    /// <summary>A pattern (ISO 32000-2, 8.7).</summary>
    public abstract class PdfPattern
    {
        /// <summary>Maps pattern space to the default coordinate space of the page or form using it.</summary>
        public PdfMatrix Matrix { get; protected set; } = PdfMatrix.Identity;

        /// <summary>Reads a pattern object.</summary>
        public static PdfPattern? Create(PdfObject? obj, PdfDictionary? resources)
        {
            var dict = obj as PdfDictionary ?? (obj as PdfStream)?.Dictionary;
            if (dict == null)
            {
                return null;
            }

            var matrix = PdfMatrix.FromArray(dict.GetArray("Matrix"));
            if (dict.GetInt("PatternType") == 2)
            {
                var shading = PdfShading.Create(dict.Get("Shading"), resources);
                return shading == null ? null : new PdfShadingPattern(shading, matrix);
            }

            if (obj is PdfStream stream)
            {
                var bbox = PdfRectangle.FromArray(dict.GetArray("BBox"));
                if (bbox == null || bbox.Value.IsEmpty)
                {
                    return null;
                }

                return new PdfTilingPattern(stream, dict.GetDictionary("Resources"), bbox.Value, dict.GetNumber("XStep", bbox.Value.Width), dict.GetNumber("YStep", bbox.Value.Height), dict.GetInt("PaintType", 1), matrix);
            }

            return null;
        }
    }

    /// <summary>A shading pattern.</summary>
    public sealed class PdfShadingPattern : PdfPattern
    {
        internal PdfShadingPattern(PdfShading shading, PdfMatrix matrix)
        {
            Shading = shading;
            Matrix = matrix;
        }

        /// <summary>The shading.</summary>
        public PdfShading Shading { get; }
    }

    /// <summary>A tiling pattern: a cell content stream repeated across the plane.</summary>
    public sealed class PdfTilingPattern : PdfPattern
    {
        internal PdfTilingPattern(PdfStream content, PdfDictionary? resources, PdfRectangle bbox, double xStep, double yStep, int paintType, PdfMatrix matrix)
        {
            Content = content;
            Resources = resources;
            BBox = bbox;
            XStep = Math.Abs(xStep) < 1e-9 ? bbox.Width : xStep;
            YStep = Math.Abs(yStep) < 1e-9 ? bbox.Height : yStep;
            PaintType = paintType;
            Matrix = matrix;
        }

        /// <summary>The cell content.</summary>
        public PdfStream Content { get; }

        /// <summary>Cell resources.</summary>
        public PdfDictionary? Resources { get; }

        /// <summary>Cell bounding box.</summary>
        public PdfRectangle BBox { get; }

        /// <summary>Horizontal spacing.</summary>
        public double XStep { get; }

        /// <summary>Vertical spacing.</summary>
        public double YStep { get; }

        /// <summary>1 = coloured, 2 = uncoloured (uses the current colour).</summary>
        public int PaintType { get; }
    }
}
