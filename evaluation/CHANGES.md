# CHANGES.md — everything changed in this task

Branch `revision-final`, branched from `e8e5448` on `paper-revision/live-verification`.
Date: 2026-11-06 / 2026-11-07.

Full test suite after every change: **137 passed, 0 failed** (`TESTS.md`).

---

## 1. Specified changes

| # | Change | Commit |
|---|---|---|
| 1 | **Anchored rubric for the quality score.** Five bands added verbatim to the project-evaluation system prompt, after the output schema and before the input. Schema (`score`, `strengthPoints`, `weaknessPoints`, `improvementSuggestions`) and the Turkish output requirement unchanged. Measured on the wire: system prompt 517 → 1 111 characters. | `fcaddde` |
| 2 | **Exact skill matching.** Substring containment removed from `TagsMatch`; comparison is now string equality on a canonical form (lower-case, punctuation dropped, whitespace collapsed) mapped through a 12-entry alias table. `react` no longer matches `react native`, and `asp.net` no longer matches `asp.net core`. | `1dd24b6` |
| 2 | **Posting-side set augmentation removed.** Required skills are now exactly `Opportunity.RequiredSkills`; they were previously unioned with whatever the model recognised in the advert prose. | `1dd24b6` |
| 2 | **`MatchScoreCalculator.Score` extracted** — the scoring arithmetic over already-extracted tag sets, which `CalculateAsync` now delegates to, so an offline evaluation can score many pairs without a second copy of the formulas. | `1dd24b6` |
| 3 | **Scrubber applied to the project-evaluation path**, via a shared `CollectModelBoundaryIdentifiers` so the two model boundaries cannot drift apart. `ProjectRepository.GetProjectWithEvaluationAsync` now loads the student, their user and their projects, because that is where the identifier list comes from. | `fc14a61` |
| 3 | **Repository URLs are never sent.** Already structurally impossible on the matching path; on the evaluation path the URL is not passed and is redacted if it appears in the prose. | `fc14a61` |
| 3 | **`RawAiResponse` no longer persisted** — property removed from `ProjectEvaluation`, column dropped by migration. Only the parsed fields are stored. | `fc14a61`, `7dda1fd` |
| 3 | **Prompts and completions are never logged** — confirmed unchanged; log statements carry the operation name, attempt counters and a failure reason only. | (no change needed) |
| 3 | **Descriptions truncated to 4 000 characters** before sending, at both model boundaries (`PromptText`). Scrubbing runs first, so a cut cannot leave an unrecognised fragment. Measured on the wire: a 31 921-character description arrives as 4 051 characters with its end marker gone. | `fc14a61` |
| 4 | **Anonymous Mode: institution, degree and free text withheld while blind.** `University`, `Faculty`, `Major`, `AcademicYear`, `Bio` and project descriptions are now null during the blind stage and restored on reveal. The four academic fields together identified a candidate in any realistically sized cohort. | `45a36eb` |
| 4 | **Integration tests across every company-role endpoint** returning candidate data — nine endpoints, 14 protected values, searched in the serialised response body. | `237a6a9` |
| 5 | **Withdrawal.** `AccountDeletionService` plus `POST /StudentProfile/DeleteAccount` and `DELETE /api/profile/student/account`. Migration changes `Application → StudentProfile` from `Restrict` to `Cascade`. Project deletion already existed and already cascaded to the evaluation. | `7dda1fd` |

Supporting commits: `af385c4` (audit artefacts and the offline request probe carried over),
`d5c9c70` (three fictional postings and the v2 run harness), `2d35847` (model-extracted
posting tags, the v2 attempt and this documentation).

### Decisions recorded

- **Candidate-side skill sets are kept as a union** of declared skill tags and
  project-evidenced skills. Only the posting side was de-augmented. Rationale and exact
  formulas in `SYSTEM_SPEC.md` §b.3.
- **Consent is student-initiated reveal only.** No two-sided workflow was built. Exactly who
  can reveal, from where, and what it changes is in `SYSTEM_SPEC.md` §c.3.
- **Posting domains come from the model**, as production does: the harness builds the posting
  text with the production helper `MatchScoreCalculator.BuildPostingText` and makes one
  extraction call per posting (+3 calls). The declared `domain` field in `postings.json` is
  documentation, not an input to scoring.

---

## 2. Two defects found while implementing

Both were found by tests written for item 4, not by inspection, and both are fixed.

### 2.1 The applicants list leaked the CV, and mis-stated who was anonymous

**What it affected.** Two company-facing endpoints: `GET /Applications/OpportunityApplicants`
and `GET /Applications/Filter` (the latter renders the same view).

