using System;

namespace FreePdf.Parsing.Graphics
{
    /// <summary>
    /// A PDF transformation matrix [a b c d e f]: x' = a·x + c·y + e, y' = b·x + d·y + f.
    /// <c>m1.Multiply(m2)</c> applies m1 first, then m2 (PDF's row-vector convention).
    /// </summary>
    public readonly struct PdfMatrix
    {
        /// <summary>Creates a matrix.</summary>
        public PdfMatrix(double a, double b, double c, double d, double e, double f)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            E = e;
            F = f;
        }

        /// <summary>The identity matrix.</summary>
        public static PdfMatrix Identity => new PdfMatrix(1, 0, 0, 1, 0, 0);

        /// <summary>a.</summary>
        public double A { get; }

        /// <summary>b.</summary>
        public double B { get; }

        /// <summary>c.</summary>
        public double C { get; }

        /// <summary>d.</summary>
        public double D { get; }

        /// <summary>e (x translation).</summary>
        public double E { get; }

        /// <summary>f (y translation).</summary>
        public double F { get; }

        /// <summary>Reads a matrix from a 6-number array, or returns the identity.</summary>
        public static PdfMatrix FromArray(PdfArray? array)
        {
            if (array == null || array.Count < 6)
            {
                return Identity;
            }

            return new PdfMatrix(array.GetNumber(0, 1), array.GetNumber(1), array.GetNumber(2), array.GetNumber(3, 1), array.GetNumber(4), array.GetNumber(5));
        }

        /// <summary>A translation.</summary>
        public static PdfMatrix Translation(double x, double y) => new PdfMatrix(1, 0, 0, 1, x, y);

        /// <summary>A scale.</summary>
        public static PdfMatrix Scale(double x, double y) => new PdfMatrix(x, 0, 0, y, 0, 0);

        /// <summary>This transform followed by <paramref name="then"/>.</summary>
        public PdfMatrix Multiply(PdfMatrix then) => new PdfMatrix(
            (A * then.A) + (B * then.C),
            (A * then.B) + (B * then.D),
            (C * then.A) + (D * then.C),
            (C * then.B) + (D * then.D),
            (E * then.A) + (F * then.C) + then.E,
            (E * then.B) + (F * then.D) + then.F);

        /// <summary>Transforms a point.</summary>
        public void Transform(double x, double y, out double tx, out double ty)
        {
            tx = (A * x) + (C * y) + E;
            ty = (B * x) + (D * y) + F;
        }

        /// <summary>The inverse, or the identity if not invertible.</summary>
        public PdfMatrix Invert()
        {
            var det = (A * D) - (B * C);
            if (Math.Abs(det) < 1e-12)
            {
                return Identity;
            }

            return new PdfMatrix(
                D / det,
                -B / det,
                -C / det,
                A / det,
                ((C * F) - (D * E)) / det,
                ((B * E) - (A * F)) / det);
        }

        /// <summary>The average scale factor (square root of the absolute determinant).</summary>
        public double ScaleFactor => Math.Sqrt(Math.Abs((A * D) - (B * C)));

        /// <inheritdoc />
        public override string ToString() => $"[{A} {B} {C} {D} {E} {F}]";
    }
}
