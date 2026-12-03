using System;
using System.Collections.Generic;
using FreePdf.Parsing.Fonts;
using FreePdf.Parsing.Graphics;

namespace FreePdf.Parsing.Content
{
    /// <summary>A glyph being shown.</summary>
    public readonly struct GlyphInfo
    {
        internal GlyphInfo(PdfFont font, CharCode code, string? unicode, PdfMatrix textRenderingMatrix, double advance, double fontSize)
        {
            Font = font;
            Code = code;
            Unicode = unicode;
            TextRenderingMatrix = textRenderingMatrix;
            Advance = advance;
            FontSize = fontSize;
        }

        /// <summary>The font.</summary>
        public PdfFont Font { get; }

        /// <summary>The character code.</summary>
        public CharCode Code { get; }

        /// <summary>Unicode text, or null.</summary>
        public string? Unicode { get; }

        /// <summary>Maps text space (glyph outlines from <see cref="PdfFont.GetGlyphPath"/>) to user space; combine with the CTM for device space.</summary>
        public PdfMatrix TextRenderingMatrix { get; }

        /// <summary>Horizontal advance in unscaled text space (before the text rendering matrix).</summary>
        public double Advance { get; }

        /// <summary>Font size from Tf.</summary>
        public double FontSize { get; }
    }

    /// <summary>
    /// Interprets content streams (ISO 32000-2, Annex A operators): maintains the graphics state and calls
    /// overridable hooks for paths, clips, glyphs, images and shadings. Renderers and text extractors derive from it.
    /// Errors in individual operators are skipped so that damaged content still produces output.
    /// </summary>
    public abstract class ContentProcessor
    {
        private const int MaxFormDepth = 24;
        private readonly Stack<GraphicsState> _stack = new Stack<GraphicsState>();
        private readonly HashSet<PdfStream> _activeForms = new HashSet<PdfStream>();
        private PdfPath _path = new PdfPath();
        private int? _pendingClip;
        private PdfDictionary _resources = new PdfDictionary();
        private int _depth;

        /// <summary>The current graphics state.</summary>
        protected GraphicsState State { get; private set; } = new GraphicsState();

        /// <summary>The CTM at the start of the current content stream: the base space for patterns.</summary>
        protected PdfMatrix PatternBase { get; private set; } = PdfMatrix.Identity;

        /// <summary>Current resources.</summary>
        protected PdfDictionary Resources => _resources;

        /// <summary>The text matrix (Tm).</summary>
        protected PdfMatrix TextMatrix { get; private set; } = PdfMatrix.Identity;

        private PdfMatrix _textLineMatrix = PdfMatrix.Identity;

        /// <summary>Processes a page's content, then (optionally) its annotation appearances.</summary>
        public void ProcessPage(PdfPageObject page, PdfMatrix initialCtm, bool annotations)
        {
            State = new GraphicsState { Ctm = initialCtm };
            PatternBase = initialCtm;
            Process(page.GetContent(), page.Resources);
            if (annotations)
            {
                foreach (var annot in page.GetAnnotations())
                {
                    try
                    {
                        ProcessAnnotation(annot, initialCtm);
                    }
                    catch (Exception ex) when (IsRecoverable(ex))
                    {
                    }
                }
            }
        }

        /// <summary>Starts from a fresh graphics state (used for pattern cells and other standalone content).</summary>
        protected void ResetState(PdfMatrix ctm)
        {
            State = new GraphicsState { Ctm = ctm };
            PatternBase = ctm;
        }

        /// <summary>Runs a content stream with the given resources in the current state.</summary>
        public void Process(byte[] content, PdfDictionary? resources)
        {
            var savedResources = _resources;
            var savedPath = _path;
            var stackDepth = _stack.Count;
            _resources = resources ?? new PdfDictionary();
            _path = new PdfPath();
            try
            {
                foreach (var op in ContentParser.Parse(content))
                {
                    try
                    {
                        Execute(op.Operator, op.Operands);
                    }
                    catch (Exception ex) when (IsRecoverable(ex))
                    {
                        // Skip the bad operator.
                    }
                }
            }
            finally
            {
                // Unbalanced q inside this stream: restore to where we started.
                while (_stack.Count > stackDepth)
                {
                    RestoreState();
                }

                _resources = savedResources;
                _path = savedPath;
            }
        }

