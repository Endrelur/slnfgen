# Contributing to slnfgen

This guide covers setup, the code rules, the tests, and the steps for the common changes. Start with the [README](README.md) for what the tool does. Notes for AI coding agents are in [AGENTS.md](AGENTS.md), which is the single source of truth for agent rules.

## Setup

1. Install the .NET 10 SDK. `global.json` selects the 10.0 band with `latestFeature` roll-forward.
2. Clone the repository and build with warnings as errors:

   ```bash
   dotnet build src/SlnfGen.slnx -warnaserror
   ```

3. Run the unit tests:

   ```bash
   dotnet test src/SlnfGen.slnx -- --filter-not-trait "Category=Integration" --ignore-exit-code 8
   ```

Run the commands from the repository root. The full list of commands is in [docs/dev-commands.md](docs/dev-commands.md).

## Commands you will use

| Task | Command |
|---|---|
| Build, warnings as errors | `dotnet build src/SlnfGen.slnx -warnaserror` |
| Unit tests (no integration) | `dotnet test src/SlnfGen.slnx -- --filter-not-trait "Category=Integration" --ignore-exit-code 8` |
| One project | `dotnet test tests/SlnfGen.Application.Tests -- --filter-not-trait "Category=Integration"` |
| One class by name | `dotnet test tests/SlnfGen.Domain.Tests --filter "FullyQualifiedName~ResultTests"` |
| Integration tests only | `dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8` |
| Format check | `dotnet format src/SlnfGen.slnx --verify-no-changes` |
| Central package check | `scripts/check-cpm.sh` |
| Run the tool | `dotnet run --project src/SlnfGen.Cli -- generate --help` |

## Project layout

The repository has five layers, the tests, and the benchmark project.

```text
src/
  SlnfGen.slnx                 the solution file
  SlnfGen.Domain/              results, projects, graph, filters, findings. No references.
  SlnfGen.Contracts/           public interfaces and request and report types
  SlnfGen.Application/         use cases, selection, diff, one class per doctor check
  SlnfGen.Infrastructure/      config files, solution files, project XML, .slnf files
  SlnfGen.Cli/                 commands, renderers, progress, exit codes, composition root
tests/
  SlnfGen.Domain.Tests/
  SlnfGen.Application.Tests/
  SlnfGen.Infrastructure.Tests/
  SlnfGen.Cli.Tests/
  SlnfGen.ArchitectureTests/
  SlnfGen.IntegrationTests/
benchmarks/
  SlnfGen.Benchmarks/
schema/slnfgen.schema.json     the committed config schema
scripts/check-cpm.sh           the package version check
docs/                          user docs and dev-commands.md
openspec/                      the change proposal, design, tasks and specs
skills/slnfgen/                the installable agent skill
```

Inside a layer, files are grouped by feature (`Generate`, `Doctor`, `Selection`), not by kind. Namespaces follow the folders. Each test project mirrors the folder tree of the layer it tests.

For the reasons behind the layers, read [docs/architecture.md](docs/architecture.md) and `openspec/changes/initial-implementation/design.md`.

## Dependency rules

Each project may reference only the projects below it.

| Project | May reference |
|---|---|
| Domain | nothing |
| Contracts | Domain |
| Application | Contracts, Domain |
| Infrastructure | Contracts, Domain |
| Cli | Application, Infrastructure, Contracts, Domain |

Application never references Infrastructure, and Infrastructure never references Application. Only `Program.cs` and `Composition/` in the Cli project call `AddApplication()` and `AddInfrastructure()`.

`ProjectReferenceRulesTests` checks these references on every test run.

## The Result convention

Operations that can fail return `Result` or `Result<T>`. A `Result` holds either a value or an `Error` (a code, a message and an optional path). Read it with `TryGetValue`, `TryGetError` or `Match`, and do not catch exceptions for control flow.

Exceptions are caught in one place, at the Infrastructure boundary, and turned into an `Error`. The Cli maps the `ErrorCode` to an exit code in one class, `ExitCodes`. `BannedSymbols.txt` bans the throwing helpers in Domain and Application.

## Dependency injection and contracts

