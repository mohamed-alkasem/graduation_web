# CONFIG_REPORT.md

Configuration of the AI and matching subsystems **as implemented on branch
`paper-revision/config-and-matching`**. Every value below is the value in the code, not a
recommendation. Line numbers refer to files under `Graduation_Project/`.

Companion documents: `PAPER_AUDIT.md` (what the code did before this revision),
`README-SECRETS.md` (secret handling).

---

## 1. Azure OpenAI model configuration

| Parameter | Value | Set at | Bound by |
|---|---|---|---|
| Deployment name | `gpt-4o` | `appsettings.json:8` | `Options/AzureOpenAiOptions.cs:17` |
| Model version | Not pinned in code; **observed as `gpt-4o-2024-11-20`** on 2026-08-14 — see note below | observed at runtime | — |
| Endpoint | `https://myopenaitest-isubu.openai.azure.com/` | `appsettings.json:6` | `Options/AzureOpenAiOptions.cs:12` |
| Azure region | Not in configuration; **observed as `Sweden Central`** on 2026-08-14 — see note below | observed at runtime | — |
| Temperature | `0.2` | `appsettings.json:9` | `Options/AzureOpenAiOptions.cs:20` |
| Max output tokens | `800` | `appsettings.json:10` | `Options/AzureOpenAiOptions.cs:23` |
| Retry limit | `2` (3 attempts total) | `appsettings.json:11` | `Options/AzureOpenAiOptions.cs:30` |
| Timeout | `30` seconds | `appsettings.json:12` | `Options/AzureOpenAiOptions.cs:33` |
| API key | Empty in `appsettings.json:7`; supplied by User Secrets or `AzureOpenAI__ApiKey` | — | `Options/AzureOpenAiOptions.cs:15` |

### Where each value is applied

- **Temperature** and **max output tokens** are passed on every call through
  `ChatCompletionOptions` — `Services/AiEvaluationService.cs:62-67`
  (`Temperature` at `:64`, `MaxOutputTokenCount` at `:65`).
  `ResponseFormat` is set to JSON-object mode at `:66`, so the model cannot wrap the JSON
  in prose.
- **Timeout** is applied as `NetworkTimeout` on the Azure client —
  `Services/AiEvaluationService.cs:46`.
- **Retry limit** is used in two places, deliberately with the same bound:
  - transport retries (transient 429 / 5xx), `Services/AiEvaluationService.cs:47`
  - application-level schema retries, `Services/AiEvaluationService.cs:266`
- **Fail-fast validation** for `Endpoint`, `ApiKey`, `DeploymentName` —
  `Services/AiEvaluationService.cs:32-39`. Unchanged from before the revision.
- The **effective configuration is logged once at startup** — `Program.cs:160-192`.
  Verified in a live run:

  ```
  info: Startup.EffectiveConfiguration[0]
        Azure OpenAI configuration: Endpoint=https://myopenaitest-isubu.openai.azure.com/,
        Deployment=gpt-4o, Temperature=0.2, MaxOutputTokens=800, MaxRetries=2,
        TimeoutSeconds=30, ApiKeyPresent=True
  info: Startup.EffectiveConfiguration[0]
        Match score weights: TechnicalSkillFit=0.45, ProjectQuality=0.35,
        DomainRelevance=0.2, Sum=1
  ```

  The API key is reported only as present/absent and is never echoed.

### Two values the code does not contain, now observed at runtime

**Model version is not pinned in configuration.** The configuration names the Azure
*deployment* (`gpt-4o`), not a dated model snapshot. Which underlying version serves a
request is decided by the deployment in the Azure portal and can change without any change
to this repository.

It is no longer unknown, however. The live-verification run captured the model reported on
every response: **`gpt-4o-2024-11-20`**, identical across all 60 attempts on 2026-08-14.

**Azure region is not in configuration either**, and the endpoint host name does not encode
it. The same run captured it from the `x-ms-region` response header:
**`Sweden Central`**.

Report both as *observed properties of the deployment on 2026-08-14*, not as pinned
settings — a later run could legitimately observe different values. Capture is in
`Services/AiEvaluationService.cs` (model at the response, region from the raw response
header), surfaced through `IAiCallObserver`. See `LIVE_VERIFICATION.md` §1.

---

## 2. Retry and validation

Implemented in `Services/AiEvaluationService.cs:260-378` (`CallModelAsync<T>`), shared by
both model operations.

