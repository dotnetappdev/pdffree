using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using FreePdf.Layout.Fonts;
using FreePdf.Layout.Writing;

namespace FreePdf.Layout.Elements
{
    internal enum RunKind
    {
        Text,
        PageNumber,
        TotalPages,
    }

    internal sealed class TextRun
    {
        public TextRun(string text, TextStyle style, RunKind kind = RunKind.Text)
        {
            Text = text;
            Style = style;
            Kind = kind;
        }

        public string Text { get; }

        public TextStyle Style { get; set; }

        public RunKind Kind { get; }
    }

    /// <summary>A shaped stretch of text in one style on one line: a word part or a space.</summary>
    internal sealed class Piece
    {
        public Piece(FontFace face, TextStyle style, bool isSpace)
        {
            Face = face;
            Style = style;
            Size = style.Size!.Value;
            IsSpace = isSpace;
        }

        public FontFace Face { get; }

        public TextStyle Style { get; }

        public double Size { get; }

        public bool IsSpace { get; }

        /// <summary>True when a line may break after this piece even without a space (after a hyphen).</summary>
        public bool BreakAfter { get; set; }

        public List<int> Glyphs { get; } = new List<int>();

        public List<string> Texts { get; } = new List<string>();

        /// <summary>Glyph positions relative to the piece start, kerning included.</summary>
        public List<double> Offsets { get; } = new List<double>();

        public double Width { get; set; }

        /// <summary>Position within the line once aligned.</summary>
        public double X { get; set; }
    }

    internal sealed class TextLine
    {
        public List<Piece> Pieces { get; } = new List<Piece>();

        public double Width { get; set; }

        public double Height { get; set; }

        public double Baseline { get; set; }

        public bool EndsParagraph { get; set; }
    }

    /// <summary>A paragraph of styled text that wraps and splits across pages.</summary>
    internal sealed class TextElement : Element
    {
        private readonly List<TextLine>? _lines;

        public TextElement(List<TextRun> runs, TextAlignment alignment)
        {
            Runs = runs;
            Alignment = alignment;
        }

        private TextElement(List<TextLine> lines, TextAlignment alignment)
        {
            Runs = new List<TextRun>();
            _lines = lines;
            Alignment = alignment;
        }

        public List<TextRun> Runs { get; }

        public TextAlignment Alignment { get; set; }

        public override double MaxContentWidth(LayoutContext ctx)
        {
            var lines = _lines ?? Break(ctx, double.PositiveInfinity);
            return lines.Count == 0 ? 0 : lines.Max(l => l.Width);
        }

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            var lines = _lines ?? Break(ctx, width);
            var used = 0.0;
            var count = 0;
            while (count < lines.Count && used + lines[count].Height <= height + 0.001)
            {
                used += lines[count].Height;
                count++;
            }

            if (count == 0 && lines.Count > 0)
            {
                return LayoutResult.None;
            }

            var taken = lines.GetRange(0, count);
            var fillsWidth = Alignment != TextAlignment.Left && !double.IsInfinity(width);
            var naturalWidth = fillsWidth ? width : taken.Count == 0 ? 0 : taken.Max(l => l.Width);
            var alignment = Alignment;
            var fragment = new DelegateFragment(naturalWidth, used, (dc, box) => Draw(dc, box, taken, alignment, fillsWidth ? width : box.Width));
            return count == lines.Count
                ? LayoutResult.Full(fragment)
                : LayoutResult.Partial(fragment, new TextElement(lines.GetRange(count, lines.Count - count), Alignment));
        }

