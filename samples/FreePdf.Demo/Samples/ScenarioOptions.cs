namespace FreePdf.Demo.Samples;

/// <summary>Options shared by the complex-document scenarios.</summary>
public sealed class ScenarioOptions
{
    /// <summary>Brand colour used for headings, bars and table headers.</summary>
    public string Accent { get; set; } = "#1F4E79";

    /// <summary>How much data to generate, 1 to 5: more transactions, products, clauses, tickets and so on.</summary>
    public int Size { get; set; } = 2;

    public byte[] Logo { get; set; } = Array.Empty<byte>();
    public byte[] Photo { get; set; } = Array.Empty<byte>();
}
