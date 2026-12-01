# Design: initial slnfgen implementation

## Layers and projects

```
src/
  SlnfGen.slnx, Directory.Build.props, Directory.Packages.props
  SlnfGen.Domain/          pure model, Result, CSR graph. No dependencies.
    Results/  Projects/  Filters/  Findings/
  SlnfGen.Contracts/       public interfaces + request/response types. References Domain only.
    Configuration/  Solutions/  Projects/  Filters/  Generate/  Doctor/  Init/  Progress/
  SlnfGen.Application/     use case and pure-logic implementations. All types internal.
    Generate/  Solutions/ (shared loading for generate and doctor)  Selection/  Diff/  Findings/  Cancellation/
    Doctor/ (one class per check, plus the use case and its context builder)  Init/  DependencyInjection/ (AddApplication)
  SlnfGen.Infrastructure/  adapters. All types internal.
    Configuration/  Solutions/  Projects/  Filters/  Files/  Probes/  ErrorMapping/  DependencyInjection/ (AddInfrastructure)
  SlnfGen.Cli/             commands, renderers, composition root.
    Program.cs  Commands/  Rendering/  Host/  Progress/  Timing/  Composition/ (TypeRegistrar, TypeResolver, ExitCodes)
tests/
  SlnfGen.Domain.Tests, .Application.Tests, .Infrastructure.Tests, .Cli.Tests,
  .ArchitectureTests, .IntegrationTests
benchmarks/SlnfGen.Benchmarks
schema/  scripts/  docs/  skills/slnfgen/  openspec/
```

Solution file: `SlnfGen.slnx` at `src/` (as today), listing the new projects. Test and benchmark projects live under `tests/` and `benchmarks/` and are included in the solution.

Inside a layer, files are grouped by feature (Generate, Doctor, Diff), not by technical type. Namespaces match folders. Each test project mirrors the folder tree of the layer it tests.

### Dependency rules

- Domain: no references.
- Contracts: Domain.
- Application: Contracts, Domain. Never Infrastructure.
- Infrastructure: Contracts, Domain. Never Application.
- Cli: Contracts, Domain, Application, Infrastructure. Only `Program.cs` and `Composition/` call into the two implementation projects, and only through `AddApplication()` and `AddInfrastructure()`.
- Every implementation class in Application and Infrastructure is `internal`. The compiler therefore prevents any other assembly from using a concrete type. The only public members of those assemblies are the `Add...()` extension classes.

### Contracts and DI rules

- Nothing is registered in the `ServiceCollection` as a concrete type. Every registration is `AddX<IContract, Implementation>()`, where `IContract` is declared in Contracts. The architecture test inspects the built `ServiceCollection` and fails when a descriptor's service type is not a Contracts interface. Exceptions: Spectre command classes (created by the resolver, not registered) and framework types such as `IAnsiConsole`.
- Consumers depend on contracts only. This makes decorators possible and lets unit tests substitute any collaborator with NSubstitute.
- Pure logic with no IO (`ISelectionResolver`, `IFilterDiffer`) is also behind an interface, so use case tests can control its output.
- Not behind interfaces: Domain types, `ProjectGraph` and its closure code. Interface calls happen per operation or per project, never inside hot loops.
- `Microsoft.Extensions.DependencyInjection.Abstractions` is referenced by Application and Infrastructure for their `Add...()` methods. The full `Microsoft.Extensions.DependencyInjection` is referenced by Cli only. `Microsoft.Extensions.Hosting` is not used.
- Lifetimes: use cases transient. Stateless adapters, renderers and pure logic singleton.
- Constructor injection only. No service locator and no static access to the provider.
- A Cli test builds the provider with `ValidateOnBuild` and `ValidateScopes` and resolves every command.

### Decoration

- A small in-repo helper `Decorate<TService, TDecorator>()` (about 30 lines, unit tested) replaces the registered descriptor with one that wraps the previous one. No Scrutor.
- First decorators: a timing decorator (shown with `-v`) and a progress-reporting decorator on `IProjectReferenceReader`. This is also where `--parallel` progress hooks in, without touching the reader.
- Decorators are applied only to coarse operations (per project or per use case), not to per-element code.

### Testing consequences

- Application tests substitute Contracts interfaces with NSubstitute. The interfaces are public, so no proxy workarounds are needed.
- Implementation test projects get `InternalsVisibleTo` for the classes they test.

## Domain

