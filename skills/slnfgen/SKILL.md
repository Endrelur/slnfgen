---
name: slnfgen
description: Use when generating .slnf filters. Runs generate and doctor.
---

# slnfgen

Use this skill to write, check and repair Visual Studio solution filters (`.slnf`) with the `slnfgen` tool.

A filter lists the projects that Visual Studio loads. `slnfgen` builds each filter from a JSON config and the solution. It never changes the `.sln` or `.slnx` file.

## When to use it

- The user wants a solution filter, a `.slnf`, or a smaller solution view.
- A committed `.slnf` is stale, or CI should fail when it drifts.
- A `slnfgen` command failed, or `doctor` reports a finding.

## Run the tool

Use the first form that works:

```bash
slnfgen --version                                   # installed on PATH
dotnet run --project <repo>/src/SlnfGen.Cli -- --version   # from a clone
dotnet <repo>/src/SlnfGen.Cli/bin/Debug/net10.0/slnfgen.dll --version   # after dotnet build
```

A release binary from the install script needs no .NET runtime. A build from source needs the .NET 10 SDK to build and the .NET 10 runtime to run.

## Install or update the tool

If no form above works, install the latest release. The script checks the archive's SHA-256 digest before it runs anything, and it needs no root access. The default folder is `~/.local/bin` on Linux and macOS, and `%LOCALAPPDATA%\slnfgen\bin` on Windows.

```bash
curl -fsSL https://github.com/Endrelur/slnfgen/releases/latest/download/install.sh | sh     # Linux and macOS
& ([scriptblock]::Create((irm https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1)))   # Windows, PowerShell
```

- Pin a version with `sh install.sh --version 0.1.0`, or `-Version 0.1.0` on Windows.
- The script prints a PATH line when its folder is not on PATH. Add that line, then open a new shell. The Windows script never changes PATH itself.
- `slnfgen update --check` exits with 1 when a newer stable release exists. `slnfgen update` installs it. Exit code 6 means the update failed and the installed file is unchanged. Do not copy an archive into place by hand, and do not run an archive whose digest does not match `SHA256SUMS`.
- The install scripts never run as root and never ask for elevated rights. Keep it that way.

## Write the config

Name it `slnfgen.json`, next to the solution, or create it with `init` (step 1 below).

```json
{
  "solution": "src/MyApp.slnx",
  "filters": [
    {
      "name": "backend",
      "include": [ { "project": "MyApp.Api", "withDependencies": true } ],
      "exclude": [ { "project": "**/*.Tests" } ]
    }
  ]
}
```

Facts about the format:

