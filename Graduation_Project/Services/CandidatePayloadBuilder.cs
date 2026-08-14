using System.Text.RegularExpressions;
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
    /// 2. Textual - project titles and descriptions are free text written by the student
    ///    and may contain a repository link, an e-mail address or the student's own name.
    ///    Those are redacted from the text before it is included.
    /// </summary>
    public static class CandidatePayloadBuilder
    {
        public const string Redaction = "[REDACTED]";

        private static readonly RegexOptions Opts =
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        // Scheme-qualified URLs, protocol-relative URLs, and bare www./host-like tokens.
        private static readonly Regex UrlPattern = new(
            @"(?:[a-z][a-z0-9+.\-]*:\/\/|www\.)\S+" +
            @"|\b(?:[a-z0-9\-]+\.)+(?:com|net|org|io|dev|app|co|tr|edu|gov|me|ai)\b(?:\/\S*)?",
            Opts, TimeSpan.FromSeconds(1));

        private static readonly Regex EmailPattern = new(
            @"\b[a-z0-9._%+\-]+@[a-z0-9.\-]+\.[a-z]{2,}\b",
            Opts, TimeSpan.FromSeconds(1));

        // Loose phone matcher: optional +, then 9+ digits possibly broken by spaces,
        // dots, hyphens or parentheses.
        private static readonly Regex PhonePattern = new(
            @"\+?\d[\d\s().\-]{8,}\d",
            Opts, TimeSpan.FromSeconds(1));

        /// <summary>
        /// Builds the payload for a student. <paramref name="student"/> should have
        /// Projects, StudentSkills.Skill and User loaded; missing navigation properties
        /// simply yield less content, never identifying content.
        /// </summary>
        public static CandidateModelPayload Build(StudentProfile student)
        {
            ArgumentNullException.ThrowIfNull(student);

            // Identifiers known from the profile are redacted from free text by value,
            // in addition to the pattern-based redaction below.
            var knownIdentifiers = CollectKnownIdentifiers(student);

            var projects = (student.Projects ?? new List<Project>())
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new SanitisedProject(
                    Sanitise(p.Title, knownIdentifiers),
                    Sanitise(p.Description, knownIdentifiers)))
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

        private static List<string> CollectKnownIdentifiers(StudentProfile student)
        {
            var identifiers = new List<string>();

            void AddValue(string? value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    identifiers.Add(value.Trim());
            }

            AddValue(student.User?.FullName);
            AddValue(student.User?.Email);
            AddValue(student.User?.UserName);
            AddValue(student.User?.PhoneNumber);
            AddValue(student.University);
            AddValue(student.Faculty);
            AddValue(student.LinkedInUrl);
            AddValue(student.GitHubUrl);
            AddValue(student.PortfolioUrl);

            foreach (var project in student.Projects ?? new List<Project>())
            {
                AddValue(project.RepositoryUrl);
                AddValue(project.DemoUrl);
            }

            // Individual name tokens, so "Ada" is caught in text that never contains
            // the full "Ada Lovelace". Two-character tokens are skipped: they collide
            // with ordinary words far too often to be worth redacting.
            var fullName = student.User?.FullName;
            if (!string.IsNullOrWhiteSpace(fullName))
            {
                identifiers.AddRange(
                    fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Where(token => token.Length >= 3));
            }

            // Longest first, so "Ada Lovelace" is redacted before "Ada" can partially match.
            return identifiers
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(v => v.Length)
                .ToList();
        }

        private static string Sanitise(string? text, IReadOnlyList<string> knownIdentifiers)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var result = text;

            // Known values first - they are the most precise.
            foreach (var identifier in knownIdentifiers)
            {
                result = Regex.Replace(
                    result,
                    Regex.Escape(identifier),
                    Redaction,
                    Opts,
                    TimeSpan.FromSeconds(1));
            }

            // Then anything that merely looks like contact data or a link.
            result = EmailPattern.Replace(result, Redaction);
            result = UrlPattern.Replace(result, Redaction);
            result = PhonePattern.Replace(result, Redaction);

            return result.Trim();
        }
    }
}
