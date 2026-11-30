# Design: initial slnfgen implementation

## Layers and projects

```
src/
  SlnfGen.Domain/          pure model + Result. No dependencies.
  SlnfGen.Application/     use cases, ports (interfaces), selection, diff, doctor checks.
  SlnfGen.Infrastructure/  adapters: solution reader, project reader, config loader, file writer.
  SlnfGen.Cli/             Spectre.Console.Cli commands, renderers, DI composition root.
tests/
  SlnfGen.Domain.Tests, .Application.Tests, .Infrastructure.Tests, .Cli.Tests,
  .ArchitectureTests, .IntegrationTests
benchmarks/SlnfGen.Benchmarks
```

Solution file: `SlnfGen.slnx` at `src/` (as today), listing the new projects. Test and benchmark projects live under `tests/` and `benchmarks/` and are included in the solution.

## Domain

- `Result`, `Result<T>`: immutable types. Success and failure cannot both be set (the WIP type has independent settable `Success` and `Error` properties, which allows invalid states). Members: `IsSuccess`, `Value` (success only), `Error`, `Map`, `Bind`, `Match`, implicit conversion from a value or an `Error`.
- `Error`: `ErrorCode` enum (ConfigInvalid, SolutionUnreadable, ProjectParseFailed, OutputWriteFailed, ...), message, optional path context. The mapping from `ErrorCode` to CLI exit code lives in the Cli layer only.
- `ProjectId` (int), `ProjectPath` (normalised, forward slashes, case-insensitive comparer), `ProjectNode`, `ProjectGraph` (CSR adjacency arrays: `int[] offsets`, `int[] targets`), `SelectionRule` (pattern, withDependencies), `FilterSpec`, `SolutionFilter` (solution path, sorted project paths), `FilterDiff`, `Finding` (id, severity, message, hint).
- `ProjectGraph.Closure(ReadOnlySpan<int> roots)` uses a pooled int stamp array and an explicit stack. No per-call `HashSet`. Cycle-safe by construction (visited stamp).

## Application

Ports (interfaces owned by Application):

- `IConfigLoader`: path -> `Result<SlnfGenConfig>`.
- `ISolutionReader`: path -> `Result<SolutionModel>` (project paths only, folders excluded).
- `IProjectReferenceReader`: project path -> `Result<ProjectReferences>` (resolved targets, plus unresolved items with reason).
- `IFilterStore`: read an existing `.slnf`, write an `.slnf` atomically.
- `IFileSystem` only where tests need it.
- `IProgressReporter`: `Started(phase, total)`, `Advanced()`, `Completed()`. The Cli supplies a Spectre implementation, tests supply a recording one.

Use cases (one class each, one reason to change):

- `GenerateFiltersUseCase`: load config, load solution, read projects (sequential, or `Parallel.ForEachAsync` with the requested degree), build graph, resolve each filter via `SelectionResolver`, compute diffs via `FilterDiffer`, write unless dry-run, return a `GenerationReport`.
- `SelectionResolver`: pure function, no IO.
- `FilterDiffer`: pure function.
- `DoctorUseCase`: runs a list of `IDoctorCheck` implementations. Open for extension: add a check, do not edit the use case.
- `InitConfigUseCase`.

Pattern matching: exact-name dictionary plus glob via `Microsoft.Extensions.FileSystemGlobbing` `Matcher` against in-memory path lists. Chosen over hand-written glob code to avoid bugs. Revisit only if a benchmark shows measurable cost.

## Infrastructure

- `SolutionReader`: `Microsoft.VisualStudio.SolutionPersistence` 1.0.52 (MIT). Reads `.sln` and `.slnx`. Folders are filtered out.
- `ProjectReferenceReader`: streaming `XmlReader`, forward-only, no DOM. Reads only `ProjectReference` elements with an `Include` attribute. Resolves built-in and user-supplied `$(Property)` values. Normalises separators. Anything it cannot resolve (unknown property, item transform, glob, `Update`/`Remove`, conditions) becomes an unresolved-reference finding. Imported files are not followed in this change.
- `JsonConfigLoader`: `System.Text.Json` with source generation, comments and trailing commas allowed, unmapped members disallowed, errors mapped to JSON paths. The schema is generated from the same types (`JsonSchemaExporter`) and committed. A test fails if the committed schema is out of date.
- `SlnfFileStore`: writes through a temp file and `File.Move`, skips unchanged content, creates directories, validates the file name has no separator.
- All exception-to-`Error` conversion happens here, in one helper.

