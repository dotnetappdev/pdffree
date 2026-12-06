using FreePdf.WinForms;

namespace FreePdf.WinFormsDemo;

/// <summary>
/// The demo window. On the left, the documents to open: your own PDFs and some examples. In the middle, the
/// FreePdf <see cref="PdfViewer"/> control. On the right, page thumbnails, the document's details and the
/// current page's text.
/// </summary>
internal sealed class DemoForm : Form
{
    private const int ThumbWidth = 96;
    private const int ThumbHeight = 128;

    private readonly PdfViewer _viewer = new() { Dock = DockStyle.Fill };
    private readonly ListBox _documents = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None };
    private readonly ListView _thumbnails = new() { Dock = DockStyle.Fill, View = View.LargeIcon, MultiSelect = false, HideSelection = false, BorderStyle = BorderStyle.None };
    private readonly ImageList _thumbnailImages = new() { ImageSize = new Size(ThumbWidth, ThumbHeight), ColorDepth = ColorDepth.Depth32Bit };
    private readonly ListView _details = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.None };
    private readonly TextBox _text = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, BorderStyle = BorderStyle.None, Font = new Font(FontFamily.GenericMonospace, 9) };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _zoom = new() { AutoSize = false, Width = 70 };
    private readonly SplitContainer _outer = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
    private readonly SplitContainer _inner = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };

    private string _currentName = "";
    private byte[]? _currentBytes;
    private CancellationTokenSource? _thumbnailWork;
    private bool _syncingThumbnails;

    public DemoForm(string? startFile)
    {
        Text = "FreePdf Windows Forms demo";
        ClientSize = new Size(1360, 860);
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;
        Font = SystemFonts.MessageBoxFont ?? Font;

        BuildLayout();
        MainMenuStrip = BuildMenu();
        Controls.Add(MainMenuStrip);
        Controls.SetChildIndex(MainMenuStrip, Controls.Count - 1);

        _viewer.DocumentLoaded += (s, e) => OnDocumentChanged();
        _viewer.PageIndexChanged += (s, e) => OnPageChanged();
        _viewer.ZoomChanged += (s, e) => _zoom.Text = _viewer.Document == null ? "" : $"{_viewer.Zoom * 100:0}%";
        _thumbnails.SelectedIndexChanged += (s, e) =>
        {
            if (!_syncingThumbnails && _thumbnails.SelectedIndices.Count == 1)
            {
                _viewer.GoToPage(_thumbnails.SelectedIndices[0]);
            }
        };
        _documents.DoubleClick += (s, e) => OpenSelected();
        _documents.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { OpenSelected(); e.SuppressKeyPress = true; } };
        DragEnter += (s, e) => e.Effect = PdfIn(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (s, e) => { if (PdfIn(e) is string path) OpenFile(path); };

        foreach (var (name, build) in ExampleDocuments.All)
        {
            _documents.Items.Add(new Entry(name, null, build));
        }

        Shown += (s, e) =>
        {
            _outer.SplitterDistance = 250;
            _inner.SplitterDistance = Math.Max(300, _inner.Width - 300);
            if (startFile != null)
            {
                OpenFile(startFile);
            }
            else
            {
                _documents.SelectedIndex = 0;
                OpenSelected();
            }
        };
        OnDocumentChanged();
    }

    /// <summary>The panels: documents | viewer | thumbnails, details and text.</summary>
    private void BuildLayout()
    {
        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        var openButton = new Button { Text = "Open a PDF…", Dock = DockStyle.Top, Height = 34 };
        openButton.Click += (s, e) => OpenWithDialog();
        var caption = new Label { Text = "Documents (double-click to open, or drop a PDF on the window)", Dock = DockStyle.Top, Height = 40, Padding = new Padding(0, 10, 0, 0), ForeColor = SystemColors.GrayText };
        left.Controls.Add(_documents);
        left.Controls.Add(caption);
        left.Controls.Add(openButton);
        _outer.Panel1.Controls.Add(left);

        _thumbnails.LargeImageList = _thumbnailImages;
        _details.Columns.Add("Property", 110);
        _details.Columns.Add("Value", 170);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(Tab("Pages", _thumbnails));
        tabs.TabPages.Add(Tab("Details", _details));
        tabs.TabPages.Add(Tab("Text", _text));
        _inner.Panel1.Controls.Add(_viewer);
        _inner.Panel2.Controls.Add(tabs);
        _outer.Panel2.Controls.Add(_inner);

        // The viewer's own toolbar takes extra buttons too.
        var open = new ToolStripButton("Open…", null, (s, e) => OpenWithDialog()) { DisplayStyle = ToolStripItemDisplayStyle.Text, ToolTipText = "Open a PDF (Ctrl+O)" };
        _viewer.Toolbar.Items.Insert(0, open);
        _viewer.Toolbar.Items.Insert(1, new ToolStripSeparator());

        var status = new StatusStrip();
        status.Items.AddRange(new ToolStripItem[] { _status, _zoom });
        Controls.Add(_outer);
        Controls.Add(status);
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip();
        var file = new ToolStripMenuItem("&File");
        file.DropDownItems.AddRange(new ToolStripItem[]
        {
            new ToolStripMenuItem("&Open…", null, (s, e) => OpenWithDialog(), Keys.Control | Keys.O),
            new ToolStripMenuItem("&Save a copy as…", null, (s, e) => SaveCopy(), Keys.Control | Keys.S),
            new ToolStripMenuItem("&Close", null, (s, e) => _viewer.Close(), Keys.Control | Keys.W),
            new ToolStripSeparator(),
            new ToolStripMenuItem("&Print…", null, (s, e) => _viewer.Print(), Keys.Control | Keys.P),
            new ToolStripMenuItem("Print pre&view…", null, (s, e) => PrintPreview()),
            new ToolStripSeparator(),
            new ToolStripMenuItem("E&xit", null, (s, e) => Close()),
        });

        var view = new ToolStripMenuItem("&View");
        view.DropDownItems.AddRange(new ToolStripItem[]
        {
            new ToolStripMenuItem("&Continuous", null, (s, e) => _viewer.ViewMode = PdfViewMode.Continuous),
            new ToolStripMenuItem("&Single page", null, (s, e) => _viewer.ViewMode = PdfViewMode.SinglePage),
            new ToolStripSeparator(),
            new ToolStripMenuItem("Fit &width", null, (s, e) => _viewer.ZoomMode = PdfZoomMode.FitWidth),
            new ToolStripMenuItem("Fit &page", null, (s, e) => _viewer.ZoomMode = PdfZoomMode.FitPage),
            new ToolStripMenuItem("&Actual size", null, (s, e) => _viewer.Zoom = 1),
            new ToolStripSeparator(),
            new ToolStripMenuItem("&Documents panel", null, (s, e) => _outer.Panel1Collapsed = !((ToolStripMenuItem)s!).Checked) { Checked = true, CheckOnClick = true },
            new ToolStripMenuItem("Pages, details and &text panel", null, (s, e) => _inner.Panel2Collapsed = !((ToolStripMenuItem)s!).Checked) { Checked = true, CheckOnClick = true },
            new ToolStripMenuItem("Viewer &toolbar", null, (s, e) => _viewer.ShowToolbar = ((ToolStripMenuItem)s!).Checked) { Checked = true, CheckOnClick = true },
        });

        var help = new ToolStripMenuItem("&Help");
        help.DropDownItems.Add("&Keyboard shortcuts", null, (s, e) => MessageBox.Show(this,
            "Page Down / Page Up, arrow keys, Home / End: move through the document\n" +
            "Ctrl + mouse wheel, Ctrl + plus / minus: zoom\nCtrl + 0: fit width\n" +
            "Drag with the mouse: move the pages\nCtrl + C: copy the page's text\nCtrl + P: print",
            "Keyboard shortcuts", MessageBoxButtons.OK, MessageBoxIcon.Information));
        help.DropDownItems.Add("&About", null, (s, e) => MessageBox.Show(this,
            "FreePdf Windows Forms demo\n\nThe viewer is the PdfViewer control from the FreePdf.WinForms package. " +
            "It reads and draws PDFs with FreePdf's own parser and renderer.\n\nhttps://github.com/dotnetappdev/pdffree",
            "About", MessageBoxButtons.OK, MessageBoxIcon.Information));

        menu.Items.AddRange(new ToolStripItem[] { file, view, help });
        return menu;
    }

    private void OpenSelected()
    {
        if (_documents.SelectedItem is not Entry entry)
        {
            return;
        }

        if (entry.Path != null)
        {
            OpenFile(entry.Path);
        }
        else
        {
            ShowPdf(entry.Name, entry.Build!());
        }
    }

    private void OpenWithDialog()
    {
        using var dialog = new OpenFileDialog { Filter = "PDF documents (*.pdf)|*.pdf|All files (*.*)|*.*", Title = "Open a PDF" };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            OpenFile(dialog.FileName);
        }
    }

    private void OpenFile(string path)
    {
        try
        {
            if (ShowPdf(Path.GetFileName(path), File.ReadAllBytes(path)) && !_documents.Items.Cast<Entry>().Any(e => e.Path == path))
            {
                _documents.Items.Insert(0, new Entry(Path.GetFileName(path), path, null));
                _documents.SelectedIndex = 0;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"{Path.GetFileName(path)} could not be read.\n\n{e.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>Shows a PDF; the viewer asks for a password if it needs one.</summary>
    private bool ShowPdf(string name, byte[] pdf)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            var previousName = _currentName;
            var previousBytes = _currentBytes;
            _currentName = name;
            _currentBytes = pdf;
            if (_viewer.Open(pdf))
            {
                return true;
            }

            _currentName = previousName; // the password prompt was cancelled: the old document stays
            _currentBytes = previousBytes;
            return false;
        }
        catch (PdfFormatException e)
        {
            MessageBox.Show(this, $"{name} is not a PDF FreePdf can read.\n\n{e.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void OnDocumentChanged()
    {
        var doc = _viewer.Document;
        Text = doc == null ? "FreePdf Windows Forms demo" : $"{_currentName} – FreePdf Windows Forms demo";
        _zoom.Text = doc == null ? "" : $"{_viewer.Zoom * 100:0}%";
        FillDetails(doc);
        _ = FillThumbnailsAsync(doc);
        OnPageChanged();
    }

    private void OnPageChanged()
    {
        var doc = _viewer.Document;
        _status.Text = doc == null ? "Open a PDF, pick an example on the left, or drop a PDF on the window." : $"Page {_viewer.PageIndex + 1} of {_viewer.PageCount}";
        _text.Text = doc == null ? "" : _viewer.GetPageText().Replace("\n", Environment.NewLine);

        if (_viewer.PageIndex < _thumbnails.Items.Count)
        {
            _syncingThumbnails = true;
            _thumbnails.SelectedIndices.Clear();
            _thumbnails.Items[_viewer.PageIndex].Selected = true;
            _thumbnails.Items[_viewer.PageIndex].EnsureVisible();
            _syncingThumbnails = false;
        }
    }

    private void FillDetails(PdfDocument? doc)
    {
        _details.Items.Clear();
        if (doc == null)
        {
            return;
        }

        void Add(string key, string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                _details.Items.Add(new ListViewItem(new[] { key, value }));
            }
        }

        var first = doc.GetPage(0).Size;
        var m = doc.Metadata;
        Add("Document", _currentName);
        Add("Size", _currentBytes == null ? null : $"{_currentBytes.Length / 1024.0:0.#} KB");
        Add("Pages", doc.PageCount.ToString());
        Add("Page size", $"{first.Width / 72 * 25.4:0} × {first.Height / 72 * 25.4:0} mm");
        Add("Title", m.Title);
        Add("Author", m.Author);
        Add("Subject", m.Subject);
        Add("Keywords", m.Keywords);
        Add("Creator", m.Creator);
        Add("Producer", m.Producer);
    }

    /// <summary>Renders small images of every page in the background, adding them as they are ready.</summary>
    private async Task FillThumbnailsAsync(PdfDocument? doc)
    {
        _thumbnailWork?.Cancel();
        var work = _thumbnailWork = new CancellationTokenSource();
        _thumbnails.BeginUpdate();
        _thumbnails.Items.Clear();
        _thumbnailImages.Images.Clear();
        if (doc != null)
        {
            for (var i = 0; i < doc.PageCount; i++)
            {
                _thumbnails.Items.Add(new ListViewItem((i + 1).ToString()));
            }
        }

        _thumbnails.EndUpdate();
        if (doc == null)
        {
            return;
        }

        for (var i = 0; i < doc.PageCount && !work.IsCancellationRequested; i++)
        {
            var index = i;
            Bitmap? thumb = null;
            try
            {
                thumb = await Task.Run(() => Thumbnail(doc.GetPage(index)), work.Token);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
            {
                return; // another document was opened meanwhile
            }

            if (work.IsCancellationRequested)
            {
                thumb.Dispose();
                return;
            }

            _thumbnailImages.Images.Add(thumb);
            _thumbnails.Items[index].ImageIndex = _thumbnailImages.Images.Count - 1;
        }
    }

    /// <summary>A page drawn small and centred on a fixed-size tile, so pages of any shape line up.</summary>
    private static Bitmap Thumbnail(PdfPage page)
    {
        var scale = Math.Min((ThumbWidth - 6) / page.Size.Width, (ThumbHeight - 6) / page.Size.Height);
        using var image = page.ToBitmap(72 * scale);
        var tile = new Bitmap(ThumbWidth, ThumbHeight);
        using var g = Graphics.FromImage(tile);
        var x = (ThumbWidth - image.Width) / 2;
        var y = (ThumbHeight - image.Height) / 2;
        g.FillRectangle(Brushes.Gainsboro, x + 2, y + 2, image.Width, image.Height);
        g.DrawImageUnscaled(image, x, y);
        g.DrawRectangle(Pens.DarkGray, x, y, image.Width - 1, image.Height - 1);
        return tile;
    }

    private void SaveCopy()
    {
        if (_currentBytes == null || _viewer.Document == null)
        {
            return;
        }

        using var dialog = new SaveFileDialog { Filter = "PDF documents (*.pdf)|*.pdf", FileName = Path.ChangeExtension(_currentName.Split(" (")[0], ".pdf") };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            File.WriteAllBytes(dialog.FileName, _currentBytes);
        }
    }

    private void PrintPreview()
    {
        if (_viewer.Document == null)
        {
            return;
        }

        using var print = _viewer.CreatePrintDocument();
        using var preview = new PrintPreviewDialog { Document = print, Width = 1000, Height = 800 };
        preview.ShowDialog(this);
    }

    private static TabPage Tab(string title, Control content)
    {
        var page = new TabPage(title);
        page.Controls.Add(content);
        return page;
    }

    private static string? PdfIn(DragEventArgs e) =>
        (e.Data?.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault(f => f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _thumbnailWork?.Cancel();
            _thumbnailImages.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>A row in the document list: a file you opened, or an example built on demand.</summary>
    private sealed record Entry(string Name, string? Path, Func<byte[]>? Build)
    {
        public override string ToString() => Path == null ? "Example: " + Name : Name;
    }
}
