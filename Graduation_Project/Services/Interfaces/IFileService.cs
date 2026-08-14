using Microsoft.AspNetCore.Http;

namespace Graduation_Project.Services.Interfaces
{
    public interface IFileService
    {
        Task<string?> UploadFileAsync(IFormFile file, string folderName);

        /// <summary>
        /// Opens a stored file for reading, or null if it is missing or the path
        /// resolves outside the web root. Used by authorised download actions for
        /// content that must not be served as a static file.
        /// </summary>
        Stream? OpenReadIfExists(string relativePath);

        void DeleteFile(string relativePath);
    }
}