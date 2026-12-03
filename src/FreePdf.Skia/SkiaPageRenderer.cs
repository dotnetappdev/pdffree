using System;
using System.Collections.Generic;
using FreePdf.Parsing;
using FreePdf.Parsing.Content;
using FreePdf.Parsing.Graphics;
using SkiaSharp;

namespace FreePdf.Skia
{
    /// <summary>Draws content-stream output onto an <see cref="SKCanvas"/>.</summary>
    internal sealed class SkiaPageRenderer : ContentProcessor, IDisposable
    {
        private const int MaxPatternDepth = 3;
        private readonly SKCanvas _canvas;
        private readonly int _patternDepth;
        private readonly Dictionary<PdfPath, SKPath> _glyphPaths = new Dictionary<PdfPath, SKPath>();
        private readonly Dictionary<PdfStream, SKImage?> _images = new Dictionary<PdfStream, SKImage?>();
        private SKPath? _textClip;
        private bool _textClipUsed;

        public SkiaPageRenderer(SKCanvas canvas, int patternDepth = 0)
        {
            _canvas = canvas;
            _patternDepth = patternDepth;
        }

        public void Dispose()
        {
            foreach (var p in _glyphPaths.Values)
            {
                p.Dispose();
            }

            foreach (var i in _images.Values)
            {
                i?.Dispose();
            }

            _textClip?.Dispose();
        }

        /// <summary>Maps page space to pixels for a target size, honouring the crop box and /Rotate.</summary>
        public static PdfMatrix DeviceMatrix(PdfPageObject page, int width, int height)
        {
            var box = page.CropBox;
            double x0 = box.Left, y0 = box.Bottom, x1 = box.Right, y1 = box.Top;
            switch (page.Rotate)
            {
                case 90:
                {
                    var sx = width / box.Height;
                    var sy = height / box.Width;
                    return new PdfMatrix(0, sy, sx, 0, -y0 * sx, -x0 * sy);
                }

                case 180:
                {
                    var sx = width / box.Width;
                    var sy = height / box.Height;
                    return new PdfMatrix(-sx, 0, 0, sy, x1 * sx, -y0 * sy);
                }

                case 270:
                {
                    var sx = width / box.Height;
                    var sy = height / box.Width;
                    return new PdfMatrix(0, -sy, -sx, 0, y1 * sx, x1 * sy);
                }

                default:
                {
                    var sx = width / box.Width;
                    var sy = height / box.Height;
                    return new PdfMatrix(sx, 0, 0, -sy, -x0 * sx, y1 * sy);
                }
            }
        }

        public static SKMatrix ToSk(PdfMatrix m) => new SKMatrix((float)m.A, (float)m.C, (float)m.E, (float)m.B, (float)m.D, (float)m.F, 0, 0, 1);

        public static SKPath ToSk(PdfPath path)
        {
            var sk = new SKPath();
            var pts = path.Points;
            var p = 0;
            foreach (var verb in path.Verbs)
            {
                switch (verb)
                {
                    case PathVerb.MoveTo:
                        sk.MoveTo((float)pts[p], (float)pts[p + 1]);
                        p += 2;
                        break;
                    case PathVerb.LineTo:
                        sk.LineTo((float)pts[p], (float)pts[p + 1]);
                        p += 2;
                        break;
                    case PathVerb.QuadTo:
                        sk.QuadTo((float)pts[p], (float)pts[p + 1], (float)pts[p + 2], (float)pts[p + 3]);
                        p += 4;
                        break;
                    case PathVerb.CubicTo:
                        sk.CubicTo((float)pts[p], (float)pts[p + 1], (float)pts[p + 2], (float)pts[p + 3], (float)pts[p + 4], (float)pts[p + 5]);
                        p += 6;
                        break;
                    case PathVerb.Close:
                        sk.Close();
                        break;
                }
            }

            return sk;
        }

        /// <summary>Runs standalone content (a tiling pattern cell) with a fresh state.</summary>
        public void RunStandalone(byte[] content, PdfDictionary? resources, PdfColorSpace? lockedSpace, double[]? lockedColor)
        {
            ResetState(PdfMatrix.Identity);
            if (lockedSpace != null && lockedColor != null)
            {
                State.FillColorSpace = State.StrokeColorSpace = lockedSpace;
                State.FillColor = State.StrokeColor = lockedColor;
                State.ColorLocked = true;
            }

            Process(content, resources);
        }

        protected override void OnSaveState() => _canvas.Save();

        protected override void OnRestoreState() => _canvas.Restore();

