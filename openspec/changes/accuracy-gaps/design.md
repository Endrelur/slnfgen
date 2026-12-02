# Design: close the measured accuracy gaps of the dependency closure

Revision 1 (2026-12-03). Labels: **F** fact read in the source, the SDK files or the probe data (with file and line); **M** measured by a run for this draft (the run is named); **H** hypothesis, to be checked by the task named; **U** unknown, an open point for the lead.

Paths without a prefix are in `src/SlnfGen.Infrastructure/Projects/Evaluation/`. SDK paths are under `~/.dotnet/sdk/10.0.403/`. Repository paths are in the read-only clones under the corpus folder.

## Today (0.2.0)

### G1: multi-target projects

- F `PropertyPass.cs:401-437` derives `TargetFrameworkIdentifier` and `TargetFrameworkVersion` just before the Directory.Build.targets import (`:212`). `FrameworkText` (`:439-457`) takes `TargetFramework`, or the first entry of `TargetFrameworks` (`:453`, `FirstOf` at `:459-470`) when `TargetFramework` is empty.
- F `TargetFramework` itself is never assigned from `TargetFrameworks`. A read of `$(TargetFramework)` in a multi-target project goes to `TemplateExpander.ValueOf` (`TemplateExpander.cs:88-103`), which records GEN007 (`:101`) and returns the empty text (`:102`).
- F `NameClosure.cs:319-326` makes `TargetFramework` and `TargetFrameworks` relevant only when the identifier or the version is read.
- F The oracle evaluates the outer evaluation and one evaluation per entry of `TargetFrameworks` (`scripts/msbuild_closure.py:616-620`, used at `:628-647`), so the probe's ground truth is already the union over target frameworks.
- F Probe B: SkiaSharp 25 misses in 22 starts (`binding/SkiaSharp/SkiaSharp.csproj:18-24`, conditions such as `$(TargetFramework.Contains('-android'))`), Dapper 2 misses (`benchmarks/Dapper.Tests.Performance/Dapper.Tests.Performance.csproj:37`, `'$(TargetFramework)' == 'net472'`). Probe A: dotnet/reactive 2 misses (System.Reactive.Windows.Forms and System.Reactive.Wpf, GEN007 `TargetFramework`).
- F SkiaSharp's framework list depends on the operating system: `source/SkiaSharp.Build.props:14-16` defines `IsWindows`, `IsMacOS` and `IsLinux` with `RuntimeInformation::IsOSPlatform`, and `:110-114` build `PlatformTargetFrameworksCurrent` from them; `:134` makes `AllTargetFrameworks`, which the project uses as `TargetFrameworks` (`SkiaSharp.csproj:3`). G1 and G3 therefore interact: the framework values are known only per operating system.

### G2: SDK default properties

- F `Configuration` is not defined by slnfgen. The SDK defines `Configurations` (`Debug;Release`), `Platforms` (`AnyCPU`), `Configuration` (`Debug`) and `Platform` (`AnyCPU`) in `Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.Sdk.props:21-24`. `Sdks/Microsoft.NET.Sdk/Sdk/Sdk.props:49-50` imports `Microsoft.Common.props` (which imports Directory.Build.props) before `Microsoft.NET.Sdk.props`, so a property condition in Directory.Build.props sees an empty `Configuration`, and an item condition, evaluated after all properties, sees `Debug`. A project that is not SDK-style gets the defaults in `Microsoft.Common.CurrentVersion.targets:147` (`Platform`) and `:149` (`Configuration`).
- F jellyfin: the 40 misses come from `Directory.Build.props:23-24` (`ItemGroup Condition=" '$(MSBuildProjectName)' != 'Jellyfin.CodeAnalysis' AND '$(Configuration)' == 'Debug' "` holding the `Jellyfin.CodeAnalysis` reference). The line `MediaBrowser.Controller/MediaBrowser.Controller.csproj:51` named in the brief holds `PackageReference` items, not this reference.
- F `Current/Microsoft.Common.props:27` defines `_DirectoryBuildPropsFile` as `Directory.Build.props` before the Directory.Build.props import, and `Microsoft.Common.targets:53` defines `_DirectoryBuildTargetsFile`. slnfgen defines neither. orleans reaches its root `Directory.Build.props` through `test/Directory.Build.props:2-6` and `src/Directory.Build.targets:2-6`, which build the parent path from these two names; without them the parent is not imported, `SourceRoot` (root `Directory.Build.props:9`) stays undefined, and `$(SourceRoot)src\...` references resolve inside the project folder (347 GEN001 findings in probe A).
- F `$(OS)` is `Unix` on Linux (M: `dotnet msbuild -getProperty:OS` on the hand-made g3 project printed `Unix`; `Configuration` was `Debug`, `Platform` `AnyCPU`). On Windows it is `Windows_NT` (H: MSBuild documentation, not run here).

