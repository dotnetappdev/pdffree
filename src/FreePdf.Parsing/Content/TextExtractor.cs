using System;
using System.Text;
using FreePdf.Parsing.Graphics;

namespace FreePdf.Parsing.Content
{
    /// <summary>
    /// Extracts plain text from a page in content order. Spaces and line breaks are inferred from glyph
    /// positions measured along each line's own direction, so rotated text stays together.
    /// </summary>
    public sealed class TextExtractor : ContentProcessor
    {
        private readonly StringBuilder _text = new StringBuilder();
        private bool _hasPrevious;
        private double _prevEndX;
        private double _prevEndY;
        private double _dirX = 1;
        private double _dirY;
        private double _prevSize;
        private bool _prevWasSpace;

        /// <summary>Extracts the text of a page.</summary>
        public static string Extract(PdfPageObject page)
        {
            var extractor = new TextExtractor();
            extractor.ProcessPage(page, PdfMatrix.Identity, annotations: false);
            return extractor._text.ToString().TrimEnd();
        }

        /// <inheritdoc />
        protected override void OnGlyph(in GlyphInfo glyph)
        {
            var text = glyph.Unicode;
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            var m = glyph.TextRenderingMatrix.Multiply(State.Ctm);
            m.Transform(0, 0, out var x, out var y);
            m.Transform(glyph.Advance, 0, out var endX, out var endY);
            var size = Math.Max(1, Math.Sqrt((m.C * m.C) + (m.D * m.D)));

            // Baseline direction of this glyph.
            var len = Math.Sqrt((m.A * m.A) + (m.B * m.B));
            var dirX = len > 1e-9 ? m.A / len : 1;
            var dirY = len > 1e-9 ? m.B / len : 0;

            if (_hasPrevious)
            {
                var dx = x - _prevEndX;
                var dy = y - _prevEndY;
                var along = (dx * _dirX) + (dy * _dirY);
                var across = (-dx * _dirY) + (dy * _dirX);
                var sameDirection = (dirX * _dirX) + (dirY * _dirY) > 0.99;
                var sameLine = sameDirection && Math.Abs(across) < 0.5 * Math.Max(size, _prevSize);
                if (!sameLine)
                {
                    _text.Append('\n');
                }
                else if (text != " " && !_prevWasSpace && (along > 0.15 * size || along < -size))
                {
                    _text.Append(' ');
                }
            }

            _text.Append(text);
            _hasPrevious = true;
            _prevEndX = endX;
            _prevEndY = endY;
            _dirX = dirX;
            _dirY = dirY;
            _prevSize = size;
            _prevWasSpace = text![text.Length - 1] == ' ';
        }
    }
}
