using GraduationProject.DTOs.Matching;
using GraduationProject.Models;

namespace Graduation_Project.Services
{
    /// <summary>
    /// Builds the sanitised <see cref="CandidateModelPayload"/> that is the only
    /// candidate-derived data permitted to leave the system for Azure OpenAI.
    ///
    /// Two independent protections are applied:
    ///
    /// 1. Structural - the payload type has no field for identifying data, so name,
    ///    e-mail, phone, institution and profile URLs are simply not carried.
    /// 2. Textual - project titles and descriptions are free text and may contain a
    ///    repository link, an e-mail address or the student's own name; those are
    ///    scrubbed by <see cref="IdentityTextScrubber"/> before inclusion.
    ///
    /// This applies to every application, blind or not: it is a property of the
    /// integration boundary, not a per-request setting.
    /// </summary>
    public static class CandidatePayloadBuilder
    {
        public static CandidateModelPayload Build(StudentProfile student)
        {
            ArgumentNullException.ThrowIfNull(student);

            var identifiersForText = IdentityTextScrubber.CollectModelBoundaryIdentifiers(student);

            // Scrub first, then truncate: truncating first could cut a name in half and
            // leave a fragment the scrubber no longer recognises.
            var projects = (student.Projects ?? new List<Project>())
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new SanitisedProject(
                    PromptText.TruncateDescription(
                        IdentityTextScrubber.Scrub(p.Title, identifiersForText)),
                    PromptText.TruncateDescription(
                        IdentityTextScrubber.Scrub(p.Description, identifiersForText))))
                .ToList();

            return new CandidateModelPayload
            {
                Projects = projects
            };
        }

        /// <summary>
        /// The skill tags the student declared on their profile. These are claims, not
        /// evidence: they are not sent to the model and do not count towards skill fit.
        /// They are reported to the employer separately, as declared but not evidenced.
        /// </summary>
        public static List<string> DeclaredSkills(StudentProfile student)
        {
            ArgumentNullException.ThrowIfNull(student);

            return (student.StudentSkills ?? new List<StudentSkill>())
                .Select(ss => ss.Skill?.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
