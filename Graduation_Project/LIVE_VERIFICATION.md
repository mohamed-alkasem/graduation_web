# LIVE_VERIFICATION.md

Results of running the evaluation and matching pipeline against the live Azure OpenAI
deployment. Closes out the "not verified live" items in `CONFIG_REPORT.md` §8 and records
four measurements the paper can report.

Raw per-run data: [`live_checks/stability_runs.csv`](live_checks/stability_runs.csv)
Harness: `Graduation_Project.LiveChecks/`
Fixtures: `Graduation_Project.LiveChecks/Fixtures/projects.json`

---

## 1. Run identification

| Item | Value |
|---|---|
| Date | **2026-08-14** |
| Reported run started | **09:00:13 UTC** |
| Deployment name | `gpt-4o` |
| **Model version actually served** | **`gpt-4o-2024-11-20`** (observed on all 60 attempts) |
| **Azure region** | **Sweden Central** (from the `x-ms-region` response header) |
| Client connection | Residential broadband, Türkiye, over the public internet. **Not** an Azure-hosted client, so the latency figures include ordinary internet transit and are an upper bound on what a co-located deployment would see |
| Model attempts in the reported run | **60** |
| Total attempts across all three harness runs | ≈173 |
| Truncated responses | **0** — `FinishReason` was `Stop` on all 60 |

The model version and region were previously unknown: neither appears anywhere in
configuration. Both are now observed facts, captured from the response itself rather than
assumed. They are properties of the deployment on the stated date and can change without
any change to this repository.

**Three runs were made.** The numbers below are from the final run, which is the one the
CSV holds. The two earlier runs are cited only where they change a conclusion — they do,
once, and it is stated where it happens.

---

## 2. Part 1 — closing out §8

### 2.1 Schema conformance and the 800-token limit — **CONFIRMED**

`gpt-4o` returned skill and domain tags in the requested schema at temperature 0.2 on every
attempt. Across all 50 stability calls the retry loop never fired: `quality_attempts` and
`tag_attempts` are `1` in all 25 CSV rows.

**Was 800 ever the binding constraint? No — but the headroom is smaller than it looks.**

| | Reported run | Max across all three runs |
|---|---|---|
| `EvaluateProjectAsync` completion tokens | mean 409.8, max **508** | max **751** |
| `ExtractSkillsAndDomainsAsync` completion tokens | mean 63.8, max **91** | max 91 |

No response was truncated: `FinishReason` was `Stop` for every call in every run, so no
token count "would have been needed" beyond what was produced. But one call in an earlier
run reached **751 of the 800 budget — 94 % of the limit, 49 tokens of headroom** — while
the next-highest in that same run was 480. Project evaluation output is long-tailed, and a
somewhat longer project description could cross the limit.

Consequence if it did cross: the response is cut mid-JSON, fails to parse, and the retry
loop treats it as a schema failure — burning all three attempts on an input that will
truncate every time, then returning `SchemaFailure`. The design degrades safely (no false
score), but it would waste the full retry budget. See §5.

### 2.2 Retry recovery from a malformed response — **CONFIRMED**

Forced with the compile-time hook (`LIVE_CHECKS_CORRUPTION`), which replaces the first
attempt's response with malformed JSON. The hook is compiled out of every normal build; the
committed default build does not contain it. Log lines from the live run:

```
warn: Graduation_Project.Services.AiEvaluationService[0]
      EvaluateProjectAsync: attempt 1/3 rejected (response did not parse as JSON:
      't' is an invalid start of a property name. Expected a '"'.
      Path: $ | LineNumber: 0 | BytePositionInLine: 15.). Retrying.
info: Graduation_Project.Services.AiEvaluationService[0]
      EvaluateProjectAsync: succeeded on attempt 2/3.

  status=Success, score=92, attempts=2
    attempt 1/3: succeeded=False reason=response did not parse as JSON: ... (5863ms)
    attempt 2/3: succeeded=True  reason=-                                  (5520ms)
```

Attempt 1 failed with a stated reason, attempt 2 succeeded, and the caller received
`Success` with a real score — not a zero and not a `SchemaFailure`.

### 2.3 End-to-end component values from live tags — **CONFIRMED**

A full match calculation where all three components derive from live model output:

```
status=Success, total=92.30, 2 model attempts, 1993ms
  TechnicalSkillFit   score=100  weight=0.45  contribution=45     measurable=True
  ProjectQuality      score= 78  weight=0.35  contribution=27.3   measurable=True
  DomainRelevance     score=100  weight=0.20  contribution=20     measurable=True
  matched skills : c#, asp.net core, sql server, react
  missing skills : (none)
  matched domains: e-commerce
```