- Register every service as an interface from Contracts: `services.AddSingleton<IConfigLoader, JsonConfigLoader>()`. Do not register a concrete type.
- Implementations in Application and Infrastructure are `internal sealed` classes. The only public members of those assemblies are the `Add...()` extension methods.
- Constructor injection only. No service locator and no static access to the provider.
- Use cases are transient. Stateless logic and checks are singletons.
- A decorator wraps the service it decorates. Use `Decorate<TService, TDecorator>()` from `Cli/Composition`. The decorator takes the inner service as a primary constructor parameter. The current decorators are the timing decorators for `generate` and `doctor`.
- Decorate only coarse operations (a use case, a project), never code that runs per element.

## Readability rules

Readability comes before cleverness. A new reader must follow the code without a comment that restates it. The `.editorconfig` covers formatting. These rules cover the rest, and reviewers check them.

- **Name intermediate values.** Prefer one more variable over a long nested call. `projectsToRemove` says what it is. A chain of five calls does not.
- **Use named arguments** whenever the call is not obvious from the values. Always for `true`, `false`, `null` and numbers, and whenever two arguments have the same type.
- **Keep methods short.** One job per method, read top to bottom. Use block bodies for methods with logic. Use expression bodies only for trivial members.
- **Avoid nested ternaries and long LINQ chains.** Split a chain into named steps.
- **Explicit types** unless the type is obvious from the right-hand side. `var` only when it is.

Checklist for every change:

- [ ] Each type has an XML `<summary>` that says what it is for. It does not describe how it works.
- [ ] Each public member of Contracts and Domain has a summary.
- [ ] Comments explain why. A comment that says what the code does means the code should be renamed or split.
- [ ] Primary constructors are used for classes that take dependencies or values. Parameters are not reassigned. A transformed value gets its own field.
- [ ] Usings are in alphabetical order, with `System` not first. There are no unused usings. Usings sit outside the namespace.
- [ ] File-scoped namespaces. Allman braces on a new line. Always braces, even for one statement.
- [ ] One blank line between members. A blank line before a `return` that follows other statements.
- [ ] Aim for lines of at most 120 columns. The build does not enforce it. Long argument lists put one argument per line.
- [ ] LF line endings, UTF-8 without a byte order mark, four spaces, a final newline, no trailing spaces.

Enforced by the build: `dotnet build -warnaserror` fails on unused usings (IDE0005), formatting (IDE0055), blank lines (IDE2000), missing literal names (MA0003), and on methods or types that are too complex or coupled (CA1502, CA1505, CA1506). The limits are in `CodeMetricsConfig.txt`. CA1506 is 40, which the owner approved. A class is split along a real responsibility, not only to stay under the limit.

Not enforced by a tool, so reviewers check them: method size, cohesion, duplication, and names.

## Warnings are errors

`Directory.Build.props` sets `TreatWarningsAsErrors`, `AnalysisMode=All`, `EnforceCodeStyleInBuild` and `GenerateDocumentationFile`. Missing XML comments on public members fail the build.

Do not weaken an analyzer to get a change through. If an analyzer is wrong for one case, suppress it in that case with a reason. Use `[SuppressMessage(..., Justification = "...")]` in code, or a severity line with a comment in `.editorconfig`.

## Tests

### Where tests live

| Project | Tests |
|---|---|
| `SlnfGen.Domain.Tests` | Domain types: results, paths, graph, closure, cycles. |
| `SlnfGen.Application.Tests` | Use cases with substitutes for the contracts, selection, diff, each doctor check, the DI registration. |
| `SlnfGen.Infrastructure.Tests` | Config loading and writing, the committed schema, solution and project reading, the `.slnf` store, and the documentation tests. |
| `SlnfGen.Cli.Tests` | Commands, options, renderers, progress, exit codes, the composition, end-to-end runs, and the docs coverage test. |
| `SlnfGen.ArchitectureTests` | Project reference rules. |
| `SlnfGen.IntegrationTests` | Tests that run against real repositories. They have the `Integration` trait. |

Each test project mirrors the folder tree of the layer it tests.

### Libraries

- xUnit v3 on Microsoft Testing Platform. Test methods are `[Fact]` and `[Theory]`.
- Shouldly for assertions: `value.ShouldBe(expected)`, `ShouldContain`, `ShouldBeTrue`.
- NSubstitute to replace a contract in use case tests: `Substitute.For<ISolutionReader>()`.
- Spectre.Console.Testing and Spectre.Console.Cli.Testing in the Cli tests. `CliTestHost` runs the real command application with a test console.
- Helpers that more than one test project needs live in `tests/Shared` (`TempDirectory`, `ResultAssertions`, `RepositoryFiles`, namespace `SlnfGen.TestSupport`). Each test project links them with a `Compile Include` line, so there is one copy of each. Helpers for one project, such as `CliTestHost`, stay in that project's `Support/` folder.

