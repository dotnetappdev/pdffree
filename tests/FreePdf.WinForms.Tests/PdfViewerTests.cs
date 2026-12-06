using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using FreePdf.Layout;
using FreePdf.Skia;
using NUnit.Framework;

namespace FreePdf.WinForms.Tests
{
    /// <summary>The Windows Forms viewer, driven in a form off screen on an STA thread as an app would use it.</summary>
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public class PdfViewerTests
    {
        private Form _form = null!;
        private PdfViewer _viewer = null!;

        /// <summary>Pages of A5 portrait, each saying "Page n" and with a red square at the top left of the first.</summary>
        private static byte[] Pdf(int pages = 5, Action<DocumentDescriptor>? extra = null) => Document.Create(d =>
        {
            d.Title("Viewer test");
            extra?.Invoke(d);
            for (var i = 1; i <= pages; i++)
            {
                var n = i;
                d.Page(p =>
                {
                    p.Size(PageSize.A5).Margin(0);
                    p.Content().Column(c =>
                    {
                        if (n == 1)
                        {
                            c.Item().Width(100).Height(100).Background("#FF0000");
                        }

                        c.Item().Padding(20).Text($"Page {n}").FontSize(20);
                    });
                });
            }
        }).GeneratePdf();

        [SetUp]
        public void SetUp()
        {
            _form = new Form { ClientSize = new Size(900, 700), ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-2000, -2000) };
            _viewer = new PdfViewer { Dock = DockStyle.Fill };
            _form.Controls.Add(_viewer);
            _form.Show(); // off screen; Windows Forms only scrolls and paints controls that are shown
            Application.DoEvents();
        }

        [TearDown]
        public void TearDown()
        {
            // Handle queued messages first, such as the settings broadcast printing can cause, so none arrives
            // while the controls are being disposed.
            _form.Hide();
            Application.DoEvents();
            _form.Dispose();
        }

        /// <summary>Paints the viewer until every page in view has been rendered, then returns what it shows.</summary>
        private Bitmap Snapshot()
        {
            var bitmap = new Bitmap(_viewer.Width, _viewer.Height);
            var watch = Stopwatch.StartNew();
            while (true)
            {
                _viewer.DrawToBitmap(bitmap, new Rectangle(Point.Empty, _viewer.Size));
                Application.DoEvents();
                if (!PagesPending() || watch.Elapsed > TimeSpan.FromSeconds(20))
                {
                    _viewer.DrawToBitmap(bitmap, new Rectangle(Point.Empty, _viewer.Size));
                    return bitmap;
                }

                Thread.Sleep(20);
            }
        }

        private bool PagesPending()
        {
            var rendering = (HashSet<int>)typeof(PdfViewer).GetField("_rendering", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(_viewer)!;
            return rendering.Count > 0;
        }

        [Test]
        public void Open_ShowsTheDocument_AndRaisesDocumentLoaded()
        {
            var loaded = 0;
            _viewer.DocumentLoaded += (s, e) => loaded++;

            Assert.That(_viewer.Open(Pdf()), Is.True);

            Assert.That(_viewer.PageCount, Is.EqualTo(5));
            Assert.That(_viewer.PageIndex, Is.EqualTo(0));
            Assert.That(_viewer.Document, Is.Not.Null);
            Assert.That(loaded, Is.EqualTo(1));
            Assert.That(_viewer.GetPageText(2), Does.Contain("Page 3"));
        }

        [Test]
        public void Navigation_MovesBetweenPages_AndClamps()
        {
            _viewer.Open(Pdf());
            var changes = 0;
            _viewer.PageIndexChanged += (s, e) => changes++;

            _viewer.NextPage();
            Assert.That(_viewer.PageIndex, Is.EqualTo(1));
            _viewer.LastPage();
            Assert.That(_viewer.PageIndex, Is.EqualTo(4));
            _viewer.NextPage();
            Assert.That(_viewer.PageIndex, Is.EqualTo(4), "no page after the last");
            _viewer.PageIndex = -3;
            Assert.That(_viewer.PageIndex, Is.EqualTo(0));
            _viewer.GoToPage(2);
            Assert.That(_viewer.ScrollY, Is.EqualTo(_viewer.ViewLayout.OffsetOf(2, _viewer.PageSpacing)), "the page is scrolled to the top");
            Assert.That(changes, Is.EqualTo(4));
        }

        [Test]
        public void GoToPage_BeforeTheFormIsShown_ScrollsThereWhenItIs()
        {
            using var form = new Form { ClientSize = new Size(900, 700), ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-2000, -2000) };
            var viewer = new PdfViewer { Dock = DockStyle.Fill };
            form.Controls.Add(viewer);
            viewer.Open(Pdf());
            viewer.GoToPage(3);
            Assert.That(viewer.PageIndex, Is.EqualTo(3));

            form.Show();
            Application.DoEvents();

            Assert.That(viewer.ScrollY, Is.EqualTo(viewer.ViewLayout.OffsetOf(3, viewer.PageSpacing)));
            Assert.That(viewer.PageIndex, Is.EqualTo(3));
        }