45 + 27.3 + 20 = 92.30, matching the stored total exactly. The skill and domain tags on
both sides came from `ExtractSkillsAndDomainsAsync`; only `ProjectQuality` used a
pre-existing stored evaluation score, which is the intended design.

### 2.4 `EvaluateProjectAsync` persists a score — **CONFIRMED**

Against the real database, using a throwaway student and project deleted afterwards:

```
status=Success, projectEvaluationStatus=Evaluated, persistedScore=85, strengthPoints=present
```

A `ProjectEvaluation` row was written with a real score and non-empty Turkish narrative
fields, and the project moved to `Evaluated`.

---

## 3. Part 2 — the four measurements

### 3.1 Model version actually served

**`gpt-4o-2024-11-20`**, identical on all 60 attempts of the reported run and on both
earlier runs. Report it as: *deployment `gpt-4o` resolved to model version
`gpt-4o-2024-11-20` in region Sweden Central on 2026-08-14.*

### 3.2 Latency

Wall-clock, request to parsed result, including any retries. n = 25 logical calls each.

| Operation | n | Mean | Median | Min | Max | SD |
|---|---:|---:|---:|---:|---:|---:|
| `EvaluateProjectAsync` | 25 | **9467.7 ms** | 7815.0 ms | 4692 ms | **27381 ms** | 5036.8 ms |
| `ExtractSkillsAndDomainsAsync` | 25 | **1253.7 ms** | 1188.0 ms | 744 ms | 2157 ms | 393.3 ms |

Conditions: 2026-08-14, Sweden Central, residential broadband in Türkiye over the public
internet, calls issued sequentially with no concurrency.

Project evaluation is roughly **7.5× slower** than tag extraction, which follows from
output length: it produces ~410 completion tokens against ~64.

**The maximum is the number that matters.** One call took **27381 ms against a configured
30-second timeout** — 2.6 seconds of headroom — and a second exceeded 20 s. Both were on
P5. Earlier runs peaked at 13.8 s and 12.6 s, so this tail is intermittent rather than
input-specific. See §5.

An applicant submitting one project therefore waits ~9.5 s in the median case for
evaluation, and a match calculation costs two extraction calls (~2.5 s).

### 3.3 Token usage

| Operation | Prompt mean | Prompt max | Completion mean | Completion max | Total mean |
|---|---:|---:|---:|---:|---:|
| `EvaluateProjectAsync` | 464.2 | 480 | 409.8 | 508 | **874.0** |
| `ExtractSkillsAndDomainsAsync` | 519.0 | 535 | 63.8 | 91 | **582.8** |

Prompt size is stable because the system prompt dominates and the fixtures are of similar
length. Completion size varies far more, and is the component at risk from the 800 cap.

A single applicant's match costs two extraction calls ≈ 1166 tokens; adding a project
evaluation brings a typical full flow to roughly **2040 tokens**.

### 3.4 Output stability under repetition — the important one

#### Project quality score

Identical input, five times each.

| Project | Domain | The five values | Mean | SD | Range |
|---|---|---|---:|---:|---:|
| P1 | e-commerce | 92, 92, 92, 92, 92 | 92.00 | 0.00 | 0 |
| P2 | healthcare | 92, **88**, 92, 92, 92 | 91.20 | 1.79 | **4** |
| P3 | fintech | 92, 92, 92, 92, 92 | 92.00 | 0.00 | 0 |
| P4 | logistics | 92, 92, 92, 92, 92 | 92.00 | 0.00 | 0 |
| P5 | education | 92, 92, 92, 92, 92 | 92.00 | 0.00 | 0 |
| **Pooled** | | **24 × 92, 1 × 88** | **91.84** | **0.80** | **4** |

Across all three harness runs — 75 scored calls — the observed values were **92 (74 times)
and 88 (once)**. The two earlier runs returned 92 for all 25 calls, with SD exactly 0.

**Run-to-run variation is therefore very small — and that is not the interesting result.**
The interesting result is that **five substantially different projects, spanning
e-commerce, medical imaging, fintech, logistics and mobile education, received the same
score.** Repetition noise is near zero; between-project discrimination is also near zero.

#### Does the score respond to anything?

Because "every score was 92" is ambiguous between *the scorer is constant* and *these five
fixtures happen to be uniformly well written*, a supplementary probe re-scored the same
five projects using deliberately thin one-line descriptions:

