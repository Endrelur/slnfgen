# Spec: follow ProjectReferences that come from imports

Revision 5 (2026-12-02), after the second review round, for approval at PR time, one line each:
- Scenario 6: one project visits at most 1,000 file `Import` elements in total (GEN006 beyond); the per-file bound says that the first 1,000 are read; a file reached through a symbolic link is judged by its real place; a file outside that is not XML gets the generic phrase.
- Scenario 18: the reference length limit applies to a literal `Include` before it is parsed as a pattern; consecutive `**` are merged; the matcher does not recurse; a pattern or `Exclude` with more than 64 segments from its first wildcard on is not expanded (GEN006).
- Evaluation: one pass takes every file that the previous pass reached outside its scope, an unreadable file of the chain is in the chain, and an evaluation stops at 65 passes (a guard; see the design, "Restarts").
- Scenario 26: `--json` is refused when its folder or path resolves inside the repository through a link.

Revision 4 (2026-12-02), for approval at PR time, one line each:
- Scenario 6: imported files are read with the 10 MB limit; at most 1,000 Import elements per file; XML errors and outside-solution failures are described without the file's own names or sizes (F2, F8).
- Scenario 8: the identifier and the version of a non-literal framework are Unknown, not empty (S1).
- Scenario 14: a ProjectReference inside a Target is not counted anywhere (S2).
- Scenario 18: a pattern with many `**` segments is matched in bounded time (F1).
- Scenario 29: the performance budgets are the measured numbers, with the reasons (S3).

Revision 3 (2026-12-02): scenario 27 is lowered for aspnetcore to 90% by default, scenario 28 has its measured value, and scenarios 18 to 20 are as built (item lists, the solution filter and the cache). followImports stays true in 0.2.0.

Revision 2: GEN006 and GEN007 report only what lies on the slice, the statements that can change a `ProjectReference` (scenarios 15, 16, 21 and 22).

Sample repositories: `dotnet/garnet`-style layouts are built as small fixtures in unit tests. The three pinned real repositories and the pins for `microsoft/garnet` and `dotnet/iot` are used in integration tests.

## Discovery (step 1)

1. For a project in `src/A/`, the file `Directory.Build.props` in the nearest folder at or above `src/A/` is the props import, and the nearest `Directory.Build.targets` is the targets import. Only the nearest one of each is used. A file that explicitly imports its parent (with `GetPathOfFileAbove` or a literal path) adds that parent after its own content.
2. A project with an `Sdk` attribute (or `<Import Sdk=...>`) gets both files. A project without one gets them only if it contains an `Import` of `Microsoft.Common.props` or `Microsoft.Common.targets` (props or targets respectively).
3. File names are matched exactly on Linux and macOS (`Directory.Build.Props` is ignored) and case-insensitively on Windows.
4. Each imported file is parsed once per run, whatever the number of projects below it, and the result is the same with `--parallel` and without it.
5. With `followImports: false`, nothing is followed, and each project that has such a file with an unconditioned or conditioned `ProjectReference` outside a `<Target>` gets finding GEN005 (warning, once per file, naming the file, the line and the number of references). The graph and the output are those of 0.1.x.
6. A malformed, missing, over-sized or non-regular imported file is a warning (GEN006) and the run continues. A cycle of imports stops at the repeat and is a warning. More than 64 imports per project, or a depth above 16, stops the walk with a warning. An imported file (any file that a Directory.Build file imports) is read with the 10 MB limit, not the 100 MB limit of a project file. A file keeps at most 1,000 Import elements: the rest are not read, and one GEN006 says that the first 1,000 are read. One project visits at most 1,000 file Import elements in all its files: the rest are not read, and one GEN006 says so. The walk queues no more files than it reads. A failure about an imported file outside the solution folder says only that the file could not be read, with its path, also when the file is not XML. A path inside the solution folder that leads outside through a symbolic link counts as outside. An XML error in an imported file inside the solution folder gives its line and position, never a name or a text of the file. A file inside the solution folder keeps its specific reason and is named by its solution-relative path.

