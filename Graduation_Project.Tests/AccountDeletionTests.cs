using Graduation_Project.Services;
using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// Withdrawal. Before this existed a student could delete one project and nothing
    /// else, and two foreign keys were <c>Restrict</c>, so deleting a profile would have
    /// failed at the database.
    ///
    /// The cascade itself (StudentProfile to Applications) is a database constraint and
    /// is verified against SQL Server by applying the migration; the in-memory provider
    /// used here emulates cascade delete for tracked graphs, so these tests assert the
    /// service's own behaviour: what it removes, in what order, and that it is scoped to
    /// one account.
    /// </summary>
    public class AccountDeletionTests
    {
        private static ApplicationDbContext NewContext(string name) =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(name)
                .Options);

        private static async Task<(ApplicationDbContext Db, StudentProfile Student, StudentProfile Other)>
            SeedAsync()
        {
            var db = NewContext($"deletion-{Guid.NewGuid()}");

            var student = TestData.BuildStudent();

            // A second student who must survive the first one's deletion.
            var other = TestData.BuildStudent();
            other.Id = 99;
            other.UserId = "user-99";
            other.User = new ApplicationUser
            {
                Id = "user-99",
                FullName = "Baska Ogrenci",
                Email = "baska@example.com",
                UserName = "baska@example.com"
            };
            other.Projects = new List<Project>
            {
                new()
                {
                    Id = 900,
                    StudentProfileId = 99,
                    Title = "Diger proje",
                    Description = "Baska bir ogrencinin projesi.",
                    EvaluationStatus = ProjectEvaluationStatus.Evaluated,
                    ProjectEvaluation = new ProjectEvaluation
                    {
                        Id = 900, ProjectId = 900, Score = 70m,
                        StrengthPoints = "x", WeaknessPoints = "y", ImprovementSuggestions = "z"
                    }
                }
            };
            other.StudentSkills = new List<StudentSkill>();

            var company = new ApplicationUser
            {
                Id = "company-1",
                FullName = "Test Sirketi",
                Email = "company@example.com",
                UserName = "company@example.com"
            };

            var companyProfile = new CompanyProfile
            {
                Id = 1, UserId = company.Id, User = company, CompanyName = "Test Sirketi"
            };

            var opportunity = new Opportunity
            {
                Id = 3,
                CompanyProfileId = 1,
                Title = "Backend Stajyeri",
                Description = "ASP.NET Core",
                RequiredSkills = "C#, ASP.NET Core",
                Type = OpportunityType.InternshipShort
            };

            db.Users.AddRange(student.User, other.User, company);
            db.CompanyProfiles.Add(companyProfile);
            db.StudentProfiles.AddRange(student, other);
            db.Opportunities.Add(opportunity);
            await db.SaveChangesAsync();

            var application = new Application
            {
                Id = 7,
                StudentProfileId = student.Id,
                OpportunityId = 3,
                IsBlindApplication = true,
                Status = ApplicationStatus.Pending,
                MatchPercentage = 67m,
                TechnicalSkillFitScore = 80m,
                ProjectQualityScore = 60m,
                DomainRelevanceScore = 50m,
                MatchStatus = GraduationProject.DTOs.AI.AiEvaluationStatus.Success
            };

            db.Applications.Add(application);
            db.Notifications.Add(new Notification
            {
                Id = 1, UserId = student.UserId, Title = "Test", Message = "Test",
                Type = NotificationType.General
            });
            await db.SaveChangesAsync();

            db.Messages.Add(new Message
            {
                Id = 1,
                ApplicationId = 7,
                SenderUserId = student.UserId,
                ReceiverUserId = company.Id,
                Content = "Merhaba"
            });
            await db.SaveChangesAsync();

            return (db, student, other);
        }

        private static AccountDeletionService ServiceFor(ApplicationDbContext db) =>
            new(db, NullLogger<AccountDeletionService>.Instance);

        [Fact]
        public async Task Deleting_an_account_removes_the_profile_and_the_identity_record()
        {
            var (db, student, _) = await SeedAsync();

            var deleted = await ServiceFor(db).DeleteStudentAccountAsync(student.UserId);

            Assert.True(deleted);
            Assert.Empty(await db.StudentProfiles.Where(p => p.Id == student.Id).ToListAsync());
            Assert.Empty(await db.Users.Where(u => u.Id == student.UserId).ToListAsync());

            await db.DisposeAsync();
        }

        [Fact]
        public async Task Deleting_an_account_removes_projects_and_their_evaluations()
        {
            var (db, student, _) = await SeedAsync();

            await ServiceFor(db).DeleteStudentAccountAsync(student.UserId);

            Assert.Empty(await db.Projects.Where(p => p.StudentProfileId == student.Id).ToListAsync());

            var remainingEvaluations = await db.ProjectEvaluations
                .Where(e => e.ProjectId == 1 || e.ProjectId == 2)
                .ToListAsync();

            Assert.Empty(remainingEvaluations);

            await db.DisposeAsync();
        }

        [Fact]
        public async Task Deleting_an_account_removes_applications_and_their_match_scores()
        {
            var (db, student, _) = await SeedAsync();

            await ServiceFor(db).DeleteStudentAccountAsync(student.UserId);

            Assert.Empty(await db.Applications.Where(a => a.StudentProfileId == student.Id).ToListAsync());

            await db.DisposeAsync();
        }

        [Fact]
        public async Task Deleting_an_account_removes_messages_and_notifications()
        {
            var (db, student, _) = await SeedAsync();

            await ServiceFor(db).DeleteStudentAccountAsync(student.UserId);

            var messages = await db.Messages
                .Where(m => m.SenderUserId == student.UserId || m.ReceiverUserId == student.UserId)
                .ToListAsync();

            Assert.Empty(messages);
            Assert.Empty(await db.Notifications.Where(n => n.UserId == student.UserId).ToListAsync());

            await db.DisposeAsync();
        }

        /// <summary>
        /// The posting and the company are not the student's data and must survive.
        /// </summary>
        [Fact]
        public async Task Deleting_an_account_leaves_the_posting_the_company_and_other_students()
        {
            var (db, student, other) = await SeedAsync();

            await ServiceFor(db).DeleteStudentAccountAsync(student.UserId);

            Assert.NotNull(await db.Opportunities.FindAsync(3));
            Assert.NotNull(await db.CompanyProfiles.FindAsync(1));
            Assert.NotNull(await db.StudentProfiles.FindAsync(other.Id));
            Assert.NotEmpty(await db.Projects.Where(p => p.StudentProfileId == other.Id).ToListAsync());

            await db.DisposeAsync();
        }

        [Fact]
        public async Task Deleting_an_unknown_user_reports_false_and_changes_nothing()
        {
            var (db, student, _) = await SeedAsync();

            var deleted = await ServiceFor(db).DeleteStudentAccountAsync("no-such-user");

            Assert.False(deleted);
            Assert.NotNull(await db.StudentProfiles.FindAsync(student.Id));

            await db.DisposeAsync();
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public async Task A_blank_user_id_is_rejected(string? userId)
        {
            var (db, student, _) = await SeedAsync();

            Assert.False(await ServiceFor(db).DeleteStudentAccountAsync(userId!));
            Assert.NotNull(await db.StudentProfiles.FindAsync(student.Id));

            await db.DisposeAsync();
        }
    }
}
