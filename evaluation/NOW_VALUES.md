# NOW_VALUES.md — the values actually in force, with their sources

Read-only extraction. **No Azure OpenAI call was made**, no application code was modified,
and no key or connection string appears in this document or in any command used to produce it.

| Property | Value |
|---|---|
| Git root | `D:/Graduation_Project` |
| Branch | `paper-revision/live-verification` @ `e8e5448` |
| Date produced | 2026-11-07 |
| Companion | [`PAPER_FACTS.md`](PAPER_FACTS.md) (full Phase 1 audit) |

Line numbers are current as of `e8e5448`. Paths are relative to the git root.

---

## 0. How the wire values were obtained

Items 1–3 below are not read off configuration alone; they were **captured from the request
the SDK actually builds**. A probe in `evaluation/ApiVersionProbe/` points the application's
own `AiEvaluationService` at a loopback socket instead of Azure:

| Element | Detail |
|---|---|
| Probe location | `evaluation/ApiVersionProbe/` — `Program.cs`, `CaptureServer.cs`, `ApiVersionProbe.csproj` |
| Service under test | The real `Graduation_Project.Services.AiEvaluationService`, referenced via `ProjectReference`. **No logic is copied and no application file is changed** — the probe has no way to alter how the service builds its client or its options |
| Endpoint used | `http://127.0.0.1:<ephemeral port>/` — a `TcpListener` on the loopback interface |
| Credential used | The literal string `dummy-key-not-a-real-credential`. The real key is never read, and the real endpoint is never contacted |
| Inference parameters | Read from `Graduation_Project/appsettings.json` (deployment, temperature, max output tokens, max retries, timeout), so the captured request carries the **shipped** values |
| Reproduce | `dotnet run --project evaluation/ApiVersionProbe/ApiVersionProbe.csproj -c Release` |

The probe replies in three ways to separate what is being measured: a well-formed completion
(captures the request), malformed JSON on every attempt (measures the application retry loop),
and HTTP 500 on every attempt (measures the SDK transport policy).

Full captured output is reproduced in §6.

---

## 1. SDK version and the exact API version sent

| Item | Value | Source |
|---|---|---|
| Azure OpenAI SDK package | **`Azure.AI.OpenAI` 2.1.0** | `Graduation_Project/Graduation_Project.csproj:11`; confirmed resolved by `dotnet list package` → `Azure.AI.OpenAI 2.1.0 / 2.1.0` (requested / resolved) |
| Transitive SDK stack | `OpenAI` **2.1.0**, `System.ClientModel` **1.2.1**, `Azure.Core` **1.44.1** | `Graduation_Project/obj/project.assets.json`, target `net9.0`; `Azure.Core` also declared at `Graduation_Project.csproj:12` |
| **API version the SDK sends** | **`2024-10-21`** | **Captured from the request URI** by the probe (§0, §6 Scenario A). Full target: `POST /openai/deployments/gpt-4o/chat/completions?api-version=2024-10-21` |
| How the api-version is chosen | **Not set anywhere in this repository.** No `ServiceVersion` is passed; `AzureOpenAIClientOptions` is constructed with only `NetworkTimeout` and `RetryPolicy`, so `2024-10-21` is the default baked into `Azure.AI.OpenAI` 2.1.0 | `Services/AiEvaluationService.cs:57-66`; repo-wide grep for `ServiceVersion` → no matches |
| Request path | `/openai/deployments/gpt-4o/chat/completions` — the deployment name appears in the path, confirming `gpt-4o` is what is addressed | captured, §6 Scenario A |
| HTTP method | `POST` | captured, §6 Scenario A |

> This closes the one **NEEDS HUMAN** item in `PAPER_FACTS.md` §1 that could be closed without
> Azure access: the api-version is now a measured fact, `2024-10-21`. It is a property of the
> SDK build, not of the configuration — upgrading the package would change it silently.

---

## 2. Inference parameters and truncation, as they go on the wire

Values below were read from the **serialised request body**, not inferred from config.

