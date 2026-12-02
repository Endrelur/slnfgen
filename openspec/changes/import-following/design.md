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
- Restarts (revision 5). One pass collects every file it reaches outside the expected scope, and the next pass takes them all, so a fan of imports or a diamond costs one restart, not one per file or per path. A file of the chain that cannot be read belongs to the chain, so reaching it does not restart. Each restart has reached a file that no earlier pass reached, and a pass follows at most 64 files, so the inputs we know of end within 65 passes (imports found one at a time: 30 files take 31 passes, 70 files stop at the 64-file limit after 64 passes). The evaluator stops at 65 passes as a guard, reports the files of the last pass as not read, and finishes the project with what it read. The passes are counted (`EvaluationRun.PassCount`) and pinned by tests. The hang that review round 2 reported for 16 imports with references was its harness: it read the report only after the process ended, and a report over 64 KiB filled the pipe (16 imports: 0.32 s with the report in a file; 200 imports: 0.44 s).
- Budget per project (revision 5). One project visits at most 1,000 file `Import` elements in all its files; the rest are not read, with one GEN006. A chain of 64 files of 1,000 imports of missing files, shared by 5,000 projects, took 71.5 s and 282 MB and takes 4.0 s and 251 MB (Release build, one machine); the time was in the second pass of each project, which added the 63,000 missing files to its scope. The remaining work per project is bounded by the budget, so the property pass is not folded per chain.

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

Imports are read from outside the solution folder and can name any path. Reading uses `BoundedFileReader`: regular files only (no pipes or devices), DTDs prohibited, the 10 MB limit for every imported file (the 100 MB limit stays for solution and project files), at most 1,000 Import elements per file, applied while the file is parsed, a limit of 64 imports per project that stops the queueing as well as the reading, a depth limit of 16, a cycle check, and a cap on wildcard matches (default 50,000 files per pattern). Pattern matching is bounded (revision 5): the 4,096-character reference limit applies to a literal `Include` and `Exclude` part, as to an expanded one, before any wildcard is parsed; consecutive `**` segments are merged when a pattern is compiled (they match the same paths); the matcher fills one row of states per pattern segment without recursion and without a heap table for paths of up to 255 segments, so its stack use does not depend on the pattern and its cost is pattern segments times path segments; and a pattern or an `Exclude` with more than 64 segments from its first wildcard on is not expanded (GEN006, "too complex"). 64 is far above the patterns of the five measured repositories and keeps one match at 64 times the path depth; the cap counts from the first wildcard, so it does not depend on where the repository lives. One project visits at most 1,000 file `Import` elements in total. A failure to read an import is GEN006 as a warning, never an error exit.

What a finding may say about a file: a file inside the solution folder keeps its specific reason, named by its solution-relative path. A file outside it says only that it could not be read, with its path, so that a finding does not show whether the file exists, its type, its size, its permissions or whether it is XML. Inside and outside are decided on the real place (revision 5): the symbolic links on the path below the solution folder are followed (at most 40), so a link inside the repository to a file or folder outside gets the generic text. An XML error in an imported file inside the solution gives only its line and position. Paths that leave the repository root are read, since MSBuild reads them, and they are reported. Values from such a file, such as a property it defines, can appear in a finding or a path, as they do in MSBuild. The MSBuild ground-truth tool (`scripts/msbuild_closure.py`) runs MSBuild on the repository, so it must be run only on trusted repositories; see `docs/dev-commands.md`.

## Deferred

Known and not done in this change (revision 5):

- Windows and macOS: the link checks, the matcher bounds and the budgets are tested on Linux; the symbolic-link tests are skipped elsewhere. Not verified by a run on Windows or macOS.
- The property pass of a shared chain is not folded once per chain; the per-project cost is bounded by the 1,000-element budget instead, so a shared chain still costs each project up to 1,000 import visits.
- A literal `Include` is checked against each `Exclude` without the 64-segment cap (one match per exclude, bounded by the 4,096-character limit of each part); only wildcards that walk the disk are capped.
- The 65-pass guard is not reached by any input we could build, so no test reaches it.

## Performance

M Today aspnetcore reads 608 projects in 26.4 ms. The Directory.Build files above the projects total 26 (sdk), 61 (roslyn) and 62 (aspnetcore) files of 57 to 85 KB. H The added time is one parse per file plus a small condition check per project and stays within the budget in the proposal. The existing regression guard and benchmarks decide.
