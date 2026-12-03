using System;
using System.Collections.Generic;
using FreePdf.Parsing.Graphics;

namespace FreePdf.Parsing.Fonts
{
    /// <summary>Composite (CID) fonts: multi-byte codes mapped to CIDs through a CMap.</summary>
    internal sealed class Type0Font : PdfFont
    {
        private readonly CMap _encoding;
        private readonly Dictionary<int, double> _widths = new Dictionary<int, double>();
        private readonly double _defaultWidth = 1;
        private readonly int[]? _cidToGid;
        private readonly bool _isCff;
        private Dictionary<int, string>? _reverseCmap;

        public Type0Font(PdfDictionary dict)
            : base(dict)
        {
            var enc = dict.Get("Encoding");
            if (enc is PdfStream s)
            {
                _encoding = CMap.Parse(s.GetData(), 2);
            }
            else
            {
                var name = (enc as PdfName)?.Value ?? "Identity-H";
                _encoding = CMap.Identity(name.EndsWith("-V", StringComparison.Ordinal));
            }

            var descendant = dict.GetArray("DescendantFonts") is PdfArray arr && arr.Count > 0 ? arr[0] as PdfDictionary : null;
            if (descendant == null)
            {
                return;
            }

            _isCff = descendant.GetName("Subtype") == "CIDFontType0";
            _defaultWidth = descendant.GetNumber("DW", 1000) / 1000.0;
            ReadWidths(descendant.GetArray("W"));

            if (descendant.Get("CIDToGIDMap") is PdfStream map)
            {
                var data = map.GetData();
                _cidToGid = new int[data.Length / 2];
                for (var i = 0; i < _cidToGid.Length; i++)
                {
                    _cidToGid[i] = (data[i * 2] << 8) | data[(i * 2) + 1];
                }
            }

            var descriptor = descendant.GetDictionary("FontDescriptor");
            Program = LoadProgram(descriptor, out var embedded);
            IsEmbedded = embedded && Program != null;
            if (Program == null)
            {
                Program = StandardFonts.GetSubstitute(BaseFont, descriptor?.GetInt("Flags") ?? 0, descriptor?.GetNumber("FontWeight") ?? 400, descriptor?.GetNumber("ItalicAngle") ?? 0);
            }
        }

        public override bool IsVertical => _encoding.IsVertical;

        public override IReadOnlyList<CharCode> Decode(byte[] bytes)
        {
            var result = new List<CharCode>(bytes.Length / 2);
            var pos = 0;
            while (pos < bytes.Length)
            {
                var length = _encoding.NextCode(bytes, pos, out var code);
                result.Add(new CharCode(code, length, _encoding.ToCid(code, length)));
                pos += length;
            }

            return result;
        }

        public override double GetWidth(CharCode code) => _widths.TryGetValue(code.Cid, out var w) ? w : _defaultWidth;

        internal override string? GetUnicodeFallback(CharCode code)
        {
            // Without a ToUnicode map, reverse the embedded TrueType font's own cmap.
            if (Program is TrueTypeFont tt && tt.HasUnicodeCmap && IsEmbedded)
            {
                if (_reverseCmap == null)
                {
                    var reverse = new Dictionary<int, string>();
                    for (var cp = 0x20; cp < 0x10000; cp++)
                    {
                        var gid = tt.GlyphIdForUnicode(cp);
                        if (gid > 0 && !reverse.ContainsKey(gid))
                        {
                            reverse[gid] = ((char)cp).ToString();
                        }
                    }

                    _reverseCmap = reverse;
                }

                return _reverseCmap.TryGetValue(GlyphId(code), out var text) ? text : null;
            }

            return null;
        }

        internal override PdfPath? BuildGlyphPath(CharCode code)
        {
            if (Program == null)
            {
                return null;
            }

            if (!IsEmbedded)
            {
                // Substitute: go through Unicode.
                var text = GetUnicode(code);
                var gid = text != null && text.Length > 0 ? Program.GlyphIdForUnicode(text[0]) : -1;
                return ToTextSpace(Program, gid, GetWidth(code));
            }

            return ToTextSpace(Program, GlyphId(code));
        }

        private int GlyphId(CharCode code)
        {
            if (_isCff || Program is CffFont)
            {
                return Program!.GlyphIdForCid(code.Cid);
            }

            if (_cidToGid != null)
            {
                return code.Cid >= 0 && code.Cid < _cidToGid.Length ? _cidToGid[code.Cid] : 0;
            }

            return code.Cid;
        }

        private void ReadWidths(PdfArray? w)
        {
            if (w == null)
            {
                return;
            }

            var i = 0;
            while (i < w.Count)
            {
                if (!(w[i] is PdfNumber first))
                {
                    i++;
                    continue;
                }

                if (i + 1 < w.Count && w[i + 1] is PdfArray list)
                {
                    var cid = first.IntValue;
                    foreach (var item in list)
                    {
                        if (item is PdfNumber n)
                        {
                            _widths[cid] = n.Value / 1000.0;
                        }

                        cid++;
                    }

                    i += 2;
                }
                else if (i + 2 < w.Count && w[i + 1] is PdfNumber last && w[i + 2] is PdfNumber width)
                {
                    var end = Math.Min(last.IntValue, first.IntValue + 65535);
                    for (var cid = first.IntValue; cid <= end; cid++)
                    {
                        _widths[cid] = width.Value / 1000.0;
                    }

                    i += 3;
                }
                else
                {
                    break;
                }
            }
        }
    }
}
