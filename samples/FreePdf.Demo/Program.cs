using FreePdf.Blazor;
using FreePdf.Demo;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
// Singleton, so SampleAssets (also a singleton) can use it; in WebAssembly there is only one scope anyway.
builder.Services.AddSingleton(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton<SampleAssets>();
builder.Services.AddFreePdfBlazor(); // for <PdfViewer> on the "Open a PDF" page

await builder.Build().RunAsync();
