namespace GraduationProject.DTOs.AI
{
    /// <summary>
    /// Outcome of a model call. Exists so that a failure is distinguishable from a
    /// genuine low score: before this, both returned 0, which was indistinguishable
    /// from a real evaluation of zero once written to the database.
    /// Callers and views must treat anything other than <see cref="Success"/> as
    /// "not evaluated", never as a score.
    /// </summary>
    public enum AiEvaluationStatus
    {
        /// <summary>The model returned a well-formed, in-range result.</summary>
        Success = 0,

        /// <summary>
        /// The model was reachable but its output never satisfied the schema:
        /// unparseable JSON, a missing required field, or a score outside 0-100,
        /// on every attempt including retries.
        /// </summary>
        SchemaFailure = 1,

        /// <summary>
        /// The call itself failed - configuration error, network failure, timeout,
        /// authentication rejection, or rate limiting that outlasted the retries.
        /// </summary>
        ServiceError = 2
    }
}
