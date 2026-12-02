# Tasks: benchmark and accuracy statistics

Revision 3 (2026-12-03). Status: awaiting approval. The corpus list and the open points in the proposal must be decided before T2 starts. T1 stays done. T2 and T3 are one writer's work in sequence. T4 is the next writer's work and starts after T3 is committed.

Rules for every task: write the failing test first, and see it fail. Then write the code until the targeted check passes. `bash scripts/tests/run.sh` exits 0 before a commit. One commit per task (or per numbered step in T2 when it is large). One writer per branch, `feat/benchmark-statistics`. Commit author: `Endrelur <60385482+Endrelur@users.noreply.github.com>`. No push.

Writer and reviewer envelope: see the proposal, "Approval envelope". Model tier is set by the lead.

## T1: schema 1, renderer, tests (done)

Done in the three commits below, before revision 3. They implement schema version 1 and the revision-2 charts.

- `799a6f5` data schema validator and tests (`scripts/render-statistics.py`, fixtures).
- `16a3c51` SVG timing and accuracy charts with golden files.
- `757c057` marker blocks, tables, `--check` and determinism tests.

Revision 3 changes the schema to version 2, the accuracy charts and the golden files. T2 replaces those parts in new commits. T1's commits are not reverted and remain the history of the renderer. Scenarios 1 to 10 and the test items of revision 2 pass on the schema 1 fixture until T2 replaces the fixture.

## T2: collector, corpus pins, truth, explanation, verify (no real data)

Owner: writer A (`FastSimple`). Time estimate: three to four hours of agent time. Depends on: the open points in the proposal that are marked "before T2".

Steps. Each step starts with its failing tests and ends with them passing.

