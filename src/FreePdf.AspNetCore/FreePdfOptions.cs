namespace FreePdf.AspNetCore
{
    /// <summary>Settings for the FreePdf endpoints and tag helper.</summary>
    public sealed class FreePdfOptions
    {
        /// <summary>URL prefix the endpoints are mapped under and the tag helper links to. Default "/pdf".</summary>
        public string EndpointPrefix { get; set; } = "/pdf";

        /// <summary>DPI used when a request does not give one. Default 96.</summary>
        public double DefaultDpi { get; set; } = 96;

        /// <summary>Highest DPI a request may ask for. Default 300.</summary>
        public double MaxDpi { get; set; } = 300;

        /// <summary>Value of the Cache-Control header on page images. Default "public, max-age=3600".</summary>
        public string? CacheControl { get; set; } = "public, max-age=3600";
    }
}
