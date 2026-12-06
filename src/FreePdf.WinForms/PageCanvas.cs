using System;
using System.Drawing;
using System.Windows.Forms;

namespace FreePdf.WinForms
{
    /// <summary>The scrolling surface inside <see cref="PdfViewer"/> that pages are drawn on.</summary>
    internal sealed class PageCanvas : ScrollableControl
    {
        private readonly PdfViewer _viewer;
        private Point? _dragStart;
        private Point _dragScroll;
        private int _dpi;

        public PageCanvas(PdfViewer viewer)
        {
            _viewer = viewer;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AutoScroll = true;
            TabStop = true;
            Cursor = Cursors.Default;
        }

        /// <summary>The screen's DPI (96 at 100% scaling), so a zoom of 1 is the printed size on any screen.</summary>
        public int ScreenDpi
        {
            get
            {
                if (_dpi == 0)
                {
#if NET
                    _dpi = IsHandleCreated ? DeviceDpi : 96;
#else
                    if (IsHandleCreated)
                    {
                        using var g = CreateGraphics();
                        _dpi = (int)Math.Round(g.DpiX);
                    }
                    else
                    {
                        return 96;
                    }
#endif
                }

                return _dpi;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _dpi = 0;
            _viewer.OnCanvasResized();
        }

#if NET
        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            _dpi = 0;
            _viewer.OnCanvasResized();
        }
#endif

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            _viewer.PaintPages(e.Graphics);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            _viewer.OnCanvasScrolled();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if ((ModifierKeys & Keys.Control) != 0)
            {
                _viewer.ZoomByWheel(e.Delta, e.Y);
                if (e is HandledMouseEventArgs handled)
                {
                    handled.Handled = true;
                }

                return;
            }

            base.OnMouseWheel(e);
            _viewer.OnCanvasScrolled();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            _viewer.OnCanvasShown();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _viewer.OnCanvasResized();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up:
                case Keys.Down:
                case Keys.Left:
                case Keys.Right:
                case Keys.PageUp:
                case Keys.PageDown:
                case Keys.Home:
                case Keys.End:
                case Keys.Space:
                    return true;
                default:
                    return base.IsInputKey(keyData);
            }
        }

        // Drag with the left button to move the pages, as with a hand tool.
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button == MouseButtons.Left)
            {
                _dragStart = e.Location;
                _dragScroll = new Point(-AutoScrollPosition.X, -AutoScrollPosition.Y);
                Cursor = Cursors.SizeAll;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragStart is Point start && e.Button == MouseButtons.Left)
            {
                AutoScrollPosition = new Point(_dragScroll.X - (e.X - start.X), _dragScroll.Y - (e.Y - start.Y));
                _viewer.OnCanvasScrolled();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragStart = null;
            Cursor = Cursors.Default;
            Capture = false;
        }
    }
}
