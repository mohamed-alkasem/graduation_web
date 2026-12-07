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
        public void Payload_retains_titles_and_technologies()
        {
            var student = TestData.BuildStudent();

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            Assert.Contains("Stok Takip Sistemi", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ASP.NET Core", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("SQL Server", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Flutter", promptText, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Declared profile tags are claims, not evidence, so they are not sent for tag
        /// extraction: otherwise the model could return them as if found in the projects.
        /// The test student declares C#, which none of their project texts mentions.
        /// </summary>
        [Fact]
        public void Declared_skill_tags_are_not_sent_to_the_model()
        {
            var student = TestData.BuildStudent();

            var promptText = CandidatePayloadBuilder.Build(student).ToPromptText();

            Assert.DoesNotContain("C#", promptText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("C#", CandidatePayloadBuilder.DeclaredSkills(student));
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
            // Declared skill tags are no longer part of the payload at all.
            Assert.DoesNotContain("Skill Tags", promptText, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// A technology name that looks like a hostname must survive scrubbing.
        ///
        /// "asp.net" is a label plus a top-level domain, so the URL pattern matched it and
        /// every mention of ASP.NET reached the model as "[REDACTED] Core". In a .NET
        /// codebase that removed the most important skill token in the text.
        /// </summary>
        [Theory]
        [InlineData("ASP.NET Core ve SQL Server kullanildi.", "ASP.NET Core")]
        [InlineData("VB.NET ile yazildi.", "VB.NET")]
        [InlineData("ADO.NET veri erisimi.", "ADO.NET")]
        [InlineData("socket.io ile gerceklesti.", "socket.io")]
        public void Technology_names_that_look_like_hosts_survive_scrubbing(
            string text, string mustSurvive)
        {
            var scrubbed = IdentityTextScrubber.Scrub(text, Array.Empty<string>());

            Assert.Contains(mustSurvive, scrubbed);
            Assert.DoesNotContain(IdentityTextScrubber.Redaction, scrubbed);
        }

        /// <summary>
        /// The exemption is for those names only: a real host is still redacted, including
        /// one on the same top-level domain.
        /// </summary>
        [Theory]
        [InlineData("Kaynak: example.net adresinde.")]
        [InlineData("Portfolyo: ayseyilmaz.dev")]
        [InlineData("https://github.com/ayseyilmaz/stok-takip")]
        [InlineData("www.ayseyilmaz.com.tr")]
        public void Real_hosts_are_still_redacted(string text)
        {
            var scrubbed = IdentityTextScrubber.Scrub(text, Array.Empty<string>());

            Assert.Contains(IdentityTextScrubber.Redaction, scrubbed);
        }
    }
}
