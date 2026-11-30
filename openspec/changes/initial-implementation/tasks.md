# Tasks: initial slnfgen implementation

Rules for every task: write the failing test first. The targeted check passes. `dotnet build src/SlnfGen.slnx -warnaserror` exits 0 with 0 warnings. Commit per task with a clear message. One writer per branch.

Branch: `feat/initial-implementation`. One draft PR, opened after T1.

## T1: repo foundation
- Rename `Directory.*.Props` to lowercase `.props`. Add `global.json`, `.gitattributes` (LF), a strict root `.editorconfig` (including the readability rules in `specs/engineering-standards.md`), `CodeMetricsConfig.txt` with chosen thresholds, analyzer packages in `Directory.Packages.props`, CPM settings (central versions, transitive pinning, NuGet audit) and a script `scripts/check-cpm.sh` that fails on any `Version` on a `PackageReference`, `Directory.Build.props` hardening, correct repository URLs (they point at `SlnfGen/SlnfGen`, the repo is `Endrelur/slnfgen`), `.github/dependabot.yml`.
- Create the five layer projects (Domain, Contracts, Application, Infrastructure, Cli), six test projects, an empty `SlnfGen.Benchmarks`, and update `SlnfGen.slnx`. Remove the hello-world project.
- Verify and record the exact xunit.v3 trait filter command.
- Check: `dotnet build src/SlnfGen.slnx -warnaserror && dotnet test src/SlnfGen.slnx -- --filter-not-trait "Category=Integration" --ignore-exit-code 8`; `dotnet format src/SlnfGen.slnx --verify-no-changes`.
- Done: green on a clean clone. Deliberately added violations fail (shown, then removed): an analyzer violation, an unused `using` (IDE0005), unordered usings, an explicit constructor where a primary constructor applies (IDE0290), trailing whitespace.

## T2: Domain core with tests
- `Result`/`Result<T>`/`Error`/`ErrorCode`, `ProjectPath`, `ProjectGraph` (CSR, closure, cycle detection), model types. Then the Contracts project: all interfaces and request/response types listed in `design.md`.
- Check: `dotnet test` on `SlnfGen.Domain.Tests`; `dotnet build` of `SlnfGen.Contracts` with no warnings.
- Done: closure, cycle, duplicate-name and Result invariants are covered by tests.

## T3: Application use cases with NSubstitute
- Internal implementations of the Contracts interfaces: `SelectionResolver`, `FilterDiffer`, `GenerateFiltersUseCase`, `DoctorUseCase` with all checks in `specs/doctor.md`, `InitConfigUseCase`.
- Check: `dotnet test` on `SlnfGen.Application.Tests`. Every scenario in `specs/generate.md` and `specs/doctor.md` has a test.
- Done: `BannedApiAnalyzers` active in Domain and Application. `AddApplication()` registers only Contracts interfaces.

## T4: Infrastructure adapters
- Config loader, schema generation and committed `schema/slnfgen.schema.json` with a freshness test, solution reader, streaming project reader with property resolution, `.slnf` store with atomic write.
- Check: `dotnet test` on `SlnfGen.Infrastructure.Tests` using temp directories and small fixture solutions (`.sln` and `.slnx`).
- Done: all `specs/config-format.md` scenarios and unresolved-reference reporting are covered.

## T5: Cli
- Commands (`generate`, `doctor`, `init`, `schema`), settings validation, DI registrar, the `Decorate<TService, TDecorator>()` helper (in `Cli/Composition`, with tests), text and JSON renderers, animation helper, exit code mapping, progress reporter.
- Check: `dotnet test` on `SlnfGen.Cli.Tests` with `CommandAppTester` and `TestConsole`.
- Done: all `specs/cli-experience.md` scenarios and every exit code in `specs/generate.md` are tested. A manual run on a sample solution shows the animation (terminal recording or screenshot attached to the PR).

## T6: architecture tests and end-to-end on sample solutions
- Architecture tests for the layer rules, the internal-implementation rule, the registration rule (every descriptor's service type is a Contracts interface), the XML-summary rule for every type in every assembly, the primary-constructor rule for internal classes in Application and Infrastructure (IDE0290 does not fire on internal constructors, so this test forbids explicit constructors there), and the Result convention. Small end-to-end tests using the built CLI on generated sample solutions, including the `--parallel` byte-identical check, `--dry-run`, `--diff`, `--check`.
- Check: `dotnet test` on `SlnfGen.ArchitectureTests` and the end-to-end subset.
- Done: the layer-violation test goes red when a bad reference is added (shown, then removed).

## T7: big-repo integration tests and CI
- `fixtures.json`, `scripts/fetch-fixtures.sh`, `SlnfGen.IntegrationTests` with assertions 1 to 10 in `specs/testing-and-performance.md`, `ci.yml` (jobs `build-test`, `unit-windows`, `workflow-lint`, `secrets`, with a concurrency group), `integration-heavy.yml` (manual dispatch).
- Check: run `scripts/fetch-fixtures.sh sdk`, then the integration tests locally on sdk and roslyn (aspnetcore if disk allows). The CI run on the draft PR is green, read back through the GitHub Actions API.
- Done: the sdk integration test is green on the PR run. The heavy workflow was triggered manually once for all three repos and is green.

## T8: performance baseline and optimisation
- Benchmarks for graph build, closure and project reading. End-to-end timing on sdk (single and parallel). Optimise only the measured hot spots. Record numbers in `docs/performance.md` and add a regression-budget test.
- Check: `dotnet run -c Release --project benchmarks/SlnfGen.Benchmarks` and the end-to-end timing script.
- Done: before and after numbers are recorded with machine details and commands.

## T9: documentation and agent skill (can run in a separate worktree once T5 fixes the CLI surface)
- `README.md` rewrite (quick start, config reference, commands, exit codes, Contributing section), `CONTRIBUTING.md`, `docs/*`, `AGENTS.md`, `CLAUDE.md`, `skills/slnfgen/SKILL.md`, a doc-example test that validates every JSON snippet against the schema.
- Check: the doc-example test, a markdown link check, and a fresh-reader walk-through (a subagent follows only the README to run `generate` on a sample).
- Done: the walk-through succeeds with no outside knowledge.

## T10: review and report
- Review panel on the final SHA. The maintainer reviewer owns readability: explaining variables, named arguments, method size, cohesion, DRY, and summary comments that state purpose and not implementation. Fix real findings (at most 2 rounds). Full suite, build, format, and CI read back. Final report: completed, verified, deferred, blocked, with commands, exit codes and the SHA.
