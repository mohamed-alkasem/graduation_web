using Microsoft.AspNetCore.Http;

namespace Graduation_Project.Services.Interfaces
{
    public interface IFileService
    {
        Task<string?> UploadFileAsync(IFormFile file, string folderName);
        void DeleteFile(string relativePath);
    }
}