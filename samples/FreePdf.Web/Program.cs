using FreePdf.AspNetCore;
using FreePdf.Web;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages();
builder.Services.AddControllersWithViews();

// The viewer's page images and info come from these endpoints; documents come from an IPdfSourceProvider.
// AddFreePdfFileSource(folder) serves a folder of PDFs; this sample generates its documents in memory instead.
builder.Services.AddFreePdf(o => o.MaxDpi = 300);
builder.Services.AddSingleton<SampleDocuments>();
builder.Services.AddSingleton<IPdfSourceProvider>(s => s.GetRequiredService<SampleDocuments>());

var app = builder.Build();
app.UseStaticFiles();
app.UseRouting();
app.MapFreePdf();   // GET /pdf/{id}/info, /pdf/{id}/page/{n}, and the viewer's script and styles
app.MapRazorPages();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

// The original files, for the viewer's Download button.
app.MapGet("/files/{id}.pdf", (string id, SampleDocuments documents) =>
    documents.Get(id) is byte[] pdf ? Results.File(pdf, "application/pdf", id + ".pdf") : Results.NotFound());

app.Run();
