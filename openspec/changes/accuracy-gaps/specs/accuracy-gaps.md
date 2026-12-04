# Spec: close the measured accuracy gaps of the dependency closure

Revision 2 (2026-12-03). Revision 1 was approved by the merge of PR #12. This revision adds scenarios 81 to 95 from T0 and R1, corrects task references, and changes no approved decision. Every scenario ends with the check that proves it. "Unit" means a test in `tests/SlnfGen.Infrastructure.Tests` or `tests/SlnfGen.Application.Tests` on a hand-made repository in a temporary folder; "CLI" means a test in `tests/SlnfGen.Cli.Tests` that runs `generate --format json`; "Integration" means the `Integration` category on the pinned fixtures; "Oracle" means `scripts/msbuild_closure.py` on the same hand-made repository, run by the script tests in `scripts/tests/`. Where a scenario names a 0.2.0 output, it was observed with the released binary (design, "Observed").

Changes from revision 1:

- Scenario 1: the oracle's union mode exists (a7e9234), and scenario 66 is implemented by its script tests.
- Scenario 6: the 0.2.0 baseline comes from the `benchmark-statistics` T3 run; the after numbers from T11.
- Scenarios 14, 20, 30 and 38 named "the collector run of T9" and scenario 65 named "T7"; the tasks are T11 (corpus re-run) and T8 (SDK option). Corrected.
- Scenario 27: the count is the exact number of evaluations (design, "Budget"), so the example is 81 evaluations, not 72 combinations.
- New: 81 to 86 (dimension engine: list relevance, framework entries with an undefined property, the exact budget, cache keys, the all-names equivalence), 87 and 88 (`OSPlatform` type argument, `IsTargetFrameworkCompatible` in a framework list), 89 to 91 (a named list declared in the project body and read by an imported target), 92 to 95 (corpus checks from R1).

## Contract and measurement

1. Reference evaluation. For each project, the reference edges are the union of the `ProjectReference` items of MSBuild's evaluations with `Configuration` and `Platform` as global properties over the values of `Configurations` and `Platforms`, each with the outer evaluation and one inner evaluation per entry of `TargetFrameworks`. Check: the oracle's union mode (scenario 66, `scripts/msbuild_closure.py --union`, committed in a7e9234) on the hand-made repositories of scenarios 7, 15 and 16 gives the closures written in those scenarios.
2. No silent miss. For every pair (start, project) that the reference closure has and slnfgen's does not, the attribution rule (scenario 5) finds a finding. Check: the collector on the corpus reports `unexplainedMisses` 0 for every repository; a unit test per gap asserts that the miss it leaves (for example an Arcade property with the SDK option off) has its finding.
3. No unexplained extra. For every pair that slnfgen's closure has and the reference closure does not, the attribution rule finds a GEN006 or GEN010 evidence element whose `edges` contain an edge on the path. Check: the collector reports `unexplainedExtras` 0 for every repository.
4. Recall never decreases. For every corpus repository and every start project, the after closure contains every project of the 0.2.0 closure that the reference closure contains. Check: the collector's comparison of the two runs, per start, lists no lost project.
5. Attribution rule. A missed pair is explained when an edge on a reference path from the start to the project, whose source project is in slnfgen's closure, has (a) a defining file equal to the `file` of an evidence element, or (b) its source in the `projects`, or its defining file in the `sites`, of an `undefinedProperty` element, or (c) a source with an `unreadableProject` element. An extra pair is explained when one of its edges is in the `edges` of an element of kind `undecidedCondition`, `unsupportedFunction`, `unsupportedConstruct` or `operatingSystemEdge`. Check: a script test of the collector's attribution with a fixture report and a fixture oracle output, one case per branch, and one case that stays unexplained.
6. Baseline and after numbers. The `benchmark-statistics` T3 run records, per corpus repository, the 0.2.0 starts, reference members, missed, extra and unexplained misses; this change adds unexplained extras with its evidence (T4). T11 records the same numbers for this change. Check: both tables are in this spec (a revision after the baseline run and after T11) and in `docs/benchmarks.md`, and `collect-statistics.py --verify` reproduces them.

## Target framework (G1)

