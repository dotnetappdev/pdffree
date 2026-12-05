using System;
using System.Drawing;
using System.Drawing.Printing;

namespace FreePdf.WinForms
{
    /// <summary>
    /// Prints a PDF's pages: each is rendered at the printer's resolution (up to 600 DPI), fitted to the paper
    /// inside small margins and centred, in landscape when the page is wider than it is tall.
    /// </summary>
    internal sealed class PdfPrintDocument : PrintDocument
    {
        private const int MaxDpi = 600;
        private readonly PdfDocument _document;
        private int _next;
        private int _last;

        public PdfPrintDocument(PdfDocument document, string title)
        {
            _document = document;
            DocumentName = string.IsNullOrEmpty(title) ? "PDF document" : title;
            DefaultPageSettings.Margins = new Margins(25, 25, 25, 25); // a quarter of an inch
            OriginAtMargins = false;
        }

        protected override void OnBeginPrint(PrintEventArgs e)
        {
            base.OnBeginPrint(e);
            var settings = PrinterSettings;
            if (settings.PrintRange == PrintRange.SomePages)
            {
                _next = Math.Max(0, settings.FromPage - 1);
                _last = Math.Min(_document.PageCount - 1, settings.ToPage - 1);
            }
            else
            {
                _next = 0;
                _last = _document.PageCount - 1;
            }
        }

        protected override void OnQueryPageSettings(QueryPageSettingsEventArgs e)
        {
            base.OnQueryPageSettings(e);
            if (_next <= _last)
            {
                var size = _document.GetPage(_next).Size;
                e.PageSettings.Landscape = size.Width > size.Height;
            }
        }

        protected override void OnPrintPage(PrintPageEventArgs e)
        {
            base.OnPrintPage(e);
            if (_next > _last)
            {
                e.HasMorePages = false;
                return;
            }

            var page = _document.GetPage(_next);
            var area = e.MarginBounds; // hundredths of an inch
            var scale = Math.Min(area.Width / (page.Size.Width / 72.0 * 100), area.Height / (page.Size.Height / 72.0 * 100));
            var width = page.Size.Width / 72.0 * 100 * scale;
            var height = page.Size.Height / 72.0 * 100 * scale;
            var target = new RectangleF((float)(area.X + ((area.Width - width) / 2)), (float)(area.Y + ((area.Height - height) / 2)), (float)width, (float)height);

            var resolution = e.PageSettings.PrinterResolution;
            var dpi = Math.Min(MaxDpi, Math.Max(150, resolution.X > 0 ? resolution.X : 300));
            using var bitmap = PdfBitmap.Render(page,
                Math.Max(1, (int)Math.Round(width / 100 * dpi)),
                Math.Max(1, (int)Math.Round(height / 100 * dpi)),
                Color.White);
            e.Graphics!.DrawImage(bitmap, target);

            _next++;
            e.HasMorePages = _next <= _last;
        }
    }
}