        // ---- Hooks -----------------------------------------------------------------------

        /// <summary>Called for q.</summary>
        protected virtual void OnSaveState()
        {
        }

        /// <summary>Called for Q.</summary>
        protected virtual void OnRestoreState()
        {
        }

        /// <summary>Fill a path (user space; use <see cref="State"/>.Ctm).</summary>
        protected virtual void OnFillPath(PdfPath path, bool evenOdd)
        {
        }

        /// <summary>Stroke a path.</summary>
        protected virtual void OnStrokePath(PdfPath path)
        {
        }

        /// <summary>Intersect the clip with a path.</summary>
        protected virtual void OnClip(PdfPath path, bool evenOdd)
        {
        }

        /// <summary>Show a glyph.</summary>
        protected virtual void OnGlyph(in GlyphInfo glyph)
        {
        }

        /// <summary>Called at BT.</summary>
        protected virtual void OnBeginText()
        {
        }

        /// <summary>Called at ET.</summary>
        protected virtual void OnEndText()
        {
        }

        /// <summary>Called before a transparency group is drawn; everything until <see cref="OnEndGroup"/> is composited together.</summary>
        /// <param name="alpha">The constant alpha to composite the group with.</param>
        /// <param name="blendMode">The blend mode to composite the group with.</param>
        protected virtual void OnBeginGroup(double alpha, string blendMode)
        {
        }

        /// <summary>Called after a transparency group has been drawn.</summary>
        protected virtual void OnEndGroup()
        {
        }

        /// <summary>Paint an image XObject or inline image into the unit square of the CTM.</summary>
        protected virtual void OnImage(PdfStream image)
        {
        }

        /// <summary>Paint a shading over the current clip (sh).</summary>
        protected virtual void OnShading(PdfShading shading)
        {
        }

        // ---- Helpers for subclasses ------------------------------------------------------

        /// <summary>Runs a Type 3 glyph procedure for a glyph.</summary>
        protected void RunType3Glyph(in GlyphInfo glyph)
        {
            if (!(glyph.Font is Type3Font t3) || !(t3.GetCharProc(glyph.Code) is PdfStream proc) || _depth > MaxFormDepth || !_activeForms.Add(proc))
            {
                return;
            }

            try
            {
                SaveState();
                State.Ctm = t3.FontMatrix.Multiply(glyph.TextRenderingMatrix).Multiply(State.Ctm);
                var savedText = TextMatrix;
                var savedLine = _textLineMatrix;
                _depth++;
                Process(proc.GetData(), t3.Resources ?? _resources);
                _depth--;
                TextMatrix = savedText;
                _textLineMatrix = savedLine;
                RestoreState();
            }
            finally
            {
                _activeForms.Remove(proc);
            }
        }

        /// <summary>Whether an exception is one the processor should swallow to keep going.</summary>
        protected static bool IsRecoverable(Exception ex)
            => !(ex is OutOfMemoryException || ex is StackOverflowException || ex is OperationCanceledException || ex is ObjectDisposedException);

        // ---- Execution ------------------------------------------------------------------

        private static double N(IReadOnlyList<PdfObject> ops, int i) => i < ops.Count && ops[i] is PdfNumber n ? n.Value : 0;

