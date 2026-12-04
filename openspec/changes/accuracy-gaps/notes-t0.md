# T0 notes: union oracle, first-statement check, dimension counts

Status: part 1 (oracle union mode) is committed. Part 2 (first statement) and part 3 (counts) are done as described below.
Not done: the T0 baseline table from the corpus collector (0.2.0 and union oracle). It is outside the three parts asked for in this task.

## 1. Oracle union mode

- `scripts/msbuild_closure.py --union NAME=V1,V2` (repeatable; scenario 66). It evaluates every combination of the values
  and unions the edges. A referenced project is evaluated under the union values of the referencing evaluation.
- Output (union mode only): each edge has `"combinations"`, the sorted `NAME=VALUE` labels of the evaluations that added it,
  with `TargetFramework` last for an inner evaluation. `tool.union` lists the specs (`[]` without `--union`).
- Usage errors, exit 2, before any evaluation: bad syntax, empty or repeated value, `TargetFramework`, a name also set by
  `--property`, a name given twice, more than 64 combinations.
- Tests (`scripts/tests/test-msbuild-closure.sh`): `..._union_sees_configuration_from_the_first_statement` (the O2 shape),
  `..._union_varies_platform_and_target_frameworks`, `..._union_usage_errors_exit_2`. The first two were red (argparse rejected
  `--union`) before the change.
- `bash scripts/tests/run.sh`: 130 passed, 0 failed, 0 skipped (127 before; the brief said 122). shellcheck on `scripts/*.sh`
  and `scripts/tests/*.sh`: clean.

## 2. Does a solution build see `Configuration` from the first statement?

**Yes**, for the shape tested (Debug|AnyCPU, Release, classic `.sln` and `.slnx`). The design's assumption in "The reference
evaluation" holds.

Repository: the O2 shape (`accuracy-probe/g2`) with one change: the first statement of `Directory.Build.props` is
`<PropertyGroup><FirstStatementConfiguration>$(Configuration)</FirstStatementConfiguration></PropertyGroup>`. A probe target
in `Directory.Build.targets`, run on every project, prints the properties and the references:

```xml
<Target Name="SlnfgenProbe">
  <Message Importance="high" Text="PROBE project=$(MSBuildProjectName) Configuration=[$(Configuration)] Platform=[$(Platform)] FirstStatement=[$(FirstStatementConfiguration)] SeenInProps=[$(SeenInProps)]" />
  <Message Importance="high" Text="REF $(MSBuildProjectName) -> %(ProjectReference.Identity)" Condition="'@(ProjectReference)' != ''" />
</Target>
```

Commands and the lines of interest (paths shortened):

```
$ dotnet msbuild all.slnx -nologo -t:SlnfgenProbe -v:n
PROBE project=A Configuration=[Debug] Platform=[AnyCPU] FirstStatement=[Debug] SeenInProps=[true]
REF A -> Analyzers/Analyzers.csproj
REF A -> PropsSeen/PropsSeen.csproj
$ dotnet msbuild all.slnx -nologo -t:SlnfgenProbe -v:n -p:Configuration=Release
PROBE project=A Configuration=[Release] Platform=[AnyCPU] FirstStatement=[Release] SeenInProps=[]
REF A -> RelOnly/RelOnly.csproj
$ dotnet msbuild all.sln -nologo -t:SlnfgenProbe -v:n        # classic .sln, hand-made, same projects
PROBE project=A Configuration=[Debug] Platform=[AnyCPU] FirstStatement=[Debug] SeenInProps=[true]
REF A -> Analyzers/Analyzers.csproj
REF A -> PropsSeen/PropsSeen.csproj
$ dotnet build all.sln -nologo -t:SlnfgenProbe -v:n          # same result
```

A project evaluated on its own, without the solution's global properties:

```
$ dotnet msbuild A/A.csproj -getItem:ProjectReference                    -> Analyzers only
$ dotnet msbuild A/A.csproj -getItem:ProjectReference -p:Configuration=Debug -> Analyzers, PropsSeen
```

Oracle (`scripts/msbuild_closure.py --repo <copy> --solution all.slnx --start A`), closure of A:

