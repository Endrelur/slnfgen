# Spec: engineering standards and tooling

## Architecture

- Five layers plus tests: `SlnfGen.Domain`, `SlnfGen.Contracts`, `SlnfGen.Application`, `SlnfGen.Infrastructure`, `SlnfGen.Cli`. Dependency rules and the folder layout are in `design.md`.
- Contracts holds public interfaces and request and response types. Application and Infrastructure implement them with `internal` classes.
- Nothing is registered in the `ServiceCollection` as a concrete type. Every registration maps a Contracts interface to its implementation, so decorators and NSubstitute substitution work everywhere.
- Architecture tests fail the build when: a project reference breaks the dependency rules, Application references Infrastructure or the reverse, an implementation class in Application or Infrastructure is public, or a service descriptor's service type is not a Contracts interface (Spectre command classes and framework types excepted).

## Result-driven

- Every operation that can fail returns `Result` or `Result<T>` carrying a typed `Error` (code, message, optional context). Exceptions are not used for control flow.
- Exceptions are caught only at the Infrastructure boundary (file IO, XML, JSON, solution parsing) and converted to an `Error`. A single last-resort handler in the Cli maps anything unexpected to exit code 70.
- `BannedApiAnalyzers` bans throwing helpers in Domain and Application. A test checks the banned list is active.
- Tests assert on Result values, not on thrown exceptions.

## Readability and code style

Readability comes first. Code is written to be read by a person who has never seen it, and it must be understood without inline comments.

Rules:

- Prefer one extra named variable over one fewer. Intermediate results get a name that says what they are (`projectsToRemove`, not a nested call chain).
- Use named arguments whenever the call site is not obvious from the values alone. Always for `true`, `false`, `null` and numeric literals, and always when two or more arguments share a type.
- Methods are short, do one thing, and read top to bottom. Block bodies for methods that contain logic. Expression bodies only for trivial single-expression members and properties.
- No nested ternaries. No long LINQ chains: split them into named steps.
- Low coupling and high cohesion: a class has one reason to change, depends on contracts only, and groups what changes together. A class that needs more than a handful of collaborators is split.
- DRY: shared behaviour has one home. No copy-pasted logic across commands, checks or tests. Test helpers and builders are used for repeated setup.
- Names say purpose. No abbreviations that are not standard acronyms. Methods are verbs, booleans read as questions.
- Explicit types when the type is not apparent from the right-hand side. `var` only when it is.
- Comments explain why, never what. If a comment explains what code does, the code is renamed or split instead. Where hot-path code is deliberately less readable for measured performance, a short comment states the reason and points to the benchmark.
- Performance never justifies unreadable code without a measurement. Optimise measured hot spots only.

Documentation comments (required):

- Every type, whether class, record, struct, interface or enum, public or internal, has a short `<summary>` that states its purpose: why it exists and what it is responsible for. It never describes the implementation.
- Public members of Contracts and Domain also have a short `<summary>`.
- Example: "Decides which projects belong in a filter." Not: "Loops over the rules and adds projects to a set."

Enforcement:

- Missing XML comments on public types and members: compiler warning CS1591 with `GenerateDocumentationFile`, an error through warnings-as-errors.
- Missing XML comments on internal types: a test in `SlnfGen.ArchitectureTests` reads each assembly's generated XML documentation file and fails for any type without a non-empty `<summary>`. (CS1591 does not cover internal types.)
- Named arguments for literals: Meziantou rule MA0003 at warning level.
- Complexity and coupling: code metrics rules CA1502 (cyclomatic complexity), CA1505 (maintainability index) and CA1506 (class coupling) enabled as warnings through `CodeMetricsConfig.txt`. Thresholds are tighter than the defaults: CA1502 is 10, CA1505 is 20, and CA1506 is 40 (rev 16, approved by the owner; it was 20 in T1 and that limit forced many tiny forwarding classes, because the rule also counts framework types). A class is split along a real responsibility, never only to get under the limit.
- `.editorconfig`: block bodies for methods, explicit types unless apparent, no nested ternaries where an analyzer exists.
- Not machine-checkable, so enforced in review: explaining variables, method size and cohesion, DRY, naming. The maintainer reviewer on the review panel owns readability explicitly, and the same checklist is in `CONTRIBUTING.md` and `AGENTS.md`.

Scenarios:

- GIVEN a new internal class without a `<summary>` THEN the architecture test fails and names the type.
- GIVEN a call like `Write(path, true, 3)` THEN the build fails with MA0003.
- GIVEN a method whose complexity exceeds the configured threshold THEN the build fails.

## Formatting and structure rules

These are set in the root `.editorconfig` and enforced by the build (`EnforceCodeStyleInBuild`) and by `dotnet format --verify-no-changes` in CI.

Primary constructors:

