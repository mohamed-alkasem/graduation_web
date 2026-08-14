using GraduationProject.DTOs.AI;

namespace GraduationProject.Services.Interfaces
{
    public interface IAiEvaluationService
    {
        /// <summary>
        /// Assesses project quality from free text. Feeds the ProjectQuality component
        /// of the match score.
        /// </summary>
        Task<ProjectEvaluationResultDto> EvaluateProjectAsync(string projectTitle, string projectDescription);

        /// <summary>
        /// Extracts skill and domain tags from free text. Used for both the candidate's
        /// sanitised project text and the posting text; the overlap between the two is
        /// computed in C#, not by the model.
        /// </summary>
        Task<SkillTagExtractionResultDto> ExtractSkillsAndDomainsAsync(string text);
    }
}
