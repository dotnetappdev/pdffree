using System;
using System.Collections.Generic;
using System.Text;
using FreePdf.Layout.Barcodes;
using FreePdf.Layout.Writing;

namespace FreePdf.Layout.Elements
{
    /// <summary>A square QR code drawn as vector rectangles, as wide as it is given (up to the remaining height).</summary>
    internal sealed class QrCodeElement : Element
    {
        private readonly QrCode _code;

        public QrCodeElement(QrCode code) => _code = code;

        public PdfColor Color { get; set; } = PdfColor.Black;

        public PdfColor? Background { get; set; }

        public int QuietZone { get; set; } = 4;

        public override double MaxContentWidth(LayoutContext ctx) => (_code.Size + 2 * QuietZone) * 2.5;

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            var side = width;
            if (side > height + 0.001)
            {
                if (!atTop)
                {
                    return LayoutResult.None;
                }

                side = height;
            }

            var code = _code;
            var color = Color;
            var background = Background;
            var quiet = QuietZone;
            return LayoutResult.Full(new DelegateFragment(side, side, (dc, box) =>
            {
                if (background.HasValue)
                {
                    dc.FillRect(new Box(box.X, box.Y, side, side), background.Value);
                }

                var module = side / (code.Size + 2 * quiet);
                var sb = new StringBuilder();
                for (var y = 0; y < code.Size; y++)
                {
                    for (var x = 0; x < code.Size; x++)
                    {
                        if (!code[x, y])
                        {
                            continue;
                        }

                        var start = x;
                        while (x + 1 < code.Size && code[x + 1, y])
                        {
                            x++;
                        }

                        // Overlap rows by a hair so viewers do not show seams between them.
                        var top = box.Y + (quiet + y) * module;
                        sb.Append(DrawContext.F(box.X + (quiet + start) * module)).Append(' ')
                            .Append(DrawContext.F(dc.FlipY(top + module + 0.01))).Append(' ')
                            .Append(DrawContext.F((x - start + 1) * module)).Append(' ')
                            .Append(DrawContext.F(module + 0.01)).Append(" re\n");
                    }
                }

                dc.Save();
                dc.SetFill(color);
                dc.Raw(sb.Append("f\n").ToString());
                dc.Restore();
            }));
        }
    }

    /// <summary>A Code 128 barcode: bars across the available width, optionally with the text underneath.</summary>
    internal sealed class Code128Element : Element
    {
        private readonly Code128 _code;

        public Code128Element(Code128 code) => _code = code;

        public PdfColor Color { get; set; } = PdfColor.Black;

        public double BarHeight { get; set; } = 40;

        public bool ShowText { get; set; } = true;

        public double FontSize { get; set; } = 9;

        private int TotalModules => _code.ModuleCount + 20; // 10-module quiet zone each side

        public override double MaxContentWidth(LayoutContext ctx) => TotalModules * 1.0;

        public override LayoutResult Layout(LayoutContext ctx, double width, double height, bool atTop)
        {
            Fragment? caption = null;
            if (ShowText)
            {
                var text = new TextElement(
                    new List<TextRun> { new TextRun(_code.Text, TextStyle.Default.FontSize(FontSize).FontColor(Color)) },
                    TextAlignment.Center);
                var r = text.Layout(ctx, width, double.PositiveInfinity, true);
                caption = r.Fragment;
            }

            var gap = caption == null ? 0 : 2;
            var total = BarHeight + gap + (caption?.Height ?? 0);
            if (total > height + 0.001)
            {
                if (!atTop)
                {
                    return LayoutResult.None;
                }

                total = height;
            }

            var code = _code;
            var color = Color;
            var barHeight = Math.Max(0, total - gap - (caption?.Height ?? 0));
            var modules = TotalModules;
            return LayoutResult.Full(new DelegateFragment(width, total, (dc, box) =>
            {
                var module = box.Width / modules;
                var x = box.X + 10 * module;
                var sb = new StringBuilder();
                for (var i = 0; i < code.Widths.Count; i++)
                {
                    var w = code.Widths[i] * module;
                    if (i % 2 == 0)
                    {
                        sb.Append(DrawContext.F(x)).Append(' ').Append(DrawContext.F(dc.FlipY(box.Y + barHeight))).Append(' ')
                            .Append(DrawContext.F(w)).Append(' ').Append(DrawContext.F(barHeight)).Append(" re\n");
                    }

                    x += w;
                }

                dc.Save();
                dc.SetFill(color);
                dc.Raw(sb.Append("f\n").ToString());
                dc.Restore();
                caption?.Draw(dc, new Box(box.X, box.Y + barHeight + gap, box.Width, caption.Height));
            }));
        }
    }
}
