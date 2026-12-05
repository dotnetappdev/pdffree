using System;
using System.Drawing;
using System.Drawing.Imaging;
using FreePdf.Engine;

namespace FreePdf.WinForms
{
    /// <summary>Renders PDF pages to <see cref="Bitmap"/>s for Windows Forms and System.Drawing.</summary>
    public static class PdfBitmap
    {
        /// <summary>
        /// Renders a page at <paramref name="dpi"/> (96 is its size on a 100% screen) to a new bitmap, which the
        /// caller disposes. Show it in a <c>PictureBox</c>, draw it, or save it with <see cref="Image.Save(string)"/>.
        /// </summary>
        /// <example><code>using var bitmap = PdfFile.Load("report.pdf").GetPage(0).ToBitmap(150);</code></example>
        public static Bitmap ToBitmap(this PdfPage page, double dpi = 96, Color? background = null)
        {
            if (page is null)
            {
                throw new ArgumentNullException(nameof(page));
            }

            if (dpi <= 0 || double.IsNaN(dpi) || double.IsInfinity(dpi))
            {
                throw new ArgumentOutOfRangeException(nameof(dpi), "The DPI must be a positive number.");
            }

            var width = Math.Max(1, (int)Math.Round(page.Size.Width * dpi / 72.0));
            var height = Math.Max(1, (int)Math.Round(page.Size.Height * dpi / 72.0));
            return Render(page, width, height, background ?? Color.White);
        }

        /// <summary>Renders a page scaled to fill exactly <paramref name="width"/> by <paramref name="height"/> pixels.</summary>
        internal static Bitmap Render(PdfPage page, int width, int height, Color background)
        {
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            try
            {
                var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    // Format32bppArgb is B, G, R, A in memory, unpremultiplied: what the engine writes.
                    page.RenderTo(new PixelBuffer(data.Scan0, width, height, data.Stride),
                        new PdfColor(background.R, background.G, background.B, background.A));
                }
                finally
                {
                    bitmap.UnlockBits(data);
                }

                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }
    }
}