## Cli

- `GenerateCommand`, `DoctorCommand`, `InitCommand`, `SchemaCommand`, with settings classes that validate through Spectre `ValidationResult`.
- DI through a `TypeRegistrar` over `Microsoft.Extensions.DependencyInjection`. `IAnsiConsole` is injected so tests substitute `TestConsole`.
- Animations: `AnsiConsole.Status` while loading, `Progress` for per-project parsing and per-filter writing. Progress task updates are thread-safe, so `--parallel` works. `Live` is not used (not thread-safe, cannot be mixed with status/progress). A `ConsoleCapabilities` helper decides animated or plain output.
- Renderers (text and JSON) are separate classes behind an `IReportRenderer` interface, so adding a format does not touch the commands.
- Exit code mapping lives in one `ExitCodes` class.

## Concurrency

- Default: single thread, no `Task` overhead.
- `--parallel N`: only the per-project XML read is parallel (independent IO and CPU). Results go into a pre-sized array indexed by project id. Graph construction and selection stay single-threaded and deterministic. Output order never depends on thread timing.

## Performance plan

- Path keys: normalised strings in an `OrdinalIgnoreCase` dictionary, built once.
- Graph in CSR form built with a counting pass. Closure uses stamping.
- `XmlReader` with `DtdProcessing = Prohibit`, ignore comments and whitespace, synchronous. File streams opened with `FileOptions.SequentialScan`.
- No LINQ or closures in hot loops. Spans for path handling.
- Measure first (BenchmarkDotNet micro benchmarks plus an end-to-end timing on sdk), then optimise only what the numbers show. Record results in `docs/performance.md`.

## Decisions and rejected alternatives

- XML reader as the default, instead of MSBuild evaluation. Research on the three target repos: direct XML parse is roughly 50 to 100 times faster and works offline. In-process MSBuild evaluation took 8 to 33 seconds and failed for all 594 aspnetcore projects without a bootstrap build. Cost: references from imports and conditions are reported, not resolved. An opt-in `--evaluate` mode is a future change.
- `SolutionPersistence` instead of a hand-written `.sln` parser: official, MIT, supports `.slnx`. It has no `.slnf` support, so the `.slnf` JSON is written by our own code.
- Not using `dotnet new slnf` or `dotnet sln ... add`: docs say .NET 11, behaviour on 10.0.403 is inconsistent, and we do not want an SDK as a runtime dependency.
- No StyleCop.Analyzers: documentation and ordering rules add noise and conflict with the `.editorconfig` formatting rules. No SonarAnalyzer: licence unclear from research.
- Shouldly 4.3.0 (BSD-3-Clause) for assertions, chosen by the maintainer. FluentAssertions is out (v8+ needs a commercial licence for commercial use).
- `.slnf` path format: forward slashes and escaped backslashes both build with SDK 10.0.403. We write escaped backslashes to match Visual Studio output and avoid noisy diffs with VS-saved files. An integration test runs `dotnet sln list` on a generated file.
- Duplicate project names: identity is the full normalised path.
- Solution path rules (observed on SDK 10.0.403): `solution.path` is relative to the `.slnf`. Project paths are relative to the solution directory and must match a project in the solution.

## Risks

- Spectre.Console.Cli 0.57.x is recent. Pin the version and cover commands with `CommandAppTester`.
- xunit.v3 runs on Microsoft Testing Platform, so VSTest-style `dotnet test --filter` does not apply. The trait filter is `-- --filter-not-trait "Category=Integration"`. Verified in T1, with the exact command recorded in `CONTRIBUTING.md`.
- Dependabot with central package management and the file under `src/`: possible limitation. Checked after the first Dependabot run and reported.
- `.slnf` pointing at a `.slnx`: `dotnet build` accepts it (observed). Visual Studio support is unverified here and documented as a known unknown.
- Big-repo CI time and disk. Shallow clones plus cache. Only `dotnet/sdk` runs per PR.
