# Proposal: initial slnfgen implementation

Revision: 1 (2026-11-30). Status: awaiting approval.

## Why

Teams with large .NET solutions (hundreds of projects) need small, focused Visual Studio solution filters (`.slnf`). Writing them by hand is slow and they go stale. `slnfgen` generates them from a small declarative config, repeatably, locally and in CI.

## What changes

A new .NET 10 command line tool, `slnfgen`, built from scratch on `main`. Ideas (not code) are borrowed from the `feature/basic-console-runner` WIP branch.

Commands:

- `generate`: read a config, read the solution, build the project reference graph, apply include and exclude rules, write `.slnf` files.
- `doctor`: check the environment, config, solution and graph, and report problems with fix hints.
- `init`: write a starter config file (`-s/--solution` picks the solution, `-o/--output` the folder; with neither, the single solution file in the current folder is used).
- `schema`: print the JSON Schema of the config format.

Modes on `generate`: `--dry-run` (write nothing), `--diff` (show what changes against existing `.slnf` files), `--check` (non-zero exit when any filter drifted), `--parallel [N]` (optional multithreading, default single thread), `--format text|json`.

Cross-cutting requirements:

- Spectre.Console and Spectre.Console.Cli for the CLI, with animations (status spinner, progress bars) while running. Animations switch off automatically when output is redirected, in CI, or with `--no-animation`.
- Clean Architecture, SOLID, TDD.
- Result-driven, not exception-driven (see design).
- Performance optimised and measured.
- Strict `.editorconfig`, analyzers, warnings as errors.
- Dependabot for NuGet and GitHub Actions.
- Human-readable documentation, a contributor guide in the main README, `AGENTS.md` for AI agents, and an installable agent skill.
- GitHub Releases with self-contained binaries for linux-x64, win-x64 and osx-arm64, install scripts and a `slnfgen update` command (tasks T11 and T12, spec rev 18).
- A `.slnx` reader of our own, so project types the Microsoft library does not know (`.proj`, `.pyproj`) no longer fail the whole solution (task T13, spec rev 22).
- Integration tests of the CLI against big real repositories (`dotnet/sdk` on every PR; `dotnet/roslyn` and `dotnet/aspnetcore` on demand through a manually triggered workflow).

## Non-goals (this change)

- Watch mode.
- Config inheritance and `extends`.
- Full MSBuild evaluation of project files (an `--evaluate` mode). The default reader parses project XML directly. Unresolvable references are reported, never silently dropped.
- Publishing to nuget.org, winget, Homebrew, Scoop or apt. Distribution in this change is GitHub Releases only (see `specs/release-and-update.md`).
- Native AOT. Spectre.Console.Cli trim and AOT support is unverified.
- Editing `.sln` or `.slnx` files. `slnfgen` only reads them.

## Decisions from the grill

- Fresh start from `main`.
- One config file holds several named filters.
- Exclude always wins. `doctor` warns when an exclusion removes a project that an included project references.
- `dotnet/sdk` integration test runs in every PR; the other two run only when triggered manually (no schedule for now).
- LF line endings and UTF-8 without BOM, plus `.gitattributes`.
- Projects renamed to clean-architecture layers, with a separate Contracts layer: services are registered only as Contracts interfaces, implementations are internal, and decorators are supported.
- Config declares the target solution, and each generated `.slnf` points to it.
