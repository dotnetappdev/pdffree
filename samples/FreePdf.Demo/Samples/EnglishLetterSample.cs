using FreePdf.Documents;
using FreePdf.Layout;

namespace FreePdf.Demo.Samples;

public enum EnglishLetterTemplate
{
    PaymentReminder,
    JobOffer,
    ComplaintResponse,
    RentIncrease,
    Reference,
    UsBusinessLetter,
}

public sealed class EnglishLetterOptions
{
    public EnglishLetterTemplate Template { get; set; } = EnglishLetterTemplate.PaymentReminder;
    public string Recipient { get; set; } = "Ms Dana Whitfield";
    public string Signatory { get; set; } = "Sam Patel";
    public bool PageNumbers { get; set; } = true;
}

// Everyday letters in British English (A4, "Yours sincerely") and American English (US Letter, "Sincerely").
// All organisations, people and addresses are made up.
public static class EnglishLetterSample
{
    public static byte[] Build(EnglishLetterOptions o)
    {
        var letter = o.Template switch
        {
            EnglishLetterTemplate.JobOffer => JobOffer(o),
            EnglishLetterTemplate.ComplaintResponse => ComplaintResponse(o),
            EnglishLetterTemplate.RentIncrease => RentIncrease(o),
            EnglishLetterTemplate.Reference => Reference(o),
            EnglishLetterTemplate.UsBusinessLetter => UsBusinessLetter(o),
            _ => PaymentReminder(o),
        };
        return letter.PageNumbers(o.PageNumbers).GeneratePdf();
    }

    // A polite reminder about an overdue invoice, with the amounts in a summary panel.
    private static Letter PaymentReminder(EnglishLetterOptions o) => Letter.Create()
        .From(s => s.Name("Northwind Studio Ltd").Address("12 Harbour Road", "Bristol BS1 5TT").Phone("0117 496 0123").Email("accounts@northwind.example"))
        .To(r => r.Name(o.Recipient).Address("Contoso Pharmaceuticals", "400 Science Park", "Cambridge CB4 0WS"))
        .Date(new DateTime(2027, 1, 18)).Culture("en-GB")
        .Reference("Invoice", "INV-2026-0042").Reference("Customer no.", "C-1007")
        .Theme(t => t.Accent("#1E5AA8"))
        .Subject("Reminder: invoice INV-2026-0042 is overdue")
        .Salutation($"Dear {Surname(o.Recipient)},")
        .Paragraph("According to our records, the invoice below has not yet been paid. It was due on 2 January 2027. If you have paid it in the last few days, thank you, and please ignore this letter.")
        .Summary(s => s
            .Title("Amount outstanding")
            .Row("Invoice INV-2026-0042 (3 December 2026)", "£6,182.40")
            .Row("Paid on account", "−£1,000.00")
            .Total("Balance due", "£5,182.40"))
        .Callout("Please pay by 1 February 2027", "Pay by bank transfer to sort code 12-34-56, account 12345678, quoting INV-2026-0042.", "#B42318")
        .Paragraph("If there is a problem with the invoice or you would like to pay in instalments, please call me on 0117 496 0123 and we will sort it out.")
        .Closing("Yours sincerely,")
        .Signatory(o.Signatory, "Credit Controller")
        .Enclosures("Copy of invoice INV-2026-0042")
        .Footer("Northwind Studio Ltd · Registered in England and Wales no. 01234567 · VAT GB 123 4567 89");

    // An offer of employment: the main terms in a panel, then what happens next.
    private static Letter JobOffer(EnglishLetterOptions o) => Letter.Create()
        .From(s => s.Name("Fabrikam Engineering plc").Address("People Team, 3 Canal Street", "Manchester M1 3HE").Email("careers@fabrikam.example"))
        .To(r => r.Name(o.Recipient).Address("27 Linden Avenue", "Stockport SK4 2DN"))
        .Date(new DateTime(2027, 2, 9)).Culture("en-GB")
        .Reference("Vacancy", "ENG-2027-014")
        .Theme(t => t.Accent("#0F766E"))
        .Subject("Offer of employment: Senior Software Engineer")
        .Salutation($"Dear {Surname(o.Recipient)},")
        .Paragraph("Thank you for meeting us last week. I am delighted to offer you the position of Senior Software Engineer at Fabrikam Engineering. Everyone you met was impressed, and we would love you to join the team.")
        .Summary(s => s
            .Title("Main terms")
            .Row("Start date", "Monday 5 April 2027")
            .Row("Salary", "£68,500 a year")
            .Row("Hours", "37.5 a week, flexible")
            .Row("Holiday", "27 days plus bank holidays")
            .Row("Place of work", "Manchester, hybrid")
            .Total("Probation period", "6 months"))
        .Heading("What happens next")
        .Bullets(
            "Sign and return the enclosed contract by 23 February 2027.",
            "Send us two references and proof of your right to work in the UK.",
            "Your manager, Priya Shah, will contact you before your first day.")
        .Paragraph("This offer depends on satisfactory references. If you have any questions, please get in touch with me directly.")
        .Closing("Yours sincerely,")
        .Signatory(o.Signatory, "Head of People")
        .Enclosures("Contract of employment", "Staff handbook");