### How to write a test

1. Write the test first, and run it. It must fail for the right reason.
2. Name it `Method_Scenario_Expected`. The name is the specification.
3. Arrange the inputs, act once, then assert. Use a helper for repeated setup.
4. Assert on `Result` values, not on thrown exceptions.
5. Use `TempDirectory` for files. It removes them when the test ends.

Example, from `JsonConfigLoaderTests`:

```csharp
[Fact]
public void Load_OmittedProperties_ReturnsEmptyDictionary()
{
    string configPath = directory.WriteText("slnfgen.json", """
        { "solution": "App.sln", "filters": [ { "name": "all" } ] }
        """);

    SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

    config.Properties.ShouldBeEmpty();
}
```

### Running the tests

- The default command excludes the integration tests: `dotnet test src/SlnfGen.slnx -- --filter-not-trait "Category=Integration" --ignore-exit-code 8`.
- `--filter` works on this SDK, for example `dotnet test tests/SlnfGen.Domain.Tests --filter "FullyQualifiedName~ResultTests"`. Use the Microsoft Testing Platform option `-- --filter-class "*ResultTests*"` if you prefer it.
- A trait filter goes after `--`: `-- --filter-trait "Category=Integration"`.

### Why `--ignore-exit-code 8`

The runner exits with code 8 when a project runs zero tests. The solution-level command runs every project with the same filter. The Integration project then has no tests left and exits with 8. Without the flag, the whole run would fail. `--ignore-exit-code 8` ignores only that code. A failing test still fails the run with code 1.

### Doc tests

The documentation is tested. These tests run with the unit tests:

- `DocExamples` loads every `json slnfgen-config` block in the docs with the real config loader.
- `DocsCoverage` checks that every command and option in `--help` is in `docs/commands.md`.
- `LinkCheck` checks that every relative link and anchor in the docs exists.
- `SkillFrontmatter` checks the agent skill's header.

If you change a command, an option, or a config field, the docs tests will tell you what to update.

## The config schema

The schema is generated from the config types in `SlnfGen.Infrastructure/Configuration`. The committed copy is `schema/slnfgen.schema.json`. A test compares them. When they differ, the test fails and prints the command to regenerate:

```bash
SLNFGEN_UPDATE_SCHEMA=1 dotnet test tests/SlnfGen.Infrastructure.Tests
```

Run it, review the diff, and commit the schema with the change.

## Central package management

- Every package version lives in the root `Directory.Packages.props`. Project files list the package without a version.
- Add a package by adding a `PackageVersion` line there, then a `PackageReference` without `Version` in the project file that needs it.
- `scripts/check-cpm.sh` fails when any `.csproj`, `.props` or `.targets` file sets a version on a `PackageReference`. It names the file and line.
- Keep `Directory.Build.props` and `Directory.Packages.props` in lowercase on Linux. MSBuild does not find `.Props`.
- NuGet audit is on (`NuGetAudit` and `NuGetAuditMode=all`). Its findings are build warnings, and `TreatWarningsAsErrors` turns them into errors. This is set in the props files and was not exercised with a vulnerable package here.

Check it:

```bash
scripts/check-cpm.sh
```

## How to add a CLI option

Example: a `--my-option` flag on `generate`.

1. **Settings.** Add the property to `GenerateSettings` with `[CommandOption("--my-option")]` and a `[Description]`. Describe the option in one short sentence. This text is the help text.
2. **Request.** Add the value to the request record, `GenerateRequest` in `SlnfGen.Contracts/Generate`, and pass it in `ToRequest`.
3. **Use case.** Read the request in `GenerateFiltersUseCase` or the step it affects. Keep the logic in the Application layer. A request option reaches selection only by extending `GenerateRequest` and the `ISelectionResolver.Resolve` signature in `SlnfGen.Contracts/Filters/ISelectionResolver.cs`, passed down from `GenerateFiltersUseCase` through `FilterRunner`. Otherwise the use case reads it. Selection runs once per filter, so a per-filter setting belongs in `FilterSpec`, as in the config field recipe.
4. **Test the option.** In `tests/SlnfGen.Cli.Tests/Commands/Generate/GenerateOptionTests.cs`, add a test that runs `host.Run("generate", "--my-option")` and checks `host.UseCases.Generate.ReceivedRequest()`.
5. **Docs.** Add the option to the table in `docs/commands.md` under the command. The `DocsCoverage` test fails until you do.

