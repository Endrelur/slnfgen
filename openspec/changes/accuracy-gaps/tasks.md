# Tasks: close the measured accuracy gaps of the dependency closure

Revision 2 (2026-12-03). Revision 1 was approved by the merge of PR #12. This revision records T0 and R1 and makes T1's brief self-contained; it changes no approved decision.

Changes from revision 1:

- T0 is partly done (the oracle's union mode, the first-statement check, the dimension counts; `notes-t0.md`). The corpus baseline moves to the `benchmark-statistics` T3 run.
- R1 is done (`notes-r1.md`). Its results are in T1 (framework entries with an undefined property), T7 (a named list declared in the project body and read by an imported target) and T8 (the expected effect on dotnet/winforms).
- T1 lists the exact scenarios it implements and the files it touches, so that its writer needs no other brief.
- Scenario references for T2, T3, T7, T8 and T11 include the new scenarios 81 to 95.

Rules for every task: write the failing test first and see it fail for the reason the scenario names. The targeted check passes. `dotnet build src/SlnfGen.slnx -warnaserror` exits 0 with 0 warnings; `dotnet format src/SlnfGen.slnx --verify-no-changes` and `scripts/check-cpm.sh` exit 0. Commit per task, author Endrelur. One writer per branch, `feat/accuracy-gaps`. Read first: AGENTS.md, this change's design (the labels F, M, H, U say what is known), and `openspec/changes/import-following/`.

Unit checks below use `dotnet test tests/SlnfGen.Infrastructure.Tests -- --filter-not-trait "Category=Integration" --ignore-exit-code 8` (or the Application or Cli test project); integration checks use `dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8` with the fixtures fetched by `scripts/fetch-fixtures.sh`; script checks use `bash scripts/tests/run.sh`. The regression guard is the `Integration` performance group (`tests/SlnfGen.IntegrationTests/Performance/`, method in `docs/performance.md`, "Regression guard").

## T0: oracle union mode, reference check and counts (done)

Status: done. a7e9234 (union oracle), c0b52fd (notes). The corpus baseline is the `benchmark-statistics` T3 run, as this task says.

- Done: `scripts/msbuild_closure.py --union NAME=V1,V2` with the combinations per edge and the usage errors (scenario 66), committed in a7e9234 with three script tests; `bash scripts/tests/run.sh` gave 130 passed at that commit.
- Done: a solution build sees `Configuration` from the first statement (design O15), with the limits stated in the design.
- Done: the dimension counts on 42 solutions (3,492 solution projects; 2,421 read no dimension; the largest need is 27 evaluations; none above 64 where the list is known), in `notes-t0.md` section 3. The 64-evaluation limit stays.
- Left, and moved: the 0.2.0 baseline on the corpus (scenario 6) is the `benchmark-statistics` T3 run, which uses the same collector and corpus. This change does not run a baseline of its own.
- Not determined (T1 recounts): the 513 aspnetcore projects with an Unknown `TargetFramework`, and SkiaSharp on Windows and macOS.

## R1: research the misses without a known cause (done)

- Note: `notes-r1.md` in this folder, with repository-relative citations and the repros `r1-tfm`, `r2-itemlist` and `r3-arcade` described.
- dotnet/winforms, 13 pairs: 2 need G1 only (T1); 11 need G1 and Arcade's `NetCurrent` family (T1 and T8).
- dotnet/extensions with `RepoRoot` set, 120 pairs: 51 from the `AotCompatibility.TestApp` start and 67 generator plus 2 analyzer pairs through `ProjectReference Include="@(AnalyzerReference)"` in `eng/MSBuild/Analyzers.targets:75-81` (T7).
- Check: the note exists and its causes are mapped to tasks. Done.

## T1: dimension engine and target frameworks (G1)

Status: done. 0158ffe (target-framework dimension), 5ba4d0d (pinned evaluation counts), 402d232 (imported-file parse moved out of `EvaluationRun`). The `net472` version defect found by the T3 table is fixed in b0b7f7e.

Writer: SlowSmart (see "Envelope"). Branch `feat/accuracy-gaps`, after c0b52fd.

What to build:

- The detection of dimension reads from the project's relevance, computed with the config's names as the only global names, as 0.2.0 does (design, "Order and nesting" item 1). In this task only the target-framework names count: `TargetFramework`, `TargetFrameworkIdentifier`, `TargetFrameworkVersion`. T3 adds the operating system and the framework functions; T2 adds configuration and platform.
- The list relevance: when the target framework is enumerated, `TargetFrameworks` becomes a relevant name with its reads closed, applied before the configured-name check (design item 3; `NameClosure.cs:53`, `:60-67`). T2 adds `Configurations` and `Platforms` in the same place.
- The combination loop around the existing pass loop: the outer evaluation without `TargetFramework`, then one inner evaluation per entry with `TargetFramework` as a global value; the union of the references; findings once (the existing `NoteKey` deduplicates); no GEN007 for `TargetFramework` in the outer evaluation of a multi-target project.
- Framework entries that depend on an undefined property are not enumerated (design item 3a, H): the shadow-text mechanism, or, if it is over budget, the fallback that the design names, with the decision reported to the lead.
- The exact evaluation count with the limit of 64, checked before each evaluation, and the `dimensionLimit` GEN006 (without the evidence fields, which are T4).
- The chain-relevance cache keyed by the set of global names (design item 6).
- A per-dimension counter next to `PassCount` (scenario 77).

Scenarios implemented and green at the end of T1: 7, 8, 9, 10, 11, 12, 13, 69, 77, 82, 84, 85 (for the repositories of scenarios 7, 81 and 82), 86 (with `TargetFramework` in place of `Configuration`, because configurations come in T2), and 81 for `TargetFrameworks`. The limit (scenario 27) is proved in T1 with a list of 64 entries (1 + 64 = 65 evaluations, 64 run, one `dimensionLimit` finding); scenarios 27 and 83 as written need the operating-system dimension and are completed in T3. Scenario 28 (import limits per evaluation) is green in T1.

Files it will touch (at `origin/main`, `src/SlnfGen.Infrastructure/Projects/Evaluation/` unless stated):

- `ProjectEvaluator.cs`: the combination loop around the pass loop (`:40-57`), the union in `Collect` (`:107-121`).
- `ProjectState.cs`: built once per evaluation with the global values (`:13`, the `PropertyEnvironment` at `:165`).
- `PropertyEnvironment.cs`: no change expected; the global values are the config's properties plus the dimension values (`:18-27`, `:34-39`).
- `NameClosure.cs`: the pairing of a dimension name with its list property (`:53`, `:60-67`).
- `ProjectRelevance.cs`, `ChainRelevance.cs`: the detection of dimension reads.
- `ChainKeyCache.cs` (`:14`, `:27-34`) and `ChainKey.cs`: the key includes the set of global names.
- `PropertyPass.cs`: `DeriveTargetFramework` (`:401-437`) with a global `TargetFramework`; the "TargetFramework is not set" reason (`:419`) only where it still applies.
- `TemplateExpander.cs` (`ValueOf`, `:88-103`) and `ValueOutcome.cs`: the record of undefined reads for framework entries (shadow text or fallback).
- `EvaluationRun.cs`: the counters (`:167`, `:187`).
- `src/SlnfGen.Infrastructure/Projects/ReferenceCollector.cs` and `FindingCache.cs`: no change expected; tests prove the union and the single finding.
- Tests in `tests/SlnfGen.Infrastructure.Tests/Projects/Evaluation/`: `FrameworkEvaluationTests.cs` (extend), a new `DimensionEvaluationTests.cs`, `SliceDifferentialTests.cs` with `tests/SlnfGen.Infrastructure.Tests/Support/SliceReads.cs` (scenario 85), `ImportBudgetTests.cs` (pass counts).

Not in T1: configurations and platforms (T2), operating systems, the tokenizer and functions (T3), the `evidence` fields (T4), named lists (T7).

Checks:

- `dotnet test tests/SlnfGen.Infrastructure.Tests --filter "FullyQualifiedName~DimensionEvaluationTests|FullyQualifiedName~FrameworkEvaluationTests|FullyQualifiedName~SliceDifferentialTests|FullyQualifiedName~ImportBudgetTests"`.
- All unit tests; the byte-identity tests (scenario 69); `dotnet build src/SlnfGen.slnx -warnaserror`; format; CPM.
- The regression guard on sdk, roslyn and aspnetcore (scenario 75): at most 1.20 times 0.2.0's allocation and at most 0.2.0's wall time plus 25 ms, median of five guard runs, one and four workers.
- A recount with the T0 method for the 513 aspnetcore projects and SkiaSharp, written into the design's "Budget" in the task's commit.

Done: the scenarios above green; the guard within the budget with the numbers in the commit message; the shadow-text decision stated; O1 and O12 equal the oracle on Linux.

## T2: Configuration, Platform and the SDK defaults (G2)

Status: done. 15423fc (dimensions), a2179e2, d3f5940, 11410a4, 8052357 (scenario 70 integration pins).

- `Configuration` and `Platform` dimensions with `Configurations` and `Platforms` (list relevance as in T1); `_DirectoryBuildPropsFile` and `_DirectoryBuildTargetsFile`; precedence of configured values.
- Check: unit tests for scenarios 15 to 19, 29 to 31, 81 (for `Configurations` and `Platforms`) and 86 (as written); integration test 70 for the five pins.
- Done: jellyfin and orleans shapes green in unit tests; scenario 30 measured with `allstarts.py`.

## T3: operating systems, the tokenizer and the functions (G3, G7)

Status: done. 6d48d84 (operating-system dimension and GEN010), f4eb14a (`operatingSystems`), 56fab30 (GEN010 message), b0b7f7e (functions, `net472` version), 2db5cd1 (`and (` and `or (`), 2dca32b (`IsTargetFrameworkCompatible`), 517ab1c, fb460ce, dda0355, f8a4e86, 0a37614, 7a51e5e, 7c94b61; merge 6d5d3fe brought in `feat/accuracy-solutions`.

- The operating-system dimension, `$(OS)`, the operating-system functions including the `OSPlatform` type-argument form, `operatingSystems` in the config and the schema, GEN010; the tokenizer fix for `and (` and `or (`; the target-framework functions, `IsTargetFrameworkCompatible` included in the detection of the target-framework dimension; the string and path functions.
- Check: unit tests for scenarios 21 to 27, 32 to 37, 83, 87 and 88; the table tests for 34, 35 and 87 with values produced by `dotnet msbuild` once and recorded; schema freshness test.
- Done: scenarios green; the regression guard within the budget; the SkiaSharp count on all three systems recorded.

## T4: evidence in the JSON output

Status: done. 68b85bf, 92b5d0a, 5f91787, b6d2208, 05d16e9, 3d046d4.

- The `evidence` array on the findings named in the design, its fields, caps and order; `details` unchanged.
- The collector's attribution rule (scenario 5) in the `benchmark-statistics` collector, as the extra rule that its spec reserves for this change (level 1 for GEN007); how it relates to the collector's levels is aligned with the lead before the code.
- Check: unit and CLI tests for scenarios 43 to 48; the script test for scenario 5.
- Done: the collector reports `unexplainedMisses` and `unexplainedExtras` on the corpus.

## T5: web site entries in solutions (G5)

Status: done. fde24ae.

- URL entries removed in `SolutionProjectList.From` (`src/SlnfGen.Infrastructure/Solutions/SolutionProjectList.cs:18-26`), GEN008, no DOC021, exit code unaffected; docs in `docs/troubleshooting.md`.
- Check: CLI tests for scenarios 49 to 52.
- Done: the O5 repository and Umbraco's `umbraco.sln` (read-only clone) exit 0 with GEN008.

## T6: wildcard imports (G6)

Status: done. d643f82, 34a9f3e, aa1591b, b1f7a4c.

- Expansion with the existing expander and cache, the order, the self and chain skip, the limits, the link count.
- Check: unit tests for scenarios 53 to 60; an oracle script test for the order (54) and the empty match (55).
- Done: scenarios green; the security adversary's checklist items for this task (below) answered in the commit message.

## T7: named item lists (G9, G10)

Status: done. 3abbb8f, 66d3376, 773d09c, bdb3d0a, f76f6f8, 8246e2f; the measurements are in `notes-t7.md` (8995c8b).

- `Remove` and `Update` of a named list kept by the parser (`DocumentParser.cs:184-197`) and applied; `ProjectReference Include="@(Name)"` for a list of any item type declared in any file of the slice, including a list declared in the project body and read by a target-time import (`ItemListNames.cs:57`, `ItemPass.cs:27-34`, `:161-201`); transforms stay Unknown.
- Check: unit tests for scenarios 39 to 42 and 89 to 91; scenario 94 with `allstarts.py` on the probe's extensions sandbox.
- Done: the O8, O9 and O13 repositories equal the oracle; the extensions numbers with `RepoRoot` set recorded.

## T8: SDKs from `msbuild-sdks` (G4, the approved option)

Status: done. af15730, 8423a2c, 4298522, ccc1874, fb6c186, 5fec983; the measurements are in `notes-t8.md`.

- GEN009 always; the opt-in `msbuildSdks` reader.
- Expected effect, stated before the code: with the option off (the default), dotnet/winforms' 11 pairs that depend on `NetCurrent`, `NetPrevious`, `NetMinimum` and `NetFrameworkMinimum` (Arcade's `tools/TargetFrameworkDefaults.props`, imported by its `sdk/Sdk.props:21`) stay missed, GEN009 names `Microsoft.DotNet.Arcade.Sdk` and the pinned version, and GEN007 names the four properties (scenario 92). With the opt-in reader on and the version in the package folder, they are expected to be found (scenario 93; a hypothesis until this task measures it).
- Check: unit tests for scenarios 61 to 64; two collector runs for scenarios 65, 92, 93 and 95.
- Done: numbers with the option on and off recorded.

