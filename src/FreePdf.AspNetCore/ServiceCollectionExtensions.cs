using System;
using FreePdf.Engine;
using FreePdf.Pdfium;
using FreePdf.Skia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FreePdf.AspNetCore
{
    /// <summary>DI registration.</summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Registers <see cref="IPdfEngine"/> (PDFium), <see cref="IPdfRenderer"/> and <see cref="SkiaPdfRenderer"/> (SkiaSharp)
        /// and <see cref="FreePdfOptions"/>. Existing registrations are kept, so you can replace any of them.
        /// </summary>
        public static IServiceCollection AddFreePdf(this IServiceCollection services, Action<FreePdfOptions>? configure = null)
        {
            if (services is null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddOptions<FreePdfOptions>();
            if (configure != null)
            {
                services.Configure(configure);
            }

            services.TryAddSingleton<IPdfEngine>(PdfiumEngine.Shared);
            services.TryAddSingleton<SkiaPdfRenderer>();
            services.TryAddSingleton<IPdfRenderer>(sp => sp.GetRequiredService<SkiaPdfRenderer>());
            return services;
        }

        /// <summary>Registers a source provider that serves "{id}.pdf" from <paramref name="rootFolder"/>.</summary>
        public static IServiceCollection AddFreePdfFileSource(this IServiceCollection services, string rootFolder)
        {
            services.AddSingleton<IPdfSourceProvider>(new FileSystemPdfSourceProvider(rootFolder));
            return services;
        }
    }
}
