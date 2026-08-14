namespace GraduationProject.Options
{
    /// <summary>
    /// Azure OpenAI connection and inference parameters.
    /// Every inference parameter is set explicitly in appsettings.json rather than left to
    /// the client library's defaults, so the values actually in use can be reported.
    /// </summary>
    public class AzureOpenAiOptions
    {
        public const string SectionName = "AzureOpenAI";

        public string Endpoint { get; set; } = string.Empty;

        /// <summary>Supplied via User Secrets or environment variables, never appsettings.json.</summary>
        public string ApiKey { get; set; } = string.Empty;

        public string DeploymentName { get; set; } = string.Empty;

        /// <summary>Sampling temperature. Low values keep scoring reproducible.</summary>
        public double Temperature { get; set; } = 0.2;

        /// <summary>Upper bound on tokens generated per completion.</summary>
        public int MaxOutputTokens { get; set; } = 800;

        /// <summary>
        /// Application-level retries per model call, on top of the first attempt.
        /// Retries fire on unparseable JSON, a missing required field, or an
        /// out-of-range numeric score. 2 means at most 3 attempts.
        /// </summary>
        public int MaxRetries { get; set; } = 2;

        /// <summary>Per-request network timeout applied to the Azure client.</summary>
        public int TimeoutSeconds { get; set; } = 30;
    }
}
