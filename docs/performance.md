# Performance

This page shows how fast slnfgen is on three large real repositories, what was changed because of measurements, and how
a regression guard keeps it that way. Every number comes from a command listed below. The numbers are from one machine,
so use them to compare versions of slnfgen on the same machine, not to promise a time on yours.

## Summary

- A full run takes 0.3 to 0.5 seconds on the dotnet/sdk, dotnet/roslyn and dotnet/aspnetcore solutions (206, 399 and 608
  projects).
- About 150 ms of that is process start. The runtime itself, not slnfgen's own work, dominates it.
- Three measured changes made single-thread runs 3% to 14% faster. Output did not change: all 117 checked output hashes
  and exit codes are identical before and after.
- `--parallel` gives a small gain (1% to 10%), and the default stays single-threaded.

## The machine

| Item | Value |
|---|---|
| CPU | AMD Ryzen 7 2700X, 8 cores, 16 threads |
| Memory | 30 GiB |
| OS | Ubuntu 26.04.1 LTS, kernel 7.0.0-44-generic |
| .NET | SDK 10.0.403, runtime Microsoft.NETCore.App 10.0.14 |
| Benchmarks | BenchmarkDotNet 0.15.8 |

The fixtures are the commits pinned in `fixtures.json`. Run `bash scripts/fetch-fixtures.sh all` to fetch them.

## How to reproduce

Run these from the repository root.

```text
dotnet build -c Release src/SlnfGen.Cli/SlnfGen.Cli.csproj
python3 scripts/time-cli.py setup <cli-folder> <work-folder>
python3 scripts/time-cli.py time <cli-folder> <work-folder> timings.json
python3 scripts/time-cli.py startup <cli-folder> startup.json
python3 scripts/time-cli.py hash <cli-folder> <work-folder> hashes.json
```

`<cli-folder>` is the folder that holds `slnfgen.dll`, for example `src/SlnfGen.Cli/bin/Release/net10.0`. Each timed run
is a fresh process, after two warm-up runs, and the script reports the median, minimum and maximum of ten runs. Set
`PERF_RUNS` to change the number of runs.

Component benchmarks (Release only, not part of the pull request gate):

```text
dotnet run -c Release --project benchmarks/SlnfGen.Benchmarks -- --filter '*' --job short
```

The full short run is 80 benchmarks and took about 8 minutes 40 seconds here.

## End-to-end time

Median of ten fresh-process runs of `generate` with the four standard filters (`all`). "Before" is the CLI before the
changes listed below, run by the same script. The spread over all single-thread runs is at most 5.7% of the median.

| Repo | Before, single | After, single | After, `--parallel` | After, `--parallel 4` | Change, single |
|---|---:|---:|---:|---:|---:|
| sdk (206 projects) | 354 ms | 341 ms | 330 ms | 336 ms | -4% |
| roslyn (399 projects) | 408 ms | 373 ms | 351 ms | 361 ms | -9% |
| aspnetcore (608 projects) | 516 ms | 445 ms | 400 ms | 416 ms | -14% |

The other variants (one filter each) show the same pattern: -3% to -4% on sdk, -6% to -8% on roslyn, -11% to -13% on
aspnetcore.

Start-up, median of ten runs: `slnfgen --version` 151.6 ms before and 148.4 ms after; `slnfgen --help` 221.9 ms before
and 215.6 ms after. A spot check with a different harness measured `--version` at 147 ms, which agrees. The same spot
check measured a dry-run of one sdk filter at 374 ms, higher than the table. Absolute times differ by harness and load,
so compare ratios, not single numbers.

## What changed

Each change was measured before and after.

1. **Dynamic PGO off for the CLI** (`TieredPGO` is false in `SlnfGen.Cli.csproj`). A run is short, so the profile
   instrumentation costs more than it saves. Aspnetcore went from 515 to 458 ms and sdk from 351 to 339 ms in a
   10-run experiment. Start-up did not change.
