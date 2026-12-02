# Design: follow ProjectReferences that come from imports

Facts are labelled F (read in source or docs), M (measured) or H (hypothesis). The research notes in the proposal hold the links.

## MSBuild rules that the evaluator follows

- F Import order for an SDK-style project: `Sdk.props`, `Microsoft.Common.props` (then the first `Directory.Build.props` found by walking up from the project folder), the project body, `Sdk.targets`, `Microsoft.Common.targets` (then the first `Directory.Build.targets`). Only the nearest file is used. A file that wants its parent must import it explicitly, usually with `GetPathOfFileAbove`.
- F A project that is not SDK-style gets these files only if it imports `Microsoft.Common.props` or `.targets`.
- F Evaluation has passes: properties and imports in document order, then item definitions, then item groups with the final property values. So a `ProjectReference` in a `.targets` file can use a property from the project body. A `Directory.Build.props` that reads a body property gets an empty value. `TargetFrameworkIdentifier` is derived in `Sdk.targets`, so it is visible to `Directory.Build.targets` and not to `Directory.Build.props`.
- M Relative `Include` values, including wildcards, resolve against the directory of the root project, not the importing file. Only values that start with `$(MSBuildThisFileDirectory)` are anchored to the importing file.
- F Conditions: `==` and `!=` are case-insensitive. `and`, `or` and `!` follow MSBuild precedence. A comparison is numeric when both sides parse as numbers. `Exists()` and `HasTrailingSlash()` are the only functions.
- F `ReferenceOutputAssembly=false` and `OutputItemType` do not remove the build dependency. Every `ProjectReference` item is an edge.
- F A `ProjectReference` inside a `<Target>` is created at build time and is not part of evaluation. It is not followed, and the research found 8 of them in the census.
- M File names are case-sensitive on Linux: `Directory.Build.Props` is ignored there.

## The supported subset (chosen from the census of 186 imported elements)

- Conditions: `==`, `!=`, `and`, `or`, `!`, bare `true` and `false`, and `Exists()` on the import and property side. No function other than these.
- Properties: those defined in the project file, in imported files, in the config's `properties`, and the reserved ones `MSBuildThisFileDirectory`, `MSBuildProjectDirectory`, `MSBuildProjectName`, `MSBuildProjectExtension`, `MSBuildProjectFullPath`. `TargetFrameworkIdentifier` and the version are derived from a literal `TargetFramework` by a small table.
- Property functions in `Include` and `Import` paths: `GetPathOfFileAbove`, `GetDirectoryNameOfFileAbove`, `NormalizePath`, `NormalizeDirectory`, `EnsureTrailingSlash`, `System.IO.Path.Combine`, and the string functions `EndsWith`, `StartsWith`, `Contains`, `Replace`. Any other function makes the value unknown.
- Items: `Include` as a literal or property-prefixed path or a `;` list, `Remove` with a literal or property path, wildcard `*`, `?` and `**` with `Exclude`, matched case-insensitively. `Update` and metadata are read only to the extent of keeping the edge.
- Out of the subset, reported and kept: `@()` and `%()` in `Include`, `Update` or `Remove`, a `Choose` whose condition is unknown, an unknown property function.

## Evaluation by slicing

Only a few statements of an import chain can change a `ProjectReference` (186 `ProjectReference` elements in all imported files of ten repositories), so the evaluator works on a slice:

- Per chain (the nearest `Directory.Build.props` and `Directory.Build.targets` and the flags that select them), once per run, the relevant property names are computed by fixpoint: the names read by each `ProjectReference` `Include`, `Update` and `Remove` and by the conditions of the `ItemGroup`, `When` and `Import` elements around it, then the names read by the conditions and values of the definitions of those names, and the conditions of the imports and `Choose` blocks that hold such definitions. Per project, the names read by the project file's own references and imports are added in the same way.
- The slice is the relevant definitions and items in document order, with their condition trails. Every other statement is never evaluated. An import whose files define no relevant name and hold no reference is not walked. A file reached outside the expected scope makes the project evaluate again with that file included, so the slice cannot drop a statement silently.
- The conditions and values of imported files are remembered per place and per input values, so a statement that reads only chain-level values is evaluated once per chain; a place whose inputs change per project, such as one that reads `MSBuildProjectName`, is evaluated per project.
- The edges are those of evaluating every statement: the `.slnf` output of one filter per project is byte-identical on garnet, iot, aspnetcore, sdk and roslyn.