| Probe | Description length | Score |
|---|---:|---:|
| T1 e-commerce | 58 chars | 75 |
| T2 healthcare | 68 chars | 75 |
| T3 fintech | 49 chars | 75 |
| T4 logistics | 48 chars | 75 |
| T5 education ("Bir mobil uygulama.") | 19 chars | 45 |

Detailed mean 91.84, thin mean 69.00, difference **22.84**. The standalone persistence
check, using a mid-length description, scored **85**.

So the scorer is not a constant — but it behaves as a **coarse classifier over description
depth**, not a 0–100 quality measure. Observed values cluster on a handful of points
(92 / 85 / 75 / 45), and within a depth tier it returns the *same* number regardless of
domain or technical content. Four of the five thin descriptions scored exactly 75.

**What it is actually measuring is how much the student wrote, not how good the work is.**
The model never sees the repository, the running system, or the uploaded file — only the
self-written description — so a verbose description of weak work outscores a terse
description of strong work. The component is gameable by writing more.

#### Skill tags

Pairwise Jaccard between the tag sets from the five runs of each project (10 pairs each).

| Project | Mean Jaccard | Min Jaccard | Union | In all 5 | In exactly 1 |
|---|---:|---:|---:|---:|---:|
| P1 e-commerce | 0.917 | 0.800 | 20 | 16 | 2 |
| P2 healthcare | 0.967 | 0.917 | 12 | 11 | 0 |
| P3 fintech | **1.000** | **1.000** | 11 | 11 | 0 |
| P4 logistics | 0.815 | **0.692** | 13 | 9 | 0 |
| P5 education | **1.000** | **1.000** | 8 | 8 | 0 |

Tag extraction is considerably more stable than it is discriminating-free: three of five
projects were perfectly reproducible, and the worst pair still agreed on ~69 % of tags.

Tags appearing in **all five** runs (the stable core):

- **P1:** asp.net core, azure blob storage, chart.js, docker compose, entity framework core,
  github actions, hangfire, jwt, react, redux toolkit, repository pattern, rowversion,
  sql server, typescript, web api, xunit
- **P2:** densenet-121, docker, fastapi, grad-cam, imagenet, nih chestx-ray14, postgresql,
  pydicom, python, pytorch, streamlit
- **P3:** apache kafka, gatling, gradient boosting, grafana, java, kafka streams,
  micrometer, postgresql, prometheus, redis, spring boot
- **P4:** go, grpc, kubernetes, openstreetmap, osrm, postgis, postgresql, redis, rest
- **P5:** cloud firestore, drift, firebase authentication, firebase storage, flutter,
  flutter test, riverpod, sqlite

Tags appearing in **exactly one** run: only two in the whole dataset, both on P1 —
`ef core in-memory` and `unit of work pattern`. Both are *rephrasings* of tags that were
otherwise stable (`ef core inmemory`, `unit of work`), not hallucinated technologies. The
instability is naming, not substance — but since `MatchScoreCalculator.TagsMatch` compares
normalised strings with a substring fallback, a rephrasing can still change whether a
required skill is counted as matched.

P4's lower agreement (0.815) came from the same mechanism: variable inclusion of
lower-salience tags such as `2-opt`, `simulated annealing` and `solomon benchmark`.

#### Domain tags

Perfectly stable and correct: **25 of 25 runs returned exactly one domain**, and it was the
intended one every time — `e-commerce`, `healthcare`, `fintech`, `logistics`, `education`.
Zero variation. Domain relevance is the best-behaved of the three model-derived signals.

#### Induced ranking

| | |
|---|---|
| Ranking by mean score | P1 > P3 > P4 > P5 > P2 |
| Distinct mean values | **2 of 5** |
| Runs whose ranking differs from the mean ordering | **4 of 5** |
| Ties within each run | 3–4 among 5 projects |

**This table must not be read as "the ranking is 80 % unstable".** With 24 of 25 scores
identical, there is almost nothing to rank: every run contains three or four ties, and the
printed order is decided by the sort's tie-breaking, not by measured differences. The
honest statement is that **the project quality score does not induce a usable ranking over
projects of comparable description quality.** The single 88 is enough to reorder the whole
list, which is a symptom of the same problem, not evidence of ranking instability.

For comparison, the first two harness runs produced *all* 25 scores identical, where the
ranking is formally undefined — the harness now detects and reports that case explicitly
rather than printing a misleading "0 runs differ".

---

## 4. What the live run revealed that the unit tests had missed

Four findings. None is a coding defect in the sense of a wrong branch; all four are things
only a live run could show.

### 4.1 The project quality component carries almost no discriminating signal

