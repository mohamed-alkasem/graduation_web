namespace GraduationProject.Services.Interfaces
{
    /// <summary>
    /// Telemetry for a single attempt at a model call. Purely observational: nothing in
    /// the evaluation pipeline reads it back, and the default implementation discards it.
    /// Exists so the live-verification harness can report latency, token usage and the
    /// model version actually served without altering how evaluation behaves.
    /// </summary>
    /// <param name="Operation">Name of the calling method, e.g. EvaluateProjectAsync.</param>
    /// <param name="Attempt">1-based attempt number within the retry loop.</param>
    /// <param name="MaxAttempts">Attempt budget for this call.</param>
    /// <param name="Succeeded">True when this attempt parsed and validated.</param>
    /// <param name="FailureReason">Why the attempt was rejected, when it was.</param>
    /// <param name="ModelVersion">
    /// The model the service actually used. Azure reports the resolved model here, which is
    /// how the deployed version can be observed rather than assumed.
    /// </param>
    /// <param name="FinishReason">
    /// "Stop" for a complete response; "Length" means the output token limit truncated it.
    /// </param>
    /// <param name="ElapsedMilliseconds">Wall-clock time for this attempt alone.</param>
    public sealed record AiCallTelemetry(
        string Operation,
        int Attempt,
        int MaxAttempts,
        bool Succeeded,
        string? FailureReason,
        string? ModelVersion,
        string? FinishReason,
        int? InputTokens,
        int? OutputTokens,
        int? TotalTokens,
        long ElapsedMilliseconds,
        /// <summary>
        /// Azure region that served the request, from the x-ms-region response header.
        /// The region is not present anywhere in configuration, so observing it here is
        /// the only way to report it as a fact rather than an assumption.
        /// </summary>
        string? Region = null);

    public interface IAiCallObserver
    {
        void Record(AiCallTelemetry telemetry);
    }

    /// <summary>Default: records nothing. Registered in Program.cs so behaviour is unchanged.</summary>
    public sealed class NullAiCallObserver : IAiCallObserver
    {
        public void Record(AiCallTelemetry telemetry) { }
    }
}
