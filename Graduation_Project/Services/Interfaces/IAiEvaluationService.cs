using GraduationProject.DTOs.AI;

namespace GraduationProject.Services.Interfaces
{
    public interface IAiEvaluationService
    {
        Task<ProjectEvaluationResultDto> EvaluateProjectAsync(string projectTitle, string projectDescription);
        Task<CvMatchResultDto> MatchCvToOpportunityAsync(string cvText, string opportunityDescription, string requiredSkills);
    }
}