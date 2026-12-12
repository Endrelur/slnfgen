# Troubleshooting

Start with the doctor. It checks the config, the solution, the graph and each filter, and it says what to fix.

```text
slnfgen doctor
```

Each line starts with `OK`, `WARN` or `ERROR`, then a finding id. The hint line under a finding says what to do.

## Finding ids

Ids are stable. Scripts can match on them, for example in `--format json`. In the JSON output, GEN002, GEN003, GEN006, GEN007, GEN008, GEN009 and GEN010 also carry an `evidence` array, described in [the JSON output](commands.md#evidence-in-json-findings). The text output does not show it.

### Environment and config (DOC001, DOC010)

| Id | Severity | Means | Usual cause | Fix |
|---|---|---|---|---|
| DOC001 | info | Runtime, SDK and terminal facts. | None. | None. |
| DOC001 | warning | The `dotnet` SDK was not found. | The SDK is not installed or not on `PATH`. | slnfgen runs without the SDK. Install the SDK to build the filters. |
| DOC010 | info | The config loads. It says how many filters it has. | None. | None. |
| DOC010 | error | The config could not be loaded. The message gives the reason. | Missing file, bad JSON, unknown property, or a rule that failed. | Fix the setting named in the message. `slnfgen schema` shows the format. |

### Solution and projects (DOC020, DOC021)

| Id | Severity | Means | Usual cause | Fix |
|---|---|---|---|---|
| DOC020 | info | The solution loads. It says how many projects it lists. | None. | None. |
| DOC020 | error | The solution could not be read. The message gives the file, the reason and the line when it is known. | Wrong `solution` path, a file that is not a valid `.sln` or `.slnx`, a `.slnx` with a DTD, a `Project` without a `Path`, a folder name that is not a path such as `/Libs/`, or two projects with the same file name in one solution folder, whatever their extensions. | Fix the `solution` path. Relative paths start from the config folder. Rename one of the projects, or move it to another solution folder. |
| DOC021 | info | Every project listed in the solution exists on disk. | None. | None. |
| DOC021 | error | A project is listed in the solution but its file is missing. | The project was deleted or moved and the solution was not updated. | Remove the project from the solution, or restore the file. |

A `.slnx` project with an extension that the Microsoft library does not know, such as `.proj` or `.pyproj`, and no `Type` attribute is listed like any other. Its file is then read as an MSBuild project: a file that is not XML is reported as GEN003, and the run continues. A `.sln` file is read by the Microsoft library, which lists a project of any extension, and a classic `.sln` with an unknown project type GUID is listed too.

### Graph and evaluation (DOC030, GEN001 to GEN010)

| Id | Severity | Means | Usual cause | Fix |
|---|---|---|---|---|
| DOC030 | info | The dependency graph is complete, acyclic, and every project name is unique. | None. | None. |
| DOC030 | warning | A reference cycle, such as A references B and B references A. | Two projects reference each other. | Remove one reference from the cycle. |
| DOC030 | warning | Two projects share a file name. | Projects in different solution folders have the same name. In one solution folder the `.slnx` reader rejects the solution instead (DOC020). | Rename one, or match it by path in the config. |
| GEN001 | warning | A project references a project that is not in the solution. | The referenced project was left out of the solution. | Add it to the solution, or accept the warning. |
| GEN002 | warning, or info for an `Import` or a wildcard that matches no file | A reference was skipped because slnfgen cannot read it. The message gives the project, the line of the reference in the project file when it is known, and the reason. A reference longer than 4096 characters after property expansion is skipped as too long. The message shows at most 200 characters of the reference and of the project path. With `followImports` set to `false`, a reference with a `Condition` is kept as an edge, and its message says "has a Condition that is not evaluated; the reference is kept". With the default `followImports: true`, the condition is evaluated, and a condition that cannot be decided is reported as GEN006. | A wildcard in an `Include` matches no file on disk (information: the reference adds no project), an `Include` is empty, or an `Import` is present in a project file. An `Import` is information: it is hidden in text output unless you pass `-v`, and the JSON output has it with `severity` set to `info`. With `followImports` set to `false`, an `Update` or a `Remove` of a `ProjectReference` is reported here and not applied. | Use a literal path, or list the projects in the project file. For a property, see GEN007. |
| GEN003 | error | A project file could not be read, for example because its XML is broken. | Broken project file. | Fix the project file. Its references are unknown until then. |
| GEN008 | info | A solution entry is a web site, such as `http://localhost:3961`, or another address (`ftp://`, `file://`), not a project file. The message names the entry, unless its name is itself an address, and shows only the scheme and host of an `http` or `https` address (`http://localhost:3961`), or only the scheme of any other address (`ftp`); user info, path, query and fragment are never shown. | Some solutions list a web site that a local server runs, such as an `http://localhost` address. | None needed. The web site is not read and no filter lists it. Add the project that builds it to the solution if a filter needs it. Exit code 0. In 0.2.0 such an entry was a GEN003 error with exit code 4. |
| GEN005 | warning | Only with `followImports` set to `false`. An imported file has `ProjectReference` items outside a `Target`. The message names the file, the number of items and the line of the first one. The references are not followed, so no edge is added. It is reported once per file and solution. | A shared build file declares project references, and the config turns following off. | Remove `"followImports": false` from the config to follow the references, or add a `ProjectReference` to the project file for each project that a filter needs. |
| GEN006 | warning | Something that can change a `ProjectReference` could not be decided, so the reference is kept or not followed, as the reasons below say. The message gives the file and the line. Statements that cannot change a reference are not evaluated and not reported. The reasons are in [GEN006 reasons](#gen006-reasons). | See the reasons below. | See the reasons below. |
| GEN006 summary | warning | One finding per file: `In 'F': N constructs could not be decided, the first at line L: …`. The other lines are listed with `-v` and in the JSON `details` array. A single construct keeps its own message. | As above. | As above. |
| GEN007 | warning | A property is read by a condition or value that can change a `ProjectReference` but is not defined in any file that slnfgen reads, so it counts as empty, as it does in MSBuild. A property that only other statements read is not reported. One finding per run: the count, the first ten names in sorted order and `and N more`. Every name, with the first file that uses it, is listed with `-v` and in the JSON `details` array. Properties that the SDK or Arcade define are not read, so they show up here. Environment variables are not read: a name such as `TF_BUILD` that MSBuild takes from the environment is listed and counts as empty, so the output does not depend on the machine. | An SDK or shared build file defines the property in a file slnfgen does not read, or the property comes from the environment or the command line. | Set the value under `properties` in the config if a reference depends on it, for example `"properties": { "TF_BUILD": "true" }` to get the CI behaviour. A `properties` entry applies to every project; see the example below. |
| GEN009 | warning | A project imports an SDK that `global.json` pins in `msbuild-sdks`, and the SDK's `Sdk.props` and `Sdk.targets` are not read. The message names the SDK and its version, the reason, and the undefined properties that the projects read after that import, which the SDK may define. The reasons are: the `msbuildSdks` option is off (the default); the package folder was not found; this version was not found in the package folder; a folder or file on the way is a symbolic link; or the name or the version is not a plain NuGet id or version (then the version is not shown). One finding per SDK, version and reason. The names are in `details` (with `-v`) and in the evidence. | The option is off, or the package folder does not hold the pinned version. slnfgen never restores or downloads a package. | Restore the repository once, so that the package is in the NuGet package folder, and set `"msbuildSdks": { "read": true }` in the configuration. See [msbuildSdks](configuration.md#msbuildsdks). Or set the properties that the SDK defines under `properties`. |
| GEN010 | info | A `ProjectReference` is kept, because it exists under some operating systems and not others. The message names the project that holds the reference, its target, and the operating systems that add it, as in `it exists only under windows`. One finding per edge. `doctor` shows it as `OK`, and `generate` shows it with `-v`. The exit code does not change. | A condition on `$(OS)` or on an operating-system function, such as `$([MSBuild]::IsOSPlatform('Windows'))`, makes the edge depend on the system. slnfgen evaluates all three systems by default, and keeps every edge that one of them adds. | Set `operatingSystems` in the configuration to the system that your build runs on, for example `["linux"]`. The edge is then no longer reported. Keep the default when the repository builds on several systems. For a condition on `$(OS)` alone, `properties.OS` also removes the edge. See [operating systems](configuration.md#operating-systems). |

#### GEN006 reasons

A GEN006 message names the file and the line, and gives one reason. Several GEN006 findings in one file are summarised as one finding,
`In 'F': N constructs could not be decided, the first at line L: ...`, and `-v` and the JSON `details` array list each of them. In the
JSON output, the `evidence` array of each finding gives the `kind` of the construct: `undecidedCondition`, `unsupportedFunction`,
`unsupportedConstruct`, `unreadImport`, `importLimit`, `wildcardLimit` or `dimensionLimit`. It also gives the file, the line, the
properties that the construct reads, and the projects that reach it. For `unsupportedFunction`, `function` names the function.

| Reason in the message | Meaning | What to do |
|---|---|---|
| `the condition on the reference could not be decided: the function 'X' is not supported; the reference is kept.`, or for a static member read without a call, `'[Class]::Member' is not a supported function; the reference is kept` | A condition calls a function that slnfgen does not evaluate. The reference is kept (`kind` is `unsupportedFunction`, and `function` is `X`). | Set the property that the condition reads under `properties`, or add the `ProjectReference` to the project file. The reference is real only if the condition is true in your build. |
| `the condition on the item group could not be decided: ...; its items are kept`. The same wording is used for a property group, an import (the file is read) and a `Choose` (every branch that may run is kept). | A condition uses syntax or a value that the evaluator cannot decide. The items are kept, and the branches that may run are kept. | Set the value under `properties`, or add the reference to the project file. |
| `the removal is not applied` | A `Remove` whose condition cannot be decided is not applied, so the reference it names stays. | Set the value under `properties`, or remove the `Remove` if it is not meant. |
| `the condition on item list X could not be decided: ...; its items are followed but not excluded` | An item of a named list (`<X Include=...>`) has an undecided condition. It is followed, and an `Exclude` does not drop it. | Set the value under `properties`. |
| `the import path is not decided: ...; the file is not read` | An `Import` path uses a property or a function that is not known, so the file is not read. | Set the property under `properties`, or use a literal path. |
| `Imported file 'F' could not be read.` or `Imported file 'F' could not be accessed: <reason>.` (for example `No such file or directory`), followed by the reason, such as `is not a regular file: it is a folder`, a missing file, a file that is not valid XML, a file with a DTD, or a file larger than 10 MB | The import cannot be read, so the references in it are unknown. | Fix the import, or add the `ProjectReference` to the project file. |
| `closes an import cycle, so the repeat is not read` | An import repeats a file on its own chain. The repeat is not read. | Break the cycle. |
| `the imports are nested deeper than 16 levels, so the rest is not read`; `the project imports more than 64 files, so the rest is not read`; `the project's files have more than 1000 Import elements in total, so the rest are not read`; `has more than 1000 Import elements: the first 1000 are read and the rest are ignored` | A limit of the import walk. The rest is not read. | Shorten the import chain, or add the references to the project file. |
| `the wildcard X matches more than 50000 files, so none of them is followed` | A wildcard matches too many files, so none is read or followed. | Narrow the pattern. |
| `the wildcard X walks more than 100000 folders`; `goes deeper than 128 folders`; `reads more than 1000000 entries`; `is past the 10000000 entries that the wildcards of one evaluation of the project may read`; `reaches a folder that cannot be read, such as a path that is too long` | A bound on the folders and entries that a wildcard walk reads. The walk stops, and none of the files it matches is read or followed. | Start the pattern at a narrower folder, avoid `**` over large trees, or name the files directly. |
| `the wildcard X or its Exclude is too complex: it has more than 64 segments after the first wildcard, so it is not expanded` | The pattern is too deep to expand. | Narrow the pattern, or name the projects directly. |
| `the project needs more evaluations for its dimensions (...) than the limit of 64; the first 64 are evaluated and the rest are not` (`dimensionLimit`) | The project would be evaluated more than 64 times, once for each combination of the operating system, configuration, platform and target framework that its statements read. The first 64 in a fixed order are evaluated, and the rest are not. The count is exact: each outer evaluation counts once, and each entry of `TargetFrameworks` that is enumerated counts once more. | Set the dimension under `properties` (`Configuration`, `Platform` or `TargetFramework`), set `operatingSystems`, or split the project. |
| `item list X would hold more than 50000 entries, so it is not decided`; `the removals and excludes of the item lists make more than 1000000 comparisons`; `the wildcard X of an item list has more than 256 removals`; `item list X would give a wildcard more than 256 excludes`; `the wildcard entries of the item lists would store more than 1000000 excludes in all`; `an Exclude that reads item list X would exclude more than 50000 paths`; `the Exclude of a reference to item list X would give a wildcard more than 256 excludes` | Limits on named item lists. The entries or removals past a limit are not applied. | Simplify the item lists, or name the projects directly. |
| `the evaluation found new imported files in N passes, so the rest is not read` | The evaluation reached its limit of 65 passes, each of which can find new imported files. | Shorten the chain of imports. |



### Example: a `properties` value that is right for one project only

In an ASP.NET Core repository a config value `"TargetFramework": "net10.0"` applies to every project. Arcade's `Components` build file then adds the `Assets` project to a `netstandard2.0` analyzer project, which is an extra edge: slnfgen does not know that the analyzer targets another framework. Without the config value, the `Assets` edge is missing for the projects that need it, because Arcade's `DefaultNetCoreTargetFramework` is not defined. Prefer defining the value in the project file when it is specific to that project. Exact evaluation of `properties` per project is planned.

### Filters (DOC040 to DOC043, SEL001, SEL002, GEN004)

| Id | Severity | Means | Usual cause | Fix |
|---|---|---|---|---|
| SEL001 | warning | Reported by `generate`. A pattern matches no project. | Misspelt name, wrong path, or a test pattern when no test project exists. | Names match file names without the extension. Paths use forward slashes and are relative to the solution. |
| SEL001 | error | Reported by `doctor`, same meaning. The exit code is 3. | Same as above. | Same as above. |
| DOC040 | info | Every pattern of the filter matches a project. | None. | None. |
| DOC040 | error | A filter's rules could not be applied. The message gives the reason. | A rule is invalid. | Fix the include and exclude rules of the filter. |
| SEL002 | warning | A selected project references a project that the filter excludes. The filter may not build. | An `exclude` removes a project that another listed project needs. | Exclude the referencing project too, or stop excluding the referenced one. |
| SEL003 | warning | Reported by `generate`. Projects in the filter reference each other in a cycle. The message names the filter where the cycle was found, so the same cycle reported for two filters gives two messages. | Same as DOC030. | Same as DOC030. |
| DOC041 | info | The exclusions of the filter break no reference. | None. | None. |
| DOC042 | info | The output folder can be written to. | None. | None. |
| DOC042 | error | The output folder cannot be written to. | No permission, or a regular file where the output folder or one of its parent folders should be. | Choose another `output.directory`, fix the permissions, or move the file out of the way. |
| DOC043 | info | The `.slnf` does not exist yet, or it lists only projects of the solution. | None. | Run `generate` to create the file. |
| DOC043 | warning | The `.slnf` lists a project that is no longer in the solution. | The project was removed from the solution. | Run `generate` to rewrite the file. |
| DOC043 | warning | The `.slnf` file cannot be read. | Not valid JSON, or not the shape of a solution filter. | Running `generate` replaces the file. Keep a copy first if it matters. |
| GEN004 | warning | Reported by `generate`. The `.slnf` exists but cannot be read, so it is treated as missing. The message names the file, for example `Filter file '...' does not match the expected format. It is treated as missing.` | Same as DOC043. | Writing the filter replaces the file. Keep a copy first if it matters. |

Note the ids you will see in practice. `doctor` reports a broken exclusion as `SEL002`, not as `DOC041`. `DOC041` is only the "no problem" line.

## Common errors

Each error message names the problem. The exit code tells a script which kind of problem it was.

| Message (shortened) | Exit code | Fix |
|---|---|---|
| `Config file '...' does not exist. Create it with 'slnfgen init'...` | 2 | Run `slnfgen init`, or pass the right path. |
| `The JSON property 'x' could not be mapped to any .NET member` | 2 | Remove or rename the property. The schema lists the valid names. |
| `Filter 'x' has output.fileName 'a/b.slnf' with a path separator` | 2 | Put the folder in `output.directory`. |
| `Filter 'x' has output.fileName 'a.txt' that does not end in .slnf` | 2 | Name the file with a `.slnf` ending. |
| `Two filters are named 'x'` | 2 | Give each filter a unique name. Names are compared without case. |
| `Filter name '../x' at $.filters[0].name is not a plain name` | 2 | Use a plain name, such as `backend`. The name is the default file name, so it cannot contain `/`, `\`, `:`, control or Unicode format characters, or be `.` or `..`. |
| `Filters 'a' and 'b' both write '...'` | 2 | Give one of them its own `output.fileName` or `output.directory`. The file names are compared without case. |
| `The filter at $.filters[0] is null.` | 2 | Remove the `null` or give the filter a name. |
| `Filter 'x' has a null entry at $.filters[0].include[0].` | 2 | Remove the `null` entry, or give it a `project`. |
| `The property 'RepoRoot' at $.properties.RepoRoot is null.` | 2 | Give the property a text value, or remove it. |
| `... the property 'name' appears more than once in the same object.` | 2 | Remove the repeated property. The file is refused, so no value is guessed. |
| `Filter 'x' has output.fileName 'CON.slnf' at ..., whose base name is a Windows device name` | 2 | Choose another `output.fileName`. The base name is the part before the first dot. |
| `Filter file '...' is a folder, not a regular file. slnfgen never reads or replaces it.` | 5 | Choose another output path, or move the folder, device or named pipe out of the way. |
| `Config file '...' is not a regular file: it is a folder.` (or a device, or a named pipe) | 2 | Pass the path of the configuration file, not of a folder or a special file. |
| `Config file '...' is 10485761 bytes, which is larger than the limit of 10 MB ...` | 2 | The configuration file and each `.slnf` are limited to 10 MB. Check that the path is the right file. |
| `Solution file '...' is not a regular file: it is a device.` | 4 | Point `solution` at the `.sln` or `.slnx` file. |
| `Solution file '...' is 104857601 bytes, which is larger than the limit of 100 MB ...` | 4 | Solution and project files are limited to 100 MB. |
| `Solution file '...' lists more than 200000 projects; the Project element on line N is past the limit.` | 4 | A `.slnx` file is read up to 200,000 projects. Split the solution into several solutions. |
| `Solution file '...' has a Path attribute longer than 4096 characters on line N.` | 4 | Shorten the path. The line number is in the message. |
| `The downloaded program does not run on this machine: ...` (from `slnfgen update`) | 6 | The new release was refused and nothing was changed. See [update failures](commands.md#update-failures). |
| `The release download timed out after N seconds. ...` (from `slnfgen update`) | 6 | The download was too slow. Run again on a faster connection. |
| `The top-level 'solution' is missing or blank...` | 2 | Set `solution`, or give every filter its own. |
| `The 'filters' list must contain at least one filter.` | 2 | Add a filter. |
| `Config file '...' does not match the expected format at $.filters[1].colour: the property 'colour' is not part of the format.` | 2 | Fix or remove the property at that JSON path. |
| `Config file '...' does not match the expected format: ...` (bad JSON syntax) | 2 | Fix the syntax at the line and position the message gives. |
| `Solution file '...' does not exist.` | 4 | Fix the `solution` path. It is relative to the config folder. |
| `No .sln or .slnx file was found in '...'` (from `init`) | 4 | Pass `--solution`. |
| `Found 2 solution files in '...'` (from `init`) | 2 | Pass `--solution` to choose one. |
| `Filter file '...' could not be accessed: Access to the path ... is denied.` | 5 | Fix the folder permissions, or choose another `output.directory`. |
| `--parallel expects a whole number, for example --parallel 4` | 2 | Use a whole number, `0`, or no number. |
| `Unknown option 'x'.` | 2 | Check the spelling. `slnfgen <command> --help` lists the options. |
| `Unexpected internal error: ...` | 70 | Run again with `-v` and report the message and the command. |
| `The attribute cannot be added because variable Version with value  would no longer be valid` (from `install.ps1`) | not applicable | Release 0.1.0's `install.ps1` was run through `iex` after a pipe. Use the one-liner in [install](install.md#install), or the download form in [install](install.md#download-read-then-run). The fix is in release 0.1.1. |
| `Version '...' does not match X.Y.Z or X.Y.Z-suffix` (from `install.ps1`) | 1 | Give `-Version` an exact version, such as `0.1.0` or `0.2.0-rc.1`. |

## Exit codes at a glance

| Code | Meaning |
|---|---|
| 0 | Success. Warnings do not change this. |
| 1 | `generate --check` found drift. |
| 2 | Config error or a bad option. |
| 3 | `doctor` found an error. |
| 4 | An input could not be read, or `generate` found an error. |
| 5 | A file could not be written, or the `.slnf` path is a folder, a device or a named pipe. |
| 6 | `update` failed. The installed file is unchanged. The update messages are listed in the update section of [commands](commands.md#exit-codes). |
| 70 | Unexpected internal error. |
| 130 | Cancelled with Ctrl+C. |

The full description is in [commands](commands.md#exit-codes).

## Problems that are not from slnfgen

- **Visual Studio does not show the filter.** Check that the `.slnf` is a valid JSON file (`dotnet sln <file>.slnf list` lists its projects). Visual Studio support for a `.slnf` that points at a `.slnx` is not verified. See [known limits](../README.md#known-limits).
- **A build fails after the filter is generated.** A filter is a list of projects to load. It does not build them. Run `doctor` first. A `SEL002` warning means the filter removes a project that another listed project needs.
