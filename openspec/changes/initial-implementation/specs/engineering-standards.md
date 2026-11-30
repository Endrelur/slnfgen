# Spec: engineering standards and tooling

## Architecture

- Four layers plus tests: `SlnfGen.Domain`, `SlnfGen.Application`, `SlnfGen.Infrastructure`, `SlnfGen.Cli`.
- Dependencies point inward only: Cli -> Infrastructure and Application; Infrastructure -> Application; Application -> Domain; Domain depends on nothing.
- An architecture test fails the build when a project reference or namespace dependency breaks this rule.

## Result-driven

- Every operation that can fail returns `Result` or `Result<T>` carrying a typed `Error` (code, message, optional context). Exceptions are not used for control flow.
- Exceptions are caught only at the Infrastructure boundary (file IO, XML, JSON, solution parsing) and converted to an `Error`. A single last-resort handler in the Cli maps anything unexpected to exit code 70.
- `BannedApiAnalyzers` bans throwing helpers in Domain and Application. A test checks the banned list is active.
- Tests assert on Result values, not on thrown exceptions.

## Quality gates

- `.editorconfig` at the repo root: LF, UTF-8 without BOM, 4 spaces, file-scoped namespaces, `var` rules, naming rules, and analyzer severities set to warning or error.
- `Directory.Build.props`: `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`, `AnalysisMode=All`, `Nullable=enable`, `ImplicitUsings=enable`, `Deterministic`, `ContinuousIntegrationBuild` in CI, `GenerateDocumentationFile` for public API.
- Analyzers: Meziantou.Analyzer, Roslynator.Analyzers, Microsoft.CodeAnalysis.BannedApiAnalyzers. Noisy rules are downgraded in `.editorconfig` with a comment for each. StyleCop and SonarAnalyzer are not used (see design).
- `dotnet format --verify-no-changes` passes.
- `.gitattributes` enforces LF.
- `global.json` pins the SDK feature band with `rollForward: latestFeature`.
- File names `Directory.Build.props` and `Directory.Packages.props` use the lowercase `p`. (The current repo uses `.Props`, which MSBuild on Linux does not find.)

## Dependabot

- `.github/dependabot.yml` with `nuget` (directory `/src`, central package management) and `github-actions` ecosystems, weekly, grouped by minor and patch updates, with a PR limit.

## CI (GitHub Actions)

- `ci.yml` on pull request and push to main: restore, build (warnings as errors), format check, unit tests, `dotnet/sdk` integration test, upload test results.
- `integration-heavy.yml`: manual dispatch only (`workflow_dispatch`), no schedule. An input selects `dotnet/sdk`, `dotnet/roslyn`, `dotnet/aspnetcore`, or all. Uses a clone cache keyed by pinned SHA. A schedule or push-to-main trigger can be added later without changing the tests.
- Actions pinned by version tag. Permissions set to read-only by default.

## Documentation

- `README.md`: what it is, 60-second quick start, config reference, command reference, exit codes, a short Contributing section.
- `CONTRIBUTING.md`: full contributor guide.
- `docs/`: `configuration.md`, `commands.md`, `architecture.md`, `troubleshooting.md`. Short pages, plain language, runnable examples. A test builds every JSON example in the docs against the schema.
- `AGENTS.md` (single source of truth for AI agents): architecture map, layer rules, Result convention, commands to build, test and lint, how to add a command or an option. `CLAUDE.md` points to it.
- `skills/slnfgen/SKILL.md`: agent skill for using the tool (write config, run generate, dry-run, diff, check, doctor, read exit codes, fix common problems). Config schema committed at `schema/slnfgen.schema.json`.

## Scenarios

- GIVEN a clean checkout WHEN `dotnet build -warnaserror` runs THEN it exits 0 with 0 warnings.
- GIVEN a deliberate analyzer violation in a branch THEN the build fails.
- GIVEN a Domain class that references Infrastructure THEN the architecture test fails.
