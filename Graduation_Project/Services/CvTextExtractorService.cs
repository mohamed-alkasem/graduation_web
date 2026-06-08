using System.Text;
using Graduation_Project.Services.Interfaces;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Graduation_Project.Services
{
    public class CvTextExtractorService : ICvTextExtractorService
    {
        private readonly ILogger<CvTextExtractorService> _logger;

        public CvTextExtractorService(ILogger<CvTextExtractorService> logger)
        {
            _logger = logger;
        }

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

            if (extension == ".pdf")
            {
                return await ExtractFromPdfAsync(cvFile);
            }

            _logger.LogWarning("Unsupported CV file type: {Extension}", extension);
            return string.Empty;
        }

        private async Task<string> ExtractFromPdfAsync(IFormFile cvFile)
        {
            try
            {
                using var ms = new MemoryStream();
                await cvFile.CopyToAsync(ms);
                var bytes = ms.ToArray();

                using var document = PdfDocument.Open(bytes);

                var sb = new StringBuilder();

                foreach (var page in document.GetPages())
                {
                    var words = page.GetWords();
                    sb.AppendLine(string.Join(" ", words.Select(w => w.Text)));
                }

                var text = sb.ToString().Trim();

                if (string.IsNullOrWhiteSpace(text))
                {
                    _logger.LogWarning("PDF text extraction returned empty result for file: {FileName}", cvFile.FileName);
                }

                return text;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to extract text from PDF: {FileName}", cvFile.FileName);
                return string.Empty;
            }
        }
    }
}