| Item | Value on the wire | Config source | Code source |
|---|---|---|---|
| `temperature` | **`0.2`** | `appsettings.json:9` | `Options/AzureOpenAiOptions.cs:20` (default `0.2`); applied `Services/AiEvaluationService.cs:77` |
| Max completion tokens | **`"max_tokens": 800`** | `appsettings.json:10` | `Options/AzureOpenAiOptions.cs:23` (default `800`); applied `Services/AiEvaluationService.cs:78` as `MaxOutputTokenCount` |
| `response_format` | **`{"type":"json_object"}`** | — | `Services/AiEvaluationService.cs:79`, `ChatResponseFormat.CreateJsonObjectFormat()` |
| `model` (body) | `"gpt-4o"` | `appsettings.json:8` | `Services/AiEvaluationService.cs:68` |
| `top_p` | **Absent from the body entirely** — the request carries exactly five top-level properties: `messages`, `model`, `response_format`, `temperature`, `max_tokens` | not configurable | never set; `Services/AiEvaluationService.cs:75-80` sets three properties only |
| Other sampling parameters | **Absent** — no `frequency_penalty`, `presence_penalty`, `seed`, `stop`, `n`, `stream`, `logprobs` | — | repo-wide grep over `*.cs`/`*.json` → no matches |
| **Truncation limit for project descriptions** | **None. Confirmed on the wire.** A 3 001-word / 31 921-character description was passed to `EvaluateProjectAsync`; the user message arrived as **3 007 words / 31 972 characters with the final sentinel word intact** (the 51 extra characters are the `Project Title:` / `Project Description:` wrapper). Nothing clipped it | — | `Services/AiEvaluationService.cs:109-115` interpolates the raw strings; no `Substring`, length cap or token pre-count exists on any prompt path |
| System prompt size (project evaluation) | 517 characters / 73 words | — | `Services/AiEvaluationService.cs:90-107` |

Two notes for the manuscript:

1. **The field name on the wire is `max_tokens`, not `max_completion_tokens`.** Report it as
   observed; the SDK chose it for this api-version and model.
2. **`top_p` is not sent at all**, so the service-side default applies. Do not report a
   numeric top_p — no value for it exists in this system.

### Where the 800-token cap is *not* protective

Because there is no input-side limit, a long description inflates the **prompt** without
bound while only the **completion** is capped at 800. The repository's own live run records a
completion that reached 751 of 800 (`Graduation_Project/LIVE_VERIFICATION.md` §2.1), and the
design's response to a truncated completion is a parse failure that burns all three attempts
(§3 below).

---

## 3. Retry logic around the GPT-4o calls

There are **two independent retry layers with the same configured bound (2)**, measured
separately by the probe.

### 3.1 Application-level: schema retries

| Item | Value | Source |
|---|---|---|
| Configured retries | **2** | `appsettings.json:11`; `Options/AzureOpenAiOptions.cs:30` |
| Attempt budget | **3** (`maxAttempts = max(1, MaxRetries + 1)`) | `Services/AiEvaluationService.cs:279`; loop `:283-412` |
| **Measured** | **3 HTTP requests, 3 recorded attempts, final status `SchemaFailure`** when every reply is malformed JSON | §6 Scenario B |
| Trigger 1 | Response does not parse as JSON | `Services/AiEvaluationService.cs:368-377` |
| Trigger 2 | Response deserialises to `null` | `:379-385` |
| Trigger 3 | Validation failure — a required field missing or empty. Project evaluation requires `strengthPoints`, `weaknessPoints`, `improvementSuggestions`; tag extraction requires the `skills` and `domains` arrays to be *present* (empty is legal) | validators `:150-165` and `:227-239`; dispatch `:388-395` |
| Trigger 4 | `score` outside 0–100 | `:152-153` |
| **Not** a trigger | Any transport exception — network failure, timeout, auth rejection, 429/5xx that outlived the transport policy. These return `ServiceError` immediately, without a second application attempt | `:322-342`; rationale `:264-272` |
| Outcome on exhaustion | `AiEvaluationStatus.SchemaFailure` with the last reason and the raw text. Explicitly **not** a score of zero | `:414-424`; consumed `Services/ProjectService.cs:96-103`, `Services/ApplicationService.cs:80-90` |
| Logging | Each rejected attempt logs its reason and whether retries remain; exhaustion logs that the result is not a zero | `:427-441`, `:414-417` |
| Backoff | **None.** Retries are issued immediately, with no delay between application attempts | loop body `:283-412` contains no delay |