7. A project with `TargetFrameworks` `net8.0;net472;net8.0-android` and references under `'$(TargetFramework)' == 'net472'` (B), `$(TargetFramework.Contains('-android'))` (C) and `'$(TargetFrameworkIdentifier)' == '.NETCoreApp'` (D) has the closure `A, B, C, D`, and no GEN007 for `TargetFramework`. 0.2.0: `A, D` with GEN007 `TargetFramework`. Check: unit test on the O1 repository; the oracle gives `A, B, C, D`.
8. The outer evaluation (no `TargetFramework`) contributes its edges too: a reference under `'$(TargetFramework)' == ''` is an edge. Check: unit test; the oracle agrees.
9. A project with a single `TargetFramework`, or with `TargetFrameworks` whose slice reads no framework name, is evaluated once. Check: unit test asserting `EvaluationRun.PassCount` equals the 0.2.0 count for such a project.
10. A `TargetFrameworks` value that is Unknown keeps the 0.2.0 behaviour for the framework names (identifier and version Unknown, GEN006) and names the property that made it Unknown in the evidence. Check: unit test.
11. A configured `TargetFramework` in `properties` fixes the dimension: one evaluation with that value. Check: unit test; output equals 0.2.0 with the same config.
12. A `Remove` under one framework removes the edge only in that framework's evaluation; the union keeps the edge if another evaluation has it. Check: unit test; the oracle agrees.
13. `$(TargetFramework)` read in Directory.Build.props sees the inner value (a global property), and a project's own `<TargetFramework>` definition does not override it in an inner evaluation. Check: unit test; the oracle agrees.
14. Corpus: SkiaSharp (25 missed in probe B), Dapper (2) and dotnet/reactive (2) have no missed pair. Check: the collector run of T11.

## Configuration and Platform (G2)

15. On the O2 repository, the closure of `A` is `A, Analyzers, PropsSeen, RelOnly`: the union of `Debug` (`A, Analyzers, PropsSeen`) and `Release` (`A, RelOnly`), with `Configuration` visible in Directory.Build.props. 0.2.0: `A` with GEN007 `Configuration` and `SeenInProps`. Check: unit test; the oracle in union mode gives the same, and the oracle with each single value gives the two parts.
16. A project that defines `Configurations` as `Debug;Release;Checked` is evaluated with the three values when its slice reads `Configuration`. Check: unit test.
17. A configured `Configuration` (or `Platform`) fixes the dimension. With `"Configuration": "Debug"` the O2 closure is `A, Analyzers, PropsSeen`, as in 0.2.0. Check: unit test.
18. `Platform` is enumerated over `Platforms` (default `AnyCPU`) only when the slice reads it. Check: unit test with `Platforms` `x64;ARM64` and a reference under `'$(Platform)' == 'ARM64'`; the oracle in union mode agrees.
19. `Configuration` and `Platform` are never reported by GEN007 when they are enumerated. Check: unit test.
20. Corpus: jellyfin (40 missed in probe B) has no missed pair and no extra. Check: the collector run of T11.

## Operating system (G3)

