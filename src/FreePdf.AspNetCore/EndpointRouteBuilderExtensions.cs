using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using FreePdf.Engine;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FreePdf.AspNetCore
{
    /// <summary>Maps the FreePdf HTTP endpoints.</summary>
    public static class EndpointRouteBuilderExtensions
    {
        /// <summary>
        /// Maps, under <see cref="FreePdfOptions.EndpointPrefix"/>:
        /// <list type="bullet">
        /// <item><c>GET {prefix}/{id}/info</c>: JSON with page count, page sizes and metadata.</item>
        /// <item><c>GET {prefix}/{id}/page/{page}?dpi=144&amp;format=png|jpeg|webp</c>: one page as an image (page is 0-based).</item>
        /// <item><c>GET {prefix}/_viewer/viewer.js</c> and <c>viewer.css</c>: the script and styles of the <c>&lt;pdf-viewer&gt;</c> tag helper.</item>
        /// </list>
        /// PDFs are found through the registered <see cref="IPdfSourceProvider"/>.
        /// </summary>
        public static RouteGroupBuilder MapFreePdf(this IEndpointRouteBuilder endpoints)
        {
            if (endpoints is null)
            {
                throw new ArgumentNullException(nameof(endpoints));
            }

            var options = endpoints.ServiceProvider.GetRequiredService<IOptions<FreePdfOptions>>().Value;
            var group = endpoints.MapGroup(options.EndpointPrefix);

            group.MapGet("/_viewer/{file}", (string file, HttpContext http) =>
            {
                var asset = ViewerAssets.Get(file);
                if (asset is null)
                {
                    return Results.NotFound();
                }

                var (content, contentType) = asset.Value;

                // The tag helper links to ?v={package version}, so a new version is a new URL.
                http.Response.Headers.CacheControl = http.Request.Query.ContainsKey("v") ? "public, max-age=31536000, immutable" : "public, max-age=3600";
                return Results.Bytes(content, contentType);
            });

            group.MapGet("/{id}/info", async (string id, HttpContext http) =>
            {
                var (document, error) = await OpenAsync(http, id).ConfigureAwait(false);
                if (error != null)
                {
                    return error;
                }

                using var _ = document;
                if (document is null)
                {
                    return Results.NotFound();
                }

                var pages = new object[document.PageCount];
                for (var i = 0; i < pages.Length; i++)
                {
                    var size = document.GetPage(i).Size;
                    pages[i] = new { index = i, width = size.Width, height = size.Height };
                }

                var m = document.Metadata;
                return Results.Ok(new
                {
                    pageCount = document.PageCount,
                    pages,
                    metadata = new { m.Title, m.Author, m.Subject, m.Keywords, m.Creator, m.Producer },
                });
            });

            group.MapGet("/{id}/page/{page:int}", async (string id, int page, HttpContext http) =>
            {
                var opts = http.RequestServices.GetRequiredService<IOptions<FreePdfOptions>>().Value;
                if (!TryReadRenderOptions(http.Request.Query, opts, out var renderOptions, out var problem))
                {
                    return Results.BadRequest(new { error = problem });
                }

                var (document, error) = await OpenAsync(http, id).ConfigureAwait(false);
                if (error != null)
                {
                    return error;
                }

                using var _ = document;
                if (document is null || page < 0 || page >= document.PageCount)
                {
                    return Results.NotFound();
                }

                var renderer = http.RequestServices.GetRequiredService<IPdfRenderer>();
                using var buffer = new MemoryStream();
                await renderer.RenderPageAsync(document.GetPage(page), buffer, renderOptions, http.RequestAborted).ConfigureAwait(false);

                if (!string.IsNullOrEmpty(opts.CacheControl))
                {
                    http.Response.Headers.CacheControl = opts.CacheControl;
                }

                return Results.File(buffer.ToArray(), Skia.SkiaPdfRenderer.GetContentType(renderOptions.Format));
            });

            return group;
        }

        internal static bool TryReadRenderOptions(IQueryCollection query, FreePdfOptions opts, out RenderOptions options, out string? problem)
        {
            options = new RenderOptions { Dpi = opts.DefaultDpi };
            problem = null;

            if (query.TryGetValue("dpi", out var dpiText))
            {
                if (!double.TryParse(dpiText.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var dpi) || dpi < 1 || dpi > opts.MaxDpi)
                {
                    problem = $"dpi must be a number between 1 and {opts.MaxDpi.ToString(CultureInfo.InvariantCulture)}.";
                    return false;
                }

                options.Dpi = dpi;
            }

            if (query.TryGetValue("format", out var formatText))
            {
                switch (formatText.ToString().ToLowerInvariant())
                {
                    case "png": options.Format = ImageFormat.Png; break;
                    case "jpg":
                    case "jpeg": options.Format = ImageFormat.Jpeg; break;
                    case "webp": options.Format = ImageFormat.Webp; break;
                    default:
                        problem = "format must be png, jpeg or webp.";
                        return false;
                }
            }

            return true;
        }

        /// <summary>Opens the document; an unreadable PDF becomes a 422 result instead of an exception.</summary>
        private static async Task<(PdfDocument? Document, IResult? Error)> OpenAsync(HttpContext http, string id)
        {
            var provider = http.RequestServices.GetService<IPdfSourceProvider>()
                ?? throw new InvalidOperationException("No IPdfSourceProvider is registered. Call AddFreePdfFileSource or register your own.");
            var stream = await provider.OpenAsync(id, http.RequestAborted).ConfigureAwait(false);
            if (stream is null)
            {
                return (null, null);
            }

            await using (stream.ConfigureAwait(false))
            {
                var engine = http.RequestServices.GetRequiredService<IPdfEngine>();
                try
                {
                    return (await PdfDocument.LoadAsync(stream, engine, cancellationToken: http.RequestAborted).ConfigureAwait(false), null);
                }
                catch (PdfFormatException ex)
                {
                    return (null, Results.Problem(ex.Message, statusCode: StatusCodes.Status422UnprocessableEntity, title: "Unreadable PDF"));
                }
            }
        }
    }
}