1. Pins (scenario 34). Add the 27 entries (`iot` and `garnet` from the released tool's `fixtures.json`, and the 25 new entries of the corpus table) to `fixtures.json`. Extend `scripts/fetch-fixtures.sh` with the selectors `corpus`, `integration` and `timing`, the `generate` field, and `SLNFGEN_FIXTURES_LIST_ONLY=1`. Make the .NET integration loader accept entries without `expectations` and `centralProject`. Failing tests: `scripts/tests/test-fetch-fixtures.sh` and the .NET unit test that parses `fixtures.json`.
2. Schema 2 in the renderer (scenarios 1 to 3, 27 to 30). Replace the schema 1 fixtures with schema 2 fixtures, add `scripts/tests/fixtures/bad/` with one file per refusal. Failing tests: `ValidationTests`. Implement.
3. Charts (scenarios 4, 5, 31 to 33). Golden SVG files for the four charts from a two-run fixture and a one-run fixture. Failing tests: `SvgTests`, `MarkerTests`. Implement. Output identical on a second run (scenario 8).
4. Collector core (scenarios 11 to 14, 35 to 39, 45 to 49). Fake CLI and fake oracle under `scripts/tests/fixtures/fake/`. Failing tests: `CollectorTests`, `CacheTests`. Implement the collector. Bring `scripts/msbuild_closure.py` into the branch as the oracle (the open point decides how; the collector records its SHA-256).
5. Truth and explanation (scenarios 40 to 44, 46, 47). Failing tests: `TruthTests`, `ClassifyTests`, `ExplainTests`, `ParseTests`, `PathTests`, with the golden cases named in the scenarios. Implement.
6. Verify (scenario 23). Failing tests: `VerifyTests`. Implement.
7. Documentation of the test list in `scripts/tests/run.sh` (one function per test group, as in T1).

Check: `bash scripts/tests/run.sh` exits 0. `python3 scripts/collect-statistics.py --help` lists every option of the spec. `dotnet test src/SlnfGen.slnx -- --filter-not-trait "Category=Integration" --ignore-exit-code 8` passes for the loader test. `python3 scripts/render-statistics.py --check` is not run in T2, because the data file is created in T3.

Done: scenarios 1 to 6, 7 to 10, 11 to 14 (scenario 15 and the document scenarios wait for T4), 23, 27 to 49 and 34 pass, and no line of `docs/data/statistics.json` exists yet. No number was typed by hand. A reviewer can read the golden files and the fake oracle outputs and recompute each golden number.

## T3: first real data (the 0.2.0 baseline)

Owner: writer A, after T2 is committed. Time: mostly machine time. Fetching the corpus takes as long as the network needs (the probes measured 2,772 MB of working trees for the 25 new repositories; the other five are not measured). The oracle runs take 2 to 10 seconds each for each repository in each configuration, so the 60 runs take minutes. The timing of five repositories with nine recorded runs per mode is the longest part of the local work. The lead's estimate of two to three hours is kept as the envelope.

Steps:

1. Fetch the corpus: `scripts/fetch-fixtures.sh corpus`. Keep the log in `<cache>/logs/baseline-0.2.0/fetch.log`.
2. Check the tool: `git rev-parse v0.2.0^{commit}` in the branch must print `4a8f10fdf1924b7aefa9c4e17e7ee85a810b5167`. The release binary `slnfgen-0.2.0` must print `0.2.0`. Record its SHA-256 and compare it with the release's checksum file. If the checksum file is not available, say so in the T3 report and do not claim it was checked.
3. Run the collection once: `python3 scripts/collect-statistics.py --cli <path>/slnfgen-0.2.0 --tool-commit 4a8f10fdf1924b7aefa9c4e17e7ee85a810b5167 --tool-build release-download --timing --cache-dir <cache>/oracle`. Keep the full log in `<cache>/logs/baseline-0.2.0/collect.log`.
4. If a repository fails, the collector writes nothing and exits 4. Fix the cause in the collector or the pin (with the lead's decision for a pin) and run again. Never edit a number in the data file by hand.
5. Run `python3 scripts/collect-statistics.py --verify --cli <path>/slnfgen-0.2.0` for all repositories and keep the log. Every accuracy count must match. Every timing median must be within 25%.
6. Create the marker blocks in `docs/benchmarks.md` and `README.md` with generated content only (no prose; T4 writes the prose). Run `python3 scripts/render-statistics.py` and then `--check`.
7. Commit `docs/data/statistics.json`, the four SVG files in `docs/img/`, and the two marker files. The commit message names the tool version and the collection date. The logs are not committed, because they hold absolute local paths. Their paths and SHA-256 values go into the T3 report.

Check: `python3 scripts/render-statistics.py --check` exits 0. `scripts/collect-statistics.py --verify` exits 0 (with the same SDK). `bash scripts/tests/run.sh` exits 0. A diff of the data file against the collector's output is empty (the collector wrote it).

Done: the data file holds one run for 0.2.0 with the 30 repositories and accuracy for each, and timing for the five timed repositories. The unexplained misses and the recall are reported as measured. They are not fixed in this change, which is measurement only. The T3 report lists per repository: the pin, the solution, the globalJson state, the sample count, the valid count, the recall, the unexplained count, and the level 3 only count.

## T4: documents and CI

Owner: writer B, after T3 is committed. Time: about two hours of writing and checks. The writer does not change the collector or the renderer except for a bug the tests reveal; such a bug is a new failing test first.

Steps:

1. Repository test (scenario 20), and the docs tests (scenarios 21, 22, 24, 25, 26, 51, 52). Failing tests first. Then write `docs/benchmarks.md` with the prose sections, the marker blocks and the captions.
2. README (scenarios 16 and 33). The recall chart and the headline table between markers, and the link.
3. `docs/performance.md` link (scenario 17), notes in `docs/dev-commands.md` and `docs/releasing.md` (scenario 17).
4. CI (scenario 18): `ci.yml` lint job runs `python3 scripts/render-statistics.py --check` and the script tests; the Windows job runs the generator tests. The pull-request workflows never fetch the corpus and never run the oracle.
5. `integration-heavy.yml`: the plan step selects only the entries with purpose `integration` for `all` (scenario 20).
6. The "Repeat it" block (scenario 22): run it yourself, from a fresh clone of the branch in scratch. The fetch step reuses the checkouts of T3 through `SLNFGEN_FIXTURES_DIR`, and the log says so. The run must reach a regenerated data file, and `--verify` must pass. Keep the log.

Check: `bash scripts/lint-workflows.sh` exits 0. `bash scripts/tests/run.sh` exits 0. `python3 scripts/render-statistics.py --check` exits 0. `dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Documentation" --ignore-exit-code 8` passes. The Repeat-it log exists.

Done: scenarios 15 to 18, 20 to 22, 24 to 26, 33, 51 and 52 pass. The rendered README and the four SVG files were looked at in a browser or an SVG viewer, and the screenshots are kept with the T4 report as evidence. A reader who has not seen the project can follow the page; the spec auditor checks this by following it.

## Review

Three reviewers, each on the final SHA of the branch. At most two fix rounds in total.

- Spec auditor: reads `proposal.md` and `specs/statistics.md`, checks that every scenario has a check that exists in the tests, that the truth definition in the spec is the one the code implements, and that the corpus and the data agree.
- Test skeptic: runs mutations that a good test must catch. Examples: the union of Debug and Release becomes the Debug closure only; the explanation rule takes "any file" instead of "every file"; the cache key drops the SDK version; the environment allowlist passes all variables; the collector writes a data file for a partial run. Each mutation must fail at least one test.
- Security reviewer (the collector runs third-party MSBuild evaluation and handles clones): the environment allowlist; the cache location; no writes into a checkout (the listing test); the `--json` target; the generated solution path and the names used in it; that no repository script is ever run; that the oracle never receives `--stub-missing-imports`; and that the documentation states that MSBuild evaluation runs repository code, so the collector is run only on pinned public repositories.
