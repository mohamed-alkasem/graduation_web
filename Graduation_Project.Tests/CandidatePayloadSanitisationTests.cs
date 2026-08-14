using Graduation_Project.Services;
using GraduationProject.Models;
using Xunit;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// Phase 5a: nothing identifying may reach Azure OpenAI.
    /// </summary>
    public class CandidatePayloadSanitisationTests
    {
        /// <summary>
        /// The required assertion: a payload built from a candidate whose name, e-mail
        /// and repository URL are known contains none of those three strings.
        /// </summary>
        [Fact]
        public void Payload_does_not_contain_name_email_or_repository_url()
        {
            var student = TestData.BuildStudent();

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            Assert.DoesNotContain(TestData.FullName, promptText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestData.Email, promptText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestData.RepositoryUrl, promptText, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Payload_does_not_contain_phone_demo_link_or_institution()
        {
            var student = TestData.BuildStudent();

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            Assert.DoesNotContain(TestData.Phone, promptText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestData.DemoUrl, promptText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestData.University, promptText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestData.LinkedInUrl, promptText, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Payload_does_not_contain_partial_name_tokens()
        {
            var student = TestData.BuildStudent();

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            // Both surname and given name, not only the full string.
            Assert.DoesNotContain("Ayse", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Yilmaz", promptText, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Sanitisation must not gut the payload: the technical content the score
        /// depends on has to survive, or the matching would be measuring nothing.
        /// </summary>
        [Fact]
        public void Payload_retains_titles_technologies_and_skill_tags()
        {
            var student = TestData.BuildStudent();

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            Assert.Contains("Stok Takip Sistemi", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ASP.NET Core", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("SQL Server", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Flutter", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("C#", promptText, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Sanitisation is a property of the integration boundary, not a per-request
        /// setting: it does not depend on any blind flag, because the payload builder
        /// never sees one.
        /// </summary>
        [Fact]
        public void Payload_is_sanitised_even_when_the_application_is_not_blind()
        {
            var student = TestData.BuildStudent();
            _ = TestData.BuildApplication(student, isBlind: false);

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            Assert.DoesNotContain(TestData.FullName, promptText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(TestData.Email, promptText, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void Payload_handles_a_student_with_no_projects_or_skills()
        {
            var student = new StudentProfile { Id = 1, Projects = new List<Project>() };

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            Assert.Contains("no projects", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("none declared", promptText, StringComparison.OrdinalIgnoreCase);
        }
    }
}