    // A reply to a customer complaint: apology, what happened and what we will do.
    private static Letter ComplaintResponse(EnglishLetterOptions o) => Letter.Create()
        .From(s => s.Name("Tailspin Home Furnishings").Address("Customer Relations, Unit 9 Riverside Park", "Leeds LS11 5QR").Phone("0113 496 0700"))
        .To(r => r.Name(o.Recipient).Address("8 Elm Close", "Harrogate HG1 4PL"))
        .Date(new DateTime(2027, 3, 2)).Culture("en-GB")
        .Reference("Complaint", "CR-55871").Reference("Order", "TS-204417")
        .Theme(t => t.Accent("#7C3AED"))
        .Subject("Your complaint about order TS-204417")
        .Salutation($"Dear {Surname(o.Recipient)},")
        .Paragraph("Thank you for your letter of 24 February. I am very sorry that your sofa arrived damaged and that our delivery team did not take it away as promised. That is not the service we aim to give.")
        .Heading("What we found")
        .Paragraph("The frame was damaged in our warehouse before it was loaded. The driver should have reported it and offered to return it on the same day. We have spoken to the team about both mistakes.")
        .Heading("What we will do")
        .Bullets(
            "Deliver a replacement sofa on Thursday 11 March, between 8 am and 12 noon.",
            "Collect the damaged sofa at the same time.",
            "Refund the £79 delivery charge to your card within 5 working days.")
        .Callout("Not happy with our reply?", "You can refer your complaint to the Furniture Ombudsman within 8 weeks of this letter. The service is free.")
        .Closing("Yours sincerely,")
        .Signatory(o.Signatory, "Customer Relations Manager");

    // A landlord's notice of a rent increase.
    private static Letter RentIncrease(EnglishLetterOptions o) => Letter.Create()
        .From(s => s.Name("Wingtip Lettings").Address("41 Queen Street", "Edinburgh EH2 3NH").Phone("0131 496 0450").Email("lettings@wingtip.example"))
        .To(r => r.Name(o.Recipient).Address("Flat 2F1, 14 Warrender Park Road", "Edinburgh EH9 1EF"))
        .Date(new DateTime(2027, 4, 1)).Culture("en-GB")
        .Reference("Tenancy", "WL-T-3381")
        .Theme(t => t.Accent("#9A3412"))
        .Subject("Notice of rent increase")
        .Salutation($"Dear {Surname(o.Recipient)},")
        .Paragraph("We are writing on behalf of your landlord to give you notice that the rent for the property above will change. This is the first increase since your tenancy began in July 2025.")
        .Summary(s => s
            .Title("Your rent")
            .Row("Current rent", "£1,150.00 a month")
            .Row("Increase", "£46.00 a month (4%)")
            .Total("New rent from 1 July 2027", "£1,196.00 a month"))
        .Paragraph("All other terms of your tenancy stay the same. Your standing order will need to be updated before the first payment at the new rate.")
        .Callout("If you disagree", "You can ask a rent officer to look at the increase. You must apply within 21 days of receiving this notice.")
        .Closing("Yours sincerely,")
        .Signatory(o.Signatory, "Lettings Manager")
        .CarbonCopy("Mr A. Henderson (landlord)");

    // A reference for a former employee, addressed to whom it may concern.
    private static Letter Reference(EnglishLetterOptions o) => Letter.Create()
        .From(s => s.Name("Litware Publishing Ltd").Address("88 Gray's Inn Road", "London WC1X 8AL").Phone("020 7946 0321"))
        .To(r => r.Name("To whom it may concern"))
        .Date(new DateTime(2027, 5, 20)).Culture("en-GB")
        .Theme(t => t.Accent("#334155"))
        .Subject($"Reference for {o.Recipient}")
        .Salutation("Dear Sir or Madam,")
        .Paragraph($"I am pleased to provide a reference for {o.Recipient}, who worked at Litware Publishing as an Editorial Assistant from September 2023 to April 2027, reporting to me.")
        .Paragraph("During that time they managed the production schedule for our non-fiction list, prepared manuscripts for typesetting and handled correspondence with more than forty authors. Their work was accurate, well organised and always on time.")
        .Paragraph("They were well liked by colleagues and authors alike, and I would have no hesitation in employing them again. I am happy to answer any further questions by phone.")
        .Closing("Yours faithfully,")
        .Signatory(o.Signatory, "Managing Editor");

    // An American business letter: US Letter paper, US date format and "Sincerely".
    private static Letter UsBusinessLetter(EnglishLetterOptions o) => Letter.Create()
        .From(s => s.Name("Adventure Works Inc.").Address("1200 Market Street, Suite 400", "San Francisco, CA 94102").Phone("(415) 555-0142").Website("adventure-works.example"))
        .To(r => r.Name(o.Recipient).Address("Purchasing Department", "Contoso Outdoor Co.", "2250 Lake Shore Drive", "Chicago, IL 60614"))
        .Date(new DateTime(2027, 6, 7)).Culture("en-US")
        .Reference("Proposal", "AW-P-0719")
        .Theme(t => t.Accent("#1D3F73").PageSize(PageSize.Letter))
        .Subject("Proposal for your 2028 retail program")
        .Salutation($"Dear {Surname(o.Recipient)}:")
        .Paragraph("Thank you for inviting Adventure Works to propose for your 2028 retail program. We have enclosed our full proposal and summarized the key points below.")
        .Bullets(
            "Exclusive colorways for three of our best-selling backpacks.",
            "Guaranteed delivery to your Chicago and Denver distribution centers by February 15, 2028.",
            "A 12% volume discount on orders over $250,000.")
        .Paragraph("We would welcome the chance to walk your team through the proposal. I will call your office next week to find a convenient time.")
        .Closing("Sincerely,")
        .Signatory(o.Signatory, "Vice President, Sales")
        .Enclosures("Proposal AW-P-0719", "Product catalog");

    // "Ms Dana Whitfield" -> "Ms Whitfield"; a name without a title is used as given.
    private static string Surname(string name)
    {
        var parts = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var titles = new[] { "Mr", "Mrs", "Ms", "Miss", "Mx", "Dr", "Prof" };
        return parts.Length >= 3 && titles.Contains(parts[0].TrimEnd('.')) ? $"{parts[0]} {parts[parts.Length - 1]}" : name;
    }
}
