namespace Otlob.API.Helpers
{
    // Identifies an uploaded image from its first bytes rather than trusting the file name or content type.
    public static class ImageFileInspector
    {
        public const long MaxBytes = 5 * 1024 * 1024;

        public static async Task<string?> DetectExtensionAsync(Stream stream)
        {
            var header = new byte[12];
            var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
            stream.Position = 0;

            if (read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
                return ".jpg";
            if (read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
                return ".png";
            if (read >= 6 && (Encoding.ASCII.GetString(header, 0, 6) is "GIF87a" or "GIF89a"))
                return ".gif";
            if (read >= 12 && Encoding.ASCII.GetString(header, 0, 4) == "RIFF" && Encoding.ASCII.GetString(header, 8, 4) == "WEBP")
                return ".webp";

            return null;
        }
    }
}
