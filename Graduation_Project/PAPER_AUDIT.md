# PAPER_AUDIT.md

Audit of the implementation against the description in the paper under review.
Read-only inspection — no code was modified while producing this document.

Repository git root: `D:/Graduation_Project`
Project directory: `D:/Graduation_Project/Graduation_Project`
Branch inspected: `onalti`

---

## 1. Where is the final candidate–posting match score computed?

**Answer: the weighted five-component computation does not exist anywhere in the codebase.
The final percentage is returned directly by the language model.**

This is the case the task calls "returned directly by the model". There is no arithmetic
of any kind applied to the model's number.

### The actual data path

| Step | Location | What happens |
|---|---|---|
| 1 | `Services/AiEvaluationService.cs:123-136` | System prompt asks the model for `{"matchPercentage": 0, "summary": "..."}` |
| 2 | `Services/AiEvaluationService.cs:149-154` | `CompleteChatAsync` is called |
| 3 | `Services/AiEvaluationService.cs:163-168` | Response deserialised into `CvMatchJson` |
| 4 | `Services/AiEvaluationService.cs:172` | `MatchPercentage = NormalizeScore(json?.MatchPercentage ?? 0)` |
| 5 | `Services/ApplicationService.cs:61` | Written straight onto the `Application` entity |
| 6 | `Controllers/ApplicationsController.cs:133`, `Controllers/Api/ApplicationsApiController.cs:81,108` | Displayed / returned to the company |

`NormalizeScore` (`Services/AiEvaluationService.cs:216-221`) is the **only** post-processing
applied. It is a clamp to 0–100, not a weighting:

```csharp
private static decimal NormalizeScore(decimal score)
{
    if (score < 0) return 0;
    if (score > 100) return 100;
    return score;
}
```

### Are the five components computed separately anywhere?

No. There is no code that computes technical skill fit, project quality, domain relevance,
education, or soft skills as separate values. The model emits one opaque number.

### Are the weights stored anywhere?

**No — not as constants, not in config, not in the database, not on an admin screen.**

- `appsettings.json` — searched, no weighting section (full file is 23 lines; contents in §5).
- No `MatchWeights`, `Weight`, or similar class exists under `Options/` — that directory
  contains exactly one file, `AzureOpenAiOptions.cs`, with three properties.
- A repository-wide search for `0.35`, `0.25`, `0.20`, `0.15`, `0.10`, `weight`, `ağırlık`
  across `*.cs`, `*.cshtml`, `*.json` (excluding `bin/`, `obj/`, `Migrations/`) returned
  **only CSS `font-weight` declarations** in view files and unrelated Flutter package
  version strings. No numeric weighting constant exists in the project.
- No migration defines a weights table. No admin controller exposes weight editing
  (`Controllers/AdminController.cs` is 892 bytes and does not touch scoring).

### Consequence for the paper

The paper's claim that the score is a weighted sum of five components with weights
35/25/20/10/10 **does not describe this implementation**. Two of the five components have
no data source in the system at all — see §4 — so the described formula could not be
computed from the current schema even if the arithmetic were added.

---

## 2. Anonymous Mode / identity masking

### Where it is implemented — layer by layer

Masking is implemented at the **controller / presentation layer only**. It is *not* a
data-access projection. `Models/Application .cs:17,20` stores two flags:

```csharp
public bool IsBlindApplication { get; set; } = false;   // line 17
public bool IsIdentityRevealed { get; set; } = false;   // line 20
```

Three independent, hand-written masking sites exist:

| # | Site | Condition used |
|---|---|---|
| A | `Controllers/ApplicationsController.cs:110` | `IsBlindApplication && !IsIdentityRevealed` |
| B | `Controllers/Api/ApplicationsApiController.cs:99` | `IsBlindApplication && !IsIdentityRevealed` |
| C | `Controllers/Api/ApplicationsApiController.cs:78` | `IsBlindApplication` **only** |
| D | `Services/MessageService.cs:96-101` | `IsBlindApplication && !IsIdentityRevealed && userId == companyUserId` → name replaced with `"Anonim Aday"` |

### Exactly which fields are masked

At sites A and B, exactly **three** fields:

- `FullName` (`ApplicationsController.cs:119`, `ApplicationsApiController.cs:113`)
- `Email` (`ApplicationsController.cs:120`, `ApplicationsApiController.cs:114`)
- `PhoneNumber` (`ApplicationsController.cs:121`, `ApplicationsApiController.cs:115`)

