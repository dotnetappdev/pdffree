using System.Collections.Generic;
using System.IO;

namespace FreePdf.Parsing
{
    /// <summary>A page from the page tree, with inherited attributes resolved.</summary>
    public sealed class PdfPageObject
    {
        internal PdfPageObject(PdfDictionary dictionary, PdfDictionary resources, PdfRectangle mediaBox, PdfRectangle cropBox, int rotate)
        {
            Dictionary = dictionary;
            Resources = resources;
            MediaBox = mediaBox;
            CropBox = cropBox;
            Rotate = rotate;
        }

        /// <summary>The page dictionary.</summary>
        public PdfDictionary Dictionary { get; }

        /// <summary>Resources (inherited if needed; empty if none).</summary>
        public PdfDictionary Resources { get; }

        /// <summary>The media box.</summary>
        public PdfRectangle MediaBox { get; }

        /// <summary>The visible area: crop box clipped to the media box.</summary>
        public PdfRectangle CropBox { get; }

        /// <summary>Clockwise display rotation: 0, 90, 180 or 270.</summary>
        public int Rotate { get; }

        /// <summary>Displayed width in points (after rotation).</summary>
        public double DisplayWidth => Rotate % 180 == 0 ? CropBox.Width : CropBox.Height;

        /// <summary>Displayed height in points (after rotation).</summary>
        public double DisplayHeight => Rotate % 180 == 0 ? CropBox.Height : CropBox.Width;

        /// <summary>The decoded content stream(s), joined with newlines.</summary>
        public byte[] GetContent()
        {
            switch (Dictionary.Get("Contents"))
            {
                case PdfStream s:
                    return s.GetData();
                case PdfArray a:
                    using (var ms = new MemoryStream())
                    {
                        foreach (var item in a)
                        {
                            if (item is PdfStream part)
                            {
                                var data = part.GetData();
                                ms.Write(data, 0, data.Length);
                                ms.WriteByte((byte)'\n');
                            }
                        }

                        return ms.ToArray();
                    }

                default:
                    return new byte[0];
            }
        }

        /// <summary>Annotation dictionaries on this page.</summary>
        public IReadOnlyList<PdfDictionary> GetAnnotations()
        {
            var result = new List<PdfDictionary>();
            if (Dictionary.GetArray("Annots") is PdfArray annots)
            {
                foreach (var a in annots)
                {
                    if (a is PdfDictionary d)
                    {
                        result.Add(d);
                    }
                }
            }

            return result;
        }
    }
}
