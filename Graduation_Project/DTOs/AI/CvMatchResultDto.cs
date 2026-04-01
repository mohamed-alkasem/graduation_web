namespace GraduationProject.DTOs.AI
{
    public class CvMatchResultDto
    {
        public decimal MatchPercentage { get; set; }
        public string Summary { get; set; } = string.Empty;
        public string RawResponse { get; set; } = string.Empty;
    }
}