### G3: operating-system conditions

- F Condition functions: only `Exists` and `HasTrailingSlash` (`ConditionParser.cs:358-372`); property functions: `MSBuild::GetPathOfFileAbove`, `GetDirectoryNameOfFileAbove`, `NormalizePath`, `NormalizeDirectory`, `EnsureTrailingSlash`, `System.IO.Path::Combine`, and `EndsWith`, `StartsWith`, `Contains`, `Replace` on a property (`FunctionExpander.cs:36-148`). Any other is Unknown (`:53`, `:73`, `:123`, `:227-230`).
- F An Unknown condition keeps the items and reports GEN006 (`ItemPass.cs:75-83`, `:128-138`); on a property it makes the value Unknown (`PropertyPass.cs:81-85`).
- F Tokenizer defect: `ConditionTokenizer.cs:135-158` reads a word followed by optional spaces and `(` as a function call (`:149-152`), also when the word is `and` or `or`. `x or (y)` therefore becomes an operand followed by a call named `or`, and the parser returns "the condition is not in the supported grammar" (`ConditionParser.cs:243`, `:261-263`). M: design O4.
- F The probe causes, corrected: OrchardCore's 14 extras come from `src/OrchardCore.Build/OrchardCore.Commons.props:52` (`... == '' and ('$(MSBuildProjectName)' == ... or ...)`), so from the tokenizer defect, not from an operating-system function; the extra pairs are the six tooling projects that the condition names (probe B `allStarts.extraPairs`). PowerShell's 12 extras come from `PowerShell.Common.props:166` (`'$(IsWindows)' == 'true' or ('$(IsWindows)' == '' and '$(OS)' == 'Windows_NT')`), so from the tokenizer defect and then from `$(OS)`. nunit's 8 extras are a real operating-system function (`src/NUnitFramework/windows-tests/windows-tests.csproj:25`, `$([MSBuild]::IsOSPlatform('Windows'))`). Avalonia's extra comes from `packages/Avalonia/AvaloniaSingleProject.targets:15`, `GetTargetPlatformIdentifier('$(TargetFramework)')`, which is a target-framework function, plus the tokenizer defect at `:25-26`.
- M The 18 GEN006 constructs "not in the supported grammar" in the probe logs are in Avalonia, OrchardCore, PowerShell and dotnet/aspire. Those inspected (OrchardCore, PowerShell, aspire `playground/Directory.Build.targets:7` and `tests/Shared/RepoTesting/Aspire.RepoTesting.props:32`, Avalonia) are all `and (` or `or (`. H: all 18 are.

### G4: properties defined outside the files slnfgen reads

- F `DocumentParser.cs:347-362`: an `Import` with an `Sdk` attribute and `Project="Sdk.props"` is a `CommonProps` trigger. Inside a Directory.Build.props (`<Import Project="Sdk.props" Sdk="Microsoft.DotNet.Arcade.Sdk" />`, for example dotnet/extensions `Directory.Build.props:3`) the trigger is already done (`PropertyPass.cs:200-203`), so the Arcade SDK is skipped without a finding of its own; only GEN007 shows its properties.
- F Arcade defines `RepoRoot` (`tools/RepoLayout.props:9`, `GetDirectoryNameOfFileAbove($(MSBuildProjectDirectory), 'global.json')`), `RepositoryEngineeringDir` (`:30`) and `IsTestProject` (`tools/Tests.props:20-21`) in the package `microsoft.dotnet.arcade.sdk/10.0.0-beta.26515.1` that the oracle's SDK resolver downloaded into the probe's NuGet folder. That folder holds nine Arcade versions (10.0.0-beta.26515.1 to 12.0.0-beta.26578.109).
- F orleans (settled): `OrleansBuildTimeCodeGen` is defined in the project files that use it (for example `test/Grains/TestGrains/TestGrains.csproj:5`) and read in the root `Directory.Build.targets:12-35`, after the body, so slnfgen sees it; GEN007 lists it because other projects read it undefined, which is right (empty, as in MSBuild). The misses come from `_DirectoryBuildPropsFile` and `_DirectoryBuildTargetsFile` (G2). M: design O10.
- F extensions `AotCompatibility.TestApp` (settled): the 51 misses come from `test/Libraries/Microsoft.Extensions.AotCompatibility.TestApp/Microsoft.Extensions.AotCompatibility.TestApp.csproj:16-32`: `<LibraryProjects Include="$(RepoRoot)\src\Libraries\**\*.csproj" />`, a series of `<LibraryProjects Remove=.../>`, then `<ProjectReference Include="@(LibraryProjects)" />`. Two gaps meet: `RepoRoot` is Arcade-defined (G4) and an item-list `Include` is not evaluated (G9, GEN006 at line 32). M: the same shape on a hand-made repository (design O8).

### G5: web site entries in a `.sln`

