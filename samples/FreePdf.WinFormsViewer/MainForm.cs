using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using FreePdf.Documents;
using FreePdf.Layout;
using FreePdf.WinForms;

namespace FreePdf.WinFormsViewer;

/// <summary>The viewer window: a menu, the FreePdf <see cref="PdfViewer"/> control and a status bar.</summary>
internal sealed class MainForm : Form
{
    private readonly PdfViewer _viewer = new() { Dock = DockStyle.Fill };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _zoom = new();

    public MainForm(string? path)
    {
        Text = "FreePdf viewer";
        ClientSize = new Size(1000, 800);
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;

        var menu = new MenuStrip();
        var file = new ToolStripMenuItem("&File");
        file.DropDownItems.Add(new ToolStripMenuItem("&Open…", null, (s, e) => OpenWithDialog(), Keys.Control | Keys.O));
        file.DropDownItems.Add(new ToolStripMenuItem("Open sample &invoice", null, (s, e) => _viewer.Open(SampleInvoice())));
        file.DropDownItems.Add(new ToolStripMenuItem("Open &password-protected sample (password: secret)", null, (s, e) => _viewer.Open(ProtectedSample())));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(new ToolStripMenuItem("&Print…", null, (s, e) => _viewer.Print(), Keys.Control | Keys.P));
        file.DropDownItems.Add(new ToolStripMenuItem("Print pre&view…", null, (s, e) => Preview()));
        file.DropDownItems.Add(new ToolStripMenuItem("&Close", null, (s, e) => _viewer.Close(), Keys.Control | Keys.W));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(new ToolStripMenuItem("E&xit", null, (s, e) => Close()));

        var view = new ToolStripMenuItem("&View");
        view.DropDownItems.Add(new ToolStripMenuItem("&Continuous", null, (s, e) => _viewer.ViewMode = PdfViewMode.Continuous));
        view.DropDownItems.Add(new ToolStripMenuItem("&Single page", null, (s, e) => _viewer.ViewMode = PdfViewMode.SinglePage));
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(new ToolStripMenuItem("Fit &width", null, (s, e) => _viewer.ZoomMode = PdfZoomMode.FitWidth));
        view.DropDownItems.Add(new ToolStripMenuItem("Fit &page", null, (s, e) => _viewer.ZoomMode = PdfZoomMode.FitPage));
        view.DropDownItems.Add(new ToolStripMenuItem("&Actual size", null, (s, e) => _viewer.Zoom = 1));
        view.DropDownItems.Add(new ToolStripSeparator());
        var toolbar = new ToolStripMenuItem("&Toolbar", null, (s, e) => _viewer.ShowToolbar = !_viewer.ShowToolbar) { Checked = true, CheckOnClick = true };
        view.DropDownItems.Add(toolbar);
        menu.Items.AddRange(new ToolStripItem[] { file, view });

        // The viewer's own toolbar can take your buttons too.
        _viewer.Toolbar.Items.Insert(0, new ToolStripButton("Open…", null, (s, e) => OpenWithDialog()) { DisplayStyle = ToolStripItemDisplayStyle.Text });
        _viewer.Toolbar.Items.Insert(1, new ToolStripSeparator());

        var status = new StatusStrip();
        status.Items.AddRange(new ToolStripItem[] { _status, _zoom });

        Controls.Add(_viewer);
        Controls.Add(menu);
        Controls.Add(status);
        MainMenuStrip = menu;

        _viewer.DocumentLoaded += (s, e) => UpdateStatus();
        _viewer.PageIndexChanged += (s, e) => UpdateStatus();
        _viewer.ZoomChanged += (s, e) => UpdateStatus();
        DragEnter += (s, e) => e.Effect = PdfIn(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (s, e) => { if (PdfIn(e) is string dropped) OpenFile(dropped); };
        Shown += (s, e) =>
        {
            if (path != null)
            {
                OpenFile(path);
            }
            else
            {
                _viewer.Open(SampleInvoice());
            }
        };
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
            if (_viewer.Open(path))
            {
                Text = Path.GetFileName(path) + " – FreePdf viewer";
            }
        }
        catch (Exception e) when (e is PdfFormatException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"{Path.GetFileName(path)} could not be opened.\n\n{e.Message}", "FreePdf viewer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void Preview()
    {
        if (_viewer.Document == null)
        {
            return;
        }

        using var print = _viewer.CreatePrintDocument();
        using var preview = new PrintPreviewDialog { Document = print, Width = 900, Height = 800 };
        preview.ShowDialog(this);
    }

    private void UpdateStatus()
    {
        _status.Text = _viewer.Document == null
            ? "Open a PDF with File > Open, or drop one here."
            : $"Page {_viewer.PageIndex + 1} of {_viewer.PageCount}" + (string.IsNullOrEmpty(_viewer.Document.Metadata.Title) ? string.Empty : " · " + _viewer.Document.Metadata.Title);
        _zoom.Text = _viewer.Document == null ? string.Empty : $"{_viewer.Zoom * 100:0}%";
    }

    private static string? PdfIn(DragEventArgs e) =>
        (e.Data?.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault(f => f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase));

    /// <summary>A two-page invoice made with FreePdf.Documents, so the viewer has something to show straight away.</summary>
    private static byte[] SampleInvoice()
    {
        var lines = Enumerable.Range(1, 40).Select(n => new LineItem($"Consulting, week {n}", 37.5m, 85m) { Unit = "hrs", Detail = "Project Contoso" });
        return Invoice.Create("INV-2026-0100")
            .Issued(DateTime.Today).DueInDays(30)
            .Seller(s => s.Name("Northwind Studio Ltd").Address("12 Harbour Road", "Bristol BS1 5TT").TaxId("GB 123 4567 89"))
            .Buyer(b => b.Name("Contoso Ltd").Address("1 High Street", "Leeds LS1 4AP"))
            .Currency("GBP", CultureInfo.GetCultureInfo("en-GB")).TaxRate(20)
            .Items(lines)
            .PaymentTerms("Payment within 30 days.")
            .GeneratePdf();
    }

    /// <summary>A PDF that needs the password "secret": the viewer asks for it.</summary>
    private static byte[] ProtectedSample() => Document.Create(d => d
        .Title("Protected sample")
        .Encrypt("secret", permissions: PdfPermissions.Print | PdfPermissions.PrintHighQuality)
        .Page(p =>
        {
            p.Size(PageSize.A4).Margin(2, Unit.Centimetre);
            p.Content().Column(c =>
            {
                c.Spacing(10);
                c.Item().Text("Password-protected PDF").FontSize(24).Bold();
                c.Item().Text("You typed the right password. This file is encrypted with AES-256; readers may print it but not copy text or change it.");
            });
        })).GeneratePdf();
}
