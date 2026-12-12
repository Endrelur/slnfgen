# AGENTS.md

Rules and facts for AI coding agents working in this repository. This file is the source of truth. `CLAUDE.md` points here. Human contributors: see [CONTRIBUTING.md](CONTRIBUTING.md).

## What the project is

slnfgen is a .NET 10 command-line tool. It writes Visual Studio solution filters (`.slnf`) from a JSON config (`slnfgen.json`). It reads `.sln` and `.slnx` files and never writes them. Commands: `generate`, `doctor`, `init`, `schema`, `update`.

Status: the first implementation. Not published to NuGet. Releases go to GitHub Releases through `.github/workflows/release.yml`; see `docs/releasing.md`.

## Repository map

```text
src/SlnfGen.Domain/          results, projects, graph, filters, findings. References nothing.
src/SlnfGen.Contracts/       public interfaces and request/report types. References Domain.
src/SlnfGen.Application/     use cases, selection, diff, doctor checks, shared solution loading (Solutions). Internal. References Contracts, Domain.
src/SlnfGen.Infrastructure/  config, solution and project XML, .slnf store. Internal. References Contracts, Domain.
src/SlnfGen.Cli/             commands, renderers, progress, exit codes, composition root. Assembly: slnfgen.
src/SlnfGen.slnx             the solution file (includes tests and benchmarks)
tests/                       Domain, Application, Infrastructure, Cli, ArchitectureTests, IntegrationTests
benchmarks/                  BenchmarkDotNet project, not in the PR gate
schema/slnfgen.schema.json   committed config schema, generated from Infrastructure/Configuration types
scripts/check-cpm.sh         fails on a PackageReference that sets a version
scripts/install.sh           the Linux and macOS installer, attached to each release (docs/install.md)
scripts/install.ps1          the Windows installer, attached to each release
docs/                        user docs. docs/dev-commands.md is the command list.
skills/slnfgen/              installable agent skill for using the tool
openspec/changes/initial-implementation/   proposal, design, tasks, specs (the approved plan)
```

## Commands (run from the repository root)

```bash
dotnet build src/SlnfGen.slnx -warnaserror
dotnet test src/SlnfGen.slnx -- --filter-not-trait "Category=Integration" --ignore-exit-code 8
dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8
dotnet format src/SlnfGen.slnx --verify-no-changes
scripts/check-cpm.sh
dotnet run --project src/SlnfGen.Cli -- <command> [options]
SLNFGEN_UPDATE_SCHEMA=1 dotnet test tests/SlnfGen.Infrastructure.Tests   # regenerate the schema
```

- SDK: 10.0.100 or later in the 10.0 band (`global.json`).
- Per project: `dotnet test tests/SlnfGen.Application.Tests -- --filter-not-trait "Category=Integration"`.
- One class: `dotnet test tests/SlnfGen.Domain.Tests --filter "FullyQualifiedName~ResultTests"`.
- Exit code 8 from the test runner means a project ran zero tests. `--ignore-exit-code 8` ignores only that.

## Non-negotiable rules