- Classes and structs that take dependencies or values use primary constructors (IDE0290 at warning level, error through warnings-as-errors). Records use their positional form.
- Primary constructor parameters are used as they are. They are never reassigned. Where a value must be validated or transformed once, the class gets a named field or property for the result instead.
- Decorators take the inner service as a primary constructor parameter.

Whitespace:

- LF line endings, UTF-8 without BOM, 4 spaces, no tabs, no trailing whitespace, exactly one final newline. (The WIP `.editorconfig` had trailing whitespace trimming and the final newline switched off. Both are turned on.)
- Never more than one consecutive blank line (IDE2000).
- Exactly one blank line between members, between method groups, and after the `using` block and namespace declaration.
- A blank line before a `return` that follows other statements, and between logical steps of a method. A short method may stay together.
- Braces on a new line (Allman) for types, members and control blocks. Always braces, including for single-statement `if`.
- No spaces inside parentheses or brackets, one space after commas and around binary operators, wrapped argument lists put one argument per line.
- Maximum line length 120 columns for code. Longer lines are wrapped one argument or one clause per line (the build does not fail on this; the formatter and review do).
- Whitespace violations are reported as IDE0055 at error level, so `dotnet build` and `dotnet format --verify-no-changes` both catch them.

Usings:

- File-scoped namespaces everywhere (IDE0161).
- `using` directives go outside the namespace and above it (IDE0065).
- Order is purely alphabetical, with `System` namespaces not placed first and no blank lines between groups (`dotnet_sort_system_directives_first = false`, `dotnet_separate_import_directive_groups = false`). The formatter applies the ordering.
- Unused usings are never allowed: IDE0005 at error level. This needs `GenerateDocumentationFile`, which is already on, so IDE0005 runs in the build and not only in the IDE.
- Implicit usings stay enabled, so the explicit list stays small. A `GlobalUsings.cs` is not used, to keep dependencies visible per file. (Test projects may add global usings for the test framework only.)

Scenarios:

- GIVEN a file with an unused `using` THEN `dotnet build` fails with IDE0005.
- GIVEN usings out of order THEN `dotnet format --verify-no-changes` fails.
- GIVEN a class that takes dependencies through an explicit constructor and private fields THEN the build fails with IDE0290.
- GIVEN two consecutive blank lines, trailing whitespace, or a missing final newline THEN the build or the format check fails.

## Quality gates

- `.editorconfig` at the repo root: LF, UTF-8 without BOM, 4 spaces, file-scoped namespaces, naming rules, the readability and formatting rules above, and analyzer severities set to warning or error.
- `Directory.Build.props`: `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`, `AnalysisMode=All`, `Nullable=enable`, `ImplicitUsings=enable`, `Deterministic`, `ContinuousIntegrationBuild` in CI, `GenerateDocumentationFile` for public API.
- Analyzers: Meziantou.Analyzer, Roslynator.Analyzers, Microsoft.CodeAnalysis.BannedApiAnalyzers. Noisy rules are downgraded in `.editorconfig` with a comment for each. StyleCop and SonarAnalyzer are not used (see design).
- `dotnet format --verify-no-changes` passes.
- `.gitattributes` enforces LF.
- `global.json` pins the SDK feature band with `rollForward: latestFeature`.
- File names `Directory.Build.props` and `Directory.Packages.props` use the lowercase `p`. (The current repo uses `.Props`, which MSBuild on Linux does not find.)

## Central package management (CPM)

- CPM is required. `ManagePackageVersionsCentrally` is on. Every package version lives only in the repository-root `Directory.Packages.props`, which covers `src/`, `tests/` and `benchmarks/`.
- No `.csproj` may put a `Version` on a `PackageReference`. A CI step fails the build when it finds one.
- `CentralPackageTransitivePinningEnabled` is on, so transitive dependency versions can be pinned centrally.
- NuGet audit is on for direct and transitive packages (`NuGetAudit`, `NuGetAuditMode=all`). Vulnerability warnings (NU1901 to NU1904) become build errors through warnings-as-errors.
- No `packages.lock.json` for now.

Scenarios:

- GIVEN a `PackageReference` with a `Version` attribute in a `.csproj` THEN the CI check fails and names the file.
- GIVEN a package with a known vulnerability THEN the build fails with the NU190x warning as an error.

## Dependabot

- `.github/dependabot.yml` with `nuget` (directory `/`, central package management at the repository root) and `github-actions` ecosystems, weekly, grouped by minor and patch updates, with a PR limit.

## CI (GitHub Actions)

- `ci.yml` on pull request and push to main. Jobs:
  - `build-test` (Linux): restore, build (warnings as errors), format check, CPM check, unit, architecture and CLI tests, `dotnet/sdk` integration test, upload test results.
  - `unit-windows` (Windows): unit tests only, to catch path separator and case-sensitivity bugs.
  - `workflow-lint`: `actionlint` over `.github/workflows`.
  - `secrets`: `gitleaks` over the pull request commit range.
  - A `concurrency` group cancels superseded runs of the same pull request.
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
