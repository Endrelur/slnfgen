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

## Other checks

- Lint the workflows with a pinned actionlint, checksum checked: `bash scripts/lint-workflows.sh`
- Lint the shell scripts: `shellcheck scripts/*.sh scripts/tests/*.sh`
- Run the script tests (release tag check, packaging, checksums, smoke test, changelog, the installers against a local release server, and the installer check): `bash scripts/tests/run.sh`
- Install and update end to end on this machine (publishes two versions, a few minutes): `bash scripts/tests/e2e-update.sh`
- The PowerShell installer tests (Windows only, in both editions): `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/tests/test-install-ps1.ps1` and `pwsh -NoProfile -File scripts/tests/test-install-ps1.ps1`
- Smoke test a built executable: `bash scripts/smoke-test.sh <path-to-slnfgen> <version>`

