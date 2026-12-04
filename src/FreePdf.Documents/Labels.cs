namespace FreePdf.Documents
{
    /// <summary>
    /// The words printed on business documents. Start from <see cref="English"/>,
    /// <see cref="German"/>, <see cref="French"/> or <see cref="Spanish"/>, and change any property
    /// (for example <see cref="Tax"/> to "GST") with the <c>Labels</c> method on a document.
    /// </summary>
    public sealed class DocumentLabels
    {
        /// <summary>English labels (the default).</summary>
        public static DocumentLabels English => new DocumentLabels();

        /// <summary>German labels.</summary>
        public static DocumentLabels German => new DocumentLabels
        {
            Invoice = "Rechnung", Quote = "Angebot", CreditNote = "Gutschrift", Receipt = "Quittung",
            PurchaseOrder = "Bestellung", Supplier = "Lieferant", DeliverTo = "Lieferadresse", DeliverBy = "Liefertermin",
            Number = "Nummer", Date = "Datum", DueDate = "Fällig am", ValidUntil = "Gültig bis", Reference = "Referenz",
            OriginalInvoice = "Ursprüngliche Rechnung", PaidOn = "Bezahlt am", PaymentMethod = "Zahlungsart",
            From = "Von", BillTo = "Rechnung an", ShipTo = "Lieferadresse",
            Description = "Beschreibung", Quantity = "Menge", UnitPrice = "Einzelpreis", Tax = "MwSt.", Amount = "Betrag",
            Subtotal = "Zwischensumme", Discount = "Rabatt", Shipping = "Versand", Total = "Gesamtbetrag",
            AmountPaid = "Bezahlt", BalanceDue = "Offener Betrag", Notes = "Anmerkungen", PaymentTerms = "Zahlungsbedingungen",
            PaymentDetails = "Bankverbindung", ScanToPay = "Scannen und bezahlen", DeliveryDate = "Lieferdatum", Page = "Seite {0} von {1}", Enclosures = "Anlagen", CarbonCopy = "Kopie an", DetachAndReturn = "Bitte abtrennen und mit Ihrer Zahlung zurücksenden", Phone = "Telefon", Email = "E-Mail", Website = "Internet",
        };

        /// <summary>French labels.</summary>
        public static DocumentLabels French => new DocumentLabels
        {
            Invoice = "Facture", Quote = "Devis", CreditNote = "Avoir", Receipt = "Reçu",
            PurchaseOrder = "Bon de commande", Supplier = "Fournisseur", DeliverTo = "Livrer à", DeliverBy = "Livraison avant le",
            Number = "Numéro", Date = "Date", DueDate = "Échéance", ValidUntil = "Valable jusqu'au", Reference = "Référence",
            OriginalInvoice = "Facture d'origine", PaidOn = "Payé le", PaymentMethod = "Mode de paiement",
            From = "De", BillTo = "Facturé à", ShipTo = "Adresse de livraison",
            Description = "Description", Quantity = "Qté", UnitPrice = "Prix unitaire", Tax = "TVA", Amount = "Montant",
            Subtotal = "Sous-total", Discount = "Remise", Shipping = "Livraison", Total = "Total",
            AmountPaid = "Montant payé", BalanceDue = "Solde dû", Notes = "Remarques", PaymentTerms = "Conditions de paiement",
            PaymentDetails = "Coordonnées bancaires", ScanToPay = "Scanner pour payer", DeliveryDate = "Date de livraison", Page = "Page {0} sur {1}", Enclosures = "Pièces jointes", CarbonCopy = "Copie à", DetachAndReturn = "Détachez ce coupon et renvoyez-le avec votre paiement", Phone = "Téléphone", Email = "E-mail", Website = "Site web",
        };

        /// <summary>Spanish labels.</summary>
        public static DocumentLabels Spanish => new DocumentLabels
        {
            Invoice = "Factura", Quote = "Presupuesto", CreditNote = "Nota de crédito", Receipt = "Recibo",
            PurchaseOrder = "Orden de compra", Supplier = "Proveedor", DeliverTo = "Entregar en", DeliverBy = "Entregar antes del",
            Number = "Número", Date = "Fecha", DueDate = "Vencimiento", ValidUntil = "Válido hasta", Reference = "Referencia",
            OriginalInvoice = "Factura original", PaidOn = "Pagado el", PaymentMethod = "Forma de pago",
            From = "De", BillTo = "Facturar a", ShipTo = "Dirección de envío",
            Description = "Descripción", Quantity = "Cant.", UnitPrice = "Precio unitario", Tax = "IVA", Amount = "Importe",
            Subtotal = "Subtotal", Discount = "Descuento", Shipping = "Envío", Total = "Total",
            AmountPaid = "Importe pagado", BalanceDue = "Saldo pendiente", Notes = "Notas", PaymentTerms = "Condiciones de pago",
            PaymentDetails = "Datos bancarios", ScanToPay = "Escanear para pagar", DeliveryDate = "Fecha de entrega", Page = "Página {0} de {1}", Enclosures = "Anexos", CarbonCopy = "Copia a", DetachAndReturn = "Recorte esta parte y devuélvala con su pago", Phone = "Teléfono", Email = "Correo", Website = "Web",
        };

#pragma warning disable CS1591 // The property names are the documentation.
        public string Invoice { get; set; } = "Invoice";
        public string Quote { get; set; } = "Quote";
        public string CreditNote { get; set; } = "Credit note";
        public string Receipt { get; set; } = "Receipt";
        public string PurchaseOrder { get; set; } = "Purchase order";
        public string Supplier { get; set; } = "Supplier";
        public string DeliverTo { get; set; } = "Deliver to";
        public string DeliverBy { get; set; } = "Deliver by";
        public string Number { get; set; } = "Number";
        public string Date { get; set; } = "Date";
        public string DueDate { get; set; } = "Due date";
        public string ValidUntil { get; set; } = "Valid until";
        public string Reference { get; set; } = "Reference";
        public string OriginalInvoice { get; set; } = "Original invoice";
        public string PaidOn { get; set; } = "Paid on";
        public string PaymentMethod { get; set; } = "Payment method";
        public string From { get; set; } = "From";
        public string BillTo { get; set; } = "Bill to";
        public string ShipTo { get; set; } = "Ship to";
        public string Description { get; set; } = "Description";
        public string Quantity { get; set; } = "Qty";
        public string UnitPrice { get; set; } = "Unit price";
        public string Tax { get; set; } = "Tax";
        public string Amount { get; set; } = "Amount";
        public string Subtotal { get; set; } = "Subtotal";
        public string Discount { get; set; } = "Discount";
        public string Shipping { get; set; } = "Shipping";
        public string Total { get; set; } = "Total";
        public string AmountPaid { get; set; } = "Amount paid";
        public string BalanceDue { get; set; } = "Balance due";
        public string Notes { get; set; } = "Notes";
        public string PaymentTerms { get; set; } = "Payment terms";
        public string PaymentDetails { get; set; } = "Payment details";
        public string ScanToPay { get; set; } = "Scan to pay";
        public string DeliveryDate { get; set; } = "Delivery date";

        /// <summary>Page footer; {0} is the page number and {1} the page count.</summary>
        public string Page { get; set; } = "Page {0} of {1}";
        public string Enclosures { get; set; } = "Enclosures";
        public string CarbonCopy { get; set; } = "cc";
        public string DetachAndReturn { get; set; } = "Detach and return this part with your payment";
        public string Phone { get; set; } = "Phone";
        public string Email { get; set; } = "Email";
        public string Website { get; set; } = "Web";
#pragma warning restore CS1591

        internal DocumentLabels Copy() => (DocumentLabels)MemberwiseClone();
    }
}