        [Test]
        public void SinglePageMode_ShowsOnePageAtATime()
        {
            _viewer.Open(Pdf());
            _viewer.GoToPage(3);
            _viewer.ViewMode = PdfViewMode.SinglePage;

            Assert.That(_viewer.PageIndex, Is.EqualTo(3), "switching mode keeps the page");
            Assert.That(_viewer.ViewLayout.VisiblePages(0, 10000).ToArray(), Is.EqualTo(new[] { 3 }));
            _viewer.PreviousPage();
            Assert.That(_viewer.PageIndex, Is.EqualTo(2));
            Assert.That(_viewer.ViewLayout.CurrentPage, Is.EqualTo(2));
        }

        [Test]
        public void Zoom_FitWidthByDefault_ThenCustomAndSteps()
        {
            _viewer.Open(Pdf());
            Assert.That(_viewer.ZoomMode, Is.EqualTo(PdfZoomMode.FitWidth));
            var page = _viewer.ViewLayout.PageBounds(0);
            Assert.That(page.Width, Is.GreaterThan(_viewer.Width - SystemInformation.VerticalScrollBarWidth - (3 * _viewer.PageSpacing)));

            var zoomChanges = 0;
            _viewer.ZoomChanged += (s, e) => zoomChanges++;
            _viewer.Zoom = 1;
            Assert.That(_viewer.ZoomMode, Is.EqualTo(PdfZoomMode.Custom));
            _viewer.ZoomIn();
            Assert.That(_viewer.Zoom, Is.EqualTo(1.1).Within(1e-9));
            _viewer.ZoomOut();
            _viewer.ZoomOut();
            Assert.That(_viewer.Zoom, Is.EqualTo(0.9).Within(1e-9));
            Assert.That(zoomChanges, Is.EqualTo(4));

            _viewer.ZoomMode = PdfZoomMode.FitPage;
            Assert.That(_viewer.ViewLayout.PageBounds(0).Height, Is.LessThanOrEqualTo(_viewer.Height));
        }

        [Test]
        public void Pages_AreRenderedIntoTheView()
        {
            _viewer.ShowToolbar = false;
            _viewer.Zoom = 1;
            _viewer.Open(Pdf());

            using var shot = Snapshot();
            var page = _viewer.ViewLayout.PageBounds(0);
            var red = shot.GetPixel(page.X + 20, page.Y + 20);
            var white = shot.GetPixel(page.X + page.Width - 20, page.Y + 20); // top right: the page is taller than the view
            var background = shot.GetPixel(2, 2);

            Assert.That(red.R, Is.GreaterThan(200));
            Assert.That(red.G, Is.LessThan(60), "the red square at the top left of page 1");
            Assert.That(white.ToArgb(), Is.EqualTo(Color.White.ToArgb()), "the rest of the page is white");
            Assert.That(background.ToArgb(), Is.EqualTo(_viewer.PageAreaColor.ToArgb()), "the area around the pages");
        }

