# Architecture

This page explains how slnfgen is put together and why. For the rules that code must follow, see [CONTRIBUTING.md](../CONTRIBUTING.md) and [AGENTS.md](../AGENTS.md).

## Layers

```text
            SlnfGen.Cli   (commands, renderers, composition root)
              |     \
              |      SlnfGen.Infrastructure   (files, XML, JSON, solution reading)
              |        |
              v        v
        SlnfGen.Application   (use cases, selection, doctor checks)
              |
              v
        SlnfGen.Contracts     (interfaces and request/response types)
              |
              v
        SlnfGen.Domain        (results, projects, graph, filters, findings)
```

Each arrow means "may reference". The rules:

- **Domain** references nothing.
- **Contracts** references Domain only.
- **Application** references Contracts and Domain. It never references Infrastructure.
- **Infrastructure** references Contracts and Domain. It never references Application.
- **Cli** references everything, and only its composition root calls `AddApplication()` and `AddInfrastructure()`.

The rules are checked by `ProjectReferenceRulesTests` in the architecture test project.

What each layer holds:

| Layer | Holds |
|---|---|
| Domain | `Result` and `Error`, `ProjectPath`, `ProjectGraph`, `SelectionRule`, `FilterSpec`, `Finding`, and the evidence types `FindingEvidence`, `EvidenceKind`, `EvidenceEdge`, `EvidenceSite` and `EvidenceDimension`. |
| Contracts | The interfaces that the other layers use, such as `IConfigLoader`, `ISolutionReader`, `IFilterStore`, and the request and report types. |
| Application | `GenerateFiltersUseCase`, `DoctorUseCase` with one class per check, `InitConfigUseCase`, `SelectionResolver`, `FilterDiffer`. All internal. |
| Infrastructure | The JSON config loader and writer, the solution reader, the streaming project reader, the `.slnf` file store. All internal. |
| Cli | The four commands, text and JSON renderers, progress display, exit code mapping, and the DI setup. |

## How a generate run flows

The classes below are the ones a run passes through, in call order. Each arrow is a call; the Contracts interface at the end of a branch is what the class depends on. The table lists the classes that a run passes through, and where each one lives.

| Folder | Classes on the run | Static helpers |
|---|---|---|
| `Application/Generate` | `GenerateFiltersUseCase`, `FilterRunner`, `FilterPersister` | |
| `Application/Solutions` | `ConfigPathResolver`, `SolutionGraphLoader`, `ProjectReadRunner`, `SolutionGraphAssembler` | `PropertyValueResolver`, `SolutionFindings` |
| `Application/Selection` | `SelectionResolver`, `SelectionRuleApplier`, `ProjectPatternMatcher`, `SelectionDiagnostics` | |
| `Application/Diff` | `FilterDiffer` | |
| `Application/Findings` | | `FindingCap`, and `EvidenceBuilder` for a JSON report |

1. **Parse.** Spectre.Console.Cli reads the arguments. `GenerateSettings` checks them and builds a `GenerateRequest`.
2. **Use case.** `GenerateFiltersUseCase.Execute` calls `IConfigLoader.Load`. `JsonConfigLoader` reads the file, maps it to typed filters, and checks the rules (unique names, file names, a solution for each filter).
3. **Paths.** The use case builds a `ConfigPathResolver` for the config. It resolves each solution and filter path, and the property values through `PropertyValueResolver`.
4. **Load the solutions.** `SolutionGraphLoader.Load` reads each distinct solution once through `ISolutionReader`. Solution folders are not projects.
5. **Read the project files.** `ProjectReadRunner` calls `IProjectReferenceReader` for each project. With `--parallel`, the files are read by several workers. Results go into an array indexed by project, so the order never changes.
6. **Build the graph.** `SolutionGraphAssembler.Build` gives each project an integer id and adds the references as edges. References outside the solution, unresolved references and unreadable projects are recorded as findings by `SolutionFindings` (GEN001 to GEN003). Generate does not report cycles for the whole graph. `SelectionDiagnostics.CyclesAmong` finds the cycles among the projects each filter selects, and reports each one as SEL003 in that filter's findings. Doctor's `GraphCheck` reports the cycles of each solution graph as DOC030.
7. **Run the filters.** `FilterRunner.RunAll` runs each filter in order. For each one it calls `ISelectionResolver.Resolve`, which builds the start set and the removal set and subtracts, then composes the filter content: the projects sorted, without duplicates.
8. **Persist.** `FilterPersister.Persist` reads the `.slnf` on disk through `IFilterStore` (a missing file is normal; an unreadable one is GEN004), compares it with `IFilterDiffer`, and writes it unless the run is a dry run or a check. `SlnfFileStore` implements `IFilterStore` and only forwards: a read goes to `SlnfFileReader`, a write goes to `SlnfFileWriter`. The writer serialises the filter, asks `ExistingFileContent` whether the file already holds those bytes (it refuses a path that is not a regular file), creates the folder, and calls `AtomicFileWriter.Replace`, which writes a temporary file beside the target and moves it over the target.
9. **Report.** `GenerateFiltersUseCase` builds the `GenerationReport`, which shows drift when a filter differs from disk or has no file. The report goes to a renderer (text or JSON), and `ExitCodes` maps the outcome to the exit code, the only place that does.

