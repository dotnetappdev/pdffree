using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace FreePdf.Documents
{
    /// <summary>The Factur-X / ZUGFeRD profile: how much of the invoice the embedded XML carries.</summary>
    public enum EInvoiceProfile
    {
        /// <summary>BASIC: the EN 16931 core with line items. Accepted for most B2B exchange.</summary>
        Basic,

        /// <summary>EN 16931 (COMFORT): the full European standard. The usual choice, and the default.</summary>
        EN16931,
    }

    /// <summary>
    /// Writes UN/CEFACT Cross Industry Invoice (CII, D16B) XML, the format inside Factur-X and
    /// ZUGFeRD 2 PDFs.
    /// </summary>
    internal static class CiiWriter
    {
        private const string Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
        private const string Ram = "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
        private const string Udt = "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100";
        private const string Qdt = "urn:un:unece:uncefact:data:standard:QualifiedDataType:100";

        private static readonly Dictionary<string, string> UnitCodes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["h"] = "HUR", ["hr"] = "HUR", ["hrs"] = "HUR", ["hour"] = "HUR", ["hours"] = "HUR", ["std"] = "HUR", ["std."] = "HUR", ["stunden"] = "HUR",
            ["day"] = "DAY", ["days"] = "DAY", ["tag"] = "DAY", ["tage"] = "DAY",
            ["month"] = "MON", ["months"] = "MON", ["monat"] = "MON", ["monate"] = "MON",
            ["week"] = "WEE", ["weeks"] = "WEE", ["year"] = "ANN", ["years"] = "ANN",
            ["min"] = "MIN", ["minute"] = "MIN", ["minutes"] = "MIN",
            ["kg"] = "KGM", ["g"] = "GRM", ["t"] = "TNE", ["m"] = "MTR", ["km"] = "KMT", ["cm"] = "CMT", ["mm"] = "MMT",
            ["m2"] = "MTK", ["m²"] = "MTK", ["m3"] = "MTQ", ["m³"] = "MTQ", ["l"] = "LTR", ["litre"] = "LTR", ["liter"] = "LTR", ["kwh"] = "KWH",
            ["pc"] = "H87", ["pcs"] = "H87", ["piece"] = "H87", ["pieces"] = "H87", ["stk"] = "H87", ["stück"] = "H87",
            ["set"] = "SET", ["sets"] = "SET", ["pauschal"] = "LS", ["lump sum"] = "LS",
        };

        public static string GuidelineId(EInvoiceProfile profile) => profile == EInvoiceProfile.Basic
            ? "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic"
            : "urn:cen.eu:en16931:2017";

        public static string ConformanceLevel(EInvoiceProfile profile) => profile == EInvoiceProfile.Basic ? "BASIC" : "EN 16931";

        public static string UnitCode(LineItemDescriptor item) =>
            item.UnitCodeValue ?? (item.UnitValue != null && UnitCodes.TryGetValue(item.UnitValue.Trim(), out var code) ? code : "C62");

        public static string Write<T>(CommercialDocument<T> doc, EInvoiceProfile profile, string typeCode, DateTime? dueDate, string? referencedInvoice)
            where T : CommercialDocument<T>
        {
            var totals = doc.CalculateTotals();
            Validate(doc, totals, dueDate);
            var money = doc.Money;
            var seller = doc.SellerValue!;
            var buyer = doc.BuyerValue!;
            string Amount(decimal v) => v.ToString("F" + money.Decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            string Number(decimal v) => v.ToString("0.####", CultureInfo.InvariantCulture);
            string Category(decimal rate) => rate > 0 ? "S" : doc.ExemptionReason != null ? "E" : "Z";

            var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, IndentChars = "  " };
            using var ms = new MemoryStream();
            using (var w = XmlWriter.Create(ms, settings))
            {
                w.WriteStartDocument();
                w.WriteStartElement("rsm", "CrossIndustryInvoice", Rsm);
                w.WriteAttributeString("xmlns", "qdt", null, Qdt);
                w.WriteAttributeString("xmlns", "ram", null, Ram);
                w.WriteAttributeString("xmlns", "udt", null, Udt);

                w.WriteStartElement("rsm", "ExchangedDocumentContext", Rsm);
                w.WriteStartElement("ram", "GuidelineSpecifiedDocumentContextParameter", Ram);
                Elem(w, "ID", GuidelineId(profile));
                w.WriteEndElement();
                w.WriteEndElement();

                w.WriteStartElement("rsm", "ExchangedDocument", Rsm);
                Elem(w, "ID", doc.Number);
                Elem(w, "TypeCode", typeCode);
                Date(w, "IssueDateTime", doc.IssueDateValue);
                if (!string.IsNullOrWhiteSpace(doc.NotesValue))
                {
                    w.WriteStartElement("ram", "IncludedNote", Ram);
                    Elem(w, "Content", doc.NotesValue!);
                    w.WriteEndElement();
                }

                w.WriteEndElement();

                w.WriteStartElement("rsm", "SupplyChainTradeTransaction", Rsm);
                for (var i = 0; i < totals.Lines.Count; i++)
                {
                    var line = totals.Lines[i];
                    var item = doc.ItemList[i];
                    w.WriteStartElement("ram", "IncludedSupplyChainTradeLineItem", Ram);
                    w.WriteStartElement("ram", "AssociatedDocumentLineDocument", Ram);
                    Elem(w, "LineID", (i + 1).ToString(CultureInfo.InvariantCulture));
                    w.WriteEndElement();

                    w.WriteStartElement("ram", "SpecifiedTradeProduct", Ram);
                    Elem(w, "Name", line.Description);
                    if (profile == EInvoiceProfile.EN16931 && !string.IsNullOrWhiteSpace(item.DetailValue))
                    {
                        Elem(w, "Description", item.DetailValue!);
                    }

                    w.WriteEndElement();

                    w.WriteStartElement("ram", "SpecifiedLineTradeAgreement", Ram);
                    w.WriteStartElement("ram", "NetPriceProductTradePrice", Ram);
                    Elem(w, "ChargeAmount", Number(line.UnitPrice));
                    w.WriteEndElement();
                    w.WriteEndElement();

                    w.WriteStartElement("ram", "SpecifiedLineTradeDelivery", Ram);
                    w.WriteStartElement("ram", "BilledQuantity", Ram);
                    w.WriteAttributeString("unitCode", UnitCode(item));
                    w.WriteString(Number(line.Quantity));
                    w.WriteEndElement();
                    w.WriteEndElement();

                    w.WriteStartElement("ram", "SpecifiedLineTradeSettlement", Ram);
                    w.WriteStartElement("ram", "ApplicableTradeTax", Ram);
                    Elem(w, "TypeCode", "VAT");
                    Elem(w, "CategoryCode", Category(line.TaxRate));
                    Elem(w, "RateApplicablePercent", Number(line.TaxRate));
                    w.WriteEndElement();
                    var gross = money.Round(line.Quantity * line.UnitPrice);
                    if (gross != line.Net)
                    {
                        AllowanceCharge(w, false, Amount(gross - line.Net), "Discount", null, null);
                    }

                    w.WriteStartElement("ram", "SpecifiedTradeSettlementLineMonetarySummation", Ram);
                    Elem(w, "LineTotalAmount", Amount(line.Net));
                    w.WriteEndElement();
                    w.WriteEndElement();
                    w.WriteEndElement();
                }

                w.WriteStartElement("ram", "ApplicableHeaderTradeAgreement", Ram);
                if (!string.IsNullOrWhiteSpace(doc.ReferenceValue))
                {
                    Elem(w, "BuyerReference", doc.ReferenceValue!);
                }

                Party(w, "SellerTradeParty", seller, true);
                Party(w, "BuyerTradeParty", buyer, false);
                w.WriteEndElement();

                w.WriteStartElement("ram", "ApplicableHeaderTradeDelivery", Ram);
                if (doc.ShipToValue != null && doc.ShipToValue.CountryCode != null)
                {
                    Party(w, "ShipToTradeParty", doc.ShipToValue, false, delivery: true);
                }

                w.WriteStartElement("ram", "ActualDeliverySupplyChainEvent", Ram);
                Date(w, "OccurrenceDateTime", doc.DeliveryDateValue ?? doc.IssueDateValue);
                w.WriteEndElement();
                w.WriteEndElement();

                w.WriteStartElement("ram", "ApplicableHeaderTradeSettlement", Ram);
                Elem(w, "PaymentReference", doc.Number);
                Elem(w, "InvoiceCurrencyCode", money.Currency);
                if (doc.IbanValue != null)
                {
                    w.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans", Ram);
                    Elem(w, "TypeCode", "58"); // SEPA credit transfer
                    w.WriteStartElement("ram", "PayeePartyCreditorFinancialAccount", Ram);
                    Elem(w, "IBANID", doc.IbanValue.Replace(" ", string.Empty).ToUpperInvariant());
                    w.WriteEndElement();
                    if (!string.IsNullOrEmpty(doc.BicValue) && profile == EInvoiceProfile.EN16931)
                    {
                        w.WriteStartElement("ram", "PayeeSpecifiedCreditorFinancialInstitution", Ram);
                        Elem(w, "BICID", doc.BicValue!.Replace(" ", string.Empty).ToUpperInvariant());
                        w.WriteEndElement();
                    }

                    w.WriteEndElement();
                }

                foreach (var r in totals.Breakdown)
                {
                    w.WriteStartElement("ram", "ApplicableTradeTax", Ram);
                    Elem(w, "CalculatedAmount", Amount(r.Tax));
                    Elem(w, "TypeCode", "VAT");
                    if (Category(r.Rate) == "E")
                    {
                        Elem(w, "ExemptionReason", doc.ExemptionReason!);
                    }

                    Elem(w, "BasisAmount", Amount(r.Basis));
                    Elem(w, "CategoryCode", Category(r.Rate));
                    Elem(w, "RateApplicablePercent", Number(r.Rate));
                    w.WriteEndElement();
                }

                foreach (var r in totals.Breakdown.Where(r => r.Discount != 0))
                {
                    AllowanceCharge(w, false, Amount(r.Discount), "Discount", Category(r.Rate), Number(r.Rate));
                }

                foreach (var r in totals.Breakdown.Where(r => r.Shipping != 0))
                {
                    AllowanceCharge(w, true, Amount(r.Shipping), "Shipping", Category(r.Rate), Number(r.Rate));
                }

                if (dueDate != null || !string.IsNullOrWhiteSpace(doc.TermsValue))
                {
                    w.WriteStartElement("ram", "SpecifiedTradePaymentTerms", Ram);
                    if (!string.IsNullOrWhiteSpace(doc.TermsValue))
                    {
                        Elem(w, "Description", doc.TermsValue!);
                    }

                    if (dueDate != null)
                    {
                        Date(w, "DueDateDateTime", dueDate.Value);
                    }

                    w.WriteEndElement();
                }

                var charges = totals.Shipping;
                var allowances = totals.Discount;
                var basis = totals.Subtotal - allowances + charges;
                w.WriteStartElement("ram", "SpecifiedTradeSettlementHeaderMonetarySummation", Ram);
                Elem(w, "LineTotalAmount", Amount(totals.Subtotal));
                Elem(w, "ChargeTotalAmount", Amount(charges));
                Elem(w, "AllowanceTotalAmount", Amount(allowances));
                Elem(w, "TaxBasisTotalAmount", Amount(basis));
                w.WriteStartElement("ram", "TaxTotalAmount", Ram);
                w.WriteAttributeString("currencyID", money.Currency);
                w.WriteString(Amount(totals.Tax));
                w.WriteEndElement();
                Elem(w, "GrandTotalAmount", Amount(totals.Total));
                Elem(w, "TotalPrepaidAmount", Amount(totals.Paid));
                Elem(w, "DuePayableAmount", Amount(totals.Total - totals.Paid));
                w.WriteEndElement();

                if (!string.IsNullOrWhiteSpace(referencedInvoice))
                {
                    w.WriteStartElement("ram", "InvoiceReferencedDocument", Ram);
                    Elem(w, "IssuerAssignedID", referencedInvoice!);
                    w.WriteEndElement();
                }

                w.WriteEndElement(); // settlement
                w.WriteEndElement(); // transaction
                w.WriteEndElement(); // invoice
                w.WriteEndDocument();
            }

            return Encoding.UTF8.GetString(ms.ToArray());

            void Party(XmlWriter x, string name, PartyDescriptor party, bool isSeller, bool delivery = false)
            {
                x.WriteStartElement("ram", name, Ram);
                Elem(x, "Name", party.NameValue!);
                if (!delivery && !string.IsNullOrWhiteSpace(party.RegistrationValue))
                {
                    x.WriteStartElement("ram", "SpecifiedLegalOrganization", Ram);
                    Elem(x, "ID", party.RegistrationValue!);
                    x.WriteEndElement();
                }

                if (!delivery && profile == EInvoiceProfile.EN16931 && !string.IsNullOrWhiteSpace(party.ContactValue))
                {
                    x.WriteStartElement("ram", "DefinedTradeContact", Ram);
                    Elem(x, "PersonName", party.ContactValue!);
                    x.WriteEndElement();
                }

                x.WriteStartElement("ram", "PostalTradeAddress", Ram);
                if (!string.IsNullOrWhiteSpace(party.Postcode))
                {
                    Elem(x, "PostcodeCode", party.Postcode!);
                }

                if (!string.IsNullOrWhiteSpace(party.Street))
                {
                    Elem(x, "LineOne", party.Street!);
                }

                if (!string.IsNullOrWhiteSpace(party.Street2))
                {
                    Elem(x, "LineTwo", party.Street2!);
                }

                if (!string.IsNullOrWhiteSpace(party.City))
                {
                    Elem(x, "CityName", party.City!);
                }

                Elem(x, "CountryID", party.CountryCode!);
                x.WriteEndElement();

                if (!delivery && !string.IsNullOrWhiteSpace(party.EmailValue))
                {
                    x.WriteStartElement("ram", "URIUniversalCommunication", Ram);
                    x.WriteStartElement("ram", "URIID", Ram);
                    x.WriteAttributeString("schemeID", "EM");
                    x.WriteString(party.EmailValue!);
                    x.WriteEndElement();
                    x.WriteEndElement();
                }

                if (!delivery && !string.IsNullOrWhiteSpace(party.TaxIdValue))
                {
                    x.WriteStartElement("ram", "SpecifiedTaxRegistration", Ram);
                    x.WriteStartElement("ram", "ID", Ram);
                    x.WriteAttributeString("schemeID", "VA");
                    x.WriteString(party.TaxIdValue!.Replace(" ", string.Empty));
                    x.WriteEndElement();
                    x.WriteEndElement();
                }

                x.WriteEndElement();
            }
        }

        private static void AllowanceCharge(XmlWriter w, bool charge, string amount, string reason, string? category, string? rate)
        {
            w.WriteStartElement("ram", "SpecifiedTradeAllowanceCharge", Ram);
            w.WriteStartElement("ram", "ChargeIndicator", Ram);
            w.WriteElementString("Indicator", Udt, charge ? "true" : "false");
            w.WriteEndElement();
            Elem(w, "ActualAmount", amount);
            Elem(w, "Reason", reason);
            if (category != null)
            {
                w.WriteStartElement("ram", "CategoryTradeTax", Ram);
                Elem(w, "TypeCode", "VAT");
                Elem(w, "CategoryCode", category);
                Elem(w, "RateApplicablePercent", rate!);
                w.WriteEndElement();
            }

            w.WriteEndElement();
        }

        private static void Elem(XmlWriter w, string name, string value) => w.WriteElementString(name, Ram, value);

        private static void Date(XmlWriter w, string name, DateTime date)
        {
            w.WriteStartElement("ram", name, Ram);
            w.WriteStartElement("udt", "DateTimeString", Udt);
            w.WriteAttributeString("format", "102");
            w.WriteString(date.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            w.WriteEndElement();
            w.WriteEndElement();
        }

        private static void Validate<T>(CommercialDocument<T> doc, DocumentTotals totals, DateTime? dueDate)
            where T : CommercialDocument<T>
        {
            var problems = new List<string>();
            void Check(bool ok, string message)
            {
                if (!ok)
                {
                    problems.Add(message);
                }
            }

            Check(!string.IsNullOrWhiteSpace(doc.SellerValue?.NameValue), "the seller needs a name");
            Check(doc.SellerValue?.CountryCode != null, "the seller needs a PostalAddress with a country");
            Check(!string.IsNullOrWhiteSpace(doc.SellerValue?.TaxIdValue), "the seller needs a VAT number (TaxId)");
            Check(!string.IsNullOrWhiteSpace(doc.BuyerValue?.NameValue), "the buyer needs a name");
            Check(doc.BuyerValue?.CountryCode != null, "the buyer needs a PostalAddress with a country");
            Check(totals.Lines.Count > 0, "add at least one item");
            Check(totals.Lines.All(l => !string.IsNullOrWhiteSpace(l.Description)), "every item needs a description");
            Check(totals.Total - totals.Paid <= 0 || dueDate != null || !string.IsNullOrWhiteSpace(doc.TermsValue),
                "an amount is due, so give a due date or payment terms");
            if (problems.Count > 0)
            {
                throw new InvalidOperationException("This document cannot be written as an e-invoice: " + string.Join("; ", problems) + ".");
            }
        }

        /// <summary>The XMP the Factur-X standard asks for: its extension schema and the fx properties.</summary>
        public static string Xmp(EInvoiceProfile profile) =>
            "<rdf:Description rdf:about=\"\" xmlns:pdfaExtension=\"http://www.aiim.org/pdfa/ns/extension/\" xmlns:pdfaSchema=\"http://www.aiim.org/pdfa/ns/schema#\" xmlns:pdfaProperty=\"http://www.aiim.org/pdfa/ns/property#\">\n" +
            "<pdfaExtension:schemas><rdf:Bag><rdf:li rdf:parseType=\"Resource\">\n" +
            "<pdfaSchema:schema>Factur-X PDFA Extension Schema</pdfaSchema:schema>\n" +
            "<pdfaSchema:namespaceURI>urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#</pdfaSchema:namespaceURI>\n" +
            "<pdfaSchema:prefix>fx</pdfaSchema:prefix>\n" +
            "<pdfaSchema:property><rdf:Seq>\n" +
            Property("DocumentFileName", "The name of the embedded XML document") +
            Property("DocumentType", "The type of the hybrid document in capital letters, e.g. INVOICE or ORDER") +
            Property("Version", "The actual version of the standard applying to the embedded XML document") +
            Property("ConformanceLevel", "The conformance level of the embedded XML document") +
            "</rdf:Seq></pdfaSchema:property>\n" +
            "</rdf:li></rdf:Bag></pdfaExtension:schemas>\n" +
            "</rdf:Description>\n" +
            "<rdf:Description rdf:about=\"\" xmlns:fx=\"urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#\">" +
            "<fx:DocumentType>INVOICE</fx:DocumentType><fx:DocumentFileName>factur-x.xml</fx:DocumentFileName>" +
            "<fx:Version>1.0</fx:Version><fx:ConformanceLevel>" + ConformanceLevel(profile) + "</fx:ConformanceLevel></rdf:Description>";

        private static string Property(string name, string description) =>
            "<rdf:li rdf:parseType=\"Resource\"><pdfaProperty:name>" + name + "</pdfaProperty:name><pdfaProperty:valueType>Text</pdfaProperty:valueType>" +
            "<pdfaProperty:category>external</pdfaProperty:category><pdfaProperty:description>" + description + "</pdfaProperty:description></rdf:li>\n";
    }
}
