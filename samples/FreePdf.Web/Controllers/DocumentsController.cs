using Microsoft.AspNetCore.Mvc;

namespace FreePdf.Web.Controllers;

/// <summary>An MVC controller whose view shows a document with &lt;pdf-viewer&gt;.</summary>
public sealed class DocumentsController : Controller
{
    private readonly SampleDocuments _documents;

    public DocumentsController(SampleDocuments documents) => _documents = documents;

    [HttpGet("/documents/{id}")]
    public IActionResult Show(string id) => _documents.Get(id) == null ? NotFound() : View("Show", id);
}
