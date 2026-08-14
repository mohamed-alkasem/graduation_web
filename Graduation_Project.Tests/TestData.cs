using GraduationProject.Models;
using GraduationProject.Models.Identity;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// A candidate whose identifying values are known constants, so tests can assert
    /// that those exact strings never appear where they must not.
    /// </summary>
    public static class TestData
    {
        public const string FullName = "Ayse Yilmaz";
        public const string Email = "ayse.yilmaz@example.com";
        public const string Phone = "+90 555 123 4567";
        public const string RepositoryUrl = "https://github.com/ayseyilmaz/stok-takip";
        public const string DemoUrl = "https://ayseyilmaz.dev/demo";
        public const string LinkedInUrl = "https://linkedin.com/in/ayseyilmaz";
        public const string University = "Isparta Uygulamali Bilimler Universitesi";

        /// <summary>
        /// Builds a student whose free-text fields also embed the identifiers, which is
        /// how they leak in practice: a description that mentions the author's name and
        /// links the repository.
        /// </summary>
        public static StudentProfile BuildStudent()
        {
            var student = new StudentProfile
            {
                Id = 42,
                UserId = "user-42",
                University = University,
                Faculty = "Teknoloji Fakultesi",
                Major = "Bilgisayar Muhendisligi",
                AcademicYear = 3,
                Bio = $"Merhaba, ben {FullName}. Bana {Email} adresinden ulasabilirsiniz.",
                LinkedInUrl = LinkedInUrl,
                GitHubUrl = "https://github.com/ayseyilmaz",
                PortfolioUrl = "https://ayseyilmaz.dev",
                User = new ApplicationUser
                {
                    Id = "user-42",
                    FullName = FullName,
                    Email = Email,
                    UserName = Email,
                    PhoneNumber = Phone
                }
            };

            student.Projects = new List<Project>
            {
                new()
                {
                    Id = 1,
                    StudentProfileId = student.Id,
                    Title = "Stok Takip Sistemi",
                    Description =
                        $"ASP.NET Core ve SQL Server ile gelistirilmis bir stok takip uygulamasi. " +
                        $"Gelistiren: {FullName}. Kaynak kod: {RepositoryUrl}. Demo: {DemoUrl}. " +
                        $"Iletisim: {Email} veya {Phone}.",
                    RepositoryUrl = RepositoryUrl,
                    DemoUrl = DemoUrl,
                    CreatedAt = new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc),
                    EvaluationStatus = ProjectEvaluationStatus.Evaluated,
                    ProjectEvaluation = new ProjectEvaluation
                    {
                        Id = 1,
                        ProjectId = 1,
                        Score = 80m,
                        StrengthPoints = "Temiz katmanli mimari.",
                        WeaknessPoints = "Test kapsami dusuk.",
                        ImprovementSuggestions = "Birim testleri ekleyin."
                    }
                },
                new()
                {
                    Id = 2,
                    StudentProfileId = student.Id,
                    Title = "Mobil Saglik Asistani",
                    Description = "Flutter ile gelistirilmis saglik takip uygulamasi.",
                    CreatedAt = new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc),
                    EvaluationStatus = ProjectEvaluationStatus.Evaluated,
                    ProjectEvaluation = new ProjectEvaluation
                    {
                        Id = 2,
                        ProjectId = 2,
                        Score = 60m,
                        StrengthPoints = "Kullanisli arayuz.",
                        WeaknessPoints = "Cevrimdisi destek yok.",
                        ImprovementSuggestions = "Yerel onbellek ekleyin."
                    }
                }
            };

            student.StudentSkills = new List<StudentSkill>
            {
                new() { StudentProfileId = student.Id, SkillId = 1, Skill = new Skill { Id = 1, Name = "C#" } },
                new() { StudentProfileId = student.Id, SkillId = 2, Skill = new Skill { Id = 2, Name = "ASP.NET Core" } },
                new() { StudentProfileId = student.Id, SkillId = 3, Skill = new Skill { Id = 3, Name = "SQL Server" } }
            };

            return student;
        }

        public static Application BuildApplication(
            StudentProfile student,
            bool isBlind,
            bool isRevealed = false)
        {
            return new Application
            {
                Id = 7,
                StudentProfileId = student.Id,
                StudentProfile = student,
                OpportunityId = 3,
                CvFilePath = "/uploads/cvs/2eedf6ef-03ce-4e0e-b5bd-208d332dee4f.pdf",
                IsBlindApplication = isBlind,
                IsIdentityRevealed = isRevealed,
                Status = ApplicationStatus.Pending
            };
        }
    }
}
