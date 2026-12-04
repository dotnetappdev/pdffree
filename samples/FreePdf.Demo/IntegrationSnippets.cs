using System.Text.RegularExpressions;

namespace FreePdf.Demo;

/// <summary>One file of an integration example: its name, its language (for the label) and its text.</summary>
public sealed record SnippetFile(string Name, string Language, string Code, string? Note = null);

/// <summary>One tab of the Source code panel.</summary>
public sealed record SnippetTab(string Title, string Intro, IReadOnlyList<SnippetFile> Files);

/// <summary>
/// Builds the "how do I use this in my app" examples for a sample: a console app, ASP.NET Core, Razor Pages and MVC,
/// Blazor, ASP.NET Web Forms and plain HTML with JavaScript. The sample's class, options type and the images its
/// options need are read from the sample's own source, so every page gets examples that compile against its code.
/// </summary>
public static partial class IntegrationSnippets
{
    private static readonly Dictionary<string, string> ImageFiles = new()
    {
        ["Logo"] = "logo.png",
        ["Photo"] = "photo.jpg",
    };

    /// <summary>All tabs for the sample in <paramref name="sourceFile"/>, served as <paramref name="fileName"/>.</summary>
    public static IReadOnlyList<SnippetTab> For(string sourceFile, string fileName, string? member = null)
    {
        var sample = Describe(sourceFile, fileName);
        return new[]
        {
            new SnippetTab("C# document",
                "The code that built this PDF, exactly as this page runs it. It only uses the FreePdf package, so the same code works in every kind of app on the other tabs.",
                new[] { new SnippetFile($"{sourceFile} · {member ?? "Build"}()", "C#", SampleCode.For(sourceFile, member)) }),
            Console(sample),
            AspNetCore(sample),
            RazorPages(sample),
            Blazor(sample),
            WebForms(sample),
            Html(sample),
        };
    }

    /// <summary>What the examples need to know about a sample.</summary>
    internal sealed record Sample(string ClassName, string OptionsType, string Slug, string FileName, IReadOnlyList<string> Images, string SourceFile)
    {
        public string Route => "/documents/" + Slug;

        /// <summary>A PascalCase name for page and handler classes, e.g. "AnnualReport".</summary>
        /// <summary>A heading, e.g. "Annual report".</summary>
        public string Heading => char.ToUpperInvariant(Slug[0]) + Slug[1..].Replace('-', ' ');

