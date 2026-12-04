using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;

namespace FreePdf.Layout.Writing
{
    /// <summary>PDF/A pieces: the XMP metadata packet and an sRGB ICC profile for the output intent.</summary>
    internal static class Archive
    {
        private static byte[]? _srgb;

        /// <summary>A compact ICC v2 display profile for sRGB (IEC 61966-2-1), D50-adapted primaries.</summary>
        public static byte[] SrgbProfile => _srgb ??= BuildSrgb();

        public static string Xmp(DocumentDescriptor d, string producer, DateTimeOffset date)
        {
            var sb = new StringBuilder();
            sb.Append("<?xpacket begin=\"﻿\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>\n")
                .Append("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\">\n")
                .Append("<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">\n");

            var part = d.Conformance == PdfAConformance.PdfA2B ? "2" : "3";
            sb.Append("<rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\">")
                .Append("<pdfaid:part>").Append(part).Append("</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance></rdf:Description>\n");

            sb.Append("<rdf:Description rdf:about=\"\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:format>application/pdf</dc:format>");
            if (!string.IsNullOrEmpty(d.TitleValue))
            {
                sb.Append("<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">").Append(Esc(d.TitleValue!)).Append("</rdf:li></rdf:Alt></dc:title>");
            }

            if (!string.IsNullOrEmpty(d.AuthorValue))
            {
                sb.Append("<dc:creator><rdf:Seq><rdf:li>").Append(Esc(d.AuthorValue!)).Append("</rdf:li></rdf:Seq></dc:creator>");
            }

            if (!string.IsNullOrEmpty(d.SubjectValue))
            {
                sb.Append("<dc:description><rdf:Alt><rdf:li xml:lang=\"x-default\">").Append(Esc(d.SubjectValue!)).Append("</rdf:li></rdf:Alt></dc:description>");
            }

            sb.Append("</rdf:Description>\n");

            sb.Append("<rdf:Description rdf:about=\"\" xmlns:pdf=\"http://ns.adobe.com/pdf/1.3/\"><pdf:Producer>").Append(Esc(producer)).Append("</pdf:Producer>");
            if (!string.IsNullOrEmpty(d.KeywordsValue))
            {
                sb.Append("<pdf:Keywords>").Append(Esc(d.KeywordsValue!)).Append("</pdf:Keywords>");
            }

            sb.Append("</rdf:Description>\n");

            var xmpDate = date.ToString("yyyy-MM-dd'T'HH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture);
            sb.Append("<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\">")
                .Append("<xmp:CreateDate>").Append(xmpDate).Append("</xmp:CreateDate>")
                .Append("<xmp:ModifyDate>").Append(xmpDate).Append("</xmp:ModifyDate>")
                .Append("<xmp:MetadataDate>").Append(xmpDate).Append("</xmp:MetadataDate>");
            if (!string.IsNullOrEmpty(d.CreatorValue))
            {
                sb.Append("<xmp:CreatorTool>").Append(Esc(d.CreatorValue!)).Append("</xmp:CreatorTool>");
            }

            sb.Append("</rdf:Description>\n");

            foreach (var custom in d.CustomXmpValue)
            {
                sb.Append(custom).Append('\n');
            }

            sb.Append("</rdf:RDF>\n</x:xmpmeta>\n");
            // Padding lets tools update the packet in place, as the XMP spec suggests.
            for (var i = 0; i < 10; i++)
            {
                sb.Append(new string(' ', 99)).Append('\n');
            }

            sb.Append("<?xpacket end=\"w\"?>");
            return sb.ToString();
        }

        public static string Esc(string text) => SecurityElement.Escape(text) ?? string.Empty;

        private static byte[] BuildSrgb()
        {
            var tags = new List<(string Sig, byte[] Data)>
            {
                ("desc", Desc("sRGB IEC61966-2.1")),
                ("cprt", Text("No copyright, use freely")),
                ("wtpt", Xyz(0.9642, 1.0, 0.8249)),
                ("rXYZ", Xyz(0.4361, 0.2225, 0.0139)),
                ("gXYZ", Xyz(0.3851, 0.7169, 0.0971)),
                ("bXYZ", Xyz(0.1431, 0.0606, 0.7141)),
            };

            var curve = new MemoryStream();
            WriteAscii(curve, "curv");
            WriteU32(curve, 0);
            const int points = 1024;
            WriteU32(curve, points);
            for (var i = 0; i < points; i++)
            {
                var v = i / (double)(points - 1);
                var linear = v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
                WriteU16(curve, (int)Math.Round(linear * 65535));
            }

            var trc = curve.ToArray();

            var tagCount = tags.Count + 3;
            var offset = 128 + 4 + tagCount * 12;
            var table = new MemoryStream();
            var body = new MemoryStream();
            WriteU32(table, tagCount);
            foreach (var (sig, data) in tags)
            {
                WriteAscii(table, sig);
                WriteU32(table, offset + (int)body.Length);
                WriteU32(table, data.Length);
                body.Write(data, 0, data.Length);
                while (body.Length % 4 != 0)
                {
                    body.WriteByte(0);
                }
            }

            var trcOffset = offset + (int)body.Length;
            foreach (var sig in new[] { "rTRC", "gTRC", "bTRC" })
            {
                WriteAscii(table, sig);
                WriteU32(table, trcOffset); // the three channels share one curve
                WriteU32(table, trc.Length);
            }

            body.Write(trc, 0, trc.Length);

            var size = offset + (int)body.Length;
            var header = new MemoryStream();
            WriteU32(header, size);
            WriteU32(header, 0); // CMM
            WriteU32(header, 0x02100000); // version 2.1
            WriteAscii(header, "mntr");
            WriteAscii(header, "RGB ");
            WriteAscii(header, "XYZ ");
            foreach (var part in new[] { 2026, 1, 1, 0, 0, 0 })
            {
                WriteU16(header, part);
            }

            WriteAscii(header, "acsp");
            header.Write(new byte[24], 0, 24); // platform, flags, manufacturer, model, attributes
            WriteU32(header, 0); // perceptual
            var illuminant = Xyz(0.9642, 1.0, 0.8249);
            header.Write(illuminant, 8, 12);
            header.Write(new byte[128 - (int)header.Length], 0, 128 - (int)header.Length);

            var result = new MemoryStream();
            header.WriteTo(result);
            table.WriteTo(result);
            body.WriteTo(result);
            return result.ToArray();
        }

        private static byte[] Xyz(double x, double y, double z)
        {
            var ms = new MemoryStream();
            WriteAscii(ms, "XYZ ");
            WriteU32(ms, 0);
            foreach (var v in new[] { x, y, z })
            {
                WriteU32(ms, (int)Math.Round(v * 65536));
            }

            return ms.ToArray();
        }

        private static byte[] Text(string text)
        {
            var ms = new MemoryStream();
            WriteAscii(ms, "text");
            WriteU32(ms, 0);
            WriteAscii(ms, text);
            ms.WriteByte(0);
            return ms.ToArray();
        }

        private static byte[] Desc(string text)
        {
            var ms = new MemoryStream();
            WriteAscii(ms, "desc");
            WriteU32(ms, 0);
            WriteU32(ms, text.Length + 1);
            WriteAscii(ms, text);
            ms.WriteByte(0);
            WriteU32(ms, 0); // Unicode language
            WriteU32(ms, 0); // Unicode count
            WriteU16(ms, 0); // ScriptCode code
            ms.WriteByte(0); // ScriptCode count
            ms.Write(new byte[67], 0, 67);
            return ms.ToArray();
        }

        private static void WriteAscii(Stream s, string text)
        {
            var b = Encoding.ASCII.GetBytes(text);
            s.Write(b, 0, b.Length);
        }

        private static void WriteU32(Stream s, int v)
        {
            s.WriteByte((byte)(v >> 24));
            s.WriteByte((byte)(v >> 16));
            s.WriteByte((byte)(v >> 8));
            s.WriteByte((byte)v);
        }

        private static void WriteU16(Stream s, int v)
        {
            s.WriteByte((byte)(v >> 8));
            s.WriteByte((byte)v);
        }
    }
}