### Which identifying fields are NOT masked

Returned in full even when the application is blind:

- `LinkedInUrl` — `ApplicationsController.cs:137` / `ApplicationsApiController.cs:121`
- `GitHubUrl` — `ApplicationsController.cs:138` / `ApplicationsApiController.cs:122`
- `PortfolioUrl` — `ApplicationsController.cs:139` / `ApplicationsApiController.cs:123`
- `University`, `Faculty`, `Major`, `AcademicYear`, `Bio`
- Per-project `RepositoryUrl` and `DemoUrl` — `ApplicationsApiController.cs:130`
- **`CvFilePath`** — `ApplicationsController.cs:141`, `ApplicationsApiController.cs:110,84`

A GitHub or LinkedIn URL identifies a candidate as directly as a name does. Masking three
fields while returning the candidate's repository profile does not achieve anonymity.

### Can a client bypass it?

**Yes — three concrete bypasses. It is not a mandatory server-side projection.**

1. **The CV file itself.** `cvFilePath` is returned to the company on both the list endpoint
   (`ApplicationsApiController.cs:84`) and the profile endpoint (`:110`), for blind
   applications, with no gate. The file is the candidate's own PDF CV, served as a static
   file from `wwwroot/uploads/cvs/` (`Program.cs:140`, `app.UseStaticFiles()`). It contains
   the real name, e-mail and phone. Downloading it defeats Anonymous Mode entirely.
   There is no authorization check on that path — the GUID filename is the only protection.

2. **Inconsistent condition at `ApplicationsApiController.cs:78`.** The list endpoint tests
   `IsBlindApplication` alone and ignores `IsIdentityRevealed`, while the profile endpoint
   at `:99` tests both. The two endpoints disagree about the same application.

3. **`StudentSearchController` has no masking at all.** `Controllers/StudentSearchController.cs:27-95`
   is `[Authorize(Roles = "Company")]` and returns full `StudentProfile` entities including
   `User.FullName` (`:32`, `:39`) and the profile view. A company that has an anonymous
   applicant can search that student by university/faculty/skill/project title and read the
   unmasked profile. `Profile(int id)` at `:79-95` returns
   `GetFullStudentProfileByIdAsync(id)` with no blind check whatsoever.

Because masking is applied per-controller by hand rather than in a projection, each new
endpoint must reimplement it — and as of today, one of four does not.

### CRITICAL: does `cvText` sent to Azure OpenAI still contain identity data?

**Yes. The full, unmodified CV text — including name, e-mail, phone and any URLs printed
in the CV — is sent to Azure OpenAI. There is no sanitisation of any kind.**

Traced call chain:

1. `Controllers/ApplicationsController.cs:57` (MVC) and
   `Controllers/Api/ApplicationsApiController.cs:50` (API):
   `var cvText = await _cvTextExtractorService.ExtractTextAsync(cvFile);`

2. `Services/CvTextExtractorService.cs:40-72` — `ExtractFromPdfAsync` concatenates **every
   word of every page** of the uploaded PDF:
   ```csharp
   foreach (var page in document.GetPages())
   {
       var words = page.GetWords();
       sb.AppendLine(string.Join(" ", words.Select(w => w.Text)));
   }
   ```
   No redaction, no field selection. For `.txt` CVs (`:24-29`) the file is read whole.

3. `Controllers/ApplicationsController.cs:59` / `ApplicationsApiController.cs:52` pass it to
   `ApplyToOpportunityAsync(student.Id, dto, relativePath, cvText)`.

4. `Services/ApplicationService.cs:47-54` passes it through untouched:
   ```csharp
   var effectiveCvText = string.IsNullOrWhiteSpace(cvText) ? "..." : cvText;
   var matchResult = await _aiEvaluationService.MatchCvToOpportunityAsync(
       effectiveCvText, opportunity.Description, opportunity.RequiredSkills);
   ```

5. `Services/AiEvaluationService.cs:138-147` interpolates it directly into the user prompt:
   ```csharp
   var userPrompt = $"""
   CV Text:
   {cvText}
   ...
   """;
   ```

**`dto.IsBlindApplication` is never consulted on this path.** The flag is stored at
`ApplicationService.cs:63` *after* the model call at `:51` has already happened. A candidate
who ticks "apply anonymously" has their full identity sent to Azure OpenAI regardless.