**The most consequential finding of this run.** `ProjectQuality` holds 35 % of the match
weight, but for candidates who all write a reasonable description it contributes a
near-constant ~32 points to everyone (0.35 × ~92). In the observed data it separated
projects not at all.

Effective discriminating weight of the score is therefore closer to
**0.45 technical skill fit + 0.20 domain relevance**, renormalised to ~0.69 of the total,
with the remaining ~0.31 acting as a near-constant offset. The unit tests could never have
caught this: they verify that 80 × 0.45 + 60 × 0.35 + 50 × 0.20 = 67, which is arithmetic,
not whether the model ever produces a 60.

No code change is proposed here — changing the weights or the component definition on the
strength of five fixtures would be overfitting to a tiny sample. It is reported so the
paper does not claim discriminating power the component does not have.

### 4.2 The 30-second timeout is nearly binding at the tail

One evaluation call took 27.4 s against `TimeoutSeconds: 30`. That is 91 % of the budget.
Had it crossed, the result would have been `ServiceError` and the project marked `Failed` —
correct behaviour, but a failure caused by configuration rather than by anything wrong with
the request. The mean is 9.5 s, so the tail is roughly 3× the mean.

The unit tests cannot see this: they never make a network call. Whether to raise the
timeout is a judgement call for the author, and I have not changed it — but the paper
should not describe 30 s as comfortable headroom, because on this evidence it is not.

### 4.3 The 800-token cap has a long tail too

Same shape of risk: completion length peaked at 751 of 800 in one run while the median run
sat near 410. Both limits look generous at the median and tight at the tail.

### 4.4 Tag instability is lexical, not semantic — which the matcher can still feel

The only tags that appeared in a single run were `ef core in-memory` and
`unit of work pattern`, both rephrasings of otherwise stable tags. The model is not
inventing technologies. But `TagsMatch` compares normalised strings, so a hyphen or an
added word can flip a required skill between matched and missing, and each flip moves
technical skill fit by `100/|required skills|` points — 25 points on a posting listing four
skills. The pooled effect is small here because required-skill lists are short and the
core tags were stable, but it is a real sensitivity that a unit test with fixed tag sets
cannot expose.

---

## 5. Still unverified after this run

1. **Behaviour under a truncating input.** No response hit the 800-token cap, so the path
   where truncation causes a parse failure, exhausts all three attempts and returns
   `SchemaFailure` has not been exercised end-to-end. The retry mechanism itself is proven
   (§2.2); what is unproven is that a systematically over-long input degrades the way the
   design intends.
2. **Behaviour under a real timeout or a 429.** Both were configured but never triggered.
   The transport `RetryPolicy` therefore remains unexercised against the live service.
3. **Scoring behaviour on genuinely weak work.** The probe varied *description length*, not
   project quality. Whether the model distinguishes a well-described bad project from a
   well-described good one is untested, and on the evidence of §3.4 it is doubtful.
4. **Sample size.** Five fixture projects, five repetitions. Adequate for detecting the
   coarse behaviour reported here; nowhere near adequate for a quantitative claim about
   score distribution, and it must not be presented as one.
5. **Concurrency.** All calls were sequential. Latency and rate-limit behaviour under
   concurrent applicants is unmeasured.
6. **Turkish-language output quality.** Narrative fields were confirmed non-empty and in
   Turkish, but their usefulness was not assessed by a human reader.
7. **Matching quality against ground truth.** Unchanged from `CONFIG_REPORT.md` §9 item 11:
   there is still no labelled dataset, no baseline and no ablation. Nothing in this run
   speaks to whether the score ranks candidates *correctly*, only to how reproducible it is.

---

## 6. Reproducing this run

```bash
dotnet user-secrets set "AzureOpenAI:ApiKey" "<key>" \
  --project Graduation_Project/Graduation_Project.csproj

# measurements only
dotnet run --project Graduation_Project.LiveChecks

# including the forced-corruption retry check
dotnet build Graduation_Project.LiveChecks -p:DefineConstants=LIVE_CHECKS_CORRUPTION
dotnet run --project Graduation_Project.LiveChecks --no-build \
  -p:DefineConstants=LIVE_CHECKS_CORRUPTION
```

Roughly 60 model calls and about five minutes. The harness rewrites
`live_checks/stability_runs.csv` and requires the database only for the persistence check
in §2.4, which creates and then deletes its own rows.

The fixtures are author-written and fictional. **Nothing from `wwwroot/uploads` was read,
sent to the model, or copied into the repository** — those are real CVs belonging to real
people.