        private List<TextLine> Break(LayoutContext ctx, double width)
        {
            var pieces = Shape(ctx);
            var lines = new List<TextLine>();
            var line = new TextLine();
            var pending = new List<Piece>();
            var lastStyle = (pieces.Count > 0 ? pieces[0].Style : null) ?? ctx.Style;
            var lastFace = FaceFor(lastStyle);

            void Finish(bool paragraphEnd)
            {
                line.EndsParagraph = paragraphEnd;
                Measure(line, lastFace, lastStyle);
                lines.Add(line);
                line = new TextLine();
                pending.Clear();
            }

            var i = 0;
            while (i < pieces.Count)
            {
                var piece = pieces[i];
                lastStyle = piece.Style;
                lastFace = piece.Face;
                if (piece.Glyphs.Count == 1 && piece.Texts[0] == "\n")
                {
                    Finish(true);
                    i++;
                    continue;
                }

                if (piece.IsSpace)
                {
                    if (line.Pieces.Count > 0)
                    {
                        pending.Add(piece);
                    }

                    i++;
                    continue;
                }

                // A word: pieces up to the next space, newline or allowed break.
                var word = new List<Piece>();
                var wordWidth = 0.0;
                while (i < pieces.Count && !pieces[i].IsSpace && pieces[i].Texts[0] != "\n")
                {
                    word.Add(pieces[i]);
                    wordWidth += pieces[i].Width;
                    i++;
                    if (word[word.Count - 1].BreakAfter)
                    {
                        break;
                    }
                }

                var spaceWidth = pending.Sum(p => p.Width);
                if (line.Pieces.Count > 0 && line.Width + spaceWidth + wordWidth > width + 0.001)
                {
                    Finish(false);
                    spaceWidth = 0;
                }

                if (line.Pieces.Count > 0)
                {
                    Append(line, pending);
                    pending.Clear();
                }

                if (wordWidth <= width + 0.001)
                {
                    Append(line, word);
                    continue;
                }

                // A word longer than the line: break it between glyphs.
                foreach (var part in word)
                {
                    var rest = part;
                    while (rest != null)
                    {
                        var room = width - line.Width;
                        var (head, tail) = Split(rest, room, line.Pieces.Count == 0);
                        if (head != null)
                        {
                            Append(line, new List<Piece> { head });
                        }

                        rest = tail;
                        if (rest != null)
                        {
                            Finish(false);
                        }
                    }
                }
            }

            if (line.Pieces.Count > 0 || lines.Count == 0 || lines[lines.Count - 1].EndsParagraph)
            {
                Finish(true);
            }

            return lines;
        }

        private static void Append(TextLine line, List<Piece> pieces)
        {
            foreach (var p in pieces)
            {
                p.X = line.Width;
                line.Pieces.Add(p);
                line.Width += p.Width;
            }
        }

        /// <summary>Splits a piece so the head fits in <paramref name="room"/> (at least one glyph if <paramref name="force"/>).</summary>
        private static (Piece? Head, Piece? Tail) Split(Piece piece, double room, bool force)
        {
            var fit = 0;
            while (fit < piece.Glyphs.Count && End(piece, fit) <= room + 0.001)
            {
                fit++;
            }

            if (fit == piece.Glyphs.Count)
            {
                return (piece, null);
            }

            if (fit == 0)
            {
                if (!force)
                {
                    return (null, piece);
                }

                fit = 1;
            }

            var head = new Piece(piece.Face, piece.Style, false);
            var tail = new Piece(piece.Face, piece.Style, false) { BreakAfter = piece.BreakAfter };
            var tailStart = piece.Offsets[fit];
            for (var g = 0; g < piece.Glyphs.Count; g++)
            {
                var target = g < fit ? head : tail;
                target.Glyphs.Add(piece.Glyphs[g]);
                target.Texts.Add(piece.Texts[g]);
                target.Offsets.Add(g < fit ? piece.Offsets[g] : piece.Offsets[g] - tailStart);
            }

            head.Width = End(piece, fit - 1);
            tail.Width = piece.Width - tailStart;
            return (head, tail);
        }

        private static double End(Piece piece, int glyph) =>
            piece.Offsets[glyph] + (piece.Face.Advance1000(piece.Glyphs[glyph]) * piece.Size / 1000);

        private static void Measure(TextLine line, FontFace fallbackFace, TextStyle fallbackStyle)
        {
            double ascent = 0, descent = 0, height = 0;
            void Include(FontFace face, TextStyle style)
            {
                var size = style.Size!.Value;
                ascent = Math.Max(ascent, face.Ascent * size);
                descent = Math.Max(descent, -face.Descent * size);
                height = Math.Max(height, size * style.LineHeightFactor!.Value);
            }

            if (line.Pieces.Count == 0)
            {
                Include(fallbackFace, fallbackStyle);
            }

            foreach (var p in line.Pieces)
            {
                Include(p.Face, p.Style);
            }

            // Trailing spaces do not count towards the width.
            while (line.Pieces.Count > 0 && line.Pieces[line.Pieces.Count - 1].IsSpace)
            {
                line.Pieces.RemoveAt(line.Pieces.Count - 1);
            }

            line.Width = line.Pieces.Count == 0 ? 0 : line.Pieces[line.Pieces.Count - 1].X + line.Pieces[line.Pieces.Count - 1].Width;
            line.Height = Math.Max(height, ascent + descent);
            line.Baseline = ((line.Height - (ascent + descent)) / 2) + ascent;
        }

