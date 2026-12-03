# Spec: benchmark and accuracy statistics

Revision 3 (2026-12-03). Status: awaiting approval; the corpus list is proposed and awaits the user's approval.

Changes from revision 3 (approved by the lead; the lead's decision, option A, after the first real collection stopped on
an unknown GEN006 wording in nine repositories): scenario 43 accepts two more GEN006 wordings, `Imported file '<X>' could
not be accessed: No such file or directory. ...` and `Imported file '<X>' could not be read. ...`, as import findings that
name a file which is missing or unreadable. Such a finding is run-level evidence only (level 3), never a level 1 or level 2
explanation, because the file it names is not on disk and so cannot be an oracle `definedBy` file. Each result of the data
file gets `unreadableImportFindings`, the count of these findings in the run. Any other unknown wording still refuses.
The level 3 bullet and the data-file list below follow this change.

Changes from revision 3, second amendment (approved by the lead; the lead decided the two points on the GEN007 list form and the
aspnetcore pin setting after the survey of all 30 repositories): scenario 43 accepts the GEN007 form `N properties are not
defined, so they count as empty: A, B, ..., and K more.`; the K hidden names cannot be matched, so a miss that a hidden name
might explain is not explained at level 2, and each result records `truncatedUndefinedProperties` (the sum of K over the run).
Scenario 53 (new) lets a pin in `fixtures.json` set `oracle.stubMissingImports`; the commit of the pin does not change. Scenario 38
is amended to match: the oracle receives `--stub-missing-imports` only for such a pin.

Changes from revision 3, third amendment (approved by the lead; the lead decided how the evidence rule of accuracy-gaps
scenario 5 relates to the levels): a run may be attributed by the `evidence` arrays of slnfgen 0.3.0 instead of by the
messages. The collector decides the mode per run, from the first GEN006, GEN007 or GEN010 finding of the run that has the
`evidence` key, refuses a mixed report with exit 2, and records the mode as `attribution` (`message` or `evidence`). A run
without the field is a message run, so the 0.2.0 run is unchanged. In an evidence run a miss is explained by the evidence
rule: level 1 when it names the defining file (or an unreadable project on the path), level 2 when it names a property-level
match (the project or a site of an undefined property). The level 3 bullet and the message rules of revision 3 are unchanged,
and so is the refusal of an unknown message wording. An evidence run adds `unexplainedExtras` to `accuracy` and
`unexplainedExtra` to each valid sample; a message run has neither. This settles the open point of the Explanation section
for GEN007 level 1: the evidence of slnfgen 0.3.0 gives the per-file statement. The schema stays version 2, because the new
fields are optional (scenarios 54 to 58).

How to read the revision marks: a scenario marked [kept] is unchanged from revision 2. [changed] means the scenario's text or check changed. [new] means it was added in revision 3. Scenario numbers 1 to 26 keep their revision-2 numbers. Numbers 27 and up are new. The list of changes is at the end of this file.

Every scenario has a check. A check names the test that proves the scenario (the test is written first, in T2, and must fail before the code exists). "Fixture" means a small file under `scripts/tests/fixtures/`. "Fake CLI" and "fake oracle" are small scripts under `scripts/tests/fixtures/fake/` that stand in for slnfgen and `msbuild_closure.py`; they make the collector tests run without dotnet and without the network.

## Ground truth and metrics

These definitions are the truth. The data file, the charts and `docs/benchmarks.md` use these words and nothing else.

Terms:

- Universe U(R) of a repository R: the projects of the solution, as repository-relative paths with forward slashes, whose file names end in `.csproj`, `.vbproj`, `.fsproj`, `.vcxproj` or `.proj`. Other project types, such as `.ilproj`, are outside the universe. The universe is the set of closure keys of the oracle run that gives every project of the universe as a start.
- Start: a project of U(R) chosen by the sample rule below.
- Closure C_c(s): the closure that the oracle reports for start s in configuration c, where c is `Debug` or `Release`. It contains s. The oracle already unions the closures over all target frameworks of each project.
- Truth T(s): the union of C_Debug(s) and C_Release(s). A project is in the truth when either configuration reaches it.
- Filter F(s): the set of projects that slnfgen writes into the `.slnf` file of the filter for start s, with `withDependencies` true. The collector reads the `.slnf` file it wrote, and converts its paths to repository-relative paths.
- found = |T(s) and F(s)|. missed = T(s) minus F(s). extra = F(s) minus T(s).

Extras are classified in this order. The first rule that applies wins.

- Scope extra: the extra project is not in U(R). The oracle does not read its project type, so the oracle cannot say whether it belongs.
- Platform extra: the run has a GEN006 finding for a file D, the text of D contains an operating-system construct (`IsOSPlatform`, `GetTargetPlatformIdentifier`, `IsWindows`, `IsLinux`, `IsOSX`, or `$(OS)`), and the file name of the extra project (with its extension, compared without regard to case) occurs in the text of D. The text of D is read from the checkout and is never written. This is a text check, so it is approximate. The baseline report lists every platform extra with its file D, so a reviewer can check it.
- Error extra: every other extra.

Valid sample: the closures C_Debug(s) and C_Release(s) are both complete (the oracle reports no evaluation failure inside either closure). A sample that is not valid is excluded from every metric and counted in `incompleteSamples`.

Complete filter: a valid sample with no missed project and no error extra. Platform and scope extras do not make a filter incomplete.

Explanation of a miss. For a missed project m of a valid sample s, let E(m, s) be the set of defining files `definedBy` of every oracle edge e with e.to = m and e.from in T(s), in either configuration. An edge is a ProjectReference of the source project, and `definedBy` is the file where MSBuild found it. The levels are:

- Level 1, file: every file D in E(m, s) has a GEN006 finding that names D. A GEN006 finding names its file in its message (see scenario 43).
- Level 2, property: every file D in E(m, s) is explained at level 1, or the text of D contains `$(P)` or `$(P.` for some property P that a GEN007 finding of the same run names. A GEN007 finding names properties that are not defined. It does not name files in version 0.2.0, except in one form (see below). Under a run with hidden undefined names (scenario 43), a defining file that reads any property name other than the shown ones is not explained at level 2: the hidden name may be the one it reads.
- Level 3, run level (weak): the run has at least one GEN007 finding, or at least one import finding of the missing-or-unreadable form, or a GEN007 finding with hidden names (scenario 43). This level says only that the run had an undefined property or an import it could not read, not which file reads it. It is reported as a separate count and never lowers the headline.
- Unexplained: neither level 1 nor level 2 applies. The headline counts the unexplained misses, and it includes misses that only level 3 could explain. The count `unexplainedRunLevelOnly` gives the part of them that level 3 would cover, so that a reader can see how many misses are only loosely explained.

