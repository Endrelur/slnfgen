# Developer commands

Run from the repository root. The SDK comes from `global.json` (10.0.100 or later, 10.0 band).

- Build, warnings as errors: `dotnet build src/SlnfGen.slnx -warnaserror`
- Tests except Integration: `dotnet test src/SlnfGen.slnx -- --filter-not-trait "Category=Integration" --ignore-exit-code 8`
- Integration tests only: `dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8`
- Format check: `dotnet format src/SlnfGen.slnx --verify-no-changes`
- Central package check: `scripts/check-cpm.sh`

Tests run on xUnit v3 with Microsoft.Testing.Platform. `global.json` selects that runner.

`--ignore-exit-code 8` exempts only MTP's "zero tests ran" code. A project whose filter matches nothing
(the Integration project in the first command) therefore does not fail the run. Other failures still exit non-zero.

## Integration tests on big repositories

The tests run the built CLI against the root solution of `dotnet/sdk`, `dotnet/roslyn` and `dotnet/aspnetcore`.
The commits are pinned in `fixtures.json`. A checkout lives in `.fixtures/<name>` and is git-ignored.

- Fetch one checkout: `scripts/fetch-fixtures.sh sdk` (also `roslyn`, `aspnetcore`). Fetch all three: `scripts/fetch-fixtures.sh all`.
  The fetch is shallow, skips a checkout that is already at the pinned commit, and prints the disk use.
  It needs `git` and `python3`.
- Run one repository: `dotnet test src/SlnfGen.slnx -- --filter-trait "Repo=sdk" --ignore-exit-code 8`
  (replace `sdk` with `roslyn` or `aspnetcore`).
- Run all three: `dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8`

A missing checkout skips its tests locally with a message that names the fetch command. When `CI` is set, a missing
checkout fails the test. A checkout that is not at the pinned commit fails too.

Environment variables:

- `SLNFGEN_FIXTURES_DIR`: the folder that holds the checkouts. The default is `.fixtures`. The fetch script and the tests both read it.
- `SLNFGEN_CLI_DLL`: the CLI assembly to run. The default is `src/SlnfGen.Cli/bin/<Configuration>/net10.0/slnfgen.dll`,
  which the test project builds.
- `CI`: set by GitHub Actions. It turns a missing checkout into a failure.

The expected numbers in `fixtures.json` come from two sources: the tool's own output on the pinned commit (`observed`) and
the independent oracle (`oracle`). To print the oracle numbers for a solution:

- `python3 scripts/oracle_closure.py .fixtures/sdk/sdk.slnx --start dotnet --exclude '**/*Test*/**' --exclude '**/test/**'`
- `python3 scripts/oracle_closure.py .fixtures/aspnetcore/AspNetCore.slnx --start Microsoft.AspNetCore --exclude '**/*Test*/**' --exclude '**/test/**' --property RepoRoot=.`
  The oracle resolves a path-like property against `--config-dir`, which defaults to the solution folder. The fixtures state their
  properties relative to the solution folder, so the default is the right base for them.

When a pin changes, fetch the new commit, rerun the oracle, update both sets of numbers in `fixtures.json`, and run the tests.
A new pinned commit is a deliberate change, reviewed like any other.

Heavy run on GitHub: the `Integration (heavy)` workflow is started by hand from the Actions tab (`workflow_dispatch`), and it
takes a `repo` input (`sdk`, `roslyn`, `aspnetcore` or `all`). With the GitHub CLI: `gh workflow run integration-heavy.yml -f repo=roslyn`.

## Synthetic solution for a repository without one

`scripts/make-solution.py --repo DIR --output FILE.slnx` writes a `.slnx` that holds every `.csproj` under the repository, with one solution folder per directory, sorted and deterministic. Build output and hidden folders are skipped. `scripts/fetch-fixtures.sh iot` runs it for the iot checkout and keeps the file out of `git status` through `.git/info/exclude`.

## Accuracy tests

`tests/SlnfGen.IntegrationTests/Accuracy` compares the closure that the CLI writes for each sampled project with the MSBuild closure from `scripts/msbuild_closure.py`. The samples are in `docs/data/accuracy-samples.json`. Run them with `dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8`, or only the accuracy tests with `--filter "FullyQualifiedName~AccuracyIntegrationTests"`. They need `python3` and `dotnet` on `PATH`, and they skip with a message when either is missing.

