using System;
using System.Collections.Generic;

namespace FreePdf.Documents
{
    /// <summary>A person or organisation: a seller, customer, sender or recipient.</summary>
    public sealed class PartyDescriptor
    {
        internal string? NameValue { get; private set; }

        internal string? ContactValue { get; private set; }

        internal List<string> AddressLines { get; } = new List<string>();

        internal List<(string? Label, string Value, ContactKind Kind)> Details { get; } = new List<(string?, string, ContactKind)>();

        internal string? Street { get; private set; }

        internal string? Street2 { get; private set; }

        internal string? Postcode { get; private set; }

        internal string? City { get; private set; }

        internal string? CountryCode { get; private set; }

        internal string? EmailValue { get; private set; }

        internal string? TaxIdValue { get; private set; }

        internal string? RegistrationValue { get; private set; }

        /// <summary>The name of the person or organisation.</summary>
        public PartyDescriptor Name(string name)
        {
            NameValue = name;
            return this;
        }

        /// <summary>A contact person (shown as "Attn: …" under the name).</summary>
        public PartyDescriptor Contact(string contact)
        {
            ContactValue = contact;
            return this;
        }

        /// <summary>Address lines, in the order they should be printed.</summary>
        public PartyDescriptor Address(params string[] lines)
        {
            foreach (var line in lines ?? throw new ArgumentNullException(nameof(lines)))
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    AddressLines.Add(line);
                }
            }

            return this;
        }

        /// <summary>
        /// A postal address in parts, as e-invoices need, printed as address lines. The postcode
        /// goes after the city in GB, IE, US, CA and AU, and before it elsewhere.
        /// </summary>
        /// <param name="street">The street and number.</param>
        /// <param name="postcode">The postcode or ZIP code.</param>
        /// <param name="city">The city.</param>
        /// <param name="countryCode">The ISO 3166-1 alpha-2 country code, such as <c>DE</c>.</param>
        /// <param name="additionalLine">An optional second address line.</param>
        public PartyDescriptor PostalAddress(string street, string postcode, string city, string countryCode, string? additionalLine = null)
        {
            if (countryCode == null || countryCode.Trim().Length != 2)
            {
                throw new ArgumentException("Use a two-letter ISO country code such as DE or FR.", nameof(countryCode));
            }

            Street = street;
            Street2 = additionalLine;
            Postcode = postcode;
            City = city;
            CountryCode = countryCode.Trim().ToUpperInvariant();
            var cityLine = CountryCode == "GB" || CountryCode == "IE" || CountryCode == "US" || CountryCode == "CA" || CountryCode == "AU"
                ? $"{city} {postcode}"
                : $"{postcode} {city}";
            return Address(street, additionalLine ?? string.Empty, cityLine.Trim());
        }

        /// <summary>An email address. E-invoices use it as the party's electronic address.</summary>
        public PartyDescriptor Email(string email)
        {
            EmailValue ??= email;
            return Add(null, email, ContactKind.Email);
        }

        /// <summary>A phone number.</summary>
        public PartyDescriptor Phone(string phone) => Add(null, phone, ContactKind.Phone);

        /// <summary>A website.</summary>
        public PartyDescriptor Website(string website) => Add(null, website, ContactKind.Website);

        /// <summary>A tax or VAT number, shown with <paramref name="label"/> (default "VAT no.").</summary>
        public PartyDescriptor TaxId(string taxId, string label = "VAT no.")
        {
            TaxIdValue = taxId;
            return Detail(label, taxId);
        }

        /// <summary>A company registration number, shown with <paramref name="label"/>.</summary>
        public PartyDescriptor RegistrationNumber(string number, string label = "Company no.")
        {
            RegistrationValue = number;
            return Detail(label, number);
        }

        /// <summary>Any other labelled line, such as a customer number.</summary>
        public PartyDescriptor Detail(string? label, string value) => Add(label, value, ContactKind.Other);

        private PartyDescriptor Add(string? label, string value, ContactKind kind)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                Details.Add((label, value, kind));
            }

            return this;
        }

        internal IEnumerable<string> Lines(bool includeName = true)
        {
            if (includeName && !string.IsNullOrEmpty(NameValue))
            {
                yield return NameValue!;
            }

            if (!string.IsNullOrEmpty(ContactValue))
            {
                yield return ContactValue!;
            }

            foreach (var line in AddressLines)
            {
                yield return line;
            }
        }

        internal static PartyDescriptor Build(Action<PartyDescriptor> build)
        {
            var party = new PartyDescriptor();
            (build ?? throw new ArgumentNullException(nameof(build)))(party);
            return party;
        }
    }

    internal enum ContactKind
    {
        Other,
        Phone,
        Email,
        Website,
    }
}
