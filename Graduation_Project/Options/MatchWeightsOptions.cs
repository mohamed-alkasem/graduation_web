namespace GraduationProject.Options
{
    /// <summary>
    /// Weights of the three components of the candidate-posting match score.
    /// Configured in appsettings.json under "Matching:Weights" and validated at startup
    /// to sum to 1.0. There are no weighting constants anywhere in the code.
    ///
    /// Education and soft skills are deliberately absent: the schema has no verified
    /// education entity and no soft-skill data at all, so they cannot be scored honestly.
    /// </summary>
    public class MatchWeightsOptions
    {
        public const string SectionName = "Matching:Weights";

        /// <summary>Overlap between the posting's required skills and skills evidenced by the student's projects.</summary>
        public double TechnicalSkillFit { get; set; } = 0.45;

        /// <summary>Aggregated AI project-evaluation scores across the student's evaluated projects.</summary>
        public double ProjectQuality { get; set; } = 0.35;

        /// <summary>Overlap between the posting's domain and the domains of the student's projects.</summary>
        public double DomainRelevance { get; set; } = 0.20;

        public double Sum() => TechnicalSkillFit + ProjectQuality + DomainRelevance;

        /// <summary>
        /// Tolerance accommodates binary floating-point representation of decimal
        /// weights such as 0.45; it is not a licence for weights that do not add up.
        /// </summary>
        public const double SumTolerance = 1e-6;

        public bool SumsToOne() => Math.Abs(Sum() - 1.0) < SumTolerance;

        /// <summary>
        /// Throws if the configured weights are unusable. Called at startup so a
        /// misconfiguration fails immediately rather than silently skewing every score.
        /// </summary>
        public void Validate()
        {
            if (TechnicalSkillFit < 0 || ProjectQuality < 0 || DomainRelevance < 0)
            {
                throw new InvalidOperationException(
                    $"{SectionName}: weights must not be negative " +
                    $"(TechnicalSkillFit={TechnicalSkillFit}, ProjectQuality={ProjectQuality}, " +
                    $"DomainRelevance={DomainRelevance}).");
            }

            if (!SumsToOne())
            {
                throw new InvalidOperationException(
                    $"{SectionName}: weights must sum to 1.0 but sum to {Sum()} " +
                    $"(TechnicalSkillFit={TechnicalSkillFit}, ProjectQuality={ProjectQuality}, " +
                    $"DomainRelevance={DomainRelevance}).");
            }
        }
    }
}
