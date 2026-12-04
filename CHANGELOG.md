# Changelog

All notable changes to slnfgen are in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the version follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.3.0] - 2026-12-04

Closures can grow again (frameworks, configurations, platforms, operating systems, SDK-defined properties with `msbuildSdks`,
named lists, wildcard imports); a few extras that 0.2.0 kept under undecidable conditions are gone; run `slnfgen generate` and commit the result; `--check` fails until
you do. The closure now includes the projects that a condition on the target framework, the configuration, the platform or the
operating system selects.

### Added

- `properties` can set `OS`: `$(OS)` takes the configured value in every evaluation, as `-p:OS=` does in MSBuild, and a condition on
  `$(OS)` alone does not enumerate the operating systems. The operating-system functions are unchanged.
- The target framework, configuration, platform and operating system are evaluated. A project is evaluated for each value that its
  statements read, and the references are the union over the values. Without a value in `properties`, the configurations are
  `Debug` and `Release` and the platform is `AnyCPU`, as the SDK defines them. A value of `Configuration`, `Platform`,
  `TargetFramework` or `TargetFrameworks` under `properties` fixes that dimension for every project.
- A project is evaluated at most 64 times. When it needs more, one `GEN006` finding of kind `dimensionLimit` names the project, and
  the rest are not evaluated.
- `operatingSystems` in the configuration, with `windows`, `linux` and `osx` in any case. All three are evaluated when it is absent.
  An edge that only some of the systems add is kept and reported once as `GEN010` (information).
- `msbuildSdks` in the configuration, with `read` and `packageFolder`. With it off, which is the default, an SDK that
  `global.json` pins in `msbuild-sdks` and that a project imports is reported as `GEN009` (warning), with the properties that the
  SDK may define. With `"read": true`, the `Sdk.props` and `Sdk.targets` of the exact pinned version are read from the NuGet package
  folder, with the limits of the other imports. Nothing is restored, downloaded, run or written. The folder is `packageFolder`, else
  `NUGET_PACKAGES` when set, else `~/.nuget/packages`.