| Evaluation | Closure of A |
|---|---|
| `dotnet msbuild all.slnx` (solution build, Debug) | A, Analyzers, PropsSeen |
| `dotnet msbuild all.slnx -p:Configuration=Release` | A, RelOnly |
| oracle, no option (SDK default, what a project sees alone) | A, Analyzers |
| oracle `--property Configuration=Debug` | A, Analyzers, PropsSeen |
| oracle `--property Configuration=Release` | A, RelOnly |
| oracle `--union Configuration=Debug,Release` | A, Analyzers, PropsSeen, RelOnly (edges: Analyzers and PropsSeen `combinations: [Configuration=Debug]`, RelOnly `[Configuration=Release]`) |

Reading: a solution build passes `Configuration` and `Platform` as global properties, so `Directory.Build.props` sees `Debug`
from its first statement. Each solution build equals the oracle with that one value, and the union of the two is the
union mode. The default oracle (no `--union`) is the SDK-default evaluation and is not what a solution build does.

Not checked: other `Platform` values, solutions with custom configuration names, `.slnf` files, and a Platform read in the
first statement.

## 3. Dimension counts (diagnostic build, not committed)

Method. A scratch copy of `git archive HEAD` (commit a7e9234, product code = 0.2.0) with an additive probe, not in this
worktree. The probe records, at the final pass of each project, the slice's reads and the exact values. For the operating
system the probe answers from an environment variable (`SLNFGEN_DIAG_OS`), so the same evaluator runs three times. Two small
shims, diagnostic only: `OSPlatform::X` is read as a literal (the parser rejects it, `TemplateParser.cs:210`), and an extra
accessor on `ProjectScope`. The 42 solutions (3 fixtures: `sdk.slnx`, `Roslyn.slnx`, `AspNetCore.slnx`; 39 corpus solutions
from `probe.json`) were each run with one filter that lists every solution project with `withDependencies: true`.

Check: the `.slnf` of the no-OS diagnostic run equals 0.2.0's byte for byte on 42 of 42. This is weak: a filter that lists
every project hides per-project closure changes. The OS runs are also 42 of 42 identical for the same reason.

Definitions used for the counts (design, "Dimensions" and "Budget"):
- Reads on the slice: `Configuration`, `Platform`, `OS` and `TargetFramework` (or its identifier or version) are relevant names
  of the slice, or a kept statement of the body reads them, or a kept statement calls an operating-system or target-framework
  function.
- Values from the full evaluation of the project's tree (exact): `Configurations` (default `Debug;Release`), `Platforms`
  (default `AnyCPU`), `TargetFrameworks` (used when `TargetFramework` is empty).
- Combinations: sum over the operating systems that the slice reads (3, each with its own framework list), or the Linux value
  alone when it does not read the OS, of `configurations x platforms x (entries + 1)` when `TargetFramework` is read and empty,
  else 1 for that factor.
- Projects with no dimension input: the slice reads none of the four.

Table (42 solutions; 3492 solution projects evaluated, none missing; generated from the data):