        protected override void OnBeginGroup(double alpha, string blendMode)
        {
            using var paint = new SKPaint { Color = new SKColor(0, 0, 0, ToByte(alpha)), BlendMode = Blend(blendMode) };
            _canvas.SaveLayer(paint);
        }

        protected override void OnEndGroup() => _canvas.Restore();

        protected override void OnFillPath(PdfPath path, bool evenOdd)
        {
            using var sk = ToSk(path);
            sk.FillType = evenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
            _canvas.SetMatrix(ToSk(State.Ctm));
            using var paint = CreatePaint(fill: true);
            _canvas.DrawPath(sk, paint);
        }

        protected override void OnStrokePath(PdfPath path)
        {
            using var sk = ToSk(path);
            _canvas.SetMatrix(ToSk(State.Ctm));
            using var paint = CreatePaint(fill: false);

            // Like other viewers, never draw a stroke thinner than one device pixel: hairlines
            // (width 0) and very thin rules would otherwise fade away under anti-aliasing.
            var m = State.Ctm;
            var scale = Math.Sqrt(Math.Abs((m.A * m.D) - (m.B * m.C)));
            if (scale > 0 && paint.StrokeWidth * scale < 1)
            {
                paint.StrokeWidth = (float)(1 / scale);
            }

            _canvas.DrawPath(sk, paint);
        }

        protected override void OnClip(PdfPath path, bool evenOdd)
        {
            using var sk = ToSk(path);
            sk.FillType = evenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
            _canvas.SetMatrix(ToSk(State.Ctm));
            _canvas.ClipPath(sk, SKClipOperation.Intersect, antialias: true);
        }

        protected override void OnBeginText()
        {
            _textClip?.Dispose();
            _textClip = null;
            _textClipUsed = false;
        }

        protected override void OnEndText()
        {
            if (_textClipUsed)
            {
                _canvas.ResetMatrix();
                _canvas.ClipPath(_textClip ?? new SKPath(), SKClipOperation.Intersect, antialias: true);
                _textClip?.Dispose();
                _textClip = null;
                _textClipUsed = false;
            }
        }

        protected override void OnGlyph(in GlyphInfo glyph)
        {
            var mode = State.RenderMode;
            if (glyph.Font.IsType3)
            {
                if (mode != 3 && mode != 7)
                {
                    RunType3Glyph(glyph);
                }

                return;
            }

            if (mode >= 4)
            {
                _textClipUsed = true;
            }

            if (mode == 3 || !(glyph.Font.GetGlyphPath(glyph.Code) is PdfPath outline))
            {
                return;
            }

            if (!_glyphPaths.TryGetValue(outline, out var textSpacePath))
            {
                textSpacePath = ToSk(outline);
                _glyphPaths[outline] = textSpacePath;
            }

            using var userPath = new SKPath();
            textSpacePath.Transform(ToSk(glyph.TextRenderingMatrix), userPath);
            _canvas.SetMatrix(ToSk(State.Ctm));

            if (mode == 0 || mode == 2 || mode == 4 || mode == 6)
            {
                using var paint = CreatePaint(fill: true);
                _canvas.DrawPath(userPath, paint);
            }

            if (mode == 1 || mode == 2 || mode == 5 || mode == 6)
            {
                using var paint = CreatePaint(fill: false);
                _canvas.DrawPath(userPath, paint);
            }

            if (mode >= 4)
            {
                _textClip ??= new SKPath();
                using var devicePath = new SKPath();
                userPath.Transform(ToSk(State.Ctm), devicePath);
                _textClip.AddPath(devicePath);
            }
        }

        protected override void OnImage(PdfStream image)
        {
            if (!_images.TryGetValue(image, out var skImage))
            {
                skImage = CreateImage(image, out _);
                _images[image] = skImage;
            }

            if (skImage == null)
            {
                return;
            }

            // Image space: unit square, first row at the top.
            var m = new PdfMatrix(1.0 / skImage.Width, 0, 0, -1.0 / skImage.Height, 0, 1).Multiply(State.Ctm);
            _canvas.SetMatrix(ToSk(m));
            var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
            if (skImage.ColorType == SKColorType.Alpha8)
            {
                // Stencil mask: paint the fill colour (or pattern) through it.
                using var paint = CreatePaint(fill: true);
                _canvas.DrawImage(skImage, 0, 0, sampling, paint);
            }
            else
            {
                using var paint = new SKPaint { Color = new SKColor(255, 255, 255, ToByte(State.FillAlpha)), BlendMode = Blend(State.BlendMode) };
                _canvas.DrawImage(skImage, 0, 0, sampling, paint);
            }
        }

