using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;

namespace FreePdf.Blazor
{
    /// <summary>
    /// Shows one page of a PDF at a time with page and zoom controls.
    /// Pages are rendered with the registered <see cref="IPdfRenderer"/> and shown as PNG data URIs: on the server
    /// in server render modes, or in the browser with WebAssembly (add SkiaSharp.NativeAssets.WebAssembly).
    /// </summary>
    public partial class PdfViewer
    {
        private byte[]? _loadedData;
        private PdfDocument? _document;
        private string? _imageSrc;
        private string? _error;
        private int _renderedPage = -1;
        private double _renderedZoom;

        /// <summary>The PDF bytes to show.</summary>
        [Parameter]
        public byte[]? Data { get; set; }

        /// <summary>Optional password for encrypted PDFs.</summary>
        [Parameter]
        public string? Password { get; set; }

        /// <summary>Zero-based page shown. Supports <c>@bind-PageIndex</c>.</summary>
        [Parameter]
        public int PageIndex { get; set; }

        /// <summary>Raised when the user changes page.</summary>
        [Parameter]
        public EventCallback<int> PageIndexChanged { get; set; }

        /// <summary>Zoom factor; 1 = 96 DPI. Clamped to 0.25 - 4. Supports <c>@bind-Zoom</c>.</summary>
        [Parameter]
        public double Zoom { get; set; } = 1;

        /// <summary>Raised when the user changes zoom.</summary>
        [Parameter]
        public EventCallback<double> ZoomChanged { get; set; }

        /// <summary>Whether to show the page/zoom toolbar. Default true.</summary>
        [Parameter]
        public bool ShowToolbar { get; set; } = true;

        /// <summary>Extra CSS class on the outer element.</summary>
        [Parameter]
        public string? CssClass { get; set; }

        /// <summary>Raised with the page count after a document loads.</summary>
        [Parameter]
        public EventCallback<int> OnLoaded { get; set; }

        /// <summary>Raised when the document cannot be opened.</summary>
        [Parameter]
        public EventCallback<Exception> OnError { get; set; }

        /// <summary>Number of pages in the loaded document, or 0.</summary>
        public int PageCount => _document?.PageCount ?? 0;

        /// <inheritdoc />
        public void Dispose()
        {
            _document?.Dispose();
            _document = null;
            GC.SuppressFinalize(this);
        }

        /// <inheritdoc />
        protected override async Task OnParametersSetAsync()
        {
            Zoom = Math.Max(0.25, Math.Min(4, Zoom));

            if (!ReferenceEquals(Data, _loadedData))
            {
                _loadedData = Data;
                _document?.Dispose();
                _document = null;
                _error = null;
                _renderedPage = -1;

                if (Data is null)
                {
                    return;
                }

                try
                {
                    _document = PdfDocument.Load(Data, Engine, new PdfLoadOptions { Password = Password });
                }
                catch (PdfFormatException ex)
                {
                    _error = ex.Message;
                    await OnError.InvokeAsync(ex);
                    return;
                }

                await OnLoaded.InvokeAsync(_document.PageCount);
            }

            if (_document is null || _document.PageCount == 0)
            {
                return;
            }

            PageIndex = Math.Max(0, Math.Min(_document.PageCount - 1, PageIndex));
            await RenderCurrentPageAsync();
        }

        private async Task RenderCurrentPageAsync()
        {
            if (_document is null || (_renderedPage == PageIndex && _renderedZoom.Equals(Zoom)))
            {
                return;
            }

            using var ms = new MemoryStream();
            await Renderer.RenderPageAsync(_document.GetPage(PageIndex), ms, new RenderOptions { Dpi = 96 * Zoom });
            _imageSrc = "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
            _renderedPage = PageIndex;
            _renderedZoom = Zoom;
        }

        private Task PreviousAsync() => GoToAsync(PageIndex - 1);

        private Task NextAsync() => GoToAsync(PageIndex + 1);

        private async Task GoToAsync(int index)
        {
            if (_document is null || index < 0 || index >= _document.PageCount)
            {
                return;
            }

            PageIndex = index;
            await RenderCurrentPageAsync();
            await PageIndexChanged.InvokeAsync(index);
        }

        private async Task ZoomByAsync(double factor)
        {
            Zoom = Math.Max(0.25, Math.Min(4, Zoom * factor));
            await RenderCurrentPageAsync();
            await ZoomChanged.InvokeAsync(Zoom);
        }
    }
}
