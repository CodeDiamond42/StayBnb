namespace StayBnb.Services
{
    // Saves property images (public, in wwwroot) and guest ID documents (private, in App_Data)
    public class FileService
    {
        private const long MaxFileSize = 5 * 1024 * 1024; // 5 MB

        private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
        private static readonly string[] DocumentExtensions = { ".jpg", ".jpeg", ".png", ".pdf" };

        private readonly IWebHostEnvironment _environment;

        public FileService(IWebHostEnvironment environment)
        {
            _environment = environment;
        }

        // Folder for property photos: wwwroot/uploads/properties (anyone can view them)
        private string PropertyImageFolder => Path.Combine(_environment.WebRootPath, "uploads", "properties");

        // Folder for IDs and passports: App_Data/guest-documents (NOT reachable by URL)
        private string GuestDocumentFolder => Path.Combine(_environment.ContentRootPath, "App_Data", "guest-documents");

        // Validation (returns an error message, or null if the file is fine)

        public string? ValidateImage(IFormFile? file) => Validate(file, ImageExtensions, "JPG, PNG or WEBP image");

        public string? ValidateDocument(IFormFile? file) => Validate(file, DocumentExtensions, "JPG, PNG or PDF file");

        private static string? Validate(IFormFile? file, string[] allowedExtensions, string description)
        {
            if (file == null || file.Length == 0)
            {
                return "Please choose a file to upload.";
            }

            if (file.Length > MaxFileSize)
            {
                return $"\"{file.FileName}\" is larger than 5 MB.";
            }

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowedExtensions.Contains(extension))
            {
                return $"\"{file.FileName}\" must be a {description}.";
            }

            return null;
        }

        // Property images

        /// <summary>Saves the image and returns its URL, e.g. "/uploads/properties/abc123.jpg".</summary>
        public async Task<string> SavePropertyImageAsync(IFormFile file)
        {
            var error = ValidateImage(file);
            if (error != null)
            {
                throw new InvalidOperationException(error);
            }

            Directory.CreateDirectory(PropertyImageFolder);

            var fileName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
            var fullPath = Path.Combine(PropertyImageFolder, fileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            return $"/uploads/properties/{fileName}";
        }

        public void DeletePropertyImage(string imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
            {
                return;
            }

            // Only the file name is used, so a URL can never point outside the uploads folder
            var fullPath = Path.Combine(PropertyImageFolder, Path.GetFileName(imageUrl));

            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }

        // Guest documents

        /// <summary>Saves the document privately and returns the stored file name.</summary>
        public async Task<string> SaveGuestDocumentAsync(IFormFile file)
        {
            var error = ValidateDocument(file);
            if (error != null)
            {
                throw new InvalidOperationException(error);
            }

            Directory.CreateDirectory(GuestDocumentFolder);

            var fileName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
            var fullPath = Path.Combine(GuestDocumentFolder, fileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            return fileName;
        }

        /// <summary>Full path of a stored document, or null if it doesn't exist. Used by the host's "view document" action.</summary>
        public string? GetGuestDocumentPath(string fileName)
        {
            var fullPath = Path.Combine(GuestDocumentFolder, Path.GetFileName(fileName));
            return File.Exists(fullPath) ? fullPath : null;
        }

        public static string GetContentType(string fileName)
        {
            return Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            };
        }
    }
}