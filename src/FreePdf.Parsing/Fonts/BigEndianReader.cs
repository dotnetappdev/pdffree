namespace FreePdf.Parsing.Fonts
{
    internal static class BigEndian
    {
        public static int U8(byte[] d, int o) => o >= 0 && o < d.Length ? d[o] : 0;

        public static int U16(byte[] d, int o) => o >= 0 && o + 1 < d.Length ? (d[o] << 8) | d[o + 1] : 0;

        public static int S16(byte[] d, int o) => (short)U16(d, o);

        public static uint U32(byte[] d, int o) => o >= 0 && o + 3 < d.Length ? ((uint)d[o] << 24) | ((uint)d[o + 1] << 16) | ((uint)d[o + 2] << 8) | d[o + 3] : 0;

        public static int Tag(byte[] d, int o) => (int)U32(d, o);

        public static int MakeTag(string s) => (s[0] << 24) | (s[1] << 16) | (s[2] << 8) | s[3];
    }
}
