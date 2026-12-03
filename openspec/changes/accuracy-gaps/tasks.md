# Tasks: close the measured accuracy gaps of the dependency closure

Revision 1 (2026-12-03), awaiting approval.

Rules for every task: write the failing test first and see it fail for the reason the scenario names. The targeted check passes. `dotnet build src/SlnfGen.slnx -warnaserror` exits 0 with 0 warnings; `dotnet format src/SlnfGen.slnx --verify-no-changes` and `scripts/check-cpm.sh` exit 0. Commit per task, author Endrelur. One writer per branch, `feat/accuracy-gaps`. Read first: AGENTS.md, this change's design (the labels F, M, H, U say what is known), and `openspec/changes/import-following/`.

Unit checks below use `dotnet test tests/SlnfGen.Infrastructure.Tests -- --filter-not-trait "Category=Integration" --ignore-exit-code 8` (or the Application or Cli test project); integration checks use `dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8` with the fixtures fetched by `scripts/fetch-fixtures.sh`; script checks use `bash scripts/tests/run.sh`.

## T0: baseline and the oracle's union mode

- Oracle: `--union NAME=V1,V2` (scenario 66), with the defining combination per edge. Check that a solution build sees `Configuration` from the first statement (design, "The reference evaluation") by comparing `dotnet build` of a hand-made `.sln` with the oracle on the O2 repository.
- Count, with a diagnostic build of the current evaluator, how many projects of sdk, roslyn, aspnetcore and the corpus read a dimension input on their slice, and how many combinations each would need (design, "Budget" and "Cost model", U).
- Run the corpus collector of `benchmark-statistics` with 0.2.0 and the oracle in union mode; record the baseline table (scenario 6). Until that change defines 30 repositories, use the 40 probe repositories with `allstarts.py`.
- Check: `bash scripts/tests/run.sh`; the table and the counts in this spec's next revision.
- Done: baseline recorded; the 64-combination limit confirmed or revised; no product code changed.

## R1: research the misses without a known cause

- dotnet/winforms: 13 missed pairs to six `System.Private.Windows.*` and `System.Windows.Forms.*` projects (all starts, with and without `RepoRoot`).
- dotnet/extensions: with `RepoRoot` set, 120 missed pairs remain: 47 are the `AotCompatibility.TestApp` list (G9, settled), 71 go to the generator projects that `eng/MSBuild/Generators.props` adds, and 2 to `Microsoft.Analyzers.Extra` and `Microsoft.Analyzers.Local`. The plain shape of `Generators.props` works on a hand-made repository (design, open points), so the cause is elsewhere (H: a target-framework-dependent property or the Arcade SDK).
- Method: the oracle's defining file per edge, then the slnfgen JSON for the same project; no code.
- Check: a note in this change folder with file and line for each cause.
- Done: each cause is mapped to a task of this change, or a new gap is written into the design as a proposal for the lead.

## T1: dimension engine and target frameworks (G1)

- The enumeration rule (relevant names and the pseudo-names for function calls), the combination loop, the union of references per project, findings once with `under`, the 64-combination limit; `TargetFramework` as a global property, the outer evaluation, `TargetFrameworks` per outer evaluation.
- Check: unit tests for scenarios 7 to 13, 27, 28 and 69; the regression guard (scenario 75) on the three fixtures; `PassCount` counters (77).
- Done: scenarios green; allocation and wall time within the budget, numbers recorded in the task's commit message.

## T2: Configuration, Platform and the SDK defaults (G2)

- `Configuration` and `Platform` dimensions with `Configurations` and `Platforms`; `_DirectoryBuildPropsFile` and `_DirectoryBuildTargetsFile`; precedence of configured values.
- Check: unit tests for scenarios 15 to 19 and 29 to 31; integration test 70 for the five pins.
- Done: jellyfin and orleans shapes green in unit tests; scenario 30 measured with `allstarts.py`.

## T3: operating systems, the tokenizer and the functions (G3, G7)

- The operating-system dimension, `$(OS)`, the operating-system functions, `operatingSystems` in the config and the schema, GEN010; the tokenizer fix for `and (` and `or (`; the target-framework functions; the string and path functions.
- Check: unit tests for scenarios 21 to 26 and 32 to 37; the table tests for 34 and 35 with values produced by `dotnet msbuild` once and recorded; schema freshness test.
- Done: scenarios green; the regression guard within the budget.

## T4: evidence in the JSON output