        private void Execute(string op, IReadOnlyList<PdfObject> o)
        {
            switch (op)
            {
                // Graphics state
                case "q": SaveState(); break;
                case "Q": RestoreState(); break;
                case "cm":
                    if (o.Count >= 6)
                    {
                        State.Ctm = new PdfMatrix(N(o, 0), N(o, 1), N(o, 2), N(o, 3), N(o, 4), N(o, 5)).Multiply(State.Ctm);
                    }

                    break;
                case "w": State.LineWidth = N(o, 0); break;
                case "J": State.LineCap = (int)N(o, 0); break;
                case "j": State.LineJoin = (int)N(o, 0); break;
                case "M": State.MiterLimit = N(o, 0); break;
                case "d":
                    if (o.Count >= 2 && o[0] is PdfArray dash)
                    {
                        State.DashArray = dash.ToNumbers();
                        State.DashPhase = N(o, 1);
                    }

                    break;
                case "gs":
                    if (o.Count > 0 && o[0] is PdfName gsName && _resources.GetDictionary("ExtGState")?.GetDictionary(gsName.Value) is PdfDictionary gs)
                    {
                        ApplyExtGState(gs);
                    }

                    break;

                // Path construction
                case "m": _path.MoveTo(N(o, 0), N(o, 1)); break;
                case "l": _path.LineTo(N(o, 0), N(o, 1)); break;
                case "c": _path.CubicTo(N(o, 0), N(o, 1), N(o, 2), N(o, 3), N(o, 4), N(o, 5)); break;
                case "v": _path.CubicTo(_path.CurrentX, _path.CurrentY, N(o, 0), N(o, 1), N(o, 2), N(o, 3)); break;
                case "y": _path.CubicTo(N(o, 0), N(o, 1), N(o, 2), N(o, 3), N(o, 2), N(o, 3)); break;
                case "h": _path.Close(); break;
                case "re": _path.Rectangle(N(o, 0), N(o, 1), N(o, 2), N(o, 3)); break;

                // Painting
                case "S": Paint(false, false, true, false); break;
                case "s": Paint(true, false, true, false); break;
                case "f":
                case "F": Paint(false, true, false, false); break;
                case "f*": Paint(false, true, false, true); break;
                case "B": Paint(false, true, true, false); break;
                case "B*": Paint(false, true, true, true); break;
                case "b": Paint(true, true, true, false); break;
                case "b*": Paint(true, true, true, true); break;
                case "n": Paint(false, false, false, false); break;
                case "W": _pendingClip = 0; break;
                case "W*": _pendingClip = 1; break;

                // Colour
                case "CS":
                    if (!State.ColorLocked && o.Count > 0)
                    {
                        State.StrokeColorSpace = PdfColorSpace.Create(o[0], _resources);
                        State.StrokeColor = State.StrokeColorSpace.InitialColor;
                        State.StrokePattern = null;
                    }

                    break;
                case "cs":
                    if (!State.ColorLocked && o.Count > 0)
                    {
                        State.FillColorSpace = PdfColorSpace.Create(o[0], _resources);
                        State.FillColor = State.FillColorSpace.InitialColor;
                        State.FillPattern = null;
                    }

                    break;
                case "SC":
                case "SCN":
                    if (!State.ColorLocked)
                    {
                        State.StrokeColor = Components(o, out var pattern);
                        State.StrokePattern = pattern != null ? PdfPattern.Create(_resources.GetDictionary("Pattern")?.Get(pattern), _resources) : null;
                    }

                    break;
                case "sc":
                case "scn":
                    if (!State.ColorLocked)
                    {
                        State.FillColor = Components(o, out var pattern);
                        State.FillPattern = pattern != null ? PdfPattern.Create(_resources.GetDictionary("Pattern")?.Get(pattern), _resources) : null;
                    }

                    break;
                case "G": SetStroke(PdfColorSpace.Gray, o, 1); break;
                case "g": SetFill(PdfColorSpace.Gray, o, 1); break;
                case "RG": SetStroke(PdfColorSpace.Rgb, o, 3); break;
                case "rg": SetFill(PdfColorSpace.Rgb, o, 3); break;
                case "K": SetStroke(PdfColorSpace.Cmyk, o, 4); break;
                case "k": SetFill(PdfColorSpace.Cmyk, o, 4); break;

                // Text
                case "BT":
                    TextMatrix = _textLineMatrix = PdfMatrix.Identity;
                    OnBeginText();
                    break;
                case "ET": OnEndText(); break;
                case "Tc": State.CharSpacing = N(o, 0); break;
                case "Tw": State.WordSpacing = N(o, 0); break;
                case "Tz": State.HorizontalScaling = N(o, 0) / 100.0; break;
                case "TL": State.Leading = N(o, 0); break;
                case "Ts": State.Rise = N(o, 0); break;
                case "Tr": State.RenderMode = (int)N(o, 0); break;
                case "Tf":
                    if (o.Count >= 2 && o[0] is PdfName fontName)
                    {
                        State.FontSize = N(o, 1);
                        if (_resources.GetDictionary("Font")?.GetDictionary(fontName.Value) is PdfDictionary fd)
                        {
                            State.Font = PdfFont.Create(fd);
                        }
                    }

                    break;
                case "Td": NextLine(N(o, 0), N(o, 1)); break;
                case "TD":
                    State.Leading = -N(o, 1);
                    NextLine(N(o, 0), N(o, 1));
                    break;
                case "Tm":
                    TextMatrix = _textLineMatrix = new PdfMatrix(N(o, 0), N(o, 1), N(o, 2), N(o, 3), N(o, 4), N(o, 5));
                    break;
                case "T*": NextLine(0, -State.Leading); break;
                case "Tj":
                    if (o.Count > 0 && o[0] is PdfString tj)
                    {
                        ShowText(tj.Bytes);
                    }

                    break;
                case "'":
                    NextLine(0, -State.Leading);
                    if (o.Count > 0 && o[0] is PdfString q1)
                    {
                        ShowText(q1.Bytes);
                    }

                    break;
                case "\"":
                    State.WordSpacing = N(o, 0);
                    State.CharSpacing = N(o, 1);
                    NextLine(0, -State.Leading);
                    if (o.Count > 2 && o[2] is PdfString q2)
                    {
                        ShowText(q2.Bytes);
                    }

                    break;
                case "TJ":
                    if (o.Count > 0 && o[0] is PdfArray tjArray)
                    {
                        foreach (var item in tjArray)
                        {
                            if (item is PdfString s)
                            {
                                ShowText(s.Bytes);
                            }
                            else if (item is PdfNumber adjust)
                            {
                                var amount = -adjust.Value / 1000.0 * State.FontSize;
                                TextMatrix = State.Font?.IsVertical == true
                                    ? PdfMatrix.Translation(0, amount).Multiply(TextMatrix)
                                    : PdfMatrix.Translation(amount * State.HorizontalScaling, 0).Multiply(TextMatrix);
                            }
                        }
                    }

                    break;

                // Type 3 glyph metrics: uncoloured glyphs (d1) use the text colour.
                case "d1": State.ColorLocked = true; break;
                case "d0": break;

                // XObjects, images, shadings
                case "Do":
                    if (o.Count > 0 && o[0] is PdfName xName && _resources.GetDictionary("XObject")?.GetStream(xName.Value) is PdfStream xobj)
                    {
                        DoXObject(xobj);
                    }

                    break;
                case "BI":
                    if (o.Count > 0 && o[0] is PdfStream inline)
                    {
                        OnImage(inline);
                    }

                    break;
                case "sh":
                    if (o.Count > 0 && o[0] is PdfName shName && PdfShading.Create(_resources.GetDictionary("Shading")?.Get(shName.Value), _resources) is PdfShading shading)
                    {
                        OnShading(shading);
                    }

                    break;
            }
        }