- `Result`, `Result<T>`: immutable sealed classes with private constructors, so success and failure cannot both be set (the WIP type has independent settable `Success` and `Error` properties, which allows invalid states). Members: `IsSuccess`, `IsFailure`, `TryGetValue`, `TryGetError`, `Map`, `Bind`, `Match`, and explicit factories on `Result` (`Success`, `Failure`, `FromValue`, `FromError`). Only `Error` to non-generic `Result` is an implicit conversion, because analyzers CA1000 and CA2225 conflict for implicit conversions into `Result<T>` (decision recorded in rev 11). A null success value becomes an `Unexpected` failure. Out-of-range ids passed to `ProjectGraph` and `ProjectSet` are programmer errors and surface as `IndexOutOfRangeException`, not as a Result.
- `Error`: `ErrorCode` enum (ConfigInvalid, SolutionUnreadable, ProjectParseFailed, OutputWriteFailed, ...), message, optional path context. The mapping from `ErrorCode` to CLI exit code lives in the Cli layer only.
- `ProjectId` (int), `ProjectPath` (normalised, forward slashes, case-insensitive comparer), `ProjectNode`, `ProjectGraph` (CSR adjacency arrays: `int[] offsets`, `int[] targets`), `SelectionRule` (pattern, withDependencies), `FilterSpec`, `SolutionFilter` (solution path, sorted project paths), `FilterDiff`, `Finding` (id, severity, message, hint).
- `ProjectGraph.Closure(ReadOnlySpan<int> roots)` uses a pooled int stamp array and an explicit stack. No per-call `HashSet`. Cycle-safe by construction (visited stamp).

## Application (implementations of the contracts below, all internal)

Interfaces (declared in `SlnfGen.Contracts`):

- `IConfigLoader`: path -> `Result<SlnfGenConfig>`.
- `ISolutionReader`: path -> `Result<SolutionModel>` (project paths only, folders excluded).
- `IProjectReferenceReader`: project path -> `Result<ProjectReferences>` (resolved targets, plus unresolved items with reason).
- `IFilterStore`: read an existing `.slnf`, write an `.slnf` atomically.
- `IProgressReporter`: `Start(phase, total)`, `Advance()`, `Complete()`. The Cli supplies a Spectre implementation, tests supply NSubstitute or a recording fake.
- `ISelectionResolver`, `IFilterDiffer`: pure logic.
- `IGenerateFiltersUseCase`, `IDoctorUseCase`, `IInitConfigUseCase`: use cases, with request and response types (`GenerateRequest`, `GenerationReport`, `DoctorRequest`, `DoctorReport`).
- `IDoctorCheck`: one implementation per check, injected as `IEnumerable<IDoctorCheck>`.
- `IFileSystem` only where tests need it.

Use cases (one class each, one reason to change):

- `GenerateFiltersUseCase`: load config, load solutions through the shared `SolutionGraphLoader`, run each filter through `FilterRunner` (selection by `SelectionResolver`, diff by `FilterDiffer`, writes and reads by `FilterPersister`), return a `GenerationReport`. Project reading is `ProjectReadRunner` (sequential, or `Parallel.For` with the requested degree). The flow with class names is in `docs/architecture.md`.
- `SelectionResolver`: pure function, no IO.
- `FilterDiffer`: pure function.
- `DoctorUseCase`: builds a context through `DoctorContextBuilder` (which reuses `SolutionGraphLoader`), then runs a list of `IDoctorCheck` implementations. Open for extension: add a check, do not edit the use case.
- `InitConfigUseCase`.

Pattern matching: exact-name dictionary plus glob via `Microsoft.Extensions.FileSystemGlobbing` `Matcher` against in-memory path lists. Chosen over hand-written glob code to avoid bugs. Revisit only if a benchmark shows measurable cost.

## Infrastructure (implementations of the contracts, all internal)

- `SolutionReader`: `Microsoft.VisualStudio.SolutionPersistence` 1.0.52 (MIT). Reads `.sln` and `.slnx`. Folders are filtered out.
- `ProjectReferenceReader`: streaming `XmlReader`, forward-only, no DOM. Reads only `ProjectReference` elements with an `Include` attribute. Resolves built-in and user-supplied `$(Property)` values. Normalises separators. Anything it cannot resolve (unknown property, item transform, glob, `Update`/`Remove`, conditions) becomes an unresolved-reference finding. Imported files are not followed in this change.
- `JsonConfigLoader`: `System.Text.Json` with source generation, comments and trailing commas allowed, unmapped members disallowed, errors mapped to JSON paths. The schema is generated from the same types (`JsonSchemaExporter`) and committed. A test fails if the committed schema is out of date.
- `SlnfFileStore`: writes through a temp file and `File.Move`, skips unchanged content, creates directories, validates the file name has no separator.
- All exception-to-`Error` conversion happens here, in one helper.

## Cli

- `GenerateCommand`, `DoctorCommand`, `InitCommand`, `SchemaCommand`, with settings classes that validate through Spectre `ValidationResult`.
- DI through a `TypeRegistrar` and `TypeResolver` over `Microsoft.Extensions.DependencyInjection` (rules under Layers and projects). Command classes are created with `ActivatorUtilities`. `IAnsiConsole` is injected so tests substitute `TestConsole`.
- Animations: `AnsiConsole.Status` while loading, `Progress` for per-project parsing and per-filter writing. Progress task updates are thread-safe, so `--parallel` works. `Live` is not used (not thread-safe, cannot be mixed with status/progress). A `ConsoleCapabilities` helper decides animated or plain output.
- Renderers (text and JSON) are separate classes behind per-command interfaces (`IGenerateReportRenderer`, `IDoctorReportRenderer`, `IInitReportRenderer`, all deriving from `IFormatRenderer`), so adding a format does not touch the commands.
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