- The `evidence` array on the findings named in the design, its fields, caps and order; `details` unchanged.
- The collector's attribution rule (scenario 5) in the `benchmark-statistics` collector (coordinate with that branch; if it is not merged, a script in `scripts/` with its own test).
- Check: unit and CLI tests for scenarios 43 to 48; the script test for scenario 5.
- Done: the collector reports `unexplainedMisses` and `unexplainedExtras` on the probe repositories.

## T5: web site entries in solutions (G5)

- URL entries removed in `SolutionProjectList.From`, GEN008, no DOC021, exit code unaffected; docs in `docs/troubleshooting.md`.
- Check: CLI tests for scenarios 49 to 52.
- Done: the O5 repository and Umbraco's `umbraco.sln` (read-only clone) exit 0 with GEN008.

## T6: wildcard imports (G6)

- Expansion with the existing expander and cache, the order, the self and chain skip, the limits, the link count.
- Check: unit tests for scenarios 53 to 60; an oracle script test for the order (54) and the empty match (55).
- Done: scenarios green; the security adversary's checklist items for this task (below) answered in the commit message.

## T7: named item lists (G9, G10)

- `Remove` on a named list; `ProjectReference Include="@(Name)"`; transforms stay Unknown.
- Check: unit tests for scenarios 39 to 42.
- Done: the O8 and O9 repositories equal the oracle; `AotCompatibility.TestApp` measured with `RepoRoot` set.

## T8: SDKs from `msbuild-sdks` (G4, the option the lead approves)

- Recommended: GEN009 always; the opt-in `msbuildSdks` reader. If the lead chooses another option, this task follows the revised design.
- Check: unit tests for scenarios 61 to 64; two collector runs for scenario 65.
- Done: numbers with the option on and off recorded.

## T9: oracle scope (G8)

- Every file entry of the solution evaluated; URL entries and folders skipped.
- Check: script test for scenario 67; dotnet/winforms all-starts extras recomputed; T0's baseline recomputed with the fixed oracle (the baseline table states both).
- Done: `bash scripts/tests/run.sh` exits 0.

## T10: documentation and changelog

- `docs/troubleshooting.md` (GEN008, GEN009, GEN010, new GEN006 reasons), `docs/configuration.md` (`operatingSystems`, `msbuildSdks`, when `Configuration` belongs in `properties`), `docs/architecture.md` (dimensions), `docs/performance.md` (scenarios 75 and 76), `README.md`, `skills/slnfgen/SKILL.md`, `CHANGELOG.md` (scenario 73).
- Check: documentation tests; `scripts/lint-workflows.sh` if workflows change.
- Done: docs describe the shipped behaviour only.

## T11: corpus re-run and the after numbers

- The collector on the corpus with the release build; the after table (scenario 6); scenarios 2, 3, 4, 14, 20, 38 and 65 checked; scenario 76 timed with the ReadyToRun build.
- Check: `collect-statistics.py --verify` (from `benchmark-statistics`) reproduces the table.
- Done: the after numbers in this spec, a revision that states which targets were met and which were not.

## Envelope

- Writers. T1 needs a careful model (SlowSmart): it changes how every project is evaluated, its errors are silent misses or extras that only a corpus comparison finds, and it must keep the slicing, the memo and the parallel run deterministic. T3 and T7 touch the condition grammar and the item pass; FastSimple is enough if T1's tests are in place, with the test skeptic reviewing them. T0, R1, T2, T4, T5, T6, T8, T9, T10 and T11: FastSimple.
- Review panel on the final SHA: the spec auditor (every scenario has a test that fails without the code); the test skeptic with mutation testing (scenario 79) on the tokenizer, the enumeration rule, the union, the named-list `Remove` and the evidence caps; the security adversary, because wildcard imports and the SDK option read more files and the evidence carries file names (checks: link handling, limits through wildcards, no reason or size for outside files, the package folder only from the config, output size caps).
- At most two fix rounds. Then a draft PR, CI green, the user's merge, and a release.
- Time: about twelve hours of agent time, most of it T1 and the corpus runs (an estimate, not a measurement; T0 gives the numbers to revise it). Spend: none beyond the model calls.

## Needs approval by the user

1. The union over `Debug` and `Release` (and over `Platforms`) when `properties` does not fix them, with `Configuration` visible from the first statement.
2. The union over `windows`, `linux` and `osx` for operating-system conditions, GEN010 for the edges it adds, and the `operatingSystems` field.
3. The `evidence` fields, their caps and the attribution rule.
4. The exit-code change for web site entries (exit 0 and GEN008 instead of exit 4 and GEN003).
5. The SDK option: GEN009 always plus the opt-in package folder reader, or another option from the design.
6. The new findings GEN008, GEN009, GEN010 and the release number.
