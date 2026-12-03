using System;

namespace FreePdf
{
    /// <summary>Thrown when data is not a readable PDF.</summary>
    public class PdfFormatException : Exception
    {
        /// <summary>Creates the exception.</summary>
        public PdfFormatException(string message)
            : base(message)
        {
        }

        /// <summary>Creates the exception with an inner exception.</summary>
        public PdfFormatException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    /// <summary>Thrown when a PDF is encrypted and the password is missing or wrong.</summary>
    public class PdfPasswordException : PdfFormatException
    {
        /// <summary>Creates the exception.</summary>
        public PdfPasswordException(string message)
            : base(message)
        {
        }
    }
}
