# slnfgen

slnfgen writes Visual Studio solution filters (`.slnf`) from a small JSON config. A solution filter lists the projects that Visual Studio loads, so a large solution can open with only the projects you need. Writing these files by hand is slow, and they go out of date when projects change. slnfgen generates them from one config file. It runs the same way on a laptop and in CI, and it reports drift when a committed filter no longer matches the solution. It reads `.sln` and `.slnx` files. It does not change them.

## Install

Linux and macOS:

```bash
curl -fsSL https://github.com/Endrelur/slnfgen/releases/latest/download/install.sh | sh
```

Windows, in Windows PowerShell 5.1 or PowerShell 7:

```powershell
& ([scriptblock]::Create((irm https://github.com/Endrelur/slnfgen/releases/latest/download/install.ps1)))
```

The script downloads the latest release, checks its SHA-256 digest, and installs `slnfgen` into a folder you own, without administrator rights. [docs/install.md](docs/install.md) covers pinning a version, the PATH line, upgrades, checking the download, proxies, mirrors and the supported systems. Use `slnfgen update` to upgrade later.

## Quick start

These steps work from a fresh clone. You need the .NET 10 SDK.

```bash
git clone https://github.com/Endrelur/slnfgen.git
cd slnfgen
dotnet build src/SlnfGen.slnx -warnaserror
export SLNFGEN="dotnet $PWD/src/SlnfGen.Cli/bin/Debug/net10.0/slnfgen.dll"
```

Now make a small sample solution with an app, a library and a test project:

```bash
mkdir -p ../slnfgen-sample/src/{App,Core,Core.Tests}
cd ../slnfgen-sample

cat > src/Core/Core.csproj <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
</Project>
EOF

cat > src/App/App.csproj <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\Core\Core.csproj" />
  </ItemGroup>
</Project>
EOF

cat > src/Core.Tests/Core.Tests.csproj <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\Core\Core.csproj" />
  </ItemGroup>
</Project>
EOF

cat > Sample.slnx <<'EOF'
<Solution>
  <Folder Name="/src/">
    <Project Path="src/App/App.csproj" />
    <Project Path="src/Core/Core.csproj" />
    <Project Path="src/Core.Tests/Core.Tests.csproj" />
  </Folder>
</Solution>
EOF
```

Create a config for the solution, then generate the filter:

```bash
$SLNFGEN init
$SLNFGEN generate
cat default.slnf
```

Real output (the paths are shortened):

```text
Created /path/to/slnfgen-sample/slnfgen.json
Solution: /path/to/slnfgen-sample/Sample.slnx
Next: run slnfgen generate to write the filters.
┌─────────┬──────────┬──────────────┬──────────────────────────────────────┐
│ Filter  │ Projects │ Status       │ Output                               │
├─────────┼──────────┼──────────────┼──────────────────────────────────────┤
│ default │ 3        │ New, written │ /path/to/slnfgen-sample/default.slnf │
└─────────┴──────────┴──────────────┴──────────────────────────────────────┘
```

`default.slnf` lists all three projects. The starter config has one filter with no `include` or `exclude` rules, so every project of the solution is listed. To leave the test project out, add an `exclude` rule, as in the next section.

```json
{
  "solution": {
    "path": "Sample.slnx",
    "projects": [
      "src\\App\\App.csproj",
      "src\\Core.Tests\\Core.Tests.csproj",
      "src\\Core\\Core.csproj"
    ]
  }
}
```

Check the filter, and run the health check:

```bash
$SLNFGEN generate --check
$SLNFGEN doctor
```

`generate --check` prints `Unchanged` and exits with 0. `doctor` prints one line per check and exits with 0.

## The config file

The config file is `slnfgen.json`. It names the solution, and it lists one or more filters. Each filter has a name, optional `include` and `exclude` rules, and an optional output folder.

```json slnfgen-config
{
  "solution": "src/MyApp.slnx",
  "filters": [
    {
      "name": "backend",
      "include": [ { "project": "MyApp.Api", "withDependencies": true } ],
      "exclude": [ { "project": "**/*.Tests" } ]
    }
  ]
}
```

