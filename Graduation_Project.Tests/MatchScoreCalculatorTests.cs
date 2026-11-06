using Graduation_Project.Services;
using GraduationProject.Options;
using Xunit;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// Phase 4: the weighted total is computed in C# and must be reproducible.
    /// </summary>
    public class MatchScoreCalculatorTests
    {
        private static MatchWeightsOptions Weights() => new()
        {
            TechnicalSkillFit = 0.45,
            ProjectQuality = 0.35,
            DomainRelevance = 0.20
        };

        /// <summary>
        /// The required assertion: known component inputs produce the expected total.
        /// 80*0.45 + 60*0.35 + 50*0.20 = 36 + 21 + 10 = 67.
        /// </summary>
        [Fact]
        public void Known_components_produce_the_expected_weighted_total()
        {
            var breakdown = MatchScoreCalculator.BuildBreakdown(
                technicalSkillFit: 80m,
                projectQuality: 60m,
                domainRelevance: 50m,
                weights: Weights());

            Assert.Equal(67m, breakdown.WeightedTotal);
        }

        [Theory]
        // technical, quality, domain, expected
        [InlineData(100, 100, 100, 100)]
        [InlineData(0, 0, 0, 0)]
        [InlineData(100, 0, 0, 45)]
        [InlineData(0, 100, 0, 35)]
        [InlineData(0, 0, 100, 20)]
        [InlineData(50, 50, 50, 50)]
        [InlineData(90, 40, 10, 56.5)]
        public void Weighted_total_matches_the_arithmetic(
            decimal technical, decimal quality, decimal domain, decimal expected)
        {
            var breakdown = MatchScoreCalculator.BuildBreakdown(technical, quality, domain, Weights());

            Assert.Equal(expected, breakdown.WeightedTotal);
        }

        /// <summary>
        /// The required assertion: the components are returned individually, not just
        /// the total, so the breakdown can be displayed.
        /// </summary>
        [Fact]
        public void Breakdown_exposes_each_component_with_its_weight_and_contribution()
        {
            var breakdown = MatchScoreCalculator.BuildBreakdown(80m, 60m, 50m, Weights());

            Assert.Equal(3, breakdown.Components.Count);

            var technical = breakdown[MatchScoreCalculator.TechnicalSkillFitComponent]!;
            Assert.Equal(80m, technical.Score);
            Assert.Equal(0.45m, technical.Weight);
            Assert.Equal(36m, technical.Contribution);

            var quality = breakdown[MatchScoreCalculator.ProjectQualityComponent]!;
            Assert.Equal(60m, quality.Score);
            Assert.Equal(21m, quality.Contribution);

            var domain = breakdown[MatchScoreCalculator.DomainRelevanceComponent]!;
            Assert.Equal(50m, domain.Score);
            Assert.Equal(10m, domain.Contribution);

            // The total is exactly the sum of the contributions.
            Assert.Equal(breakdown.WeightedTotal, breakdown.Components.Sum(c => c.Contribution));
        }

        /// <summary>
        /// Education and soft skills are not components. If they reappear, the paper
        /// and the code have diverged again.
        /// </summary>
        [Fact]
        public void Breakdown_has_exactly_three_named_components()
        {
            var breakdown = MatchScoreCalculator.BuildBreakdown(50m, 50m, 50m, Weights());

            Assert.Collection(
                breakdown.Components.Select(c => c.Name).OrderBy(n => n),
                n => Assert.Equal(MatchScoreCalculator.DomainRelevanceComponent, n),
                n => Assert.Equal(MatchScoreCalculator.ProjectQualityComponent, n),
                n => Assert.Equal(MatchScoreCalculator.TechnicalSkillFitComponent, n));
        }

        // -------------------------------------------------------------
        // Clamping
        // -------------------------------------------------------------

        /// <summary>
        /// The required assertion: components are clamped to 0-100.
        /// </summary>
        [Theory]
        [InlineData(-50, 0)]
        [InlineData(-0.01, 0)]
        [InlineData(0, 0)]
        [InlineData(55.5, 55.5)]
        [InlineData(100, 100)]
        [InlineData(100.01, 100)]
        [InlineData(1000, 100)]
        public void Components_are_clamped_to_zero_hundred(decimal input, decimal expected)
        {
            Assert.Equal(expected, MatchScoreCalculator.Clamp(input));
        }

        [Fact]
        public void Out_of_range_components_are_clamped_before_weighting()
        {
            // Without clamping first this would be 500*0.45 + 200*0.35 + (-100)*0.20 = 275.
            var breakdown = MatchScoreCalculator.BuildBreakdown(500m, 200m, -100m, Weights());

            Assert.Equal(100m, breakdown[MatchScoreCalculator.TechnicalSkillFitComponent]!.Score);
            Assert.Equal(100m, breakdown[MatchScoreCalculator.ProjectQualityComponent]!.Score);
            Assert.Equal(0m, breakdown[MatchScoreCalculator.DomainRelevanceComponent]!.Score);

            // 100*0.45 + 100*0.35 + 0*0.20 = 80
            Assert.Equal(80m, breakdown.WeightedTotal);
        }

        [Fact]
        public void Weighted_total_never_exceeds_one_hundred_or_falls_below_zero()
        {
            foreach (var value in new[] { -1000m, -1m, 0m, 33.3m, 100m, 1000m })
            {
                var breakdown = MatchScoreCalculator.BuildBreakdown(value, value, value, Weights());
                Assert.InRange(breakdown.WeightedTotal, 0m, 100m);
            }
        }

        // -------------------------------------------------------------
        // Component computations
        // -------------------------------------------------------------

        [Fact]
        public void Skill_fit_is_the_share_of_required_skills_evidenced()
        {
            var required = new[] { "c#", "asp.net core", "sql server", "react" };
            var evidenced = new[] { "c#", "asp.net core", "sql server" };

            var (score, matched, missing) = MatchScoreCalculator.ComputeSkillFit(required, evidenced);

            Assert.Equal(75m, score);
            Assert.Equal(3, matched.Count);
            Assert.Equal(new[] { "react" }, missing);
        }

        [Fact]
        public void Skill_fit_is_zero_when_the_posting_lists_no_required_skills()
        {
            var (score, _, _) = MatchScoreCalculator.ComputeSkillFit(
                Array.Empty<string>(), new[] { "c#" });

            Assert.Equal(0m, score);
        }

        [Fact]
        public void Project_quality_is_the_mean_of_evaluated_scores()
        {
            Assert.Equal(70m, MatchScoreCalculator.ComputeProjectQuality(new[] { 80m, 60m }));
            Assert.Equal(50m, MatchScoreCalculator.ComputeProjectQuality(new[] { 50m }));
        }

        /// <summary>
        /// No evaluated projects means the component cannot be measured. It scores 0,
        /// but the breakdown marks it unmeasurable so the UI can say why rather than
        /// implying the projects were judged and found worthless.
        /// </summary>
        [Fact]
        public void Project_quality_is_zero_and_unmeasurable_without_evaluated_projects()
        {
            Assert.Equal(0m, MatchScoreCalculator.ComputeProjectQuality(Array.Empty<decimal>()));

            var breakdown = MatchScoreCalculator.BuildBreakdown(
                50m, 0m, 50m, Weights(), evaluatedProjectsConsidered: 0);

            Assert.False(breakdown[MatchScoreCalculator.ProjectQualityComponent]!.IsMeasurable);
        }

        [Fact]
        public void Domain_relevance_is_the_share_of_posting_domains_matched()
        {
            var (score, matched) = MatchScoreCalculator.ComputeDomainRelevance(
                new[] { "healthcare", "fintech" },
                new[] { "healthcare", "e-commerce" });

            Assert.Equal(50m, score);
            Assert.Equal(new[] { "healthcare" }, matched);
        }

        /// <summary>
        /// Matching is exact after normalisation. Substring containment was removed: it
        /// credited React Native as React and ASP.NET as ASP.NET Core, awarding skill fit
        /// for skills the candidate had not evidenced.
        /// </summary>
        [Theory]
        // --- equal after normalisation ---
        [InlineData("c#", "c#", true)]
        [InlineData("C#", "c#", true)]
        [InlineData("  SQL Server ", "sql server", true)]
        [InlineData("ASP.NET Core", "aspnet core", true)]
        [InlineData("ef core in-memory", "ef core inmemory", true)]
        [InlineData("Node.js", "nodejs", true)]
        // --- alias map ---
        [InlineData("js", "javascript", true)]
        [InlineData("TS", "typescript", true)]
        [InlineData("EF Core", "Entity Framework Core", true)]
        [InlineData("mssql server", "SQL Server", true)]
        [InlineData("postgres", "postgresql", true)]
        [InlineData("k8s", "kubernetes", true)]
        // --- distinct technologies must not match ---
        [InlineData("react", "react native", false)]
        [InlineData("asp.net core", "asp.net", false)]
        [InlineData("java", "javascript", false)]
        [InlineData("c#", "java", false)]
        [InlineData("go", "mongodb", false)]
        [InlineData("sql", "sql server", false)]
        [InlineData("", "c#", false)]
        public void Tag_matching_is_exact_after_normalisation(string a, string b, bool expected)
        {
            Assert.Equal(expected, MatchScoreCalculator.TagsMatch(a, b));

            // Symmetric: which side the tag came from must not change the answer.
            Assert.Equal(expected, MatchScoreCalculator.TagsMatch(b, a));
        }

        /// <summary>
        /// The specific regression that motivated the change: a posting that requires
        /// React must not be satisfied by a candidate who only evidenced React Native.
        /// </summary>
        [Fact]
        public void React_native_does_not_satisfy_a_react_requirement()
        {
            var (score, matched, missing) = MatchScoreCalculator.ComputeSkillFit(
                MatchScoreCalculator.Normalize(new[] { "react" }),
                MatchScoreCalculator.Normalize(new[] { "react native" }));

            Assert.Equal(0m, score);
            Assert.Empty(matched);
            Assert.Equal(new[] { "react" }, missing);
        }

        /// <summary>
        /// Aliases are applied on both sides, so a posting written as "EF Core" is met by
        /// a candidate tag of "entity framework core".
        /// </summary>
        [Fact]
        public void Aliases_are_applied_to_both_sides_of_the_comparison()
        {
            var (score, matched, _) = MatchScoreCalculator.ComputeSkillFit(
                MatchScoreCalculator.Normalize(new[] { "EF Core", "JS" }),
                MatchScoreCalculator.Normalize(new[] { "entity framework core", "javascript" }));

            Assert.Equal(100m, score);
            Assert.Equal(2, matched.Count);
        }

        [Fact]
        public void Required_skills_are_parsed_from_common_separators()
        {
            var parsed = MatchScoreCalculator.ParseDelimitedSkills("C#, ASP.NET Core; SQL Server | React");

            Assert.Equal(new[] { "C#", "ASP.NET Core", "SQL Server", "React" }, parsed);
        }

        [Fact]
        public void Normalisation_lowercases_trims_and_deduplicates()
        {
            var normalised = MatchScoreCalculator.Normalize(new[] { " C# ", "c#", "REACT.", "react" });

            Assert.Equal(new[] { "c#", "react" }, normalised);
        }
    }
}
