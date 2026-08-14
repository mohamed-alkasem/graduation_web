using System.Text.RegularExpressions;
using GraduationProject.Models;

namespace Graduation_Project.Services
{
    /// <summary>
    /// Removes identifying content from free text.
    ///
    /// Free-text fields written by students - project titles, project descriptions,
    /// biographies - routinely contain a repository link, an e-mail address or the
    /// author's own name. Masking structured columns while passing this text through
    /// unchanged would leak exactly what the masking is meant to protect.
    ///
    /// Used on two boundaries: the payload sent to Azure OpenAI (always), and the
    /// screening projection shown to companies (while identity is hidden).
    /// </summary>
    public static class IdentityTextScrubber
    {
        public const string Redaction = "[REDACTED]";

        private static readonly RegexOptions Opts =
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

        // Scheme-qualified URLs, protocol-relative URLs, and bare host-like tokens.
        private static readonly Regex UrlPattern = new(
            @"(?:[a-z][a-z0-9+.\-]*:\/\/|www\.)\S+" +
            @"|\b(?:[a-z0-9\-]+\.)+(?:com|net|org|io|dev|app|co|tr|edu|gov|me|ai)\b(?:\/\S*)?",
            Opts, MatchTimeout);

        private static readonly Regex EmailPattern = new(
            @"\b[a-z0-9._%+\-]+@[a-z0-9.\-]+\.[a-z]{2,}\b",
            Opts, MatchTimeout);

        // Optional +, then 9 or more digits possibly broken by spaces, dots,
        // hyphens or parentheses.
        private static readonly Regex PhonePattern = new(
            @"\+?\d[\d\s().\-]{8,}\d",
            Opts, MatchTimeout);

        /// <summary>
        /// Collects the identifying values known from a profile, longest first so that
        /// "Ada Lovelace" is redacted before the shorter "Ada" can partially match.
        /// </summary>
        public static List<string> CollectKnownIdentifiers(StudentProfile student)
        {
            ArgumentNullException.ThrowIfNull(student);

            var identifiers = new List<string>();

            void Add(string? value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    identifiers.Add(value.Trim());
            }

            Add(student.User?.FullName);
            Add(student.User?.Email);
            Add(student.User?.UserName);
            Add(student.User?.PhoneNumber);
            Add(student.LinkedInUrl);
            Add(student.GitHubUrl);
            Add(student.PortfolioUrl);

            foreach (var project in student.Projects ?? new List<Project>())
            {
                Add(project.RepositoryUrl);
                Add(project.DemoUrl);
            }

            // Individual name tokens, so "Ada" is caught in text that never contains the
            // full name. Tokens shorter than three characters are skipped: they collide
            // with ordinary words too often to be worth redacting.
            var fullName = student.User?.FullName;
            if (!string.IsNullOrWhiteSpace(fullName))
            {
                identifiers.AddRange(
                    fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Where(token => token.Length >= 3));
            }

            return identifiers
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(v => v.Length)
                .ToList();
        }

        /// <summary>
        /// Redacts known identifier values and anything shaped like an e-mail address,
        /// URL or phone number.
        /// </summary>
        public static string Scrub(string? text, IReadOnlyList<string> knownIdentifiers)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var result = text;

            // Known values first - they are the most precise.
            foreach (var identifier in knownIdentifiers)
            {
                result = Regex.Replace(
                    result, Regex.Escape(identifier), Redaction, Opts, MatchTimeout);
            }

            result = EmailPattern.Replace(result, Redaction);
            result = UrlPattern.Replace(result, Redaction);
            result = PhonePattern.Replace(result, Redaction);

            return result.Trim();
        }
    }
}
