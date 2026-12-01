# Spec: testing and performance

## Test projects

- `SlnfGen.Domain.Tests`, `SlnfGen.Application.Tests`, `SlnfGen.Infrastructure.Tests`, `SlnfGen.Cli.Tests`, `SlnfGen.ArchitectureTests`, `SlnfGen.IntegrationTests`, plus `SlnfGen.Benchmarks` (BenchmarkDotNet, not part of the PR gate).
- xunit.v3 with Shouldly (BSD-3-Clause). Application tests use NSubstitute 6.2.0 (BSD-3-Clause) to substitute ports. Where state matters more than interactions (for example a progress recorder), a small hand-written fake is allowed.
- Cli tests use `CommandAppTester` and `TestConsole` from the Spectre testing packages.
- TDD: each task writes a failing test first. The PR history shows test commits before or with implementation.

## Integration tests (real repositories)

- Marked `[Trait("Category", "Integration")]`. The default `dotnet test` run excludes them. A documented command runs them.
- `scripts/fetch-fixtures.sh` clones the target repositories shallow at pinned commit SHAs into `.fixtures/` (git-ignored). Pinned SHAs live in `fixtures.json`. A newer pinned SHA is a deliberate change.
- They run the real CLI end to end (`generate`, `doctor`, `--check`, `--diff`) against each repo's root solution.
- Targets: `dotnet/sdk` (`sdk.slnx`, 206 entries), `dotnet/roslyn` (`Roslyn.slnx`, 399 entries), `dotnet/aspnetcore` (`AspNetCore.slnx`, 608 entries). Counts are from the research survey.

Assertions (from the failure-mode research):

1. aspnetcore: with `properties.RepoRoot` set, the `$(RepoRoot)` project references resolve. The dependency closure, the references outside the solution and the excluded references agree with the oracle (`scripts/oracle_closure.py`). Paths are not checked against the file system.
2. roslyn: `Update`-only `ProjectReference` elements add no edges; aspnetcore `Remove` entries remove none silently.
3. References coming from imported `.props` or `.targets` files are reported as unresolved or unscanned, never lost without a warning.
4. Conditioned references are handled as documented (the condition is ignored, and the reference is listed in a warning).
5. Globs and item transforms in `Include` are reported as unresolved.
6. References to projects outside the solution are counted and reported.
7. Mixed `\` and `/` separators and the `AppWithProjRefCaseDiff` style case difference resolve to the same project. Output uses escaped backslashes.
8. Cycles terminate, duplicate names are keyed on full path, solution folders are not projects, files that fail to parse are skipped with a warning. (The sdk tree has 9 files that fail XML parsing, but none is a project of `sdk.slnx`, so no real fixture exercises cycles or parse failures: those two are covered by generated samples in the Cli end-to-end tests.)
9. Generated filters for a sample include with and without `withDependencies` are valid JSON, every listed project exists in the solution, and `dotnet sln <file>.slnf list` accepts them (when an SDK is available).
10. Running with and without `--parallel` yields byte-identical files.

## Performance

- Design targets: stream-parse project files, int ids, compressed adjacency arrays, stamp-based BFS, minimal allocation, parallel parse only (see design).
- A baseline was measured first on the three pinned fixtures (wall time and allocations for `generate`, single thread and parallel). The numbers are recorded in `docs/performance.md` and the baselines in `fixtures.json` under `performance`. The regression budget is enforced by integration tests: allocated bytes at most 1.25 times the baseline, and median wall time at most 3 times the baseline (coarse on purpose, because shared CI runners are noisy).
- The research reference points below are from Python, not from the tool: direct XML parse of all project files took 33 to 40 ms on the three repos; MSBuild in-process evaluation took 8 to 33 seconds. The tool's own numbers are in `docs/performance.md`.
