# TESTS.md — test suite as of the `revision-final` branch

```
dotnet test Graduation_Project.Tests/Graduation_Project.Tests.csproj
Passed!  -  Failed: 0, Passed: 137, Skipped: 0, Total: 137
```

Run on 2026-11-07. 137 discovered test cases from 65 `[Fact]`/`[Theory]` methods; the
count differs because each `[Theory]` expands to one case per `InlineData`/`MemberData` row.

No test calls Azure OpenAI. The integration tests host the application in-process with the
Azure endpoint pointed at `http://127.0.0.1:9/` (the discard port) and a literal dummy key,
and none of the endpoints they exercise invokes the model.

---

## 1. Tests per area

| Area | Test class | Passed / total |
|---|---|---:|
| Match score arithmetic, normalisation and the alias map | `MatchScoreCalculatorTests` | **47 / 47** |
| Anonymous Mode at the HTTP boundary (integration) | `AnonymousModeEndpointTests` | **34 / 34** |
| Model-boundary sanitisation of the candidate payload | `CandidatePayloadSanitisationTests` | **14 / 14** |
| Screening projection (unit) | `CandidateScreeningProjectionTests` | **13 / 13** |
| Description truncation before sending | `PromptTruncationTests` | **10 / 10** |
| Account deletion / withdrawal | `AccountDeletionTests` | **9 / 9** |
| Match weight configuration and validation | `MatchWeightsConfigurationTests` | **6 / 6** |
| Project-evaluation path privacy and persistence | `ProjectEvaluationPrivacyTests` | **3 / 3** |
| Scaffold placeholder | `UnitTest1` | 1 / 1 |
| **Total** | | **137 / 137** |

---

## 2. Anonymous Mode tests and the endpoints they cover

`Graduation_Project.Tests/AnonymousModeEndpointTests.cs`, fixture
`Graduation_Project.Tests/CompanySurfaceFixture.cs`.

The application is hosted in-process. The company signs in twice: through the real login
form, antiforgery token included, for an Identity cookie on the MVC surfaces, and with a
real JWT minted by the application's own `JwtService` for the API surfaces. The seeded
application is blind and unrevealed.

### 2.1 Endpoints covered

Nine endpoints, each requested as the signed-in company. Every one is asserted to return
HTTP 200 first, so a "no identity in the body" assertion cannot pass merely because the
request was rejected.

| # | Endpoint | Auth | Controller |
|---|---|---|---|
| 1 | `GET /Applications/OpportunityApplicants?opportunityId=` | cookie | `ApplicationsController.OpportunityApplicants` |
| 2 | `GET /Applications/Filter?opportunityId=` | cookie | `ApplicationsController.Filter` |
| 3 | `GET /Applications/ApplicantProfile?applicationId=` | cookie | `ApplicationsController.ApplicantProfile` |
| 4 | `GET /StudentSearch` | cookie | `StudentSearchController.Index` |
| 5 | `GET /StudentSearch/Profile?id=` | cookie | `StudentSearchController.Profile` |
| 6 | `GET /Messages` | cookie | `MessagesController.Index` |
| 7 | `GET /api/applications/opportunity/{id}` | Bearer | `ApplicationsApiController.GetApplicants` |
| 8 | `GET /api/applications/{id}/profile` | Bearer | `ApplicationsApiController.GetApplicantProfile` |
| 9 | `GET /api/messages` | Bearer | `MessagesApiController.GetConversations` |

Plus, separately:

| Endpoint | Assertion |
|---|---|
| `GET /Applications/DownloadCv?applicationId=` | not 200 while blind, and the response body does not contain the CV file name |
| `GET /uploads/cvs/<file>.pdf` | 404 — blocked by the middleware guard before the static-file handler |