- F `SolutionDocumentOpener.cs:41` returns the `FilePath` of every library project; `SolutionProjectList.cs:65` combines it with the solution folder, which turns `http://localhost:3961` into `<folder>/http:/localhost:3961`; `ProjectReferenceReader.cs:26-33` fails because the file does not exist; `SolutionGraphAssembler.cs:73-77` adds GEN003 (`SolutionFindings.cs:185-192`, severity error); `ExitCodes.cs:139-142` maps an error finding to exit 4 (`:38`). Doctor reports DOC021 (`Application/Doctor/ProjectFilesExistCheck.cs:15`). M: design O5.

### G6: wildcard imports

- F `PropertyPass.cs:184-192`: an import path with `*` or `?` is GEN006 "wildcards in an import are not expanded in this version; the file is not read". Probe B: azure-functions-host `eng/build/Workers.props:4`, no miss in that run. M: design O6 shows a miss that this causes.

### G7: unsupported functions in the probe logs

M, counted from the JSON findings of the 40 probe runs (each GEN006 detail line once; the "files" count is the number of project, `.props` and `.targets` files in all clones that contain the text, on or off the slice):

- `System.IO.Path::GetDirectoryName`: 103 constructs, all in microsoft/semantic-kernel import paths; 35 files.
- `TrimEnd` on `MSBuildThisFileDirectory`: 40 constructs, dotnet/wpf; 14 files.
- `MSBuild::GetTargetPlatformIdentifier`: 13 constructs, Avalonia; 5 files.
- `MSBuild::IsOSPlatform`: 12 constructs (dotnet/msbuild 6, dotnet/fsharp 4, nunit 2); 54 files.
- `RuntimeInformation::OSArchitecture`: 3 constructs, dotnet/machinelearning; 6 files.
- `System.String::Copy`: 2 constructs, dotnet/aspire.
- Off the slice today, on it once target frameworks are evaluated: `MSBuild::IsTargetFrameworkCompatible` (82 files), `GetTargetFrameworkIdentifier` (10), `GetTargetFrameworkVersion` (4), `RuntimeInformation::IsOSPlatform` (2), `VersionGreaterThanOrEquals` (17), `VersionLessThan` (15), `ToLowerInvariant()` (16).
- Not a function, but counted with them: item lists in an `Include` (GEN006 "item lists are not evaluated"): 6 constructs (dotnet/aspire 2, dotnet/extensions 2, NuGet.Client 1, OrchardCore 1 `Remove`).

### G8: oracle scope

- F `scripts/msbuild_closure.py:53` accepts only `.csproj`, `.vbproj`, `.fsproj`, `.vcxproj` and `.proj`; `read_solution_projects` (`:152-160`) drops other entries. M: on dotnet/winforms (all starts) the 71 extras are `src/Accessibility/src/Accessibility.ilproj` (34 pairs), `src/Accessibility/ver/Accessibility-version.csproj` (34, reached through the `.ilproj`) and `src/BuildAssist/BuildAssist.msbuildproj` (3).

### G9 and G10: named item lists (found while settling extensions)

- F G9: an `Include` that reads `@(Name)` is Unknown ("item lists are not evaluated", `TemplateParser.cs:19`) and is reported at `ItemPass.cs:254`; the reference is not followed. Named lists are kept only when an `Exclude` reads them (`ItemPass.cs:161-201`).
- F G10 (defect, silent): `ApplyNamedItem` (`ItemPass.cs:161-201`) never looks at the item's action, so `<List Remove="x" />` adds `x` to the list (`:189-199`). An `Exclude="@(List)"` then excludes what the `Remove` took out. M: design O9, no finding.

## Observed (0.2.0 binary and the oracle on hand-made repositories)

Runs: `env -i HOME=$HOME PATH=$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 LANG=C.UTF-8 slnfgen-0.2.0 generate slnfgen.json --format json`, one filter with the start project and `withDependencies: true`; the oracle is `scripts/msbuild_closure.py --repo R --solution all.slnx --start A/A.csproj` on SDK 11.0.100. Every repository is SDK-style with `net8.0` leaves.

