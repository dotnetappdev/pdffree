using System;
using System.Globalization;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace FreePdf.AspNetCore
{
    /// <summary>
    /// Renders <c>&lt;pdf-page doc-id="report" page="0" dpi="144" /&gt;</c> as an <c>&lt;img&gt;</c> pointing at the FreePdf page endpoint.
    /// Register with <c>@addTagHelper *, FreePdf.AspNetCore</c>.
    /// </summary>
    [HtmlTargetElement("pdf-page", TagStructure = TagStructure.WithoutEndTag)]
    public sealed class PdfPageTagHelper : TagHelper
    {
        private readonly FreePdfOptions _options;

        /// <summary>Created by Razor.</summary>
        public PdfPageTagHelper(IOptions<FreePdfOptions> options)
        {
            _options = options.Value;
        }

        /// <summary>Id passed to the <see cref="IPdfSourceProvider"/>.</summary>
        [HtmlAttributeName("doc-id")]
        public string DocId { get; set; } = string.Empty;

        /// <summary>Zero-based page index.</summary>
        public int Page { get; set; }

        /// <summary>Optional DPI.</summary>
        public double? Dpi { get; set; }

        /// <summary>Optional image format.</summary>
        public ImageFormat? Format { get; set; }

        /// <inheritdoc />
        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (string.IsNullOrEmpty(DocId))
            {
                throw new InvalidOperationException("<pdf-page> needs a doc-id attribute.");
            }

            var url = $"{_options.EndpointPrefix.TrimEnd('/')}/{Uri.EscapeDataString(DocId)}/page/{Page.ToString(CultureInfo.InvariantCulture)}";
            var query = string.Empty;
            if (Dpi.HasValue)
            {
                query += "dpi=" + Dpi.Value.ToString(CultureInfo.InvariantCulture);
            }

            if (Format.HasValue)
            {
                query += (query.Length > 0 ? "&" : string.Empty) + "format=" + Format.Value.ToString().ToLowerInvariant();
            }

            output.TagName = "img";
            output.TagMode = TagMode.SelfClosing;
            output.Attributes.SetAttribute("src", query.Length > 0 ? url + "?" + query : url);
            if (!output.Attributes.ContainsName("alt"))
            {
                output.Attributes.SetAttribute("alt", $"Page {Page + 1}");
            }

            if (!output.Attributes.ContainsName("loading"))
            {
                output.Attributes.SetAttribute("loading", "lazy");
            }

            var existingClass = output.Attributes.TryGetAttribute("class", out var c) ? c.Value + " " : string.Empty;
            output.Attributes.SetAttribute("class", existingClass + "freepdf-page");
        }
    }
}
