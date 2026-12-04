using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using FluentAssertions;
using FreePdf.Documents;
using Xunit;

namespace FreePdf.Tests
{
    /// <summary>Building invoices, quotes, receipts, credit notes and purchase orders from a list of lines.</summary>
    public class LineItemListTests
    {
        private static readonly CultureInfo EnGb = CultureInfo.GetCultureInfo("en-GB");

        private static List<LineItem> Lines() => new List<LineItem>
        {
            new LineItem("Design", 1, 4500m),
            new LineItem("Hosting", 12, 25m) { Unit = "months" },
            new LineItem("Support", 10.5m, 80m) { Unit = "hrs", Discount = 10, Detail = "December" },
            new LineItem("Brochures", 500, 0.9m) { TaxRate = 0 },
        };

        private static Invoice OneByOne() => Invoice.Create("1").Currency("GBP", EnGb).TaxRate(20)
            .Item("Design", 1, 4500m)
            .Item(i => i.Description("Hosting").Quantity(12, "months").UnitPrice(25m))
            .Item(i => i.Description("Support").Detail("December").Quantity(10.5m, "hrs").UnitPrice(80m).Discount(10))
            .Item(i => i.Description("Brochures").Quantity(500).UnitPrice(0.9m).TaxRate(0));

        private static string Text(byte[] pdf)
        {
            using var doc = PdfFile.Load(pdf);
            return string.Join("\n", Enumerable.Range(0, doc.PageCount).Select(i => doc.GetPage(i).ExtractText()));
        }

        [Fact]
        public void Items_FromAList_GivesTheSameTotalsAndPdfAsAddingThemOneByOne()
        {
            var fromList = Invoice.Create("1").Currency("GBP", EnGb).TaxRate(20).Items(Lines());

            var expected = OneByOne().CalculateTotals();
            var actual = fromList.CalculateTotals();
            actual.Subtotal.Should().Be(expected.Subtotal);
            actual.Total.Should().Be(expected.Total);
            actual.Taxes.Select(t => (t.Rate, t.Amount)).Should().Equal(expected.Taxes.Select(t => (t.Rate, t.Amount)));
            Text(fromList.GeneratePdf()).Should().Be(Text(OneByOne().GeneratePdf()));
        }

        [Fact]
        public void Items_AddsEveryLineInOrder_AndCanBeCalledMoreThanOnce()
        {
            var text = Text(Invoice.Create("1").Currency("GBP", EnGb)
                .Items(new LineItem("First", 1, 1m), new LineItem("Second", 1, 2m))
                .Item("Third", 1, 3m)
                .Items(new[] { new LineItem("Fourth", 1, 4m) })
                .GeneratePdf());

            var order = new[] { "First", "Second", "Third", "Fourth" }.Select(w => text.IndexOf(w, StringComparison.Ordinal)).ToList();
            order.Should().OnlyContain(i => i >= 0).And.BeInAscendingOrder();
            text.Should().Contain("Total £10.00");
        }

        private sealed class CartLine
        {
            public CartLine(string name, string sku, int quantity, decimal price)
            {
                Name = name;
                Sku = sku;
                Quantity = quantity;
                Price = price;
            }

            public string Name { get; }

            public string Sku { get; }

            public int Quantity { get; }

            public decimal Price { get; }
        }

        [Fact]
        public void Items_MapsYourOwnRows_ToLineItems()
        {
            var cart = new[] { new CartLine("Desk lamp", "LMP-01", 2, 39.5m), new CartLine("Bulb", "BLB-60", 6, 3.25m) };

            var totals = Receipt.Create("R-1").Currency("GBP", EnGb).TaxRate(20)
                .Items(cart, c => new LineItem(c.Name, c.Quantity, c.Price) { Detail = c.Sku })
                .CalculateTotals();

            totals.Subtotal.Should().Be(98.5m);
            totals.Total.Should().Be(118.2m);
            totals.BalanceDue.Should().Be(0m, "a receipt counts the total as paid");
        }

        [Fact]
        public void Items_WorksOnEveryDocumentType()
        {
            var expected = OneByOne().CalculateTotals().Total;

            Quote.Create("Q").Currency("GBP", EnGb).TaxRate(20).Items(Lines()).CalculateTotals().Total.Should().Be(expected);
            Receipt.Create("R").Currency("GBP", EnGb).TaxRate(20).Items(Lines()).CalculateTotals().Total.Should().Be(expected);
            CreditNote.Create("C").Currency("GBP", EnGb).TaxRate(20).Items(Lines()).CalculateTotals().Total.Should().Be(expected);
            PurchaseOrder.Create("P").Currency("GBP", EnGb).TaxRate(20).Items(Lines()).CalculateTotals().Total.Should().Be(expected);
        }

