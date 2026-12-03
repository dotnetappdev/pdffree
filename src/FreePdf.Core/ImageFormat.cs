namespace FreePdf
{
    /// <summary>Output image format for rendered pages.</summary>
    public enum ImageFormat
    {
        /// <summary>PNG (lossless).</summary>
        Png = 0,

        /// <summary>JPEG (lossy, no transparency).</summary>
        Jpeg = 1,

        /// <summary>WebP.</summary>
        Webp = 2,
    }
}