        protected override void OnShading(PdfShading shading)
        {
            using var shader = CreateShader(shading, SKMatrix.Identity);
            if (shader == null)
            {
                return;
            }

            _canvas.Save();
            _canvas.SetMatrix(ToSk(State.Ctm));
            if (shading.BBox is PdfRectangle bbox)
            {
                _canvas.ClipRect(new SKRect((float)bbox.Left, (float)bbox.Bottom, (float)bbox.Right, (float)bbox.Top), SKClipOperation.Intersect, true);
            }

            using var paint = new SKPaint { Shader = shader, IsAntialias = true, BlendMode = Blend(State.BlendMode), Color = new SKColor(0, 0, 0, ToByte(State.FillAlpha)) };
            _canvas.DrawPaint(paint);
            _canvas.Restore();
        }

        private SKImage? CreateImage(PdfStream image, out bool stencil)
        {
            stencil = false;
            var decoded = PdfImageDecoder.Decode(image, Resources, SkiaJpegDecoder.Instance);
            if (decoded == null)
            {
                return null;
            }

            stencil = decoded.IsStencil;
            var info = decoded.IsStencil
                ? new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Alpha8, SKAlphaType.Premul)
                : new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
            return SKImage.FromPixelCopy(info, decoded.Pixels, info.RowBytes);
        }

        private SKPaint CreatePaint(bool fill)
        {
            var paint = new SKPaint
            {
                IsAntialias = true,
                Style = fill ? SKPaintStyle.Fill : SKPaintStyle.Stroke,
                BlendMode = Blend(State.BlendMode),
            };

            var alpha = fill ? State.FillAlpha : State.StrokeAlpha;
            var pattern = fill ? State.FillPattern : State.StrokePattern;
            var space = fill ? State.FillColorSpace : State.StrokeColorSpace;
            var components = fill ? State.FillColor : State.StrokeColor;

            if (pattern != null && space.IsPattern)
            {
                paint.Shader = CreatePatternShader(pattern, space as PdfColorSpace.PatternSpace, components);
                paint.Color = new SKColor(0, 0, 0, ToByte(alpha));
            }
            else
            {
                space.ToRgb(components, out var r, out var g, out var b);
                paint.Color = new SKColor(ToByte(r), ToByte(g), ToByte(b), ToByte(alpha));
            }

            if (!fill)
            {
                paint.StrokeWidth = (float)Math.Max(0, State.LineWidth);
                paint.StrokeCap = State.LineCap == 1 ? SKStrokeCap.Round : State.LineCap == 2 ? SKStrokeCap.Square : SKStrokeCap.Butt;
                paint.StrokeJoin = State.LineJoin == 1 ? SKStrokeJoin.Round : State.LineJoin == 2 ? SKStrokeJoin.Bevel : SKStrokeJoin.Miter;
                paint.StrokeMiter = (float)Math.Max(1, State.MiterLimit);
                var dash = State.DashArray;
                if (dash.Length > 0)
                {
                    var intervals = new List<float>();
                    double total = 0;
                    foreach (var d in dash)
                    {
                        intervals.Add((float)Math.Max(0, d));
                        total += Math.Max(0, d);
                    }

                    if (intervals.Count % 2 == 1)
                    {
                        intervals.AddRange(intervals.ToArray());
                    }

                    if (total > 0)
                    {
                        paint.PathEffect = SKPathEffect.CreateDash(intervals.ToArray(), (float)State.DashPhase);
                    }
                }
            }

            return paint;
        }

        private SKShader? CreatePatternShader(PdfPattern pattern, PdfColorSpace.PatternSpace? space, double[] components)
        {
            // Pattern space -> default space of the page/form (PatternBase) -> back to the user space we draw in.
            var local = ToSk(pattern.Matrix.Multiply(PatternBase).Multiply(State.Ctm.Invert()));
            switch (pattern)
            {
                case PdfShadingPattern sp:
                    return CreateShader(sp.Shading, local);
                case PdfTilingPattern tp when _patternDepth < MaxPatternDepth:
                {
                    var cell = new SKRect((float)tp.BBox.Left, (float)tp.BBox.Bottom, (float)tp.BBox.Right, (float)tp.BBox.Top);
                    using var recorder = new SKPictureRecorder();
                    var canvas = recorder.BeginRecording(cell);
                    using (var sub = new SkiaPageRenderer(canvas, _patternDepth + 1))
                    {
                        sub.RunStandalone(tp.Content.GetData(), tp.Resources ?? Resources, tp.PaintType == 2 ? space?.Underlying : null, tp.PaintType == 2 ? components : null);
                    }

                    using var picture = recorder.EndRecording();
                    var tile = new SKRect(cell.Left, cell.Top, cell.Left + (float)tp.XStep, cell.Top + (float)tp.YStep);
                    return SKShader.CreatePicture(picture, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, local, tile);
                }

                default:
                    return null;
            }
        }