```text
slnfgen.json ──> config ──┐
                          ├──> graph (Solutions) ──> selection per filter ──> diff ──> write (unless dry-run)
Sample.slnx ──> projects ─┘                                                        │
                                                                                   v
                                                                    report (text or json) ──> exit code
```

`doctor` uses the same loader for each solution. `DoctorContextBuilder` reads the configuration, then for each solution calls `SolutionGraphLoader.ReadModel` and `SolutionGraphLoader.BuildGraphs` (not `Load`) with a silent progress reporter and one worker, loads the filters that use the solution, and selects them against its graph. `DoctorUseCase` then runs a list of checks. Each check is one class and returns findings, and the use case does not change when a check is added.

The shared solution loading lives in `Application/Solutions`. Generate and doctor both use it. Doctor and generate do not import each other; an architecture test checks this.

## How `slnfgen update` runs

`update` is the only command that uses the network, and it uses it only when it is run. The layers are:

- **Contracts** (`SlnfGen.Contracts`): `Update/IUpdateUseCase` with `UpdateRequest` and `UpdateReport`. `Releases/IReleaseFeed` reads `SHA256SUMS` and downloads an archive. `Install/IInstallInspector` finds the running executable and checks that it is a single-file release binary. `Install/IBinaryReplacer` puts the verified file in place.
- **Domain** (`SlnfGen.Domain/Releases`): `ReleaseArchives` reads the version and the platform from an archive name. `ReleasePlatform` lists the three release builds.
- **Application** (`SlnfGen.Application/Update`): `UpdateUseCase` runs the flow. `UpdateDecider` decides the outcome from the running version and the release. `ReleaseSelector` picks the archive of this platform from the checksum list, and `ReleaseChecksums` parses `SHA256SUMS`. `UpdateSite` holds the running executable and its platform. The size limits, 1 MB for `SHA256SUMS` and 200 MB for an archive, are in `UpdateLimits`.
- **Infrastructure** (`SlnfGen.Infrastructure`): `Releases/HttpReleaseFeed` is the adapter for the static release files, and it follows redirects only to allowed addresses. `ReleaseBaseUrl` checks `SLNFGEN_RELEASE_BASE_URL`, and `ReleaseTransfers` reads each body within its limit. `ArchiveExtractor` takes the executable out of the archive, refuses unsafe names and duplicates, and skips other members. `Install/InstallInspector` reports how the copy was started. `Install/FileBinaryReplacer` does the replacement: one rename on POSIX, and on Windows a rename aside followed by a move in. The original is restored when a step fails.
- **Cli** (`SlnfGen.Cli/Commands/Update`): the command, its settings and its renderers.

The tests use fakes for the feed and the replacer. The Windows rename-aside path is tested through the replacer abstraction.

