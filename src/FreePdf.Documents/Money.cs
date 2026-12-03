using System;
using System.Collections.Generic;
using System.Globalization;

namespace FreePdf.Documents
{
    /// <summary>Formats amounts in a currency, following a culture's separators and symbol placement.</summary>
    internal sealed class Money
    {
        private static readonly Dictionary<string, (string Symbol, int Decimals)> Currencies = new Dictionary<string, (string, int)>(StringComparer.OrdinalIgnoreCase)
        {
            ["GBP"] = ("£", 2), ["USD"] = ("$", 2), ["EUR"] = ("€", 2), ["JPY"] = ("¥", 0), ["CNY"] = ("¥", 2),
            ["INR"] = ("₹", 2), ["AUD"] = ("A$", 2), ["CAD"] = ("CA$", 2), ["NZD"] = ("NZ$", 2), ["CHF"] = ("CHF", 2),
            ["SEK"] = ("kr", 2), ["NOK"] = ("kr", 2), ["DKK"] = ("kr.", 2), ["PLN"] = ("zł", 2), ["CZK"] = ("Kč", 2),
            ["ZAR"] = ("R", 2), ["BRL"] = ("R$", 2), ["MXN"] = ("MX$", 2), ["HKD"] = ("HK$", 2), ["SGD"] = ("S$", 2),
            ["KRW"] = ("₩", 0), ["TRY"] = ("₺", 2), ["ILS"] = ("₪", 2), ["AED"] = ("AED", 2), ["HUF"] = ("Ft", 2),
        };

        private readonly NumberFormatInfo _format;

        public Money(string currency, CultureInfo culture)
        {
            Currency = currency;
            Culture = culture;
            var known = Currencies.TryGetValue(currency, out var info);
            Decimals = known ? info.Decimals : 2;
            _format = (NumberFormatInfo)culture.NumberFormat.Clone();
            _format.CurrencySymbol = known ? info.Symbol : currency.ToUpperInvariant();
            _format.CurrencyDecimalDigits = Decimals;
        }

        public string Currency { get; }

        public CultureInfo Culture { get; }

        public int Decimals { get; }

        public decimal Round(decimal value) => Math.Round(value, Decimals, MidpointRounding.AwayFromZero);

        public string Format(decimal value) => value.ToString("C", _format);

        public string Number(decimal value) => value.ToString("0.###", Culture);

        public string Percent(decimal value) => value.ToString("0.##", Culture) + "%";

        public string Date(DateTime date, string? pattern) =>
            date.ToString(pattern ?? (Culture.Name.StartsWith("en-US", StringComparison.OrdinalIgnoreCase) ? "MMMM d, yyyy" : "d MMMM yyyy"), Culture);
    }
}