        [Fact]
        public void LineItem_Defaults_AreOneUnitAtTheDocumentRate()
        {
            var totals = Invoice.Create("1").Currency("GBP", EnGb).TaxRate(20)
                .Items(new LineItem { Description = "Consulting", UnitPrice = 100m })
                .CalculateTotals();

            totals.Subtotal.Should().Be(100m);
            totals.Taxes.Should().ContainSingle().Which.Rate.Should().Be(20m);
        }

        [Fact]
        public void LineItem_IsCheckedLikeTheFluentLine()
        {
            Action badTax = () => Invoice.Create("1").Items(new LineItem("A", 1, 1m) { TaxRate = 120 });
            Action badDiscount = () => Invoice.Create("1").Items(new LineItem("A", 1, 1m) { Discount = -5 });
            Action nullList = () => Invoice.Create("1").Items((IEnumerable<LineItem>)null!);
            Action nullLine = () => Invoice.Create("1").Items(new List<LineItem> { new LineItem("A", 1, 1m), null! });
            Action nullSelect = () => Invoice.Create("1").Items(new[] { 1 }, (Func<int, LineItem>)null!);

            badTax.Should().Throw<ArgumentOutOfRangeException>();
            badDiscount.Should().Throw<ArgumentOutOfRangeException>();
            nullList.Should().Throw<ArgumentNullException>();
            nullLine.Should().Throw<ArgumentException>();
            nullSelect.Should().Throw<ArgumentNullException>();
        }

        [Fact]
        public void EInvoice_FromAList_CarriesEveryLine()
        {
            var xml = XDocument.Parse(Invoice.Create("INV-1").Issued(new DateTime(2026, 12, 4)).DueInDays(14)
                .Seller(s => s.Name("Liffey Software Ltd").PostalAddress("1 Grand Canal Square", "D02 X285", "Dublin", "IE").TaxId("IE1234567T"))
                .Buyer(b => b.Name("Shannon Logistics Ltd").PostalAddress("Dock Road", "V94 E7F2", "Limerick", "IE"))
                .Currency("EUR", CultureInfo.GetCultureInfo("en-IE")).TaxRate(23)
                .Items(Lines())
                .ToCiiXml());

            var names = xml.Descendants().Where(e => e.Name.LocalName == "IncludedSupplyChainTradeLineItem")
                .Select(e => e.Descendants().First(d => d.Name.LocalName == "Name").Value).ToList();
            names.Should().Equal("Design", "Hosting", "Support", "Brochures");
            xml.Descendants().Where(e => e.Name.LocalName == "BilledQuantity").Select(e => e.Attribute("unitCode")!.Value)
                .Should().Contain("HUR", "the unit \"hrs\" maps to the hour code");
        }

        [Fact]
        public void PurchaseOrder_ShowsSupplierDeliveryAndNoBalance()
        {
            var text = Text(PurchaseOrder.Create("PO-2026-0318").Currency("GBP", EnGb).TaxRate(20)
                .Issued(new DateTime(2026, 12, 4)).DeliverBy(new DateTime(2026, 12, 18))
                .From(f => f.Name("Contoso Ltd").Address("1 High Street", "Leeds LS1 4AP"))
                .Supplier(s => s.Name("Fabrikam Office Supplies").Address("Unit 4, Mill Lane", "Bradford BD1 2QQ"))
                .DeliverTo(d => d.Name("Contoso warehouse").Address("Gate B, Ring Road", "Leeds LS12 6EP"))
                .Items(Lines())
                .GeneratePdf());

            text.Should().Contain("PURCHASE ORDER").And.Contain("PO-2026-0318")
                .And.Contain("Deliver by 18 December 2026")
                .And.Contain("Fabrikam Office Supplies").And.Contain("Contoso warehouse")
                .And.NotContain("Balance due").And.NotContain("Bill to");
            text.IndexOf("Supplier", StringComparison.OrdinalIgnoreCase).Should().BeGreaterThan(-1);
            text.IndexOf("Deliver to", StringComparison.OrdinalIgnoreCase).Should().BeGreaterThan(-1);
        }

        [Fact]
        public void PurchaseOrder_IsTranslated()
        {
            var text = Text(PurchaseOrder.Create("B-1").Labels(DocumentLabels.German).Currency("EUR", CultureInfo.GetCultureInfo("de-DE"))
                .Supplier(s => s.Name("Lieferant GmbH")).Items(new LineItem("Papier", 10, 4.5m)).GeneratePdf());
            text.Should().Contain("BESTELLUNG").And.ContainEquivalentOf("Lieferant");
        }
    }
}