        private static SKShader? CreateShader(PdfShading shading, SKMatrix local)
        {
            const int Stops = 256;
            var c = shading.Coords;
            var t0 = shading.Domain.Length >= 2 ? shading.Domain[0] : 0;
            var t1 = shading.Domain.Length >= 2 ? shading.Domain[1] : 1;
            SKColor[] Colors()
            {
                var colors = new SKColor[Stops];
                for (var i = 0; i < Stops; i++)
                {
                    shading.ColorAt(t0 + ((t1 - t0) * i / (Stops - 1)), out var r, out var g, out var b);
                    colors[i] = new SKColor(ToByte(r), ToByte(g), ToByte(b));
                }

                return colors;
            }

            float[] Positions()
            {
                var p = new float[Stops];
                for (var i = 0; i < Stops; i++)
                {
                    p[i] = i / (float)(Stops - 1);
                }

                return p;
            }

            var mode = shading.ExtendStart || shading.ExtendEnd ? SKShaderTileMode.Clamp : SKShaderTileMode.Decal;
            switch (shading.Type)
            {
                case 2 when c.Length >= 4:
                    return SKShader.CreateLinearGradient(new SKPoint((float)c[0], (float)c[1]), new SKPoint((float)c[2], (float)c[3]), Colors(), Positions(), mode, local);
                case 3 when c.Length >= 6:
                    return SKShader.CreateTwoPointConicalGradient(new SKPoint((float)c[0], (float)c[1]), (float)c[2], new SKPoint((float)c[3], (float)c[4]), (float)c[5], Colors(), Positions(), mode, local);
                case 1:
                {
                    // Function-based: sample into a small bitmap over the domain.
                    var d = shading.Domain.Length >= 4 ? shading.Domain : new double[] { 0, 1, 0, 1 };
                    const int Size = 128;
                    using var bitmap = new SKBitmap(Size, Size);
                    for (var y = 0; y < Size; y++)
                    {
                        for (var x = 0; x < Size; x++)
                        {
                            var u = d[0] + ((d[1] - d[0]) * (x + 0.5) / Size);
                            var v = d[2] + ((d[3] - d[2]) * (y + 0.5) / Size);
                            shading.ColorAt(new[] { u, v }, out var r, out var g, out var b);
                            bitmap.SetPixel(x, y, new SKColor(ToByte(r), ToByte(g), ToByte(b)));
                        }
                    }

                    var toDomain = new PdfMatrix((d[1] - d[0]) / Size, 0, 0, (d[3] - d[2]) / Size, d[0], d[2]).Multiply(shading.Matrix);
                    var matrix = SKMatrix.Concat(local, ToSk(toDomain));
                    using var image = SKImage.FromBitmap(bitmap);
                    return image.ToShader(SKShaderTileMode.Decal, SKShaderTileMode.Decal, new SKSamplingOptions(SKFilterMode.Linear), matrix);
                }

                default:
                    // Mesh shadings (types 4-7) are not drawn yet.
                    return null;
            }
        }

        private static byte ToByte(double v) => (byte)(v <= 0 ? 0 : v >= 1 ? 255 : (int)((v * 255) + 0.5));

        private static SKBlendMode Blend(string mode) => mode switch
        {
            "Multiply" => SKBlendMode.Multiply,
            "Screen" => SKBlendMode.Screen,
            "Overlay" => SKBlendMode.Overlay,
            "Darken" => SKBlendMode.Darken,
            "Lighten" => SKBlendMode.Lighten,
            "ColorDodge" => SKBlendMode.ColorDodge,
            "ColorBurn" => SKBlendMode.ColorBurn,
            "HardLight" => SKBlendMode.HardLight,
            "SoftLight" => SKBlendMode.SoftLight,
            "Difference" => SKBlendMode.Difference,
            "Exclusion" => SKBlendMode.Exclusion,
            "Hue" => SKBlendMode.Hue,
            "Saturation" => SKBlendMode.Saturation,
            "Color" => SKBlendMode.Color,
            "Luminosity" => SKBlendMode.Luminosity,
            _ => SKBlendMode.SrcOver,
        };
    }
}