| Property | Value |
|---|---|
| Maximum attempts | `MaxRetries + 1` = **3** (`:266`) |
| Retry trigger 1 | Response does not parse as JSON (`:316`) |
| Retry trigger 2 | Response deserialises to null (`:323`) |
| Retry trigger 3 | A required field is missing or empty (`:332`, validators at `:136-151` and `:216-225`) |
| Retry trigger 4 | A numeric score falls outside 0–100 (`:140`) |
| Not retried here | Transport failures (network, timeout, auth, rate limit) — reported immediately as `ServiceError` (`:292-302`), because the client's own `RetryPolicy` already covers transient 429/5xx and conflating the two would hide which layer failed |
| Logging | Every retry logs its reason (`:364-378`); exhaustion logs `SchemaFailure` and states explicitly that it is *not* a score of zero (`:352-356`) |

### Failure is no longer a score of zero

`DTOs/AI/AiEvaluationStatus.cs` defines `Success`, `SchemaFailure`, `ServiceError`. It is
named `AiEvaluationStatus` rather than `EvaluationStatus` to avoid colliding with the
pre-existing `ProjectEvaluationStatus` enum on the `Project` entity.

| Surface | Behaviour on non-`Success` |
|---|---|
| `ProjectEvaluationResultDto` / `SkillTagExtractionResultDto` | Carry `Status` + `FailureReason`; `IsSuccess` helper |
| `Services/ProjectService.cs:91-104` | Marks the project `Failed`, persists **no** score, leaves any previous evaluation intact |
| `Models/Application .cs` | `MatchPercentage` and all three component scores are `decimal?`; `MatchStatus` records the outcome |
| Applicant profile view | "Eşleşme hesaplanamadı … Bu %0 anlamına gelmez" |
| Applicants list view | "Değerlendirilmedi" instead of `0%` |
| Project detail view | "Değerlendirme tamamlanamadı … sıfır puan anlamına gelmez" |
| API | `evaluationStatus` / `matchStatus` string plus `isMatchEvaluated` boolean |

Legacy rows scored by the removed model-returned method are marked not-evaluated by
migration `20260814081452_MarkLegacyMatchScoresNotEvaluated`, so they cannot be mistaken
for three-component scores.

---

## 3. Matching weights

**Three components, not five.** Education and soft skills are not scored — see §6.

| Component | Weight | Configured at | Bound by |
|---|---|---|---|
| Technical skill fit | **0.45** | `appsettings.json:16` | `Options/MatchWeightsOptions.cs:16` |
| Project quality | **0.35** | `appsettings.json:17` | `Options/MatchWeightsOptions.cs:19` |
| Domain relevance | **0.20** | `appsettings.json:18` | `Options/MatchWeightsOptions.cs:22` |
| **Sum** | **1.00** | validated at startup | `Program.cs:113-117` |

Configuration section: `Matching:Weights` (`Options/MatchWeightsOptions.cs:13`).
There are no weighting constants anywhere in the code; the class defaults at `:16-22`
mirror the shipped configuration and are themselves validated.

Startup validation (`Options/MatchWeightsOptions.cs:38-56`) throws if any weight is
negative or if the sum differs from 1.0 by more than `1e-6`. The tolerance exists because
0.45 and 0.20 are not exactly representable in binary floating point.

### How each component is computed

All arithmetic is in `Services/MatchScoreCalculator.cs`. The model is never asked for the
final percentage.

| Component | Definition | Code |
|---|---|---|
| Technical skill fit | `100 × (required skills evidenced by the candidate) / (required skills)` | `:240-262` |
| Project quality | Arithmetic mean of AI evaluation scores across the candidate's **evaluated** projects. Failed evaluations contribute nothing and are **not** counted as zeros | `:269-276` |
| Domain relevance | `100 × (posting domains also present in the candidate's project domains) / (posting domains)` | `:283-296` |
| Weighted total | `Σ (clamp(component, 0, 100) × weight)`, rounded to 2 dp | `:147-215` |

Clamping happens **before** weighting (`:218-232`), so an out-of-range component cannot
push the total above 100. `Clamp` is at `:135-140`.

Required skills are parsed from the posting's free-text `RequiredSkills` field on
`, ; | /` and newlines (`:299-311`), unioned with skills the model recognised in the
posting text. Tag matching is case-insensitive with a 3-character guard against spurious
substring matches (`:303-326` region, `TagsMatch`).

