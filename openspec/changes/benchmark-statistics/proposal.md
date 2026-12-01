# Proposal: benchmark and accuracy statistics

Revision: 2 (2026-12-01). Status: awaiting approval.

Revision 2 adds a reproducibility requirement: a reader must be able to understand how each number was made, and to repeat the measurement and compare.

## Why

The numbers in `docs/performance.md` and the README were typed by hand, from one earlier run, and there are no charts. A reader cannot see at a glance how fast slnfgen is on well-known repositories, or how correct its dependency closure is. Nothing checks that a table and a number elsewhere still agree.

The import scan (a read-only measurement of project references that come from MSBuild imports) produces a new kind of data: the accuracy of the closure against MSBuild's own evaluation. That data needs a standard place to live.

## What changes

1. One data file, `docs/data/statistics.json`, is the single source of every statistic. It has a schema version, the machine, the tool version and commit, and one entry per repository.
2. `scripts/collect-statistics.py` produces entries for the data file by running the released or built CLI on the pinned repositories, and by running the accuracy comparison. It is the only way numbers get into the file.
3. `scripts/render-statistics.py` (Python standard library only) reads the data file and writes the SVG bar charts in `docs/img/` and the generated tables inside marked blocks of `docs/benchmarks.md` and `README.md`. `--check` fails when any generated file differs from what the data would produce.
4. `docs/benchmarks.md` holds the full statistics: machine, method, end-to-end time per repository, closure accuracy per repository, how to refresh, and the limits. The README shows one chart and a short table, and links to it.
5. A reader can reproduce the numbers. Each data point stores how it was made (command, warm-ups, every recorded run). `scripts/collect-statistics.py --verify` repeats a measurement and compares it with the stored one. `docs/benchmarks.md` has a plain-language "How these numbers were made" section with prerequisites and exact commands.
6. CI runs `render-statistics.py --check` and its tests, so a number and its chart cannot drift apart.

Repositories: `dotnet/sdk`, `dotnet/roslyn`, `dotnet/aspnetcore` (already pinned in `fixtures.json`), and `dotnet/iot` and `microsoft/garnet` (new pins).

## Non-goals

- No benchmark numbers produced on CI runners are committed. They are too noisy. CI only checks consistency.
- No support matrix of solution formats, project types or platforms in this change.
- No scaling series (1,000 to 50,000 projects) in this change. The existing section in `docs/performance.md` stays as it is.
- No web page, no external chart service and no new package. Python 3 is already needed by `scripts/oracle_closure.py` and `scripts/time-cli.py`.
- No change to the tool's behavior.

## Approval envelope

- Research: one agent, already running (the import scan that produces the accuracy data).
- Build: one writer per branch, `FastSimple`. T1 and T3 are one writer, in sequence. T2 measures on this machine and is a second writer on the same branch, after T1 is committed.
- Review: spec auditor and test skeptic, always. A security reviewer is not needed: no network code, no new input from outside the repository.
- Time: about three hours of agent time, mostly measuring. Spend: none beyond the model calls.
