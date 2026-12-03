<!-- statistics:begin timing-chart -->
![Median time per timed repository, latest run 0.2.0.](img/timing.svg)
<!-- statistics:end timing-chart -->

<!-- statistics:begin timing-table -->
Source: `runs[].results[].timing` in `docs/data/statistics.json`: `medianMs`, `minMs`, `maxMs` and `runs` for each mode, for every run that holds timing.

| Run | Repository | Projects | Mode | Median (ms) | Min (ms) | Max (ms) | Runs |
| :--- | :--- | ---: | :--- | ---: | ---: | ---: | ---: |
| 0.2.0 | aspnetcore | 605 | single | 334.8 | 329.1 | 347.0 | 7 |
| 0.2.0 | aspnetcore | 605 | parallelAuto | 237.1 | 219.3 | 256.5 | 7 |
| 0.2.0 | aspnetcore | 605 | parallel4 | 250.0 | 239.9 | 255.0 | 7 |
| 0.2.0 | garnet | 52 | single | 155.4 | 144.5 | 157.2 | 7 |
| 0.2.0 | garnet | 52 | parallelAuto | 146.6 | 140.7 | 148.8 | 7 |
| 0.2.0 | garnet | 52 | parallel4 | 154.2 | 147.7 | 156.0 | 7 |
| 0.2.0 | iot | 359 | single | 223.3 | 214.1 | 225.1 | 7 |
| 0.2.0 | iot | 359 | parallelAuto | 189.2 | 183.2 | 214.7 | 7 |
| 0.2.0 | iot | 359 | parallel4 | 195.8 | 184.9 | 208.4 | 7 |
| 0.2.0 | roslyn | 355 | single | 245.3 | 242.2 | 251.9 | 7 |
| 0.2.0 | roslyn | 355 | parallelAuto | 188.8 | 187.1 | 202.7 | 7 |
| 0.2.0 | roslyn | 355 | parallel4 | 206.9 | 198.0 | 210.0 | 7 |
| 0.2.0 | sdk | 193 | single | 198.5 | 189.3 | 207.3 | 7 |
| 0.2.0 | sdk | 193 | parallelAuto | 171.6 | 160.9 | 173.7 | 7 |
| 0.2.0 | sdk | 193 | parallel4 | 176.1 | 166.0 | 190.5 | 7 |
<!-- statistics:end timing-table -->

<!-- statistics:begin accuracy-recall-chart -->
![Recall per repository, latest run 0.2.0.](img/accuracy-recall.svg)
<!-- statistics:end accuracy-recall-chart -->

<!-- statistics:begin accuracy-unexplained-chart -->
![Unexplained misses per repository, latest run 0.2.0.](img/accuracy-unexplained.svg)
<!-- statistics:end accuracy-unexplained-chart -->

<!-- statistics:begin accuracy-complete-chart -->
![Share of complete filters per repository, latest run 0.2.0.](img/accuracy-complete.svg)
<!-- statistics:end accuracy-complete-chart -->

<!-- statistics:begin accuracy-table -->
Source: `runs[-1].results[].accuracy` in `docs/data/statistics.json`: each count is the sum over the valid samples of the latest run; the samples are in `samples`.

