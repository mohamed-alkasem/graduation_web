# RESULTS_v2.md — evaluation run v2 (successful attempt)

Source files: `evaluation/runs_v2.csv` (50 rows), `evaluation/scores_v2.csv` (150 rows),
console log `evaluation/run_v2_console.log`. Supersedes CHANGES.md §3 ("no data"): the 401
attempt is kept as `runs_v2_attempt1_401.csv` / `scores_v2_attempt1_401.csv`.

| Property | Value |
|---|---|
| Run (UTC) | 2026-12-07 20:03:08 – 20:06:38 |
| Model version observed | **gpt-4o-2024-11-20** (identical to v1, `stability_runs_v1.csv`) |
| Region observed | Sweden Central |
| Configuration | temperature 0.2, max_tokens 800, MaxRetries 2, timeout 30 s, weights 0.45 / 0.35 / 0.20 |
| Model attempts | 103 of 103 planned (logical calls 103) |
| Failures / retries | 0 of 50 runs / 0 of 50 runs |
| finish_reason | `Stop` on every call (no completion reached the 800-token cap) |
| Tokens | 54 037 total (quality 22 215 in / 9 905 out; tags 18 905 in / 1 922 out; + 3 posting extractions) |

## 1. Quality score, 5 runs per project

| Project | Mean | SD | Min | Max |
|---|---:|---:|---:|---:|
| P1 | 92.0 | 0.00 | 92 | 92 |
| P2 | 87.4 | 1.34 | 85 | 88 |
| P3 | 94.4 | 1.34 | 92 | 95 |
| P4 | 93.6 | 0.89 | 92 | 94 |
| P5 | 88.0 | 0.00 | 88 | 88 |
| T1 | 26.0 | 4.18 | 20 | 30 |
| T2 | 20.0 | 0.00 | 20 | 20 |
| T3 | 20.0 | 0.00 | 20 | 20 |
| T4 | 20.0 | 0.00 | 20 | 20 |
| T5 | 10.0 | 0.00 | 10 | 10 |

- Detailed (P) mean **91.08**, thin rewrites (T) mean **19.20**, gap **71.88** points.
  Per-pair gap P_i − T_i: 66.0, 67.4, 74.4, 73.6, 78.0.
- Largest within-project SD: **4.18** (T1); every detailed project ≤ 1.34.
- v1 (no rubric, same model version) put P1, P3, P4, P5 at exactly 92 in every run (P2 91.2).
  With the anchored rubric the five detailed projects spread over 87.4–94.4.

## 2. Skill-tag stability (mean pairwise Jaccard over the 5 runs)

P1 0.958 · P2 0.950 · P3 1.000 · P4 0.815 · P5 1.000 · T1–T5 1.000.
Domain extraction was identical across runs for every project except **T2**, where
`healthcare` was returned in 3 of 5 runs and nothing in 2.

## 3. Match score S per project × posting (mean ± SD over 5 runs)

| | J1 e-commerce | J2 healthcare | J3 education |
|---|---:|---:|---:|
| P1 e-commerce | **88.20 ± 0.00** | 32.20 ± 0.00 | 32.20 ± 0.00 |
| P2 healthcare | 30.59 ± 0.47 | **95.59 ± 0.47** | 30.59 ± 0.47 |
| P3 fintech | 33.04 ± 0.47 | 42.04 ± 0.47 | 33.04 ± 0.47 |
| P4 logistics | 32.76 ± 0.31 | 41.76 ± 0.31 | 32.76 ± 0.31 |
| P5 education | 30.80 ± 0.00 | 30.80 ± 0.00 | **84.55 ± 0.00** |
| T1 | 18.10 ± 1.46 | 9.10 ± 1.46 | 9.10 ± 1.46 |
| T2 | 7.00 ± 0.00 | 28.00 ± 10.95 | 7.00 ± 0.00 |
| T3 | 7.00 ± 0.00 | 7.00 ± 0.00 | 7.00 ± 0.00 |
| T4 | 7.00 ± 0.00 | 7.00 ± 0.00 | 7.00 ± 0.00 |
| T5 | 3.50 ± 0.00 | 3.50 ± 0.00 | 3.50 ± 0.00 |

- Each of the three projects designed for a posting ranks first for it, by ≥ 51 points over the next candidate.
- P3 and P4 have no matching posting and stay at 33–42.

## 4. Observations to report as limitations

1. **Quality floor in unrelated pairs.** With skill fit and domain both 0, S = 0.35 × quality,
   so a strong but irrelevant project scores ≈ 31–33 (e.g. P1–J2 = 32.2), above every thin
   project on its *own* domain except T2–J2 at best.
2. **Domain flip on thin text.** T2–J2 SD 10.95 comes entirely from the domain component
   (0.20 weight × 100) switching on and off between runs.
3. **Model lifecycle.** The deployment (`gpt-4o`, Standard, Sweden Central) shows lifecycle
   status *Legacy* and a model retirement date of **2027-04-14** in the Foundry portal, so the
   run is reproducible on this exact version only until then.