- `GEN008` (information): a solution entry that is a web site, such as `http://localhost:3961`, is reported and not read. No filter lists it.
- `GEN009` and `GEN010`, as above, and the `evidence` array of the JSON output for `GEN002`, `GEN003`, `GEN006` to `GEN010`. Each
  element names the kind of construct, its file and line, the properties it reads, the projects that reach it and the edges it keeps.
  Lists are capped at 50 sites, 20 projects, 50 edges and 200 elements per finding, and `truncated` says when a list was cut. The
  text output is unchanged. See [the JSON output](docs/commands.md#evidence-in-json-findings).
- Wildcards in an `Import` (`<Import Project="build\*.targets" />`) are expanded, in the order MSBuild imports the files. A
  pattern that matches no file imports nothing.
- Named item lists: an item with a name, such as `<Wanted Include="..." />`, is read by a `ProjectReference Include="@(Wanted)"`,
  also when the list is declared in the project file and read by an imported file. `Remove` of a named list is applied.
- Conditions can use more functions: the string functions `Trim`, `TrimStart`, `TrimEnd`, `ToLower`, `ToUpper`,
  `System.IO.Path::GetDirectoryName`, the operating-system functions (`IsOSPlatform`,
  `IsOSUnixLike`, `OperatingSystem.IsWindows()` and the rest), and the framework functions `GetTargetFrameworkIdentifier`,
  `GetTargetFrameworkVersion`, `GetTargetPlatformIdentifier` and `IsTargetFrameworkCompatible`. A function that is not supported,
  such as `RuntimeInformation.OSArchitecture`, is reported as `GEN006` of kind `unsupportedFunction`. (`StartsWith`, `EndsWith` and
  `Contains` were already in 0.2.0.)

### Changed

- A solution entry that is a web site is no longer a project. `generate` exits with 0 and reports `GEN008`, where 0.2.0 exited with 4
  and reported `GEN003` ("could not be read"). `doctor` exits with 0 and reports `GEN008`, where 0.2.0 exited with 3 and reported
  `DOC021` and `GEN003`.
- `GEN006` reports a condition that a function or a syntax keeps undecided, and an import that cannot be read, with the reasons in
  [the troubleshooting guide](docs/troubleshooting.md#gen006-reasons). A reference that a decided condition makes false is no longer
  in the closure; 0.2.0 kept it, under a condition it could not decide, with `GEN006`.
- A web site entry in a message, such as `GEN008`, shows only the scheme and host of an `http` or `https` address, taken after
  the last `@`, and only the scheme of any other address (`ftp`, `file`). Its user info, path, query and fragment are never
  printed, and an entry whose name is itself an address is not named. An address of any scheme is a web site entry, never a
  project path, so `GEN003` never prints one.
- `GEN007` no longer lists the dimension names: 0.2.0 reported `Configuration` and `OS` among the undefined properties (for example
  "3 properties are not defined ... Configuration, OS, SharedFolder"); they are evaluated now, so `GEN007` names only the
  properties that no file and no configuration defines.
- A property under `properties` whose name starts with `SlnfGen.` or `SlnfGen:`, in any case, is refused with exit code 2. slnfgen
  sets its own values under these names, so a user value would change how a project is evaluated.
- With `--format json`, an internal error writes one JSON error document, with the key `error`, on standard output, and no text
  error. The text error is printed only for text output.
- A wildcard import that matches files outside the solution folder reports the pattern and the number of matched files, never
  their names: a failure to read one of them, and any other finding or evidence about one of them, such as an undefined property
  it reads, is shown at the import. A file is outside by where its path leads once symbolic links are followed, so a link in the
  repository that points outside it does not make the files behind it inside.
- Limits against hostile repositories. A wildcard walk enters only the folders whose names the pattern can match; it visits at
  most 100,000 folders and 128 levels and reads at most 1,000,000 entries (files and folders listed). The walks of each evaluation
  of a project read at most 10,000,000 entries together; each evaluation has its own budget, so one project cannot use up
  another's and the output does not depend on `--parallel`. A named item list holds at most 50,000 entries and 256 excludes per
  entry, with at most 1,000,000 comparisons and 1,000,000 stored excludes per evaluation. Past a limit, `GEN006` says so and the
  construct adds nothing, or is kept when dropping it would be a guess.
- Text output shows a newline or a carriage return inside a name or a message as `\n` or `\r`. The next-line, line-separator and
  paragraph-separator characters, and the bidirectional embedding, override and isolate controls, are shown as `?`. The direction
  marks (U+200E, U+200F, U+061C) are printed as they are.
- The closures of some repositories are larger, and a few extras are gone. The closure is `generate`'s output, so run
  `slnfgen generate` and commit the result; `generate --check` fails until you do.
- Cost. The evaluation adds time and allocation to every run. End to end, on a framework-dependent `Release` build compared with 0.2.0
  built the same way (15 runs): sdk +5% to +7%, roslyn +5% to +7%, aspnetcore +12% on one worker (602 ms to 674 ms) and +4% to +7%
  on four workers. In process, the allocation of a text run is 1.07 times the 0.2.0 baseline for sdk, 1.04 for roslyn and 1.16 for
  aspnetcore. The released ReadyToRun binaries were timed against 0.2.0 on the same day, one filter with every project, single
  worker: sdk +10%, roslyn +9%, aspnetcore +26% (332 ms to 417 ms), iot +6%, garnet 0%; these are larger than the framework-dependent
  figures because the ReadyToRun run is itself shorter. The figures and their method are in
  [docs/performance.md](docs/performance.md#cost-of-the-evaluation-dimensions) and
  [docs/performance.md](docs/performance.md#end-to-end-readytorun-release-binaries-measured-2026-12-04). These are the figures that the maintainer reported
  for this change; the raw timing log is not in the repository.

### Fixed

- `and (` and `or (` in a condition are operators. 0.2.0 could not decide a condition such as
  `'$(X)' == 'x' and ('$(Y)' == 'y' or '$(Y)' == 'z')`: it kept its references with `GEN006`. It is now decided.
- The `TargetFrameworkVersion` of a .NET Framework target framework is `v4.7.2` for `net472`. 0.2.0 gave `v4.72`, so a condition on
  `v4.7.2` was false and the references under it were missed.

### Known limits

- Item transforms (`@()`, `%()`) and targets are not evaluated. A `Condition` that the evaluator cannot decide is reported as `GEN006`.
- A value of `OS` under `properties` sets `$(OS)`, as `-p:OS=` does in MSBuild. The operating-system functions keep the systems of
  `operatingSystems` and are not changed by it.
- An SDK is read only with `msbuildSdks` `read` set to `true`. Otherwise its undefined properties are reported as `GEN007` and
  `GEN009`.
- The Windows and macOS builds are exercised by CI only. This release was not run by hand on them.
- A property value in a project file loses its leading and trailing white space, where MSBuild keeps it, so a condition that compares
  such a value with a string that has spaces can differ from MSBuild. Values from `properties` are kept as they are.
- The memory target for the evaluation is not met: with the evidence on, the aspnetcore allocation is 1.24 times the stored 0.2.0
  figure, against a target of 1.20. The lean build is 1.16 times it. See
  [docs/performance.md](docs/performance.md#cost-of-the-evaluation-dimensions).


## [0.2.0] - 2026-12-02

Closures can grow: run `slnfgen generate` and commit the result; `generate --check` fails until you do. Project references that come from imported build files are followed, so `generate` includes the projects that MSBuild would reference.

### Added

- A wildcard in `Include` (`*`, `?`, `**`) in a project file or an imported file is expanded against the disk from the project folder, case-insensitively, honouring `Exclude` (also an item list defined earlier in the same file, as `@(Name)`). Only the files that are projects of the solution become edges. A pattern that matches more than 50,000 files adds none (`GEN006`); a pattern that matches nothing is `GEN002` information.
- `followImports` defaults to `true`. Project references in `Directory.Build.props`, `Directory.Build.targets` and plain literal `<Import>` elements (also inside imported files) are evaluated and followed. Set `"followImports": false` to get the 0.1.1 graph back.
- A small evaluator of MSBuild properties and items: properties in document order with config `properties` winning over every file, `MSBuildThisFileDirectory` per file, tri-state conditions (`==`, `!=`, `and`, `or`, `!`, `Exists()`, `HasTrailingSlash()`), `Choose`, the framework identifier from `TargetFramework` (or the first of `TargetFrameworks`), and the path functions `GetPathOfFileAbove`, `GetDirectoryNameOfFileAbove`, `NormalizePath`, `NormalizeDirectory` and `Path.Combine`.
- `GEN007` (warning) for a property that is read by a statement that can change a `ProjectReference` but is not defined. It counts as empty, as in MSBuild. One finding per run gives the count and the first ten names; every name, with its first use, is in the `details` of the finding (shown with `-v`, and in JSON). The hint says to set it under `properties`, and that environment variables are not read.
- `GEN006` and `GEN007` report only what can change a `ProjectReference`: a construct or an undefined property that only other statements read is not evaluated and not reported.
- `GEN006` now also covers a condition, an item or an import that cannot be decided (the reference is kept, or a `Remove` is not applied), and an `Include` longer than the reference limit (4,096 characters after property expansion) in a project or an imported file. One finding per file per run gives the count and the first line; the other lines are in `details`.
- JSON findings have an optional `details` array, written only for the summary findings.
- Limits on what a repository can make slnfgen read, each with a finding when it applies: an imported file is read with a 10 MB limit; at most 1,000 `Import` elements of one file, and 1,000 in all the files of one project, are read (`GEN006` beyond); a pattern or `Exclude` with more than 64 segments from its first wildcard on is not expanded (`GEN006`); a literal `Include` longer than 4,096 characters is reported as too long before it is parsed as a pattern. An XML error in an imported file names no element or text of that file. A failure about a file outside the solution folder, or reached through a link that leads outside it, says only that the file could not be read, so a finding does not reveal the size, kind or permissions of such a file. Paths of files inside the solution folder are shown relative to it.
- Developer tools, not part of the executable: `scripts/msbuild_closure.py` computes the closure that MSBuild itself evaluates, as ground truth for the accuracy tests (it runs the repository's MSBuild logic, so use it only on repositories you trust), and `scripts/make-solution.py` writes a `.slnx` for a folder of projects. See [docs/dev-commands.md](docs/dev-commands.md).

### Changed

- The release executables are published with ReadyToRun (precompiled code). On the development machine, `--version` takes 76 ms instead of 168 ms, and `generate` on the dotnet/sdk checkout takes 160 ms instead of 357 ms. The linux-x64 executable grows from 76.05 MB to 91.43 MB, and its archive from 32.93 MB to 38.01 MB. Output is byte-identical. The numbers for all three platforms are in [docs/releasing.md](docs/releasing.md).
- `GEN005` is reported only with `followImports` set to `false`.
- A property that is not defined no longer gives `GEN002`: it gives `GEN007`, and the reference is evaluated with an empty value.
- `ProjectPath` resolves `..` in absolute paths built from properties, so `$(MSBuildThisFileDirectory)../Lib/Lib.csproj` matches the project in the solution.

### Known limits

- Item transforms (`@()`, `%()`) in `Include`, `Update` and `Remove` are not evaluated, and targets are not. An item list read by an `Exclude` is followed only when it is defined earlier in the evaluation order.
- Environment variables and properties defined by the SDK or Arcade are not read, so they appear as `GEN007`. A `properties` value applies to every project; define project-specific values in the project file.
- The evaluator and the wildcard expansion add allocation to every run. The in-process allocation baselines of sdk and roslyn were re-measured once in this release: sdk 10.2 MB to 15.2 MB (+49%) and roslyn 23.8 MB to 33.1 MB (+39%) on one worker; aspnetcore 55.0 MB is unchanged as a baseline and its guard passes. In a fresh process, measured without ReadyToRun, import following adds 92 ms on sdk, 113 ms on roslyn and 213 ms on aspnetcore; with ReadyToRun it adds about 35, 61 and 134 ms to a run that is itself about twice as fast. The figures and the reasons are in `docs/performance.md`, 'Cost of import following'. Set `"followImports": false` to get the 0.1.1 cost and graph.

## [0.1.1] - 2026-12-01

A fix release for the Windows install line, and for a rare crash of the progress display.

### Fixed

- `install.ps1` failed when it was run as `irm ... | iex`, with "The attribute cannot be added because variable Version with value would no longer be valid". The version check is now in the install itself, so the parameter block is valid in that form, and the install is refused with a message that names the accepted forms when the version is not exact. The Windows one-liner in the README and in [docs/install.md](docs/install.md) is now `& ([scriptblock]::Create((irm ...)))`, which also takes `-Version` and `-Dir`.
- Run in a session, `install.ps1` removes the variables and functions it defines when it ends, so a failure leaves the session as it was. A failure is reported as an error, not as an exit that closes the terminal.
- The progress display could keep redrawing after its work had finished, because of a defect in Spectre.Console's refresh thread. A redraw after the console was closed crashed the process with an `ObjectDisposedException`. It showed up as a rare crash of the Windows unit tests. The display now redraws on its own thread and waits for it to stop before the command goes on, also on failure and on cancellation. Output and exit codes are the same.

## [0.1.0] - 2026-12-01

The first release. It is distributed through GitHub Releases only. It is not on NuGet.

### Added

- `slnfgen generate` writes one `.slnf` solution filter per filter in the config. It reads `.sln` and `.slnx` files and never writes them.
- `generate --dry-run` shows what would be written and writes nothing.
- `generate --diff` shows the projects that each filter adds and removes compared with the file on disk.
- `generate --check` exits with 1 when a committed filter differs from the solution, so CI can catch drift. It never writes a file.
- `generate --parallel [N]` reads project files with N workers. A bare `--parallel` uses the processor count. Without the option the run is single-threaded.
- `slnfgen doctor` checks the config, the solutions and the filters without writing a file. Each finding has an id (`DOCnnn`, `GENnnn`, `SELnnn`), and [docs/troubleshooting.md](docs/troubleshooting.md) explains each one.
- `slnfgen init` creates a starter `slnfgen.json` that points at a solution.
- `slnfgen schema` prints the JSON Schema of the config file.
- Config file `slnfgen.json` with filters, `include` and `exclude` rules, `withDependencies` on each rule, a per-filter solution, a per-filter output file, and `properties` for `$(Name)` in project paths.
- Projects are matched by name, by path, or by glob.
- `--format json` on `generate`, `doctor` and `init` prints one JSON document and nothing else.
- `--no-animation`, `-v` and `-q` on `generate`, `doctor` and `init`.
- Exit codes are documented in [docs/commands.md](docs/commands.md#exit-codes).
- Documentation in `README.md` and `docs/`: commands, configuration, architecture, performance, and troubleshooting.
- An agent skill for using slnfgen, in `skills/slnfgen/`.
- Engineering: the build treats warnings as errors, the analyzers run in every build, and architecture tests check the layer rules. The unit tests run on Linux and Windows in CI. The integration tests run against pinned dotnet/sdk, dotnet/roslyn and dotnet/aspnetcore checkouts.
- A release pipeline. Each release has three self-contained single-file executables (linux-x64, win-x64, osx-arm64), a `SHA256SUMS` file, and a build provenance attestation for each archive.
- `scripts/install.sh` (Linux and macOS) and `scripts/install.ps1` (Windows PowerShell 5.1 and PowerShell 7) install the latest release, or the one given with `--version` or `-Version`, into a folder you own. They check the archive's SHA-256 digest before anything is extracted or run, stop extracting the executable at 300 MiB, create their temporary file with a fresh name, refuse a release base with a user name, a query or a fragment, print control characters from release files as `?`, need no administrator rights, and are attached to each release. See [docs/install.md](docs/install.md).
- `.slnx` files are read by slnfgen's own streaming reader, and `.sln` files by the Microsoft library. A `.slnx` project with an extension that the library does not know, such as `.proj` or `.pyproj`, is listed like any other project. Reading is linear: a 50,000-project synthetic solution took 3 s here, against 375 s with the library (see [docs/performance.md](docs/performance.md)). A `.slnx` file with more than 200,000 projects, or a `Path` longer than 4,096 characters, is refused with its line.
- `slnfgen update` installs the latest stable release in place, or the version given with `--version`. `--check` only reports. It reads only the release files over HTTPS, with a total time limit of 60 seconds for `SHA256SUMS` and 300 seconds for the archive. It checks the digest, runs the downloaded program with `--version`, and only then replaces the executable. A program that does not run, or that prints another version, is refused and the installed file stays as it was. It exits with 6 when the update fails.

### Known limits

- MSBuild is not evaluated. Conditions, imports (`<Import>`), wildcards in `Include`, and `Update` and `Remove` items are reported as warnings and not applied. A project reference that comes only from an import is not followed.
- Parsing a `.sln` file is quadratic in the number of projects, according to the review's measurement. At tens of thousands of projects in one `.sln` solution, a run is slow. A `.slnx` file is not affected.
- macOS binaries are not signed or notarized. A file downloaded with a browser gets a Gatekeeper warning.
- Linux binaries target glibc. musl (Alpine) is not supported.
- Nobody has run the Windows and macOS builds by hand. CI runs the Windows unit tests, and an install and update end-to-end job on Linux, macOS and Windows runners. The integration tests against the real repositories run on Linux only.
- There is no package-manager distribution (winget, Homebrew, Scoop, apt) and no NuGet package.
