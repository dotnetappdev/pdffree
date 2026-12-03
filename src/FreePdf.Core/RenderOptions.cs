using System;

namespace FreePdf
{
    /// <summary>Options for rendering a page to an image.</summary>
    public sealed class RenderOptions
    {
        private double _dpi = 96;
        private int _quality = 90;

        /// <summary>Resolution in dots per inch. Default 96. Must be between 1 and 2400.</summary>
        public double Dpi
        {
            get => _dpi;
            set
            {
                if (value < 1 || value > 2400 || double.IsNaN(value))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "DPI must be between 1 and 2400.");
                }

                _dpi = value;
            }
        }

        /// <summary>Output format. Default <see cref="ImageFormat.Png"/>.</summary>
        public ImageFormat Format { get; set; } = ImageFormat.Png;

        /// <summary>Encoder quality 0-100 for lossy formats. Default 90.</summary>
        public int Quality
        {
            get => _quality;
            set
            {
                if (value < 0 || value > 100)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Quality must be between 0 and 100.");
                }

                _quality = value;
            }
        }

        /// <summary>Page background. Default opaque white.</summary>
        public PdfColor Background { get; set; } = PdfColor.White;

        /// <summary>Whether annotations (form fields, comments) are drawn. Default true.</summary>
        public bool RenderAnnotations { get; set; } = true;

        /// <summary>Returns a copy of these options.</summary>
        public RenderOptions Clone() => (RenderOptions)MemberwiseClone();
    }
}