- **Layers.** Domain references nothing. Contracts references Domain. Application and Infrastructure reference Contracts and Domain, never each other. Only `Program.cs` and `Composition/` in Cli call `AddApplication()` and `AddInfrastructure()`.
- **Contracts-only registration.** Register `services.AddX<IContract, Implementation>()`. Never register a concrete type. The consumers depend on interfaces from Contracts.
- **Internal implementations.** Application and Infrastructure classes are `internal sealed`. The public API of those assemblies is the `Add...()` extension methods.
- **Decorators** use `Decorate<TService, TDecorator>()` (Cli/Composition). Decorate coarse operations only.
- **Result, not exceptions.** Fallible operations return `Result` or `Result<T>` with an `Error`. Exceptions are caught only at the Infrastructure boundary and converted. `BannedSymbols.txt` bans throwing helpers in Domain and Application. Tests assert on Result values.
- **Primary constructors** for classes with dependencies or values (IDE0290 is a warning). Parameters are never reassigned. A transformed value goes in its own field.
- **XML summaries** on every type, public or internal. The summary says what the type is for, not how it works. Public members of Contracts and Domain need one too (CS1591 is an error).
- **Readability.** Name intermediate values. Named arguments for `true`, `false`, `null`, numbers and same-typed arguments (MA0003). Block bodies for methods with logic. No nested ternaries. Split long LINQ chains. Explicit types unless apparent. Comments say why, not what.
- **Usings.** Alphabetical, `System` not first, no blank-line groups, outside the namespace, no unused usings (IDE0005 is an error). File-scoped namespaces.
- **Whitespace.** LF, UTF-8 without BOM, 4 spaces, final newline, no trailing spaces, one blank line between members, Allman braces, always braces. Aim for 120 columns; the build does not enforce it. IDE2000 and IDE0055 are errors.
- **Input files.** Read the config, `.slnf`, solution and project files through `Infrastructure/Files/BoundedFileReader`, which accepts only a regular file within its size limit (`FileSizeLimits`). Never call `File.ReadAll*` or open an input path directly: a device or a named pipe blocks or never ends.
- **Warnings are errors.** Never weaken an analyzer, change a severity to hide a finding, or add `NoWarn` to get a build through. A suppression needs a `Justification` or a comment in `.editorconfig` and a reason.
- **CPM.** Versions only in the root `Directory.Packages.props`. No `Version` on a `PackageReference`. `scripts/check-cpm.sh` enforces it.
- **Props file names** are lowercase: `Directory.Build.props`, `Directory.Packages.props`. Linux MSBuild does not find `.Props`.

## Adding things

- **CLI option:** add a `[CommandOption]` property with `[Description]` to the command's settings class, pass it through `ToRequest`, add it to the Contracts request, use it in the use case, then add a test in `Cli.Tests/Commands/<Cmd>/`. Document it in `docs/commands.md`. A request-level option reaches selection only by extending the Contracts request and the `ISelectionResolver.Resolve` signature (`SlnfGen.Contracts/Filters/ISelectionResolver.cs`), passed down from `GenerateFiltersUseCase` through `FilterRunner`; otherwise the use case reads it. A per-filter setting belongs in `FilterSpec` instead.
- **Command:** `Commands/<Name>/<Name>Command.cs` and `<Name>Settings.cs` (derive from `CommonCommandSettings`). Contract and internal use case in Application, DI registration in `AddApplication`. Renderers behind the command's report renderer interface: `IGenerateReportRenderer`, `IDoctorReportRenderer` or `IInitReportRenderer`, each deriving from `IFormatRenderer`, in `Cli/Rendering/<Name>/`.. Register in `CommandAppFactory.AddCommands` with a `.WithExample`. Add it to `CommandAppConfigurationTests.Commands`. Document it.
- **Doctor check:** one `internal sealed` class in `Application/Doctor` implementing `IDoctorCheck`, with a new `DOCnnn` id. Register it in `AddApplication` in report order and update `DoctorCheckRegistrationTests`. Test it. Add the id to `docs/troubleshooting.md`. Do not edit `DoctorUseCase`.
- **Config field:** add to `ConfigFilterDocument` (or the matching document type) with `[Description]`, map it in `FilterDefinitionMapper` and `ConfigDocumentFactory`, regenerate the schema (`SLNFGEN_UPDATE_SCHEMA=1 ...`), add a loader test and round-trip case, document it with a `json slnfgen-config` example.
- **Selection feature:** `Application/Selection/*`, `Domain/Filters/SelectionRule`, `FilterDefinitionMapper`. Tests in `Application.Tests/Selection/`.

## Verified pitfalls

