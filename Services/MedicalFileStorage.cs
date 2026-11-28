namespace Clinic_Management_System.Services
{
    
    public record StoredFile(string StoredName, string OriginalName, string ContentType);

    /// <summary>
    /// Private storage for medical files. They live OUTSIDE wwwroot (App_Data/MedicalFiles) and are only ever
    /// served by a Download action that checks ownership. Attachment.FilePath = the stored (Guid) file name.
    /// </summary>
    public interface IMedicalFileStorage
    {
        /// <summary>Returns an error message, or null when the file is acceptable.</summary>
        Task<string?> ValidateAsync(IFormFile file, CancellationToken cancellationToken = default);

        Task<StoredFile> SaveAsync(IFormFile file, CancellationToken cancellationToken = default);

        /// <summary>Full path of a stored file, or null if the name escapes the folder or the file does not exist.</summary>
        string? ResolvePath(string storedName);

        void Delete(string storedName);
    }

    public class MedicalFileStorage : IMedicalFileStorage
    {
        public const int MaxFileSizeBytes = 5 * 1024 * 1024;   // 5 MB per file
        public const int MaxFilesPerUpload = 5;                // per form submit
        public const int MaxFilesPerRecord = 10;               // in total

        private static readonly Dictionary<string, string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png"
        };

        private readonly string _root;

        public MedicalFileStorage(IWebHostEnvironment environment)
        {
            _root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "App_Data", "MedicalFiles"));
        }

        public async Task<string?> ValidateAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            var name = Path.GetFileName(file.FileName);
            var extension = Path.GetExtension(name);

            if (!AllowedTypes.ContainsKey(extension))
                return $"\"{name}\": only PDF, JPG and PNG files are allowed.";

            if (file.Length == 0)
                return $"\"{name}\" is empty.";

            if (file.Length > MaxFileSizeBytes)
                return $"\"{name}\" is larger than {MaxFileSizeBytes / (1024 * 1024)} MB.";

            // The extension alone can be faked (virus.exe renamed to report.pdf): check the real file signature too
            if (!await FileSignatureValidator.HasValidSignatureAsync(file, extension, cancellationToken))
                return $"\"{name}\" is not a valid {extension.TrimStart('.').ToUpperInvariant()} file.";

            return null;
        }

        public async Task<StoredFile> SaveAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            var originalName = Path.GetFileName(file.FileName);
            var extension = Path.GetExtension(originalName).ToLowerInvariant();

            // Guid name: no collisions, and nothing from the user ends up in the path
            var storedName = $"{Guid.NewGuid():N}{extension}";

            Directory.CreateDirectory(_root);
            await using var target = new FileStream(Path.Combine(_root, storedName), FileMode.CreateNew);
            await file.CopyToAsync(target, cancellationToken);

            return new StoredFile(storedName, originalName, AllowedTypes[extension]);
        }

        public string? ResolvePath(string storedName)
        {
            if (string.IsNullOrWhiteSpace(storedName))
                return null;

            // Refuse anything that escapes the private folder ("..\..\", absolute paths)
            var fullPath = Path.GetFullPath(Path.Combine(_root, storedName));
            if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return null;

            return File.Exists(fullPath) ? fullPath : null;
        }

        public void Delete(string storedName)
        {
            var path = ResolvePath(storedName);
            if (path is null)
                return;

            try { File.Delete(path); }
            catch (IOException) { /* a leftover file is harmless; never fail the request for it */ }
        }
    }
}

