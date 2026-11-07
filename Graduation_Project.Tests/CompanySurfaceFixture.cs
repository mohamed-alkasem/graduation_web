using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Graduation_Project.Services;
using GraduationProject.Data;
using GraduationProject.Models;
using GraduationProject.Models.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// Hosts the real application in-process.
    ///
    /// Only infrastructure is substituted: SQL Server becomes the in-memory provider and
    /// configuration gets dummy values. No Azure OpenAI call is possible - the endpoint
    /// points at the discard port and the key is a literal dummy - and none of the
    /// endpoints under test calls the model anyway.
    /// </summary>
    internal sealed class TestAppFactory : WebApplicationFactory<Program>
    {
        private const string TestJwtKey =
            "integration-test-signing-key-not-a-real-secret-0123456789abcdef";

        private readonly string _databaseName;

        public TestAppFactory(string databaseName) => _databaseName = databaseName;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "InMemory");
            builder.UseSetting("Jwt:SecretKey", TestJwtKey);
            builder.UseSetting("Jwt:Issuer", "KariyerKoprusu");
            builder.UseSetting("Jwt:Audience", "KariyerKoprusuApp");

            builder.UseSetting("AzureOpenAI:Endpoint", "http://127.0.0.1:9/");
            builder.UseSetting("AzureOpenAI:ApiKey", "dummy-key-not-a-real-credential");
            builder.UseSetting("AzureOpenAI:DeploymentName", "gpt-4o");

            builder.ConfigureServices(services =>
            {
                // EF Core 9 keeps the provider choice in IDbContextOptionsConfiguration,
                // so removing DbContextOptions alone leaves the SQL Server provider
                // registered and the context then sees two providers.
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<DbContextOptions>();

                services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseInMemoryDatabase(_databaseName));
            });
        }
    }

    /// <summary>
    /// A seeded candidate, a seeded company, and two signed-in clients for that company:
    /// one holding an Identity cookie for the MVC surfaces, one holding a JWT for the API.
    ///
    /// The candidate's identifying values are constants, so a test can assert that those
    /// exact strings appear in no company-facing response.
    /// </summary>
    public sealed class CompanySurfaceFixture : IAsyncLifetime
    {
        public const string StudentFullName = "Ayse Yilmaz";
        public const string StudentEmail = "ayse.yilmaz@example.com";
        public const string StudentPhone = "+905551234567";
        public const string StudentUniversity = "Isparta Uygulamali Bilimler Universitesi";
        public const string StudentFaculty = "Teknoloji Fakultesi";
        public const string StudentMajor = "Bilgisayar Muhendisligi";
        public const string StudentRepositoryUrl = "https://github.com/ayseyilmaz/stok-takip";
        public const string StudentDemoUrl = "https://ayseyilmaz.dev/demo";
        public const string StudentLinkedIn = "https://linkedin.com/in/ayseyilmaz";
        public const string StudentPortfolio = "https://ayseyilmaz.dev";
        public const string StudentPhotoPath = "/uploads/photos/ayse-yilmaz.jpg";
        public const string StudentBio = "Merhaba, ben Ayse Yilmaz. Isparta'da yasiyorum.";
        public const string ProjectTitle = "Stok Takip Sistemi";

        public const string ProjectDescription =
            "Kadin dogum klinigi icin ASP.NET Core ile yazdigim stok takip uygulamasi. " +
            "Babamin isyerinde kullaniliyor.";

        public const string CvFileName = "ayse-yilmaz-cv.pdf";
        public const string CompanyEmail = "company@example.com";

        private const string Password = "Test123!";

        private TestAppFactory _factory = null!;

        public int StudentProfileId { get; private set; }
        public int OpportunityId { get; private set; }
        public int ApplicationId { get; private set; }

        /// <summary>Cookie-authenticated client for the MVC surfaces.</summary>
        public HttpClient CompanyMvcClient { get; private set; } = null!;

        /// <summary>Bearer-authenticated client for the API surfaces.</summary>
        public HttpClient CompanyApiClient { get; private set; } = null!;

        public async Task InitializeAsync()
        {
            _factory = new TestAppFactory($"anonymous-mode-{Guid.NewGuid()}");

            await SeedAsync();

            var options = new WebApplicationFactoryClientOptions
            {
                // The pipeline redirects http to https, so address https directly.
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = true
            };

            CompanyMvcClient = _factory.CreateClient(options);
            await SignInWithCookieAsync(CompanyMvcClient);

            CompanyApiClient = _factory.CreateClient(options);
            CompanyApiClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", await CreateCompanyTokenAsync());
        }

        public async Task DisposeAsync()
        {
            CompanyMvcClient?.Dispose();
            CompanyApiClient?.Dispose();

            if (_factory is not null)
                await _factory.DisposeAsync();
        }

        /// <summary>Reveals the candidate's identity on the seeded application.</summary>
        public Task RevealIdentityAsync() => SetIdentityRevealedAsync(true);

        /// <summary>Returns the seeded application to the blind stage.</summary>
        public Task RestoreBlindStageAsync() => SetIdentityRevealedAsync(false);

        private async Task SetIdentityRevealedAsync(bool revealed)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var application = await db.Applications.SingleAsync(a => a.Id == ApplicationId);
            application.IsIdentityRevealed = revealed;

            await db.SaveChangesAsync();
        }

        private async Task SeedAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var sp = scope.ServiceProvider;

            var db = sp.GetRequiredService<ApplicationDbContext>();
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();

            foreach (var role in new[] { "Admin", "Student", "Company" })
            {
                if (!await roleManager.RoleExistsAsync(role))
                    await roleManager.CreateAsync(new IdentityRole(role));
            }

            var company = new ApplicationUser
            {
                UserName = CompanyEmail,
                Email = CompanyEmail,
                FullName = "Test Sirketi A.S.",
                EmailConfirmed = true,
                RoleType = UserRole.Company
            };

            var companyCreated = await userManager.CreateAsync(company, Password);
            Assert.True(companyCreated.Succeeded,
                string.Join("; ", companyCreated.Errors.Select(e => e.Description)));

            await userManager.AddToRoleAsync(company, "Company");

            var student = new ApplicationUser
            {
                UserName = StudentEmail,
                Email = StudentEmail,
                FullName = StudentFullName,
                PhoneNumber = StudentPhone,
                EmailConfirmed = true,
                RoleType = UserRole.Student
            };

            var studentCreated = await userManager.CreateAsync(student, Password);
            Assert.True(studentCreated.Succeeded,
                string.Join("; ", studentCreated.Errors.Select(e => e.Description)));

            await userManager.AddToRoleAsync(student, "Student");

            var companyProfile = new CompanyProfile
            {
                UserId = company.Id,
                CompanyName = "Test Sirketi A.S.",
                IsApproved = true
            };

            db.CompanyProfiles.Add(companyProfile);

            var profile = new StudentProfile
            {
                UserId = student.Id,
                University = StudentUniversity,
                Faculty = StudentFaculty,
                Major = StudentMajor,
                AcademicYear = 3,
                Bio = StudentBio,
                LinkedInUrl = StudentLinkedIn,
                GitHubUrl = "https://github.com/ayseyilmaz",
                PortfolioUrl = StudentPortfolio
            };

            db.StudentProfiles.Add(profile);
            await db.SaveChangesAsync();

            StudentProfileId = profile.Id;

            var skill = new Skill { Name = "ASP.NET Core" };
            db.Skills.Add(skill);
            await db.SaveChangesAsync();

            db.StudentSkills.Add(new StudentSkill
            {
                StudentProfileId = profile.Id,
                SkillId = skill.Id
            });

            var project = new Project
            {
                StudentProfileId = profile.Id,
                Title = ProjectTitle,
                Description = ProjectDescription,
                RepositoryUrl = StudentRepositoryUrl,
                DemoUrl = StudentDemoUrl,
                FilePath = StudentPhotoPath,
                EvaluationStatus = ProjectEvaluationStatus.Evaluated
            };

            db.Projects.Add(project);
            await db.SaveChangesAsync();

            db.ProjectEvaluations.Add(new ProjectEvaluation
            {
                ProjectId = project.Id,
                Score = 80m,
                StrengthPoints = "Temiz katmanli mimari.",
                WeaknessPoints = "Test kapsami dusuk.",
                ImprovementSuggestions = "Birim testleri ekleyin."
            });

            var opportunity = new Opportunity
            {
                CompanyProfileId = companyProfile.Id,
                Title = "Backend Gelistirici Stajyeri",
                Description = "ASP.NET Core ve SQL Server ile calisacak stajyer.",
                RequiredSkills = "C#, ASP.NET Core, SQL Server",
                Requirements = "3. sinif ogrencisi.",
                Deadline = DateTime.UtcNow.AddMonths(1),
                IsActive = true
            };

            db.Opportunities.Add(opportunity);
            await db.SaveChangesAsync();

            OpportunityId = opportunity.Id;

            var application = new Application
            {
                StudentProfileId = profile.Id,
                OpportunityId = opportunity.Id,
                CvFilePath = $"/uploads/cvs/{CvFileName}",
                IsBlindApplication = true,
                IsIdentityRevealed = false,
                Status = ApplicationStatus.Pending,
                MatchPercentage = 67m,
                TechnicalSkillFitScore = 80m,
                ProjectQualityScore = 60m,
                DomainRelevanceScore = 50m,
                MatchStatus = GraduationProject.DTOs.AI.AiEvaluationStatus.Success,
                MatchSummary = "Orta uyum"
            };

            db.Applications.Add(application);
            await db.SaveChangesAsync();

            ApplicationId = application.Id;

            db.Messages.Add(new Message
            {
                ApplicationId = application.Id,
                SenderUserId = student.Id,
                ReceiverUserId = company.Id,
                Content = "Merhaba, basvurumu degerlendirirseniz sevinirim."
            });

            await db.SaveChangesAsync();
        }

        private async Task<string> CreateCompanyTokenAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var sp = scope.ServiceProvider;

            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var jwtService = sp.GetRequiredService<JwtService>();

            var company = await userManager.FindByEmailAsync(CompanyEmail);
            Assert.NotNull(company);

            return await jwtService.GenerateTokenAsync(company!);
        }

        /// <summary>
        /// Signs in through the real login form, antiforgery token included, so the MVC
        /// requests carry a genuine Identity cookie.
        /// </summary>
        private static async Task SignInWithCookieAsync(HttpClient client)
        {
            var loginPage = await client.GetAsync("/Auth/Login");
            loginPage.EnsureSuccessStatusCode();

            var html = await loginPage.Content.ReadAsStringAsync();

            var token = Regex.Match(
                html,
                "name=\"__RequestVerificationToken\"[^>]*value=\"(?<token>[^\"]+)\"")
                .Groups["token"].Value;

            if (string.IsNullOrEmpty(token))
            {
                token = Regex.Match(
                    html,
                    "value=\"(?<token>[^\"]+)\"[^>]*name=\"__RequestVerificationToken\"")
                    .Groups["token"].Value;
            }

            Assert.False(string.IsNullOrEmpty(token), "No antiforgery token on the login page.");

            var response = await client.PostAsync("/Auth/Login", new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["Email"] = CompanyEmail,
                    ["Password"] = Password,
                    ["RememberMe"] = "false",
                    ["__RequestVerificationToken"] = token
                }));

            // A successful form login redirects; a failed one re-renders the view with 200.
            Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
        }
    }
}