- **O1 (G1).** `A` has `TargetFrameworks` `net8.0;net472;net8.0-android`; `B` under `'$(TargetFramework)' == 'net472'`, `C` under `$(TargetFramework.Contains('-android'))`, `D` under `'$(TargetFrameworkIdentifier)' == '.NETCoreApp'`. slnfgen: closure `A, D`, exit 0, GEN007 "Property 'TargetFramework' is not defined, so it counts as empty (first used in 'A/A.csproj' (line 3))". Oracle: `A, B, C, D`.
- **O2 (G2).** Directory.Build.props: a `PropertyGroup` under `Debug` sets `SeenInProps`; item groups for `A` add `Analyzers` under `Debug`, `RelOnly` under `Release`, `PropsSeen` under `SeenInProps`. slnfgen without `properties`: `A`, GEN007 for `Configuration` and `SeenInProps`. With `Configuration=Debug`: `A, Analyzers, PropsSeen`; with `Release`: `A, RelOnly`. Oracle default: `A, Analyzers`; with `--property Configuration=Debug`: `A, Analyzers, PropsSeen`; with `Release`: `A, RelOnly`. slnfgen with a configured value equals the oracle with the same global property.
- **O3 (G3).** `Win` under `$([MSBuild]::IsOSPlatform('Windows'))`, `Unix` under its negation, `Paren` under `'a' == 'b' or ('x' == 'x')`, `OsProp` under `IsWin`, which is set when `'$(IsWin)' == '' and ('$(OS)' == 'Windows_NT')`. slnfgen: `A, OsProp, Paren, Unix, Win`, one GEN006 "In 'A/A.csproj': 9 constructs could not be decided". Oracle on Linux: `A, Paren, Unix`.
- **O4 (tokenizer).** `Paren` under `'a' == 'b' or ('x' == 'x')` (true), `Plain` under `'a' == 'b' or('x' == 'y')` (false). slnfgen: `A, Paren, Plain`, GEN006 "4 constructs could not be decided ... the condition is not in the supported grammar". Oracle: `A, Paren`.
- **O5 (G5).** A `.sln` with `A` and a web site entry `http://localhost:3961` (type `{E24C65DC-7377-472B-9ABA-BC803B73C61A}`, copied from Umbraco `umbraco.sln:16`). `generate`: exit 4, the filter is written with `A`, GEN003 error "Project 'http:/localhost:3961' could not be read: Project file '<folder>/http:/localhost:3961' does not exist." `doctor`: exit 3 with DOC021 and GEN003 errors.
- **O6 (G6).** Directory.Build.props imports `$(MSBuildThisFileDirectory)build/*.props`; `build/refs.props` adds `Extra` for `A`. slnfgen: `A`, GEN006 "In 'Directory.Build.props' line 2: wildcards in an import are not expanded in this version; the file is not read." Oracle: `A, Extra`.
- **O7 (wildcard import order).** `build/alpha.props` and `build/Zeta.props` both set `Last`; the directory order was `Zeta.props, alpha.props`. MSBuild's final `Last` was `Zeta`, so the files were imported in case-insensitive ascending order. An import of `../nothing/*.props` that matches no file evaluated without error. (One case each; H that this holds in general, checked again by T6's oracle tests.)
- **O8 (G9).** `Libs Include="../libs/**/*.csproj"`, `Libs Remove="../libs/L2/L2.csproj"`, `ProjectReference Include="@(Libs)"`. slnfgen: `A`, GEN006 "line 6: the Include is not decided: item lists are not evaluated; the reference is not followed". Oracle: `A, L1, L3`.
- **O9 (G10).** `Skip Include="L1;L2"`, `Skip Remove="L2"`, `ProjectReference Include="../libs/**/*.csproj" Exclude="@(Skip)"`. slnfgen: `A, L3`, no finding. Oracle: `A, L2, L3`. This is a silent miss.
- **O10 (orleans, all starts).** `allstarts.py` against probe A's `oracle-full.json`: 169 starts, 2,809 closure members, 2,315 missed, 0 extra, 347 GEN001. With `properties` `_DirectoryBuildPropsFile=Directory.Build.props` and `_DirectoryBuildTargetsFile=Directory.Build.targets`: 0 missed, 0 extra, 1 GEN001.
- **O11 (`RepoRoot` as a global property, all starts).** Missed and extra members without, then with `RepoRoot` set to the repository root: dotnet/aspire 1,370 and 92, then 1,051 and 430 (3,559 members); dotnet/extensions 143 and 0, then 120 and 0 (1,091); dotnet/wpf 976 and 0, then 975 and 0 (1,080); dotnet/arcade 14 and 0, unchanged (266); dotnet/winforms 13 and 71, unchanged (360); dotnet/machinelearning 0 and 2, unchanged (1,170). A global `RepoRoot` adds 338 extras on aspire.

## The reference evaluation

- H A solution build (the IDE, and `dotnet build` of a `.sln` or `.slnf`) passes `Configuration` and `Platform` to each project as global properties. Global properties win over every definition in the files and are visible from the first statement, so Directory.Build.props sees them, unlike the SDK default (O2 shows the difference). T0 checks the oracle in both forms.
- F A multi-target build has an outer evaluation (no `TargetFramework`) and one inner evaluation per framework, each with `TargetFramework` as a global property; the oracle already models this.
- The contract's reference is therefore: for each `Configuration` value in `Configurations` and `Platform` value in `Platforms`, as global properties, the outer evaluation and the inner evaluations, union of the `ProjectReference` items, on Linux. T0 adds the union mode for `Configuration` and `Platform` to the oracle.