### 3.2 Transport-level: SDK retries

| Item | Value | Source |
|---|---|---|
| Policy | `ClientRetryPolicy(maxRetries: 2)` on `AzureOpenAIClientOptions` | `Services/AiEvaluationService.cs:60` |
| Scope | Transient transport failures (429 / 5xx), handled inside a single `CompleteChatAsync` call | `System.ClientModel` default policy behaviour |
| **Measured** | **3 HTTP requests for 1 application attempt**, final status `ServiceError`, when every reply is HTTP 500 | §6 Scenario C |
| Network timeout | **30 s** per HTTP attempt (`NetworkTimeout`) | `appsettings.json:12`; `Options/AzureOpenAiOptions.cs:33`; applied `Services/AiEvaluationService.cs:59` |

### 3.3 Combined worst case

The two layers compose multiplicatively only when failures are of different kinds. A reply
that is transport-OK but schema-invalid costs **3 HTTP requests**. A persistent 5xx costs
**3 HTTP requests** inside **1** application attempt. The theoretical maximum for a call that
alternates transport and schema failures is **3 × 3 = 9 HTTP requests**, each bounded at 30 s.

---

## 4. `Fixtures/projects.json`

Path: `Graduation_Project.LiveChecks/Fixtures/projects.json`. The file holds **two** arrays —
five detailed projects (`projects`, used for the stability run) and five deliberately thin
rewrites of the same titles (`discriminationProbe`, used to test whether the quality score
responds to description depth). Ten entries in total.

Each entry has exactly four keys: `id`, `domain`, `title`, `description`
(verified by enumerating the JSON). **There is no technologies / `TechStack` field** — the
schema has no such column, so the fixture does not carry one.

The "main technologies" column below is therefore **not** from the fixture. It is the set of
skill tags the model returned in **all five** recorded runs of that project, computed from
`Graduation_Project/live_checks/stability_runs.csv` (`skills` column, `;`-separated, intersected
across the 5 rows per `project_id`). Tags that appeared in some runs but not all are listed
separately, because that variation is itself a finding.

Word counts are whitespace-separated tokens of the `description` field
(`len(description.split())` in Python).

### 4.1 `projects` — the five detailed fixtures

| ID | Domain | Title | Main technologies (in all 5 runs) | Desc. words | Desc. chars |
|---|---|---|---|---:|---:|
| **P1** | e-commerce | Stok ve Sipariş Yönetim Sistemi | asp.net core, azure blob storage, chart.js, docker compose, entity framework core, github actions, hangfire, jwt, react, redux toolkit, repository pattern, rowversion, sql server, typescript, web api, xunit (16) | **152** | 1 133 |
| **P2** | healthcare | Göğüs Röntgeni Ön Değerlendirme Aracı | densenet-121, docker, fastapi, grad-cam, imagenet, nih chestx-ray14, postgresql, pydicom, python, pytorch, streamlit (11) | **133** | 1 046 |
| **P3** | fintech | Gerçek Zamanlı Ödeme Dolandırıcılık Tespiti | apache kafka, gatling, gradient boosting, grafana, java, kafka streams, micrometer, postgresql, prometheus, redis, spring boot (11) | **138** | 1 094 |
| **P4** | logistics | Şehir İçi Dağıtım Rota Optimizasyonu | go, grpc, kubernetes, openstreetmap, osrm, postgis, postgresql, redis, rest (9) | **140** | 1 094 |
| **P5** | education | Çevrimdışı Çalışabilen Mobil Öğrenme Uygulaması | cloud firestore, drift, firebase authentication, firebase storage, flutter, flutter test, riverpod, sqlite (8) | **139** | 1 124 |

Tags that varied between runs (present in some runs, absent in others):