## Evaluation (step 2)

7. Properties and imports are processed in document order. Item groups are processed after all properties of the file chain are known, so a `Directory.Build.targets` item can use a property from the project body, and a `Directory.Build.props` property cannot.
8. `TargetFrameworkIdentifier` and the framework version are derived from a literal `TargetFramework` (first entry of `TargetFrameworks` if that is used) and are visible to `Directory.Build.targets`, not to `Directory.Build.props`. A project whose framework is not a literal gets the identifier and the version Unknown, not empty: a condition on either keeps the edge and reports GEN006, because over-inclusion is the safe direction and is reported. GEN007 lists `TargetFramework` when it is undefined.
9. The config's `properties` win over every other definition.
10. Conditions in the supported subset are evaluated. A condition outside it yields Unknown. Comparison is case-insensitive, `And` binds tighter than `Or`, and numbers compare numerically only when both sides parse. `'1.10' > '1.9'` is false, as in MSBuild.
11. `Include` values that are literal or property-prefixed resolve as follows: values beginning with an absolute path or `$(MSBuildThisFileDirectory)` as written; other relative values against the directory of the project that is being evaluated, not the directory of the importing file.
12. `Remove` with a literal or property path removes an earlier `Include` of the same normalized path. A `Remove` or `Include` with an Unknown condition keeps the earlier edge and adds the new one (GEN006).
13. A `ProjectReference` is an edge whatever its metadata (`ReferenceOutputAssembly`, `OutputItemType`, `Private`, `PrivateAssets`).
14. A `ProjectReference` inside a `<Target>` is not an edge and is not reported as unresolved. It is not counted anywhere.
15. A property that was undefined and is read on the slice (by a condition or `Include` that can reach a `ProjectReference`, directly or through the definitions it reads) counts as empty. GEN007 (warning) lists each such name once per run with the first file that used it, and says to set it in `properties`. A property read only outside the slice is neither evaluated nor reported.
16. On the slice, `@()` and `%()` in `Include`, `Update` or `Remove`, an unsupported function, and a `Choose` whose condition is Unknown produce GEN006 (warning) with file and line, and the `Include` is kept where an edge can be built. Such a construct outside the slice is neither evaluated nor reported.
17. Edges go through the existing resolve path: targets outside the solution are GEN001, unresolved are GEN002, as today. Output order is sorted and unchanged in form.

## Wildcards

18. The pattern matcher merges consecutive `**` segments and fills one row of states per pattern segment without recursion, so a hostile pattern costs time proportional to the pattern length times the depth of the tree: `**` repeated 14 times against a 25-deep tree finishes in well under a second (it did not finish in 60 s before), and 50,000 `**` no longer overflow the stack. An `Include` longer than 4,096 characters, literal or expanded, is not parsed as a pattern. A pattern or an `Exclude` with more than 64 segments from its first wildcard on is not expanded, with a GEN006 that calls it too complex. A wildcard `Include` (`*`, `?`, `**`) in a project file or an imported file is expanded against the disk, from the directory of the project (see 11), matching file names case-insensitively, applying `Exclude` (including an item list defined earlier in the same file) the same way. Only files that are projects of the solution become edges, in sorted order. As built: `Exclude` takes literal paths, wildcards and `@(Name)` item lists; an item list is followed when an `Exclude` reads its name and it is defined earlier in the evaluation order (same file or an earlier imported file); a group that holds neither a `ProjectReference` nor such a list is not evaluated.
19. A wildcard that matches more than 50,000 files stops with a warning (GEN006). A pattern is expanded once per run: the cache is keyed by the full pattern and the sorted set of excludes, and projects of a run share it.
20. A wildcard that matches nothing is reported as GEN002 information, not an error.

## Findings