- `filters` is required, and it needs at least one filter.
- `solution` is required, unless every filter has its own `solution`. It is a path to a `.sln` or `.slnx`.
- `name` is required. Names are unique, and they are compared without case. A name is also the default file name, so it is a plain name: no `/`, `\`, `:`, control or Unicode format characters, and not `.` or `..`. A name that would be a Windows device name (`CON`, `NUL`, `COM1` and so on) is refused.
- `include` starts the filter. When it is empty or missing, every project in the solution starts it.
- `exclude` removes projects. **Exclude always wins.**
- `withDependencies` defaults to `false`. When `true`, the rule also applies to the projects the match references, all the way down.
- A `project` value with no `/`, `\` or `*` is a project name, without the extension, case-insensitive. Any other value is a glob against the path relative to the solution folder. `**` matches any folders.
- `output.directory` defaults to the config folder. `output.fileName` defaults to `<name>.slnf`. It must end in `.slnf`, must not contain a separator, `:` or a control or Unicode format character, and its base name must not be a Windows device name.
- Relative paths are relative to the config file. This includes a `properties` value that is a path.
- `properties` gives text for `$(Name)` in project references, for example `"properties": { "RepoRoot": "." }`. A value is a path when it is `.`, `..`, starts with a separator or a drive letter, or contains `/` or `\`. A path is resolved against the config file folder. Any other value is text, used as written. `$(MSBuildThisFileDirectory)` is built in.
- Comments and trailing commas are allowed.
- `operatingSystems` names the systems whose conditions are evaluated: `windows`, `linux`, `osx`. All three by default. Each named system is one evaluation; an edge that only some of them add is reported as `GEN010`. An empty list or an unknown name is exit 2.
- `msbuildSdks` is off by default. `{ "read": true, "packageFolder": "<folder>" }` reads the SDKs that `global.json` `msbuild-sdks` pins, from the NuGet package folder (default `NUGET_PACKAGES`, else `~/.nuget/packages`). Nothing is restored, downloaded or run. Without it, each pinned SDK is reported as `GEN009`.
- A value for `Configuration`, `Platform`, `TargetFramework` or `TargetFrameworks` under `properties` fixes that dimension for every project. Without one, the union over `Debug` and `Release`, the platform values and the frameworks of the project is kept.
- Unknown properties are errors. So is a property name that appears twice in one object.
- `slnfgen schema` prints the full JSON Schema.

## The workflow

Run the steps in order. Each one is safe to repeat.

1. **Create the config.** `slnfgen init -s <solution>` writes `slnfgen.json` with one `default` filter that lists every project of the solution. Add `exclude` rules to leave projects out. Use `-s` when the folder holds more than one solution. Without `-s`, the folder must hold exactly one.
2. **Preview.** `slnfgen generate --dry-run --diff` shows what would change. It writes nothing.
3. **Write.** `slnfgen generate` writes the `.slnf` files.
4. **Check.** `slnfgen generate --check` exits with 1 when a file on disk differs from the config. Use it in CI. It writes nothing.
5. **Health.** `slnfgen doctor` checks the config, the solution, the graph and the filters. It writes nothing.

Use `-q` to see only warnings, errors and the decisive line. Use `-v` to see timings and info findings.

## Read the exit code

| Code | Meaning | What to do |
|---|---|---|
| 0 | Success. Warnings can still be printed. | Read the warnings. Fix them when they matter. |
| 1 | `generate --check` found drift. | Run `slnfgen generate` and commit the changed `.slnf` files. |
| 2 | Config error, or a bad option. | Read the message. It names the filter or option. Fix the config or the command. |
| 1 | `update --check` found a different release. | Run `slnfgen update` to install it. |
| 3 | `doctor` found an error. | Fix each `ERROR` line, then run `doctor` again. |
| 4 | An input could not be read. `generate` also returns 4 when a finding is an error. | Check the `solution` path and the project files. The filters may be incomplete. |
| 5 | A `.slnf` or its folder could not be written. | Fix the permissions, or change `output.directory`. |
| 6 | `update` failed; the installed file is unchanged. | Read the message. Check the network and `SLNFGEN_RELEASE_BASE_URL`, or use the install script to repair the install. |
| 70 | Internal error. | Run with `-v` and report the message. |
| 130 | Cancelled. | Run again. |

## Read the findings

Each finding has an id, a severity and a hint. The lines look like `WARN  SEL002 ...` in `doctor`, and `SEL001 warning: ...` in `generate`.

| Id | Severity | Meaning | Fix |
|---|---|---|---|
| SEL001 | warning in generate, error in doctor | A pattern matches no project. | Check the spelling. Use forward slashes in paths. Remove the rule when it is stale. |
| SEL002 | warning | A selected project references a project that the filter excludes. The filter may not build. | Exclude the referencing project too, or stop excluding the referenced one. |
| SEL003 | warning | Projects in the filter reference each other in a cycle. | Remove one reference from the cycle. |
| GEN001 | warning | A project references a project that is not in the solution. | Add it to the solution, or accept the warning. |
| GEN002 | warning (info for an `Import` or a wildcard that matches no file) | A reference was skipped, for example an empty `Include`, or an `Import`. A wildcard that matches no file adds no project. With `followImports` set to `false`, a `Condition` or an `Update` is reported too. | Use a literal path. An `Import` and a no-match wildcard are information only, shown with `-v`. For a property, see GEN007. |
| GEN005 | warning | Only with `"followImports": false`: an imported file declares `ProjectReference` items that are not followed. | Remove `followImports: false`, or add the references to the project file. |
| GEN006 | warning | Something that can change a `ProjectReference` could not be decided: a condition calls a function that slnfgen does not evaluate, an import cannot be read, or a limit stopped the evaluation (`dimensionLimit` at 64 evaluations per project, a wildcard of more than 50,000 files). The reference is kept where it can be. | Set the value under `properties`, fix the import, add the reference to the project file, or narrow the pattern. The reasons are in the troubleshooting guide. |
| GEN007 | warning | A property that a reference depends on is not defined, so it counts as empty, as MSBuild does. | Set it under `properties` in the configuration. |
| GEN009 | warning | A project imports an SDK that `global.json` `msbuild-sdks` pins, and the SDK's `Sdk.props` and `Sdk.targets` are not read (the option is off, or the package is not in the package folder). It names the undefined properties that the SDK may define. | Restore the repository once, and set `msbuildSdks` `read` to `true`; or set those properties under `properties`. |
| GEN010 | info | A reference exists under some operating systems and not others; the edge is kept. It names the systems that add it. Shown in `generate` with `-v`. | Set `operatingSystems` to the system the build runs on, if the view should be one system. |
| GEN003 | error | A project file cannot be read. Exit code 4. | Fix the XML of that project file. |
| GEN008 | info | A solution entry is a web site (an `http` or `https` address), not a project file. It is not read and no filter lists it. | None needed. Exit code 0. |
| GEN004 | warning | A `.slnf` cannot be read and is treated as missing. | Running `generate` replaces it. Keep a copy first if it matters. |
| DOC010 | error | The config cannot be loaded. | Fix the named setting. |
| DOC020 | error | The solution cannot be read. | Fix the `solution` path. It is relative to the config folder. |
| DOC021 | error | A project in the solution is missing on disk. | Remove it from the solution, or restore the file. |
| DOC030 | warning | A cycle, or two projects with the same name. | Break the cycle, or rename one project. |
| DOC040 | error | A filter's rules cannot be applied. | Fix the include and exclude rules. |
| DOC042 | error | The output folder cannot be written. | Change `output.directory`, or fix the permissions. |
| DOC043 | warning | A `.slnf` lists a project that is no longer in the solution, or cannot be read. | Run `generate`. |

Lines marked `OK` need no action.

## Machine-readable output

Add `--format json` to `generate`, `doctor` or `init`. Stdout then holds one JSON document.

- `generate`: `{ "filters": [ { "name", "outputPath", "projectCount", "change", "written", "added", "removed", "solutionPathChanged" } ], "findings": [ { "id", "severity", "message", "hint", "details"?, "evidence"? } ], "hasDrift": bool }`. `change` is `new`, `changed` or `unchanged`. `evidence` is present for GEN002, GEN003, GEN006 to GEN010: each element has `kind`, `file`, `line`, `properties`, `function`, `dimension`, `sites`, `projects`, `edges` and their counts, capped at 50 sites, 20 projects and 50 edges per element and 200 elements per finding (see `docs/commands.md`).
- `doctor`: `{ "findings": [ { "id", "severity", "message", "hint" } ], "hasErrors": bool }`. The document is an object, not an array.
- `init`: `{ "configPath", "solutionPath" }`.
- A command that fails with a use case error prints `{ "error": { "code", "message", "path" } }`. The codes are lower case, for example `confignotfound`, `solutionnotfound`, `outputwritefailed`.
- Usage errors (unknown options, bad values) print text, even with `--format json`.

`schema` takes no options.

## Pitfalls

- **Bare `--parallel` before the config path.** `generate --parallel slnfgen.json` fails with exit 2. Put the path first.
- **`doctor` error on a pattern that matches nothing.** If a rule's pattern matches no project, `doctor` reports `SEL001` as an error and exits 3. Fix the pattern, or remove the rule. The `init` starter has no rules, so it does not trigger this.
- **`properties` relative to the config file.** `"RepoRoot": "."` means the folder of the config file. A config in a subfolder needs `"RepoRoot": ".."` to name the solution folder. A bare name such as `src` is text, not a path: write `./src`.
- **Filters are not builds.** A filter lists projects. It does not build them. Run `doctor`, and check `SEL002`.
- **Visual Studio and `.slnx`.** A `.slnf` that points at a `.slnx` is accepted by `dotnet sln <file>.slnf list`. Visual Studio's behaviour with it is not verified. Say so when reporting.
- **Errors still write files.** `generate` writes the filters even when it returns 4. Check the exit code.
- **Operating systems.** A `GEN010` means the edge exists on some systems only. The default keeps the union of windows, linux and osx. To see one system, set `operatingSystems`. `properties.OS` sets `$(OS)` as `-p:OS=` does in MSBuild, but not the operating-system functions: those follow `operatingSystems`.
- **Not published.** There is no `dotnet tool install slnfgen` yet. Build from the repository.

## Report back

When you finish, tell the user:

- the command you ran and its exit code,
- the finding ids you saw and what you changed,
- whether `generate --check` now exits 0.