## Policy for what cannot be decided

- An undefined property is empty (MSBuild does this). Every property that is read on the slice and is undefined in the project, its imports and the config is listed once per run in GEN007, with the files that used it. The user can set it in `properties`. A property read only outside the slice cannot change an edge and is not reported.
- An `Include` whose condition is unknown (unsupported function, unsupported construct) is kept, and GEN006 names the file and line. A `Remove` whose condition is unknown does not remove. Both choices only ever add projects. GEN006 covers the constructs on the slice only: a condition of a relevant statement, a relevant property definition, or a relevant import.
- Never silent: each of these on the slice ends in a finding.

## Architecture (from research-code)

- Contracts: add `IProjectReferenceReaderFactory { IProjectReferenceReader Create(); }`. Each run gets its own reader and its own import cache. `IProjectReferenceReader`, `ProjectReadRequest` and `ProjectReferences` do not change. Callers `GenerateFiltersUseCase` and `DoctorContextBuilder` use the factory.

Deviation (T2): the factory takes the switch, `Create(bool followImports)`, instead of a setting on the read request. The switch is per run, not per project, and the factory already owns the per-run import cache that the evaluator shares, so the reader is built once with the right behaviour. `ProjectReadRequest` and `ProjectReferences` do not change.
- Domain: new `UnresolvedReferenceKind` members only. No logic.
- Infrastructure (all internal): an import discoverer, an `ImportedFileCache` keyed by full path, a `ConditionEvaluator` that returns True, False or Unknown, a `PropertyEnvironment` with document order and last write wins (config `properties` win over everything), a `FunctionExpander` for the allowed functions, and a `WildcardExpander` using `Microsoft.Extensions.FileSystemGlobbing`, which is already a central package, with a file-count cap.
- The import chain of each directory is computed before the parallel read loop, so the parallel phase reads an immutable snapshot. Each imported file is parsed once per run. Output order stays sorted.
- Application graph code and `ProjectGraph` do not change: new edges go through the existing resolved-reference path, which already sorts and deduplicates.
- Architecture rules to respect: only the `Add...` class is public in Application and Infrastructure, no explicit instance constructors, no `throw` in Domain, Contracts or Application, `catch` only in `BoundaryGuard` in Infrastructure, and the split of the scanner and the evaluator keeps CA1506 under 40.

## Security

Imports are read from outside the solution folder and can name any path. Reading uses `BoundedFileReader`: regular files only (no pipes or devices), DTDs prohibited, the 10 MB limit for every imported file (the 100 MB limit stays for solution and project files), at most 1,000 Import elements per file, applied while the file is parsed, a limit of 64 imports per project that stops the queueing as well as the reading, a depth limit of 16, a cycle check, and a cap on wildcard matches (default 50,000 files per pattern). Pattern matching is bounded: the failed states of a pattern with several `**` are remembered. A failure to read an import is GEN006 as a warning, never an error exit.

What a finding may say about a file: a file inside the solution folder keeps its specific reason, named by its solution-relative path. A file outside it says only that it could not be read, with its path, so that a finding does not show whether the file exists, its type or its size. An XML error in any imported file gives only its line and position. Paths that leave the repository root are read, since MSBuild reads them, and they are reported. Values from such a file, such as a property it defines, can appear in a finding or a path, as they do in MSBuild. The MSBuild ground-truth tool (`scripts/msbuild_closure.py`) runs MSBuild on the repository, so it must be run only on trusted repositories; see `docs/dev-commands.md`.

## Performance

M Today aspnetcore reads 608 projects in 26.4 ms. The Directory.Build files above the projects total 26 (sdk), 61 (roslyn) and 62 (aspnetcore) files of 57 to 85 KB. H The added time is one parse per file plus a small condition check per project and stays within the budget in the proposal. The existing regression guard and benchmarks decide.