        private static FontFace FaceFor(TextStyle style) => FontManager.Resolve(style.Family, style.IsBold!.Value, style.IsItalic!.Value);

        /// <summary>Turns the runs into pieces: words split at spaces, newlines and after hyphens.</summary>
        private List<Piece> Shape(LayoutContext ctx)
        {
            var pieces = new List<Piece>();
            foreach (var run in Runs)
            {
                var style = run.Style.InheritFrom(ctx.Style);
                var text = run.Kind switch
                {
                    RunKind.PageNumber => ctx.PageNumber.ToString(CultureInfo.InvariantCulture),
                    RunKind.TotalPages => TotalPages(ctx),
                    _ => run.Text,
                };

                var face = FaceFor(style);
                Piece? current = null;
                var previousGlyph = -1;
                for (var i = 0; i < text.Length; i++)
                {
                    int cp = text[i];
                    if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        cp = char.ConvertToUtf32(text[i], text[i + 1]);
                        i++;
                    }

                    if (cp == '\r')
                    {
                        continue;
                    }

                    if (cp == '\n')
                    {
                        var nl = new Piece(face, style, false);
                        nl.Glyphs.Add(0);
                        nl.Texts.Add("\n");
                        nl.Offsets.Add(0);
                        pieces.Add(nl);
                        current = null;
                        continue;
                    }

                    var isSpace = cp == ' ' || cp == '\t' || cp == 0x200B;
                    if (current == null || current.IsSpace != isSpace || current.BreakAfter)
                    {
                        current = new Piece(face, style, isSpace);
                        pieces.Add(current);
                        previousGlyph = -1;
                    }

                    var glyph = cp == '\t' ? face.GlyphId(' ') : cp == 0x200B ? -1 : face.GlyphId(cp == 0xA0 ? ' ' : cp);
                    if (glyph == 0)
                    {
                        // Not in the font. Drop invisible format characters; show others as a
                        // replacement mark rather than .notdef, which PDF/A forbids. The text layer keeps the original.
                        if (cp < 0x10000 && char.GetUnicodeCategory((char)cp) == System.Globalization.UnicodeCategory.Format)
                        {
                            continue;
                        }

                        glyph = face.GlyphId(0xFFFD);
                        if (glyph == 0)
                        {
                            glyph = face.GlyphId('?');
                        }
                    }

                    if (glyph <= 0)
                    {
                        continue;
                    }

                    var kern = previousGlyph >= 0 ? face.Kerning1000(previousGlyph, glyph) * style.Size!.Value / 1000 : 0;
                    current.Offsets.Add(current.Width + kern);
                    current.Glyphs.Add(glyph);
                    current.Texts.Add(cp == '\t' ? " " : char.ConvertFromUtf32(cp));
                    current.Width += kern + (face.Advance1000(glyph) * style.Size!.Value / 1000 * (cp == '\t' ? 4 : 1));
                    previousGlyph = glyph;
                    if (!isSpace && (cp == '-' || cp == '/' || cp == 0x2013 || cp == 0x2014) && current.Glyphs.Count > 1)
                    {
                        current.BreakAfter = true;
                    }
                }
            }

