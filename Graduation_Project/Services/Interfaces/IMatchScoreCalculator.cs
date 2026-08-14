using GraduationProject.DTOs.Matching;
using GraduationProject.Models;

namespace GraduationProject.Services.Interfaces
{
    public interface IMatchScoreCalculator
    {
        /// <summary>
        /// Computes the three-component weighted match score between a candidate and a
        /// posting. The model is used only to extract skill and domain tags from free
        /// text; all arithmetic happens in C#.
        /// </summary>
        Task<MatchScoreBreakdownDto> CalculateAsync(StudentProfile student, Opportunity opportunity);
    }
}
