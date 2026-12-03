# Proposal: close the measured accuracy gaps of the dependency closure

Revision: 2 (2026-12-03). Status: revision 1 approved (merge of PR #12); revision 2 records the results of T0 and R1 and awaits the lead's review. No approved decision changes.

Changes from revision 1:

- The reference evaluation is confirmed: a solution build sees `Configuration` from the first statement (T0, design O15).
- The dimension counts of T0 confirm the limit of 64 evaluations; the design counts evaluations exactly (a sum over the outer evaluations).
- R1 explains the misses that revision 1 left without a cause (dotnet/winforms and dotnet/extensions). There is no measured miss without a known cause left in the probed sets that were analysed.
- Point 1 gains the list relevance (`TargetFrameworks`, `Configurations`, `Platforms`), point 3 the `OSPlatform` type argument and `IsTargetFrameworkCompatible` for framework lists, point 4 the named list declared in the project body and read by an imported target.
- The silent-miss defect of named lists is described correctly: the parser drops a `Remove` of a named list.

## Why

slnfgen 0.2.0 follows imports and evaluates a subset of MSBuild statically. Two probes compared its closures with MSBuild's own evaluation (`scripts/msbuild_closure.py`) on 40 public repositories (probe A: 16 dotnet and microsoft repositories, 10 sampled start projects each; probe B: 24 community repositories, every project a start). Probe B found 67 missed and 35 extra closure members out of 12,406 (recall 99.46%). Probe A found 213 missed and 12 extra members out of 1,163 in its samples (recall 81.7%). A run of every project as a start on seven probe A repositories, made for this proposal, shows that the samples understate the gaps: dotnet/orleans misses 2,315 of 2,809 closure members, dotnet/aspire 1,370 of 3,559 and dotnet/wpf 976 of 1,080.

Almost every miss was named by a finding (GEN006 or GEN007, sometimes GEN001), but naming is not fixing, and three causes were silent or misattributed:

- A `Remove` on a named item list that an `Exclude` reads is dropped by the parser, so the list keeps the removed entry and a project is excluded without any finding (reproduced on a hand-made repository, design O9).
- `and (` and `or (` in a condition are read as a call to a function named `and` or `or`, so an ordinary condition becomes "not in the supported grammar" (design O4). This, not an operating-system function, is the cause of the 14 OrchardCore extras.
- The orleans misses are not caused by `OrleansBuildTimeCodeGen`, which GEN007 lists, but by two SDK properties (`_DirectoryBuildPropsFile`, `_DirectoryBuildTargetsFile`) that slnfgen does not define. Setting them removes all 2,315 misses (design O10).

The measured gaps, with their sources, are in the design (sections "Today" and "Observed"). Two research tasks after the approval settled the open causes (`notes-t0.md`, `notes-r1.md`): the 13 dotnet/winforms misses come from target-framework conditions (G1) and, for 11 of them, from the Arcade SDK's `NetCurrent` family (G4); the 120 dotnet/extensions misses with `RepoRoot` set all come from named item lists (G9), 69 of them through `ProjectReference Include="@(AnalyzerReference)"` in an imported target file whose items each library declares in its own project file.

## The contract

The goal of the user is a dependency tree that is correct. This change makes that a testable contract:

1. **No silent miss.** Every `ProjectReference` edge that the reference evaluation has is in slnfgen's graph, or a finding names the file, the line, and the property, function or construct that prevented it.
2. **No unexplained extra.** A project in a closure that the reference evaluation does not have comes only from a construct that a finding reports: an undecided condition whose items were kept, or an edge that depends on the operating system.
3. **The reference evaluation** is MSBuild's evaluation of each project as a solution build sees it: `Configuration` and `Platform` are global properties with each value of the project's `Configurations` (SDK default `Debug;Release`) and `Platforms` (SDK default `AnyCPU`), and a project with `TargetFrameworks` contributes its outer evaluation and one inner evaluation per target framework. The edges are the union over these evaluations. T0 confirmed with `dotnet msbuild` and `dotnet build` on a `.slnx` and a classic `.sln` that a solution build sees `Configuration` from the first statement; other platforms, custom configuration names and a `.slnf` were not checked. The oracle runs on Linux; an edge that only another operating system adds is checked by its finding, not by the oracle.
4. **Measured on the corpus** of the `benchmark-statistics` change (30 repositories, the collector, the recall metric and the "unexplained misses" metric). The collector gives the 0.2.0 baseline and the before and after numbers of this change. A miss or an extra is explained when a finding's evidence (design, "Evidence in the JSON output") names the defining file of the edge, or a property or construct read on the path to it.

## What changes

1. **Evaluation dimensions.** A project is evaluated once per value of a dimension when, and only when, a statement on its slice reads that dimension: `TargetFramework` (each entry of `TargetFrameworks`), `Configuration` (each entry of `Configurations`), `Platform` (each entry of `Platforms`), and the operating system (`windows`, `linux`, `osx`) for `$(OS)` and the operating-system functions. The closure is the union. The config's `properties` fix a dimension to one value. When a dimension is enumerated, the definitions of its list (`TargetFrameworks`, `Configurations`, `Platforms`) are kept on the slice, which 0.2.0 does not do. At most 64 evaluations per project, counted exactly; T0 found at most 27 on 3,492 projects where the list is known.
2. **SDK defaults.** The properties that the .NET SDK and MSBuild define before or around the Directory.Build files are given their SDK values at the same place in the evaluation order: `_DirectoryBuildPropsFile`, `_DirectoryBuildTargetsFile`, `Configurations`, `Platforms`, and `OS`.
3. **Conditions and functions.** The tokenizer reads `and (` and `or (` as an operator and a group. New functions: the operating-system functions (including the type-argument form `$([System.Runtime.InteropServices.OSPlatform]::Windows)`, which the parser rejects today), `GetTargetPlatformIdentifier`, `GetTargetFrameworkIdentifier`, `GetTargetFrameworkVersion`, `IsTargetFrameworkCompatible` for the monikers of the framework table (it also decides which entries a framework list has), `System.IO.Path::GetDirectoryName`, `System.String::Copy`, and the string functions `TrimEnd`, `TrimStart`, `Trim`, `ToLowerInvariant`, `ToUpperInvariant` and chained calls.
4. **Named item lists.** `Include="@(Name)"` on a `ProjectReference` is evaluated when `Name` is a plain list defined earlier, of any item type and in any file of the project's evaluation, including a list that the project body declares and an imported target file reads; and a `Remove` or `Update` of a named list is applied as such (the silent-miss defect).
5. **Evidence in the JSON output.** Each GEN006, GEN007 and new finding carries an `evidence` array with the file, the line, the property names, the function, the dimension and the affected edges, so that the collector can attribute every miss and extra. The `details` strings stay as they are.
6. **Web site entries.** A `.sln` entry whose path is an `http` or `https` URL is not a project file. It is skipped with an information finding (GEN008), and the exit code is not affected.
7. **Wildcard imports.** `<Import Project="...*.props"/>` and `**` patterns are expanded with the same bounds as wildcard items, and the matched files are imported in MSBuild's order.
8. **SDKs from `global.json` `msbuild-sdks` (Arcade).** Recommended: an opt-in config field that reads such an SDK from the NuGet package folder when its exact version is there, and in every case a warning (GEN009) that names the SDK, its version and the properties left undefined because it was not read.
9. **Operating-system edges.** One information finding (GEN010) lists the edges that only some operating systems add, so that the Linux oracle's extras are explained.
10. **The oracle.** `scripts/msbuild_closure.py` evaluates every MSBuild project file that the solution lists (today it drops `.ilproj` and `.msbuildproj`), and it gets a union mode for `Configuration` and `Platform` that matches point 3 of the contract.
11. **Docs and changelog.** `docs/troubleshooting.md` (GEN008 to GEN010, the new behaviour of GEN006 and GEN007), `docs/configuration.md`, `docs/architecture.md`, `docs/performance.md`, the skill, and the changelog, which starts with "closures can grow again".

## Targets

Each target is checked on the corpus with the collector, before (0.2.0) and after (this change), with the union oracle of point 3:

- **Unexplained misses: 0** on every corpus repository. Before this change, in the probed sets that were analysed (dotnet/winforms 13 and dotnet/extensions 120 with `RepoRoot` set), no miss is left without a known cause after R1; each is still a miss in 0.2.0, and the corpus count of unexplained misses comes from the baseline run. dotnet/extensions without `RepoRoot` (92 misses outside the `AotCompatibility.TestApp` start) was not analysed.
- **Unexplained extras: 0** on every corpus repository. Extras are allowed only when a GEN006 or GEN010 evidence entry names them.
- **Recall never decreases** on any repository and any start project, compared with 0.2.0.
- **Fixed misses**, per repository, with every project as a start (numbers from probe B and from the all-starts runs of this proposal; the after value is a target): jellyfin 40 to 0; Dapper 2 to 0; SkiaSharp 25 to 0; orleans 2,315 to 0; dotnet/reactive 2 to 0 (probe A sample); dotnet/winforms 13 to 11 with the SDK option off (the 11 explained by GEN009 and GEN007) and to 0 with it on (a hypothesis until T8 measures it). The extensions start `AotCompatibility.TestApp` (51 misses in the sample) reaches 0 only with the SDK option of point 8 enabled, or with `RepoRoot` in `properties`; without either, every remaining miss is explained by GEN009 or GEN007. dotnet/extensions with `RepoRoot` in `properties`: 120 to 0 after point 4 (a hypothesis until T7 measures it).
- **Corpus recall**: the 0.2.0 value and the after value are recorded by the collector for the whole corpus and per repository. The probe B repositories reach 100% recall with the union oracle. The numbers for the other corpus repositories are recorded by the `benchmark-statistics` T3 run (the 0.2.0 baseline) and written into the spec, so the after numbers are compared with a fixed baseline.
- **Cost**: at most +20% allocated bytes and at most +25 ms in-process wall time over 0.2.0 on the sdk, roslyn and aspnetcore fixtures (the regression guard's method), and the end-to-end time of the ReadyToRun release build measured and recorded for the same three fixtures.

## What stays out of reach, and how it is reported

- **Restore-generated files** (`obj/*.nuget.g.props`, `project.assets.json`, files that a build writes): not read. A missing import is GEN006 with its path.
- **Environment variables:** not read, so the output does not depend on the machine. A property that only the environment defines is GEN007, with its sites in the evidence.
- **SDKs from NuGet that are not in the package folder, or not read because the option is off:** GEN009 names the SDK and the version; GEN007 names the properties left undefined. Example: in dotnet/arcade, 14 missed members come from an import of `$(RepositoryEngineeringDir)...InTree.targets`; the file is in the repository, but `RepositoryEngineeringDir` is defined by the Arcade SDK, so the path is wrong and the import is GEN006.
- **MSBuild tasks and targets:** a `ProjectReference` created inside a `<Target>` is not followed (unchanged from 0.2.0).
- **The processor architecture** (`RuntimeInformation::OSArchitecture`): not a dimension; it stays GEN006 and keeps its items.
- **Windows truth:** the oracle runs on Linux. Edges that only Windows or macOS adds are reported by GEN010 and are counted as explained extras, not as verified edges.
- **C++ projects** (`.vcxproj`) that need the Visual C++ targets: their properties stay undefined (GEN007), as in dotnet/wpf.

## Decisions (approved by the merge of PR #12)

- **Union over `Debug` and `Release`** (each value of `Configurations`), and over `Platforms`, applied as global properties, as a solution build does. A config value for `Configuration` or `Platform` fixes it. (Recommended: accept. A solution filter serves the IDE, which switches between configurations.)
- **Union over operating systems** for `$(OS)` and the operating-system functions, with a new optional config field `operatingSystems` (default `["windows", "linux", "osx"]`) to narrow it. (Recommended: accept the union; the field is optional and can be dropped.)
- **The `evidence` field** in the JSON findings, with the exact shape in the design. (Recommended: accept; it is additive, `details` does not change.)
- **Exit code for web site entries:** `generate` exits 0 instead of 4, and `doctor` does not report DOC021 for them. (Recommended: accept.)
- **The Arcade option:** opt-in reading of `msbuild-sdks` from the NuGet package folder, off by default, and GEN009 always. (Recommended: accept as described; the alternative is default on.)
- **New finding ids** GEN008 (information), GEN009 (warning), GEN010 (information).
- **Closures grow again**, so committed `.slnf` files change and `generate --check` fails until they are regenerated. The release is 0.3.0. (Recommended: accept, the tool is pre-1.0.)

## Non-goals

- No exact mode that runs MSBuild in the product. It is analysed in the design and deferred to its own change.
- No architecture dimension, no per-project `properties` in the config, no reading of `project.assets.json` or of binary logs.
- No change to the `.slnf` format, to `details`, or to the exit codes other than the web site entries.
- No collector code: the collector belongs to the `benchmark-statistics` change. This change defines the evidence that the collector reads and the attribution rule (spec, "Measurement").

## Evidence (read-only, in the scratch folder, not committed)

- `corpus/probe-A/PROBE.md`, `corpus/probe-B/PROBE.md`, their `probe.json`, `summary.json`, `results/` and `logs/`.
- `scratch/accuracy-probe/`: the hand-made repositories g1, g2, g3, g3b, g5, g6, g6order, g9 and g11 with the 0.2.0 output and the oracle output (design, "Observed"), and `allstarts.py`, which runs the released binary with one filter per project and compares every closure with a probe's `oracle-full.json`.

## Approval envelope

- Research: done (code paths, probe data, hand-made reproductions, all-starts runs), and after the approval T0 (`notes-t0.md`) and R1 (`notes-r1.md`). R1 replaced revision 1's split of the 120 extensions misses (47, 71 and 2, by target folder) with the split by cause: 51 pairs from the `AotCompatibility.TestApp` start, 67 generator pairs and 2 analyzer pairs.
- Build: one writer per branch, `feat/accuracy-gaps`. Writers are `FastSimple`, except T1 (the dimension engine), which needs `SlowSmart`: it changes the evaluator's core loop, the memo and the slicing guarantee that the edges equal those of evaluating every statement, and the import-following change needed five spec revisions and missed its first cost estimate on this same code.
- Review: spec auditor, test skeptic with mutation testing of the dimension engine, the tokenizer and the item-list code, and a security adversary, because wildcard imports and the SDK option read more files outside the repository and the evidence carries file names.
- Time: about twelve hours of agent time, most of it T1 and the corpus runs (an estimate, not a measurement). Spend: none beyond the model calls. At most two fix rounds.