| Repository | Sampled | Valid | Ground truth | Found | Missed | Error extra | Platform extra | Scope extra | Recall | Complete share | Explained L1 | Explained L2 | Unexplained |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| arcade | 10 | 10 | 32 | 30 | 2 | 0 | 0 | 0 | 93.8% | 90.0% | 0 | 0 | 2 |
| aspire | 10 | 10 | 67 | 45 | 22 | 3 | 0 | 0 | 67.2% | 50.0% | 10 | 9 | 3 |
| aspnetcore | 10 | 9 | 181 | 176 | 5 | 0 | 0 | 1 | 97.2% | 55.6% | 2 | 0 | 3 |
| avalonia | 10 | 10 | 176 | 176 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| azure-functions-host | 10 | 10 | 37 | 37 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| bitwarden-server | 10 | 10 | 135 | 135 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| dapper | 10 | 10 | 20 | 18 | 2 | 0 | 0 | 0 | 90.0% | 80.0% | 0 | 2 | 0 |
| efcore | 10 | 10 | 77 | 77 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| extensions | 10 | 10 | 73 | 70 | 3 | 0 | 0 | 0 | 95.9% | 70.0% | 3 | 0 | 0 |
| fsharp | 10 | 10 | 28 | 28 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| garnet | 10 | 10 | 126 | 126 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| iot | 10 | 9 | 43 | 43 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| jellyfin | 10 | 10 | 90 | 80 | 10 | 0 | 0 | 0 | 88.9% | 0.0% | 0 | 10 | 0 |
| machinelearning | 10 | 10 | 166 | 166 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| msbuild | 10 | 10 | 66 | 66 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| newtonsoft-json | 4 | 4 | 8 | 8 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| nuget-client | 10 | 10 | 175 | 173 | 2 | 0 | 0 | 0 | 98.9% | 90.0% | 0 | 2 | 0 |
| nunit | 10 | 10 | 37 | 37 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| orchardcore | 10 | 10 | 179 | 179 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| orleans | 10 | 10 | 199 | 44 | 155 | 0 | 0 | 0 | 22.1% | 0.0% | 0 | 125 | 30 |
| osu | 10 | 10 | 36 | 36 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| powershell | 10 | 10 | 34 | 34 | 0 | 0 | 8 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| reactive | 10 | 9 | 32 | 30 | 2 | 0 | 0 | 0 | 93.8% | 88.9% | 0 | 2 | 0 |
| roslyn | 10 | 10 | 89 | 88 | 1 | 0 | 0 | 0 | 98.9% | 90.0% | 0 | 0 | 1 |
| sdk | 10 | 10 | 59 | 54 | 5 | 0 | 0 | 0 | 91.5% | 70.0% | 0 | 0 | 5 |
| semantic-kernel | 10 | 10 | 84 | 84 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| skiasharp | 10 | 10 | 29 | 24 | 5 | 0 | 0 | 0 | 82.8% | 60.0% | 0 | 5 | 0 |
| umbraco | 10 | 10 | 105 | 105 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
| winforms | 10 | 10 | 49 | 49 | 0 | 6 | 0 | 6 | 100.0% | 40.0% | 0 | 0 | 0 |
| xunit | 10 | 10 | 52 | 52 | 0 | 0 | 0 | 0 | 100.0% | 100.0% | 0 | 0 | 0 |
<!-- statistics:end accuracy-table -->

<!-- statistics:begin headline-table -->
Source: `runs[-1].results[].accuracy` in `docs/data/statistics.json`, summed over the repositories of the latest run.

| Measure | Value |
| :--- | ---: |
| Repositories | 30 |
| Valid samples | 291 |
| Ground-truth projects | 2484 |
| Found | 2270 |
| Missed | 214 |
| Recall (pooled) | 91.4% |
| Share of complete filters | 82.5% |
| Unexplained misses | 44 |
| Of which only level 3 would explain | 44 |
<!-- statistics:end headline-table -->

<!-- statistics:begin corpus-table -->
Source: `repositories[]` in `docs/data/statistics.json`, which holds the pins of `fixtures.json`.

