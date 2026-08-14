using Graduation_Project.Services;
using Xunit;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// Phase 5b: the screening projection is the only way candidate data reaches a
    /// company, and it must withhold identity while an application is anonymous.
    /// </summary>
    public class CandidateScreeningProjectionTests
    {
        /// <summary>
        /// The required assertion: for a blind application the projection exposes no
        /// identity field and no CV.
        /// </summary>
        [Fact]
        public void Blind_application_exposes_no_identity_field_and_no_cv()
        {
            var student = TestData.BuildStudent();
            var application = TestData.BuildApplication(student, isBlind: true);

            var candidate = CandidateScreeningProjection.FromApplication(application, student);

            Assert.True(candidate.IsIdentityHidden);

            Assert.Null(candidate.FullName);
            Assert.Null(candidate.Email);
            Assert.Null(candidate.PhoneNumber);
            Assert.Null(candidate.LinkedInUrl);
            Assert.Null(candidate.GitHubUrl);
            Assert.Null(candidate.PortfolioUrl);

            // The CV carries the candidate's name in full; it must be unreachable.
            Assert.False(candidate.IsCvAccessible);

            // A repository URL identifies its owner as directly as a name does.
            Assert.All(candidate.Projects, p => Assert.Null(p.RepositoryUrl));
            Assert.All(candidate.Projects, p => Assert.Null(p.DemoUrl));

            Assert.Equal(CandidateScreeningProjection.AnonymousDisplayName, candidate.DisplayName);
        }

        [Fact]
        public void Blind_application_scrubs_identifiers_from_free_text()
        {
            var student = TestData.BuildStudent();
            var application = TestData.BuildApplication(student, isBlind: true);

            var candidate = CandidateScreeningProjection.FromApplication(application, student);

            var freeText = candidate.Bio + " " +
                           string.Join(" ", candidate.Projects.Select(p => p.Title + " " + p.Description));

            Assert.DoesNotContain(TestData.FullName, freeText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestData.Email, freeText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestData.RepositoryUrl, freeText, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Non_blind_application_exposes_identity_and_cv()
        {
            var student = TestData.BuildStudent();
            var application = TestData.BuildApplication(student, isBlind: false);

            var candidate = CandidateScreeningProjection.FromApplication(application, student);

            Assert.False(candidate.IsIdentityHidden);
            Assert.Equal(TestData.FullName, candidate.FullName);
            Assert.Equal(TestData.Email, candidate.Email);
            Assert.Equal(TestData.LinkedInUrl, candidate.LinkedInUrl);
            Assert.True(candidate.IsCvAccessible);
            Assert.Contains(candidate.Projects, p => p.RepositoryUrl == TestData.RepositoryUrl);
        }

        /// <summary>
        /// Once the candidate reveals themselves the masking lifts. The old API list
        /// endpoint ignored this flag and disagreed with the profile endpoint.
        /// </summary>
        [Fact]
        public void Revealed_blind_application_exposes_identity_and_cv()
        {
            var student = TestData.BuildStudent();
            var application = TestData.BuildApplication(student, isBlind: true, isRevealed: true);

            var candidate = CandidateScreeningProjection.FromApplication(application, student);

            Assert.False(candidate.IsIdentityHidden);
            Assert.Equal(TestData.FullName, candidate.FullName);
            Assert.True(candidate.IsCvAccessible);
        }

        [Theory]
        [InlineData(true, false, true)]   // blind, not revealed  -> hidden
        [InlineData(true, true, false)]   // blind, revealed      -> visible
        [InlineData(false, false, false)] // not blind            -> visible
        [InlineData(false, true, false)]  // not blind, revealed  -> visible
        public void Blind_stage_is_blind_and_not_yet_revealed(bool isBlind, bool isRevealed, bool expectedInBlindStage)
        {
            var student = TestData.BuildStudent();
            var application = TestData.BuildApplication(student, isBlind, isRevealed);

            Assert.Equal(expectedInBlindStage, CandidateScreeningProjection.IsInBlindStage(application));
        }

        /// <summary>
        /// The student-search surface has no application context. When the viewing
        /// company holds an anonymous application from this candidate, masking must
        /// still apply - that path previously had no masking at all.
        /// </summary>
        [Fact]
        public void Profile_projection_masks_when_told_to_hide()
        {
            var student = TestData.BuildStudent();

            var hidden = CandidateScreeningProjection.FromProfile(student, hideIdentity: true);
            var visible = CandidateScreeningProjection.FromProfile(student, hideIdentity: false);

            Assert.Null(hidden.FullName);
            Assert.Null(hidden.GitHubUrl);
            Assert.Equal(CandidateScreeningProjection.AnonymousDisplayName, hidden.DisplayName);

            Assert.Equal(TestData.FullName, visible.FullName);
            Assert.Equal(TestData.FullName, visible.DisplayName);
        }

        /// <summary>
        /// Masking identity must not remove the screening signal the company needs.
        /// </summary>
        [Fact]
        public void Blind_application_still_exposes_academic_and_project_substance()
        {
            var student = TestData.BuildStudent();
            var application = TestData.BuildApplication(student, isBlind: true);

            var candidate = CandidateScreeningProjection.FromApplication(application, student);

            Assert.Equal("Bilgisayar Muhendisligi", candidate.Major);
            Assert.Equal(2, candidate.Projects.Count);
            Assert.Contains("C#", candidate.Skills);
            Assert.Contains(candidate.Projects, p => p.EvaluationScore == 80m);
        }

        /// <summary>
        /// A project whose evaluation failed must not surface a score at all, rather
        /// than surfacing a zero that reads as a genuine assessment.
        /// </summary>
        [Fact]
        public void Failed_project_evaluation_yields_no_score()
        {
            var student = TestData.BuildStudent();
            student.Projects.First().EvaluationStatus = GraduationProject.Models.ProjectEvaluationStatus.Failed;

            var candidate = CandidateScreeningProjection.FromProfile(student, hideIdentity: false);
            var project = candidate.Projects.Single(p => p.Id == 1);

            Assert.Null(project.EvaluationScore);
        }
    }
}