Attribution today (slnfgen 0.2.0, checked on the released binary with the Dapper, nunit, Jellyfin, semantic-kernel, Aspire and Orleans solutions): a GEN006 finding names its file in the message, in one of two forms, `In '<file>' line N: ...` and `In '<file>': K constructs could not be decided, the first at line N: ...`. So level 1 is computable from the findings. A GEN007 finding has one of two forms. One form names a single property and the file of its first use, `Property '<P>' is not defined ... (first used in '<file>' (line N))`. The other names several properties in one list and names no file, `K properties are not defined, so they count as empty: A, B, ...`. A file in the first form names only the first place where the property is read, so it is not a per-file statement, and the collector does not use it for level 1. Level 2 therefore uses the property names of the list, plus the text of the defining file. Level 1 for GEN007 (a per-file statement for each property) needs the product change in `accuracy-gaps`. When that change lands, the collector gets one more rule, and the test for it is written in that change.

The rule "every file D" in the explanation is stricter than it needs to be. A miss that is explained by one of two alternatives is reported as unexplained, for review. This is intended.

Ground truth limits, stated plainly: the oracle evaluates on Linux with the .NET SDK on the machine. It evaluates the default Configuration (Debug) and the Release configuration, not other configurations. It reads only the project types listed above. It does not restore or build. A closure that agrees with the oracle is a closure that agrees with MSBuild on Linux with these settings. It is not proof that the closure is right on Windows or for other configurations.

Metrics per repository, from the valid samples:

- `sampled`: the number of starts chosen by the sample rule. `validSamples`, `incompleteSamples`.
- `groundTruthProjects` = sum of |T(s)|. `foundProjects`, `missedProjects`, `extraProjects` (error extras), `platformExtraProjects`, `scopeExtraProjects`.
- `recall` = foundProjects divided by groundTruthProjects, shown in percent with one decimal.
- `completeFilters`, and the share of complete filters = completeFilters divided by validSamples.
- `explainedLevel1`, `explainedLevel2`, `unexplainedMisses`, and `unexplainedRunLevelOnly`, which is a subset of `unexplainedMisses`. Each missed project is counted once, under the best level that applies.

Overall: the same counts summed over all repositories of the latest run. Overall recall is the pooled count, and the overall unexplained count is the sum. The pooled recall gives large closures more weight, which is stated in the docs.

Sample rule. For each repository, sort U(R) by the lower-cased repository-relative path. Let n be its size. If n is at least 10, the starts are the projects at indexes floor(i * n / 10) for i = 0 to 9. If n is less than 10, every project is a start. Newtonsoft.Json has 4 projects, so it has 4 samples, not 10. The rule is deterministic, so a reader can recompute the sample from the checkout and the list.

Filter pattern. The pattern of a start is its file name without the extension when that name is unique in U(R), and otherwise its path relative to the solution folder. The collector refuses to run a start whose pattern does not match exactly one project (scenario 45).

## Corpus (proposed, awaiting approval)

Thirty repositories. The five timed repositories are `sdk`, `roslyn`, `aspnetcore`, `iot` and `garnet`. Their timing stays as it is. The other 25 are measured for accuracy only.

