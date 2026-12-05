using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FreePdf.Layout.Elements;
using FreePdf.Layout.Fonts;

namespace FreePdf.Layout.Writing
{
    /// <summary>Draws laid-out pages and writes the PDF file.</summary>
    internal static class PdfDocumentWriter
    {
        private static readonly string Producer = "FreePdf " + PackageVersion();

        public static void Write(DocumentDescriptor document, List<PageLayout> pages, Stream stream)
        {
            if (document.Encryption != null && document.Conformance != null)
            {
                throw new DocumentLayoutException("PDF/A does not allow encryption; use either PdfA() or Encrypt(), not both.");
            }

            var output = new PdfOutput(stream, document.Encryption == null ? null : new PdfEncryptor(document.Encryption));
            var resources = new DocumentResources();
            var pagesNumber = output.Reserve();
            var fontNumbers = new Dictionary<string, int>();
            var imageNumbers = new Dictionary<string, int>();
            var alphaNumbers = new Dictionary<string, int>();
            var pageNumbers = new List<int>();
            using var hash = new FreePdf.Internal.Md5();

            foreach (var page in pages)
            {
                var section = page.Section;
                var size = section.SizeValue;
                var dc = new DrawContext(resources, size.Width, size.Height);
                var full = new Box(0, 0, size.Width, size.Height);
                if (section.Color is PdfColor color)
                {
                    dc.FillRect(full, color);
                }

                page.Background!.Draw(dc, full);
                var width = size.Width - section.Left - section.Right;
                var top = section.Top;
                page.Header!.Draw(dc, new Box(section.Left, top, width, page.Header.Height));
                top += page.Header.Height;
                var bodyHeight = size.Height - section.Top - section.Bottom - page.Header.Height - page.Footer!.Height;
                page.Body!.Draw(dc, new Box(section.Left, top, width, bodyHeight));
                page.Footer.Draw(dc, new Box(section.Left, size.Height - section.Bottom - page.Footer.Height, width, page.Footer.Height));
                page.Foreground!.Draw(dc, full);

                var content = Encoding.ASCII.GetBytes(dc.Content);
                hash.TransformBlock(content, 0, content.Length, null, 0);
                var contentNumber = output.Reserve();
                output.WriteStream(contentNumber, "/Filter /FlateDecode", PdfOutput.Deflate(content));

                var annots = new List<int>();
                foreach (var link in dc.Links)
                {
                    var n = output.Reserve();
                    var b = link.Box;
                    output.WriteObject(n, $"<</Type /Annot /Subtype /Link /Rect [{F(b.X)} {F(size.Height - b.Y - b.Height)} {F(b.X + b.Width)} {F(size.Height - b.Y)}] /Border [0 0 0] /F 4 /A <</S /URI /URI {PdfOutput.TextString(link.Uri)}>>>>");
                    annots.Add(n);
                }

                var res = new StringBuilder("<<");
                res.Append(Dict("Font", dc.UsedFonts, fontNumbers, output));
                res.Append(Dict("XObject", dc.UsedImages, imageNumbers, output));
                res.Append(Dict("ExtGState", dc.UsedAlphas, alphaNumbers, output));
                res.Append(">>");

                var pageNumber = output.Reserve();
                var annotations = annots.Count == 0 ? string.Empty : " /Annots [" + string.Join(" ", annots.Select(a => $"{a} 0 R")) + "]";
                output.WriteObject(pageNumber, $"<</Type /Page /Parent {pagesNumber} 0 R /MediaBox [0 0 {F(size.Width)} {F(size.Height)}] /Contents {contentNumber} 0 R /Resources {res}{annotations}>>");
                pageNumbers.Add(pageNumber);
            }

            foreach (var usage in resources.Fonts.Values)
            {
                WriteFont(output, usage, fontNumbers[usage.ResourceName]);
            }

            foreach (var pair in resources.Images)
            {
                if (document.Conformance != null && pair.Key.Dictionary.Contains("/DeviceCMYK"))
                {
                    throw new DocumentLayoutException("PDF/A documents here use an sRGB output intent, so CMYK JPEG images cannot be used. Convert the image to RGB.");
                }

                pair.Key.Write(output, imageNumbers[pair.Value]);
            }

            foreach (var pair in resources.Alphas)
            {
                var a = F(pair.Key / 255.0);
                output.WriteObject(alphaNumbers[pair.Value], $"<</Type /ExtGState /ca {a} /CA {a}>>");
            }

            output.WriteObject(pagesNumber, $"<</Type /Pages /Kids [{string.Join(" ", pageNumbers.Select(p => $"{p} 0 R"))}] /Count {pageNumbers.Count}>>");

            var created = document.CreationDateValue ?? DateTimeOffset.Now;
            created = created.AddTicks(-(created.Ticks % TimeSpan.TicksPerSecond)); // the PDF and XMP dates must match to the second
            var date = PdfOutput.Date(created);
            var info = new StringBuilder("<</Producer ").Append(PdfOutput.TextString(Producer)).Append(" /CreationDate ").Append(date).Append(" /ModDate ").Append(date);
            void Info(string key, string? value)
            {
                if (!string.IsNullOrEmpty(value))
                {
                    info.Append(" /").Append(key).Append(' ').Append(PdfOutput.TextString(value!));
                }
            }

            Info("Title", document.TitleValue);
            Info("Author", document.AuthorValue);
            Info("Subject", document.SubjectValue);
            Info("Keywords", document.KeywordsValue);
            Info("Creator", document.CreatorValue);
            var infoNumber = output.Reserve();
            output.WriteObject(infoNumber, info.Append(">>").ToString());

            var catalog = new StringBuilder($"<</Type /Catalog /Pages {pagesNumber} 0 R");
            if (!string.IsNullOrEmpty(document.LanguageValue))
            {
                catalog.Append(" /Lang ").Append(PdfOutput.TextString(document.LanguageValue!));
            }

            if (!string.IsNullOrEmpty(document.TitleValue))
            {
                catalog.Append(" /ViewerPreferences <</DisplayDocTitle true>>");
            }

            if (document.Conformance == PdfAConformance.PdfA2B && document.Attachments.Count > 0)
            {
                throw new DocumentLayoutException("PDF/A-2b does not allow attachments; use PdfAConformance.PdfA3B.");
            }

            if (document.Attachments.Count > 0)
            {
                var specs = new List<(string Name, int Number)>();
                foreach (var a in document.Attachments)
                {
                    var fileNumber = output.Reserve();
                    var mod = PdfOutput.Date(a.Modified ?? created);
                    output.WriteStream(fileNumber, $"/Type /EmbeddedFile /Subtype {PdfOutput.Name(a.MimeType)} /Params <</ModDate {mod} /Size {a.Content.Length}>> /Filter /FlateDecode", PdfOutput.Deflate(a.Content));
                    var specNumber = output.Reserve();
                    var name = PdfOutput.TextString(a.FileName);
                    var desc = a.Description == null ? string.Empty : " /Desc " + PdfOutput.TextString(a.Description);
                    output.WriteObject(specNumber, $"<</Type /Filespec /F {name} /UF {name}{desc} /AFRelationship /{a.Relationship} /EF <</F {fileNumber} 0 R /UF {fileNumber} 0 R>>>>");
                    specs.Add((a.FileName, specNumber));
                }

                specs.Sort((x, y) => string.CompareOrdinal(x.Name, y.Name));
                catalog.Append(" /Names <</EmbeddedFiles <</Names [")
                    .Append(string.Join(" ", specs.Select(sp => $"{PdfOutput.TextString(sp.Name)} {sp.Number} 0 R")))
                    .Append("]>>>> /AF [").Append(string.Join(" ", specs.Select(sp => $"{sp.Number} 0 R"))).Append(']');
            }

            if (document.Conformance != null)
            {
                var xmp = Encoding.UTF8.GetBytes(Archive.Xmp(document, Producer, created));
                var metadataNumber = output.Reserve();
                output.WriteStream(metadataNumber, "/Type /Metadata /Subtype /XML", xmp);
                var iccNumber = output.Reserve();
                output.WriteStream(iccNumber, "/N 3 /Filter /FlateDecode", PdfOutput.Deflate(Archive.SrgbProfile));
                catalog.Append($" /Metadata {metadataNumber} 0 R /OutputIntents [<</Type /OutputIntent /S /GTS_PDFA1 /OutputConditionIdentifier (sRGB IEC61966-2.1) /Info (sRGB IEC61966-2.1) /DestOutputProfile {iccNumber} 0 R>>]");
            }

            var catalogNumber = output.Reserve();
            output.WriteObject(catalogNumber, catalog.Append(">>").ToString());

            var dateBytes = Encoding.ASCII.GetBytes(date);
            hash.TransformFinalBlock(dateBytes, 0, dateBytes.Length);
            output.Finish(catalogNumber, infoNumber, hash.Hash!);
        }