            pieces.RemoveAll(p => p.Glyphs.Count == 0);
            return pieces;
        }

        private static string TotalPages(LayoutContext ctx)
        {
            ctx.UsedTotalPages = true;
            return ctx.TotalPages?.ToString(CultureInfo.InvariantCulture)
                ?? new string('8', Math.Max(2, ctx.PageNumber.ToString(CultureInfo.InvariantCulture).Length));
        }

        private static void Draw(DrawContext dc, Box box, List<TextLine> lines, TextAlignment alignment, double width)
        {
            var top = box.Y;
            foreach (var line in lines)
            {
                var slack = Math.Max(0, width - line.Width);
                var start = alignment switch
                {
                    TextAlignment.Center => slack / 2,
                    TextAlignment.Right => slack,
                    _ => 0,
                };

                var spaces = line.Pieces.Count(p => p.IsSpace);
                var extra = alignment == TextAlignment.Justify && !line.EndsParagraph && spaces > 0 ? slack / spaces : 0;
                var positions = new double[line.Pieces.Count];
                var shift = 0.0;
                for (var i = 0; i < line.Pieces.Count; i++)
                {
                    positions[i] = box.X + start + line.Pieces[i].X + shift;
                    if (line.Pieces[i].IsSpace)
                    {
                        shift += extra;
                    }
                }

                var baseline = top + line.Baseline;
                DrawBackgrounds(dc, line, positions, extra, top);
                DrawGlyphs(dc, line, positions, baseline);
                DrawDecorations(dc, line, positions, extra, baseline);
                top += line.Height;
            }
        }

        private static double PieceWidth(Piece p, double extra) => p.Width + (p.IsSpace ? extra : 0);

        private static void DrawBackgrounds(DrawContext dc, TextLine line, double[] x, double extra, double top)
        {
            for (var i = 0; i < line.Pieces.Count; i++)
            {
                if (line.Pieces[i].Style.Highlight is PdfColor bg)
                {
                    dc.FillRect(new Box(x[i], top, PieceWidth(line.Pieces[i], extra), line.Height), bg);
                }
            }
        }

        private static void DrawGlyphs(DrawContext dc, TextLine line, double[] x, double baseline)
        {
            var sb = new StringBuilder();
            PdfColor? color = null;
            var hex = new StringBuilder();
            dc.Save();
            for (var i = 0; i < line.Pieces.Count; i++)
            {
                var p = line.Pieces[i];
                var usage = dc.Font(p.Face);
                for (var g = 0; g < p.Glyphs.Count; g++)
                {
                    if (!usage.Glyphs.ContainsKey(p.Glyphs[g]))
                    {
                        usage.Glyphs[p.Glyphs[g]] = p.Texts[g];
                    }
                }

                if (p.IsSpace)
                {
                    continue; // positions are absolute, so spaces need not be drawn
                }

                var style = p.Style;
                var size = p.Size;
                if (color != style.ForeColor)
                {
                    color = style.ForeColor;
                    dc.SetFill(color!.Value);
                }

                sb.Clear().Append("BT /").Append(usage.ResourceName).Append(' ').Append(DrawContext.F(size)).Append(" Tf 1 0 0 1 ").Append(DrawContext.F(x[i])).Append(' ').Append(DrawContext.F(dc.FlipY(baseline))).Append(" Tm [");
                var cursor = 0.0;
                hex.Clear();
                for (var g = 0; g < p.Glyphs.Count; g++)
                {
                    var diff = p.Offsets[g] - cursor;
                    if (Math.Abs(diff) > 0.0005)
                    {
                        if (hex.Length > 0)
                        {
                            sb.Append('<').Append(hex).Append('>');
                            hex.Clear();
                        }

                        sb.Append(DrawContext.F(-diff * 1000 / size)).Append(' ');
                    }

                    hex.Append(p.Glyphs[g].ToString("X4", CultureInfo.InvariantCulture));
                    cursor = p.Offsets[g] + (p.Face.Advance1000(p.Glyphs[g]) * size / 1000);
                }

                if (hex.Length > 0)
                {
                    sb.Append('<').Append(hex).Append('>');
                }

                dc.Raw(sb.Append("] TJ ET\n").ToString());
            }

            dc.Restore();
        }

        private static void DrawDecorations(DrawContext dc, TextLine line, double[] x, double extra, double baseline)
        {
            for (var i = 0; i < line.Pieces.Count; i++)
            {
                var p = line.Pieces[i];
                var color = p.Style.ForeColor ?? PdfColor.Black;
                var w = PieceWidth(p, extra);
                if (p.Style.IsUnderline == true)
                {
                    var y = baseline - (p.Face.UnderlinePosition * p.Size);
                    dc.Line(x[i], y, x[i] + w, y, Math.Max(0.25, p.Face.UnderlineThickness * p.Size), color);
                }

                if (p.Style.IsStrikethrough == true)
                {
                    var y = baseline - (p.Face.StrikeoutPosition * p.Size);
                    dc.Line(x[i], y, x[i] + w, y, Math.Max(0.25, p.Face.StrikeoutThickness * p.Size), color);
                }
            }
        }
    }
}
