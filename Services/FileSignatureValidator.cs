namespace Clinic_Management_System.Services
{
    public class FileSignatureValidator
    {
        private static readonly byte[] PdfSignature = [0x25, 0x50, 0x44, 0x46, 0x2D];                    // %PDF-
        private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];  // PNG
        private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];                               // JPG / JPEG

        public static async Task<bool> HasValidSignatureAsync(
            IFormFile file,
            string extension,
            CancellationToken cancellationToken = default)
        {
            var expected = extension.ToLowerInvariant() switch
            {
                ".pdf" => PdfSignature,
                ".png" => PngSignature,
                ".jpg" or ".jpeg" => JpegSignature,
                _ => null
            };

            if (expected is null)
                return false;

            var header = new byte[expected.Length];
            int read;
            await using (var stream = file.OpenReadStream())
            {
                read = await stream.ReadAtLeastAsync(
                    header,
                    expected.Length,
                    throwOnEndOfStream: false,
                    cancellationToken: cancellationToken);
            }

            return read >= expected.Length && header.AsSpan().SequenceEqual(expected);
        }
    }
}
