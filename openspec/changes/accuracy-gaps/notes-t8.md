# T8 notes: SDKs from `msbuild-sdks` (G4)

## Plan (written before the code)

Flow: the parser keeps the SDK of each `Sdk` import (`Import Sdk="Name[/Version]"`, `Project Sdk="A;B/V"`, `<Sdk Name Version>`)
on the implicit Sdk.props / Sdk.targets imports. When the property pass meets such an import, `ProjectState.SdkFileOf` asks
the run's `SdkCatalog` (one per run): the version is the import's own, else the pin in the solution's `global.json`
`msbuild-sdks` (found upwards, read once per run through `BoundedFileReader`). No version: unchanged (Microsoft.NET.Sdk).
A version: with the option off, `SdkNotRead` (GEN009); with it on, `SdkPackageLocator` looks for
`<folder>/<id lowercased>/<version normalised>/sdk/Sdk.props|Sdk.targets`, one path at a time, and the file is followed as
an import (same reader, same limits); any refusal is GEN009 with the reason.

Files: Domain `UnresolvedReferenceKind.SdkNotRead`; Contracts `MSBuildSdksOption`, `SlnfGenConfig.MSBuildSdks`;
Infrastructure `Configuration/ConfigMSBuildSdks{Document,Mapper}.cs`, `Projects/Sdks/*` (catalog, locator, probe,
global.json pins, NuGet names), `Projects/Evaluation/{SdkReference,SdkImportFile}.cs`; Application
`ConfigPathResolver` (folder into evaluation), `SdkFindingAggregator` + `SolutionFindings.SdkNotRead` (GEN009);
`schema/slnfgen.schema.json` regenerated.

Cost: a project without a pinned SDK import pays one dictionary lookup per `Sdk` import (unpinned SDKs return at once);
`global.json` is read once per run and only when an `Sdk` import is met. With the option off nothing outside the repository
is looked at (tests pin this with a recording probe).

## GEN009

Warning, one per (SDK, version, reason) in a solution. Text: `SDK '<id>' <version> is not read: <reason>; the undefined
properties read after its import count as empty: <first 10 names>, and N more.` (all names in `details`). Reasons: `the
msbuildSdks option is off`, `this version was not found in the package folder`, `the package folder was not found`, `the
package folder is a symbolic link, which is not followed`, a link below the folder, `its name or version is not a plain
NuGet package id or version` (no version shown then), `the package folder is not a full path`. No reason names a path; an
SDK file that cannot be read is the GEN006 of an import outside the solution (path only).

## Scenario -> test

| Scenario | Test |
|---|---|
| 61 | `MSBuildSdkTests.OptionOff_ReportsTheSdkAndVersion_NamesTheUndefinedProperty_AndLooksAtNothingOutside`, `OptionOff_AnSdkThatNoFilePinsToAVersion_IsNotReported`, `ProjectSdkAttributeWithAVersion_IsReportedWhenOff_AndReadWhenOn`; `SdkFindingTests.Aggregator_*`, `SdkNotRead_*` |
| 62 | `MSBuildSdkTests.OptionOn_VersionPresent_FollowsSdkPropsAndItsImports_AndTheNameIsDefined`, `OptionOn_SdkTargetsOfThePinnedVersion_IsFollowedWhereItIsImported`, `OptionOn_SdkElementWithNameAndVersion_IsRead`, `OptionOn_PackageIdIsLowercasedAndVersionNormalised_AsNuGetLaysThemOut`, `OptionOn_WithoutAFolder_ReadsTheNuGetPackagesVariable`, `OptionOn_WithoutAFolderOrVariable_LooksBelowTheHomeFolder` |
| 63 | `MSBuildSdkTests.OptionOn_VersionAbsent_SaysTheVersionWasNotFound_AndNothingElseChanges` |
| 64 | `MSBuildSdksConfigTests.*` (wrong shape: exit 2 with the JSON path; blank folder; round trip), `ConfigSchemaFreshnessTests` |
| security | `MSBuildSdkHostileTests.*` (below), `MSBuildSdkTests.OptionOn_NothingInThePackageFolderIsWritten` |

## Security checklist (repository content names the SDK and version)

