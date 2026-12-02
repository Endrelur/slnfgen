# Proposal: follow ProjectReferences that come from imports

Revision: 4 (2026-12-02). Revision 1 (2026-12-01) asked for approval; revision 3 lowers the aspnetcore criterion to 90% by default, and followImports stays true in 0.2.0.

## Why

slnfgen reads `ProjectReference` items from each project file only. Items that arrive through implicit imports (`Directory.Build.props` and `Directory.Build.targets` above the project) and through other imported files are missed, and nothing warns about it. A filter then lacks projects that its projects need, and the build of the filter fails.

Measured on real repositories with MSBuild-evaluated ground truth (30 sample closures, 3 repositories; report and data in the research notes listed below):

| Repository | Missed / ground-truth projects in affected samples | Affected samples that missed |
|---|---|---|
| microsoft/garnet | 9 / 54 (16.7%) | 9 of 9 |
| dotnet/iot | 21 / 172 (12.2%) | all device projects |
| dotnet/aspnetcore | 7 / 87 (8.0%) | 6 of 6 |

`slnfgen doctor` reported 0 findings on garnet, so the miss is silent. This breaks the rule in `specs/solution-reading.md` that references from imports are never lost without a warning.

Two related effects were found. A wildcard `ProjectReference` inside a project file is reported but not expanded (iot: 141 projects behind one wildcard). A project that needs `$(RepoRoot)` collapses to a closure of one project unless the user sets it by hand.

## What changes

1. **Discovery and a warning (step 1).** For each project, find the `Directory.Build.props` and `Directory.Build.targets` that MSBuild would import. Parse each file once. When one holds `ProjectReference` items that are not followed, report finding GEN005. No output changes.
2. **A static evaluator (step 2).** Follow those imports in MSBuild's order, evaluate the documented subset of conditions and properties, and add the resulting edges to the graph. Expand wildcard `Include` values against the disk. Report what could not be decided (GEN006) and every property that was assumed empty (GEN007).
3. **A switch.** `followImports` in the config file, default `true` from 0.2.0. `false` keeps the 0.1.x behavior and reports GEN005.
4. **An MSBuild oracle for tests.** `scripts/msbuild_closure.py` computes the ground truth with `dotnet msbuild -getItem`, in one batch process. The integration tests compare slnfgen with it on pinned repositories.

## Decisions to confirm at approval

- **0.2.0 changes output.** Closures grow, so committed `.slnf` files change and `generate --check` in user CI fails until they regenerate. The changelog says so first. (Recommended: accept, because the tool is pre-1.0.)
- **Policy.** An undefined property counts as empty, as in MSBuild. It is reported, not hidden. A construct that cannot be decided keeps the reference and warns. The blanket "keep everything unknown" policy is rejected: on aspnetcore it gave edge precision 0.62 and closure precision 0.19.

## Non-goals

- No `--exact` mode that runs MSBuild in the product. It is a later change, after this one is measured. The research found it works (one batch process, about 1.3 s for 50 projects) but needs a matching SDK.
- No reading of `project.assets.json`, binary logs, or NuGet restore state.
- No evaluation of targets, `Choose` branches that cannot be decided, `@()` or `%()` transforms, registry functions, or `-p:` global properties other than the config's `properties`.
- No change to exit codes or to the JSON shape, except new finding ids.

## Success criteria

On the pinned repositories, compared with the MSBuild oracle over the sample projects in `docs/data/accuracy-samples.json` (or the sample lists of this change):

- garnet: 100% of ground-truth projects found, no extra project.
- iot, with in-file wildcards expanded: 100%, no extra project.
- aspnetcore: at least 90% of the ground-truth projects of the affected samples, with `RepoRoot` set by default (measured in revision 3: 80 of 87, 92%; the seven misses come from Arcade-defined `TargetFramework` and `IsTestProject`). Extra projects: none, unless listed in the documented allow list. The case with `RepoRoot` and `TargetFramework` is measured and recorded, not asserted (measured: 99.2% of all sampled projects).
- No false extra project on any of the three repositories.
- Cost, as measured in revision 4 (the earlier hypotheses of 12 ms, 8 ms and 10% were not met; see spec scenario 29): allocation +49% on sdk (10.24 to 15.21 MB), +39% on roslyn (23.80 to 33.11 MB), +14% on aspnetcore (55.0 to 62.7 MB); in-process wall time +37 ms on sdk and +10 ms on roslyn. The regression guard keeps allocation at 1.25 times and wall time at 3 times the baselines in `fixtures.json`.

## Evidence (research notes, read-only, in the scratch folder)

- `import-scan.tqrU/REPORT.md`: the miss rates, with a worked example.
- `research-code.8hJj/NOTES.md`: how the reader works, where the change goes, tests and docs affected, architecture rules at risk.
- `research-msbuild.fz9Y/NOTES.md`: MSBuild import order, evaluation passes, condition grammar, property functions, item rules, measurements.
- `research-prior.3Bmd/NOTES.md`: SlnGen, ProjectGraph, Buildalyzer, dotnet-affected and others, ten designs ranked.
- `research-failure.pYan/REPORT.md`: census of 186 imported `ProjectReference` elements, property demand, precision and recall of a prototype.

## Approval envelope

- Research: done (four agents).
- Build: one writer per branch, `FastSimple`. Three tasks in sequence: T1 discovery and the warning, T2 the evaluator and edges, T3 wildcards, oracle script, integration tests and docs. A `SlowSmart` writer only if `FastSimple` fails twice on the evaluator.
- Review: spec auditor and test skeptic, always. A security reviewer too: the change reads files outside the solution (imports) and expands globs on disk.
- Time: about five hours of agent time. Spend: model calls only.
