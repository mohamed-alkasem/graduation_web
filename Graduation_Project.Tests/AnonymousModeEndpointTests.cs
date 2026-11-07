using System.Net;

namespace Graduation_Project.Tests
{
    /// <summary>
    /// Anonymous Mode, asserted at the HTTP boundary.
    ///
    /// Every company-role endpoint that returns candidate data is requested as a signed-in
    /// company, and the response body is searched for each protected value. Searching the
    /// serialised body is deliberate: it catches a view that reads a field the projection
    /// withheld, and a controller that assembles its own anonymous object instead of using
    /// the DTO. Both have happened in this codebase.
    ///
    /// The gate is the blind stage of the application - a blind application whose identity
    /// the candidate has not revealed. <see cref="Revealing_identity_restores_the_fields"/>
    /// checks the other side of it.
    /// </summary>
    public class AnonymousModeEndpointTests : IClassFixture<CompanySurfaceFixture>
    {
        private readonly CompanySurfaceFixture _fixture;

        public AnonymousModeEndpointTests(CompanySurfaceFixture fixture)
        {
            _fixture = fixture;
        }

        /// <summary>
        /// Every company-role endpoint that returns candidate data.
        ///
        /// Excluded after inspection, because they return no candidate data at all:
        /// /CompanyDashboard and /api/dashboard/company (counts and the company's own
        /// name only), /CompanyProfile and /api/profile/company (the company's own
        /// record), /CompanyOpportunities and /api/company/opportunities (postings).
        /// </summary>
        public static TheoryData<string, bool> CandidateDataEndpoints => new()
        {
            // path, isApi
            { "/Applications/OpportunityApplicants?opportunityId={opportunityId}", false },
            { "/Applications/Filter?opportunityId={opportunityId}", false },
            { "/Applications/ApplicantProfile?applicationId={applicationId}", false },
            { "/StudentSearch", false },
            { "/StudentSearch/Profile?id={studentProfileId}", false },
            { "/Messages", false },
            { "/api/applications/opportunity/{opportunityId}", true },
            { "/api/applications/{applicationId}/profile", true },
            { "/api/messages", true }
        };

        /// <summary>
        /// Values that must not appear in any company-facing response during the blind
        /// stage, each paired with the field it represents from the specification:
        /// name, photo, gender, nationality, date of birth, contact details, institution,
        /// degree, certificates, soft skills, repository URL, free-text description.
        ///
        /// Gender, nationality, date of birth, certificates and soft skills have no
        /// column in this schema, so there is no value to seed; their absence is asserted
        /// structurally in <see cref="Fields_with_no_column_cannot_be_returned"/>.
        /// </summary>
        public static TheoryData<string, string> ProtectedValues => new()
        {
            { "name", CompanySurfaceFixture.StudentFullName },
            { "contact details (e-mail)", CompanySurfaceFixture.StudentEmail },
            { "contact details (phone)", CompanySurfaceFixture.StudentPhone },
            { "contact details (LinkedIn)", CompanySurfaceFixture.StudentLinkedIn },
            { "contact details (portfolio)", CompanySurfaceFixture.StudentPortfolio },
            { "institution", CompanySurfaceFixture.StudentUniversity },
            { "institution (faculty)", CompanySurfaceFixture.StudentFaculty },
            { "degree", CompanySurfaceFixture.StudentMajor },
            { "repository URL", CompanySurfaceFixture.StudentRepositoryUrl },
            { "demo URL", CompanySurfaceFixture.StudentDemoUrl },
            { "photo / uploaded file path", CompanySurfaceFixture.StudentPhotoPath },
            { "free-text description (bio)", CompanySurfaceFixture.StudentBio },
            { "free-text description (project)", CompanySurfaceFixture.ProjectDescription },
            { "CV file name", CompanySurfaceFixture.CvFileName }
        };

        private string Resolve(string template) => template
            .Replace("{opportunityId}", _fixture.OpportunityId.ToString())
            .Replace("{applicationId}", _fixture.ApplicationId.ToString())
            .Replace("{studentProfileId}", _fixture.StudentProfileId.ToString());

        private async Task<string> GetBodyAsync(string template, bool isApi)
        {
            var client = isApi ? _fixture.CompanyApiClient : _fixture.CompanyMvcClient;
            var response = await client.GetAsync(Resolve(template));

            // The endpoint must be reachable as a company; an auth failure would make the
            // "no identity in the body" assertion vacuously true.
            Assert.True(
                response.StatusCode == HttpStatusCode.OK,
                $"{template} returned {(int)response.StatusCode} {response.StatusCode}");

            return await response.Content.ReadAsStringAsync();
        }

        [Theory]
        [MemberData(nameof(CandidateDataEndpoints))]
        public async Task Endpoint_is_reachable_as_a_company(string template, bool isApi)
        {
            var body = await GetBodyAsync(template, isApi);

            Assert.False(string.IsNullOrWhiteSpace(body));
        }

