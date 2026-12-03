using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FreePdf.AspNetCore;
using FreePdf.Tests;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;
using Xunit;

namespace FreePdf.AspNetCore.Tests
{
    public class TagHelperAndSourceTests
    {
        [Fact]
        public void PdfPageTagHelper_RendersImg()
        {
            var output = Run(new PdfPageTagHelper(Options.Create(new FreePdfOptions())) { DocId = "my report", Page = 2, Dpi = 144, Format = ImageFormat.Webp });

            output.TagName.Should().Be("img");
            output.Attributes["src"].Value.Should().Be("/pdf/my%20report/page/2?dpi=144&format=webp");
            output.Attributes["alt"].Value.Should().Be("Page 3");
            output.Attributes["loading"].Value.Should().Be("lazy");
            output.Attributes["class"].Value.ToString().Should().Contain("freepdf-page");
        }

        [Fact]
        public void PdfPageTagHelper_UsesConfiguredPrefix_AndKeepsClasses()
        {
            var output = Run(
                new PdfPageTagHelper(Options.Create(new FreePdfOptions { EndpointPrefix = "/docs/" })) { DocId = "a" },
                new TagHelperAttribute("class", "shadow"));

            output.Attributes["src"].Value.Should().Be("/docs/a/page/0");
            output.Attributes["class"].Value.Should().Be("shadow freepdf-page");
        }

        [Fact]
        public void PdfPageTagHelper_WithoutDocId_Throws()
        {
            Action act = () => Run(new PdfPageTagHelper(Options.Create(new FreePdfOptions())));
            act.Should().Throw<InvalidOperationException>();
        }

        [Fact]
        public async Task FileSystemSource_ServesPdfs_AndBlocksTraversal()
        {
            var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "freepdf-" + Guid.NewGuid().ToString("N")));
            try
            {
                File.WriteAllBytes(Path.Combine(root.FullName, "report.pdf"), TestPdf.HelloWorld());
                File.WriteAllBytes(Path.Combine(root.Parent!.FullName, "secret-" + root.Name + ".pdf"), TestPdf.HelloWorld());
                var source = new FileSystemPdfSourceProvider(root.FullName);

                using (var ok = await source.OpenAsync("report", CancellationToken.None))
                {
                    ok.Should().NotBeNull();
                }

                (await source.OpenAsync("missing", CancellationToken.None)).Should().BeNull();
                (await source.OpenAsync("../secret-" + root.Name, CancellationToken.None)).Should().BeNull();
                (await source.OpenAsync("..", CancellationToken.None)).Should().BeNull();
                (await source.OpenAsync("", CancellationToken.None)).Should().BeNull();
            }
            finally
            {
                File.Delete(Path.Combine(root.Parent!.FullName, "secret-" + root.Name + ".pdf"));
                root.Delete(recursive: true);
            }
        }

        private static TagHelperOutput Run(TagHelper helper, params TagHelperAttribute[] attributes)
        {
            var attrs = new TagHelperAttributeList(attributes);
            var context = new TagHelperContext("pdf-page", attrs, new Dictionary<object, object>(), "id");
            var output = new TagHelperOutput("pdf-page", attrs, (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
            helper.Process(context, output);
            return output;
        }
    }
}
