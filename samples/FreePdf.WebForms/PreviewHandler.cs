using System.IO;
using System.Web;

namespace FreePdf.WebForms
{
    /// <summary>Preview.ashx: generates the invoice and returns page 1 as a PNG drawn by FreePdf's renderer.</summary>
    public class PreviewHandler : IHttpHandler
    {
        public bool IsReusable => true;

        public void ProcessRequest(HttpContext context)
        {
            var query = context.Request.QueryString;
            byte[] pdf = InvoiceFactory.Create(query["customer"] ?? "",
                InvoiceFactory.ParseOr(query["hours"] ?? "", 12), InvoiceFactory.ParseOr(query["rate"] ?? "", 85));

            byte[] png = PdfConverter.PageToImage(new MemoryStream(pdf), 0, new RenderOptions { Dpi = 96 });
            context.Response.ContentType = "image/png";
            context.Response.BinaryWrite(png);
        }
    }
}