## How to add a command

Example: a `list` command.

1. **Command class.** Add `Commands/List/ListCommand.cs`. Derive from `CliCommand<TSettings>` when the command prints a report, or from `Command<TSettings>` for a plain one. Add a `[Description]` on the class.
2. **Settings.** Add `ListSettings` in the same folder. Derive from `CommonCommandSettings` to get `--format`, `-v`, `-q` and `--no-animation`.
3. **Use case.** Add the interface in `SlnfGen.Contracts`, the implementation in `SlnfGen.Application` as an internal class, and register it in `ApplicationServiceCollectionExtensions.AddApplication` as `services.AddTransient<IListUseCase, ListUseCase>()`.
4. **Renderers.** Add text and JSON renderers behind the command's report renderer interface (`IGenerateReportRenderer`, `IDoctorReportRenderer` or `IInitReportRenderer`, each deriving from `IFormatRenderer`), and register them in `CliServiceCollectionExtensions`.
5. **Register the command.** Add it in `CommandAppFactory.AddCommands`, with at least one `.WithExample(...)`. The examples are validated when the application starts.
6. **Tests.** Add the command to `CommandAppConfigurationTests.Commands`, and to the help tests. Then add a test class under `tests/SlnfGen.Cli.Tests/Commands/List/`.
7. **Docs.** Add a `## list` section to `docs/commands.md`. The `DocsCoverage` test checks for the heading and the options.

## How to add a doctor check

Example: a check that warns about a missing `.editorconfig`.

1. **The check.** Add `Application/Doctor/EditorconfigCheck.cs`:

   ```csharp
   /// <summary>
   /// Warns when the solution folder has no editor configuration file.
   /// </summary>
   internal sealed class EditorconfigCheck(IFileSystemProbe fileSystem) : IDoctorCheck
   {
       private const string FindingId = "DOC050";

       public IReadOnlyList<Finding> Run(DoctorContext context)
       {
           ...
       }
   }
   ```

   Use a new id in the `DOCnnn` series. Return `Finding` values with a severity and a hint. Do not change `DoctorUseCase` to make the check run.
2. **Register it.** Add `services.AddSingleton<IDoctorCheck, EditorconfigCheck>();` in `AddApplication`, in the place where the report should show it.
3. **Update the order test.** `DoctorCheckRegistrationTests` lists the checks in report order. Add the class name there.
4. **Tests.** Add `EditorconfigCheckTests` in `tests/SlnfGen.Application.Tests/Doctor/`. Copy the setup of the nearest existing check test, for example `ExclusionImpactCheckTests`. The class above is a sketch: its body is left out, and it must compile before you commit it.
5. **Docs.** Add the id, severity, meaning, cause and fix to `docs/troubleshooting.md`.

## How to add a selection feature

Selection decides which projects a filter lists. The pieces are:

- `SlnfGen.Domain/Filters/SelectionRule`: a rule, with its pattern and `WithDependencies`.
- `Application/Selection/ProjectPatternMatcher`: matches a pattern to a project.
- `Application/Selection/SelectionResolver` and `SelectionRuleApplier`: build the start set and the removal set, and subtract.
- `Application/Selection/SelectionDiagnostics`: the `SEL` findings.
- `Infrastructure/Configuration/FilterDefinitionMapper`: maps the config rules to the domain rules.

For a change to matching, write the test in `tests/SlnfGen.Application.Tests/Selection/ProjectPatternMatcherTests.cs` first. For a change to the start or removal set, use `SelectionResolverTests`. Document the rule in `docs/configuration.md`.

## How to add a config field

Example: a `description` on each filter.

