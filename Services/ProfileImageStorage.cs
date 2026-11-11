namespace Clinic_Management_System.Services
{
    public interface IProfileImageStorage
    {
        Task<string?> ValidateAsync(IFormFile file, CancellationToken cancellationToken = default);
        Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default);
        void Delete(string? webPath);
    }

    public class ProfileImageStorage : IProfileImageStorage
    {
        public const int MaxFileSizeBytes = 2 * 1024 * 1024;
        private const string WebPrefix = "/images/profiles/";

        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png"
        };

        private readonly string _folder;

        public ProfileImageStorage(IWebHostEnvironment environment)
        {
            _folder = Path.GetFullPath(Path.Combine(environment.WebRootPath, "images", "profiles"));
        }

        public async Task<string?> ValidateAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            var name = Path.GetFileName(file.FileName);
            var extension = Path.GetExtension(name);

            if (!AllowedExtensions.Contains(extension))
                return "The picture must be a JPG or PNG image.";

            if (file.Length == 0)
                return "The picture file is empty.";

            if (file.Length > MaxFileSizeBytes)
                return $"The picture is larger than {MaxFileSizeBytes / (1024 * 1024)} MB.";

            // The extension alone can be faked: check the real file signature as well
            if (!await HasValidSignatureAsync(file, extension, cancellationToken))
                return "The file is not a valid JPG or PNG image.";

            return null;
        }

        public async Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            var extension = Path.GetExtension(Path.GetFileName(file.FileName)).ToLowerInvariant();
            var fileName = $"{Guid.NewGuid():N}{extension}";   // nothing from the user ends up in the path

            Directory.CreateDirectory(_folder);
            await using var target = new FileStream(Path.Combine(_folder, fileName), FileMode.CreateNew);
            await file.CopyToAsync(target, cancellationToken);

            return WebPrefix + fileName;
        }

        public void Delete(string? webPath)
        {
            if (string.IsNullOrWhiteSpace(webPath) || !webPath.StartsWith(WebPrefix, StringComparison.OrdinalIgnoreCase))
                return;

            // GetFileName keeps only the last segment, so "..\.." tricks can't leave the folder
            var fullPath = Path.GetFullPath(Path.Combine(_folder, Path.GetFileName(webPath)));
            if (!fullPath.StartsWith(_folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return;

            try
            {
                if (File.Exists(fullPath))
                    File.Delete(fullPath);
            }
            catch (IOException) { /* a leftover picture is harmless; never fail the request for it */ }
        }

        private static async Task<bool> HasValidSignatureAsync(IFormFile file, string extension, CancellationToken cancellationToken)
        {
            var header = new byte[8];
            int read;
            await using (var stream = file.OpenReadStream())
            {
                read = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
            }

            return extension.ToLowerInvariant() switch
            {
                ".png" => read >= 8 && header.SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
                ".jpg" or ".jpeg" => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                _ => false
            };
        }
    }
}