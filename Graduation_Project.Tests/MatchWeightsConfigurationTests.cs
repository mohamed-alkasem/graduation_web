using GraduationProject.Options;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// The weights are configuration, not constants. These tests read the real
    /// appsettings.json the application ships with, so a change to the shipped weights
    /// that breaks the invariant fails the build rather than silently skewing scores.
    /// </summary>
    public class MatchWeightsConfigurationTests
    {
        private static MatchWeightsOptions LoadShippedWeights()
        {
            var appSettingsPath = LocateAppSettings();

            var configuration = new ConfigurationBuilder()
                .AddJsonFile(appSettingsPath, optional: false)
                .Build();

            var weights = configuration
                .GetSection(MatchWeightsOptions.SectionName)
                .Get<MatchWeightsOptions>();

            Assert.NotNull(weights);
            return weights!;
        }

        private static string LocateAppSettings()
        {
            // Walk up from the test output directory to the solution root.
            var directory = new DirectoryInfo(AppContext.BaseDirectory);

            while (directory is not null)
            {
                var candidate = Path.Combine(
                    directory.FullName, "Graduation_Project", "appsettings.json");

                if (File.Exists(candidate))
                    return candidate;

                directory = directory.Parent;
            }

            throw new FileNotFoundException(
                "Could not locate Graduation_Project/appsettings.json from " + AppContext.BaseDirectory);
        }

        /// <summary>
        /// The required assertion: the configured weights sum to 1.0.
        /// </summary>
        [Fact]
        public void Shipped_weights_sum_to_one()
        {
            var weights = LoadShippedWeights();

            Assert.True(
                weights.SumsToOne(),
                $"Configured weights must sum to 1.0 but sum to {weights.Sum()}.");
        }

        [Fact]
        public void Shipped_weights_are_the_documented_values()
        {
            var weights = LoadShippedWeights();

            // These are the values reported in CONFIG_REPORT.md and in the paper.
            Assert.Equal(0.45, weights.TechnicalSkillFit);
            Assert.Equal(0.35, weights.ProjectQuality);
            Assert.Equal(0.20, weights.DomainRelevance);
        }

        [Fact]
        public void Shipped_weights_pass_startup_validation()
        {
            var exception = Record.Exception(() => LoadShippedWeights().Validate());
            Assert.Null(exception);
        }

        [Fact]
        public void Default_weights_sum_to_one()
        {
            Assert.True(new MatchWeightsOptions().SumsToOne());
        }

        [Fact]
        public void Validation_rejects_weights_that_do_not_sum_to_one()
        {
            var weights = new MatchWeightsOptions
            {
                TechnicalSkillFit = 0.5,
                ProjectQuality = 0.35,
                DomainRelevance = 0.20
            };

            Assert.False(weights.SumsToOne());

            var exception = Assert.Throws<InvalidOperationException>(() => weights.Validate());
            Assert.Contains("must sum to 1.0", exception.Message);
        }

        [Fact]
        public void Validation_rejects_negative_weights()
        {
            var weights = new MatchWeightsOptions
            {
                TechnicalSkillFit = 1.2,
                ProjectQuality = -0.2,
                DomainRelevance = 0.0
            };

            var exception = Assert.Throws<InvalidOperationException>(() => weights.Validate());
            Assert.Contains("must not be negative", exception.Message);
        }
    }
}