## T9: oracle scope (G8)

Status: done. 1fe1d01.

- Every file entry of the solution evaluated; URL entries and folders skipped.
- Check: script test for scenario 67; dotnet/winforms all-starts extras recomputed; the baseline of `benchmark-statistics` T3 recomputed with the fixed oracle if it was taken before (the table states both).
- Done: `bash scripts/tests/run.sh` exits 0.

## T10: documentation and changelog

Status: done. The documentation and the `[Unreleased]` changelog describe the shipped behaviour; the commit is the last one of this branch.

- `docs/troubleshooting.md` (GEN008, GEN009, GEN010, new GEN006 reasons), `docs/configuration.md` (`operatingSystems`, `msbuildSdks`, when `Configuration` belongs in `properties`), `docs/architecture.md` (dimensions), `docs/performance.md` (scenarios 75 and 76), `README.md`, `skills/slnfgen/SKILL.md`, `CHANGELOG.md` (scenario 73).
- Check: documentation tests; `scripts/lint-workflows.sh` if workflows change.
- Done: docs describe the shipped behaviour only.

## T11: corpus re-run and the after numbers

- The collector on the corpus with the release build; the after table (scenario 6); scenarios 2, 3, 4, 14, 20, 30, 38, 65 and 92 to 95 checked; scenario 76 timed with the ReadyToRun build.
- Check: `collect-statistics.py --verify` (from `benchmark-statistics`) reproduces the table.
- Done: the after numbers in this spec, a revision that states which targets were met and which were not.

