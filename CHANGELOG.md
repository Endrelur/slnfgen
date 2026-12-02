# Changelog

All notable changes to slnfgen are in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the version follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

Closures can grow: run `slnfgen generate` and commit the result; `generate --check` fails until you do. Project references that come from imported build files are followed, so `generate` includes the projects that MSBuild would reference.

### Added

- A wildcard in `Include` (`*`, `?`, `**`) in a project file or an imported file is expanded against the disk from the project folder, case-insensitively, honouring `Exclude` (also an item list defined earlier in the same file, as `@(Name)`). Only the files that are projects of the solution become edges. A pattern that matches more than 50,000 files adds none (`GEN006`); a pattern that matches nothing is `GEN002` information.
- `followImports` defaults to `true`. Project references in `Directory.Build.props`, `Directory.Build.targets` and plain literal `<Import>` elements (also inside imported files) are evaluated and followed. Set `"followImports": false` to get the 0.1.1 graph back.
- A small evaluator of MSBuild properties and items: properties in document order with config `properties` winning over every file, `MSBuildThisFileDirectory` per file, tri-state conditions (`==`, `!=`, `and`, `or`, `!`, `Exists()`, `HasTrailingSlash()`), `Choose`, the framework identifier from `TargetFramework` (or the first of `TargetFrameworks`), and the path functions `GetPathOfFileAbove`, `GetDirectoryNameOfFileAbove`, `NormalizePath`, `NormalizeDirectory` and `Path.Combine`.
- `GEN007` (warning) for a property that is read by a statement that can change a `ProjectReference` but is not defined. It counts as empty, as in MSBuild. One finding per run gives the count and the first ten names; every name, with its first use, is in the `details` of the finding (shown with `-v`, and in JSON). The hint says to set it under `properties`, and that environment variables are not read.
- `GEN006` and `GEN007` report only what can change a `ProjectReference`: a construct or an undefined property that only other statements read is not evaluated and not reported.
- `GEN006` now also covers a condition, an item or an import that cannot be decided (the reference is kept, or a `Remove` is not applied), and an `Include` longer than the reference limit (4,096 characters after property expansion) in a project or an imported file. One finding per file per run gives the count and the first line; the other lines are in `details`.
- JSON findings have an optional `details` array, written only for the summary findings.

### Changed

- `GEN005` is reported only with `followImports` set to `false`.
- A property that is not defined no longer gives `GEN002`: it gives `GEN007`, and the reference is evaluated with an empty value.
- `ProjectPath` resolves `..` in absolute paths built from properties, so `$(MSBuildThisFileDirectory)../Lib/Lib.csproj` matches the project in the solution.

### Fixed

- A wildcard pattern with many `**` segments could take minutes against a deep tree; the matcher now remembers the states it has failed in, so it finishes at once.
- An `Include` of 50,000 `**` segments crashed the process with a stack overflow. A literal `Include` longer than 4,096 characters is now reported as too long before it is parsed as a pattern, consecutive `**` count as one, the matcher no longer recurses, and a pattern or `Exclude` with more than 64 segments from its first wildcard on is not expanded (`GEN006`).
- A chain of imports with many missing files made each project evaluate twice with tens of thousands of extra files: 5,000 projects sharing 64 files of 1,000 imports took 71.5 s, and now take 4.0 s. One project reads at most 1,000 `Import` elements in all its files (`GEN006` beyond).
- A symbolic link inside the solution folder to a file outside no longer reveals the size, existence, kind or permissions of that file: such a file, and a file outside that is not XML, is reported only as "could not be read".
- The warning for a file with more than 1,000 `Import` elements says that the first 1,000 are read.
- `scripts/msbuild_closure.py --json` refuses a path whose folder is a link into the evaluated repository; before, it could overwrite a file of the repository.
- An imported file is read with the 10 MB limit, and at most 1,000 Import elements of one file are read; a file with more gets a `GEN006`. A 9 MB file with 308,000 imports took 5.5 s and 650 MB before, and 0.45 s and 57 MB now.
- An XML error in an imported file names no element or text of that file, and a failure about an imported file outside the solution folder says only that the file could not be read.
- Paths of files inside the solution folder are shown relative to it in `GEN006` findings.
- `scripts/msbuild_closure.py --stub-missing-imports` never creates a placeholder through a link that leads outside the scratch copy, and `--json` refuses a target that is a link, a folder, a device or a pipe.
- `scripts/make-solution.py` refuses a folder name with a control character, which XML cannot hold, and exits 2.

- A file reached through `GetPathOfFileAbove` with `..` in its folder was reported as an import cycle, and its references were skipped.
- A bare condition such as `Condition=" $(IsTestProject) "` is false when the property is empty, as in MSBuild.

### Known limits

- Item transforms (`@()`, `%()`) in `Include`, `Update` and `Remove` are not evaluated, and targets are not. An item list read by an `Exclude` is followed only when it is defined earlier in the evaluation order.
- Environment variables and properties defined by the SDK or Arcade are not read, so they appear as `GEN007`. A `properties` value applies to every project; define project-specific values in the project file.
- The evaluator and the wildcard expansion add allocation to every run. The in-process allocation baselines of sdk and roslyn were re-measured once in this release: sdk 10.2 MB to 15.2 MB (+49%) and roslyn 23.8 MB to 33.1 MB (+39%) on one worker; aspnetcore 55.0 MB is unchanged as a baseline and its guard passes. The wall-time figures and the reasons are in `docs/performance.md`, 'Cost of import following'. Set `"followImports": false` to get the 0.1.1 cost and graph.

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