The install scripts (`scripts/install.sh` and `scripts/install.ps1`) do not use these classes. They read the same file names, which are written down once in [releasing.md](releasing.md#release-file-names). The install scripts are stricter than `ArchiveExtractor`: they refuse an archive with any member other than `slnfgen`, `LICENSE` and `README.md`, where `update` skips the extra member. Both stop before the file is replaced.

## Errors are values

Operations return `Result` or `Result<T>`. A result holds either a value or an `Error` with a code, a message and an optional path. Exceptions are caught in one place in Infrastructure and turned into an `Error`. The CLI maps the error code to an exit code. Exceptions are not used for control flow.

## The project graph

The graph has three parts:

- **Ids.** Each project is an integer. Its identity is its full normalised path, so two projects with the same name in different folders are different projects.
- **Edges.** A flat array of offsets and a flat array of targets. The dependencies of project `i` are the slice between `offsets[i]` and `offsets[i+1]`. This keeps memory small and avoids an object per project.
- **Closure.** The set of a project and everything it reaches. It walks the edges with a pending list rented from a pool, and it adds each project once, so cycles end.

Cycles are found with an iterative version of Tarjan's strongly connected components algorithm. A cycle is a finding, not an error that stops the run.

## Evaluating the project files

The default reader parses each project file as XML, and it evaluates the statements that can change a `ProjectReference`. The
evaluator lives in `Infrastructure/Projects/Evaluation`. It is a small evaluator, not MSBuild: properties are read in document order,
conditions are decided true, false or unknown, items are kept when their condition cannot be decided, and imports are followed,
literal and wildcard. Named item lists are evaluated when a `ProjectReference` reads them. Anything that it cannot decide is reported
(`GEN006`, `GEN007`, `GEN002`) and never dropped silently.

Only the slice of a project is evaluated: the statements that can change a reference, or that set a value that such a statement
reads. The relevant names of a project are computed first, with the configured properties as the only global names. A statement that
reads only values that are the same for every evaluation of the import chain is evaluated once per chain, and the result is shared
between projects. The memo entries are keyed by the set of global names, so an evaluation made under one combination of dimension
values is not reused for another combination whose inputs differ.

Four dimensions can change what a statement reads: the target framework, the configuration, the platform and the operating system.
A dimension is enumerated only when a statement of the slice reads it. The evaluations of a project are nested: the operating system
is the outermost dimension, because it can change the framework list, then come the configuration and the platform, and then the
target frameworks, which are read from each outer evaluation. The references of a project are the union over its evaluations, and a
finding that several evaluations report is kept once. The number of evaluations is limited to 64 per project, and the limit is
checked before each evaluation. The rules, the values and the limit are in [Dimensions](configuration.md#dimensions) and
[Operating systems](configuration.md#operating-systems).

Evidence is collected only for a JSON report. A run that writes text, and the library entry points, keep only what the findings need,
so the text output does not pay for the facts that the JSON `evidence` array shows. The facts are sites that read an undefined
property, the projects that reach a construct, and the edges that it keeps or adds. Each list is sorted and cut at its cap, as
[the JSON output](commands.md#evidence-in-json-findings) describes.

Wildcards are expanded against the disk, once per run and per pattern, with the same cache for an `Include` and an `Import`. An
imported file found by a wildcard is read like a literal import, with the same size limit, depth and count of imports. Named item
lists live in one evaluation and are never shared between projects. Their limits (entries, comparisons and removals) are stated in
[Imported files](configuration.md#imported-files).

## Why read XML and not evaluate MSBuild

The default reader parses the project file as XML. It does not run MSBuild.

- The design research measured direct XML parsing at roughly 50 to 100 times faster than in-process MSBuild evaluation on the three large repositories it studied. Those numbers come from the research notes, not from this repository.
- In the same research, in-process evaluation failed for all 594 aspnetcore projects unless a bootstrap build ran first.
- The cost, in this version: references that come from imports, and project references that the body reads from a named item list, are evaluated in-process by a small evaluator (properties, tri-state conditions, a few functions, items), not by MSBuild. Anything it cannot decide is reported (`GEN006`, `GEN007`, `GEN002`), so none is lost silently. Wildcards in `Include` and in `Import` are expanded against the disk, once per run and per pattern (`WildcardCache`), and only solution projects become edges. The evaluator adds allocation and time to every run; the numbers are in `docs/performance.md`, 'Cost of import following' and 'Cost of the evaluation dimensions'.

A full evaluation mode (`--evaluate`) is a later change. It is not built.

## Decisions in plain words

- **A streaming reader, not a DOM.** The reader reads one element at a time. It keeps no document in memory and does not follow DTDs.
- **Exclude always wins.** The rule is simple to explain and to test. `doctor` warns when an exclusion breaks a reference, so the rule does not hide breakage.
- **Writes are atomic and skipped when nothing changed.** A file is replaced only when its content differs. This keeps Git diffs quiet and makes `--check` reliable.
- **The `.slnf` JSON is written by our own code.** No SDK is needed at run time. The `dotnet sln` command was not used because its behaviour differed between SDK versions.
- **One file holds several filters.** A repository with many small filters needs one config, not one config per filter.
- **Results, not exceptions.** Every failure is visible in the code path that produces it, and tests can check it without catching an exception.
- **Two readers for solution files.** A `.slnx` file is read by slnfgen's own streaming reader, which lists the Path of each project and skips the rest. The Microsoft library reads only `.sln`. The library refused a `.slnx` project with an unknown extension and no `Type`, which made the whole solution unreadable. The own reader is checked against the library in the agreement tests and on the three fixtures.
- **Contracts only.** Consumers depend on interfaces. Tests can replace any collaborator, and decorators can wrap any service. Implementations are internal, so no other assembly can depend on them.

## Known limits

- The architecture tests enforce the layer, internal-implementation, registration, summary, primary-constructor and no-throw rules. Rules that only a person can judge, such as readability, are kept by review.
- Decorators (`Decorate<TService, TDecorator>`) are used for timing only.
- The own `.slnx` reader lists the projects under the `Solution` element and under its direct `Folder` elements. A project in a folder nested inside another folder is not listed, as the library does not list it. The `.sln` reader is the library's.
- Speed and memory numbers, and the regression guard, are in [performance.md](performance.md).
