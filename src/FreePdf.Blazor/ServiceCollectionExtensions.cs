using System;
using FreePdf.Engine;
using FreePdf.Pdfium;
using FreePdf.Skia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FreePdf.Blazor
{
    /// <summary>DI registration for the Blazor components.</summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>Registers the services <see cref="PdfViewer"/> needs, keeping any already registered.</summary>
        public static IServiceCollection AddFreePdfBlazor(this IServiceCollection services)
        {
            if (services is null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.TryAddSingleton<IPdfEngine>(PdfiumEngine.Shared);
            services.TryAddSingleton<SkiaPdfRenderer>();
            services.TryAddSingleton<IPdfRenderer>(sp => sp.GetRequiredService<SkiaPdfRenderer>());
            return services;
        }
    }
}