---

## 3. What is actually sent to the model?

### `EvaluateProjectAsync` — `Services/AiEvaluationService.cs:42-79`

Signature: `EvaluateProjectAsync(string projectTitle, string projectDescription)`
Called from `Services/ProjectService.cs:91` as
`EvaluateProjectAsync(project.Title, project.Description)`.

Fields in the prompt — exactly two:

| Field | Source | Prompt location |
|---|---|---|
| `projectTitle` | `Project.Title` | `AiEvaluationService.cs:67` |
| `projectDescription` | `Project.Description` | `AiEvaluationService.cs:70` |

Not sent: `RepositoryUrl`, `DemoUrl`, `FilePath`, student identity, skills.
Note the project's uploaded file is *not* read — evaluation is on the description text only.

### `MatchCvToOpportunityAsync` — `Services/AiEvaluationService.cs:119-154`

Fields in the prompt — exactly three:

| Field | Source | Prompt location |
|---|---|---|
| `cvText` | **entire raw text of the uploaded CV PDF/TXT** | `AiEvaluationService.cs:140` |
| `opportunityDescription` | `Opportunity.Description` | `AiEvaluationService.cs:143` |
| `requiredSkills` | `Opportunity.RequiredSkills` (free-text string) | `AiEvaluationService.cs:146` |

`cvText` is unbounded free text — whatever the candidate's PDF contains. The structured
`StudentProfile` (university, skills, projects) is **not** sent; the model sees only the CV
document. `Opportunity.Requirements` is also not sent.

---

## 4. Are certificates, education entries, or soft skills verified?

**Certificates and soft skills do not exist in the system at all. Education exists only as
four free-text/int fields, self-reported, stored as-is, never verified.**

A repository-wide case-insensitive search across `Models/`, `Services/`, `Controllers/` for
`certificate`, `sertifika`, `education`, `softskill`, `IsVerified`, `Verified` returned
**zero matches**.

`Models/` contains exactly these entities: `Application`, `CompanyProfile`, `Message`,
`Notification`, `Opportunity`, `Project`, `ProjectEvaluation`, `Skill`, `StudentProfile`,
`StudentSkill`, `ApplicationUser`, `BaseEntity`. There is no `Certificate` entity, no
`Education` entity, no `SoftSkill` entity.

| Item | Exists? | Storage | Verification |
|---|---|---|---|
| Certificates | **No entity** | — | n/a |
| Education | Partially | `StudentProfile.University`, `.Faculty`, `.Major` (free-text `string`), `.AcademicYear` (`int`) — `Models/StudentProfile .cs:12-15` | **None.** No institution registry, no domain check, no document upload, no approval workflow |
| Soft skills | **No entity** | — | n/a |
| Technical skills | Yes | `Skill` / `StudentSkill` join — `Models/Skill .cs`, `Models/StudentSkill.cs` | **None.** Self-asserted; no endorsement, test, or evidence link |

There is no admin review queue and no `IsVerified`/`VerifiedAt`/`VerifiedBy` column on any
entity or in any migration.

**Consequence for the paper:** two of the five components the paper describes — education
(10%) and soft skills (10%) — have no verified data source. Soft skills have no data source
whatsoever. Any claim of verification would be inaccurate.

---

## 5. Current effective model configuration

`Options/AzureOpenAiOptions.cs` defines only three properties:

```csharp
public string Endpoint { get; set; } = string.Empty;
public string ApiKey { get; set; } = string.Empty;
public string DeploymentName { get; set; } = string.Empty;
```

Bound at `Program.cs:92-93`. There is no temperature, token, retry or timeout setting.

| Parameter | Effective value today | Where it comes from |
|---|---|---|
| Endpoint | `https://myopenaitest-isubu.openai.azure.com/` | `appsettings.json:6` (explicit) |
| Deployment name | `gpt-4o` | `appsettings.json:8` (explicit) |
| Model version | **Not pinned anywhere.** Resolved by whatever the Azure deployment `gpt-4o` points to | — |
| Azure region | **Not in code.** Implied by the endpoint host only; not independently recorded | — |
| Temperature | **Service default — never set.** `CompleteChatAsync` is called with no `ChatCompletionOptions` at `AiEvaluationService.cs:74-79` and `:149-154` | implicit |
| Max output tokens | **Service default — never set.** Same two call sites | implicit |
| Retry count | **Azure SDK transport default — never configured.** No `AzureOpenAIClientOptions` is passed to the `AzureOpenAIClient` constructor (`AiEvaluationService.cs:35-37`). No application-level retry exists | implicit |
| Timeout | **Azure SDK transport default — never configured.** Same | implicit |