- **Solution readers.** `.slnx` is read by `Infrastructure/Solutions/SlnxProjectReader`, an XML reader that refuses DTDs with the line and applies the library's project-name and folder rules. The Microsoft library is used only for `.sln`, in `SolutionDocumentOpener`. The `SlnxLibraryAgreementTests` and the fixture reading check compare the own reader with the library.
- **Test filters.** `dotnet test <project> --filter "FullyQualifiedName~X"` works on SDK 10.0.403 with xUnit v3. The trait filter is a runner option after `--`: `-- --filter-trait "Category=Integration"` and `-- --filter-not-trait "Category=Integration"`.
- **Exit code 8** is "zero tests ran" in one project. Solution-level runs need `--ignore-exit-code 8`, or the Integration project fails the run.
- **Spectre wraps text when the output is not a terminal.** `ConsoleProfile.Prepare` widens the console to 32767 columns. A test that checks one-line output relies on this.
- **Spectre `FlagValue<string>`** is used for `--parallel [N]`. A bare flag with an optional number needs it. Reading the number as text lets `0` and "no number" both mean processor count. Do not change the type to `int` without a test for the bare form.
- **Option order.** `generate --parallel slnfgen.json` reads the config path as the number and exits 2. Put the config first.
- **Live and progress.** `Live` is not used. It is not thread-safe and cannot be mixed with status or progress. Progress task updates are thread-safe, so `--parallel` can report progress.
- **CA1506 (class coupling)** is set to 40 in `CodeMetricsConfig.txt` (owner approved). The rule counts framework types, so a class that needs many collaborators is split along a real responsibility, not only to stay under the limit. `CliJsonContext` has a scoped `SuppressMessage` with a `Justification` because source generation emits many types.
- **IDE0290 and internal constructors.** IDE0290 reports simple internal constructors that only assign fields, but it skips some shapes. An architecture test fails on any explicit instance constructor in Application, Infrastructure and Cli, so write a primary constructor by hand.
- **Root `-v` is version**, on commands `-v` is verbose. Do not reuse `-v` for a new meaning.
- **`schema` takes no options.** Only `generate`, `doctor`, `init` and `update` share `--format`, `--no-animation`, `-v` and `-q`.
- **Relative paths.** Config paths are relative to the config file, and so is a `properties` value that is a path (`.`, `..`, or containing a separator). Other `properties` values are text, substituted as written. `Application/Solutions/PropertyValueResolver` does the conversion for generate and doctor.
- **generate with an unreadable project** still writes the filters and returns exit 4. Do not assume a non-zero exit means nothing was written.
- **The starter config** from `init` has one `default` filter with no include and no exclude rules, so `doctor` passes on a solution with no test projects. A pattern that matches nothing is an error from `doctor` (SEL001, exit 3).

## Where the specs are

- `openspec/changes/initial-implementation/proposal.md`: what and why, non-goals.
- `design.md`: layers, rules, decisions, the reasons behind them.
- `tasks.md`: T1 to T10, with the check and done criteria for each.
- `specs/*.md`: engineering standards, config format, generate, doctor, CLI experience, testing and performance.
- Current facts: the code and `--help` output win over the specs. When they differ, document the real behaviour and report the difference.

## Installing and updating the tool

- An agent installs the release with `curl -fsSL https://github.com/Endrelur/slnfgen/releases/latest/download/install.sh | sh` on Linux and macOS, or `& ([scriptblock]::Create((irm https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1)))` on Windows. A version is pinned with `--version` or `-Version`. No `sudo`.
- `slnfgen update --check` exits with 1 when a newer stable release exists. `slnfgen update` installs it. Exit code 6 means the file is unchanged.
- The install scripts check the digest and the archive members before they run the program. Keep that order. Do not weaken either check to get an install through.
- The install and update tests: `bash scripts/tests/run.sh` runs the installer tests, and `bash scripts/tests/e2e-update.sh` is the end-to-end run, which needs the dotnet SDK.

## Working agreement

- **Test first.** Write a failing test, see it fail for the right reason, then write the code.
- **Small commits.** Each commit builds with `-warnaserror` and passes the unit tests. Use `type(scope): summary` messages.
- **Never commit a red build.** Run the build with `-warnaserror` before committing.
- **Read back external writes.** After a write to a file or an API, read it back before you report it.
- **Stay in your lane.** Do not edit another writer's files. Do not push or open a PR unless asked.
- **Report what you ran.** Give the command, the exit code and the relevant output. Do not claim a check you did not run.
- **Ask when a rule is unclear.** Stop and report a contradiction between the specs and the code.
