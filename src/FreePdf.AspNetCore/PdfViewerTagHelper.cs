using System;
using System.Globalization;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace FreePdf.AspNetCore
{
    /// <summary>
    /// A PDF viewer for Razor Pages and MVC views: <c>&lt;pdf-viewer doc-id="annual-report" /&gt;</c>. It shows every
    /// page in a scrolling area with page and zoom controls (fit width, fit page, 25% to 400%), and loads page
    /// images from the <c>MapFreePdf()</c> endpoints as they scroll into view, sharp on high-DPI screens. Its
    /// script and styles are served by <c>MapFreePdf()</c> too and added to the page once. Register with
    /// <c>@addTagHelper *, FreePdf.AspNetCore</c>.
    /// </summary>
    /// <example>
    /// <code>
    /// &lt;pdf-viewer doc-id="annual-report" zoom="fit-width" height="70vh" download-url="/files/annual-report.pdf" /&gt;
    /// </code>
    /// </example>
    [HtmlTargetElement("pdf-viewer", TagStructure = TagStructure.WithoutEndTag)]
    public sealed class PdfViewerTagHelper : TagHelper
    {
        private const string AssetsWritten = "FreePdf.AspNetCore.ViewerAssetsWritten";
        private readonly FreePdfOptions _options;

        /// <summary>Created by Razor.</summary>
        public PdfViewerTagHelper(IOptions<FreePdfOptions> options)
        {
            _options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
        }

        /// <summary>Id passed to the <see cref="IPdfSourceProvider"/>.</summary>
        [HtmlAttributeName("doc-id")]
        public string DocId { get; set; } = string.Empty;

        /// <summary>The zero-based page to open at. Default 0.</summary>
        public int Page { get; set; }

        /// <summary><c>fit-width</c> (the default), <c>fit-page</c>, or a number where 1 is the printed size.</summary>
        public string Zoom { get; set; } = "fit-width";

        /// <summary><c>continuous</c> (all pages, the default) or <c>single</c> (one page at a time).</summary>
        public string Mode { get; set; } = "continuous";

        /// <summary>Whether to show the page and zoom toolbar. Default true.</summary>
        public bool Toolbar { get; set; } = true;

        /// <summary>The viewer's CSS height, such as <c>600px</c> or <c>70vh</c>. Default: the stylesheet's 80vh.</summary>
        public string? Height { get; set; }

        /// <summary>Optional image format for pages: <c>png</c> (the default), <c>jpeg</c> or <c>webp</c>.</summary>
        public ImageFormat? Format { get; set; }

        /// <summary>When set, the toolbar has a Download link to this URL (the original PDF, for example).</summary>
        [HtmlAttributeName("download-url")]
        public string? DownloadUrl { get; set; }

        /// <summary>
        /// Whether to add the viewer's script and stylesheet before the first viewer on the page. Default true; set it
        /// to false when your layout already links <c>{prefix}/_viewer/viewer.js</c> and <c>viewer.css</c>.
        /// </summary>
        [HtmlAttributeName("include-assets")]
        public bool IncludeAssets { get; set; } = true;

        /// <summary>The current view, used to add the assets once per page. Set by Razor.</summary>
        [ViewContext]
        [HtmlAttributeNotBound]
        public ViewContext? ViewContext { get; set; }

        /// <inheritdoc />
        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (output is null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (string.IsNullOrEmpty(DocId))
            {
                throw new InvalidOperationException("<pdf-viewer> needs a doc-id attribute.");
            }

            var zoom = Zoom.Trim().ToLowerInvariant();
            if (zoom != "fit-width" && zoom != "fit-page" &&
                !(double.TryParse(zoom, NumberStyles.Float, CultureInfo.InvariantCulture, out var factor) && factor > 0))
            {
                throw new InvalidOperationException($"<pdf-viewer zoom=\"{Zoom}\"> must be fit-width, fit-page or a number such as 1.5.");
            }

            var mode = Mode.Trim().ToLowerInvariant();
            if (mode != "continuous" && mode != "single")
            {
                throw new InvalidOperationException($"<pdf-viewer mode=\"{Mode}\"> must be continuous or single.");
            }

            var prefix = _options.EndpointPrefix.TrimEnd('/');
            var src = $"{prefix}/{Uri.EscapeDataString(DocId)}";

            output.TagName = "div";
            output.TagMode = TagMode.StartTagAndEndTag;
            var existingClass = output.Attributes.TryGetAttribute("class", out var c) ? c.Value + " " : string.Empty;
            output.Attributes.SetAttribute("class", existingClass + "freepdf-viewer");
            output.Attributes.SetAttribute("data-freepdf-viewer", string.Empty);
            output.Attributes.SetAttribute("data-src", src);
            output.Attributes.SetAttribute("data-page", Math.Max(0, Page).ToString(CultureInfo.InvariantCulture));
            output.Attributes.SetAttribute("data-zoom", zoom);
            output.Attributes.SetAttribute("data-mode", mode);
            output.Attributes.SetAttribute("data-max-dpi", _options.MaxDpi.ToString(CultureInfo.InvariantCulture));
            output.Attributes.SetAttribute("data-toolbar", Toolbar ? "true" : "false");
            if (Format.HasValue)
            {
                output.Attributes.SetAttribute("data-format", Format.Value.ToString().ToLowerInvariant());
            }

            if (!string.IsNullOrEmpty(DownloadUrl))
            {
                output.Attributes.SetAttribute("data-download", DownloadUrl);
            }

            if (!string.IsNullOrEmpty(Height))
            {
                var style = output.Attributes.TryGetAttribute("style", out var s) ? s.Value + ";" : string.Empty;
                output.Attributes.SetAttribute("style", style + "height:" + Height);
            }

            if (!output.Attributes.ContainsName("role"))
            {
                output.Attributes.SetAttribute("role", "region");
            }

            if (!output.Attributes.ContainsName("aria-label"))
            {
                output.Attributes.SetAttribute("aria-label", "PDF viewer");
            }

            // Without JavaScript, the first page still shows.
            var encoder = HtmlEncoder.Default;
            output.Content.SetHtmlContent(
                $"<noscript><img class=\"freepdf-page\" src=\"{encoder.Encode(src)}/page/{Math.Max(0, Page).ToString(CultureInfo.InvariantCulture)}\" alt=\"Page {(Math.Max(0, Page) + 1).ToString(CultureInfo.InvariantCulture)}\" /></noscript>");

            var items = ViewContext?.HttpContext.Items;
            if (IncludeAssets && (items == null || !items.ContainsKey(AssetsWritten)))
            {
                if (items != null)
                {
                    items[AssetsWritten] = true;
                }

                var v = Uri.EscapeDataString(ViewerAssets.Version);
                output.PreElement.AppendHtml(
                    $"<link rel=\"stylesheet\" href=\"{encoder.Encode(prefix)}/_viewer/viewer.css?v={v}\" />" +
                    $"<script src=\"{encoder.Encode(prefix)}/_viewer/viewer.js?v={v}\" defer></script>");
            }
        }
    }
}