**Unmeasurable components.** If the posting lists no required skills, or the candidate has
no evaluated projects, or no domain can be extracted from the posting, that component
scores 0 **and** is flagged `IsMeasurable = false` so the UI states why rather than
implying the candidate was assessed and found worthless. The component is still weighted;
weights are not renormalised.

### The model's remaining role

`IAiEvaluationService` has exactly two methods:

1. `EvaluateProjectAsync` — assesses project quality from free text (feeds component 2).
2. `ExtractSkillsAndDomainsAsync` — extracts skill and domain tags from free text
   (`Services/AiEvaluationService.cs:180-211`), called twice per match: once for the
   candidate's sanitised payload (`Services/MatchScoreCalculator.cs:53`) and once for the
   posting (`:80`).

`MatchCvToOpportunityAsync` and `CvMatchResultDto` have been deleted.

### Displayed breakdown

The component values, their weights and each one's contribution are stored on the
`Application` entity and rendered in `Views/Applications/ApplicantProfile.cshtml:160-196`.
Verified in a live run with components 80 / 60 / 50:

```
Teknik Beceri Uyumu (ağırlık %45)   80 / 100 → 36 puan
Proje Kalitesi      (ağırlık %35)   60 / 100 → 21 puan
Alan Uyumu          (ağırlık %20)   50 / 100 → 10 puan
Ağırlıklı Toplam                    67 / 100
```

---

## 4. Exact field list sent to the model

### `EvaluateProjectAsync` — two fields

| Field | Source |
|---|---|
| Project title | `Project.Title` |
| Project description | `Project.Description` |

Call site: `Services/ProjectService.cs:91`.

### `ExtractSkillsAndDomainsAsync` — candidate side

The **only** candidate-derived structure that reaches Azure OpenAI is
`DTOs/Matching/CandidateModelPayload.cs`, built by `Services/CandidatePayloadBuilder.cs`:

| Field | Source | Note |
|---|---|---|
| Project titles | `Project.Title` | scrubbed |
| Project descriptions | `Project.Description` | scrubbed |
| Skill tags | `StudentSkill.Skill.Name` | not scrubbed; these are technology names |

**Excluded — and structurally unrepresentable.** The payload type has no property for
full name, e-mail, phone, date of birth, gender, nationality, photo, institution name, or
any profile or repository URL, so they cannot be sent by accident. The CV is not read at
all on the apply path, so CV text cannot reach the model by any route.

**Technology stack** is not a separate column in this schema. It is expressed through the
skill tags and through the prose of the project description. There is no `TechStack` field
to send.

**Free-text scrubbing.** Titles and descriptions are written by students and routinely
contain a repository link, an e-mail address or the author's own name.
`Services/IdentityTextScrubber.cs` redacts, before the text is included:

- known values from the profile — full name and its individual tokens (≥3 chars), e-mail,
  username, phone, institution, faculty, LinkedIn / GitHub / portfolio URLs, and each
  project's repository and demo URL (`:47-91`)
- anything matching an e-mail, URL or phone-number pattern (`:26-40`, applied at `:93-118`)

This applies to **every** application, blind or not: it is a property of the integration
boundary, not a per-request setting.

### `ExtractSkillsAndDomainsAsync` — posting side

`Opportunity.Title`, `Description`, `RequiredSkills`, `Requirements`
(`Services/MatchScoreCalculator.cs:66-77`). No candidate data.

---

## 5. Verification of certificates, education and soft skills

**Nothing is verified. No verification mechanism exists in the system.**

| Item | Exists in schema? | Verified? |
|---|---|---|
| Certificates | **No entity** | n/a |
| Education | `StudentProfile.University`, `.Faculty`, `.Major` (free-text), `.AcademicYear` (int) | **No.** Self-reported, stored as-is |
| Soft skills | **No entity** | n/a |
| Technical skills | `Skill` / `StudentSkill` | **No.** Self-asserted; no endorsement, test or evidence link |
| Projects | `Project` | Content is self-reported. The AI score assesses the *description*, not the delivered work |

There is no `IsVerified` / `VerifiedAt` / `VerifiedBy` column on any entity, no admin
review queue, and no institution registry check. This is unchanged by the revision, which
did not add verification — it removed the unverifiable items from the score.

---

## 6. Anonymous Mode, as implemented