**What was wrong.** Both actions passed raw `Application` entities to the view —
`View(items)` — making this the last company-facing surface that never went through
`CandidateScreeningProjection`. The view then did its own masking off the entity, and got two
things wrong:

1. `<a href="@item.CvFilePath">CV Ac</a>` was rendered **unconditionally, for every
   application including blind ones**. The CV is the candidate's own PDF and carries their
   name, e-mail and phone in full, so the entire point of Anonymous Mode was one click away
   from the applicants table. The path was also exposed in the HTML itself, so it leaked even
   without the click.
2. The name was gated on `item.IsBlindApplication` **alone**, ignoring `IsIdentityRevealed`.
   A candidate who had chosen to reveal their identity was still displayed as "Anonim Aday"
   on this screen while every other surface showed their name — the same inconsistency a
   previous revision had already fixed in the API controllers.

**Why nothing caught it earlier.** The existing tests asserted on
`CandidateScreeningProjection`'s output, and this view never called the projection. The
middleware guard on `/uploads/cvs` (added in an earlier revision) stopped the file being
*served*, so a manual click would have failed — but the path itself was still published to
the company, and the guard is not what the feature's correctness should rest on.

**Fix** (`6bba90a`). `OpportunityApplicants` and `Filter` now project through a private
`Screen(...)` helper, and the view's model is `IEnumerable<CandidateScreeningDto>`. The CV
link is rendered only when `IsCvAccessible` is true and points at the authorised
`DownloadCv` action, never at a stored path; the name comes from `DisplayName`, which the
projection sets from the blind stage. `CandidateScreeningDto` gained `OpportunityId` and
`Status`, the two pieces of application metadata the table needs.

**Caught by** `AnonymousModeEndpointTests.Blind_stage_response_contains_no_protected_value`,
which reported `leaked CV file name: "ayse-yilmaz-cv.pdf"` on both endpoints.

### 2.2 The scrubber was deleting every mention of ASP.NET

**What it affected.** Everything sent to the model from the matching path, continuously,
since the scrubber was introduced — and, once item 3 applied the same scrubber to the
evaluation path, project quality scoring as well. It would also have corrupted this task's
evaluation data.

**What was wrong.** `IdentityTextScrubber.UrlPattern` ends with a bare host-like alternative:

```
\b(?:[a-z0-9\-]+\.)+(?:com|net|org|io|dev|app|co|tr|edu|gov|me|ai)\b(?:\/\S*)?
```

`asp.net` is a label followed by a listed top-level domain, so it matched. Every occurrence
of `ASP.NET Core` reached the model as `[REDACTED] Core`. In a codebase whose own domain is
.NET, that removed the single most informative skill token from the text before skill
extraction ran — and skill extraction feeds the skill-fit component, which carries 45 % of
the match score. Confirmed by running the exact pattern over sample text:

| Input | Became |
|---|---|
| `ASP.NET Core ve SQL Server` | `[REDACTED] Core ve SQL Server` |
| `VB.NET` | `[REDACTED]` |
| `socket.io kullanildi` | `[REDACTED] kullanildi` |
| `.NET Core 8` | `.NET Core 8` (unaffected — no preceding label) |
| `chart.js`, `node.js` | unaffected (`js` is not in the TLD list) |

**Fix** (`fc14a61`). `UrlPattern.Replace` now runs through a `MatchEvaluator` that passes a
match through unchanged when it is one of eight named technologies — `asp.net`, `vb.net`,
`ado.net`, `ef.net`, `socket.io`, `swagger.io`, `redux.js`, `d3.js` — and redacts everything
else. The exemption is a fixed list of whole-token names, not a loosening of the pattern:
`example.net`, `ayseyilmaz.dev`, `github.com` and `www.ayseyilmaz.com.tr` are all still
redacted, asserted by `Real_hosts_are_still_redacted`.

**Caught by** `ProjectEvaluationPrivacyTests.Identity_is_scrubbed_out_of_the_text_sent_for_evaluation`,
which asserts that the technical substance survives scrubbing and failed on
`Assert.Contains("ASP.NET Core", ...)`.

---

## 3. Part 2: the evaluation run did not produce data

**`evaluation/runs_v2.csv` and `evaluation/scores_v2.csv` contain no measurements.**

The run was executed on **2026-11-07, 00:47:00–00:47:09 UTC** with the production
configuration, 103 planned calls (10 projects × 5 runs × 2, plus one tag extraction per
posting). **All 103 calls were rejected with HTTP 401:**

```
System.ClientModel.ClientResultException: HTTP 401 (401)
Access denied due to invalid subscription key or wrong API endpoint. Make sure to
provide a valid key for an active subscription and use a correct regional API
endpoint for your resource.
```

