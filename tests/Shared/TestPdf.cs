using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FreePdf.Tests
{
    /// <summary>
    /// Builds small, valid PDFs in memory so tests need no binary fixtures. Text uses the standard
    /// Helvetica font, which FreePdf substitutes with the bundled Liberation Sans.
    /// </summary>
    public sealed class TestPdf
    {
        private readonly List<(double W, double H, string Content)> _pages = new();
        private readonly Dictionary<string, string> _info = new();

        public static byte[] HelloWorld() => new TestPdf().AddTextPage("Hello, World").Build();

        /// <summary>3 A4 pages; page n says "Page n+1"; page 0 has a red 100x100 pt square at (0,0)-(100,100) from the bottom-left.</summary>
        public static byte[] ThreePages()
        {
            var pdf = new TestPdf().Info("Title", "Three Pages").Info("Author", "FreePdf Tests");
            pdf.AddPage(595, 842, "1 0 0 rg 0 0 100 100 re f BT /F1 24 Tf 200 700 Td (Page 1) Tj ET");
            pdf.AddTextPage("Page 2");
            pdf.AddTextPage("Page 3");
            return pdf.Build();
        }

        public TestPdf Info(string key, string value)
        {
            _info[key] = value;
            return this;
        }

        public TestPdf AddTextPage(string text, double width = 595, double height = 842)
            => AddPage(width, height, $"BT /F1 24 Tf 72 {F(height - 100)} Td ({Escape(text)}) Tj ET");

        public TestPdf AddPage(double width, double height, string content)
        {
            _pages.Add((width, height, content));
            return this;
        }

        public byte[] Build()
        {
            // Object numbers: 1 catalog, 2 pages, 3 font, 4 info, then (page, content) pairs.
            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                null!,
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
                BuildInfo(),
            };

            var kids = new StringBuilder();
            foreach (var (w, h, content) in _pages)
            {
                var pageObj = objects.Count + 1;
                kids.Append(pageObj).Append(" 0 R ");
                objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {F(w)} {F(h)}] /Resources << /Font << /F1 3 0 R >> >> /Contents {pageObj + 1} 0 R >>");
                var bytes = Encoding.ASCII.GetByteCount(content);
                objects.Add($"<< /Length {bytes} >>\nstream\n{content}\nendstream");
            }

            objects[1] = $"<< /Type /Pages /Kids [{kids.ToString().TrimEnd()}] /Count {_pages.Count} >>";

            var sb = new StringBuilder("%PDF-1.4\n");
            var offsets = new List<int>();
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(Encoding.ASCII.GetByteCount(sb.ToString()));
                sb.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
            }

            var xref = Encoding.ASCII.GetByteCount(sb.ToString());
            sb.Append("xref\n0 ").Append(objects.Count + 1).Append('\n');
            sb.Append("0000000000 65535 f \n");
            foreach (var o in offsets)
            {
                sb.Append(o.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
            }

            sb.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R /Info 4 0 R >>\n");
            sb.Append("startxref\n").Append(xref).Append("\n%%EOF\n");
            return Encoding.ASCII.GetBytes(sb.ToString());
        }

        public static MemoryStream AsStream(byte[] data) => new MemoryStream(data, writable: false);

        private string BuildInfo()
        {
            var sb = new StringBuilder("<< ");
            foreach (var kv in _info)
            {
                sb.Append('/').Append(kv.Key).Append(" (").Append(Escape(kv.Value)).Append(") ");
            }

            return sb.Append(">>").ToString();
        }

        private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

        private static string F(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