        private void SaveState()
        {
            _stack.Push(State);
            State = State.Clone();
            OnSaveState();
        }

        private void RestoreState()
        {
            if (_stack.Count == 0)
            {
                return;
            }

            State = _stack.Pop();
            OnRestoreState();
        }

        private void Paint(bool close, bool fill, bool stroke, bool evenOdd)
        {
            if (close)
            {
                _path.Close();
            }

            if (!_path.IsEmpty)
            {
                if (fill)
                {
                    OnFillPath(_path, evenOdd);
                }

                if (stroke)
                {
                    OnStrokePath(_path);
                }

                if (_pendingClip.HasValue)
                {
                    OnClip(_path, _pendingClip.Value == 1);
                }
            }

            _pendingClip = null;
            _path = new PdfPath();
        }

        private double[] Components(IReadOnlyList<PdfObject> o, out string? patternName)
        {
            patternName = null;
            var values = new List<double>(o.Count);
            foreach (var item in o)
            {
                if (item is PdfNumber n)
                {
                    values.Add(n.Value);
                }
                else if (item is PdfName name)
                {
                    patternName = name.Value;
                }
            }

            return values.ToArray();
        }

        private void SetStroke(PdfColorSpace space, IReadOnlyList<PdfObject> o, int n)
        {
            if (State.ColorLocked)
            {
                return;
            }

            State.StrokeColorSpace = space;
            State.StrokeColor = Take(o, n);
            State.StrokePattern = null;
        }

