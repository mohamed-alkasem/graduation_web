using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Graduation_Project.Migrations
{
    /// <inheritdoc />
    public partial class MarkLegacyMatchScoresNotEvaluated : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Applications scored before the three-component calculator carry a
            // percentage that the language model returned directly. That method no
            // longer exists, the number is on a different and incomparable basis, and
            // a stored 0 is indistinguishable between a genuine zero and a failed call
            // -- which is precisely the conflation this revision removes.
            //
            // The previous migration defaulted MatchStatus to 0 (Success), so those rows
            // would render as current three-component scores. Mark them not evaluated
            // instead: a legacy row is one with a status of Success but no component
            // scores, which the new code never produces.
            //
            // MatchPercentage is deliberately left in place rather than deleted. The
            // status alone stops it being displayed (IsMatchEvaluated requires Success),
            // so the historical value is preserved without being presented as current.
            migrationBuilder.Sql("""
                UPDATE Applications
                SET MatchStatus = 2  -- AiEvaluationStatus.ServiceError ("not evaluated")
                WHERE MatchStatus = 0
                  AND TechnicalSkillFitScore IS NULL
                  AND ProjectQualityScore IS NULL
                  AND DomainRelevanceScore IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Restores the previous state: those rows were all Success before this ran.
            migrationBuilder.Sql("""
                UPDATE Applications
                SET MatchStatus = 0
                WHERE MatchStatus = 2
                  AND TechnicalSkillFitScore IS NULL
                  AND ProjectQualityScore IS NULL
                  AND DomainRelevanceScore IS NULL;
                """);
        }
    }
}