- Name: a plain NuGet id (letters, digits, `_`, words joined by single `.` or `-`, at most 100 characters); `..`, `/`, `\`,
  `C:x`, rooted paths are refused before any path is built (`NameThatIsNotAPlainPackageId_*`, `OverlongName_IsNotRead`).
- Version: an exact NuGet version only; ranges, `*`, separators, `..`, NUL and control characters are refused
  (`VersionThatIsNotAnExactVersion_*`). The id is lowercased and the version normalised as NuGet lays them out.
- Paths: each step below the folder (folder, id, version, sdk, file) is probed alone without following links; a link
  anywhere refuses the SDK (`PackageFolderThatIsALink_IsNotRead`, `LinkBelowThePackageFolder_IsNotRead` for version, sdk
  and file); the result is checked to stay below the folder; the folder is never listed.
- Files: read with the import reader: regular files only (`SdkPropsThatIsANamedPipe_IsNotOpened_AndTheRunFinishes`),
  10 MB limit (`SdkPropsLargerThanTheLimit_IsNotRead`); imports inside count toward depth, file and cycle limits
  (`ImportsInsideTheSdk_CountTowardTheDepthLimit`, `CyclicImportsInsideTheSdk_AreReportedOnce_AndTheRestIsRead`).
- Missing folder: GEN009 without its path (`MissingPackageFolder_IsReportedWithoutItsPath`).
- Nothing is written (`OptionOn_NothingInThePackageFolderIsWritten`), restored, downloaded or executed: no NuGet API, no
  process, no network in the code path.
- Off by default; `"msbuildSdks": { "read": true }` is explicit. Folder: `packageFolder`, else NUGET_PACKAGES, else
  `~/.nuget/packages`.

## Measured (2026-12-03, b1f7a4c Release publish = "old", ccc1874 Release publish = "off"/"on")

Equality, option off (`t3-eq/equal.py`): garnet 52, iot 345, aspnetcore 608, sdk 206, roslyn 399 per-project filters
and the garnet/iot/aspnetcore 10-filter samples: 0 differing .slnf. JSON findings: nothing removed; added only GEN009
(aspnetcore 3: Arcade 12.0.0-beta.26575.112, SharedFramework.Sdk, WixToolset.Sdk; iot 1; roslyn 2; sdk 4; garnet 0); other
fields differ only by output path.

Corpus, found/missed/extra pairs against oracles written by earlier tasks (no MSBuild run, so nothing restored): winforms
the T9 oracle (every entry, no union); arcade, efcore, machinelearning, extensions (probe-A sandbox, no `RepoRoot`) the
probe-A oracles; sdk, roslyn the T2 union oracles; aspire and the samples the T7 union oracles. Option on: `packageFolder`
= a scratch copy of the SDK packages already in the corpus oracle cache (Arcade versions, NoTargets, Traversal, MSTest.Sdk).

| Repository | Starts | old | off | on |
|---|---|---|---|---|
| dotnet/winforms | all 58 | 424/13/21 | 424/13/21 | 437/0/21 |
| dotnet/winforms | 10-start sample | 34/2/0 | 34/2/0 | 36/0/0 |
| dotnet/arcade | all 75 | 252/14/0 | 252/14/0 | 266/0/0 |
| dotnet/aspire | all 471 | 2189/1370/92 | 2189/1370/92 | 2588/971/93 |
| dotnet/extensions, no `RepoRoot` | all 155 | 1017/74/0 | 1017/74/0 | 1091/0/0 |
| dotnet/sdk | all 193 | 1179/285/55 | 1179/285/55 | 1464/0/55 |
| dotnet/roslyn | all 355 | 4469/0/0 | 4469/0/0 | 4469/0/45 |
| dotnet/efcore | all 59 | 448/0/0 | 448/0/0 | 448/0/0 |
| dotnet/machinelearning | all 83 | 1170/0/2 | 1170/0/2 | 1170/0/0 |
| orleans, jellyfin, SkiaSharp, OrchardCore, PowerShell, nunit, Avalonia, azure-functions-host | 10-start samples | 166/0/0, 90/0/0, 31/0/12, 193/0/0, 32/0/8, 31/0/0, 188/0/0, 19/0/0 | the same | the same |

Off closures equal old closures in every row. aspnetcore recall is not judged: its oracle evaluations fail without a build.

- Scenario 92 (measured): with the option off winforms misses 13 pairs: the 11 of the NetCurrent family (System.Drawing.Common
  to 2, DemoConsole to 9) and 2 to Accessibility.ilproj and its version project (seen since the T9 oracle). The 2 G1 pairs to
  System.Private.Windows.Core are found. GEN009 names Microsoft.DotNet.Arcade.Sdk 12.0.0-beta.26578.109; GEN007's details name
  NetCurrent, NetPrevious, NetMinimum and NetFrameworkMinimum.
- Scenario 93 (measured): with the option on and 12.0.0-beta.26578.109 in the folder, winforms has no missed pair (437/0/21);
  the 21 extras are those of old and off. GEN009 stays for Microsoft.NET.Sdk.IL and Microsoft.Build.NoTargets 3.6.0 (not in
  the folder).
- Scenario 65 (measured, not with the collector): arcade 14, aspire 399 and extensions (no `RepoRoot`) 74 missed pairs are
  found with the option on; with it off each repository has GEN009 for its Arcade version and GEN007. Per-pair attribution
  under scenario 5 was not run. aspire on: one more extra (OracleEndToEnd.ApiService to Aspire.Hosting.Integration.Analyzers):
  the newly found ConfigurationSchemaGenerator reference leads through the GEN006 item group at src/Directory.Build.targets:29
  (`StartsWith` not decided, items kept).
- roslyn on: 45 extras, all from the three DevDivVsix CompilersPackage starts, each reached through a GEN010 edge (windows only,
  `UsingToolVSSDK` from Arcade); the check found no extra outside a GEN010 edge's closure.
- Scenario 95 (measured on the probe-A sandbox): extensions without `RepoRoot` and the option off: 74 misses, with GEN009 for
  Arcade 10.0.0-beta.26515.1 and Aspire.AppHost.Sdk 13.0.0 and GEN007; per-pair attribution not run.

The collector (`scripts/collect-statistics.py`, feat/statistics-baseline) writes its own config with only `filters`,
`solution` and `properties` (lines 349-351), so it cannot run the option on as written; it was not run for T8.

aspnetcore single-worker guard (`AspNetCorePerformanceTests.GenerateRun_StaysWithinTheRecordedBudget`, in-process Debug,
three alternating cells, median of the cell medians): b1f7a4c 396.4 ms / 63.20 MB, fb6c186 402.4 ms / 63.41 MB; aspnetcore
pins Arcade, so it pays the global.json read and its GEN009 with the option off. Limits unchanged; the integration suite
passes (105 of 105).
