using Microsoft.AspNetCore.Http;

namespace Graduation_Project.Services.Interfaces
{
    public interface ICvTextExtractorService
    {
        Task<string> ExtractTextAsync(IFormFile cvFile);
    }
}