| Repository | Solution projects | No dimension (slice) | TF / Cfg / Plat / OS reads (slice) | min | median | p95 | max | over 64 | max project | TF value unknown |
|---|---|---|---|---|---|---|---|---|---|---|
| sdk | 193 | 158 | 30 / 1 / 0 / 4 | 1 | 1 | 3 | 3 | 0 | test/sdk-tasks.Tests/sdk-tasks.Tests.csproj (3) | 0 |
| roslyn | 355 | 291 | 61 / 5 / 0 / 4 | 1 | 1 | 3 | 12 | 0 | src/Razor/src/Razor/src/Microsoft.CodeAnalysis.Razor.Workspaces/Microsoft.CodeAnalysis.Razor.Workspaces.csproj (12) | 0 |
| aspnetcore | 605 | 4 | 594 / 8 / 7 / 6 | 1 | 1 | 3 | 6 | 0 | src/FileProviders/Embedded/src/Microsoft.Extensions.FileProviders.Embedded.csproj (6) | 513 |
| NuGet__NuGet.Client | 95 | 69 | 26 / 0 / 0 / 0 | 1 | 1 | 3 | 3 | 0 | test/TestUtilities/Test.Utility/Test.Utility.csproj (3) | 0 |
| dotnet__BenchmarkDotNet | 30 | 25 | 4 / 1 / 0 / 2 | 1 | 1 | 6 | 6 | 0 | tests/BenchmarkDotNet.Tests/BenchmarkDotNet.Tests.csproj (6) | 0 |
| dotnet__arcade | 75 | 70 | 3 / 2 / 0 / 0 | 1 | 1 | 1 | 2 | 0 | src/Microsoft.DotNet.XUnitExtensions/src/Microsoft.DotNet.XUnitExtensions.csproj (2) | 0 |
| dotnet__aspire | 471 | 444 | 26 / 1 / 0 / 0 | 1 | 1 | 1 | 2 | 0 | src/Aspire.Cli/Aspire.Cli.csproj (2) | 0 |
| dotnet__command-line-api | 7 | 5 | 2 / 0 / 0 / 0 | 1 | 1 | 2 | 2 | 0 | src/System.CommandLine/System.CommandLine.csproj (2) | 0 |
| dotnet__docfx | 37 | 35 | 2 / 0 / 0 / 0 | 1 | 1 | 3 | 3 | 0 | src/Docfx.Dotnet/Docfx.Dotnet.csproj (3) | 0 |
| dotnet__efcore | 59 | 56 | 2 / 0 / 0 / 1 | 1 | 1 | 1 | 3 | 0 | test/EFCore.AspNet.Specification.Tests/EFCore.AspNet.Specification.Tests.csproj (3) | 0 |
| dotnet__fsharp | 68 | 0 | 68 / 68 / 0 / 10 | 2 | 2 | 18 | 27 | 0 | src/fsi/fsiProject/fsi.fsproj (27) | 0 |
| dotnet__machinelearning | 83 | 59 | 5 / 0 / 0 / 21 | 1 | 1 | 3 | 9 | 0 | test/Microsoft.ML.CpuMath.UnitTests/Microsoft.ML.CpuMath.UnitTests.csproj (9) | 0 |
| dotnet__msbuild | 39 | 1 | 38 / 0 / 0 / 1 | 1 | 2 | 5 | 7 | 0 | src/Tasks.UnitTests/Microsoft.Build.Tasks.UnitTests.csproj (7) | 0 |
| dotnet__orleans | 169 | 166 | 1 / 2 / 0 / 0 | 1 | 1 | 1 | 4 | 0 | src/Orleans.Serialization/Orleans.Serialization.csproj (4) | 0 |
| dotnet__reactive | 14 | 7 | 6 / 1 / 1 / 0 | 1 | 1.5 | 8 | 8 | 0 | Rx.NET/Source/tests/Tests.System.Reactive/Tests.System.Reactive.csproj (8) | 0 |
| dotnet__winforms | 55 | 46 | 5 / 2 / 0 / 2 | 1 | 1 | 3 | 3 | 0 | src/test/integration/DesignSurface/DemoConsole/DemoConsole.csproj (3) | 0 |
| dotnet__wpf | 102 | 100 | 1 / 1 / 0 / 0 | 1 | 1 | 1 | 2 | 0 | src/Microsoft.DotNet.Wpf/redist/VCRuntime/VCRuntime.vcxproj (2) | 0 |
| dotnet__yarp | 33 | 33 | 0 / 0 / 0 / 0 | 1 | 1 | 1 | 1 | 0 | testassets/TestServer/TestServer.csproj (1) | 0 |
| App-vNext__Polly | 15 | 8 | 7 / 0 / 0 / 0 | 1 | 1 | 7 | 7 | 0 | src/Polly/Polly.csproj (7) | 0 |
| AutoMapper__AutoMapper | 6 | 5 | 1 / 0 / 0 / 0 | 1 | 1 | 4 | 4 | 0 | src/AutoMapper/AutoMapper.csproj (4) | 0 |
| AvaloniaUI__Avalonia | 102 | 71 | 31 / 0 / 0 / 0 | 1 | 1 | 3 | 4 | 0 | src/Browser/Avalonia.Browser/Avalonia.Browser.csproj (4) | 0 |
| Azure__azure-functions-host | 24 | 24 | 0 / 0 / 0 / 0 | 1 | 1 | 1 | 1 | 0 | test/WebJobs.Script.Tests/WebJobs.Script.Tests.csproj (1) | 0 |
| bitwarden__server | 89 | 89 | 0 / 0 / 0 / 0 | 1 | 1 | 1 | 1 | 0 | util/SqliteMigrations/SqliteMigrations.csproj (1) | 0 |
| DapperLib__Dapper | 10 | 3 | 7 / 0 / 0 / 0 | 1 | 4 | 5 | 5 | 0 | Dapper/Dapper.csproj (5) | 0 |
| FluentValidation__FluentValidation | 4 | 4 | 0 / 0 / 0 / 0 | 1 | 1 | 1 | 1 | 0 | src/FluentValidation/FluentValidation.csproj (1) | 0 |
| grpc__grpc-dotnet | 41 | 27 | 14 / 0 / 0 / 0 | 1 | 1 | 6 | 7 | 0 | src/Grpc.Net.Client/Grpc.Net.Client.csproj (7) | 0 |
| HangfireIO__Hangfire | 10 | 4 | 6 / 0 / 0 / 0 | 1 | 4.5 | 6 | 6 | 0 | src/Hangfire.NetCore/Hangfire.NetCore.csproj (6) | 0 |
| JamesNK__Newtonsoft.Json | 4 | 3 | 1 / 0 / 0 / 0 | 1 | 1 | 7 | 7 | 0 | Src/Newtonsoft.Json.Tests/Newtonsoft.Json.Tests.csproj (7) | 0 |
| jellyfin__jellyfin | 41 | 0 | 0 / 41 / 0 / 0 | 2 | 2 | 2 | 2 | 0 | tests/Jellyfin.XbmcMetadata.Tests/Jellyfin.XbmcMetadata.Tests.csproj (2) | 0 |
| microsoft__kiota | 6 | 6 | 0 / 0 / 0 / 0 | 1 | 1 | 1 | 1 | 0 | tests/Kiota.Tests/Kiota.Tests.csproj (1) | 0 |
| microsoft__semantic-kernel | 114 | 105 | 8 / 1 / 0 / 0 | 1 | 1 | 4 | 4 | 0 | dotnet/src/Plugins/Plugins.StructuredData.EntityFramework/Plugins.StructuredData.EntityFramework.csproj (4) | 0 |
| mono__SkiaSharp | 44 | 35 | 9 / 0 / 0 / 0 | 1 | 1 | 5 | 10 | 0 | binding/SkiaSharp/SkiaSharp.csproj (10) | 0 |
| NLog__NLog | 15 | 9 | 6 / 0 / 0 / 0 | 1 | 1 | 6 | 6 | 0 | src/NLog.Targets.AtomicFile/NLog.Targets.AtomicFile.csproj (6) | 0 |
| nunit__nunit | 14 | 9 | 5 / 0 / 0 / 1 | 1 | 1 | 7 | 7 | 0 | src/NUnitFramework/windows-tests/windows-tests.csproj (7) | 0 |
| OrchardCMS__OrchardCore | 259 | 257 | 0 / 2 / 0 / 0 | 1 | 1 | 1 | 2 | 0 | src/OrchardCore/OrchardCore.SourceGenerators/OrchardCore.SourceGenerators.csproj (2) | 0 |
| PowerShell__PowerShell | 15 | 15 | 0 / 0 / 0 / 0 | 1 | 1 | 1 | 1 | 0 | test/xUnit/xUnit.tests.csproj (1) | 0 |
| ppy__osu | 34 | 34 | 0 / 0 / 0 / 0 | 1 | 1 | 1 | 1 | 0 | osu.iOS/osu.iOS.csproj (1) | 0 |
| ppy__osu-framework | 25 | 25 | 0 / 0 / 0 / 0 | 1 | 1 | 1 | 1 | 0 | osu.Framework/osu.Framework.csproj (1) | 0 |
| serilog__serilog | 16 | 14 | 2 / 0 / 0 / 0 | 1 | 1 | 6 | 6 | 0 | src/Serilog/Serilog.csproj (6) | 0 |
| StackExchange__StackExchange.Redis | 23 | 20 | 3 / 2 / 0 / 0 | 1 | 1 | 12 | 12 | 0 | src/StackExchange.Redis/StackExchange.Redis.csproj (12) | 0 |
| umbraco__Umbraco-CMS | 32 | 32 | 0 / 0 / 0 / 0 | 1 | 1 | 1 | 1 | 0 | tools/Umbraco.JsonSchema/Umbraco.JsonSchema.csproj (1) | 0 |
| xunit__xunit | 59 | 53 | 6 / 0 / 0 / 0 | 1 | 1 | 3 | 3 | 0 | src/xunit.v3.runner.utility/xunit.v3.runner.utility.csproj (3) | 0 |