        [Test]
        public void EncryptedPdf_AsksForThePassword()
        {
            var pdf = Pdf(2, d => d.Encrypt("secret"));
            var attempts = new List<int>();
            _viewer.PasswordRequired += (s, e) =>
            {
                attempts.Add(e.Attempt);
                e.Password = e.Attempt == 1 ? "wrong" : "secret";
            };

            Assert.That(_viewer.Open(pdf), Is.True);
            Assert.That(attempts, Is.EqualTo(new[] { 1, 2 }), "asked again after a wrong password");
            Assert.That(_viewer.PageCount, Is.EqualTo(2));
        }

        [Test]
        public void EncryptedPdf_CancelledPrompt_LeavesTheViewerAsItWas()
        {
            _viewer.Open(Pdf(3));
            _viewer.PasswordRequired += (s, e) => e.Cancel = true;

            Assert.That(_viewer.Open(Pdf(2, d => d.Encrypt("secret"))), Is.False);
            Assert.That(_viewer.PageCount, Is.EqualTo(3), "the previous document is still shown");
        }

        [Test]
        public void EncryptedPdf_WithoutPromptOrHandler_Throws()
        {
            _viewer.PromptForPassword = false;
            Assert.Throws<PdfPasswordException>(() => _viewer.Open(Pdf(1, d => d.Encrypt("secret"))));
            Assert.That(_viewer.Open(Pdf(1, d => d.Encrypt("secret")), "secret"), Is.True);
        }

        [Test]
        public void Documents_OpenedByTheViewer_AreDisposedOnClose_ButYoursAreNot()
        {
            _viewer.Open(Pdf());
            var owned = _viewer.Document!;
            _viewer.Close();
            Assert.That(_viewer.Document, Is.Null);
            Assert.That(_viewer.PageCount, Is.EqualTo(0));
            Assert.Throws<ObjectDisposedException>(() => owned.GetPage(0));

            using var mine = PdfFile.Load(Pdf(2));
            _viewer.Document = mine;
            _viewer.Close();
            Assert.That(mine.GetPage(1).ExtractText(), Does.Contain("Page 2"), "a document you set is yours to dispose");
        }

        [Test]
        public void ToBitmap_MatchesTheSkiaRenderer()
        {
            using var doc = PdfFile.Load(Pdf(1));
            using var bitmap = doc.GetPage(0).ToBitmap(72);
            using var skia = new SkiaPdfRenderer().RenderToBitmap(doc.GetPage(0), new RenderOptions { Dpi = 72 });

            Assert.That(bitmap.Width, Is.EqualTo(skia.Width));
            Assert.That(bitmap.Height, Is.EqualTo(skia.Height));
            for (var y = 0; y < bitmap.Height; y += 7)
            {
                for (var x = 0; x < bitmap.Width; x += 7)
                {
                    var a = bitmap.GetPixel(x, y);
                    var b = skia.GetPixel(x, y);
                    Assert.That((a.R, a.G, a.B), Is.EqualTo((b.Red, b.Green, b.Blue)), $"pixel {x},{y}");
                }
            }
        }

        [Test]
        public void Print_PrintsEveryPage_OrTheRangeChosen()
        {
            if (PrinterSettings.InstalledPrinters.Count == 0)
            {
                Assert.Ignore("No printer is installed, not even a virtual one.");
            }

            _viewer.Open(Pdf(4));
            using (var print = _viewer.CreatePrintDocument())
            {
                var preview = new PreviewPrintController();
                print.PrintController = preview;
                print.Print();
                Assert.That(preview.GetPreviewPageInfo().Length, Is.EqualTo(4));
            }

            using (var print = _viewer.CreatePrintDocument())
            {
                var preview = new PreviewPrintController();
                print.PrintController = preview;
                print.PrinterSettings.PrintRange = PrintRange.SomePages;
                print.PrinterSettings.FromPage = 2;
                print.PrinterSettings.ToPage = 3;
                print.Print();
                Assert.That(preview.GetPreviewPageInfo().Length, Is.EqualTo(2));
            }
        }

        [Test]
        public void ToBitmap_ChecksItsArguments()
        {
            using var doc = PdfFile.Load(Pdf(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => doc.GetPage(0).ToBitmap(0));
            Assert.Throws<ArgumentNullException>(() => PdfBitmap.ToBitmap(null!));
        }
    }
}