Selection criteria, in this order: usable on Linux (at least 80% of the projects of the solution evaluate with the oracle), signal (at least one miss or extra in the probes, so the repository can show a difference, or a clean repository kept as a control for false extras), and diversity (solution format, central package management, Arcade and traversal SDKs, multi-targeting, legacy-style projects, F# projects, a solution in a subfolder). The evidence is the two probe reports (`PROBE.md` with `probe.json` and `summary.json` in each probe folder of the corpus workspace, outside this repository). They are evidence for this table, not part of the repository.

The pins below are the commits the probes evaluated. The collector checks each clone against its pin (scenario 35). A pin is changed only by a deliberate commit.

| key | repository | commit | solution | properties | purposes | evidence |
|---|---|---|---|---|---|---|
| sdk | dotnet/sdk | 52d793a9acaa36814dc55f9c071d3da4f1abe23c | sdk.slnx | none | integration, corpus, timing | branch fixtures.json |
| roslyn | dotnet/roslyn | e164690274becbc5c503382ad1897efc21012bf2 | Roslyn.slnx | none | integration, corpus, timing | branch fixtures.json |
| aspnetcore | dotnet/aspnetcore | 1882df3d4c3d632e12b07a1306ae21c6bf5f6bf8 | AspNetCore.slnx | RepoRoot=. | integration, corpus, timing | branch fixtures.json |
| iot | dotnet/iot | b9c9bb5ac2d32fe5626c08c8b9ec493fbd3296e5 | iot-all.slnx | none | corpus, timing | released tool tools/fixtures.json (not in branch) |
| garnet | microsoft/garnet | de481d1a459ca6cfeb54f35b362e614319ed1ce9 | Garnet.slnx | none | corpus, timing | released tool tools/fixtures.json (not in branch) |
| jellyfin | jellyfin/jellyfin | 9514e36f7eb67aa0b357d1da3d802ea2808f985a | Jellyfin.slnx | none | corpus | probe B: 40 misses, GEN007 Configuration |
| skiasharp | mono/SkiaSharp | 1c99fe3bf05c35997b22aa580a0b3618ca626c28 | source/SkiaSharpSource.slnx | none | corpus | probe B: 25 misses, GEN007 TargetFramework |
| aspire | dotnet/aspire | 608cb2a68fc6d83ac12c7eff90a0ec2325f0eb57 | Aspire.slnx | none | corpus | probe A: 14 misses, 1 extra |
| orleans | dotnet/orleans | 8ff8c035fd4fedf6cdff3f0e2e14f5769a4ddf6c | Orleans.slnx | none | corpus | probe A: 19 misses, GEN007 |
| extensions | dotnet/extensions | c209c80ca2acafdb8dfa417c3e1e55b902d32986 | generated (make-solution, see below) | none | corpus | probe A: 51 misses in one start |
| arcade | dotnet/arcade | a41280025cf493207b2c676e03ff5e4f1ce17683 | Arcade.slnx | none | corpus | probe A: 2 misses, GEN006 |
| reactive | dotnet/reactive | d257d1b58fe3f0ec194ed9f6235fa5a0da180bf0 | Rx.NET/Source/System.Reactive.slnx | none | corpus | probe A: 2 misses; 1 of 14 projects fails on Linux |
| orchardcore | OrchardCMS/OrchardCore | 8abdc81f7f323557ccd52b9cb3ba6fd472f882c3 | OrchardCore.slnx | none | corpus | probe B: 14 extras, GEN006 |
| powershell | PowerShell/PowerShell | a9cd0454d4d8e47d158b36b913dd3b73638ed01c | PowerShell.sln | none | corpus | probe B: 12 platform extras |
| avalonia | AvaloniaUI/Avalonia | 91cc8647ccac973ddb68b3880c183a184328495e | Avalonia.slnx | none | corpus | probe B: 1 extra, GEN006 |
| nunit | nunit/nunit | 7d4a5cdbf2be510dbe3e2e47e84aaed5bf5c1431 | nunit.slnx | none | corpus | probe B: 8 platform extras |
| dapper | DapperLib/Dapper | b5e17f95e19ab8c10d0287bda1c3f16951c20a5f | Dapper.slnx | none | corpus | probe B: 2 misses, GEN007 TargetFramework |
| umbraco | umbraco/Umbraco-CMS | 674423e46e069e5cd78095938c6e2364d24a131f | umbraco.sln | none | corpus | probe B: 0 misses; slnfgen exits 4 (GEN003) |
| machinelearning | dotnet/machinelearning | 5b72b4c0d11e7258281cced360c4347d4889b59f | Microsoft.ML.sln | none | corpus | probe A: 1 extra, GEN007 |
| winforms | dotnet/winforms | f602fad4cd400b4ef9295a011d78239832e72908 | Winforms.sln | none | corpus | probe A: 2 extras of a project type outside the universe |
| semantic-kernel | microsoft/semantic-kernel | daed0790ae666135a0c9945113d33f5b5f2d330d | dotnet/SK-dotnet.slnx | none | corpus | probe B: 0 misses; 61 GEN006 (control) |
| azure-functions-host | Azure/azure-functions-host | 7623ca138bd36e8aef068fa3cfb4537ac04bf3d3 | WebJobs.Script.sln | none | corpus | probe B: 0 misses; 1 GEN006 (control) |
| efcore | dotnet/efcore | eeaa064eddd275878d9dbd2dd59ad47f8221926d | EFCore.slnx | none | corpus | probe A: 0 misses; global.json pins an SDK that is not installed |
| fsharp | dotnet/fsharp | e27037632c46ef79b66a044f5b53d2ac6f3a445d | VisualFSharp.slnx | none | corpus | probe A: 0 diffs (F# control) |
| nuget-client | NuGet/NuGet.Client | 231467f041f6c33dbe2a3610591a59f29bb14757 | NuGet.sln | none | corpus | probe A: 0 diffs (control) |
| msbuild | dotnet/msbuild | d5b24d4de3e4ee6a6abe99a961d20d10cf7dc002 | MSBuild.slnx | none | corpus | probe A: 0 diffs (control) |
| bitwarden-server | bitwarden/server | fd2a02a195bf5bbe85eff3e89a4aa92d3f5dd0fc | bitwarden-server.slnx | none | corpus | probe B: 0 diffs (control) |
| osu | ppy/osu | 05a723265bb4625647c734f6b7c73ef060207d6c | osu.sln | none | corpus | probe B: 0 diffs (control) |
| newtonsoft-json | JamesNK/Newtonsoft.Json | 52fa3aef1f2cadcd3a3f874251eddc98d3efbbaa | Src/Newtonsoft.Json.slnx | none | corpus | probe B: 0 diffs; 4 projects |
| xunit | xunit/xunit | 4d302f231c8e9d75a8d94cf631b5d93d7992b563 | xunit.slnx | none | corpus | probe B: 0 diffs (control) |

Notes on the table:

- `aspnetcore` keeps `RepoRoot` = `.`, which the pin already has. The other 29 pins set no properties, which is the baseline the probes used. A property that a repository needs for its closure (for example `RepoRoot` in Aspire, or `Configuration` for Jellyfin) is not set, so the miss it causes shows up as an explained miss. The baseline keeps the default; see the proposal's open point 12.
- `extensions` has no solution file. The collector generates one. The generator is `make-solution.py` (the proposal's open point 5: it must come into the branch). It writes every project file, grouped in one solution folder per directory. The collector then rewrites the project paths so that they are relative to the folder of the generated file, which is outside the repository. The generated file is never written inside the checkout. The oracle is given the project list with `--projects`, because the oracle refuses a solution outside the repository.
- `umbraco` lists three IIS Express URL entries that no tool reads as projects. slnfgen exits with 4 on them (scenario 48 accepts that exit code only for GEN003).
- `reactive` has one project that fails to evaluate on Linux (Windows-only UWP targets). The repository stays because 13 of 14 projects evaluate. A sample that contains the failing project is not valid and is counted as incomplete.
- `winforms` has two solution entries that are outside the oracle universe (see scope extras).
- `efcore` pins a .NET SDK that is not installed on the machine, so the oracle runs with a reduced `global.json` (the oracle reports this as `globalJson: reduced to msbuild-sdks`). The result is recorded as such. See the proposal's open point 10.
- The probe samples used two different sampling rules. The rule in this spec (path, lower-cased sort, index floor(i * n / 10)) is the one the baseline run uses, and the probe samples are not reused.

The 25 new repositories have no timing entry. Timing for them is out of scope in this change.

## Data file (schema version 2)

`docs/data/statistics.json` holds the current pins and one entry per tool version:

- `schemaVersion` (integer, 2). A file with another version is refused (scenario 1).
- `generatedBy` (the collector script name).
- `repositories`: the current pins, one object per repository of the corpus. Each has `name`, `url` (an https GitHub URL), `commit` (40 lowercase hexadecimal characters, equal to the pin in `fixtures.json`), `solution` (a relative path, or `generated` with the generator name), `properties` (an object, possibly empty), `purposes` (a list of `integration`, `corpus`, `timing`), `projectCount` (the size of the universe from the all-projects oracle run), and `note` (one line on why the repository is in the corpus).
- `runs`: a list of run objects, sorted by `tool.version` in ascending order, with no version twice. Each run has:
  - `collectedOn` (`YYYY-MM-DD`; it is data, not a generated timestamp).
  - `tool`: `version` (what `slnfgen --version` printed), `commit` (40 hexadecimal characters, given by the operator with `--tool-commit`), `buildConfiguration` (`release-download`, `published` or `built`, given with `--tool-build`), `runtime`, and `binarySha256` (64 hexadecimal characters of the CLI executable).
  - `collector`: `script` (`scripts/collect-statistics.py`) and `commit` (the branch commit that held the collector).
  - `machine`: `cpu`, `cores`, `threads`, `memoryGiB`, `os`, `dotnetSdk` (the default SDK that `dotnet --version` reports outside any repository).
  - `oracle`: `script` (`msbuild_closure.py`), `sha256` (of the script file), `msbuild` (version reported by the oracle), `configurations` (`["Debug", "Release"]`).
  - `provenance`: `warmUpRuns`, `recordedRuns`, `howToRepeat` (one command line that repeats the collection).
  - `results`: one object per repository of the run. Each has `name`, `commit` (the commit that was measured), `dotnetSdk` (as the oracle reports it for this repository), `globalJson` (`as written`, `absent` or `reduced to msbuild-sdks`), `evaluatedShare` (the share of the universe that evaluates, to three decimals), `unreadableImportFindings` (a whole number: the GEN006 findings of the run that name a missing or unreadable import, scenario 43, revision 3), `truncatedUndefinedProperties` (a whole number: the sum over the run of K, the GEN007 names hidden by `and K more`, scenario 43), `findingCounts` (the count of each finding id of the run), `timing` (only for repositories with purpose `timing`), and `accuracy`.
- `accuracy` has: `sampled`, `validSamples`, `incompleteSamples`, `groundTruthProjects`, `foundProjects`, `missedProjects`, `extraProjects`, `platformExtraProjects`, `scopeExtraProjects`, `completeFilters`, `explainedLevel1`, `explainedLevel2`, `unexplainedMisses`, `unexplainedRunLevelOnly`, and `samples`. Each sample is an object with `project`, `valid`, and, for a valid sample, `truth`, `found`, `missed`, `extra`, `platformExtra`, `scopeExtra`, `complete`, `explainedLevel1`, `explainedLevel2`, `unexplained`. For a sample that is not valid, every count is `null`.
- `timing`: one object per mode (`single`, `parallelAuto`, `parallel4`), each with `medianMs`, `minMs`, `maxMs`, `runs`, `runsMs` (every recorded run, so the median can be recomputed), and `command` (the command line that was timed; the configuration path is shown as `<cache>/timing/<name>/slnfgen.json`, because the timing configuration lives in the cache and not in the checkout).
- There is no `method` field and no `static-upper-bound` value. A repository without MSBuild evaluation is not in the corpus.

## Oracle cache

The MSBuild oracle takes seconds to minutes per repository, so the collector caches its output.

- Location: the default is `$XDG_CACHE_HOME/slnfgen-statistics` or `~/.cache/slnfgen-statistics` on Linux, `~/Library/Caches/slnfgen-statistics` on macOS, and `%LOCALAPPDATA%\slnfgen-statistics` on Windows. `--cache-dir DIR` overrides it. A cache folder inside a repository or inside a checkout is refused.
- Key: the SHA-256 of the following fields, in this order: the pin commit, the sorted universe, the pin's properties, the configuration (`Debug` or `Release`), the SHA-256 of `msbuild_closure.py`, and the version of the SDK that `dotnet --version` reports in the checkout with the same minimal environment.
- Entry: `oracle/<key>.json` with the key fields and the oracle's JSON output. An entry is written only when the oracle exited with 0 or 1.
- `--refresh-oracle` ignores existing entries and overwrites them.
- The cache is an input only. A run never edits an entry, and a checkout never holds one.

## Collector

`scripts/collect-statistics.py` (Python standard library only):

- `--cli PATH`: the slnfgen executable. Required for a collection.
- `--tool-commit SHA` and `--tool-build NAME`: required for a collection. The collector records them and never guesses them.
- `--fixtures FILE` (default `fixtures.json`), `--checkouts DIR` (default `.fixtures`), `--data FILE` (default `docs/data/statistics.json`), `--cache-dir DIR`, `--refresh-oracle`, `--timing`, `--help`.
- `--verify [--repo NAME]` (scenario 23).

A collection always covers the whole corpus. `--repo` is for `--verify` only.

Exit codes: 0 for success; 1 for a verify mismatch or a render check mismatch; 2 for a usage error or a refusal (a pin that does not match, a dirty checkout, a missing required option, unknown finding wording, a cache folder in the wrong place); 3 for an environment problem (no `dotnet`, the CLI cannot run, the SDK differs during verify); 4 for an incomplete run, which writes nothing.

Oracle invocation. The collector runs `python3 scripts/msbuild_closure.py --repo CHECKOUT (--solution FILE | --projects FILE...) --json OUT [--property NAME=VALUE ...]` with the arguments in that order. It does not pass `--start` in a collection, so every project of the universe is a start, and it never passes `--stub-missing-imports` or `--keep-scratch` (scenario 38). A run with `--solution` uses the solution file inside the checkout. A generated solution is passed with `--projects`, and the project list is the list the collector generated.

Environment. The collector starts every child process (`dotnet`, the oracle, the CLI) with an allowlist. The variables are `PATH`, `HOME`, `LANG`, `LC_ALL` (when set), `SystemRoot` (on Windows), and `DOTNET_ROOT` (when set). The collector adds `TMPDIR`, `DOTNET_CLI_HOME` and `NUGET_PACKAGES`, which point into the cache folder, and `DOTNET_CLI_TELEMETRY_OPTOUT=1` and `DOTNET_NOLOGO=1`. No other variable is passed. The allowlist does not isolate the oracle from the repository: MSBuild evaluation runs the code that the repository supplies (imports, property functions and SDK resolvers), so the docs say the collector runs only on pinned public repositories (scenario 37 and the limits).

Checkouts. A checkout is used only when its HEAD equals the pin and `git status --porcelain` prints nothing. The collector never fetches, never restores, never builds and never writes into a checkout (scenario 35 and 36).

Generated solution. For `extensions` (and any entry with `generate`), the collector runs `scripts/make-solution.py --repo CHECKOUT --output <cache>/generated/<name>/repo-relative.slnx`, then writes `<cache>/generated/<name>/all-projects.slnx` with each `Project Path` rewritten relative to that folder. The rewriting is the only change. The file is not the checkout's file.

slnfgen configuration. For each repository the collector writes one config file in `<cache>/runs/<name>/slnfgen.json`. It holds one filter per start, with the output directory `<cache>/runs/<name>/out`, the start pattern, `withDependencies` true, and the pin's properties when the pin has any. The collector never sets `Configuration` for slnfgen (scenario 47). It then runs `CLI generate <config> --format json` once per repository and reads the `.slnf` file of each filter.

Path normalization. A project path in a `.slnf` file (with backslashes) or in a finding message is relative to the folder of the solution. The collector joins it to that folder and takes the path relative to the checkout, with forward slashes (scenario 44).

Finding messages. The collector reads GEN006 and GEN007 messages in the forms described in the explanation section, and it counts the other finding ids. A message in any other wording stops the run with exit 2 (scenario 43).

Timing. For each repository with purpose `timing`, the collector runs the CLI on the timing configuration in fresh processes. The timing configuration has one filter that holds every project of the universe (no `include`) and the pin's properties. There are 2 warm-up runs and at least 7 recorded runs per mode. The median, minimum and maximum of the recorded runs are stored, with every recorded run.

Machine and tool facts. The collector records what it can read: `uname`, the CPU model, memory, `dotnet --version` (outside any repository), the CLI's `--version`, the SHA-256 of the CLI and of the oracle script, and the values of `--tool-commit` and `--tool-build`. A value that it cannot read is not written, and a required value that is missing makes the collector refuse (scenario 12).

Writing. The collector writes the data file only when every repository completed and a run for the tool version does not exist yet (scenarios 14 and 49). It writes the file with LF line endings and fixed key order, and it never writes anything else in the repository.

## Renderer and charts

`scripts/render-statistics.py [--check]` reads the data file and writes the following files in `docs/img/` and the marker blocks in `docs/benchmarks.md` and `README.md`.

- `timing.svg`: vertical grouped bars, median time per timed repository for `single` and `parallelAuto`. A second series shows the previous run when two runs have timing.
- `accuracy-recall.svg`: horizontal bars, one row per repository of the latest run, sorted by recall descending and then by name. Each row shows the recall in percent with one decimal and the counts found and truth. The second series is the previous run.
- `accuracy-unexplained.svg`: horizontal bars of `unexplainedMisses` per repository, sorted by count descending and then by name. The second series is the previous run.
- `accuracy-complete.svg`: horizontal bars of the share of complete filters (completeFilters divided by validSamples), sorted descending and then by name. The second series is the previous run.

The two series rule. The latest run is the run with the highest version. The previous run is the run before it in `runs`. A repository whose commit differs between the two runs is labelled `(pin changed)`. With one run, each chart has one series.

Blocks in `docs/benchmarks.md`: `timing-chart`, `timing-table`, `accuracy-recall-chart`, `accuracy-unexplained-chart`, `accuracy-complete-chart`, `accuracy-table`, `headline-table`, `corpus-table`. Blocks in `README.md`: `readme-chart` (`accuracy-recall.svg` only) and `readme-table` (the headline table). The marker syntax is `<!-- statistics:begin NAME -->` and `<!-- statistics:end NAME -->`.

Scenarios for the renderer are in the scenario list below.

## Documents

- `docs/benchmarks.md`: the machine, the method, the ground truth (in the words of this spec), the corpus table and its selection criteria, the timing chart and table, the three accuracy charts with the headline table, the sample rule, how to refresh the data, the known limits, and the links to `docs/data/accuracy-samples.json` and to the data file.
- `README.md`: the recall chart and a short table between markers, and a link to `docs/benchmarks.md`. The image `alt` text states the highest and the lowest recall and the number of unexplained misses in the latest run.
- `docs/dev-commands.md` and `docs/releasing.md`: how and when to refresh the data (before a release, on the maintainer's machine, from a clean checkout of the pins).
- `docs/performance.md`: links to `docs/benchmarks.md` and does not repeat the end-to-end table.

## Tests

Tests live in `scripts/tests/`, and `scripts/tests/run.sh` runs them. The Python tests of the renderer and the collector use the fake CLI and the fake oracle, so they need neither `dotnet` nor the network. The collector tests that need a real oracle are not in `run.sh`. They are the T3 run and its log.

## Understand and reproduce

The following requirements are the ones of revision 2, extended for the new metrics and the cache.

- The section "How these numbers were made" in `docs/benchmarks.md` covers, in this order: what is measured and what is not; the truth and its limits; the machine; prerequisites (the SDK versions that the repositories pin and that the machine has, Python 3, git, about 6 GiB of disk); how the repositories are fetched at the pinned commits; how the CLI is built or downloaded (the release tag, its commit, and the checksum of the binary); how a time is taken; how accuracy is measured, with one worked example of a miss (the defining file, the missing project, and the explanation level); and what a number means and does not mean.
- The "Repeat it" block has the exact commands, in order, from a clean clone of the repository to a regenerated data file, and the verification. It states plainly that the absolute times differ between machines, that a ratio between modes may hold, and that the counts should be the same when the SDK and the tool are the same.
- The data file is the only place where the numbers live, and every chart and table is generated from it.

## Scenarios

### Data file

1. [changed] The renderer refuses a data file, with the JSON path of the problem and exit code 2, when a required field is missing, a time is negative, `minMs` is greater than `medianMs`, a commit is not 40 lowercase hexadecimal characters, `tool.version` is not a dotted version, or `schemaVersion` is not 2. A version 1 file is refused with the message that the collector writes schema 2.
   Check: `ValidationTests` with one fixture per refusal under `scripts/tests/fixtures/bad/`.
2. [changed] In the latest run, the commit of every repository must equal the pin in `fixtures.json`. An earlier run may hold another commit; the charts then show `(pin changed)`.
   Check: `ValidationTests` (a latest run with a different commit is refused; an earlier run with one is accepted).
3. [kept] `accuracy.missedProjects` greater than `accuracy.groundTruthProjects` is refused.
   Check: `ValidationTests`.
27. [new] The aggregates of a run equal the sums over its samples. For each valid sample, `truth` equals `found` plus `missed`, and the filter size equals `found` plus the three extra counts. A mismatch is refused with the JSON path.
   Check: `ValidationTests` (a sample whose sum is off by one).
28. [new] `runs` is sorted by version, has no version twice, and the latest run holds every repository of the current pins. An earlier run may hold fewer.
   Check: `ValidationTests` (unsorted runs; a missing repository in the latest run).
29. [new] A repository whose `evaluatedShare` is less than 0.8 is refused. Such a repository is not usable and is not in the corpus.
   Check: `ValidationTests` (0.79 refused, 0.80 accepted).
30. [new] A sample that is not valid has `null` for every count, and a valid sample has no `null` count.
   Check: `ValidationTests`.

### Renderer

4. [changed] The renderer writes `docs/img/timing.svg`, `docs/img/accuracy-recall.svg`, `docs/img/accuracy-unexplained.svg` and `docs/img/accuracy-complete.svg`. The timing chart has vertical bars. The accuracy charts have horizontal bars, one row per repository of the latest run.
   Check: `SvgTests` golden files for each of the four charts, from a two-run fixture.
5. [changed] Each SVG is well-formed XML, starts with a `<title>` and a `<desc>`, and the `<desc>` states every value in words (each repository and its number). Each bar shows its value. Each SVG has a fixed `viewBox`. The colors are readable on a light and a dark GitHub theme.
   Check: `SvgTests` (XML parse, `title` and `desc` first, `viewBox`, every value present in `desc`).
6. [kept] The renderer replaces only the text between `<!-- statistics:begin NAME -->` and `<!-- statistics:end NAME -->`. A missing, duplicated or unbalanced pair is refused. Text outside the markers is never changed.
   Check: `MarkerTests`.
7. [kept] The tables repeat every charted number as text.
   Check: `MarkerTests` (golden table block from the fixture).
8. [kept] The output is deterministic: the same data gives byte-identical files (LF line endings, fixed number formats, no timestamp, no locale).
   Check: `DeterminismTests` (run twice, compare bytes; no CR byte in the output).
9. [kept] `--check` writes nothing, prints the name of each file that differs, exits 1 when a file differs and 0 when none does.
   Check: `CheckTests`.
10. [kept] Both `render-statistics.py` and `collect-statistics.py` use the Python standard library only.
    Check: `DeterminismTests` (parses the import statements of both scripts and refuses any module outside the standard library list).
31. [new] When the data has two runs, every chart shows the latest run and the previous run. The previous run's bars are labelled with its version. A repository whose commit changed between the two runs carries `(pin changed)`. With one run, a chart has one series.
    Check: `SvgTests` (two-run fixture and one-run fixture).
32. [new] The sort orders are fixed: recall descending, unexplained misses descending, and complete share descending, each with names in ascending byte order as the tie-break.
    Check: `SvgTests` (a fixture with ties).
33. [new] The README contains exactly one generated chart (`accuracy-recall.svg`) and one generated table block.
    Check: `MarkerTests` (counts the blocks in the README fixture) and the repository test of scenario 20.

### Collector

11. [changed] For each repository with purpose `timing`, the collector runs the CLI in fresh processes, with 2 warm-ups and at least 7 recorded runs per mode, and records the median, minimum, maximum and every recorded run. Other repositories have no timing.
    Check: `CollectorTests` (a fake CLI counts its processes and sleeps a fixed time per run; the counts and the recorded values match).
12. [changed] The collector records the machine and tool facts it can read, and the values given with `--tool-commit` and `--tool-build`. It never invents a value. A required value that is missing makes it refuse, with exit 2 and no write.
    Check: `CollectorTests` (no `--tool-commit`: exit 2, data file unchanged).
13. [changed] For accuracy, the collector runs the oracle in Debug and in Release over every project of the universe, runs the CLI once per repository with one filter per sample, and classifies each sample by the rules of the ground truth section. The static upper bound does not exist.
    Check: `CollectorTests` and `ClassifyTests` with a fake oracle and a fake CLI for a golden repository (every count of every sample is compared with the golden JSON).
14. [kept] The data file is written only when every repository completed. A partial run writes nothing and exits 4.
    Check: `CollectorTests` (the fake CLI fails for one repository: exit 4, the data file is byte-identical to before).
23. [changed] `scripts/collect-statistics.py --verify [--repo NAME]` repeats the measurement for one or all repositories of the latest run, and compares each result with the stored value. Timing: the new median must be within 25% of the stored median. Accuracy: every count of every sample must be equal, and the oracle is run again with `--refresh-oracle`. It prints the stored value, the new value and the difference. It exits 0 when every check passes, 1 when a check fails, and 3 when the SDK or the tool version of the run differs from the stored one. It never writes the data file.
    Check: `VerifyTests` (fake CLI with a changed count; a changed time within and beyond 25%; a different SDK in the fake oracle: exit 3).
35. [new] The collector refuses a repository whose checkout HEAD is not the pin, or whose `git status --porcelain` is not empty. It exits 2 and writes nothing. It never re-pins.
    Check: `CollectorTests` with a local git repository used as a checkout (a commit that differs from the pin; an untracked file).
36. [new] The collector writes nothing inside any checkout. A full fake run leaves the file listing and `git status` of every checkout unchanged.
    Check: `CollectorTests` (listing and status compared before and after).
37. [new] Child processes receive only the allowlisted variables. A variable that the parent has, such as `GITHUB_TOKEN`, `NUGET_API_KEY` or `SSH_AUTH_SOCK`, is not passed.
    Check: `CollectorTests` (the fake oracle writes its environment to a file).
38. [new] The oracle receives exactly the documented arguments: `--repo`, `--solution` or `--projects`, `--json` inside the cache folder, and `--property` for the pin's properties. It never receives `--start`, `--stub-missing-imports` or `--keep-scratch`. A pin that sets `Configuration` is refused with exit 2. Revision 3, second amendment (scenario 53): `--stub-missing-imports` is given only for a pin whose `oracle.stubMissingImports` is true.
    Check: `CollectorTests` (the fake oracle records its argument list; the list is compared with the golden list).
39. [new] The oracle cache works by key. A second run with the same key does not run the oracle. A change of the commit, the universe, the properties, the configuration, the oracle script or the SDK version runs it. `--refresh-oracle` runs it. A cache folder inside a checkout or the repository is refused with exit 2.
    Check: `CacheTests` (the fake oracle counts its calls).
40. [new] The truth of a start is the union of its Debug closure and its Release closure. A project in only one of them is in the truth.
    Check: `TruthTests` (two fake closures that differ).
41. [new] A sample's `found`, `missed`, `extra`, `platformExtra`, `scopeExtra` and `complete` follow the rules of the ground truth section.
    Check: `ClassifyTests` (one golden case per category, one complete and one incomplete filter, one platform extra, one scope extra).
42. [new] The explanation levels follow the rules of the ground truth section, including the rule that every file must be explained. `unexplainedRunLevelOnly` counts the unexplained misses that a GEN007 finding in the run would cover.
    Check: `ExplainTests` (four golden cases: a level 1 miss from GEN006; a level 2 miss from GEN007 and the text of the file; a run-level-only miss; a miss with no cause).
43. [new, amended in revision 3] A GEN006 or GEN007 message in a wording that the collector does not know stops the run with exit 2, and the message is printed. The collector never classifies a miss on a guess. Two GEN006 wordings are known: `Imported file '<X>' could not be accessed: No such file or directory. The references in that file are unknown, so a filter may lack a dependency.` and `Imported file '<X>' could not be read. The references in that file are unknown, so a filter may lack a dependency.` They give the file `<X>` as written. They are run-level evidence (level 3) and do not explain a miss at level 1 or 2; each is counted in `unreadableImportFindings` of its repository. Revision 3, second amendment: the GEN007 form `N properties are not defined, so they count as empty: A, B, ..., and K more.` is known. The names shown are read; K is the number of hidden names, and N must equal the shown names plus K (otherwise the message is refused). A miss that a hidden name might explain is not explained at level 2 (see the level 2 rule). The sum of K over the run is `truncatedUndefinedProperties` of the result.
    Check: `ParseTests` (a changed wording in each of the two forms, and a message with no quoted file; both known wordings read the file as written; an unrelated unknown wording still refuses and is named), `ExplainTests` (an unreadable import never explains a miss at level 1 or 2 and makes it run-level only), `CollectorTests` (the golden repository with one such finding: `unreadableImportFindings` is 1 and the golden accuracy is unchanged). The second amendment adds `ParseTests` (the truncated form, and a truncated message whose counts do not add up is refused), `ExplainTests` (a miss read through a hidden name is not level 2; a miss read only through shown names is level 2; hidden names are run-level evidence) and `CollectorTests` (the per-repository `truncatedUndefinedProperties`).
44. [new] Paths from `.slnf` files and from finding messages become repository-relative paths, using the solution folder as the base. A solution in a subfolder and a generated solution outside the checkout give the same paths as the oracle.
    Check: `PathTests` (a fixture layout with the solution in a subfolder; a generated solution in a folder outside the checkout).
45. [new] A start whose pattern matches no project, or more than one, stops the run with exit 2. The collector chose the pattern, so this is a bug to fix and not data.
    Check: `CollectorTests` (the fake CLI emits SEL001: exit 2, nothing written).
46. [new] A sample whose closure is incomplete in Debug or in Release is not valid. It is excluded from every metric and counted in `incompleteSamples`.
    Check: `ClassifyTests` (one incomplete sample; the totals exclude it).
47. [new] The slnfgen configuration holds the pin's properties and never a `Configuration` property.
    Check: `CollectorTests` (the config file is compared with the golden file).
48. [new] An exit code 4 from slnfgen is accepted only when every error finding is GEN003 and every filter file was written. Any other error exit stops the repository.
    Check: `CollectorTests` (exit 4 with GEN003 only: accepted; exit 4 with GEN001: the repository fails).
49. [new] A collection refuses a tool version that the data file already holds, with exit 2. It never replaces a run.
    Check: `CollectorTests`.
34. [new] `fixtures.json` holds the 30 entries of the corpus table. Each has `url`, `commit`, `solution`, `properties` and `purposes`, and the optional `generate` for `extensions`. The three integration fixtures keep their `expectations` and `performance` blocks. The new entries have neither. `scripts/fetch-fixtures.sh` accepts the selectors `corpus`, `integration` and `timing`, fetches the 30 with `all`, does not require a generated solution to exist before it is generated, and has a `SLNFGEN_FIXTURES_LIST_ONLY=1` switch that prints the names it would fetch and exits 0. The .NET integration loader reads entries without `expectations` or `centralProject` without failing; the integration tests keep their meaning.
    Check: `scripts/tests/test-fetch-fixtures.sh` (the list-only switch with a fixture pins file), and a unit test in the .NET test project that reads `fixtures.json` and asserts that all 30 entries parse and that the three integration fixtures still have their expectations.
50. [new] A repository with purpose `timing` must have a `timing` object in the latest run, and a repository without that purpose must not have one. The timing configuration holds one filter with every project of the universe (no `include`) and the pin's properties. Its command, in `timing.command`, names the configuration under the cache folder.
    Check: `ValidationTests` (a missing timing object and a timing object on an untimed repository are both refused) and `CollectorTests` (the timing configuration is compared with its golden file).

### Tests

19. [changed] The Python tests in `scripts/tests/` (run by `scripts/tests/run.sh`) cover: the validation refusals (1 to 3, 27 to 30); a golden file for each SVG and each table block, from the fixtures; marker handling (6); determinism (8); `--check` exit codes (9); SVG structure (5); the collector and verify (11 to 14, 23, 35 to 49); and the documents (21, 22, 24 to 26, 51, 52). The fake CLI and the fake oracle need neither `dotnet` nor the network.
    Check: `bash scripts/tests/run.sh` exits 0 and runs each test group named above, each on its own line of output.

### Documents and CI

15. [changed] `docs/benchmarks.md` has the machine and the method, the ground truth in the spec's words, the corpus table and its selection criteria, the timing chart and table, the three accuracy charts and the headline table, the sample rule, how to refresh the data, and the known limits.
    Check: the repository test of scenario 20 (the headings and the blocks exist); `render-statistics.py --check`.
16. [changed] The README has the recall chart and the headline table between markers, with a link to `docs/benchmarks.md`. The image alt text names the highest and lowest recall and the unexplained count.
    Check: `MarkerTests` and the repository test of scenario 20.
17. [kept] `docs/dev-commands.md` and `docs/releasing.md` say how and when to refresh. `docs/performance.md` links to `docs/benchmarks.md` and does not repeat the end-to-end table.
    Check: the repository test of scenario 20 (the links exist, and the table is absent from `docs/performance.md`).
18. [kept] CI runs `python3 scripts/render-statistics.py --check` and the generator's tests in the lint job on Linux. The Windows job runs the generator's tests, so the byte-identical claim is checked.
    Check: `scripts/lint-workflows.sh`, and a test that greps the two workflow files for the two steps.
20. [changed] A repository test (xUnit, Documentation category) checks that every image referenced by the README and `docs/benchmarks.md` exists; that every commit of the latest run equals its `fixtures.json` pin; that every `fixtures.json` entry with purpose `corpus` appears in the corpus table; and that the integration plan of `integration-heavy.yml` selects only the entries with purpose `integration`.
    Check: the test itself, and a mutation run: change one commit in a copy of the data file and the test fails.
21. [changed] The section "How these numbers were made" follows the order in the understand-and-reproduce section.
    Check: `DocsTests` (the headings appear in that order).
22. [changed] The "Repeat it" block gives the commands in order, from a clean clone to a regenerated data file, including `--verify`, and the plain statement about differences between machines.
    Check: `DocsTests` (every command in the block is parsed; every option is in `--help`), and the T4 run of the block from a fresh clone, logged.
24. [kept] The options that the "Repeat it" block uses are the options of `collect-statistics.py --help`, and a script test fails if the block mentions an option or a script that does not exist.
    Check: `DocsTests`.
25. [changed] `docs/data/accuracy-samples.json` stays as the curated list of affected and control projects of the three scan repositories (`aspnetcore`, `garnet`, `iot`), with one reason for each project. The integration tests use it. The metrics use the sample rule, not this list. `docs/benchmarks.md` links to the file and says so.
    Check: `DocsTests` (every entry has `kind` as `affected` or `control`, and a non-empty `reason`).
26. [kept] Every table in `docs/benchmarks.md` has a caption line that names the source field in `statistics.json`.
    Check: `MarkerTests` (every table block has a caption that names a field of the data file).
51. [new] The corpus table in `docs/benchmarks.md` is generated from `fixtures.json` and the latest run. Each row gives the name, the repository, the short commit, the solution, the properties, the purposes and the note.
    Check: `MarkerTests` (golden table from the fixture) and the repository test of scenario 20.
52. [new] `docs/benchmarks.md` has a section "Known limits" that states: the Linux-only truth; the Debug and Release truth only; the SDK on the machine; 10 starts per repository and not every project; the level 1 attribution covers GEN006 only, and the GEN007 attribution is at property level until the product change; the oracle's project types; no restore and no build; and that agreement with MSBuild on Linux is not proof of correctness on Windows.
    Check: `DocsTests` (each limit has a phrase that the test looks for).
53. [new, revision 3 second amendment] A pin in `fixtures.json` may set the optional object `oracle` with the boolean `stubMissingImports`. When it is true, the collector gives the oracle `--stub-missing-imports` in both configurations, and the flag is part of the oracle cache key. The commit of the pin is unchanged. A pin whose `oracle` object has another key or a value that is not a boolean is refused with exit 2. Reason: a repository whose Directory.Build.props imports files that exist only after a build evaluates no project without the flag (aspnetcore: 605 of 605 closures fail with MSB4019 without it, and the 11 that still fail with it are Windows C++ projects). The flag creates empty placeholders in a scratch copy only.
    Check: `CollectorTests` (a pin with the setting passes the flag in both configurations and has its own cache entries; an unknown key and a non-boolean value exit 2), `CacheTests` (the flag changes the cache key).
54. [new, third amendment] The attribution of a run. The mode is `evidence` when the first GEN006, GEN007 or GEN010 finding of the run (in repository order) has the `evidence` key, and `message` otherwise; a run with no such finding is a message run. Every such finding of the run must agree. A mixed report is refused with exit 2, and the message names the finding. The run records `attribution`; `--verify` measures the mode and fails when it differs from the stored one.
    Check: `EvidenceRuleTests` (no such finding; evidence first; message; a finding without the key after evidence findings is mixed, and a GEN002 finding does not decide), `EvidenceRunTests` (a mixed report exits 2 with the finding named and writes nothing; a message run records `message`; verify fails when the findings lose their evidence).
55. [new, third amendment] The evidence rule for a miss (accuracy-gaps scenario 5). A missed project m of a valid sample s is explained when some edge u -> v, defined in file D, of a configuration c has u in the closure of s in c and in the filter of s, and m in the closure of v in c. The edge explains m at level 1 when D is the `file` of an evidence element of any kind, or when u has an `unreadableProject` element. It explains m at level 2 when u is in the `projects` of an `undefinedProperty` element, or D is in its `sites`. Otherwise m is unexplained. The edge need not end at m.
    Check: `EvidenceRuleTests` (one case per branch: file, projects, sites and unreadable project; the explaining edge before the last edge of the path; an edge whose source is outside the filter, or outside the start's closure, does not explain; level 1 wins over level 2), `EvidenceRunTests` (the golden evidence run: the App miss is level 1 through a file, the Lib misses are level 2 through a project, the Other miss stays unexplained; a mutation that adds an `unreadableProject` element makes the Other miss level 1).
56. [new, third amendment] The extra rule (accuracy-gaps scenario 5). An in-universe extra x of s (error or platform, as classified by scenarios 41 and 46) is explained when an evidence element of kind `undecidedCondition`, `unsupportedFunction`, `unsupportedConstruct` or `operatingSystemEdge` has an edge u -> x with u in the filter of s. The sample count `unexplainedExtra` is the number of its in-universe extras that no edge explains, and the aggregate `unexplainedExtras` is the sum over the valid samples. Scope extras are outside the universe and are not counted. An extra that slnfgen reaches only through another extra is not explained by this rule: it stays unexplained, for review.
    Check: `EvidenceRuleTests` (each of the four kinds explains an extra; other kinds do not; an edge from outside the filter does not; the aggregate is the sum), `EvidenceRunTests` (the platform extra of Lib is explained; the extra Util of Other is unexplained).
57. [new, third amendment] A message run keeps the revision-3 levels, the revision-3 refusals and the revision-3 numbers of the golden repository, and it has no `unexplainedExtras` and no `unexplainedExtra`.
    Check: `CollectorTests` (the golden accuracy file is unchanged), `EvidenceRunTests` (a message run records `message`, has the revision-3 levels of the golden repository, and no extra fields).
58. [new, third amendment] The schema. `attribution` is optional in a run (`message` or `evidence`; absent means `message`). `accuracy.unexplainedExtras` and each valid sample's `unexplainedExtra` are required in an evidence run and must be absent in a message run. The total is the sum over the valid samples, and a sample's `unexplainedExtra` is at most its `extra` plus `platformExtra`. An invalid sample has `null`. The schema stays version 2.
    Check: `ValidationTests` (bad fixtures 25 to 30, each refused at the path it names; an evidence run with its extra fields is valid; an absent attribution is a message run), `RoundTripTests` (the evidence run of the collector renders and passes `--check`).

## Changes from revision 2

- [changed] Scenarios 1, 2, 4, 5, 11, 12, 13, 15, 16, 19, 20, 21, 22, 23, 25 changed as marked above.
- [removed] The `static-upper-bound` method and the `samples` list with `affected` and `control` labels in the data file. The curated list stays in `docs/data/accuracy-samples.json` and is not part of the data file.
- [new] Scenarios 27 to 52: the aggregates and sample rows, the run rules, the metrics and the ground truth, the oracle cache, the collector's safety rules, the path and message rules, the charts before and after, and the corpus table.
- [new] Schema version 2 with `runs`, the pins as `repositories`, and per-sample rows.
- [new] A corpus of 30 repositories (proposed, awaiting approval), with the selection criteria and the sample rule.