## MSBuild ground truth

`scripts/msbuild_closure.py` gives the closure that MSBuild itself evaluates, including the references that come from
imports, `Directory.Build.props` and `Directory.Build.targets`. The oracle script above reads the XML only and does not see
those. It needs `python3` and the .NET SDK on `PATH`, and it uses the SDK that `global.json` selects. Standard library only.

- Closure of one project in a solution: `python3 scripts/msbuild_closure.py --repo . --solution Garnet.slnx --start libs/common/Garnet.common.csproj --json /tmp/closure.json`
- Closure of a list of projects, with a global property: `python3 scripts/msbuild_closure.py --repo . --projects A/A.csproj B/B.csproj --property Configuration=Release --json /tmp/closure.json`
- A repository with generated imports (Arcade's `artifacts/bin/GenerateFiles`, missing in a fresh clone), and an SDK pin that is not installed: `python3 scripts/msbuild_closure.py --repo .fixtures/aspnetcore --solution AspNetCore.slnx --start Microsoft.AspNetCore.Components --stub-missing-imports --json /tmp/closure.json`

The JSON holds, per start project, its sorted closure and whether every project in it evaluated. It holds the edges of each
evaluated project, with the file that defines each edge, and a `tool` block (the SDK and MSBuild versions). Failed projects
and stubbed imports are listed in `warnings`. Exit status: 0 success, 1 some project failed to evaluate (the JSON is still
written), 2 usage error, 3 environment error (no `dotnet`, or an SDK pin that cannot be met even in a scratch copy).

The tool never restores, never builds and never writes inside `--repo`. Its `--json` file must be outside the repository.
If `global.json` pins an SDK that is not installed, the tool evaluates a scratch copy whose `global.json` keeps only
`msbuild-sdks`, and it prints one line that says so. `--stub-missing-imports` writes empty `<Project />` placeholders in
that scratch copy only, for imports that MSBuild reports as missing (MSB4019), and lists each one in `warnings`.

Limits: it evaluates; it does not restore, so `project.assets.json` and the NuGet-generated props are not read; items that
targets add at build time are not seen; the default configuration is used, plus the `--property` values; a multi-targeted
project contributes the union of its evaluations, one per `TargetFrameworks` entry; a Windows-only project fails on Linux
and macOS (for example a C++ `.vcxproj` without the Visual Studio toolset), and it is listed in `warnings`. Stubs are empty,
so a property that a generated file would define stays undefined. The probe target uses the `CustomAfterMicrosoftCommonTargets`
and `CustomAfterMicrosoftCommonCrossTargetingTargets` hooks, so a project that does not import them is evaluated with
`-getItem` instead. A repository that sets those two properties itself is overridden for the run.

Tests: `bash scripts/tests/run.sh` runs `scripts/tests/test-msbuild-closure.sh`. Its tests that evaluate projects skip when
`dotnet` is missing.

### Threat model of the ground-truth tool

`scripts/msbuild_closure.py` evaluates the repository's MSBuild logic with `dotnet msbuild`. MSBuild can run property functions and tasks that the repository defines, so the tool can run code from the repository. Run it only on repositories you trust. It never writes in the repository: it evaluates a scratch copy. The `--json` target must be a regular file, and each run prints the SDK that evaluates the projects. When no `global.json` pins an SDK, that is the SDK of your shell.

## Other checks

- Lint the workflows with a pinned actionlint, checksum checked: `bash scripts/lint-workflows.sh`
- Lint the shell scripts: `shellcheck scripts/*.sh scripts/tests/*.sh`
- Run the script tests (release tag check, packaging, checksums, smoke test, changelog, the installers against a local release server, and the installer check): `bash scripts/tests/run.sh`
- Install and update end to end on this machine (publishes two versions, a few minutes): `bash scripts/tests/e2e-update.sh`
- The PowerShell installer tests (Windows only, in both editions): `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/tests/test-install-ps1.ps1` and `pwsh -NoProfile -File scripts/tests/test-install-ps1.ps1`
- Smoke test a built executable: `bash scripts/smoke-test.sh <path-to-slnfgen> <version>`