**Company-role endpoints deliberately excluded**, after inspecting what each returns:
`/CompanyDashboard` and `/api/dashboard/company` (counts and the company's own name only —
`CompanyDashboardViewModel` has four properties, none of them candidate data),
`/CompanyProfile` and `/api/profile/company` (the company's own record),
`/CompanyOpportunities` and `/api/company/opportunities` (postings).

### 2.2 Protected values asserted absent

Each of the nine endpoint bodies is searched, case-insensitively, for every seeded value
below. 14 values × 9 endpoints = 126 substring assertions, reported as 9 test cases.

| Specification field | Seeded value |
|---|---|
| name | `Ayse Yilmaz` |
| contact details — e-mail | `ayse.yilmaz@example.com` |
| contact details — phone | `+905551234567` |
| contact details — LinkedIn | `https://linkedin.com/in/ayseyilmaz` |
| contact details — portfolio | `https://ayseyilmaz.dev` |
| institution | `Isparta Uygulamali Bilimler Universitesi` |
| institution — faculty | `Teknoloji Fakultesi` |
| degree | `Bilgisayar Muhendisligi` |
| repository URL | `https://github.com/ayseyilmaz/stok-takip` |
| demo URL | `https://ayseyilmaz.dev/demo` |
| photo / uploaded file path | `/uploads/photos/ayse-yilmaz.jpg` |
| free-text description — bio | `Merhaba, ben Ayse Yilmaz. Isparta'da yasiyorum.` |
| free-text description — project | `Kadin dogum klinigi icin ASP.NET Core ile yazdigim…` |
| CV file name | `ayse-yilmaz-cv.pdf` |

**Gender, nationality, date of birth, certificates and soft skills have no column in this
schema**, so there is no value to seed and no endpoint that could return them. Their absence
is asserted structurally instead, by reflection over `StudentProfile`, `ApplicationUser`,
`Project`, `CandidateScreeningDto` and `ScreeningProjectDto`
(`Fields_with_no_column_cannot_be_returned`, 11 cases).

### 2.3 The 34 cases

| Test | Cases | What it asserts |
|---|---:|---|
| `Endpoint_is_reachable_as_a_company` | 9 | each endpoint returns 200 for a company |
| `Blind_stage_response_contains_no_protected_value` | 9 | none of the 14 values appears in the body |
| `Fields_with_no_column_cannot_be_returned` | 11 | the five absent field groups have no property on any entity or DTO |
| `Blind_stage_shows_the_anonymous_placeholder` | 2 | `Anonim Aday` is shown instead of a name (MVC + API profile) |
| `Blind_stage_still_returns_screening_substance` | 1 | skills, project title and the evaluation score are still returned |
| `Cv_is_not_reachable_during_the_blind_stage` | 1 | `DownloadCv` is refused; the static path 404s |
| `Revealing_identity_restores_the_fields` | 1 | after reveal, name, institution, degree and repository URL come back |

The last test mutates the shared fixture and restores it in a `finally` block; xUnit runs
cases within a class sequentially, so no other case observes the revealed state.

### 2.4 Why the body is searched rather than the projection asserted

Both defects found in this task were invisible to projection-level assertions:

- The MVC applicants list never used the projection. It rendered `item.CvFilePath` from the
  raw entity, so the CV path leaked on two endpoints. `Blind_stage_response_contains_no_protected_value`
  caught it on `/Applications/OpportunityApplicants` and `/Applications/Filter`.
- `GetByIdWithDetailsAsync` loaded no projects and no skill tags, so the API profile returned
  a candidate with no evidence. `Blind_stage_still_returns_screening_substance` caught it.

---

## 3. Other test groups in brief

| Group | Notable cases |
|---|---|
| `MatchScoreCalculatorTests` | `Tag_matching_is_exact_after_normalisation` (20 pairs, asserted symmetrically), `React_native_does_not_satisfy_a_react_requirement`, `Aliases_are_applied_to_both_sides_of_the_comparison`, the three component formulas, clamp-before-weight, unmeasurable components |
| `CandidatePayloadSanitisationTests` | identity never reaches the model payload; `Technology_names_that_look_like_hosts_survive_scrubbing` (4 cases) and `Real_hosts_are_still_redacted` (4 cases) |
| `PromptTruncationTests` | the 4000-character limit at and either side of the boundary, `Candidate_payload_truncates_each_project_description`, `Scrubbing_happens_before_truncation` |
| `ProjectEvaluationPrivacyTests` | identity scrubbed from the text sent for evaluation, repository URL never sent, only parsed fields persisted (`RawAiResponse` has no mapped property) |
| `AccountDeletionTests` | profile, identity row, projects, evaluations, applications, match scores, messages and notifications removed; posting, company and other students survive; unknown and blank user ids rejected |
| `CandidateScreeningProjectionTests` | institution/degree/free text withheld while blind, restored on reveal, screening substance retained |

The `StudentProfile → Applications` cascade is a database constraint, so it is verified
against SQL Server rather than in these tests: every migration was applied to a throwaway
database, the resulting foreign keys were read back from `sys.foreign_keys`, and the database
was dropped. Result recorded in `SYSTEM_SPEC.md` §e.
