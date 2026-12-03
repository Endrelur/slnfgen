# R1 notes: causes of the unexplained misses (dotnet/winforms, dotnet/extensions)

Copied into the change folder for revision 2 of the design. Edited only to remove machine paths (the harness, the copies and the repros stay in the scratch folder of the machine that ran R1 and are not committed) and to update one citation; the findings are unchanged. File and line citations are relative to each repository's root.

Read-only. The repositories were copied with `git archive HEAD` into a scratch folder (dotnet/winforms, and dotnet/extensions with the probe's sandbox `all-projects.slnx`). slnfgen 0.2.0 and the oracle (`scripts/msbuild_closure.py`, MSBuild 18.12.2, SDK 11.0.100) ran on those copies with the `env -i` environment of the design. A small harness ran both and compared the closures; the three repros `r1-tfm`, `r2-itemlist` and `r3-arcade` are described below (design O12, O13 and O14).

Labels: G1 target frameworks (T1), G4 SDK properties (T8), G9 named item lists (T7). See `design.md` in this folder.

## Summary

| Set | Pairs | Cause | Task |
|---|---|---|---|
| winforms, all starts, with or without RepoRoot | 13 | W-A (G1) 2 pairs alone; W-B (G4 + G1) 11 pairs | T1 + T8 |
| extensions, RepoRoot set | 120 = 51 AotCompat (settled, G9) + 67 generator + 2 analyzer | E-A (G9): `ProjectReference Include="@(AnalyzerReference)"` | T7 (extend) |

Reproduced with slnfgen 0.2.0 counts: winforms 13 missed, 71 extra, identical with and without `RepoRoot`; extensions 143 missed without `RepoRoot`, 120 with it, 0 extra. Totals equal the brief.

Correction to the design: its extensions hypothesis (H: "a target-framework property or the Arcade SDK") is refuted. The generator edges come from `eng/MSBuild/Analyzers.targets:75`, not from `Generators.props`.

## W-A: the target-framework condition (G1)

- Files and lines (winforms, repo-relative):
  - `src/test/integration/DesignSurface/DemoConsole/DemoConsole.csproj:52-58`, `<ItemGroup Condition="'$(TargetFramework)' == '$(NetCurrent)-windows'">` with five `ProjectReference`s. 9 pairs.
  - `src/System.Drawing.Common/src/System.Drawing.Common.csproj:4` `TargetFrameworks` = `$(NetCurrent);$(NetPrevious);$(NetMinimum);netstandard2.0;$(NetFrameworkMinimum)`; `:41` `<ItemGroup Condition="'$(TargetFrameworkIdentifier)' == '.NETCoreApp'">` with references at `:51` and `:57`. 2 pairs (W-A and W-B).
  - `src/System.Private.Windows.Core/tests/System.Private.Windows.Core.Tests/...Tests.csproj:5` `TargetFrameworks` = `$(NetCurrent)-windows7.0;net481`; `:45` `<ProjectReference Condition="'$(TargetFramework)' == 'net481'" Include="..\..\src\Microsoft.Private.Windows.Core.csproj" />`. 1 pair (`S.P.W.Core.Tests` start). Literal `net481`, so this needs only G1.
  - `src/test/unit/System.Windows.Forms/System.Windows.Forms.Tests.csproj:31` reaches `...Core.Tests` and then `:45` gives the 1 pair `Microsoft.Private.Windows.Core` (W-A only).
- Why slnfgen loses it: TFM is never a dimension. `PropertyPass.cs:401-423` (`DeriveTargetFramework`) derives identifier and version from `TargetFramework`, or from the first entry of `TargetFrameworks`, but `TargetFramework` itself is never set. A read of `$(TargetFramework)` goes to `TemplateExpander.cs:88-103` (`ValueOf`), which records an undefined property (GEN007) and returns the empty string. Relevance: `NameClosure.cs:60-67` adds `TargetFrameworks` only when the identifier or the version is read (revision 2 of the design corrects its earlier citation).
- Minimal repro `r1-tfm/` (`TargetFrameworks` `$(NetCurrent)-windows;net472`, `NetCurrent` in a plain `eng/Versions.props` read by `Directory.Build.props`, one reference under `'$(TargetFramework)' == '$(NetCurrent)-windows'`, one under `== 'net472'`): oracle `A, B, C`; slnfgen `A` only, GEN007 "Property 'TargetFramework' is not defined ... (line 5)". Cause: G1 alone, since `NetCurrent` is a plain file.
- Verified fix path (winforms, oracle `--property TargetFramework=X` vs slnfgen `properties` `TargetFramework=X`): `TargetFramework=net481` alone gives the 2 `Microsoft.Private.Windows.Core` pairs. With `NetCurrent` family and `TargetFramework` set to each of the four starts' values (`net12.0-windows`, `net12.0`, `net12.0-windows7.0`, `net481`), slnfgen equals the oracle except the G8 items (`Accessibility.ilproj`, `Accessibility-version.csproj`, `BuildAssist.msbuildproj`).
- Caveat (H): with `NetCurrent` undefined, enumeration would produce `-windows`, which matches `'$(NetCurrent)-windows'` by accident (DemoConsole comes out right). Do not enumerate a framework entry that contains an undefined property; see the proposed scenario below.

## W-B: `NetCurrent`, `NetPrevious`, `NetMinimum`, `NetFrameworkMinimum` come from Arcade (G4)

- Defined outside the repository: Arcade 12.0.0-beta.26578.109 (the version in `global.json` `msbuild-sdks`), `sdk/Sdk.props:21` imports `$(ArcadeSdkDir)TargetFrameworkDefaults.props`, which sets `NetCurrent`=net12.0 (`:17`), `NetPrevious`=net11.0 (`:22`), `NetMinimum`=net10.0 (`:27`), `NetFrameworkMinimum`=net462 (`:34`). The repo defines none of them (`grep` of the repository, `.props`/`.targets`/`.json`: none). The package is in the probe's NuGet folder (`microsoft.dotnet.arcade.sdk/12.0.0-beta.26578.109`).
- Read chain: `winforms/Directory.Build.props:3` `<Import Project="Sdk.props" Sdk="Microsoft.DotNet.Arcade.Sdk" />`. `DocumentParser.cs:359` (`SdkKindOf`) maps `Sdk.props` to `ImportKind.CommonProps`; `PropertyPass.cs:122` treats CommonProps as the trigger, and the Directory.Build.props trigger is already done (`PropertyPass.cs:200-203`), so the Arcade props body is never read. GEN007 names the properties (`NetCurrent`, `NetPrevious`, `NetMinimum`, `NetFrameworkMinimum`, `RepositoryEngineeringDir`, `IsTestProject`, ...).
- Minimal repro `r3-arcade/` (`global.json` pins the Arcade SDK, `Directory.Build.props` imports its `Sdk.props`, `A.csproj` references `B` under `'$(NetCurrent)' == 'net12.0'`): oracle `A, B`; slnfgen `A`, GEN007 "Property 'NetCurrent' is not defined ... (line 3)". With `properties` `NetCurrent=net12.0`, slnfgen gives `A, B`.
- Pairs: 11 (9 DemoConsole + 2 Drawing.Common), W-A and W-B together. Winforms with the Arcade TFM family and W-A both set: equal to the oracle (table above).

## E-A: `@(AnalyzerReference)` in a ProjectReference Include (G9)

- Defined: `eng/MSBuild/Analyzers.targets:75-81`:
  `<ProjectReference Include="@(AnalyzerReference)" SkipGetTargetFrameworkProperties="true" UndefineProperties="TargetFramework" ReferenceOutputAssembly="false" PrivateAssets="all" Condition="'$(BuildingSlnForDocs)' != 'true'" BuildReference="$(BuildAnalyzerReferences)" />`.
  Imported for every project by `Directory.Build.targets:4`.
- The items are declared in the library csproj, not in Analyzers.targets. Examples: `src/Libraries/Microsoft.Extensions.Telemetry.Abstractions/...csproj:34-35` (Gen.Logging, Gen.Metrics), `src/Libraries/Microsoft.Extensions.AmbientMetadata.Build/...csproj:38` (Gen.BuildMetadata), `src/Libraries/Microsoft.Extensions.Options.Contextual/...csproj:25` (Gen.ContextualOptions), `src/Packages/Microsoft.Extensions.AuditReports/...csproj:18` (Gen.MetadataExtractor).
- Why slnfgen loses it: `TemplateParser.cs:19` (`ItemListReason` "item lists are not evaluated") and `ItemPass.cs:254` (`ReportUndecidedInclude`, "the Include is not decided ... the reference is not followed"). Probe finding: `GEN006 'eng/MSBuild/Analyzers.targets' line 75`.
- Oracle check: for all 67 generator pairs (non-AotCompat), the edge into the missed target is defined by `eng/MSBuild/Analyzers.targets`, from a closure member (in slnfgen's closure). Starts with a frontier through this edge: Telemetry.Abstractions (49 starts), AmbientMetadata.Build (2), Options.Contextual (1), AuditReports (1).
- The 2 analyzer pairs (AuditReports to `Microsoft.Analyzers.Extra`, `Microsoft.Analyzers.Local`) are downstream: the edge AuditReports to Gen.MetadataExtractor is lost, so Gen.MetadataExtractor's edges to Extra and Local, defined in `eng/MSBuild/Analyzers.props:30-31` (imported by `Directory.Build.props:126`), are never reached. Gen.MetadataExtractor as a start has no misses (oracle edges match).
- Minimal repro `r2-itemlist/`: `Directory.Build.targets` imports an `Analyzers.targets` with `<ProjectReference Include="@(AnalyzerReference)" ReferenceOutputAssembly="false" />`; `src/Lib/Lib.csproj` has `<AnalyzerReference Include="..\Gen\Gen.csproj" />`. Oracle `Gen, Lib`; slnfgen `Lib` only, GEN006 "In 'eng/MSBuild/Analyzers.targets' line 3: the Include is not decided: item lists are not evaluated; the reference is not followed."
- The 47 AotCompat pairs (settled, G9) are counted by target directory: 47 to `src/Libraries`, 4 to `src/Generators` (those 4 are part of the 51 AotCompat start pairs). The brief's 71 generator figure counts these 4 too.
- Generators.props does not cause the misses: its items are under `UseLoggingGenerator`, `UseMetricsGenerator`, ... (`Generators.props:2-15`), which the oracle does not set.
- Note: without `RepoRoot`, extensions has 92 non-AotCompat misses (19 Libraries, 69 generators, 4 analyzers). Not analysed; they depend on `RepoRoot`.

## Mapping and proposals

- W-B (11 winforms pairs) is T8 (G4). With the default (option off), GEN009 only, so these 11 pairs stay missed unless the opt-in reader is on or the values are configured. The package folder on this machine has the pinned version.
- W-A (13 pairs total, incl. the 11 above) is T1 (G1).
- E-A (67 + 2 extensions pairs) is T7 (G9). T7 covers `ProjectReference Include="@(Name)"`, but not yet the cross-file case: items of another type (`AnalyzerReference`) declared in the project body and read by an imported `.targets`. Proposed scenario for T7:
  "A `ProjectReference Include="@(AnalyzerReference)"` in a target file imported by Directory.Build.targets follows the `AnalyzerReference` items that the project body declares, with relative paths `..\\Gen\\Gen.csproj`; the referenced project is in the closure (GEN006 not reported for that Include)."
- Proposed T1 scenario (new, H): "A `TargetFrameworks` entry that contains an undefined property (`$(NetCurrent)-windows` with `NetCurrent` undefined) is not enumerated as a `TargetFramework` value; the dimension is not enumerated for that entry and GEN007 names the property."
- The design open point "Thirteen dotnet/winforms misses and 73 dotnet/extensions misses have no known cause" can be closed with this note.

## Not done

- No fix in the product, no repo change.
- The winforms 71 extras (G8) are not analysed here.
- The 12 vs 10 DemoConsole count with `TargetFramework=-windows` is 2 G8 extras, so the `-windows` value gives the right members (H is harmless here).
