namespace FSO.Common.Utils
{
    public static class ImageUtils
    {
        public static byte[] PngHeader = [
            0x89,
            0x50, 0x4E, 0x47, // PNG
            0x0D, 0x0A,
            0x1A,
            0x0A
            ];

        public static bool IsPNG(byte[] data)
        {
            return data.Length >= PngHeader.Length && new Span<byte>(data).Slice(0, PngHeader.Length).SequenceEqual(PngHeader);
        }
    }
}