21. On the O3 repository the closure contains `Win` and `Unix`, and GEN010 (information) gives one finding per edge: `A -> Win` with `windows` and `A -> Unix` with `linux, osx` in its evidence; no GEN006 is reported for the `IsOSPlatform` conditions. Check: unit test; the oracle on Linux gives `Unix` only, and the extra `Win` is explained by GEN010.
22. `$(OS)` is `Windows_NT` for `windows` and `Unix` for `linux` and `osx`. Check: unit test; the oracle on Linux prints `Unix` for `-getProperty:OS`.
23. `IsOSUnixLike`, `RuntimeInformation::IsOSPlatform(OSPlatform::X)` and `OperatingSystem::IsWindows()`, `IsLinux()`, `IsMacOS()` are decided per value; an unknown platform name is false on all three. Check: unit tests, one per function.
24. `"operatingSystems": ["linux"]` evaluates one value; the closure of O3 is then `A, Paren, Unix`, equal to the oracle, and GEN010 is not reported. Check: unit test; config loader test for the field, its schema entry and a wrong value (exit 2 with the JSON path).
25. A framework list that depends on the operating system (SkiaSharp's shape) is read per operating system, and the frameworks of every system are evaluated. Check: unit test with `TargetFrameworks` set under `$([MSBuild]::IsOSPlatform('Windows'))`.
26. `RuntimeInformation::OSArchitecture` stays Unknown, keeps its items and reports GEN006 with kind `unsupportedFunction`. Check: unit test.

## Budget of evaluations

27. A project that needs more than 64 evaluations, counted in the exact form (design, "Budget"), is evaluated for the first 64 in the fixed order (operating system, configuration, platform, then the outer evaluation and the frameworks, each in its listed order), and one GEN006 with kind `dimensionLimit` names the project and the dimensions. Check: unit test with 3 systems, 3 configurations, 1 platform and 8 frameworks: 3 x 3 x (1 + 8) = 81 evaluations; exactly 64 are run (counter of scenario 77).
28. The import limits apply to each evaluation: a project with two configurations and a chain at the 1,000-element budget reports the budget once, not twice. Check: unit test.

## SDK defaults

29. A Directory.Build.props that imports its parent through `$([System.IO.Path]::Combine('..', '$(_DirectoryBuildPropsFile)'))` reaches it; likewise for `_DirectoryBuildTargetsFile`. Check: unit test with the orleans shape (`test/Directory.Build.props:2-6`).
30. Orleans with every project as a start has 0 missed and 0 extra pairs (0.2.0: 2,315 missed of 2,809; with the two names set in `properties`, 0 and 0, design O10). Check: the collector run of T11; until orleans is in the corpus, `allstarts.py` against probe A's `oracle-full.json`.
31. A file that defines one of these names itself keeps its value. Check: unit test.

## Conditions and functions (G3, G7)

32. `'a' == 'b' or ('x' == 'x')` is true, `'a' == 'b' or('x' == 'y')` is false, and `x and (y)` parses as a conjunction. 0.2.0: both Unknown, GEN006 "not in the supported grammar". Check: tokenizer and parser unit tests; on the O4 repository the closure is `A, Paren`, equal to the oracle.
33. A name followed by `(` that is not `and` or `or` is still a call. Check: unit test with `Exists (...)`.
34. `GetTargetPlatformIdentifier('net8.0-ios17.0')` is `ios`, of `net8.0` is empty; `GetTargetFrameworkIdentifier` and `GetTargetFrameworkVersion` follow the framework table; a moniker outside the table is Unknown. Check: table-driven unit tests, compared once with `dotnet msbuild -getProperty` (values recorded in the test).
35. `IsTargetFrameworkCompatible` gives MSBuild's answer for every pair of a fixed list of 12 monikers in the table, and Unknown outside it. Check: a table test whose expected values were produced by `dotnet msbuild` and are recorded in the test file.
36. `System.IO.Path::GetDirectoryName`, `System.String::Copy`, `TrimEnd`, `TrimStart`, `Trim`, `ToLowerInvariant`, `ToUpperInvariant`, `ToLower`, `ToUpper` and chained calls give MSBuild's value. Check: unit tests; on semantic-kernel the 103 GEN006 constructs about `GetDirectoryName` are gone (collector run).
37. A function that stays unsupported is reported with its name in the evidence `function`. Check: unit test.
38. Corpus: OrchardCore has no extra (14 in probe B), and the 18 "not in the supported grammar" constructs of the probe logs are gone. Check: the collector run of T11.

## Named item lists (G9, G10)

39. `Skip Include="L1;L2"`, `Skip Remove="L2"`, `ProjectReference Include="../libs/**/*.csproj" Exclude="@(Skip)"` gives `A, L2, L3`. 0.2.0: `A, L3` with no finding (a silent miss). Check: unit test on the O9 repository; the oracle agrees.
40. `Libs Include="../libs/**/*.csproj"`, `Libs Remove="../libs/L2/L2.csproj"`, `ProjectReference Include="@(Libs)"` gives `A, L1, L3`. 0.2.0: `A` with GEN006 "item lists are not evaluated". Check: unit test on the O8 repository; the oracle agrees.
41. A transform `@(Libs->'%(FileName)')` or metadata `%(...)` in a `ProjectReference` `Include` stays GEN006 with kind `unsupportedConstruct`. Check: unit test.
42. An `Update` of a named list changes nothing. Check: unit test.

## Evidence (JSON)

43. Every GEN002 (wildcard), GEN003, GEN006, GEN007, GEN008, GEN009 and GEN010 finding has an `evidence` array with the fields of the design; `details` is byte-identical to 0.2.0 for the same finding. Check: CLI test comparing `details` with a 0.2.0 golden file; a JSON shape test.
44. A GEN007 evidence element lists every site on the slice that reads the property, up to 50, with `truncated` when there are more. Check: unit test with 51 sites.
45. `projects` holds at most 20, `edges` at most 50, a finding at most 200 elements, and the counts are exact. Check: unit tests at each cap and one above.
46. The evidence is sorted (file, line, kind) and identical with `--parallel` and without it. Check: CLI test running both and comparing bytes.
47. An evidence element about a file outside the solution folder has its path and no reason text, size or type, also when reached through a symbolic link. Check: unit test, skipped where links cannot be made.
48. The text output does not show the evidence, with or without `--verbose`. Check: CLI test of the text renderer against a 0.2.0 golden output.

## Web site entries (G5)

49. A `.sln` with a project and the entry `http://localhost:3961`: `generate` exits 0, writes the filter with the project, and reports one GEN008 (information) naming the entry and the URL. 0.2.0: exit 4 with GEN003 "Project 'http:/localhost:3961' could not be read". Check: CLI test on the O5 repository.
50. `doctor` on the same solution reports GEN008 and no DOC021 or GEN003, and exits 0. 0.2.0: exit 3. Check: CLI test.
51. An `https://` entry behaves the same. A relative path that contains `:` in a folder name is not a URL. Check: unit tests.
52. A filter pattern never matches a web site entry. Check: unit test with a pattern equal to the entry's name.

## Wildcard imports (G6)

53. On the O6 repository the closure of `A` is `A, Extra`. 0.2.0: `A` with GEN006 "wildcards in an import are not expanded in this version". Check: unit test; the oracle agrees.
54. Matched files are imported in case-insensitive ordinal order of their full path, so `Zeta.props` is read after `alpha.props`. Check: unit test on the O7 shape; an oracle script test asserts the same order.
55. A pattern that matches nothing imports nothing and reports nothing. Check: unit test; the oracle evaluates the same project without error.
56. A pattern that matches the importing file or a file on its chain skips it. Check: unit test with `*.props` in the folder of the importing file; no cycle finding for the skipped self-match.
57. More than 50,000 matches: nothing is imported and GEN006 with kind `wildcardLimit` names the pattern. More than 64 segments from the first wildcard: not expanded, GEN006 "too complex". Check: unit tests (the 50,000 case with a test seam for the cap, as the item tests do).
58. Each matched file counts toward 64 imports per project, depth 16, the 10 MB file limit and the 1,000 Import elements per project walk, with the existing findings. Check: unit tests at each limit through a wildcard import.
59. A matched name that is a symbolic link is not read, and one GEN006 says how many links were skipped. Check: unit test, skipped where links cannot be made.
60. A pattern is expanded once per run however many projects share the chain. Check: unit test counting walks.

## SDKs from `msbuild-sdks` (G4)

61. With the option off (default), an `Sdk` import of an SDK pinned in `global.json` `msbuild-sdks` reports one GEN009 per SDK and version, naming the GEN007 properties whose sites follow that import, and reads nothing outside the repository. Check: unit test with a fake package folder that must not be opened (a test file system probe).
62. With `"msbuildSdks": { "read": true, "packageFolder": "<folder>" }` and the exact version present, the SDK's `sdk/Sdk.props` and `sdk/Sdk.targets` are followed like imports; a property it defines is not in GEN007. Check: unit test with a small fake SDK package.
63. With the option on and the version absent, GEN009 says that the version was not found in the folder; nothing else changes. Check: unit test.
64. The config field is validated like other fields (wrong type: exit 2 with the JSON path) and is in the schema. Check: loader test, schema freshness test.
65. Corpus: with the option on, the Arcade-caused misses of dotnet/aspire, dotnet/extensions and dotnet/arcade are measured and recorded; with it off, each is explained by GEN009 or GEN007. Check: two collector runs in T8.

## Oracle (G8)

66. `--union Configuration=Debug,Release` (and `Platform`) evaluates each combination and unions the edges; each edge records the combination that added it. Check: script test on the O2 repository: union `A, Analyzers, PropsSeen, RelOnly`.
67. The oracle evaluates every solution entry that is a file in the repository, whatever its extension (`.ilproj`, `.msbuildproj`), and skips URL entries and solution folders. Check: script test with a `.msbuildproj` and an `.ilproj` stub; on dotnet/winforms the 71 extras of the all-starts run (design G8) are gone.
68. The existing oracle tests stay green. Check: `bash scripts/tests/run.sh`.

## Regression and compatibility

69. Byte-identity where nothing changed: on a repository whose projects read no dimension input, no new function, no named list in an `Include`, no wildcard import and no web site entry, the `.slnf` files are byte-identical to 0.2.0's and the JSON report differs only by `evidence` keys. Check: the existing byte-identity tests, extended to compare 0.2.0 golden outputs with `evidence` removed.
70. The five pinned repositories (sdk, roslyn, aspnetcore, garnet, iot), one filter per project with dependencies: no filter loses a project that 0.2.0 had and the reference closure has; every project that a filter gains is in the reference closure, or is explained by a GEN006 evidence element, or by a GEN010 edge: the edge's project is in the filter's closure, and the gained project is the edge's target or is in the target's closure. Check: Integration test that runs both versions' outputs (0.2.0 golden files committed per fixture) and the oracle in union mode.
71. The accuracy tests of `docs/data/accuracy-samples.json` (import-following scenario 27) stay green: garnet 100% (55 of 55 measured), iot 100% (316 of 316), aspnetcore at least 90% of its affected samples (80 of 87 measured), and no extra outside the allow list. The measured numbers may only rise; the new numbers are recorded. Check: the existing Integration tests, which print the numbers.
72. A shrink is allowed only for an item that 0.2.0 kept under an undecided condition that is now decided false (scenario 32), and the changelog says so. Check: the comparison of scenario 70 lists every lost project with the 0.2.0 GEN006 that kept it.
73. The changelog for this release starts with: closures can grow again (frameworks, configurations, operating systems, SDK defaults, named lists, wildcard imports); a few extras that 0.2.0 kept under undecidable conditions are gone; run `slnfgen generate` and commit the result; `--check` fails until you do. Check: documentation test on `CHANGELOG.md`.
74. `followImports: false` keeps the 0.1.x graph and GEN005; no dimension is enumerated. Check: the existing tests for the switch.

## Performance

75. Allocation on sdk, roslyn and aspnetcore is at most 1.20 times 0.2.0's, and in-process wall time at most 0.2.0's plus 25 ms, by the regression guard's method (median of five guard runs, one worker and four workers). Check: the regression guard with the 0.2.0 baselines; the numbers are recorded in this spec and in `docs/performance.md`.
76. End to end, the ReadyToRun release build (`scripts/publish-release.sh`) is timed with `scripts/time-cli.py` (`PERF_RUNS=5`, variant `all`) on the three fixtures, against 0.2.0 built the same way, and recorded, not asserted. Check: the table in `docs/performance.md`.
77. The number of evaluations per run is counted (`EvaluationRun.PassCount` and a new per-dimension counter) and pinned for the three fixtures. Check: unit test on the counters; Integration test printing them.

## Tests (red first)

78. Each scenario above has its failing test before its code, run and seen failing for the reason the scenario names. Check: the review panel's test skeptic runs the tests on the commit before the fix commit for a sample of ten scenarios.
79. Mutation testing (Stryker.NET or a manual mutation list) on the tokenizer change, the dimension enumeration rule, the union, the named-list `Remove` and the evidence caps; every surviving mutant is killed or argued. Check: the test skeptic's report.
80. Architecture tests stay green with no exception added. Check: `tests/SlnfGen.ArchitectureTests`.

## Added in revision 2 (from T0 and R1)

### Dimension engine (T1)

81. A project that reads only `$(TargetFramework)` (not the identifier or the version), whose `TargetFrameworks` is defined in Directory.Build.props through a property (`<TargetFrameworks>$(LibFrameworks)</TargetFrameworks>`, `LibFrameworks` defined in an imported `eng/Versions.props`), gets its framework list from the slice and is evaluated per entry. 0.2.0 keeps neither definition on the slice (design G1, `NameClosure.cs:60-67`). The same holds for `Configurations` defined through a property when the slice reads `Configuration`, and for `Platforms` when it reads `Platform`. Check: unit tests, one per list property, on hand-made repositories; the oracle in union mode agrees.
82. (H, from R1.) With `NetCurrent` undefined, `TargetFrameworks` `$(NetCurrent)-windows;net472` enumerates only `net472`: the reference under `'$(TargetFramework)' == 'net472'` is found, the reference under `'$(TargetFramework)' == '$(NetCurrent)-windows'` is not, and GEN007 names `NetCurrent` with its site in the evidence. With `NetCurrent` defined in a file that is read (the O12 repository), both are found. Check: unit tests on the O12 shape with and without `eng/Versions.props`; the oracle gives `A, B, C` for the defined case (O12).
83. The exact budget: a project whose framework list has 30 entries on `windows` and 3 on `linux` and `osx`, with one configuration and one platform, is evaluated 31 + 4 + 4 = 39 times, with no `dimensionLimit` finding, although the product form (3 x 31 = 93) is above 64. Check: unit test with the counter of scenario 77.
84. Two projects in the same folder chain, one that enumerates the target framework and one that does not, give the same references in one run as each gives in a run of its own, in both orders and with `--parallel`. Check: unit test that runs the pair and each alone and compares the references and findings (the chain-relevance cache keyed by the set of global names, design "Order and nesting" item 6).
85. For every combination, the sliced evaluation gives the same references as evaluating every statement (the `EvaluationRun.AllPropertyNames` seam, `ProjectScope.cs:64-66`). Check: the existing equivalence test, extended to the repositories of scenarios 7, 15, 21, 81 and 83.
86. A memo entry made under one combination is not reused for another combination whose inputs differ. Check: unit test with an imported `.props` whose condition reads `Configuration`, evaluated under `Debug` then `Release` in one run, compared with two separate runs.

### Conditions and functions (T3)

87. `$([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform($([System.Runtime.InteropServices.OSPlatform]::Windows)))` is `true` for `windows` and `false` for `linux` and `osx`, and likewise for `Linux` and `OSX`; `$([System.Runtime.InteropServices.OSPlatform]::Windows)` alone expands to the name that `dotnet msbuild` gives. 0.2.0: "is not a supported function" (`TemplateParser.cs:210`). The SkiaSharp shape (`source/SkiaSharp.Build.props:14-16` with a framework list under `$(IsWindows)` and `!$(IsLinux)`) gives a different list per operating system. Check: parser and expander unit tests; a table test whose expected values were produced once by `dotnet msbuild -getProperty` on Linux and are recorded in the test; a unit test on the SkiaSharp shape.
88. `$([MSBuild]::IsTargetFrameworkCompatible('$(Previous)', 'net10.0'))` in the condition of a property that builds `TargetFrameworks` (the shape of `source/SkiaSharp.Build.props:188`) decides whether the entry is added, and the added entry is enumerated. Check: unit test; the oracle in union mode agrees.

### Named lists across files (T7)

89. On the O13 repository (an `AnalyzerReference` item declared in `src/Lib/Lib.csproj`, read by `<ProjectReference Include="@(AnalyzerReference)" />` in a `.targets` file that Directory.Build.targets imports), the closure of `Lib` is `Gen, Lib`, and no GEN006 is reported for that `Include`. The relative path `..\Gen\Gen.csproj` is resolved against the folder of `Lib.csproj`. 0.2.0: `Lib` with GEN006 "item lists are not evaluated". Check: unit test on the O13 shape; the oracle gives `Gen, Lib` (O13).
90. A `ProjectReference Include="@(AnalyzerReference)"` in Directory.Build.props, which MSBuild evaluates before the project body, sees no item that the body declares later, so it adds no edge, as MSBuild does. Check: unit test; the oracle agrees.
91. Two projects that import the same `.targets` with `Include="@(AnalyzerReference)"` and declare different `AnalyzerReference` items each get only their own edges, and a project that declares none gets none and no finding. Check: unit test with three projects.

### Corpus checks (T1, T7, T8, T11)

92. dotnet/winforms, every project as a start, without `RepoRoot` and with the SDK option off: the 2 pairs to `Microsoft.Private.Windows.Core` that need only G1 (`System.Private.Windows.Core.Tests.csproj:45`, literal `net481`) are found; the 11 pairs that need Arcade's `NetCurrent` family stay missed and are explained by GEN009 (naming `Microsoft.DotNet.Arcade.Sdk` 12.0.0-beta.26578.109) and GEN007 (naming the four properties). Check: the collector run of T11, or `allstarts.py` on the winforms clone until winforms is in the corpus.
93. (H.) dotnet/winforms with the SDK option on and the pinned Arcade version in the package folder: the 11 pairs are found, so winforms has no missed pair (R1 found the oracle's closure, apart from the G8 extras, by setting the four names and `TargetFramework` in `properties`). Check: the second collector run of T8.
94. (H.) dotnet/extensions with `RepoRoot` set in `properties` (the probe's configuration): the 120 missed pairs of 0.2.0 (51 from the `AotCompatibility.TestApp` start, 67 to generator projects and 2 to analyzer projects, all through named lists) are found after T7. Check: `allstarts.py` on the probe's extensions sandbox after T7, then the collector run of T11.
95. dotnet/extensions without `RepoRoot` and with the SDK option off: every remaining miss is explained by GEN009 or GEN007 under the attribution rule of scenario 5. Check: the collector run of T11.
