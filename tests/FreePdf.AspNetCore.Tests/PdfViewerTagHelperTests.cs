using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;
using Xunit;

namespace FreePdf.AspNetCore.Tests
{
    /// <summary>The &lt;pdf-viewer&gt; tag helper: the element it writes and its script and stylesheet, added once per page.</summary>
    public class PdfViewerTagHelperTests
    {
        private static PdfViewerTagHelper Helper(ViewContext? view = null, FreePdfOptions? options = null) =>
            new PdfViewerTagHelper(Options.Create(options ?? new FreePdfOptions())) { ViewContext = view ?? new ViewContext { HttpContext = new DefaultHttpContext() } };

        private static TagHelperOutput Run(PdfViewerTagHelper helper, params TagHelperAttribute[] attributes)
        {
            var attrs = new TagHelperAttributeList(attributes);
            var context = new TagHelperContext("pdf-viewer", attrs, new Dictionary<object, object>(), "id");
            var output = new TagHelperOutput("pdf-viewer", attrs, (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
            helper.Process(context, output);
            return output;
        }

        private static string Attr(TagHelperOutput output, string name) => output.Attributes[name].Value.ToString()!;

        [Fact]
        public void WritesADivTheScriptTurnsIntoAViewer()
        {
            var helper = Helper();
            helper.DocId = "annual report";
            helper.Page = 2;
            helper.Zoom = "1.5";
            helper.Mode = "single";
            helper.Format = ImageFormat.Webp;
            helper.Height = "70vh";
            helper.DownloadUrl = "/files/annual-report.pdf";
            var output = Run(helper, new TagHelperAttribute("class", "shadow"));

            output.TagName.Should().Be("div");
            output.TagMode.Should().Be(TagMode.StartTagAndEndTag);
            Attr(output, "class").Should().Be("shadow freepdf-viewer");
            output.Attributes.ContainsName("data-freepdf-viewer").Should().BeTrue();
            Attr(output, "data-src").Should().Be("/pdf/annual%20report");
            Attr(output, "data-page").Should().Be("2");
            Attr(output, "data-zoom").Should().Be("1.5");
            Attr(output, "data-mode").Should().Be("single");
            Attr(output, "data-format").Should().Be("webp");
            Attr(output, "data-max-dpi").Should().Be("300");
            Attr(output, "data-toolbar").Should().Be("true");
            Attr(output, "data-download").Should().Be("/files/annual-report.pdf");
            Attr(output, "style").Should().Be("height:70vh");
            Attr(output, "role").Should().Be("region");
            output.Content.GetContent().Should().Contain("<noscript><img class=\"freepdf-page\" src=\"/pdf/annual%20report/page/2\" alt=\"Page 3\" /></noscript>");
        }

        [Fact]
        public void DefaultsToFitWidthAndAllPages_UnderTheConfiguredPrefix()
        {
            var helper = Helper(options: new FreePdfOptions { EndpointPrefix = "/docs/", MaxDpi = 200 });
            helper.DocId = "a";
            var output = Run(helper);

            Attr(output, "data-src").Should().Be("/docs/a");
            Attr(output, "data-zoom").Should().Be("fit-width");
            Attr(output, "data-mode").Should().Be("continuous");
            Attr(output, "data-max-dpi").Should().Be("200");
            output.Attributes.ContainsName("data-format").Should().BeFalse();
            output.Attributes.ContainsName("data-download").Should().BeFalse();
            output.PreElement.GetContent().Should().Contain("href=\"/docs/_viewer/viewer.css?v=").And.Contain("src=\"/docs/_viewer/viewer.js?v=");
        }

        [Fact]
        public void ScriptAndStylesheet_AreAddedOncePerRequest()
        {
            var view = new ViewContext { HttpContext = new DefaultHttpContext() };
            var first = Helper(view);
            first.DocId = "a";
            var second = Helper(view);
            second.DocId = "b";

            Run(first).PreElement.GetContent().Should().Contain("viewer.js");
            Run(second).PreElement.GetContent().Should().BeEmpty("the second viewer on the page reuses them");

            var next = Helper(new ViewContext { HttpContext = new DefaultHttpContext() });
            next.DocId = "a";
            Run(next).PreElement.GetContent().Should().Contain("viewer.js", "a new request gets them again");
        }

        [Fact]
        public void IncludeAssetsFalse_LeavesThemToYourLayout()
        {
            var helper = Helper();
            helper.DocId = "a";
            helper.IncludeAssets = false;
            Run(helper).PreElement.GetContent().Should().BeEmpty();
        }

        [Theory]
        [InlineData("", "fit-width", "continuous")]
        [InlineData("a", "huge", "continuous")]
        [InlineData("a", "-1", "continuous")]
        [InlineData("a", "fit-width", "sideways")]
        public void BadAttributes_Throw(string docId, string zoom, string mode)
        {
            var helper = Helper();
            helper.DocId = docId;
            helper.Zoom = zoom;
            helper.Mode = mode;
            Action act = () => Run(helper);
            act.Should().Throw<InvalidOperationException>().WithMessage("*pdf-viewer*");
        }

        [Fact]
        public void AttributeValues_AreEncoded()
        {
            var helper = Helper();
            helper.DocId = "\"><script>alert(1)</script>";
            var output = Run(helper);
            output.Content.GetContent().Should().NotContain("<script>");
            Attr(output, "data-src").Should().Be("/pdf/%22%3E%3Cscript%3Ealert%281%29%3C%2Fscript%3E");
        }
    }
}
