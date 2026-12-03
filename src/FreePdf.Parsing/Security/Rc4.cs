namespace FreePdf.Parsing.Security
{
    /// <summary>RC4 stream cipher (used by PDF's older encryption). Encryption and decryption are the same operation.</summary>
    internal static class Rc4
    {
        public static byte[] Apply(byte[] key, byte[] data) => Apply(key, data, 0, data.Length);

        public static byte[] Apply(byte[] key, byte[] data, int offset, int count)
        {
            var s = new byte[256];
            for (var i = 0; i < 256; i++)
            {
                s[i] = (byte)i;
            }

            for (int i = 0, j = 0; i < 256; i++)
            {
                j = (j + s[i] + key[i % key.Length]) & 0xFF;
                (s[i], s[j]) = (s[j], s[i]);
            }

            var result = new byte[count];
            for (int n = 0, i = 0, j = 0; n < count; n++)
            {
                i = (i + 1) & 0xFF;
                j = (j + s[i]) & 0xFF;
                (s[i], s[j]) = (s[j], s[i]);
                result[n] = (byte)(data[offset + n] ^ s[(s[i] + s[j]) & 0xFF]);
            }

            return result;
        }
    }
}
