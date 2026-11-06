using Graduation_Project.Services;
using GraduationProject.Data;
using GraduationProject.DTOs.AI;
using GraduationProject.Models;
using GraduationProject.Repositories;
using GraduationProject.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// The project-evaluation path used to send project titles and descriptions to the
    /// model verbatim while the matching path scrubbed the same text, and it stored the
    /// full completion in <c>ProjectEvaluations.RawAiResponse</c> indefinitely.
    ///
    /// These tests capture what the service actually passes to the model, and what it
    /// writes to the database afterwards.
    /// </summary>
    public class ProjectEvaluationPrivacyTests
    {
        /// <summary>Captures the arguments of the model call without making one.</summary>
        private sealed class CapturingAiService : IAiEvaluationService
        {
            public string? Title { get; private set; }
            public string? Description { get; private set; }

            public Task<ProjectEvaluationResultDto> EvaluateProjectAsync(
                string projectTitle, string projectDescription)
            {
                Title = projectTitle;
                Description = projectDescription;

                return Task.FromResult(new ProjectEvaluationResultDto
                {
                    Status = AiEvaluationStatus.Success,
                    Score = 64m,
                    StrengthPoints = "Guclu yonler.",
                    WeaknessPoints = "Zayif yonler.",
                    ImprovementSuggestions = "Oneriler.",
                    RawResponse = "{\"score\":64,\"leak\":\"" + TestData.FullName + "\"}"
                });
            }

            public Task<SkillTagExtractionResultDto> ExtractSkillsAndDomainsAsync(string text) =>
                Task.FromResult(new SkillTagExtractionResultDto { Status = AiEvaluationStatus.Success });
        }

        private static ApplicationDbContext NewContext() =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase($"eval-privacy-{Guid.NewGuid()}")
                .Options);

        private static async Task<(ApplicationDbContext Db, ProjectService Service, CapturingAiService Ai, int ProjectId)>
            ArrangeAsync()
        {
            var db = NewContext();
            var student = TestData.BuildStudent();

            db.Users.Add(student.User);
            db.StudentProfiles.Add(student);
            await db.SaveChangesAsync();

            var ai = new CapturingAiService();
            var service = new ProjectService(
                new ProjectRepository(db),
                new Repository<ProjectEvaluation>(db),
                ai);

            return (db, service, ai, student.Projects.First().Id);
        }

        [Fact]
        public async Task Identity_is_scrubbed_out_of_the_text_sent_for_evaluation()
        {
            var (db, service, ai, projectId) = await ArrangeAsync();

            var status = await service.EvaluateProjectAsync(projectId);

            Assert.Equal(AiEvaluationStatus.Success, status);
            Assert.NotNull(ai.Description);

            // The fixture description embeds all of these.
            Assert.DoesNotContain(TestData.FullName, ai.Description);
            Assert.DoesNotContain(TestData.Email, ai.Description);
            Assert.DoesNotContain(TestData.Phone, ai.Description);
            Assert.DoesNotContain(TestData.RepositoryUrl, ai.Description);
            Assert.DoesNotContain(TestData.DemoUrl, ai.Description);
            Assert.DoesNotContain(TestData.University, ai.Description);
            Assert.DoesNotContain("Ayse", ai.Description);

            // The technical substance has to survive, or the evaluation is worthless.
            Assert.Contains("ASP.NET Core", ai.Description);
            Assert.Contains("SQL Server", ai.Description);

            await db.DisposeAsync();
        }

        [Fact]
        public async Task Repository_url_is_never_sent_for_evaluation()
        {
            var (db, service, ai, projectId) = await ArrangeAsync();

            await service.EvaluateProjectAsync(projectId);

            Assert.DoesNotContain(TestData.RepositoryUrl, ai.Title + " " + ai.Description);
            Assert.DoesNotContain("github.com", (ai.Title + " " + ai.Description).ToLowerInvariant());

            await db.DisposeAsync();
        }

        [Fact]
        public async Task Only_parsed_fields_are_persisted_and_the_raw_completion_is_not()
        {
            var (db, service, _, projectId) = await ArrangeAsync();

            await service.EvaluateProjectAsync(projectId);

            var evaluation = await db.ProjectEvaluations
                .AsNoTracking()
                .SingleAsync(e => e.ProjectId == projectId);

            Assert.Equal(64m, evaluation.Score);
            Assert.Equal("Guclu yonler.", evaluation.StrengthPoints);
            Assert.Equal("Zayif yonler.", evaluation.WeaknessPoints);
            Assert.Equal("Oneriler.", evaluation.ImprovementSuggestions);

            // The entity has no property for the raw completion at all, so there is
            // nowhere for it to be written. Asserted on the mapped model rather than on
            // the instance, because the point is that the column does not exist.
            var mapped = db.Model.FindEntityType(typeof(ProjectEvaluation))!;
            Assert.Null(mapped.FindProperty("RawAiResponse"));

            await db.DisposeAsync();
        }

    }
}