## Dimensions

### Definitions

| Dimension | Values | Enumerated when | Applied as |
|---|---|---|---|
| Operating system | `windows`, `linux`, `osx` (narrowed by `operatingSystems`) | a statement on the slice reads `$(OS)` or calls an operating-system function | `OS` = `Windows_NT` or `Unix`; the functions return the value for that system |
| Configuration | the entries of `Configurations` after the first evaluation; `Debug;Release` when undefined | a statement on the slice reads `Configuration` | global property |
| Platform | the entries of `Platforms`; `AnyCPU` when undefined | a statement on the slice reads `Platform` | global property |
| Target framework | the entries of `TargetFrameworks` when `TargetFramework` is empty | a statement on the slice reads `TargetFramework` or a name derived from it (identifier, version, platform identifier) | global property, plus the outer evaluation without it |

The operating-system functions are `MSBuild::IsOSPlatform(name)`, `MSBuild::IsOSUnixLike()`, `[System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::X)` and `[System.OperatingSystem]::IsWindows()`, `IsLinux()`, `IsMacOS()`. A platform name other than the three gives false on all three (for example `FreeBSD`).

### Order and nesting

1. Whether a dimension is read is decided by the slice. F The relevant names of a project are computed before its evaluation (`ProjectScope.cs:64-67`, `ProjectRelevance.Names`), from the names that each relevant condition and value reads (`MemoSlot.cs:43-48` collects the same read names). A dimension is enumerated only when its property (`Configuration`, `Platform`, `TargetFramework` and the names derived from it, `OS`) is a relevant name, or when a relevant statement calls an operating-system or target-framework function; the relevance pass marks such calls as reads of a pseudo-name for the dimension. Relevant names over-approximate the reads (a statement under a false condition still counts), so this rule may evaluate a value that changes nothing, but it never skips one that could change an edge.
2. A dimension that is not read is not enumerated: its values cannot change any statement on the slice, because the evaluation is a function of its inputs. This keeps the cost of a project that reads no dimension at zero, and its output byte-identical to 0.2.0.
3. The first evaluation uses the first value of each enumerated dimension that the project has not fixed: `linux`, `Debug`, `AnyCPU`, and no `TargetFramework`. It yields the final `Configurations`, `Platforms` and `TargetFrameworks` of the project, which give the other values.
4. Operating system is the outermost dimension, because it can change the framework list (SkiaSharp). Then configuration and platform, then the target frameworks, which are read from each outer evaluation.
5. Each combination is a full evaluation of the slice with the existing passes; nothing in the passes changes except the global values they start with.

### Precedence

1. The config's `properties` win over everything (unchanged, `PropertyEnvironment.cs:236-258`). A configured `Configuration`, `Platform` or `TargetFramework` fixes that dimension to the configured value, and `operatingSystems` fixes the operating systems.
2. Then the dimension values, as global properties: they win over every assignment in the files, as MSBuild's global properties do.
3. Then the files in document order, and then the SDK defaults at their place in the order (next section).

### Union, deduplication and findings

- Each evaluation produces its references as today (`ReferenceList`); `Remove` acts within its own evaluation, so a `Remove` under `Release` does not take away a `Debug` edge. The project's references are the union, sorted and deduplicated by the existing `ReferenceCollector`.
- An edge that is Unknown in any evaluation is kept and reported, as today.
- Findings: the `FindingCache` key (`FindingCache.cs:136-157`, kind, file, line, message, arguments) already makes the same construct one finding across projects; it does the same across evaluations. A construct that is undecided only under some dimension values gets those values in its evidence (`under`).
- GEN007 is not reported for `TargetFramework` in the outer evaluation of a multi-target project, because MSBuild leaves it empty there too; it is reported for `Configuration` and `Platform` only when the dimension is fixed to an empty value.
- An edge that some but not all operating systems add is listed once in GEN010 (information), with the systems in the evidence. Edges that only some configurations, platforms or frameworks add are not reported: MSBuild's union has them.

### Budget

- At most 64 evaluations per project (the product of the enumerated values). Beyond that, the remaining combinations are not evaluated, in a fixed order, and one GEN006 names the project and the dimensions. U: the largest case seen is SkiaSharp's `SkiaSharp.csproj`, three operating systems times its framework list (`SkiaSharp.Build.props:107-134`, whose length depends on the system and on properties not counted here); T0 counts the combinations of every corpus project, and the limit is revised before T1 if a corpus project needs more.
- The import limits (64 files, depth 16, 1,000 Import elements) apply to each evaluation, not to their sum, so a project with eight evaluations can visit eight times as many elements. This is bounded by 64 times the 0.2.0 budget.

### Cost model

