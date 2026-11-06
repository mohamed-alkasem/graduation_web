namespace Graduation_Project.Services
{
    /// <summary>
    /// Bounds on the free text that may be placed in a prompt.
    ///
    /// Project descriptions are student-written and unbounded in the schema
    /// (<c>nvarchar(max)</c>). Without a cap, a long description inflates the prompt
    /// without limit while only the completion is capped, so the cost of a single
    /// evaluation is set by whatever the student pasted in.
    ///
    /// Applied at both integration boundaries - the project-evaluation call and the
    /// candidate payload used for matching - so no call site can bypass it.
    /// </summary>
    public static class PromptText
    {
        /// <summary>Maximum characters of a single description sent to the model.</summary>
        public const int MaxDescriptionChars = 4000;

        /// <summary>
        /// Returns the text cut to <see cref="MaxDescriptionChars"/> characters.
        /// Truncation is silent by design: the model is given less context, which is a
        /// weaker evaluation, not a failed one.
        /// </summary>
        public static string TruncateDescription(string? text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text.Length <= MaxDescriptionChars
                ? text
                : text[..MaxDescriptionChars];
        }
    }
}