| Property | Value |
|---|---|
| Blind stage definition | `IsBlindApplication && !IsIdentityRevealed` — `Services/CandidateScreeningProjection.cs:26-30` |
| Enforcement point | Single mandatory projection; `CandidateScreeningDto` has an `internal` constructor and init-only properties, so only the projection can build one |
| Masked while blind | Full name, e-mail, phone, LinkedIn, GitHub, portfolio, per-project repository and demo URLs, CV access |
| Additionally scrubbed while blind | Bio and project free text, via `IdentityTextScrubber` |
| Not masked | University, faculty, major, academic year, skills, project titles/descriptions (scrubbed), project evaluation scores |
| CV delivery | Never a static file. `/uploads/cvs` returns 404 (`Program.cs:200-215`); `ApplicationsController.DownloadCv` checks participation and blind stage |
| Surfaces covered | Applicant profile (MVC), applicant list + profile (API), student search list + profile |

Live verification (see §8) confirmed that with a blind unrevealed application, the
candidate's name, e-mail, repository URL and phone appear on none of these surfaces, and
that the CV request returns a denial with zero bytes served.

**Residual exposure, stated plainly:** university, faculty, major and academic year remain
visible while blind. In a small cohort these four together can identify a candidate. They
were left visible because they are the substance a company screens on and the brief did not
ask for them to be masked. If the paper claims unlinkability rather than name-blinding,
this is the gap to describe.

---

## 7. Secrets

| Item | Status |
|---|---|
| `AzureOpenAI:ApiKey` | Empty in `appsettings.json:7`; User Secrets locally, `AzureOpenAI__ApiKey` in deployment |
| `Jwt:SecretKey` | Empty in `appsettings.json:22`; User Secrets locally, `Jwt__SecretKey` in deployment |
| Configuration sources | `Program.cs:26-27` |
| Startup validation | `Jwt:SecretKey` — `Program.cs:74-81`; Azure OpenAI triple — `Services/AiEvaluationService.cs:32-39` |
| Git history | **Never committed.** `.gitignore` excluded `appsettings.json` from the first commit. Verified with `git log --all`, `git ls-files`, `git check-ignore`. No history rewrite was required |
| `.gitignore` now covers | `appsettings.Development.json`, `appsettings.Local.json`, `appsettings.*.Local.json`, `.env`, `.env.*`, `*.user`, `wwwroot/uploads/` |

`appsettings.json` is now **tracked** (it was previously ignored) because it holds only
non-secret settings and this report cites its line numbers.

---

## 8. What was verified live, and what was not

The application was run against the development database and exercised through the real
HTTP endpoints with throwaway accounts, which were deleted afterwards.

**Verified in a running system:**

- startup logging of the effective configuration (output quoted in §1)
- weights loaded as 0.45 / 0.35 / 0.20, sum 1
- `/uploads/cvs/<file>.pdf` → 404; other uploads still served → 200
- CV via `DownloadCv` while blind → 302 to AccessDenied, **0 bytes**; after reveal → 200
- blind applicant profile: name, e-mail, repository URL, phone, CV path all absent
- after reveal: the same fields present
- student search list and profile: masked while a blind application is outstanding
- breakdown rendering: 80 → 36, 60 → 21, 50 → 10, total 67
- a failed evaluation stores **no** score row and marks the project `Failed`
- an application whose match calculation fails is still saved, with all scores NULL

**Verified against the live Azure OpenAI service** on **2026-08-14**, once a working key
became available. Full results in `LIVE_VERIFICATION.md`; raw per-run data in
`live_checks/stability_runs.csv`. All four previously-open items are now closed:

| Previously not verified | Outcome |
|---|---|
| `gpt-4o` returns tags in the requested schema at temperature 0.2 within 800 output tokens | **Confirmed.** 50/50 calls conformed on the first attempt; no response was ever truncated (`FinishReason=Stop` on all 60 attempts) |
| The schema-retry loop recovers from a real malformed response | **Confirmed.** Forced via a compile-time-gated corruption hook: attempt 1 rejected with a stated reason, attempt 2 succeeded, caller received `Success` |
| End-to-end component values from real extracted tags | **Confirmed.** Technical 100 / quality 78 / domain 100 → 45 + 27.3 + 20 = **92.30**, all tags live |
| `EvaluateProjectAsync` persists a score end-to-end | **Confirmed.** Real database, score 85 written with non-empty Turkish narrative fields |

Measured in the same run: model version `gpt-4o-2024-11-20`, region Sweden Central,
latency (evaluation) mean 9468 ms / max 27381 ms, latency (extraction) mean 1254 ms,
tokens ~874 and ~583 total per call respectively.