| | |
|---|---|
| Model attempts made | 103 of 103 planned |
| Successful calls | **0** |
| Tokens consumed | **0** |
| Model version observed | none |
| Region observed | none |
| Run rows written | 50, every one `quality_status=ServiceError`, `tag_status=ServiceError` |
| Pair-score rows written | 150, every one with empty `S`, `skill_fit`, `quality`, `domain_relevance` |

The key in User Secrets is no longer accepted by the deployment. Nothing in this repository
can fix that, and no value may be reported from these two files beyond the fact of the
authentication failure. Both are preserved as `runs_v2_attempt1_401.csv` and
`scores_v2_attempt1_401.csv` so the attempt is on the record, per the instruction to report
every run including bad ones.

Incidentally, the failure confirms one design property: a 401 is not a transient transport
fault, so neither the SDK retry policy nor the application retry loop retried it. 103 logical
calls produced exactly 103 attempts, each reported as `ServiceError` within about 150 ms, and
none was recorded as a score of zero.

**To complete the measurement**, set a valid key and re-run — the harness is unchanged and
the fixtures are untouched:

```bash
dotnet user-secrets set "AzureOpenAI:ApiKey" "<key>" \
  --project Graduation_Project/Graduation_Project.csproj

dotnet run --project evaluation/EvaluationRunner/EvaluationRunner.csproj -c Release -- --dry-run
dotnet run --project evaluation/EvaluationRunner/EvaluationRunner.csproj -c Release
```

---

## 4. Skipped, and why

| Item | Status |
|---|---|
| **Two-sided ("mutual") interview consent** | **Not built**, per your decision. The reveal gate stays student-initiated. `SYSTEM_SPEC.md` §c.3 documents exactly what the code does, and states plainly that it is not mutual consent, so the manuscript does not claim one. |
| **Deleting uploaded files from disk on account deletion** | **Not done.** `AccountDeletionService` removes every database row, including the `Application` rows that carry `CvFilePath`, but does not touch `wwwroot/uploads`. The files become unreferenced rather than deleted. Doing it properly needs a decision about retention and about files shared between rows, which is beyond "let a student delete their account". Recorded in `SYSTEM_SPEC.md` §e.4. |
| **`Message → ApplicationUser` left as `Restrict`** | **Deliberate, not an omission.** Making both of those foreign keys cascade gives SQL Server two cascade paths into `Messages` and the constraint is rejected outright. The service deletes those rows explicitly first, inside a transaction. |
| **Applying the migration to your development database** | **Not done.** The migration was verified by applying every migration to a throwaway database (`GradProj_MigrationCheck_tmp`), reading the resulting foreign keys back from `sys.foreign_keys`, and dropping it. Your development database is untouched, and still has the `RawAiResponse` column and the old `Restrict` key until you run `dotnet ef database update`. Note that applying it **drops** `RawAiResponse` and the stored completions in it. |
| **The v1 data file** | **Unchanged**, copied to `evaluation/stability_runs_v1.csv`. `Graduation_Project/live_checks/stability_runs.csv` was not modified. |

---

## 5. Files added

| Path | What |
|---|---|
| `Graduation_Project/Services/PromptText.cs` | the 4 000-character description cap |
| `Graduation_Project/Services/AccountDeletionService.cs` | withdrawal |
| `Graduation_Project/Services/Interfaces/IAccountDeletionService.cs` | its interface |
| `Graduation_Project/Migrations/20261106213439_CascadeStudentDeletionAndDropRawAiResponse.cs` | cascade + column drop |
| `Graduation_Project.Tests/AnonymousModeEndpointTests.cs` | 34 endpoint tests |
| `Graduation_Project.Tests/CompanySurfaceFixture.cs` | in-process host, seeded candidate, two signed-in company clients |
| `Graduation_Project.Tests/ProjectEvaluationPrivacyTests.cs` | what the evaluation path sends and stores |
| `Graduation_Project.Tests/PromptTruncationTests.cs` | the cap, and scrub-before-truncate |
| `Graduation_Project.Tests/AccountDeletionTests.cs` | withdrawal |
| `evaluation/fixtures/postings.json` | J1, J2, J3 |
| `evaluation/EvaluationRunner/` | the v2 run harness |
| `evaluation/ApiVersionProbe/` | offline wire capture (carried over) |
| `evaluation/stability_runs_v1.csv` | v1 data, unchanged |
| `evaluation/runs_v2.csv`, `evaluation/scores_v2.csv` | v2 attempt 1 — **no data**, see §3 |
| `evaluation/runs_v2_attempt1_401.csv`, `evaluation/scores_v2_attempt1_401.csv` | the same, kept as the record |
| `evaluation/TESTS.md`, `evaluation/SYSTEM_SPEC.md`, `evaluation/CHANGES.md` | this documentation |