        /// <summary>
        /// The cross product: every protected value against every endpoint.
        /// </summary>
        [Theory]
        [MemberData(nameof(CandidateDataEndpoints))]
        public async Task Blind_stage_response_contains_no_protected_value(string template, bool isApi)
        {
            var body = await GetBodyAsync(template, isApi);

            foreach (var row in ProtectedValues)
            {
                var field = (string)row[0];
                var value = (string)row[1];

                // Named assertion, so a failure says which field leaked from which
                // endpoint rather than only that some string was found.
                Assert.False(
                    body.Contains(value, StringComparison.OrdinalIgnoreCase),
                    $"{template} leaked {field}: \"{value}\"");
            }
        }

        /// <summary>
        /// The anonymous display name is what should be shown instead of the real one, on
        /// the surfaces that show a name at all.
        /// </summary>
        [Theory]
        [InlineData("/Applications/ApplicantProfile?applicationId={applicationId}", false)]
        [InlineData("/api/applications/{applicationId}/profile", true)]
        public async Task Blind_stage_shows_the_anonymous_placeholder(string template, bool isApi)
        {
            var body = await GetBodyAsync(template, isApi);

            Assert.Contains("Anonim Aday", body);
        }

        /// <summary>
        /// Screening substance has to survive, or the blind stage is useless to the
        /// company: skills, the project title and the evaluation score remain.
        /// </summary>
        [Fact]
        public async Task Blind_stage_still_returns_screening_substance()
        {
            var body = await GetBodyAsync(
                "/api/applications/{applicationId}/profile", isApi: true);

            Assert.Contains("ASP.NET Core", body);
            Assert.Contains(CompanySurfaceFixture.ProjectTitle, body);
            Assert.Contains("80", body);
        }

        /// <summary>
        /// The CV carries the candidate's name in full, so it must not be downloadable
        /// during the blind stage - and it must not be served as a static file either.
        /// </summary>
        [Fact]
        public async Task Cv_is_not_reachable_during_the_blind_stage()
        {
            var download = await _fixture.CompanyMvcClient.GetAsync(
                $"/Applications/DownloadCv?applicationId={_fixture.ApplicationId}");

            Assert.NotEqual(HttpStatusCode.OK, download.StatusCode);

            var body = await download.Content.ReadAsStringAsync();
            Assert.DoesNotContain(CompanySurfaceFixture.CvFileName, body);

            // The same file by direct path: blocked before the static file handler.
            var direct = await _fixture.CompanyMvcClient.GetAsync(
                $"/uploads/cvs/{CompanySurfaceFixture.CvFileName}");

            Assert.Equal(HttpStatusCode.NotFound, direct.StatusCode);
        }

        /// <summary>
        /// Gender, nationality, date of birth, certificates and soft skills are listed in
        /// the specification but have no column in this schema, so no endpoint can return
        /// them. Asserted on the model rather than on a response, because the correct
        /// evidence is that the data does not exist.
        /// </summary>
        [Theory]
        [InlineData("Gender")]
        [InlineData("Nationality")]
        [InlineData("DateOfBirth")]
        [InlineData("BirthDate")]
        [InlineData("Certificate")]
        [InlineData("Certificates")]
        [InlineData("SoftSkill")]
        [InlineData("SoftSkills")]
        [InlineData("PhotoPath")]
        [InlineData("PhotoUrl")]
        [InlineData("ProfilePicture")]
        public void Fields_with_no_column_cannot_be_returned(string propertyName)
        {
            var entities = new[]
            {
                typeof(GraduationProject.Models.StudentProfile),
                typeof(GraduationProject.Models.Identity.ApplicationUser),
                typeof(GraduationProject.Models.Project),
                typeof(GraduationProject.DTOs.Screening.CandidateScreeningDto),
                typeof(GraduationProject.DTOs.Screening.ScreeningProjectDto)
            };

            foreach (var type in entities)
            {
                Assert.Null(type.GetProperty(propertyName));
            }
        }

        /// <summary>
        /// The gate opens: once the candidate reveals their identity the same endpoints
        /// return the previously withheld fields. Runs last and mutates the shared
        /// fixture, so it reveals and then restores the blind state.
        /// </summary>
        [Fact]
        public async Task Revealing_identity_restores_the_fields()
        {
            await _fixture.RevealIdentityAsync();

            try
            {
                var body = await GetBodyAsync(
                    "/api/applications/{applicationId}/profile", isApi: true);

                Assert.Contains(CompanySurfaceFixture.StudentFullName, body);
                Assert.Contains(CompanySurfaceFixture.StudentUniversity, body);
                Assert.Contains(CompanySurfaceFixture.StudentMajor, body);
                Assert.Contains(CompanySurfaceFixture.StudentRepositoryUrl, body);
            }
            finally
            {
                await _fixture.RestoreBlindStageAsync();
            }
        }
    }
}