        private void SetFill(PdfColorSpace space, IReadOnlyList<PdfObject> o, int n)
        {
            if (State.ColorLocked)
            {
                return;
            }

            State.FillColorSpace = space;
            State.FillColor = Take(o, n);
            State.FillPattern = null;
        }

        private static double[] Take(IReadOnlyList<PdfObject> o, int n)
        {
            var c = new double[n];
            for (var i = 0; i < n; i++)
            {
                c[i] = N(o, i);
            }

            return c;
        }

        private void ApplyExtGState(PdfDictionary gs)
        {
            foreach (var key in gs.Keys)
            {
                var value = gs.Get(key);
                switch (key.Value)
                {
                    case "LW": State.LineWidth = (value as PdfNumber)?.Value ?? State.LineWidth; break;
                    case "LC": State.LineCap = (value as PdfNumber)?.IntValue ?? State.LineCap; break;
                    case "LJ": State.LineJoin = (value as PdfNumber)?.IntValue ?? State.LineJoin; break;
                    case "ML": State.MiterLimit = (value as PdfNumber)?.Value ?? State.MiterLimit; break;
                    case "D":
                        if (value is PdfArray d && d.Count >= 2 && d[0] is PdfArray dashes)
                        {
                            State.DashArray = dashes.ToNumbers();
                            State.DashPhase = d.GetNumber(1);
                        }

                        break;
                    case "CA": State.StrokeAlpha = Clamp((value as PdfNumber)?.Value ?? 1); break;
                    case "ca": State.FillAlpha = Clamp((value as PdfNumber)?.Value ?? 1); break;
                    case "BM":
                        State.BlendMode = value is PdfName bm ? bm.Value : value is PdfArray bms && bms.Count > 0 && bms[0] is PdfName first ? first.Value : "Normal";
                        break;
                    case "Font":
                        if (value is PdfArray f && f.Count >= 2 && f[0] is PdfDictionary fontDict)
                        {
                            State.Font = PdfFont.Create(fontDict);
                            State.FontSize = f.GetNumber(1);
                        }

                        break;
                }
            }
        }