2. **Glob matched over all projects in one call.** The pattern matcher is built once and applied to every project in
   one call. The selection benchmark for the `no-tests` filter went from 9,245 to 5,534 microseconds on aspnetcore
   (-40%), 5,832 to 3,318 on roslyn (-43%) and 2,573 to 1,431 on sdk (-44%).
3. **`ProjectPath.Combine` and `Relative` on spans.** Both walk the path segments as spans and build the result in one
   buffer. The micro-benchmarks halved in time and allocation. Reading all aspnetcore projects went from 31.2 to 26.4
   milliseconds (-15%) and from 49 MB to 36 MB allocated (-27%). A test compares the new code with the old list-based
   version for 4,000 random path pairs.

## Measured and left alone

None of these was more than about 10% of its phase and mattered end to end.

- Loading the config: 21 to 23 microseconds warm. The 78 to 80 ms in a cold process is runtime start-up.
- Writing filters: under 0.3 ms per run warm and about 3 ms cold for four filters.
- Rendering the JSON report: 0.3 to 1.0 ms warm.
- Building the graph: 1.6 ms on aspnetcore. Closure of every project: about 240 microseconds. Cycle search: under 55
  microseconds.
- Runtime settings, each tried with 10 runs: `TieredCompilation=0` (worse), `ReadyToRun=0` (worse), invariant
  globalization (no gain, and it could change culture behaviour), concurrent GC off (no gain), a larger gen0 budget
  (worse).
- Publishing with ReadyToRun is not measured. The repository has no publish pipeline.

## What `--parallel` does

`--parallel` reads the project files with several workers. The graph and the selection stay single-threaded, so the
files written are identical in every mode (the hash check covers all modes). Against single-thread, on the `all`
variant: sdk -3%, roslyn -6%, aspnetcore -10% with one worker per processor, and -1%, -3% and -6% with `--parallel 4`.
It does not slow down the smaller solution. Smaller solutions were not measured. The default stays single-threaded.

## Regression guard

The guard runs the generate pipeline in process through the real composition, after two warm-up runs, and compares the
median of five runs with a baseline stored in `fixtures.json` under `performance`.

| Measure | Limit | Why |
|---|---|---|
| Allocated bytes | at most 1.25 times the baseline | Allocation is identical from run to run, so a tight limit catches real growth without false alarms. |
| Median wall time | at most 3 times the baseline | Shared CI runners are noisy, so this limit is coarse on purpose. |

Baselines (Debug build, because `dotnet test` runs Debug): sdk 9,918,592 bytes and 28.8 ms; roslyn 23,129,080 bytes and
94.3 ms; aspnetcore 54,149,592 bytes and 210.3 ms. A second guard, `ProjectGraphClosureAllocationTests` in the Domain
tests, checks that `Closure` on a synthetic graph of 5,000 projects and 20,000 edges allocates only its result set plus
256 bytes.

Both guards were shown to fail once with a deliberate allocation, then the change was reverted. To move a baseline after
a deliberate change, run the guard, copy the numbers from its failure message into `fixtures.json`, and say why in the
commit.

```text
dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8
```

## Open questions

These measurements do not agree, so they are not settled.

- **Reading the aspnetcore solution file.** BenchmarkDotNet reports 9.7 to 12.8 ms. A plain loop over the same file in
  the same binary takes 58 to 99 ms. The file is read and the project count is right (608), but the cause of the gap is
  not known. Until it is resolved, the solution read is not treated as a hot spot.
- **The load stage in one process.** On aspnetcore it takes 135 to 161 ms warm, while the project reads and the graph
  build take about 26 ms and 2 ms when measured separately. The gap is not explained.
- **Generate-run timing in BenchmarkDotNet.** The error bars are 70% to 770% of the mean, so only the allocation
  figures from that benchmark are used.

## Known limits

- One machine and three fixtures. The ratios may differ on other machines more than the absolute numbers.
- The guard measures Debug builds, so its absolute numbers are not the Release numbers on this page.
- Start-up is dominated by the runtime.

See [the commands](commands.md#parallel) for `--parallel` and [the architecture](architecture.md) for the stages.
