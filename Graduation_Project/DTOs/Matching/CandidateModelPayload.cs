using System.Text;

namespace GraduationProject.DTOs.Matching
{
    /// <summary>
    /// A single project, stripped of anything identifying.
    /// </summary>
    public sealed record SanitisedProject(string Title, string Description);

    /// <summary>
    /// The ONLY candidate-derived structure that is allowed to reach Azure OpenAI.
    ///
    /// It carries project titles, project descriptions and skill tags, and nothing else.
    /// There is deliberately no property for full name, e-mail, phone, date of birth,
    /// gender, nationality, photo, institution name, or any profile / repository URL --
    /// those fields cannot be represented here, so they cannot be sent by accident.
    ///
    /// This is a property of the integration boundary and applies to every application,
    /// not only to those marked as blind.
    /// </summary>
    public sealed class CandidateModelPayload
    {
        public IReadOnlyList<SanitisedProject> Projects { get; init; } = Array.Empty<SanitisedProject>();

        /// <summary>
        /// Declared skill tags. In this schema the technology stack is not a separate
        /// column; it is expressed through these tags and through the project description.
        /// </summary>
        public IReadOnlyList<string> SkillTags { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Renders the payload as the text sent to the model. Only the fields above
        /// appear in the output.
        /// </summary>
        public string ToPromptText()
        {
            var sb = new StringBuilder();

            sb.AppendLine("Skill Tags:");
            sb.AppendLine(SkillTags.Count > 0 ? string.Join(", ", SkillTags) : "(none declared)");
            sb.AppendLine();

            sb.AppendLine("Projects:");

            if (Projects.Count == 0)
            {
                sb.AppendLine("(no projects)");
                return sb.ToString().Trim();
            }

            for (var i = 0; i < Projects.Count; i++)
            {
                sb.AppendLine($"--- Project {i + 1} ---");
                sb.AppendLine($"Title: {Projects[i].Title}");
                sb.AppendLine($"Description: {Projects[i].Description}");
                sb.AppendLine();
            }

            return sb.ToString().Trim();
        }
    }
}