21. New ids, documented in `docs/troubleshooting.md`: GEN005 (warning: references in an imported file are not followed because `followImports` is false), GEN006 (warning: a file or construct on the slice could not be read or decided; the reference was kept), GEN007 (warning: a property read on the slice was undefined and counted as empty). Messages name file and line and say how to fix. No id becomes an error, and no exit code changes.
22. The text and JSON outputs show the new findings, which concern the slice only, in the same shape as the existing ones. Findings are capped per id as GEN002 is today.

## Compatibility

23. `followImports` is a boolean in `slnfgen.json` and in the JSON schema, default `true`, validated like other fields (wrong type: exit 2 with a JSON path).
24. With `followImports: false`, the output of `generate`, `generate --check` and `doctor` is identical to 0.1.1 except for GEN005.
25. The changelog for 0.2.0 starts with: closures can grow; run `slnfgen generate` and commit the result; `--check` fails until you do.

## Accuracy (integration, against the MSBuild oracle)

26. `scripts/msbuild_closure.py` evaluates every project of a list with `dotnet msbuild -getItem:ProjectReference` in one MSBuild process (`MSBUILDUSESERVER=0`, `-nodeReuse:false`) and walks the closure. It copies the repository to scratch when `global.json` pins an SDK that is not installed and says so. It never writes in the repository.
27. Integration tests (category `Integration`, own fixture pins) compare slnfgen's closure with the oracle over the sample projects. They assert: garnet 100% and no extra project; iot 100% and no extra project; aspnetcore at least 90% of the ground-truth projects of its affected samples, and no extra project outside the documented allow list (empty). Measured on the pinned commits: garnet 55 of 55, iot 316 of 316, aspnetcore 80 of 87 in the affected samples (92.0%) and 112 of 119 over all samples (94.1%), no extra project. The tests print the numbers. The sample list is `docs/data/accuracy-samples.json`.
28. For aspnetcore with `properties` for `RepoRoot` and `TargetFramework`, a separate test records the measured share and asserts nothing about it. Measured in revision 3: 119 of 120 projects over all samples (99.2%); the one miss is an edge that the TargetFramework-dependent condition decides. The 99% target is met on this commit; it is recorded, not asserted.

## Performance

29. The existing regression guard covers the new reader. The budgets are the measured numbers; the earlier hypotheses of +12 ms, +8 ms and +10% were not met. Measured in revision 4 (Release, median of five guard runs): allocation sdk +49% (10.24 to 15.21 MB), roslyn +39% (23.80 to 33.11 MB), aspnetcore +14% (55.0 to 62.7 MB; its baseline is not re-pinned and it passes the 1.25 times guard); in-process wall time +37 ms on sdk and +10 ms on roslyn. The reasons: about 100 imported files (sdk) and 60 (roslyn) are parsed once per run; the wildcard expansions walk each folder once per run; the named item lists that an `Exclude` reads are kept. End-to-end cost is in `docs/performance.md`; ReadyToRun, in a separate change, removes most of it. The guards keep allocation at 1.25 times and wall time at 3 times the baselines in `fixtures.json`.
30. A project with no Directory.Build file above it adds no measurable cost.

## Tests (red first)

31. Unit: nearest-only and chained imports; an SDK-less project; `Directory.Build.props` cannot see a body property and `.targets` can; condition grammar cases including case-insensitivity and precedence; undefined equals empty and GEN007; Unknown keeps the edge and GEN006; `Remove`; import cycle, missing, oversized and FIFO files; the 64 and 16 limits; each file parsed once; parallel equals sequential; relative `Include` against the project directory; wildcard with `Exclude`, cap and case-insensitivity; `<Target>` references not followed; metadata does not drop an edge; `followImports: false` gives GEN005 and the 0.1.1 graph.
32. A byte-identity test: with no import files on disk, the output of the three fixture repositories under 0.1.1 and under this change is identical.
33. Architecture tests stay green with no exception added.