Totals over the 42 solutions: 3492 solution projects evaluated; 2421 with no dimension input on the slice (69.3%).

Reading the table:
- The limit of 64 holds for every project whose framework list the evaluator can read: the largest is 27
  (`src/fsi/fsiProject/fsi.fsproj`, F#). No project exceeds 64.
- 2421 of 3492 projects (69.3%) read no dimension on the slice; by the design's rule they stay at one evaluation. The
  whole-solution check (above) does not test this per project.
- Counts that are not determined (not in the 64 test):
  - aspnetcore: 513 projects read `TargetFramework`, and the evaluator reports it unknown ("TargetFramework is not set in the
    files that are read"). Their value is set from `DefaultNetCoreTargetFramework` in `eng/Versions.props:59` (`net12.0`), so
    the count of 1 is right if that value is single, but the closure of these projects is not verified. Not diagnosed further.
  - SkiaSharp `binding/SkiaSharp/SkiaSharp.csproj`: its framework list is `$(AllTargetFrameworks)` from
    `source/SkiaSharp.Build.props`, which depends on the operating system through `IsWindows` and `IsLinux`. Those reads are in
    a property chain that the slice cuts, so the count is Linux only: 9 frameworks, 10 evaluations (the table's max of 10). On
    Windows and macOS the list is unknown ("the condition is not in the supported grammar", the `or (` defect, O4), so the true
    count is not determined. The design's example, "three operating systems times its framework list", cannot be counted yet.
  - Tried and discarded: a raw-text upper bound (every file of the tree). It counts dimension words in comments and in
    statements the slice cuts (for example msbuild's `Microsoft.Build.Framework`, which reads `IsOSPlatform` in a cut
    property, gives 72). It is not a usable bound.

## 4. Findings for the lead (not edited into the spec or design)

1. `[System.Runtime.InteropServices.OSPlatform]::Windows` (inside `RuntimeInformation::IsOSPlatform(...)`) is rejected at parse
   time (`TemplateParser.cs:210`, "is not a supported function"). G3 lists `RuntimeInformation::IsOSPlatform` but not this
   argument form. SkiaSharp and every `IsOSPlatform(OSPlatform::X)` need it.
2. The slice does not keep the definitions of `TargetFrameworks` when `TargetFramework` is read, so the framework list is
   never computed (SkiaSharp, and every `$(TargetFramework)`-only project in a multi-target shape). The design's "Order and
   nesting" item 3 assumes the list is available. Proposal: `TargetFrameworks`, `Configurations` and `Platforms` become
   relevant names when their dimension is enumerated (with their reads closed). Then the operating-system reads of the list's
   chain are on the slice, and the SkiaSharp count changes. Recheck after T1.
3. `MSBuild::IsTargetFrameworkCompatible` is unsupported (it makes the list of SkiaSharp.Views.Uno.WinUI unknown and appears in
   the aspnetcore reads). G7 counts it; it must be in G3.
4. The tokenizer defect (O4) also makes the SkiaSharp list unknown on Windows and macOS. It matters for the count, not only for
   the closure.
5. Budget (design): keep 64. The product form over-counts when the list depends on the operating system; the exact form is
   the sum over operating systems (as the design's order item 4 implies). Revise the count only after items 2 and 3 are fixed,
   because the unknown lists are the only case where the limit is not measured.

## 5. Not verified and left

- The T0 baseline table (collector, 0.2.0 and union oracle) on the corpus. Not run.
- The union oracle on the full corpus; only the hand-made O2 shape and the script tests.
- The counts for the 513 aspnetcore projects and for SkiaSharp on Windows and macOS.
- Probe repositories without a clone or skipped by the probe (`dotnet/maui`, `dotnet/runtime`, `dotnet/Silk.NET`,
  `dotnet/dotnet-api-docs`, `abpframework/abp`, `Azure/azure-sdk-for-net`) are not in the 42 solutions.
- Diagnostic code and logs are under `~/.hermes/profiles/sir-codealot/cache/scratch/t0/` (not committed): `diag/` (the probe
  copy), `count.py` (runner), `driver.py`, `analyse3.py`, `make_table.py`, `table-rows.json`, `runs/`.