Every value the paper needs to report other than endpoint and deployment name is currently
an unstated library default. Nothing is logged at startup, so the values actually in use
cannot be verified from the running system either.

Related gap: `CleanJson` (`:190-214`) strips markdown fences but the parsed object is never
validated. On any failure both methods return a **score of 0** (`:110` and `:183`), which is
indistinguishable from a genuine evaluation of zero — including in the database
(`ApplicationService.cs:61`) and in company-facing filters (`Repositories/ApplicationRepository.cs:49`,
which filters on `MatchPercentage >= filter.MinMatch`).

---

## 6. Secrets

### Command run

```
git log --all --oneline -- "**/appsettings*.json"
```

**Output: empty.** Also empty for `git log --all --oneline -- appsettings.json` and
`git log --all --oneline -- "*appsettings*"` from the git root.

### Finding: `appsettings.json` was NEVER committed to this repository.

Verified three ways from the git root `D:/Graduation_Project`:

1. `git ls-files | grep -i appsettings` → no output, exit 1. Not tracked in the working tree.
2. `git log --all ...` over every branch → no commits touch any `appsettings*.json`.
3. `git check-ignore -v Graduation_Project/appsettings.json` →
   `.gitignore:483:appsettings.json  Graduation_Project/appsettings.json`

The root `.gitignore` excludes `appsettings.json` at line 483 and
`appsettings.Development.json` at line 484.

**So the live key and JWT secret are not in git history, and no history rewrite is needed.**
The task brief anticipated they might be; they are not. This is good news and it means the
`git filter-repo` / BFG step that would otherwise be required can be skipped entirely.

### What IS exposed

The secrets are exposed **on disk in the working tree**, not in git:

- `appsettings.json:7` — `AzureOpenAI:ApiKey`, a real 84-character Azure key
- `appsettings.json:11` — `Jwt:SecretKey` = `KariyerKoprusuSuperSecretKey2026!@#$%^&*()`

Rotation is still required — the file has been distributed outside git. Note
`../Graduation_Project.zip` and `../for_amir_graduation_project.rar` (deleted) in the working
tree: archives of the project folder would contain `appsettings.json` with the live key
regardless of `.gitignore`. If either was ever shared, the key is compromised by that route.

### `.gitignore` coverage of the four required patterns

Root `.gitignore` (`D:/Graduation_Project/.gitignore`):

| Pattern | Present? | Line |
|---|---|---|
| `appsettings.Development.json` | Yes | 484 |
| `appsettings.Local.json` | **No** | — |
| `.env` | Yes | 7 |
| `*.user` | Yes | 12 |

Only `appsettings.Local.json` is missing.

Note: `Graduation_Project.csproj.user` exists on disk but is correctly ignored by line 12.

---

## Summary of discrepancies between the paper and the code

| # | Paper describes | Code actually does | Severity |
|---|---|---|---|
| 1 | Weighted sum of 5 components (35/25/20/10/10) | Single opaque number from the LLM, clamped 0–100. No weights anywhere | **Critical** |
| 2 | Education + soft skills as scored components | Soft skills do not exist; education is 4 unverified self-reported fields | **Critical** |
| 3 | Anonymous Mode protects candidate identity | 3 fields masked in 2 of 4 endpoints; GitHub/LinkedIn/portfolio URLs and the CV file itself still returned | **Critical** |
| 4 | (implied) identity protected from the model | Full raw CV text incl. name/e-mail/phone sent to Azure OpenAI; blind flag never consulted | **Critical** |
| 5 | Deliberate model configuration | Temperature, max tokens, retries, timeout are all unset library defaults | High |
| 6 | Verified credentials | No verification mechanism exists on any entity | High |
| 7 | — | Failure returns score 0, indistinguishable from a real 0 | Medium |

Items 1–4 are the ones that would misrepresent the system to a reviewer.

---

*Phase 0 complete. No code modified. Awaiting approval before proceeding to Phase 1.*