        public string Pascal => string.Concat(Slug.Split('-', StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
    }

    internal static Sample Describe(string sourceFile, string fileName)
    {
        var source = SampleAssets.Source(sourceFile);
        var className = Path.GetFileNameWithoutExtension(sourceFile);
        var optionsType = BuildMethod().Match(source) is { Success: true } m ? m.Groups[1].Value : "object";

        // The options class lives in the sample file, or in a file of its own (ScenarioOptions.cs).
        var optionsSource = source.Contains($"class {optionsType}", StringComparison.Ordinal) ? source : SampleAssets.Source(optionsType + ".cs");
        var images = RequiredImage().Matches(optionsSource).Select(x => x.Groups[1].Value).Where(ImageFiles.ContainsKey).ToList();

        return new Sample(className, optionsType, Path.GetFileNameWithoutExtension(fileName), fileName, images, sourceFile);
    }

    [GeneratedRegex(@"public static byte\[\] Build\((\w+) \w+\)")]
    private static partial Regex BuildMethod();

    // Image properties that must be set: byte[] (not byte[]?) with an empty default.
    [GeneratedRegex(@"public byte\[\] (\w+) \{ get; set; \} = Array\.Empty<byte>\(\);")]
    private static partial Regex RequiredImage();

    /// <summary>Lines that create the options, indented by <paramref name="indent"/>; images are read with <paramref name="read"/>.</summary>
    private static string Options(Sample s, string indent, Func<string, string> read)
    {
        if (s.Images.Count == 0)
        {
            return $"{indent}var options = new {s.OptionsType}(); // the settings shown on the left of this page";
        }

        var lines = new List<string> { $"{indent}var options = new {s.OptionsType} // the settings shown on the left of this page", indent + "{" };
        lines.AddRange(s.Images.Select(p => $"{indent}    {p} = {read(ImageFiles[p])},"));
        lines.Add(indent + "};");
        return string.Join("\n", lines);
    }

    private static SnippetTab Console(Sample s) => new("Console",
        "Any .NET app: a console app, a worker service, WinForms or WPF. Add the package, copy the sample file in and save the bytes.",
        new[]
        {
            new SnippetFile("Terminal", "Shell", "dotnet new console -n PdfApp\ncd PdfApp\ndotnet add package FreePdf"),
            new SnippetFile("Program.cs", "C#", $$"""
                using FreePdf.Demo.Samples; // {{s.SourceFile}} from the "C# document" tab

                {{Options(s, "", f => $"File.ReadAllBytes(\"{f}\")")}}

                byte[] pdf = {{s.ClassName}}.Build(options);
                File.WriteAllBytes("{{s.FileName}}", pdf);
                Console.WriteLine($"Wrote {{s.FileName}} ({pdf.Length:N0} bytes)");
                """),
        });

    private static SnippetTab AspNetCore(Sample s) => new("ASP.NET Core",
        "Return the PDF from a minimal API endpoint or an MVC controller. The browser shows it inline, or saves it when a file name is given.",
        new[]
        {
            new SnippetFile("Terminal", "Shell", "dotnet new web -n PdfSite\ncd PdfSite\ndotnet add package FreePdf"),
            new SnippetFile("Program.cs", "C#", $$"""
                using FreePdf.Demo.Samples; // {{s.SourceFile}} from the "C# document" tab

                var builder = WebApplication.CreateBuilder(args);
                var app = builder.Build();

                // GET {{s.Route}} shows the PDF in the browser; GET {{s.Route}}?download=true saves it.
                app.MapGet("{{s.Route}}", (bool? download{{(s.Images.Count > 0 ? ", IWebHostEnvironment env" : "")}}) =>
                {
                {{Options(s, "    ", f => $"File.ReadAllBytes(Path.Combine(env.WebRootPath, \"img\", \"{f}\"))")}}

                    byte[] pdf = {{s.ClassName}}.Build(options);
                    return download == true
                        ? Results.File(pdf, "application/pdf", "{{s.FileName}}")
                        : Results.File(pdf, "application/pdf");
                });

                app.Run();
                """, s.Images.Count > 0 ? "WebRootPath is the wwwroot folder: put the images in wwwroot/img." : null),
            new SnippetFile($"Controllers/DocumentsController.cs", "C#", $$"""
                using FreePdf.Demo.Samples;
                using Microsoft.AspNetCore.Mvc;

                // The same with MVC: needs builder.Services.AddControllers() and app.MapControllers() in Program.cs.
                public class DocumentsController{{(s.Images.Count > 0 ? "(IWebHostEnvironment env)" : "")}} : Controller
                {
                    [HttpGet("/documents/{{s.Slug}}.pdf")]
                    public IActionResult {{s.Pascal}}()
                    {
                {{Options(s, "        ", f => $"System.IO.File.ReadAllBytes(Path.Combine(env.WebRootPath, \"img\", \"{f}\"))")}}

                        return File({{s.ClassName}}.Build(options), "application/pdf", "{{s.FileName}}");
                    }
                }
                """),
        });

    private static SnippetTab RazorPages(Sample s) => new("Razor Pages / MVC",
        "A Razor page that shows the PDF from the endpoint on the ASP.NET Core tab, with a download link. The FreePdf.AspNetCore package adds a <pdf-page> tag helper that draws pages as images, for a preview without a PDF plug-in.",
        new[]
        {
            new SnippetFile("Terminal", "Shell", "dotnet new webapp -n PdfSite\ncd PdfSite\ndotnet add package FreePdf\ndotnet add package FreePdf.AspNetCore"),
            new SnippetFile($"Pages/{s.Pascal}.cshtml", "Razor", $$"""
                @page
                @addTagHelper *, FreePdf.AspNetCore
                @{
                    ViewData["Title"] = "{{s.Heading}}";
                }

                <h1>@ViewData["Title"]</h1>

                <p>
                    <a class="btn btn-primary" href="{{s.Route}}?download=true">Download PDF</a>
                    <a class="btn btn-outline-secondary" href="{{s.Route}}" target="_blank">Open in a new tab</a>
                </p>

                @* The PDF itself, shown by the browser's PDF viewer. *@
                <iframe src="{{s.Route}}" title="{{s.FileName}}" style="width: 100%; height: 80vh; border: 1px solid #ddd"></iframe>

                @* Or page 1 as an image drawn by FreePdf: works on phones and with no PDF viewer. *@
                <pdf-page doc-id="{{s.Slug}}" page="0" dpi="96" />
                """, "Use the same markup in an MVC view (Views/Documents/Index.cshtml) without the @page line."),
            new SnippetFile("Program.cs", "C#", $$"""
                using FreePdf.AspNetCore;
                using FreePdf.Demo.Samples;

                var builder = WebApplication.CreateBuilder(args);
                builder.Services.AddRazorPages();
                builder.Services.AddFreePdf();                                         // the renderer for <pdf-page>
                builder.Services.AddSingleton<IPdfSourceProvider, SamplePdfSource>(); // where <pdf-page> finds PDFs

                var app = builder.Build();
                app.UseStaticFiles();
                app.MapRazorPages();
                app.MapFreePdf(); // GET /pdf/{id}/page/{page}: the images <pdf-page> points at

                // The PDF for the iframe and the download link.
                app.MapGet("{{s.Route}}", (bool? download, IWebHostEnvironment env) =>
                {
                    byte[] pdf = SamplePdfSource.Build(env);
                    return download == true ? Results.File(pdf, "application/pdf", "{{s.FileName}}") : Results.File(pdf, "application/pdf");
                });

                app.Run();

                // Finds a PDF by the id in <pdf-page doc-id="...">. Check here that the user may see it.
                sealed class SamplePdfSource(IWebHostEnvironment env) : IPdfSourceProvider
                {
                    public Task<Stream?> OpenAsync(string id, CancellationToken cancellationToken) =>
                        Task.FromResult<Stream?>(id == "{{s.Slug}}" ? new MemoryStream(Build(env)) : null);

                    public static byte[] Build(IWebHostEnvironment env)
                    {
                {{Options(s, "        ", f => $"File.ReadAllBytes(Path.Combine(env.WebRootPath, \"img\", \"{f}\"))")}}

                        return {{s.ClassName}}.Build(options);
                    }
                }
                """),
        });

    private static SnippetTab Blazor(Sample s) => new("Blazor",
        "A Blazor page that builds the PDF, previews it with the <PdfViewer> component from FreePdf.Blazor and downloads it. PdfViewer runs on the server: use Interactive Server (shown) or Blazor Server.",
        new[]
        {
            new SnippetFile("Terminal", "Shell", "dotnet new blazor -n PdfApp --interactivity Server\ncd PdfApp\ndotnet add package FreePdf\ndotnet add package FreePdf.Blazor"),
            new SnippetFile($"Components/Pages/{s.Pascal}.razor", "Razor", $$"""
                @page "/{{s.Slug}}"
                @rendermode InteractiveServer
                @using FreePdf.Blazor
                @using FreePdf.Demo.Samples
                @inject IJSRuntime JS{{(s.Images.Count > 0 ? "\n@inject IWebHostEnvironment Env" : "")}}

                <h1>{{s.Heading}}</h1>

                <button class="btn btn-primary" @onclick="Generate">Update preview</button>
                <button class="btn btn-outline-secondary" @onclick="DownloadAsync" disabled="@(_pdf is null)">Download PDF</button>

                <PdfViewer Data="_pdf" @bind-PageIndex="_page" Zoom="1" />

                @code {
                    private {{s.OptionsType}} _options = new();
                    private byte[]? _pdf;
                    private int _page;

                    protected override void OnInitialized()
                    {
                {{string.Concat(s.Images.Select(p => $"        _options.{p} = File.ReadAllBytes(Path.Combine(Env.WebRootPath, \"img\", \"{ImageFiles[p]}\"));\n"))}}        Generate();
                    }

                    // Bind inputs to _options and call this again to rebuild the PDF.
                    private void Generate() => _pdf = {{s.ClassName}}.Build(_options);

                    private async Task DownloadAsync() => await JS.InvokeVoidAsync("downloadPdf", "{{s.FileName}}", _pdf);
                }
                """),
            new SnippetFile("Program.cs", "C#", """
                using FreePdf.Blazor;

                // Add after WebApplication.CreateBuilder(args):
                builder.Services.AddFreePdfBlazor();
                """),
            new SnippetFile("Components/App.razor", "HTML", """
                <!-- In <head>: the viewer's styles. -->
                <link rel="stylesheet" href="_content/FreePdf.Blazor/freepdf.css" />

                <!-- Before </body>, after the Blazor script: saves bytes from .NET as a file. -->
                <script>
                    window.downloadPdf = (fileName, bytes) => {
                        const url = URL.createObjectURL(new Blob([bytes], { type: "application/pdf" }));
                        const link = Object.assign(document.createElement("a"), { href: url, download: fileName });
                        link.click();
                        setTimeout(() => URL.revokeObjectURL(url), 10000);
                    };
                </script>
                """),
        });

    private static SnippetTab WebForms(Sample s) => new("Web Forms",
        "ASP.NET Web Forms on .NET Framework 4.6.2 to 4.8.1 uses the FreePdf package directly. A button sends the PDF to the browser, and an .ashx handler serves page 1 as an image for a preview.",
        new[]
        {
            new SnippetFile("Package Manager Console", "Shell", "Install-Package FreePdf"),
            new SnippetFile($"{s.Pascal}.aspx", "ASPX", $$"""
                <%@ Page Language="C#" AutoEventWireup="true" CodeBehind="{{s.Pascal}}.aspx.cs" Inherits="MySite.{{s.Pascal}}Page" %>
                <!DOCTYPE html>
                <html>
                <head runat="server">
                    <title>{{s.Heading}}</title>
                </head>
                <body>
                    <form id="form1" runat="server">
                        <h1>{{s.Heading}}</h1>
                        <asp:Button ID="Download" runat="server" Text="Download PDF" OnClick="Download_Click" />
                        <asp:Button ID="Open" runat="server" Text="Open in the browser" OnClick="Open_Click" />
                        <p>
                            <asp:Image ID="Preview" runat="server" ImageUrl="~/{{s.Pascal}}Preview.ashx"
                                AlternateText="Page 1, drawn by FreePdf" Style="max-width: 600px; border: 1px solid #ccc" />
                        </p>
                    </form>
                </body>
                </html>
                """),
            new SnippetFile($"{s.Pascal}.aspx.cs", "C#", $$"""
                using System;
                using System.Web;
                using System.Web.UI;
                using FreePdf.Demo.Samples; // {{s.SourceFile}} from the "C# document" tab

                namespace MySite
                {
                    public partial class {{s.Pascal}}Page : Page
                    {
                        protected void Download_Click(object sender, EventArgs e) => Send("attachment");

                        protected void Open_Click(object sender, EventArgs e) => Send("inline");

                        private void Send(string disposition)
                        {
                            byte[] pdf = {{s.Pascal}}Pdf.Build(Server);
                            Response.Clear();
                            Response.ContentType = "application/pdf";
                            Response.AddHeader("Content-Disposition", disposition + "; filename={{s.FileName}}");
                            Response.BinaryWrite(pdf);
                            Context.ApplicationInstance.CompleteRequest();
                        }
                    }

                    // Builds the document for the page and the preview handler.
                    public static class {{s.Pascal}}Pdf
                    {
                        public static byte[] Build(HttpServerUtility server)
                        {
                {{Options(s, "            ", f => $"System.IO.File.ReadAllBytes(server.MapPath(\"~/img/{f}\"))")}}

                            return {{s.ClassName}}.Build(options);
                        }
                    }
                }
                """),
            new SnippetFile($"{s.Pascal}Preview.ashx", "ASPX", $$"""
                <%@ WebHandler Language="C#" Class="MySite.{{s.Pascal}}Preview" %>

                using System.IO;
                using System.Web;
                using FreePdf;

                namespace MySite
                {
                    // Page 1 as a PNG, drawn by FreePdf's own renderer: no PDF plug-in needed.
                    public class {{s.Pascal}}Preview : IHttpHandler
                    {
                        public bool IsReusable => true;

                        public void ProcessRequest(HttpContext context)
                        {
                            byte[] pdf = {{s.Pascal}}Pdf.Build(context.Server);
                            byte[] png = PdfConverter.PageToImage(new MemoryStream(pdf), 0, new RenderOptions { Dpi = 96 });
                            context.Response.ContentType = "image/png";
                            context.Response.BinaryWrite(png);
                        }
                    }
                }
                """),
            new SnippetFile("MySite.csproj", "XML", """
                <!-- The samples use modern C# (file-scoped namespaces, records, target-typed new).
                     .NET Framework compiles them with a newer language version and implicit usings: -->
                <PropertyGroup>
                  <LangVersion>latest</LangVersion>
                  <ImplicitUsings>enable</ImplicitUsings>
                  <Nullable>enable</Nullable>
                </PropertyGroup>
                """, "Records also need this one-line file on .NET Framework: namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }"),
        });

    private static SnippetTab Html(Sample s) => new("HTML / JavaScript",
        "Any web page, whatever builds it: fetch the PDF from the endpoint on the ASP.NET Core tab, show it, and save it.",
        new[]
        {
            new SnippetFile("index.html", "HTML", $$"""
                <!DOCTYPE html>
                <html lang="en">
                <head>
                    <meta charset="utf-8" />
                    <title>{{s.Heading}}</title>
                    <style>
                        #viewer { width: 100%; height: 80vh; border: 1px solid #ddd; }
                    </style>
                </head>
                <body>
                    <button id="show">Show the PDF</button>
                    <button id="save">Download PDF</button>
                    <a href="{{s.Route}}?download=true">or a plain link</a>
                    <p id="status"></p>
                    <iframe id="viewer" title="{{s.FileName}}"></iframe>

                    <script>
                        const endpoint = "{{s.Route}}";

                        async function getPdf() {
                            document.getElementById("status").textContent = "Generating…";
                            const response = await fetch(endpoint);
                            if (!response.ok) {
                                throw new Error(`The server answered ${response.status}`);
                            }
                            document.getElementById("status").textContent = "";
                            return await response.blob();
                        }

                        document.getElementById("show").addEventListener("click", async () => {
                            const pdf = await getPdf();
                            document.getElementById("viewer").src = URL.createObjectURL(pdf);
                        });

                        document.getElementById("save").addEventListener("click", async () => {
                            const url = URL.createObjectURL(await getPdf());
                            const link = Object.assign(document.createElement("a"), { href: url, download: "{{s.FileName}}" });
                            link.click();
                            setTimeout(() => URL.revokeObjectURL(url), 10000);
                        });
                    </script>
                </body>
                </html>
                """),
        });
}