| ID | Variable tags |
|---|---|
| P1 | `ef core in-memory`, `ef core inmemory`, `unit of work`, `unit of work pattern` — two concepts, each appearing under two spellings |
| P2 | `transfer learning` |
| P3 | *(none — all five runs identical)* |
| P4 | `2-opt`, `or-opt`, `race detector`, `simulated annealing` |
| P5 | *(none — all five runs identical)* |

### 4.2 `discriminationProbe` — the five thin rewrites

No stability-run rows exist for these (they were scored once each, outside the CSV), so no
extracted-technology set is recorded.

| ID | Domain | Title | Desc. words | Desc. chars |
|---|---|---|---:|---:|
| T1 | e-commerce | Stok ve Sipariş Yönetim Sistemi | 9 | 58 |
| T2 | healthcare | Göğüs Röntgeni Ön Değerlendirme Aracı | 8 | 68 |
| T3 | fintech | Gerçek Zamanlı Ödeme Dolandırıcılık Tespiti | 7 | 49 |
| T4 | logistics | Şehir İçi Dağıtım Rota Optimizasyonu | 7 | 48 |
| T5 | education | Mobil Öğrenme Uygulaması | 3 | 19 |

### 4.3 Three things to note before citing these fixtures

1. **The file's own header comment overstates the lengths.** It claims descriptions are
   "approximately 160-220 words" (`Fixtures/projects.json:8`); the measured range is
   **133–152 words**. Cite the measured numbers.