| Name | Repository | Commit | Solution | Properties | Purposes | Projects | Note |
| :--- | :--- | :--- | :--- | :--- | :--- | ---: | :--- |
| sdk | dotnet/sdk | 52d793a9ac | sdk.slnx | none | integration, corpus, timing | 193 | Integration fixture and timed repository (the .NET SDK, Arcade-free solution). |
| roslyn | dotnet/roslyn | e164690274 | Roslyn.slnx | none | integration, corpus, timing | 355 | Integration fixture and timed repository (the Roslyn compiler). |
| aspnetcore | dotnet/aspnetcore | 1882df3d4c | AspNetCore.slnx | RepoRoot=. | integration, corpus, timing | 605 | Integration fixture and timed repository; RepoRoot is set as the pin always did. |
| iot | dotnet/iot | b9c9bb5ac2 | iot-all.slnx | none | corpus, timing | 359 | Timed repository with no single solution; the solution is generated in the checkout (scan repository). |
| garnet | microsoft/garnet | de481d1a45 | Garnet.slnx | none | corpus, timing | 52 | Timed repository (scan repository, microsoft/garnet). |
| jellyfin | jellyfin/jellyfin | 9514e36f7e | Jellyfin.slnx | none | corpus | 41 | Probe B: 40 misses, GEN007 for Configuration. |
| skiasharp | mono/SkiaSharp | 1c99fe3bf0 | source/SkiaSharpSource.slnx | none | corpus | 44 | Probe B: 25 misses, GEN007 for TargetFramework. |
| aspire | dotnet/aspire | 608cb2a68f | Aspire.slnx | none | corpus | 471 | Probe A: 14 misses and 1 extra; RepoRoot is not set, so its misses are explained misses. |
| orleans | dotnet/orleans | 8ff8c035fd | Orleans.slnx | none | corpus | 169 | Probe A: 19 misses with GEN007. |
| extensions | dotnet/extensions | c209c80ca2 | generated (make-solution.py) | none | corpus | 155 | Probe A: 51 misses in one start; no solution file, so the collector generates one and runs on a sandbox copy of the checkout in the cache. |
| arcade | dotnet/arcade | a41280025c | Arcade.slnx | none | corpus | 75 | Probe A: 2 misses with GEN006; Arcade and traversal SDK. |
| reactive | dotnet/reactive | d257d1b58f | Rx.NET/Source/System.Reactive.slnx | none | corpus | 14 | Probe A: 2 misses; 1 of 14 projects fails on Linux (UWP), so a sample with it is incomplete. |
| orchardcore | OrchardCMS/OrchardCore | 8abdc81f7f | OrchardCore.slnx | none | corpus | 259 | Probe B: 14 extras with GEN006. |
| powershell | PowerShell/PowerShell | a9cd0454d4 | PowerShell.sln | none | corpus | 15 | Probe B: 12 platform extras. |
| avalonia | AvaloniaUI/Avalonia | 91cc8647cc | Avalonia.slnx | none | corpus | 102 | Probe B: 1 extra with GEN006. |
| nunit | nunit/nunit | 7d4a5cdbf2 | nunit.slnx | none | corpus | 14 | Probe B: 8 platform extras. |
| dapper | DapperLib/Dapper | b5e17f95e1 | Dapper.slnx | none | corpus | 10 | Probe B: 2 misses with GEN007 for TargetFramework; a small solution. |
| umbraco | umbraco/Umbraco-CMS | 674423e46e | umbraco.sln | none | corpus | 32 | Probe B: 0 misses; slnfgen exits 4 on three IIS Express URL entries (GEN003). |
| machinelearning | dotnet/machinelearning | 5b72b4c0d1 | Microsoft.ML.sln | none | corpus | 83 | Probe A: 1 extra with GEN007. |
| winforms | dotnet/winforms | f602fad4cd | Winforms.sln | none | corpus | 55 | Probe A: 2 extras of a project type outside the universe (.ilproj). |
| semantic-kernel | microsoft/semantic-kernel | daed0790ae | dotnet/SK-dotnet.slnx | none | corpus | 114 | Probe B: 0 misses; 61 GEN006 findings (control). |
| azure-functions-host | Azure/azure-functions-host | 7623ca138b | WebJobs.Script.sln | none | corpus | 24 | Probe B: 0 misses; 1 GEN006 finding (control). |
| efcore | dotnet/efcore | eeaa064edd | EFCore.slnx | none | corpus | 59 | Probe A: 0 misses; global.json pins an SDK that is not installed here. |
| fsharp | dotnet/fsharp | e27037632c | VisualFSharp.slnx | none | corpus | 68 | Probe A: 0 diffs; F# control. |
| nuget-client | NuGet/NuGet.Client | 231467f041 | NuGet.sln | none | corpus | 95 | Probe A: 0 diffs (control). |
| msbuild | dotnet/msbuild | d5b24d4de3 | MSBuild.slnx | none | corpus | 39 | Probe A: 0 diffs (control). |
| bitwarden-server | bitwarden/server | fd2a02a195 | bitwarden-server.slnx | none | corpus | 89 | Probe B: 0 diffs (control). |
| osu | ppy/osu | 05a723265b | osu.sln | none | corpus | 34 | Probe B: 0 diffs (control). |
| newtonsoft-json | JamesNK/Newtonsoft.Json | 52fa3aef1f | Src/Newtonsoft.Json.slnx | none | corpus | 4 | Probe B: 0 diffs; 4 projects, so 4 samples. |
| xunit | xunit/xunit | 4d302f231c | xunit.slnx | none | corpus | 59 | Probe B: 0 diffs (control). |
<!-- statistics:end corpus-table -->