1. **Config type.** Add the property to `ConfigFilterDocument` in `Infrastructure/Configuration`. Add a `[Description]` on it. The description becomes the schema text.
2. **Domain type.** If the value is used, add it to `FilterSpec` in `SlnfGen.Domain/Filters`.
3. **Map it.** Map the value in `FilterDefinitionMapper.Map` (config to domain), and in `ConfigDocumentFactory.FilterFrom` (domain to config, used by `init` and the writer).
4. **Validate it.** If the value has rules, check them in `FilterDefinitionMapper` and return `ConfigErrors.Invalid` with a message that names the filter.
5. **Regenerate the schema.** Run `SLNFGEN_UPDATE_SCHEMA=1 dotnet test tests/SlnfGen.Infrastructure.Tests`, then review `schema/slnfgen.schema.json`.
6. **Tests.** Add a loader test in `JsonConfigLoaderTests`, a round-trip case in `JsonConfigRoundTripTests`, and a line in `ConfigSchemaContentTests` if the example uses it.
7. **Docs.** Add the field to the table in `docs/configuration.md` and to an example in a `json slnfgen-config` block. `DocExamples` will load that example.

The `ConfigSchemaFreshnessTests` test fails until step 5 is done.

## Releases

The steps to cut a release, the workflow that builds it, how to verify the assets and the attestation, and how to re-run or delete a release are in [docs/releasing.md](docs/releasing.md). Add the notes of each version to `CHANGELOG.md`.

The install scripts, `scripts/install.sh` and `scripts/install.ps1`, are described in [docs/install.md](docs/install.md). `scripts/tests/run.sh` runs their tests (`test-install-sh.sh`), which serve a fake release on `127.0.0.1`. `scripts/tests/test-install-ps1.ps1` runs on Windows in both PowerShell editions. `scripts/tests/e2e-update.sh` installs and updates end to end, and CI runs it on Linux, macOS and Windows in the `install-e2e` job. The file names of the release are defined once, in [docs/releasing.md](docs/releasing.md#release-file-names).

## Branches and pull requests

- Start from `main`. Name the branch by its purpose, for example `feat/list-command` or `fix/parallel-exit-code`.
- Make small commits. Each commit builds with `dotnet build src/SlnfGen.slnx -warnaserror` and passes the unit tests.
- Write commit messages in the form `type(scope): summary`, for example `feat(cli): add the list command`.
- Open a pull request to `main` when the branch is ready. Describe what changed and how you checked it.
- CI runs on every pull request: build with warnings as errors, format check, central package check, unit, architecture and CLI tests, the sdk integration test, unit tests on Windows, workflow lint and a secrets scan (`.github/workflows/ci.yml`). Dependabot pull requests for NuGet and GitHub Actions go through the same checks. The heavy integration run for roslyn and aspnetcore is started by hand (`.github/workflows/integration-heavy.yml`).

### Branch rules for `main`

`main` is protected by a repository ruleset. The ruleset is kept in [`.github/rulesets/main.json`](.github/rulesets/main.json) so that it can be reviewed and imported again.

- Every change reaches `main` through a pull request. Nobody pushes to `main`, deletes it or force-pushes it.
- All six required CI checks must succeed, and the branch must be up to date with `main` before it merges: build and sdk integration (Linux), unit tests (Windows), workflow and script lint, secrets scan, and the install and update end-to-end job on Ubuntu and Windows.
- The install and update end-to-end job on macOS still runs on every pull request, but it is not required. GitHub's macOS runners queue for 10 to 15 minutes at times, and a required check that never starts would block every merge. Look at its result before you merge a change to the installer or the updater.
- No approving review is required, because a project with one maintainer cannot approve its own pull request. Raise `required_approving_review_count` in the file when a second maintainer joins.
- The release workflow is not a required check. It runs only when release files change.
- If a check is renamed in `.github/workflows/ci.yml`, change its name in the ruleset in the same pull request, or merging stops.
- To apply or change the ruleset: repository Settings, Rules, Rulesets, then New ruleset, Import a ruleset, and choose the file.

## Pull request checklist

- [ ] The tests were written first, and they pass with the unit test command.
- [ ] `dotnet build src/SlnfGen.slnx -warnaserror` passes with no warnings.
- [ ] `dotnet format src/SlnfGen.slnx --verify-no-changes` passes.
- [ ] `scripts/check-cpm.sh` passes.
- [ ] A config change regenerated `schema/slnfgen.schema.json`, and the docs show the field.
- [ ] A command, option or doctor check is in `docs/commands.md` or `docs/troubleshooting.md`.
- [ ] No analyzer was weakened. Any suppression has a reason.
- [ ] The readability checklist above was followed.
