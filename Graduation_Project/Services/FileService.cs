using Graduation_Project.Services.Interfaces;

namespace Graduation_Project.Services
{
    public class FileService : IFileService
    {
        private readonly IWebHostEnvironment _environment;

        public FileService(IWebHostEnvironment environment)
        {
            _environment = environment;
        }

        public async Task<string?> UploadFileAsync(IFormFile file, string folderName)
        {
            if (file is null || file.Length == 0)
                return null;

            var uploadsRoot = Path.Combine(_environment.WebRootPath, "uploads", folderName);
            Directory.CreateDirectory(uploadsRoot);

            var extension = Path.GetExtension(file.FileName);
            var fileName = $"{Guid.NewGuid()}{extension}";
            var fullPath = Path.Combine(uploadsRoot, fileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            return $"/uploads/{folderName}/{fileName}";
        }

        /// <summary>
        /// Opens a stored file for reading, or returns null if it does not exist.
        /// The path is resolved and verified to stay inside the web root so a stored
        /// value containing traversal segments cannot reach other parts of the disk.
        /// </summary>
        public Stream? OpenReadIfExists(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return null;

            var cleanedPath = relativePath.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
            var webRoot = Path.GetFullPath(_environment.WebRootPath);
            var fullPath = Path.GetFullPath(Path.Combine(webRoot, cleanedPath));

            if (!fullPath.StartsWith(webRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return null;

            if (!File.Exists(fullPath))
                return null;

            return new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        }

        public void DeleteFile(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return;

            var cleanedPath = relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.Combine(_environment.WebRootPath, cleanedPath);

            if (File.Exists(fullPath))
                File.Delete(fullPath);
        }
    }
}