using System;
using System.Web;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace FreePdf.WebForms
{
    /// <summary>Code-behind for Default.aspx.</summary>
    public class DefaultPage : Page
    {
        // Assigned by ASP.NET from the controls in Default.aspx (there is no designer file in this sample).
        protected TextBox Customer = null!;
        protected TextBox Hours = null!;
        protected TextBox Rate = null!;
        protected Image PreviewImage = null!;

        protected void Download_Click(object sender, EventArgs e)
        {
            byte[] pdf = InvoiceFactory.Create(Customer.Text, InvoiceFactory.ParseOr(Hours.Text, 12), InvoiceFactory.ParseOr(Rate.Text, 85));
            Response.Clear();
            Response.ContentType = "application/pdf";
            Response.AddHeader("Content-Disposition", "attachment; filename=invoice.pdf");
            Response.BinaryWrite(pdf);
            Response.End();
        }

        protected void Preview_Click(object sender, EventArgs e)
        {
            PreviewImage.ImageUrl = "Preview.ashx?customer=" + HttpUtility.UrlEncode(Customer.Text)
                + "&hours=" + HttpUtility.UrlEncode(Hours.Text) + "&rate=" + HttpUtility.UrlEncode(Rate.Text);
            PreviewImage.Visible = true;
        }
    }
}