        private static double Clamp(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        private void NextLine(double tx, double ty)
        {
            _textLineMatrix = PdfMatrix.Translation(tx, ty).Multiply(_textLineMatrix);
            TextMatrix = _textLineMatrix;
        }

        private void ShowText(byte[] bytes)
        {
            var font = State.Font;
            if (font == null)
            {
                return;
            }

            var fs = State.FontSize;
            var th = State.HorizontalScaling;
            var vertical = font.IsVertical;
            foreach (var code in font.Decode(bytes))
            {
                var w0 = font.GetWidth(code);
                var isSpace = code.Length == 1 && code.Code == 32;
                var trm = new PdfMatrix(fs * th, 0, 0, fs, 0, State.Rise).Multiply(TextMatrix);
                if (vertical)
                {
                    // Glyph origin is offset by the position vector (w0/2, 0.88 em) for vertical writing.
                    trm = PdfMatrix.Translation(-w0 / 2, -0.88).Multiply(trm);
                }

                OnGlyph(new GlyphInfo(font, code, font.GetUnicode(code), trm, w0, fs));

                if (vertical)
                {
                    var ty = -(fs + State.CharSpacing + (isSpace ? State.WordSpacing : 0));
                    TextMatrix = PdfMatrix.Translation(0, ty).Multiply(TextMatrix);
                }
                else
                {
                    var tx = ((w0 * fs) + State.CharSpacing + (isSpace ? State.WordSpacing : 0)) * th;
                    TextMatrix = PdfMatrix.Translation(tx, 0).Multiply(TextMatrix);
                }
            }
        }

        private void DoXObject(PdfStream xobj)
        {
            var subtype = xobj.Dictionary.GetName("Subtype");
            if (subtype == "Image")
            {
                OnImage(xobj);
                return;
            }

            if (subtype != "Form" || _depth > MaxFormDepth || !_activeForms.Add(xobj))
            {
                return;
            }

            try
            {
                RunForm(xobj, PdfMatrix.FromArray(xobj.Dictionary.GetArray("Matrix")).Multiply(State.Ctm));
            }
            finally
            {
                _activeForms.Remove(xobj);
            }
        }

        private void RunForm(PdfStream form, PdfMatrix ctm)
        {
            SaveState();
            State.Ctm = ctm;
            var savedBase = PatternBase;
            PatternBase = ctm;
            if (PdfRectangle.FromArray(form.Dictionary.GetArray("BBox")) is PdfRectangle bbox)
            {
                var clip = new PdfPath();
                clip.Rectangle(bbox.Left, bbox.Bottom, bbox.Width, bbox.Height);
                OnClip(clip, false);
            }

            // A transparency group is composited as a whole with the alpha and blend mode in
            // effect where it is painted; inside it those parameters start from their defaults
            // (ISO 32000-2 §11.6.6).
            var group = form.Dictionary.GetDictionary("Group");
            var isGroup = group != null && group.GetName("S") == "Transparency"
                && (State.FillAlpha < 1 || State.BlendMode != "Normal");
            if (isGroup)
            {
                OnBeginGroup(State.FillAlpha, State.BlendMode);
                State.FillAlpha = 1;
                State.StrokeAlpha = 1;
                State.BlendMode = "Normal";
            }

            var savedText = TextMatrix;
            var savedLine = _textLineMatrix;
            _depth++;
            try
            {
                Process(form.GetData(), form.Dictionary.GetDictionary("Resources") ?? _resources);
            }
            finally
            {
                _depth--;
                TextMatrix = savedText;
                _textLineMatrix = savedLine;
                PatternBase = savedBase;
                if (isGroup)
                {
                    OnEndGroup();
                }

                RestoreState();
            }
        }

        private void ProcessAnnotation(PdfDictionary annot, PdfMatrix pageCtm)
        {
            var flags = annot.GetInt("F");
            if ((flags & 2) != 0 || (flags & 32) != 0 || annot.GetName("Subtype") == "Popup")
            {
                return;
            }

            var ap = annot.GetDictionary("AP");
            var normal = ap?.Get("N");
            var stream = normal as PdfStream;
            if (stream == null && normal is PdfDictionary states && annot.GetName("AS") is string state)
            {
                stream = states.GetStream(state);
            }

            if (stream == null || !(PdfRectangle.FromArray(annot.GetArray("Rect")) is PdfRectangle rect) || rect.IsEmpty)
            {
                return;
            }

            var bbox = PdfRectangle.FromArray(stream.Dictionary.GetArray("BBox"));
            if (bbox == null || bbox.Value.IsEmpty)
            {
                return;
            }

            // ISO 32000-2, 12.5.5: map the transformed BBox onto Rect.
            var matrix = PdfMatrix.FromArray(stream.Dictionary.GetArray("Matrix"));
            var b = bbox.Value;
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var (x, y) in new[] { (b.Left, b.Bottom), (b.Right, b.Bottom), (b.Left, b.Top), (b.Right, b.Top) })
            {
                matrix.Transform(x, y, out var tx, out var ty);
                minX = Math.Min(minX, tx);
                minY = Math.Min(minY, ty);
                maxX = Math.Max(maxX, tx);
                maxY = Math.Max(maxY, ty);
            }

            var sx = maxX - minX > 0 ? rect.Width / (maxX - minX) : 1;
            var sy = maxY - minY > 0 ? rect.Height / (maxY - minY) : 1;
            var a = new PdfMatrix(sx, 0, 0, sy, rect.Left - (minX * sx), rect.Bottom - (minY * sy));

            State = new GraphicsState { Ctm = pageCtm };
            PatternBase = pageCtm;
            if (_activeForms.Add(stream))
            {
                try
                {
                    // RunForm applies the form Matrix itself through the CTM we pass.
                    RunFormWithMatrix(stream, matrix.Multiply(a).Multiply(pageCtm));
                }
                finally
                {
                    _activeForms.Remove(stream);
                }
            }
        }

        private void RunFormWithMatrix(PdfStream form, PdfMatrix ctm) => RunForm(form, ctm);
    }
}