**What the live run then exposed**, none of which the unit tests could reach — see
`LIVE_VERIFICATION.md` §4:

1. **The project quality component barely discriminates.** Five substantially different
   projects across five domains all scored 92; 24 of 25 repeated calls returned exactly 92.
   A supplementary probe showed the score does respond to description *depth*
   (92 detailed / 75 thin / 45 near-empty) but behaves as a coarse classifier over how much
   the student wrote, not a 0–100 measure of the work. It holds 35 % of the weight while
   contributing a near-constant offset.
2. **The 30-second timeout is nearly binding at the tail** — one call took 27.4 s.
3. **The 800-token cap has a similar tail** — one completion reached 751.
4. **Tag instability is lexical rather than semantic**, but string-compare matching means a
   rephrased tag can still flip a required skill between matched and missing.

**Still unverified** after this run: truncation behaviour, real timeout/429 handling,
scoring of genuinely weak (as opposed to briefly described) work, concurrency, and any
ground-truth evaluation of matching quality. Sample size was five projects × five
repetitions — enough for the coarse findings above, not for a distributional claim.
`LIVE_VERIFICATION.md` §5 lists these in full.

The arithmetic remains covered by the 56 unit tests in `Graduation_Project.Tests`.

---

## 9. Claims the code still does not support

Items from the brief or the paper that are **not** implemented. Delete or reword the
corresponding claims in the manuscript.

1. **The five-component match score does not exist.** The implementation has three
   components (45 / 35 / 20). The paper's technical skill fit 35 %, project quality 25 %,
   domain relevance 20 %, education 10 %, soft skills 10 % describes nothing in this
   codebase — neither before this revision (where no weighting existed at all) nor after.

2. **Education is not a scoring component.** There is no education entity beyond four
   self-reported free-text fields, and no verification. It was deliberately left out rather
   than stubbed.

3. **Soft skills are not scored and have no data source whatsoever.** There is no
   `SoftSkill` entity, no column, and no input path. Nothing about soft skills can be
   claimed.

4. **Certificates do not exist.** No entity, no upload path, no display.

5. **No credential of any kind is verified.** Not education, not skills, not projects. Any
   sentence implying validation, endorsement or institutional confirmation is unsupported.

6. **The CV is no longer an input to matching.** It is stored and shown to the company
   (gated by blind stage) but contributes nothing to the score. Claims that the system
   "analyses the candidate's CV against the posting" are no longer accurate: matching runs
   on the student's structured projects and skill tags.

7. **Project quality assesses a self-written description, not delivered software.** The
   model receives the project title and description only. It does not read the repository,
   run the code, or open the uploaded project file. Do not describe it as code assessment.

8. **Anonymous Mode is name-blinding, not unlinkability.** University, faculty, major and
   academic year remain visible during the blind stage (§6).

9. **The model version and Azure region are still not pinned in code**, though they are no
   longer unknown (§1). They were *observed* on 2026-08-14 as `gpt-4o-2024-11-20` and
   Sweden Central. Report them as observed properties of the deployment on that date, with
   the date attached — not as configured settings, and not as guaranteed for a later run.

10. **Live model results now exist, but only for the current code, and only at small
    scale** (§8, `LIVE_VERIFICATION.md`). Latency, token usage, model version, region and
    output stability were measured on 2026-08-14 over five fixture projects and 173 model
    calls; those figures may be reported, with their conditions stated (residential
    connection, sequential calls, n=5 projects × 5 repetitions).

    Any *earlier* accuracy or agreement figure in the paper still predates this work and
    was produced by the removed method in which the model returned the percentage
    directly. Those do not describe the current system and must not be reused.

    Note also what the new measurements do **not** license: they describe reproducibility,
    not correctness. Nothing here shows the score ranks candidates well.

10a. **Do not claim that project quality meaningfully differentiates candidates.** The live
     run found 24 of 25 repeated evaluations returned an identical 92, and all five
     projects — across five distinct domains — scored the same. The component responds to
     how much the student wrote rather than to the quality of the work, and it is gameable
     by writing more. It carries 35 % of the weight while contributing a near-constant
     offset, so the score's actual discriminating power comes from technical skill fit and
     domain relevance. See `LIVE_VERIFICATION.md` §3.4 and §4.1.

11. **There is no evaluation of matching quality.** No ground-truth dataset, no baseline,
    no inter-rater agreement, no ablation over the weights. The 0.45 / 0.35 / 0.20 split
    is a stated design decision, not an empirically optimised one — describe it as such.