- H The extra cost of a project is (enumerated evaluations minus one) times the cost of one evaluation, minus what the memo saves. Parsed files and outlines are shared per run (`EvaluationRun`). The memo (`EvaluationMemo.cs`) is keyed by place and input values, so a statement of an imported file that does not read a dimension input is answered from the memo in every further evaluation.
- U How many projects of sdk, roslyn and aspnetcore read a dimension input on their slice. T0 counts it with a diagnostic build before T1 starts, to check the budget early.
- Budget (the user's): at most +20% allocated bytes and at most +25 ms in-process wall time over 0.2.0, on sdk, roslyn and aspnetcore, by the regression guard's method (median of five guard runs, `docs/performance.md:192-198`). End to end, the ReadyToRun release build is timed with `scripts/time-cli.py` and recorded in `docs/performance.md`, not asserted.

## SDK defaults

Each default is set only when the property is still undefined, at the place where the SDK sets it:

| Property | Value | Place |
|---|---|---|
| `_DirectoryBuildPropsFile` | `Directory.Build.props` | the props trigger, before the Directory.Build.props import (F `Current/Microsoft.Common.props:27`) |
| `_DirectoryBuildTargetsFile` | `Directory.Build.targets` | the targets trigger, before the import (F `Microsoft.Common.targets:53`) |
| `Configurations`, `Platforms` | `Debug;Release`, `AnyCPU` | after the Directory.Build.props import of an SDK-style project (F `Microsoft.NET.Sdk.props:21-22`) |
| `Configuration`, `Platform` | the dimension value | global, from the first statement (see the reference evaluation) |
| `OS` | `Windows_NT` or `Unix` | global, from the operating-system dimension |

`DirectoryBuildPropsPath` and `DirectoryBuildTargetsPath` stay as they are (`PropertyPass.cs:258-278`).

## Conditions and functions

- The tokenizer treats `and` and `or` as operators whatever follows them; only another word followed by `(` is a call. This fixes O4 and the 18 constructs in G3.
- Functions to add, each with the probe evidence (G7):
  - `MSBuild::IsOSPlatform`, `MSBuild::IsOSUnixLike`, `RuntimeInformation::IsOSPlatform` with `OSPlatform::Windows`, `Linux`, `OSX`, and `System.OperatingSystem::IsWindows`, `IsLinux`, `IsMacOS`: decided per operating-system value.
  - `MSBuild::GetTargetPlatformIdentifier`, `GetTargetFrameworkIdentifier`, `GetTargetFrameworkVersion`: from the framework table (`TargetFrameworkTable.cs`), which gains the platform part after the `-` (`net8.0-ios17.0` gives `ios`); a moniker outside the table is Unknown.
  - `MSBuild::IsTargetFrameworkCompatible(a, b)`: for two monikers in the table, by the .NET compatibility order (.NETStandard below .NETCoreApp and .NETFramework 4.6.1 and later, versions ascending, a platform moniker compatible with its base); anything else is Unknown. H: the rule needs a table test against `dotnet msbuild` (T3).
  - `System.IO.Path::GetDirectoryName`, `System.String::Copy`, and on a property `TrimEnd`, `TrimStart`, `Trim` (with or without characters), `ToLowerInvariant`, `ToUpperInvariant`, `ToLower`, `ToUpper`, with chained calls such as `$(X.ToLowerInvariant().EndsWith('apphost'))`.
  - `MSBuild::VersionGreaterThanOrEquals`, `VersionLessThan` and the other version comparisons, only if T0 finds them on a slice of the corpus.
- Not added: `RuntimeInformation::OSArchitecture` (no architecture dimension), registry functions, `MakeRelative`, transforms.

## Named item lists (G9, G10)

- A named list is kept when an `Exclude` or a `ProjectReference` `Include` reads it (today only `Exclude`, `ItemListNames.cs`). Its `Include` adds patterns, its `Remove` removes matching entries (by the same normalized path or pattern rule as a `ProjectReference` `Remove`), and its `Update` changes nothing.
- `ProjectReference Include="@(Name)"` (one or more lists, with literal parts, separated by `;`) expands the list's entries in order; a wildcard entry is expanded by the existing wildcard cache with the list's excludes. A transform (`@(Name->'...')`) or metadata (`%()`) stays Unknown and GEN006.

## Evidence in the JSON output

Today a finding is `{ id, severity, message, hint, details }` with `details` a list of strings (`Cli/Rendering/Json/FindingJson.cs:14-19`); GEN007 keeps only the first use of each property (`FindingCache.cs:167-188`, `ImportFindingAggregator.cs:84-100`). The collector cannot attribute a miss from that. Each finding of GEN002 (wildcard), GEN003, GEN006, GEN007, GEN008, GEN009 and GEN010 gains an optional `evidence` array; `details` does not change. Each element:

```json
{
  "kind": "undecidedCondition",
  "file": "src/OrchardCore.Build/OrchardCore.Commons.props",
  "line": 55,
  "properties": ["OrchardCoreToolingProject"],
  "function": null,
  "dimension": null,
  "under": [],
  "sites": [],
  "projects": ["src/OrchardCore/OrchardCore.SourceGenerators/OrchardCore.SourceGenerators.csproj"],
  "projectCount": 259,
  "edges": [{ "from": "src/A/A.csproj", "to": "src/B/B.csproj" }],
  "edgeCount": 1,
  "truncated": false
}
```

- `kind`: one of `undecidedCondition`, `unsupportedFunction`, `unsupportedConstruct`, `undefinedProperty`, `unreadImport`, `importLimit`, `wildcardLimit`, `dimensionLimit`, `operatingSystemEdge`, `solutionEntry`, `sdkNotRead`, `unreadableProject`.
- `file`, `line`: as the finding names them today (solution-relative inside the solution; outside it, the path and nothing else). `line` is 0 when unknown.
- `properties`: the property names that the construct reads, sorted; for `undefinedProperty`, the one name.
- `function`: the function name for `unsupportedFunction` and operating-system edges, else `null`.
- `dimension`: `{ "name": "os" | "configuration" | "platform" | "targetFramework", "values": [...] }` for `operatingSystemEdge` and `dimensionLimit`, else `null`.
- `under`: `name=value` pairs when the construct is undecided only under some dimension values.
- `sites`: for `undefinedProperty`, every place on the slice that reads the name, `{ "file", "line" }`, sorted, at most 50.
- `projects`, `projectCount`: the projects whose evaluation reached the construct, sorted, at most 20, and their exact number.
- `edges`, `edgeCount`: the edges that the construct kept (undecided condition), added (operating-system edge) or blocked (undecided `Include`, unread import, when the target is known), at most 50, and their exact number.
- `truncated`: true when a list was cut at its cap.
- At most 200 elements per finding, in a fixed order (file, line, kind). The order and the caps make the JSON deterministic and bounded.

Attribution rule for the collector (spec, "Measurement"): a missed pair (start, project) is explained when some edge on an oracle path from the start to the project, whose source is in slnfgen's closure, has a defining file (from the oracle) equal to an evidence `file`, or its source project is in the `projects` or its defining file in the `sites` of an `undefinedProperty`, or its source is an `unreadableProject`. An extra pair is explained when its edge is in an evidence's `edges` with kind `undecidedCondition`, `unsupportedFunction`, `unsupportedConstruct` or `operatingSystemEdge`.

## Web site entries (G5)

- A solution entry whose path is an absolute URI with scheme `http` or `https` (`Uri.TryCreate` with `UriKind.Absolute`) is a web site, not a project file. It is removed from the project list before the graph is built, in `SolutionProjectList.From`, for `.sln` and `.slnx` alike. H: the library also exposes the project type (`{E24C65DC-7377-472B-9ABA-BC803B73C61A}`), but the path test does not depend on the library.
- One GEN008 (information) per entry: "Solution entry 'NAME' is a web site ('URL'), not a project file; it is not read and no filter lists it." The exit code is not affected. Doctor does not report DOC021 for it.
- U Whether a filter should be able to list a web site entry. Visual Studio's behaviour for web sites in a `.slnf` was not checked. This draft keeps them out of every filter.

## Wildcard imports (G6)

- An import path that contains `*` or `?` after expansion is matched against the disk from the importing file's folder (as a literal import is, `PropertyPass.cs:194`) with the existing `WildcardExpander` and `GlobPattern`.
- Order: the matched files are imported in case-insensitive ordinal order of their full path (M: O7, one case). The importing file and the files on its import chain are skipped (cycle check). A pattern that matches nothing imports nothing and adds no finding (M: O7).
- Bounds, the same as wildcard items and imports: at most 50,000 matches (`WildcardExpander.cs:14`; beyond it nothing is imported and GEN006 says so); a pattern with more than 64 segments from its first wildcard is not expanded (`GlobPattern.cs:17`, GEN006 "too complex"); each matched file counts as one import toward the 64 imports per project and depth 16 (`PropertyPass.cs:18-19`), is read with the 10 MB limit (`Files/FileSizeLimits.cs:18`), and counts toward the 1,000 Import elements per project walk (`PropertyPass.cs:20`).
- The walk skips symbolic links (`WildcardWalk.cs:17-23`). A link whose name matches the last pattern segment is counted, and one GEN006 says that N matches are links and were not read, so a skipped file is never silent.
- The expansion is cached per run by pattern and excludes (`WildcardCache.cs`), so a chain shared by many projects walks the disk once.
- Slicing: the matched files join the project's scope like other reached files (`ProjectScope.cs`), so the existing restart rule covers them.

### Security notes

- A wildcard import can make slnfgen read many files outside the solution, as MSBuild does. The bounds above cap the number and the size, and the walk does not follow links.
- A finding about a matched file outside the solution names only its path and says that it could not be read, as for literal imports (`import-following` design, "Security"). The evidence follows the same rule: it carries no reason, size or type for an outside file.
- The evidence carries file paths, property names and project paths that the messages already show, so it discloses nothing new; the caps bound its size. A file name in the evidence is written as JSON text and never interpreted.
- The SDK option reads a folder outside the repository (the NuGet package folder). The same bounded reader, the same 10 MB limit and the same disclosure rules apply, and the folder is named in the config, not taken from the environment.

## SDKs from `global.json` `msbuild-sdks` (G4)

Options, each with what was measured:

- **(a) Built-in knowledge of a few Arcade defaults** (`RepoRoot`, `RepositoryEngineeringDir`, `IsTestProject` rules). Deterministic and cheap. Risk: Arcade changes between versions (nine versions in the probe folder alone), so a built-in table is silently wrong after a change, which breaks the contract; it also covers one SDK only. Not recommended.
- **(b) Read the SDK from the NuGet package folder** when the exact version from `global.json` is there (`<folder>/<id lowercase>/<version>/sdk/Sdk.props`; F the folder of the Arcade package is named `sdk` in lower case on disk, and its `sdk/Sdk.props:14` imports `..\tools\Settings.props`; H the folder name is matched without case, as the NuGet SDK resolver does). Exact for that version, and it follows the slicing like any import. Risk: the output depends on whether the package was downloaded on this machine, so `generate --check` can differ between a developer machine and a clean CI runner. Reading more files outside the repository is covered by the security notes.
- **(c) A ready-to-paste `properties` suggestion** from `doctor` and `generate`. Deterministic. Risk, measured (O11): a global `RepoRoot` on dotnet/aspire lowers the misses from 1,370 to 1,051 but raises the extras from 92 to 430, and per-project properties such as `IsTestProject` cannot be expressed. Not recommended as a fix.
- **(d) An opt-in exact mode** that runs MSBuild's evaluation, as the oracle does. Accurate by definition. Risk: it needs a matching SDK, it is slower (about 1.3 s for 50 projects in the import-following research), it evaluates the repository's MSBuild code inside the product, and it is a different trust model. Deferred to its own change.

**Recommendation:** (b) as an opt-in config field, `"msbuildSdks": { "read": true, "packageFolder": "~/.nuget/packages" }` (off by default, folder default the NuGet default for the user), plus GEN009 in every case where an `Sdk` import names an SDK that `global.json` pins in `msbuild-sdks` and that is not read: "SDK 'Microsoft.DotNet.Arcade.Sdk' 10.0.0-beta.26515.1 is not read (option off, or not in the package folder); properties that it defines count as empty: RepoRoot, ...". The list of properties is the GEN007 names whose sites are reached from the project after that import. With the option off the output stays independent of the machine, and every Arcade-caused miss is named. H: on dotnet/extensions, dotnet/aspire and dotnet/arcade the option removes the Arcade-caused misses; T7 measures it.

## The oracle (G8)

- `read_solution_projects` keeps every entry whose path is a file in the repository and is not a URL or a solution folder, instead of the extension list, so `.ilproj`, `.msbuildproj`, `.sqlproj`, `.shproj` and others are evaluated like any MSBuild project. An entry that MSBuild cannot evaluate is reported in the oracle's `evaluationFailed`, as today.
- A union mode: `--union Configuration=Debug,Release --union Platform=AnyCPU` evaluates each combination and unions the edges, recording which combination added each edge.

## Compatibility

- Closures can grow (new edges from frameworks, configurations, operating systems, SDK defaults, named lists, wildcard imports) and can shrink only where 0.2.0 kept an item under a condition that is now decided false (O4: `Plain`). Such a shrink removes only an extra that 0.2.0 reported as GEN006. The changelog says so first.
- The JSON report gains `evidence` keys and the findings GEN008 to GEN010. `details` and the `.slnf` format do not change.

## Open points (U)

- The 30-repository corpus, the collector and the "unexplained misses" metric are in the `benchmark-statistics` change, whose committed revision 2 defines five repositories. Until it is revised, T0 uses the probe repositories.
- Thirteen dotnet/winforms misses and 73 dotnet/extensions misses with `RepoRoot` set (71 to generator projects, 2 to analyzer projects) have no known cause (task R1). M: the plain shape of `Generators.props` (an import through `$(MSBuildThisFileDirectory)\eng\...`, an item group under a property that the project body sets, a reference through `\..\..\`) works in 0.2.0 on a hand-made repository (`accuracy-probe/g11`), so the backslash path is not the cause.
- Whether a solution build passes `Configuration` and `Platform` as global properties in every case that matters (T0 checks it with the oracle).
- Whether `operatingSystems` is worth a config field, or the union should be fixed.
- Whether web site entries may appear in a filter.