2. **The domains are industry verticals, not the paper's pilot domains.** e-commerce,
   healthcare, fintech, logistics, education — there is **no embedded-systems fixture** and no
   fixture labelled web/software or data-science/AI, which are the paper's three domains.
   (P1 is web/software and P2 is data-science/AI in substance, but they are not labelled that
   way and three of the five fall outside the paper's taxonomy entirely.)
3. **They are author-written and fictional**, in Turkish, and the header records that nothing
   was taken from `wwwroot/uploads`, which holds real CVs (`Fixtures/projects.json:2-9`).
   They are one project each, not 30 student profiles.

---

## 5. Job postings available as test postings

| Source | Count | Status |
|---|---|---|
| Fixture file of postings | **0** | No postings fixture exists anywhere in the repository |
| Seeded postings | **0** | `Graduation_Project/Data/DbSeeder.cs:8-40` seeds three Identity roles and one admin account only — no `Opportunity` rows |
| Hard-coded in the live-checks harness | **1** | `Graduation_Project.LiveChecks/Program.cs:327-336` |
| Rows in the development database | **3** | `SELECT Id, Title, Type, IsActive, RequiredSkills, Requirements, LEN(Description), CreatedAt FROM Opportunities ORDER BY Id` (read-only; connection string read from `appsettings.json` by script, never printed) |

### 5.1 The harness posting (in-memory, never persisted)

| Field | Value |
|---|---|
| Source | `Graduation_Project.LiveChecks/Program.cs:327-336`, inside `BuildInMemoryScenario` |
| Title | `Backend Gelistirici Stajyeri` |
| Type | `OpportunityType.InternshipShort` |
| **Required skills** | `C#, ASP.NET Core, SQL Server, React` |
| Description | "E-ticaret platformumuz icin ASP.NET Core ve SQL Server ile calisacak, REST API gelistirme deneyimi olan stajyer araniyor." |
| Requirements | "3. veya 4. sinif bilgisayar muhendisligi ogrencisi." |
| Domain | Not a field. Web/software + e-commerce by content; it was written to match fixture P1's stack |

### 5.2 The three database postings

There is no `domain` column on `Opportunity` (`Models/Opportunity .cs:6-21`), so the domain
column below is my reading of the text, marked as such.

| Id | Title | Required skills (verbatim, including typos) | Requirements | Desc. | Created | Domain (inferred) |
|---|---|---|---|---:|---|---|
| 2 | `.net developer` | `computer ,.net ,sql server ,docker ` | `.net ,c# ,sqlserver ,linux system ,network` | 69 chars | 2026-04-01 | web/software |
| 3 | `.net backend developer` | `.net mvc core , .net core , mssql server ,docker , kuberneets , ubuntu,ııs , linq , ef core , ` | `ingilizce , üniversite mezunu` | 93 chars | 2026-06-08 | web/software |
| 4 | `dev ops` | `dev ops ,docker işletim sistemleri` | `devopscu` | 9 chars | 2026-06-11 | web/software (DevOps) |

### 5.3 Assessment — these cannot serve as the paper's three postings

Stated plainly, because it determines what Phase 3 needs:

- **All three database rows are ad-hoc developer test data**, not study material. The evidence
  is in the text itself: a required skill of `computer`, misspellings `kuberneets` and `ııs`,
  a requirements field reading `devopscu`, a 9-character description, and trailing-comma
  artefacts from manual entry. They were created on three separate occasions two months apart
  during ordinary feature work.
- **All four available postings sit in one domain.** Every one is .NET/web/DevOps. There is
  **no data-science/AI posting and no embedded-systems posting anywhere** — so two of the
  paper's three domains have no posting at all, in the repository or the database.
- Consequence: a 30 × 3 pair matrix cannot be built from existing material. Phase 3 needs
  **three author-written postings**, one per paper domain, in the shape of §5.1.

---

## 6. Captured probe output (verbatim)

```
Reading shipped inference parameters from: D:\Graduation_Project\Graduation_Project\appsettings.json
  DeploymentName   = gpt-4o
  Temperature      = 0.2
  MaxOutputTokens  = 800
  MaxRetries       = 2
  TimeoutSeconds   = 30

Probe description: 3001 words, 31921 chars, ends with the sentinel.

=== Scenario A: well-formed reply (captures the request) ===
  HTTP requests observed : 1
  Returned status        : Success
  Attempts recorded      : 1
  Method                 : POST
  Request target         : /openai/deployments/gpt-4o/chat/completions?api-version=2024-10-21
  Path                   : /openai/deployments/gpt-4o/chat/completions
  Query                  : ?api-version=2024-10-21
  >> api-version         : 2024-10-21
  --- request body: top-level properties ---
    messages                 = [array of 2]
    model                    = "gpt-4o"
    response_format          = {"type":"json_object"}
    temperature              = 0.2
    max_tokens               = 800
  --- messages on the wire ---
    role=system  chars=   517 words=   73 endsWithSentinel=False
    role=user    chars= 31972 words= 3007 endsWithSentinel=True

=== Scenario B: malformed JSON every time (schema retries) ===
  HTTP requests observed : 3
  Returned status        : SchemaFailure
  Attempts recorded      : 3
    attempt 1/3: succeeded=False reason=response did not parse as JSON: 't' is an invalid start of a property ...
    attempt 2/3: succeeded=False reason=response did not parse as JSON: 't' is an invalid start of a property ...
    attempt 3/3: succeeded=False reason=response did not parse as JSON: 't' is an invalid start of a property ...

=== Scenario C: HTTP 500 every time (transport retries) ===
  HTTP requests observed : 3
  Returned status        : ServiceError
  Attempts recorded      : 1
  (one application attempt; the retries above are transport-level)

Done. No request left the loopback interface.
```

---

## 7. Summary of what changed relative to `PAPER_FACTS.md`

| Item | Was | Now |
|---|---|---|
| API version | NEEDS HUMAN | **FOUND: `2024-10-21`**, captured from the request URI |
| `top_p` | NOT FOUND (inferred from code) | **Confirmed absent from the request body** |
| Max completion tokens | 800, from config | **Confirmed on the wire as `max_tokens: 800`** |
| `response_format` | `json_object`, from code | **Confirmed on the wire as `{"type":"json_object"}`** |
| Truncation limit | NOT FOUND (inferred from code) | **Confirmed absent by measurement** — a 3 001-word description reached the wire whole |
| Schema retries | 3 attempts, from code | **Measured: 3 HTTP requests → `SchemaFailure`** |
| Transport retries | `ClientRetryPolicy(2)`, from code | **Measured: 3 HTTP requests inside 1 application attempt → `ServiceError`** |

Still **NEEDS HUMAN**, unchanged: the Azure **deployment type** (Standard / Global Standard /
Data Zone), which exists only in the Azure portal — there is no IaC in this repository.
