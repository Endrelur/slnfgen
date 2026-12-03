# Proposal: benchmark and accuracy statistics

Revision: 3 (2026-12-03). Status: awaiting approval. The corpus list (section "Corpus") is proposed and awaits the user's approval.

Revision 3 widens the accuracy data from 5 repositories to 30, defines the ground truth precisely, counts how many misses slnfgen's own findings explain, and keeps one result per tool version so that a new release can be compared with the one before it. The changes from revision 2 are listed at the end of this file.

## Why

The numbers in `docs/performance.md` and the README were typed by hand, from one earlier run, and there are no charts. A reader cannot see at a glance how fast slnfgen is on well-known repositories, or how correct its dependency closure is. Nothing checks that a table and a number elsewhere still agree.

The accuracy of the closure is measured against MSBuild's own evaluation. Five repositories are not enough to tell how often the closure differs in real code, and one recall number hides whether the misses have a known cause. The accuracy data therefore needs a broader corpus, a precise definition of the truth, a count of the misses that slnfgen cannot explain, and a history by tool version.

## What changes

1. One data file, `docs/data/statistics.json`, is the single source of every statistic. It holds the current pins of the corpus and one `runs` entry per tool version, so that results of different versions can be compared.
2. `scripts/collect-statistics.py` produces the entries for the data file. It runs a given slnfgen executable on the pinned repositories, and it runs the MSBuild oracle (`msbuild_closure.py`, which is in the released tool's tree and is brought into this branch in T2; see open point 5). It is the only way numbers get into the file.
3. The oracle results are cached outside the repository, so that a new run of slnfgen alone is cheap.
4. `scripts/render-statistics.py` (Python standard library only) reads the data file and writes the SVG charts in `docs/img/` and the generated tables inside marked blocks of `docs/benchmarks.md` and `README.md`. `--check` fails when a generated file differs from what the data would produce.
5. `docs/benchmarks.md` holds everything: the machine, the method, the truth definition, the corpus and its selection criteria, timing for the timed repositories, accuracy for all repositories, how to refresh, and the known limits. The README shows one chart and a short table.
6. A reader can reproduce the numbers. Each run stores how it was made. `scripts/collect-statistics.py --verify` repeats a measurement and compares it with the stored one.
7. CI runs `render-statistics.py --check` and the tests, so a number and its chart cannot drift apart.

## Corpus (proposed, awaiting approval)

Thirty repositories: the three already pinned in this branch (`sdk`, `roslyn`, `aspnetcore`), the two scan repositories `iot` and `garnet` (their pins are in the released tool's `tools/fixtures.json`, not yet in this branch), and 25 new repositories chosen from 39 usable candidates in the two probe reports. The full table with commit SHAs, solution files and properties is in `specs/statistics.md`.

Selection criteria, in this order:

- Usable on Linux: at least 80% of the solution's projects evaluate with the oracle. All 25 new repositories passed this in the probes. `dotnet/wpf` did not (69%) and is excluded.
- Signal: at least one probe result with a miss or an extra, so that the repository can show a difference. Fourteen of the 25 have one. The other eleven are controls: they show whether slnfgen reports false extras.
- Diversity: solution format (`.sln` and `.slnx`), central package management, Arcade and traversal SDKs, multi-targeting, legacy-style projects, F# projects, and solutions in a subfolder.

Why 30 and not 100:

- Cost: the probes measured 2,772 MB of working trees for the 25 new repositories. A corpus of 100 would need about three to four times that disk space and the same multiple of fetch time. The oracle itself is cheap (1.8 to 9.6 seconds per run in the probes), so the oracle does not set the limit.
- Signal: most usable candidates evaluate cleanly. Additional clean repositories add little, because the misses that matter come from a small set of causes (MSBuild conditions on properties, imported files and undecided constructs) that the 30 already cover.
- Review load: every unexplained miss needs a person to look at it. Thirty repositories with a few misses each is a list one reviewer can work through. A hundred would not be read.

How a repository is added or dropped later:

- Add: one entry in `fixtures.json` with its commit, solution, properties and purposes, then one full collection run. The oracle cache keeps the other repositories cheap, so the rerun costs the new repository's oracle runs and the slnfgen runs of all. The new run is appended to `runs` for the current tool version.
- Drop: remove the entry from `fixtures.json` in a commit and collect again. Earlier runs keep the repository as history. The charts show only the repositories of the latest run.
- Change a pin: a deliberate commit that changes the entry in `fixtures.json` and the latest run. Earlier runs keep the commit they measured, and the before-and-after chart marks a repository whose pin changed between the two runs.

## Ground truth in brief

The oracle is MSBuild itself, run on Linux with the .NET SDK that is on the machine, evaluating the default Configuration (Debug) only. The collector runs it twice, for Debug and for Release, and the truth of a start project is the union of the two closures. A project whose only extra cause is an operating-system condition that slnfgen cannot decide is counted as a platform extra and is not an error. Every other extra is an error. This is a limit of the ground truth. Agreement with MSBuild on Linux is not a proof that slnfgen is right on Windows. The full definition is in the spec.

## Non-goals

- No change of tool behavior in this change. The accuracy fixes are a separate change, `accuracy-gaps`, drafted in parallel. This change measures; it does not fix.
- No scaling series (1,000 to 50,000 projects). The existing section in `docs/performance.md` stays as it is.
- No benchmark numbers produced on CI runners are committed. They are too noisy. CI only checks consistency.
- No timing of the 30 repositories in this change. Timing stays on the five repositories that are timed today, plus any the user adds later.
- No web page, no external chart service and no new package. The collector and the renderer use the Python standard library only.
- No support matrix of solution formats, project types or platforms.

## Approval envelope (estimates, not measurements)

- Agents: one writer for T2 and T3 on `feat/benchmark-statistics` (sequential), one writer for T4 after T3 is committed, and three reviewers: spec auditor, test skeptic, and a security reviewer for the collector (it runs third-party MSBuild evaluation and handles clones). One writer per branch.
- Model tier: to be set by the lead. This draft does not assume a tier.
- Time: T2 is the largest task, about three to four hours of agent time including the failing tests. T3 is mostly machine time: fetching the checkouts (the network decides), about 60 oracle runs of 2 to 10 seconds each, and timing of the five timed repositories with the release binary. T4 is about two hours of writing and checks.
- Spend: none beyond the model calls.
- Disk: about 6 GB outside the repository (fetched checkouts of the 30 repositories, the oracle cache and scratch folders). The probes measured the 25 new repositories at 2,772 MB of working trees in total; the other five are not measured.

## Changes from revision 2

- Corpus: 30 repositories instead of 5. The five existing repositories stay. Two of them (`iot` and `garnet`) are pinned in the released tool's `fixtures.json` and are added to this branch's `fixtures.json` (the branch has only `sdk`, `roslyn` and `aspnetcore`).
- Accuracy measures a sample of 10 start projects per repository (all projects when a solution has fewer), chosen by a fixed rule, instead of the import-scan samples. The curated affected and control list stays for the integration tests.
- Accuracy metrics per repository and overall: truth size, found, missed, extra (split into platform, scope and error extras), recall, share of complete filters, and explained and unexplained misses. The headline is the count of unexplained misses, with a target of zero.
- The ground truth is defined: Debug and Release, union of closures, Linux, the SDK on the machine, and the two kinds of extra that are not errors.
- The oracle cache is new.
- The method `static-upper-bound` is removed. A repository on which MSBuild evaluation fails for more than 20% of its projects is not in the corpus.
- The data file has schema version 2 and holds one `runs` entry per tool version. The charts show the latest version next to the previous one.
- Charts: three accuracy charts (recall per repository, unexplained misses per repository, share of complete filters) and the timing chart. The accuracy charts are horizontal bars, because 30 labels do not fit under columns.
- The README shows the recall chart and a short table. Revision 2 showed the timing chart.
- Tasks are reworked: T1 stays done, T2 is the collector and the corpus, T3 is the first real data run, T4 is documents and CI.

## Open points (decisions needed; "before T2" blocks the writer)

1. Corpus approval (before T2). The user approves or changes the 30-repository table in the spec.
2. Pins of `iot` and `garnet` (before T2). This branch's `fixtures.json` has only `sdk`, `roslyn` and `aspnetcore`. The other two pins exist only in the released tool's `tools/fixtures.json` (`iot` b9c9bb5ac2d32fe5626c08c8b9ec493fbd3296e5, `garnet` de481d1a459ca6cfeb54f35b362e614319ed1ce9). They are added as proposed. Confirm.
3. The .NET integration loader (before T2). `FixtureCatalog` reads every entry of `fixtures.json` into `FixturePin`, which requires `centralProject` and `expectations`. Twenty-seven new entries without them would break the integration tests. Option A (recommended, and the spec's choice): one `fixtures.json`, and the loader accepts entries without those fields (scenario 34). Option B: a `corpus.json` read by the same fetch script with the same validation.
4. Heavy integration job (before T2). `integration-heavy.yml` runs every entry for `all`. The spec selects only entries with purpose `integration` (scenario 20). Confirm.
5. Two scripts from the released tool (before T2). `msbuild_closure.py` (the oracle) and `make-solution.py` (for `extensions`) are in the released tool's tree, not in this branch. The branch's `scripts/oracle_closure.py` is a different, XML-only reader. The spec copies both into `scripts/` with tests, and adds no package. Confirm.
6. `extensions` solution (before T2). The repository has no solution file. The generated solution lives outside the checkout, because the oracle refuses a solution outside the repository, and the oracle is run with `--projects`. The probe used a copy of the repository in a sandbox instead. Confirm.
7. Level 1 for GEN007 (decide now, product change later). slnfgen 0.2.0 names no file for a GEN007 finding with several properties, and only the first use for a single property. Level 1 for GEN007 needs the product change in `accuracy-gaps`. The headline counts level-3-only misses as unexplained, so the baseline number will be stricter than a file-level count. Tell the `accuracy-gaps` author that GEN007 must name the file for each property.
8. Scope extras (decide). The spec adds a category that the brief did not have: an extra project whose type the oracle does not read, such as `.ilproj`. The two Winforms extras are of this kind. The spec does not count them as errors, as with platform extras. The brief said every other extra is an error. Confirm or make them errors.
9. Platform extras (accept or change). The check is a text heuristic: a GEN006 file that holds an operating-system construct and mentions the extra's file name. It is approximate. The baseline report lists each platform extra with its file for review.
10. EFCore SDK (before T3). `global.json` pins `12.0.100-alpha`, which is not installed. The probe ran the oracle with a reduced `global.json` (SDK 11.0.100). The spec records this as `globalJson: reduced to msbuild-sdks`. Options: keep with that note, install the pinned SDK on the machine, or drop EFCore.
11. Umbraco exit code (decide). slnfgen exits 4 on three IIS Express URL entries, though the filters are written. Scenario 48 accepts exit 4 only when every error is GEN003. The alternative is to drop Umbraco.
12. Properties (decide). The 25 new repositories set no properties, which is the probe baseline. Jellyfin's misses (Configuration) and some Aspire and Orleans misses (`RepoRoot`, `OrleansBuildTimeCodeGen`) will appear as explained misses. The alternative is to pin properties per repository, as `aspnetcore` does with `RepoRoot`.
13. README chart (decide). The spec shows the recall chart. The unexplained-miss chart is the headline. Choose one.
14. Sampling rule (note). The probes used two rules: probe A by file name with floor(N/10), probe B by path with floor(i * n / 10). The spec uses probe B's rule with a case-insensitive sort. The probe samples are not reused.
15. Timing (note). The five timed repositories are measured again with 0.2.0 in T3. The Debug-build figures in the `performance` blocks of `fixtures.json` are not reused. The timing configuration is one filter with every project, and it lives in the cache, not in the checkout.
16. T1 (note). Schema 2 and the accuracy charts replace T1's schema 1 and charts. The T1 commits stay. No older data file exists, so there is no migration.
17. Tool identity (note). The tag `v0.2.0` in this branch points to `4a8f10fdf1924b7aefa9c4e17e7ee85a810b5167`, and the release binary prints `0.2.0`. Its checksum has not been compared with a release checksum file yet (T3 step 2).
18. Estimates (note). The 2,772 MB figure covers the 25 new repositories from the probes. The other five are not measured. The fetch time depends on the network. The lead's 4 GB and 2 to 3 hours are kept as the envelope; they are not measured here.
19. Security wording (decide). MSBuild evaluation runs the code that a repository supplies. The minimal environment does not sandbox that. The docs say the collector runs only on pinned public repositories. The security reviewer confirms the wording.
20. Model tier and time (decide). The brief leaves the model tier open. The lead sets it.