Status: done, with two targets not met. Result commit `9c587f0` (the 0.3.0 run in `docs/data/statistics.json`, the renders, the
ReadyToRun section of `docs/performance.md`); the collector fix it depends on is `cb9bfdc`. The numbers, the method and the
scenario verdicts are in `notes-t11.md`.

- Met on the samples: 4 (recall never decreases, set level), 14, 20, 30 (samples only), 76 (recorded), 95.
- Not met: 2 (3 unexplained misses, all in sdk) and 3 (11 unexplained extras: winforms 6, aspire 3, skiasharp 1, fsharp 1).
  Not met as written: 6 (`--verify` passes for 29 of 30 repositories; iot fails, see notes section 6). 75 is measured elsewhere and not met for the evidence-on aspnetcore build.
- Not measurable here: 92, 93, 94, and the option-on half of 65 (the corpus pins do not set the options, and the all-starts runs were not made).
- The 0.2.0 baseline's iot start is invalid from a cold NuGet cache; the before table uses the scratch re-run for iot (notes section 3).

## Envelope

- Writers. T1 needs a careful model (SlowSmart): it changes how every project is evaluated, its errors are silent misses or extras that only a corpus comparison finds, and it must keep the slicing, the memo, the shared caches (the chain-relevance key, design item 6) and the parallel run deterministic. T3 and T7 touch the condition grammar and the item pass; FastSimple is enough if T1's tests are in place, with the test skeptic reviewing them. T2, T4, T5, T6, T8, T9, T10 and T11: FastSimple.
- Review panel on the final SHA: the spec auditor (every scenario has a test that fails without the code); the test skeptic with mutation testing (scenario 79) on the tokenizer, the enumeration rule, the list relevance, the union, the named-list `Remove` and the evidence caps; the security adversary, because wildcard imports and the SDK option read more files and the evidence carries file names (checks: link handling, limits through wildcards, no reason or size for outside files, the package folder only from the config, output size caps).
- At most two fix rounds. Then a draft PR, CI green, the user's merge, and a release.
- Time: about twelve hours of agent time, most of it T1 and the corpus runs (an estimate, not a measurement). Spend: none beyond the model calls.

## Approved by the user (merge of PR #12)

1. The union over `Debug` and `Release` (and over `Platforms`) when `properties` does not fix them, with `Configuration` visible from the first statement.
2. The union over `windows`, `linux` and `osx` for operating-system conditions, GEN010 for the edges it adds, and the `operatingSystems` field.
3. The `evidence` fields, their caps and the attribution rule.
4. The exit-code change for web site entries (exit 0 and GEN008 instead of exit 4 and GEN003).
5. The SDK option: GEN009 always plus the opt-in package folder reader.
6. The new findings GEN008, GEN009, GEN010 and the release number.

Still for the lead (not decisions of the user): the shadow-text mechanism or its fallback (T1), and how the attribution rule fits the collector's levels (T4).
