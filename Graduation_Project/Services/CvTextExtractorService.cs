using System.Text;
using Graduation_Project.Services.Interfaces;

namespace Graduation_Project.Services
{
    public class CvTextExtractorService : ICvTextExtractorService
    {
        public async Task<string> ExtractTextAsync(IFormFile cvFile)
        {
            if (cvFile is null || cvFile.Length == 0)
                return string.Empty;

            var extension = Path.GetExtension(cvFile.FileName).ToLowerInvariant();

            if (extension == ".txt")
            {
                await using var stream = cvFile.OpenReadStream();
                using var reader = new StreamReader(stream, Encoding.UTF8);
                return await reader.ReadToEndAsync();
            }

            return $"CV uploaded: {cvFile.FileName}. Text extraction for {extension} will be implemented later.";
        }
    }
}