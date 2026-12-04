<%@ Page Language="C#" AutoEventWireup="true" Inherits="FreePdf.WebForms.DefaultPage" %>
<!DOCTYPE html>
<html>
<head runat="server">
    <title>FreePdf on ASP.NET Web Forms</title>
    <style>
        body { font-family: Segoe UI, Arial, sans-serif; margin: 2rem; color: #222; }
        label { display: block; margin-top: .75rem; }
        .preview { margin-top: 1.5rem; border: 1px solid #ccc; max-width: 600px; }
    </style>
</head>
<body>
    <form id="form1" runat="server">
        <h1>FreePdf on ASP.NET Web Forms (.NET Framework 4.8)</h1>
        <label>Customer <asp:TextBox ID="Customer" runat="server" Text="Globex Corporation" /></label>
        <label>Hours <asp:TextBox ID="Hours" runat="server" Text="12" /></label>
        <label>Rate (GBP) <asp:TextBox ID="Rate" runat="server" Text="85" /></label>
        <p>
            <asp:Button ID="Preview" runat="server" Text="Preview" OnClick="Preview_Click" />
            <asp:Button ID="Download" runat="server" Text="Download PDF" OnClick="Download_Click" />
        </p>
        <asp:Image ID="PreviewImage" runat="server" CssClass="preview" Visible="false" AlternateText="Page 1 of the invoice, drawn by FreePdf" />
    </form>
</body>
</html>
