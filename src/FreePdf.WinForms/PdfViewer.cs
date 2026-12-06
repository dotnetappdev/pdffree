using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FreePdf.WinForms
{
    /// <summary>
    /// A Windows Forms control that shows a PDF with FreePdf's own renderer: pages one under another or one at a
    /// time, zoom with fit-to-width and fit-to-page, a toolbar, keyboard, mouse-wheel and drag navigation,
    /// printing, copying page text and a password prompt for encrypted files. Pages render on background threads
    /// and recently viewed ones are cached, so long documents stay responsive.
    /// </summary>
    /// <example>
    /// <code>
    /// var viewer = new PdfViewer { Dock = DockStyle.Fill };
    /// form.Controls.Add(viewer);
    /// viewer.Open("report.pdf");
    /// viewer.PageIndexChanged += (s, e) => status.Text = $"Page {viewer.PageIndex + 1} of {viewer.PageCount}";
    /// </code>
    /// </example>
    [ToolboxItem(true)]
    [DefaultEvent(nameof(PageIndexChanged))]
    [Description("Shows PDF documents with FreePdf.")]
    public class PdfViewer : UserControl
    {
        /// <summary>Above this many pixels a page is rendered smaller and stretched, to bound memory at high zoom.</summary>
        private const long MaxPagePixels = 16_000_000;

        private readonly PageCanvas _canvas;
        private readonly ToolStrip _toolbar;
        private readonly ToolStripButton _first;
        private readonly ToolStripButton _previous;
        private readonly ToolStripTextBox _pageBox;
        private readonly ToolStripLabel _pageCountLabel;
        private readonly ToolStripButton _next;
        private readonly ToolStripButton _last;
        private readonly ToolStripButton _zoomOut;
        private readonly ToolStripComboBox _zoomBox;
        private readonly ToolStripButton _zoomIn;
        private readonly ToolStripButton _continuous;
        private readonly ToolStripButton _print;
        private readonly PageCache _cache = new PageCache(48_000_000);
        private readonly HashSet<int> _rendering = new HashSet<int>();
        private readonly Dictionary<int, string> _renderErrors = new Dictionary<int, string>();

        private PdfDocument? _document;
        private bool _ownsDocument;
        private IReadOnlyList<(double Width, double Height)> _sizes = Array.Empty<(double, double)>();
        private ViewerLayout _layout;
        private int _pageIndex;
        private int? _pendingPage; // a page to scroll to once the viewer is on screen
        private double _zoom = 1;
        private PdfZoomMode _zoomMode = PdfZoomMode.FitWidth;
        private PdfViewMode _viewMode = PdfViewMode.Continuous;
        private int _pageSpacing = 12;
        private int _generation;
        private int[] _wanted = Array.Empty<int>();
        private bool _updatingToolbar;
        private bool _showToolbar = true;

        /// <summary>Creates an empty viewer; call <see cref="Open(string, string)"/> or set <see cref="Document"/>.</summary>
        public PdfViewer()
        {
            _canvas = new PageCanvas(this) { Dock = DockStyle.Fill, BackColor = DefaultPageAreaColor };
            _layout = NewLayout(1);
            _toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top, RenderMode = ToolStripRenderMode.System };

            _first = Button("«", "First page (Home)", (s, e) => FirstPage());
            _previous = Button("‹", "Previous page (Page Up)", (s, e) => PreviousPage());
            _pageBox = new ToolStripTextBox { AutoSize = false, Width = 44, TextBoxTextAlign = HorizontalAlignment.Center, ToolTipText = "Page number" };
            _pageBox.KeyDown += OnPageBoxKeyDown;
            _pageBox.Leave += (s, e) => UpdateToolbar();
            _pageCountLabel = new ToolStripLabel("/ 0");
            _next = Button("›", "Next page (Page Down)", (s, e) => NextPage());
            _last = Button("»", "Last page (End)", (s, e) => LastPage());
            _zoomOut = Button("−", "Zoom out (Ctrl+minus)", (s, e) => ZoomOut());
            _zoomBox = new ToolStripComboBox { AutoSize = false, Width = 96, ToolTipText = "Zoom" };
            _zoomBox.Items.AddRange(new object[] { "Fit width", "Fit page", "50%", "75%", "100%", "125%", "150%", "200%", "300%", "400%" });
            _zoomBox.SelectedIndexChanged += (s, e) => ApplyZoomText(_zoomBox.Text);
            _zoomBox.KeyDown += OnZoomBoxKeyDown;
            _zoomIn = Button("+", "Zoom in (Ctrl+plus)", (s, e) => ZoomIn());
            _continuous = Button("Continuous", "Show all pages one under another, or one page at a time", (s, e) =>
                ViewMode = ViewMode == PdfViewMode.Continuous ? PdfViewMode.SinglePage : PdfViewMode.Continuous);
            _continuous.CheckOnClick = false;
            _print = Button("Print…", "Print (Ctrl+P)", (s, e) => Print());

            _toolbar.Items.AddRange(new ToolStripItem[]
            {
                _first, _previous, _pageBox, _pageCountLabel, _next, _last, new ToolStripSeparator(),
                _zoomOut, _zoomBox, _zoomIn, new ToolStripSeparator(), _continuous, new ToolStripSeparator(), _print,
            });

            var menu = new ContextMenuStrip();
            menu.Items.Add("Copy page text", null, (s, e) => CopyPageText());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Zoom in", null, (s, e) => ZoomIn());
            menu.Items.Add("Zoom out", null, (s, e) => ZoomOut());
            menu.Items.Add("Fit width", null, (s, e) => ZoomMode = PdfZoomMode.FitWidth);
            menu.Items.Add("Fit page", null, (s, e) => ZoomMode = PdfZoomMode.FitPage);
            menu.Items.Add("Actual size", null, (s, e) => Zoom = 1);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Print…", null, (s, e) => Print());
            menu.Opening += (s, e) => e.Cancel = _document == null;
            _canvas.ContextMenuStrip = menu;

            Controls.Add(_canvas);
            Controls.Add(_toolbar);
            UpdateToolbar();
        }

        /// <summary>Raised after a document is loaded or <see cref="Document"/> is set (and after it is closed).</summary>
        public event EventHandler? DocumentLoaded;

        /// <summary>Raised when the current page changes, by scrolling, the keyboard, the toolbar or code.</summary>
        public event EventHandler? PageIndexChanged;

        /// <summary>Raised when the zoom changes.</summary>
        public event EventHandler? ZoomChanged;

        /// <summary>
        /// Raised when a file needs a password, or the one given was wrong. Set <see cref="PdfPasswordRequiredEventArgs.Password"/>
        /// to try it, or <see cref="CancelEventArgs.Cancel"/> to give up. Without a handler, the viewer asks the user
        /// when <see cref="PromptForPassword"/> is true.
        /// </summary>
        public event EventHandler<PdfPasswordRequiredEventArgs>? PasswordRequired;

        /// <summary>
        /// The document shown, or null. Setting it shows a document you opened; you still own it and dispose it after
        /// the viewer is done with it. Documents opened with <see cref="Open(string, string)"/> are disposed by the viewer.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PdfDocument? Document
        {
            get => _document;
            set => Show(value, owns: false);
        }

        /// <summary>The number of pages, or 0 with no document.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int PageCount => _document?.PageCount ?? 0;

        /// <summary>The zero-based page in view. Setting it scrolls to that page.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int PageIndex
        {
            get => _pageIndex;
            set => GoToPage(value);
        }

        /// <summary>The zoom: 1 is the printed size, 2 is twice that. Setting it switches <see cref="ZoomMode"/> to Custom.</summary>
        [Category("Behavior")]
        [DefaultValue(1.0)]
        [Description("The zoom: 1 is the printed size. Setting it switches ZoomMode to Custom.")]
        public double Zoom
        {
            get => _document == null ? _zoom : _layout.Zoom;
            set
            {
                _zoom = ViewerLayout.ClampZoom(value);
                _zoomMode = PdfZoomMode.Custom;
                Relayout(keepPosition: true);
            }
        }

        /// <summary>Whether the zoom follows the view's size (fit width or fit page) or <see cref="Zoom"/>.</summary>
        [Category("Behavior")]
        [DefaultValue(PdfZoomMode.FitWidth)]
        [Description("Fit width, fit page, or the zoom set in Zoom.")]
        public PdfZoomMode ZoomMode
        {
            get => _zoomMode;
            set
            {
                if (_zoomMode == PdfZoomMode.Custom && value != PdfZoomMode.Custom)
                {
                    _zoom = _layout.Zoom;
                }

                _zoomMode = value;
                Relayout(keepPosition: true);
            }
        }

        /// <summary>All pages one under another (the default), or one at a time.</summary>
        [Category("Behavior")]
        [DefaultValue(PdfViewMode.Continuous)]
        [Description("All pages one under another, or one page at a time.")]
        public PdfViewMode ViewMode
        {
            get => _viewMode;
            set
            {
                if (_viewMode == value)
                {
                    return;
                }

                var page = _pageIndex;
                _viewMode = value;
                Relayout(keepPosition: false);
                GoToPage(page);
            }
        }

        /// <summary>Whether the page, zoom and print toolbar is shown.</summary>
        [Category("Appearance")]
        [DefaultValue(true)]
        [Description("Shows the page, zoom and print toolbar.")]
        public bool ShowToolbar
        {
            get => _showToolbar;
            set
            {
                _showToolbar = value;
                _toolbar.Visible = value; // Visible reads false while the form is hidden, so keep our own flag
            }
        }

        /// <summary>Pixels around and between pages.</summary>
        [Category("Appearance")]
        [DefaultValue(12)]
        [Description("Pixels around and between pages.")]
        public int PageSpacing
        {
            get => _pageSpacing;
            set
            {
                _pageSpacing = Math.Max(0, value);
                Relayout(keepPosition: true);
            }
        }

        /// <summary>The colour behind the pages.</summary>
        [Category("Appearance")]
        [Description("The colour behind the pages.")]
        public Color PageAreaColor
        {
            get => _canvas.BackColor;
            set => _canvas.BackColor = value;
        }

        private static Color DefaultPageAreaColor => Color.FromArgb(0x52, 0x56, 0x59);

        /// <summary>Resets <see cref="PageAreaColor"/> (used by the designer).</summary>
        private void ResetPageAreaColor() => PageAreaColor = DefaultPageAreaColor;

        /// <summary>Whether <see cref="PageAreaColor"/> differs from the default (used by the designer).</summary>
        private bool ShouldSerializePageAreaColor() => PageAreaColor != DefaultPageAreaColor;

        /// <summary>Whether to ask the user for a password when a file needs one and no <see cref="PasswordRequired"/> handler gives it.</summary>
        [Category("Behavior")]
        [DefaultValue(true)]
        [Description("Asks the user for the password of an encrypted PDF.")]
        public bool PromptForPassword { get; set; } = true;

        /// <summary>The toolbar, to add your own buttons (an Open button, for example) or restyle it.</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ToolStrip Toolbar => _toolbar;

        internal ViewerLayout ViewLayout => _layout;

        internal int ScrollY => -_canvas.AutoScrollPosition.Y;

        /// <summary>Whether every page in view has been rendered at its current size (for tests).</summary>
        internal bool PagesInViewReady
        {
            get
            {
                if (_document == null)
                {
                    return true;
                }

                foreach (var page in _layout.VisiblePages(ScrollY, _canvas.ClientSize.Height))
                {
                    var (width, height) = ViewerLayout.RenderSize(_layout.PageBounds(page), MaxPagePixels);
                    if (!_renderErrors.ContainsKey(page) && !_cache.HasExactly(page, width, height))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        private int Dpi => _canvas.ScreenDpi;

        /// <summary>
        /// Opens and shows a PDF file. A wrong or missing password raises <see cref="PasswordRequired"/> or asks the
        /// user. Returns false if the user cancelled the password prompt.
        /// </summary>
        /// <exception cref="PdfFormatException">The file is not a PDF that can be read.</exception>
        public bool Open(string path, string? password = null)
        {
            if (path is null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            return Open(File.ReadAllBytes(path), password, Path.GetFileName(path));
        }

        /// <summary>Opens and shows a PDF from a stream (read to the end; the stream is not kept).</summary>
        public bool Open(Stream stream, string? password = null)
        {
            if (stream is null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            return Open(copy.ToArray(), password, null);
        }

        /// <summary>Opens and shows a PDF from its bytes.</summary>
        public bool Open(byte[] data, string? password = null) => Open(data, password, null);

        /// <summary>Closes the document, disposing it if the viewer opened it.</summary>
        public void Close() => Show(null, owns: false);

        /// <summary>Scrolls to a page (zero-based; clamped to the document).</summary>
        public void GoToPage(int index)
        {
            if (_document == null || PageCount == 0)
            {
                return;
            }

            index = Math.Max(0, Math.Min(PageCount - 1, index));
            if (_viewMode == PdfViewMode.SinglePage)
            {
                SetPage(index);
                Relayout(keepPosition: false);
                _canvas.AutoScrollPosition = new Point(-_canvas.AutoScrollPosition.X, 0);
            }
            else
            {
                // Windows Forms does not scroll a control that is not on screen yet, so remember the page until it is.
                _pendingPage = _canvas.Visible ? (int?)null : index;
                _canvas.AutoScrollPosition = new Point(-_canvas.AutoScrollPosition.X, _layout.OffsetOf(index, _pageSpacing));
                SetPage(index);
            }

            _canvas.Invalidate();
        }

        /// <summary>Goes to the next page.</summary>
        public void NextPage() => GoToPage(_pageIndex + 1);

        /// <summary>Goes to the previous page.</summary>
        public void PreviousPage() => GoToPage(_pageIndex - 1);

        /// <summary>Goes to the first page.</summary>
        public void FirstPage() => GoToPage(0);

        /// <summary>Goes to the last page.</summary>
        public void LastPage() => GoToPage(PageCount - 1);

        /// <summary>Zooms in one step.</summary>
        public void ZoomIn() => Zoom = ViewerLayout.NextZoomStep(_layout.Zoom, up: true);

        /// <summary>Zooms out one step.</summary>
        public void ZoomOut() => Zoom = ViewerLayout.NextZoomStep(_layout.Zoom, up: false);

        /// <summary>The text of a page (zero-based), or of the current page.</summary>
        public string GetPageText(int? page = null) =>
            _document == null ? string.Empty : _document.GetPage(page ?? _pageIndex).ExtractText();

        /// <summary>Copies the current page's text to the clipboard (Ctrl+C).</summary>
        public void CopyPageText()
        {
            var text = GetPageText();
            if (text.Length > 0)
            {
                Clipboard.SetText(text);
            }
        }

        /// <summary>
        /// A <see cref="PrintDocument"/> for the document, to print or preview (with <c>PrintPreviewDialog</c>).
        /// Each page is fitted to the paper and turned to landscape when it is wider than it is tall. Honours the
        /// page range in its <see cref="PrinterSettings"/>.
        /// </summary>
        public PrintDocument CreatePrintDocument()
        {
            if (_document == null)
            {
                throw new InvalidOperationException("Load a document before printing.");
            }

            return new PdfPrintDocument(_document, _document.Metadata.Title);
        }

        /// <summary>Prints the document, showing the print dialog first unless <paramref name="showDialog"/> is false.</summary>
        public void Print(bool showDialog = true)
        {
            if (_document == null)
            {
                return;
            }

            using var print = CreatePrintDocument();
            print.PrinterSettings.MinimumPage = 1;
            print.PrinterSettings.MaximumPage = PageCount;
            print.PrinterSettings.FromPage = 1;
            print.PrinterSettings.ToPage = PageCount;
            if (showDialog)
            {
                using var dialog = new PrintDialog { Document = print, AllowSomePages = true, AllowCurrentPage = true, UseEXDialog = true };
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                {
                    return;
                }

                if (print.PrinterSettings.PrintRange == PrintRange.CurrentPage)
                {
                    print.PrinterSettings.PrintRange = PrintRange.SomePages;
                    print.PrinterSettings.FromPage = print.PrinterSettings.ToPage = _pageIndex + 1;
                }
            }

            print.Print();
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Show(null, owns: false);
                _cache.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <inheritdoc />
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_document != null && !_pageBox.Focused && !_zoomBox.Focused && HandleShortcut(keyData))
            {
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Called by the canvas when it scrolls.</summary>
        internal void OnCanvasScrolled()
        {
            if (_document != null && _viewMode == PdfViewMode.Continuous)
            {
                SetPage(_layout.PageAt(ScrollY, _canvas.ClientSize.Height));
            }

            _canvas.Invalidate();
        }

        /// <summary>Called by the canvas when it is shown: scrolls to a page chosen while it was hidden.</summary>
        internal void OnCanvasShown()
        {
            if (_pendingPage is int page && _canvas.Visible)
            {
                _pendingPage = null;
                if (_document != null && _viewMode == PdfViewMode.Continuous)
                {
                    _canvas.AutoScrollPosition = new Point(-_canvas.AutoScrollPosition.X, _layout.OffsetOf(page, _pageSpacing));
                    _canvas.Invalidate();
                }
            }
        }

        /// <summary>Called by the canvas when its size changes: fit modes follow it.</summary>
        internal void OnCanvasResized()
        {
            if (_layout is null)
            {
                return; // still being constructed
            }

            Relayout(keepPosition: true); // centres the pages again, and fit modes follow the new size
        }

        /// <summary>Ctrl+wheel zooms around the pointer.</summary>
        internal void ZoomByWheel(int delta, int anchorY)
        {
            var factor = Math.Pow(1.1, delta / 120.0);
            _zoom = ViewerLayout.ClampZoom(_layout.Zoom * factor);
            _zoomMode = PdfZoomMode.Custom;
            Relayout(keepPosition: true, anchorY: anchorY);
        }

        /// <summary>Draws the pages in view and asks for any that are missing or blurry.</summary>
        internal void PaintPages(Graphics g)
        {
            if (_document == null)
            {
                return;
            }

            var scrollX = -_canvas.AutoScrollPosition.X;
            var scrollY = ScrollY;
            var height = _canvas.ClientSize.Height;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            using var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0));
            using var border = new Pen(Color.FromArgb(160, 160, 160));
            foreach (var page in _layout.VisiblePages(scrollY, height))
            {
                var b = _layout.PageBounds(page);
                var rect = new Rectangle(b.X - scrollX, b.Y - scrollY, b.Width, b.Height);
                g.FillRectangle(shadow, rect.X + 3, rect.Y + 3, rect.Width, rect.Height);
                var bitmap = _cache.Get(page);
                if (bitmap == null)
                {
                    g.FillRectangle(Brushes.White, rect);
                }
                else if (bitmap.Width == rect.Width && bitmap.Height == rect.Height)
                {
                    g.DrawImageUnscaled(bitmap, rect.Location);
                }
                else
                {
                    g.DrawImage(bitmap, rect);
                }

                if (_renderErrors.TryGetValue(page, out var error))
                {
                    TextRenderer.DrawText(g, "This page could not be shown: " + error, Font, rect, Color.DarkRed,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                }

                g.DrawRectangle(border, rect.X - 1, rect.Y - 1, rect.Width + 1, rect.Height + 1);
            }

            // Render what is in view, then a screen above and below so scrolling finds pages ready.
            var wanted = _layout.VisiblePages(scrollY, height).Concat(_layout.VisiblePages(scrollY, height, height)).Distinct().ToArray();
            Volatile.Write(ref _wanted, wanted);
            foreach (var page in wanted)
            {
                RequestRender(page);
            }
        }

        private bool Open(byte[] data, string? password, string? fileName)
        {
            var attempt = 0;
            while (true)
            {
                try
                {
                    var document = PdfFile.Load(data, new PdfLoadOptions { Password = password });
                    Show(document, owns: true);
                    return true;
                }
                catch (PdfPasswordException)
                {
                    attempt++;
                    var args = new PdfPasswordRequiredEventArgs(fileName, attempt);
                    if (PasswordRequired != null)
                    {
                        PasswordRequired(this, args);
                    }
                    else if (PromptForPassword && attempt <= 5)
                    {
                        args.Password = PasswordDialog.Ask(FindForm(), fileName, attempt > 1);
                        args.Cancel = args.Password == null;
                    }
                    else
                    {
                        throw;
                    }

                    if (args.Cancel || args.Password == null)
                    {
                        return false;
                    }

                    password = args.Password;
                }
            }
        }

        private void Show(PdfDocument? document, bool owns)
        {
            if (ReferenceEquals(document, _document))
            {
                return;
            }

            _generation++;
            var old = _document;
            var ownedOld = _ownsDocument;
            _document = document;
            _ownsDocument = owns && document != null;
            _cache.Clear();
            _rendering.Clear();
            _renderErrors.Clear();
            _wanted = Array.Empty<int>();
            if (ownedOld)
            {
                old?.Dispose(); // waits for a page being rendered from it, which then gives up
            }

            var sizes = new List<(double, double)>();
            if (document != null)
            {
                for (var i = 0; i < document.PageCount; i++)
                {
                    var size = document.GetPage(i).Size;
                    sizes.Add((size.Width, size.Height));
                }
            }

            _sizes = sizes;
            _pageIndex = 0;
            _pendingPage = null;
            Relayout(keepPosition: false);
            _canvas.AutoScrollPosition = Point.Empty;
            UpdateToolbar();
            _canvas.Invalidate();
            DocumentLoaded?.Invoke(this, EventArgs.Empty);
            PageIndexChanged?.Invoke(this, EventArgs.Empty);
        }

        private ViewerLayout NewLayout(double zoom) =>
            new ViewerLayout(_sizes, zoom, Dpi, ViewportWidth, _pageSpacing, _viewMode, _pageIndex);

        /// <summary>The width pages are laid out in, leaving room for the vertical scroll bar so it does not shift them.</summary>
        private int ViewportWidth => Math.Max(1, _canvas.Width - SystemInformation.VerticalScrollBarWidth);

        private int ViewportHeight => Math.Max(1, _canvas.Height - SystemInformation.HorizontalScrollBarHeight);

        private void Relayout(bool keepPosition, int? anchorY = null)
        {
            var oldZoom = _layout.Zoom;
            var zoom = _zoomMode switch
            {
                PdfZoomMode.FitWidth => ViewerLayout.FitWidthZoom(_sizes, Dpi, ViewportWidth, _pageSpacing),
                PdfZoomMode.FitPage => ViewerLayout.FitPageZoom(_sizes, _pageIndex, Dpi, ViewportWidth, ViewportHeight, _pageSpacing),
                _ => _zoom,
            };

            var old = _layout;
            var next = NewLayout(zoom);
            var scrollX = -_canvas.AutoScrollPosition.X;
            var scrollY = ScrollY;
            var anchor = anchorY ?? (_canvas.ClientSize.Height / 2);
            var newScrollY = keepPosition && old.PageCount == next.PageCount ? old.MapScroll(scrollY, anchor, next) : scrollY;
            var newScrollX = old.ContentWidth > 0 ? (int)Math.Round(scrollX * (next.ContentWidth / (double)old.ContentWidth)) : 0;

            _layout = next;
            _canvas.AutoScrollMinSize = new Size(next.ContentWidth, next.ContentHeight);
            _canvas.AutoScrollPosition = new Point(newScrollX, newScrollY);
            _canvas.Invalidate();
            UpdateToolbar();
            if (Math.Abs(oldZoom - next.Zoom) > 1e-9)
            {
                ZoomChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void SetPage(int index)
        {
            if (index == _pageIndex)
            {
                return;
            }

            _pageIndex = index;
            UpdateToolbar();
            if (_zoomMode == PdfZoomMode.FitPage && _viewMode == PdfViewMode.SinglePage)
            {
                Relayout(keepPosition: false);
            }

            PageIndexChanged?.Invoke(this, EventArgs.Empty);
        }

        private void RequestRender(int page)
        {
            var (width, height) = ViewerLayout.RenderSize(_layout.PageBounds(page), MaxPagePixels);
            var size = new Size(width, height);
            if (_rendering.Contains(page) || _renderErrors.ContainsKey(page) || _cache.HasExactly(page, size.Width, size.Height))
            {
                return;
            }

            var document = _document!;
            var generation = _generation;
            _rendering.Add(page);
            Task.Run(() =>
            {
                // Skip pages scrolled past before their turn came.
                if (generation != Volatile.Read(ref _generation) || Array.IndexOf(Volatile.Read(ref _wanted), page) < 0)
                {
                    return null;
                }

                return PdfBitmap.Render(document.GetPage(page), size.Width, size.Height, Color.White);
            }).ContinueWith(task => RenderFinished(task, page, generation), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void RenderFinished(Task<Bitmap?> task, int page, int generation)
        {
            var bitmap = task.Status == TaskStatus.RanToCompletion ? task.Result : null;
            if (generation != _generation || IsDisposed)
            {
                bitmap?.Dispose();
                return;
            }

            _rendering.Remove(page);
            if (task.Exception?.GetBaseException() is Exception error && !(error is ObjectDisposedException))
            {
                _renderErrors[page] = error.Message;
                _canvas.Invalidate();
            }
            else if (bitmap != null)
            {
                _cache.Add(page, bitmap, _wanted);
                _canvas.Invalidate();
            }
        }

        private bool HandleShortcut(Keys keys)
        {
            var step = Math.Max(40, _canvas.ClientSize.Height / 10);
            switch (keys)
            {
                case Keys.Control | Keys.Oemplus:
                case Keys.Control | Keys.Add:
                    ZoomIn();
                    return true;
                case Keys.Control | Keys.OemMinus:
                case Keys.Control | Keys.Subtract:
                    ZoomOut();
                    return true;
                case Keys.Control | Keys.D0:
                case Keys.Control | Keys.NumPad0:
                    ZoomMode = PdfZoomMode.FitWidth;
                    return true;
                case Keys.Control | Keys.C:
                    CopyPageText();
                    return true;
                case Keys.Control | Keys.P:
                    Print();
                    return true;
                case Keys.Control | Keys.Home:
                case Keys.Home:
                    FirstPage();
                    return true;
                case Keys.Control | Keys.End:
                case Keys.End:
                    LastPage();
                    return true;
            }

            if (!_canvas.Focused)
            {
                return false;
            }

            switch (keys)
            {
                case Keys.PageDown:
                case Keys.Right:
                    if (_viewMode == PdfViewMode.SinglePage || keys == Keys.Right)
                    {
                        NextPage();
                    }
                    else
                    {
                        ScrollBy(_canvas.ClientSize.Height - step);
                    }

                    return true;
                case Keys.PageUp:
                case Keys.Left:
                    if (_viewMode == PdfViewMode.SinglePage || keys == Keys.Left)
                    {
                        PreviousPage();
                    }
                    else
                    {
                        ScrollBy(-(_canvas.ClientSize.Height - step));
                    }

                    return true;
                case Keys.Down:
                    ScrollBy(step);
                    return true;
                case Keys.Up:
                    ScrollBy(-step);
                    return true;
                case Keys.Space:
                    ScrollBy(_canvas.ClientSize.Height - step);
                    return true;
                case Keys.Shift | Keys.Space:
                    ScrollBy(-(_canvas.ClientSize.Height - step));
                    return true;
            }

            return false;
        }

        private void ScrollBy(int dy)
        {
            _canvas.AutoScrollPosition = new Point(-_canvas.AutoScrollPosition.X, Math.Max(0, ScrollY + dy));
            OnCanvasScrolled();
        }

        private void UpdateToolbar()
        {
            _updatingToolbar = true;
            try
            {
                var has = _document != null && PageCount > 0;
                _pageBox.Text = has ? (_pageIndex + 1).ToString(CultureInfo.CurrentCulture) : string.Empty;
                _pageCountLabel.Text = "/ " + PageCount.ToString(CultureInfo.CurrentCulture);
                _first.Enabled = _previous.Enabled = has && _pageIndex > 0;
                _next.Enabled = _last.Enabled = has && _pageIndex < PageCount - 1;
                _pageBox.Enabled = _zoomBox.Enabled = _zoomIn.Enabled = _zoomOut.Enabled = _print.Enabled = _continuous.Enabled = has;
                _continuous.Checked = _viewMode == PdfViewMode.Continuous;
                _zoomBox.Text = _zoomMode switch
                {
                    PdfZoomMode.FitWidth => "Fit width",
                    PdfZoomMode.FitPage => "Fit page",
                    _ => Math.Round(_layout.Zoom * 100).ToString(CultureInfo.CurrentCulture) + "%",
                };
            }
            finally
            {
                _updatingToolbar = false;
            }
        }

        private void ApplyZoomText(string text)
        {
            if (_updatingToolbar)
            {
                return;
            }

            if (string.Equals(text, "Fit width", StringComparison.OrdinalIgnoreCase))
            {
                ZoomMode = PdfZoomMode.FitWidth;
            }
            else if (string.Equals(text, "Fit page", StringComparison.OrdinalIgnoreCase))
            {
                ZoomMode = PdfZoomMode.FitPage;
            }
            else if (double.TryParse(text.Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.CurrentCulture, out var percent) && percent > 0)
            {
                Zoom = percent / 100;
            }
            else
            {
                UpdateToolbar();
            }
        }

        private void OnZoomBoxKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                ApplyZoomText(_zoomBox.Text);
                _canvas.Focus();
                e.SuppressKeyPress = true;
            }
        }

        private void OnPageBoxKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                if (int.TryParse(_pageBox.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var page))
                {
                    GoToPage(page - 1);
                }

                UpdateToolbar();
                _canvas.Focus();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                UpdateToolbar();
                _canvas.Focus();
                e.SuppressKeyPress = true;
            }
        }

        private static ToolStripButton Button(string text, string tip, EventHandler click)
        {
            var button = new ToolStripButton(text) { ToolTipText = tip, DisplayStyle = ToolStripItemDisplayStyle.Text };
            button.Click += click;
            return button;
        }
    }

    /// <summary>Asks for the password of an encrypted PDF; see <see cref="PdfViewer.PasswordRequired"/>.</summary>
    public sealed class PdfPasswordRequiredEventArgs : CancelEventArgs
    {
        /// <summary>Created by the viewer.</summary>
        public PdfPasswordRequiredEventArgs(string? fileName, int attempt)
        {
            FileName = fileName;
            Attempt = attempt;
        }

        /// <summary>The file's name, when it was loaded from a file.</summary>
        public string? FileName { get; }

        /// <summary>1 for the first request, 2 or more after a wrong password.</summary>
        public int Attempt { get; }

        /// <summary>The password to try.</summary>
        public string? Password { get; set; }
    }
}
