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

            var knownIdentifiers = IdentityTextScrubber.CollectKnownIdentifiers(student);

            // The institution is not an identifier of the individual, but it narrows a
            // candidate down sharply and has no bearing on skill extraction, so it is
            // scrubbed from free text too.
            var identifiersForText = knownIdentifiers
                .Concat(new[] { student.University, student.Faculty }
                    .Where(v => !string.IsNullOrWhiteSpace(v))
                    .Select(v => v.Trim()))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(v => v.Length)
                .ToList();

            var projects = (student.Projects ?? new List<Project>())
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new SanitisedProject(
                    IdentityTextScrubber.Scrub(p.Title, identifiersForText),
                    IdentityTextScrubber.Scrub(p.Description, identifiersForText)))
                .ToList();

            var skillTags = (student.StudentSkills ?? new List<StudentSkill>())
                .Select(ss => ss.Skill?.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new CandidateModelPayload
            {
                Projects = projects,
                SkillTags = skillTags
            };
        }
    }
}
