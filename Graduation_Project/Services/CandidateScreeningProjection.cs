using GraduationProject.DTOs.Screening;
using GraduationProject.Models;

namespace Graduation_Project.Services
{
    /// <summary>
    /// The single place where candidate data is shaped for a company to view.
    ///
    /// Masking used to be hand-written per controller: three fields in two of four
    /// endpoints, with the fourth (student search) applying none at all. Every new
    /// endpoint had to remember to reimplement it, and one did not.
    ///
    /// Now every screening surface calls this projection, and
    /// <see cref="CandidateScreeningDto"/> cannot be constructed anywhere else, so a
    /// controller that "forgets to mask" cannot compile.
    /// </summary>
    public static class CandidateScreeningProjection
    {
        public const string AnonymousDisplayName = "Anonim Aday";

        /// <summary>
        /// An application is in the blind stage when the candidate applied anonymously
        /// and has not yet chosen to reveal their identity.
        /// </summary>
        public static bool IsInBlindStage(Application application)
        {
            ArgumentNullException.ThrowIfNull(application);
            return application.IsBlindApplication && !application.IsIdentityRevealed;
        }

        /// <summary>
        /// Projects a candidate in the context of an application (the applicant-profile
        /// and applicant-list surfaces). Masking follows the application's blind stage.
        /// </summary>
        public static CandidateScreeningDto FromApplication(Application application, StudentProfile student)
        {
            ArgumentNullException.ThrowIfNull(application);
            ArgumentNullException.ThrowIfNull(student);

            var hide = IsInBlindStage(application);

            return Build(
                student,
                hideIdentity: hide,
                application: application);
        }

        /// <summary>
        /// Projects a candidate outside any application (the student-search surface).
        ///
        /// <paramref name="hideIdentity"/> must be true when the viewer has any blind
        /// application from this candidate: otherwise a company could look up the
        /// anonymous applicant by university and skills and read the unmasked profile,
        /// which is exactly the bypass that existed before.
        /// </summary>
        public static CandidateScreeningDto FromProfile(StudentProfile student, bool hideIdentity)
        {
            ArgumentNullException.ThrowIfNull(student);
            return Build(student, hideIdentity, application: null);
        }

        private static CandidateScreeningDto Build(
            StudentProfile student,
            bool hideIdentity,
            Application? application)
        {
            // Free text is scrubbed only while hidden; once identity is revealed there
            // is nothing left to protect and the company should see the original text.
            var identifiers = hideIdentity
                ? IdentityTextScrubber.CollectKnownIdentifiers(student)
                : new List<string>();

            string? Text(string? value) =>
                hideIdentity ? IdentityTextScrubber.Scrub(value, identifiers) : value;

            var projects = (student.Projects ?? new List<Project>())
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new ScreeningProjectDto
                {
                    Id = p.Id,
                    Title = Text(p.Title) ?? string.Empty,

                    // Withheld entirely while blind rather than scrubbed. The scrubber
                    // catches known values and things shaped like contact details; it
                    // cannot catch "my father's shop" or a turn of phrase.
                    Description = hideIdentity ? null : p.Description,

                    // A repository URL names its owner as directly as a name does.
                    RepositoryUrl = hideIdentity ? null : p.RepositoryUrl,
                    DemoUrl = hideIdentity ? null : p.DemoUrl,

                    EvaluationScore = p.EvaluationStatus == ProjectEvaluationStatus.Evaluated
                        ? p.ProjectEvaluation?.Score
                        : null,
                    StrengthPoints = p.ProjectEvaluation?.StrengthPoints,
                    WeaknessPoints = p.ProjectEvaluation?.WeaknessPoints,
                    ImprovementSuggestions = p.ProjectEvaluation?.ImprovementSuggestions,
                    CreatedAt = p.CreatedAt
                })
                .ToList();

            var skills = (student.StudentSkills ?? new List<StudentSkill>())
                .Select(ss => ss.Skill?.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new CandidateScreeningDto
            {
                StudentProfileId = student.Id,

                IsIdentityHidden = hideIdentity,
                IsBlindApplication = application?.IsBlindApplication ?? false,
                IsIdentityRevealed = application?.IsIdentityRevealed ?? false,

                DisplayName = hideIdentity
                    ? AnonymousDisplayName
                    : (student.User?.FullName ?? string.Empty),

                FullName = hideIdentity ? null : student.User?.FullName,
                Email = hideIdentity ? null : student.User?.Email,
                PhoneNumber = hideIdentity ? null : student.User?.PhoneNumber,
                LinkedInUrl = hideIdentity ? null : student.LinkedInUrl,
                GitHubUrl = hideIdentity ? null : student.GitHubUrl,
                PortfolioUrl = hideIdentity ? null : student.PortfolioUrl,

                // Institution and degree are withheld while blind. They used to be
                // returned in full, which meant a company could identify an anonymous
                // applicant from university + faculty + major + year in any realistically
                // sized cohort - name-blinding without unlinkability.
                University = hideIdentity ? null : student.University,
                Faculty = hideIdentity ? null : student.Faculty,
                Major = hideIdentity ? null : student.Major,
                AcademicYear = hideIdentity ? null : student.AcademicYear,
                Bio = hideIdentity ? null : student.Bio,

                Skills = skills,
                Projects = projects,

                // The CV is the candidate's own document and carries their name in full.
                // It is never reachable while identity is hidden.
                IsCvAccessible = application is not null
                                 && !hideIdentity
                                 && !string.IsNullOrWhiteSpace(application.CvFilePath),

                ApplicationId = application?.Id,
                OpportunityId = application?.OpportunityId,
                Status = application?.Status,
                MatchPercentage = application?.MatchPercentage,
                TechnicalSkillFitScore = application?.TechnicalSkillFitScore,
                ProjectQualityScore = application?.ProjectQualityScore,
                DomainRelevanceScore = application?.DomainRelevanceScore,
                MatchStatus = application?.MatchStatus,
                MatchSummary = application?.MatchSummary,
                UnmeasurableComponents = string.IsNullOrWhiteSpace(application?.UnmeasurableComponents)
                    ? Array.Empty<string>()
                    : application!.UnmeasurableComponents!
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            };
        }
    }
}
