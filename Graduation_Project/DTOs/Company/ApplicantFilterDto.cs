namespace Graduation_Project.DTOs.Company
{
    public class ApplicantFilterDto
    {
        public int? MinScore { get; set; }
        public int? MaxScore { get; set; }

        public int? MinMatch { get; set; }

        public string? Major { get; set; }

        public bool? IsBlind { get; set; }
    }
}