Exclude always wins over include. Projects are matched by name, or by a path and a glob. A filter name is also its default file name, so it is a plain name: no `/`, `\`, `:`, control characters, and not a Windows device name such as `CON`. The full format is in [docs/configuration.md](docs/configuration.md). The config also sets `followImports` (on by default), `operatingSystems` and `msbuildSdks`, which decide what is evaluated: see [dimensions](docs/configuration.md#dimensions), [operating systems](docs/configuration.md#operating-systems) and [msbuildSdks](docs/configuration.md#msbuildsdks).

## Commands

| Command | What it does |
|---|---|
| `slnfgen generate` | Writes the filters. Options: `--dry-run`, `--diff`, `--check`, `--parallel [N]`. |
| `slnfgen doctor` | Checks the config, the solution, the graph and the filters. Writes nothing. |
| `slnfgen init` | Creates a starter config for a solution. |
| `slnfgen schema` | Prints the JSON Schema of the config. |
| `slnfgen update` | Installs the latest stable release in place, or `--version <v>`. `--check` only reports. Reads the release files over HTTPS and checks the SHA-256 digest first. |

Every command accepts `--format text|json`, `-v`, `-q` and `--no-animation`, except `schema`. The options and examples are in [docs/commands.md](docs/commands.md). How fast it is, and how that is measured, is in [docs/performance.md](docs/performance.md).

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Success. |
| 1 | `generate --check` found a filter that differs from disk or is missing. `update --check` found a different release. |
| 2 | Config error or a bad option. |
| 3 | `doctor` found an error. |
| 4 | An input could not be read. |
| 5 | A file could not be written. |
| 6 | `update` failed: the release feed is unreachable or has no asset for this platform, the download does not match its checksum, the executable is not a self-contained install, its folder is not writable, or the replacement failed. The installed file is unchanged. |
| 70 | Unexpected internal error. |
| 130 | Cancelled with Ctrl+C. |

Warnings never change the exit code. The finding ids and their fixes are in [docs/troubleshooting.md](docs/troubleshooting.md).

## Doctor, diff and check in CI

- `slnfgen generate --check` writes nothing. It exits with 1 when a committed `.slnf` differs from what the config would produce. Use it to stop a pull request that changes a project but leaves its filter stale.
- `slnfgen doctor` exits with 3 when it finds an error, such as a missing project or a pattern that matches nothing. Warnings are printed and do not fail the job.
- `slnfgen generate --diff --dry-run` prints the projects each filter would add and remove. It is useful in a pull request log.
- Add `--format json` for a script to read. Each command prints one JSON document.

## Architecture in brief

slnfgen has five layers: Domain, Contracts, Application, Infrastructure and Cli. The Application and Infrastructure implementations are internal, and the layers reference each other only in one direction. [docs/architecture.md](docs/architecture.md) shows how a run flows through them.

## Contributing

Prerequisites: the .NET 10 SDK. `global.json` pins the SDK band.

- Build with warnings as errors: `dotnet build src/SlnfGen.slnx -warnaserror`
- Run the unit tests: `dotnet test src/SlnfGen.slnx -- --filter-not-trait "Category=Integration" --ignore-exit-code 8`
- Check formatting: `dotnet format src/SlnfGen.slnx --verify-no-changes`
- Check package versions: `scripts/check-cpm.sh`

The exact commands are in [docs/dev-commands.md](docs/dev-commands.md).

- **Test first.** Write a failing test, then the code that makes it pass.
- **Layers.** Application and Infrastructure implement interfaces from Contracts. Operations that can fail return a `Result` with an `Error`, and they do not throw.
- **Readability.** Name intermediate values. Use named arguments for literals. Keep methods short. Write summaries that say what a type is for. Comments say why, not what.
- **Warnings are errors.** The `.editorconfig` is strict, and `dotnet build -warnaserror` must pass. Do not weaken an analyzer to get a build through.
- **Branches and pull requests.** Work on a branch, make small commits, and open a pull request to `main`. Every pull request runs CI (build, format check, central package check, unit tests, the sdk integration test, Windows unit tests, workflow lint and a secrets scan). Dependabot pull requests for NuGet and GitHub Actions go through the same checks.

The full guide is [CONTRIBUTING.md](CONTRIBUTING.md). Notes for AI coding agents are in [AGENTS.md](AGENTS.md). The agent skill for using slnfgen is in [skills/slnfgen/SKILL.md](skills/slnfgen/SKILL.md).

The steps to cut a release, and what the release workflow checks, are in [docs/releasing.md](docs/releasing.md). The release notes are in [CHANGELOG.md](CHANGELOG.md).

## Roadmap

Not built yet:

- Watch mode, which regenerates filters when a solution changes.
- Config inheritance (`extends`).
- Full MSBuild evaluation of project files (an `--evaluate` mode). The default reader parses the XML and reports what it cannot resolve.
- A NuGet package, and a package-manager release (winget, Homebrew, Scoop, apt). The GitHub release with standalone binaries and install scripts exists; see [docs/install.md](docs/install.md).

Also not built: a `list` command, a `validate` command (use `doctor`), and generating filters from launch settings.

## Known limits

- The clone URL is the repository URL from `Directory.Build.props`. This branch was not pushed, so the quick start was checked against a local clone of the branch.
- Visual Studio opening a `.slnf` that points at a `.slnx` file has not been checked.
- `dotnet sln <file>.slnf list` accepts the generated files.
- Project references from imported build files (`Directory.Build.props`, `Directory.Build.targets`, and the literal and wildcard `Import` elements) are followed (`followImports`). Item transforms (`@()`, `%()`) and targets are not evaluated. A condition that the evaluator cannot decide is kept and reported as `GEN006`. Conditions on the configuration, the platform, the target framework and the operating system are evaluated over their values. `Update` items are not applied, and a named item list is applied with `Include` and `Remove`.
- Windows has not been run by hand. The unit tests run on Windows in CI on every pull request, and that is the only Windows check so far. The integration tests and the fixture scripts do not run on Windows.
- The tool is not published to NuGet. Install the GitHub release with the script in [docs/install.md](docs/install.md), or build from source.

## License

[MIT License](LICENSE)

<!-- statistics:begin readme-chart -->
![Recall per repository in run 0.2.0: highest recall avalonia 100.0%, lowest recall orleans 22.1%; 44 unexplained misses in the run.](docs/img/accuracy-recall.svg)
<!-- statistics:end readme-chart -->

<!-- statistics:begin readme-table -->
Source: `runs[-1].results[].accuracy` in `docs/data/statistics.json`, summed over the repositories of the latest run.

| Measure | Value |
| :--- | ---: |
| Repositories | 30 |
| Valid samples | 291 |
| Ground-truth projects | 2484 |
| Found | 2270 |
| Missed | 214 |
| Recall (pooled) | 91.4% |
| Share of complete filters | 82.5% |
| Unexplained misses | 44 |
| Of which only level 3 would explain | 44 |
<!-- statistics:end readme-table -->