        /// <summary>A resource sub-dictionary, reserving object numbers for resources seen for the first time.</summary>
        private static string Dict(string key, HashSet<string> names, Dictionary<string, int> numbers, PdfOutput output)
        {
            if (names.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder(" /").Append(key).Append(" <<");
            foreach (var name in names.OrderBy(n => n, StringComparer.Ordinal))
            {
                if (!numbers.TryGetValue(name, out var number))
                {
                    number = output.Reserve();
                    numbers[name] = number;
                }

                sb.Append('/').Append(name).Append(' ').Append(number).Append(" 0 R ");
            }

            return sb.Append(">>").ToString();
        }

        private static void WriteFont(PdfOutput output, FontUsage usage, int type0Number)
        {
            var face = usage.Face;
            var file = face.File;
            var tag = SubsetTag(face, usage.Glyphs.Keys);
            var baseFont = PdfOutput.Name(tag + "+" + file.PostScriptName);
            var scale = 1000.0 / file.UnitsPerEm;

            var subset = TrueTypeSubsetter.Subset(file, usage.Glyphs.Keys);
            var fontFile = output.Reserve();
            output.WriteStream(fontFile, $"/Length1 {subset.Length} /Filter /FlateDecode", PdfOutput.Deflate(subset));

            var flags = 32 | (file.IsFixedPitch ? 1 : 0) | (file.IsItalic ? 64 : 0);
            var bbox = string.Join(" ", file.BBox.Select(v => F(v * scale)));
            var descriptor = output.Reserve();
            output.WriteObject(descriptor, $"<</Type /FontDescriptor /FontName {baseFont} /Flags {flags} /FontBBox [{bbox}] /ItalicAngle {F(file.ItalicAngle)}" +
                $" /Ascent {F(file.Ascent * scale)} /Descent {F(file.Descent * scale)} /CapHeight {F(file.CapHeight * scale)} /StemV {(file.IsBold ? 120 : 80)} /FontFile2 {fontFile} 0 R>>");

            var widths = new StringBuilder();
            foreach (var gid in usage.Glyphs.Keys)
            {
                widths.Append(gid).Append(" [").Append(F(face.Advance1000(gid))).Append("] ");
            }

            var cid = output.Reserve();
            output.WriteObject(cid, $"<</Type /Font /Subtype /CIDFontType2 /BaseFont {baseFont} /CIDSystemInfo <</Registry (Adobe) /Ordering (Identity) /Supplement 0>>" +
                $" /FontDescriptor {descriptor} 0 R /DW 1000 /W [{widths}] /CIDToGIDMap /Identity>>");

            var toUnicode = output.Reserve();
            output.WriteStream(toUnicode, "/Filter /FlateDecode", PdfOutput.Deflate(Encoding.ASCII.GetBytes(ToUnicode(usage.Glyphs))));

            output.WriteObject(type0Number, $"<</Type /Font /Subtype /Type0 /BaseFont {baseFont} /Encoding /Identity-H /DescendantFonts [{cid} 0 R] /ToUnicode {toUnicode} 0 R>>");
        }

        private static string ToUnicode(SortedDictionary<int, string> glyphs)
        {
            var sb = new StringBuilder();
            sb.Append("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n")
                .Append("/CIDSystemInfo <</Registry (Adobe) /Ordering (UCS) /Supplement 0>> def\n")
                .Append("/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n")
                .Append("1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
            var entries = glyphs.Where(g => g.Key > 0 && g.Value.Length > 0).ToList();
            for (var i = 0; i < entries.Count; i += 100)
            {
                var chunk = entries.Skip(i).Take(100).ToList();
                sb.Append(chunk.Count).Append(" beginbfchar\n");
                foreach (var e in chunk)
                {
                    sb.Append('<').Append(e.Key.ToString("X4", CultureInfo.InvariantCulture)).Append("> <");
                    foreach (var b in Encoding.BigEndianUnicode.GetBytes(e.Value))
                    {
                        sb.Append(b.ToString("X2", CultureInfo.InvariantCulture));
                    }

                    sb.Append(">\n");
                }

                sb.Append("endbfchar\n");
            }

            return sb.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n").ToString();
        }

        /// <summary>Six capital letters derived from the glyph set, as PDF subset names require.</summary>
        private static string SubsetTag(FontFace face, IEnumerable<int> glyphs)
        {
            unchecked
            {
                var h = (uint)face.File.PostScriptName.GetHashCodeStable();
                foreach (var g in glyphs)
                {
                    h = (h * 31) + (uint)g;
                }

                var tag = new char[6];
                for (var i = 0; i < 6; i++)
                {
                    tag[i] = (char)('A' + (h % 26));
                    h /= 26;
                    h ^= 0x9E3779B9u * (uint)(i + 1);
                }

                return new string(tag);
            }
        }

        private static int GetHashCodeStable(this string s)
        {
            unchecked
            {
                var h = 17;
                foreach (var c in s)
                {
                    h = (h * 31) + c;
                }

                return h;
            }
        }

        private static string F(double v) => Units.F(v);

        /// <summary>The package version (AssemblyVersion stays 0.0.0.0 by design; see VERSIONING.md).</summary>
        private static string PackageVersion()
        {
            var info = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(PdfDocumentWriter).Assembly)?.InformationalVersion ?? "0";
            var plus = info.IndexOf('+');
            return plus >= 0 ? info.Substring(0, plus) : info;
        }
    }
}
