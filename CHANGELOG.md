# Changelog

All notable changes to slnfgen are in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the version follows [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed

- `slnfgen update` runs the downloaded program with `--version` before it replaces the installed file. A program that does not run, or that prints another version, is refused with exit 6, and the installed file is unchanged.
- Each download in `slnfgen update` has one total time limit: 60 seconds for `SHA256SUMS` and 300 seconds for the archive. A download that is slower than its limit stops with a timeout message.
- A `.slnx` file with more than 200,000 projects, or a `Path` attribute longer than 4,096 characters, is refused with its line.
- `.slnx` files are read by slnfgen's own streaming reader, and `.sln` files by the Microsoft library, as before. A `.slnx` file is streamed, not loaded into a string.

### Fixed

- The install scripts create their temporary file with a fresh name, so that a symbolic link placed at a guessable name cannot redirect the copy. `install.sh` stops extracting the executable at 300 MiB, as `slnfgen update` does, and `install.ps1` counts the bytes it copies.
- The install scripts refuse a release base with a user name, a query or a fragment, and print control characters from release files as `?`.
- `slnfgen update` refuses an empty executable in an archive with a message, removes its temporary file when extraction fails unexpectedly, and no longer throws for a release archive name that is shorter than its prefix and suffix.
- `install.ps1` loads `System.IO.Compression` in Windows PowerShell 5.1.
- A `.slnx` project with no `Type` attribute and an extension that the Microsoft library does not know, such as `.proj` or `.pyproj`, no longer makes the whole solution unreadable. The project is listed, and its file is read as an MSBuild project.
- Reading a large `.slnx` file is no longer quadratic. A 50,000-project synthetic solution took 375 s with the library and 3 s with the own reader on the machine in [docs/performance.md](docs/performance.md).

## [0.1.0]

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
- `scripts/install.sh` (Linux and macOS) and `scripts/install.ps1` (Windows PowerShell 5.1 and PowerShell 7) install the latest release, or the one given with `--version` or `-Version`, into a folder you own. They check the archive's SHA-256 digest before anything is extracted or run, need no administrator rights, and are attached to each release. See [docs/install.md](docs/install.md).
- `slnfgen update` installs the latest stable release in place, or the version given with `--version`. `--check` only reports. It reads only the release files over HTTPS, checks the digest before it replaces the executable, and exits with 6 when the update fails.

### Known limits

- MSBuild is not evaluated. Conditions, imports (`<Import>`), wildcards in `Include`, and `Update` and `Remove` items are reported as warnings and not applied. A project reference that comes only from an import is not followed.
- Parsing a `.sln` file is quadratic in the number of projects, according to the review's measurement. At tens of thousands of projects in one `.sln` solution, a run is slow. A `.slnx` file is not affected.
- macOS binaries are not signed or notarized. A file downloaded with a browser gets a Gatekeeper warning.
- Linux binaries target glibc. musl (Alpine) is not supported.
- The Windows build was not run by hand. The Windows unit tests run in CI. The integration tests run on Linux only.
- There is no package-manager distribution (winget, Homebrew, Scoop, apt) and no NuGet package.
