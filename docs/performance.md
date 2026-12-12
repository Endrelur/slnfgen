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

The other variants (one filter each) show the same pattern.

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

None of these was more than about 10% of its phase, or mattered end to end.

- Config load (21 to 23 microseconds warm), filter writes (under 0.3 ms warm), JSON report rendering (0.3 to 1.0 ms
  warm), graph build (1.6 ms on aspnetcore), closure (about 240 microseconds), cycle search (under 55 microseconds).
- Runtime settings, each tried with 10 runs: `TieredCompilation=0`, `ReadyToRun=0`, invariant globalization, concurrent
  GC off and a larger gen0 budget gave no gain or were worse. The shipped executable is published with ReadyToRun; see [releasing.md](releasing.md#measured-sizes-and-start-up).

## What `--parallel` does

`--parallel` reads the project files with several workers. The graph and the selection stay single-threaded, so the
files written are identical in every mode (the hash check covers all modes). Against single-thread, on the `all`
variant: sdk -3%, roslyn -6%, aspnetcore -10% with one worker per processor, and -1%, -3% and -6% with `--parallel 4`.
It does not slow down the smaller solution. Smaller solutions were not measured. The default stays single-threaded.

## Regression guard

The guard runs the generate pipeline in process through the real composition, after two warm-up runs, and compares the
median of five runs with a baseline stored in `fixtures.json` under `performance` (one worker) and `parallelPerformance`
(four workers). Allocation is counted for the whole process with `GC.GetTotalAllocatedBytes(precise: true)`, so
allocation on the project reading workers is counted too. Wall time is the time of the same run.

| Measure | Limit | Why |
|---|---|---|
| Allocated bytes | at most 1.25 times the baseline | Allocation is nearly identical from run to run, so a tight limit catches real growth without false alarms. |
| Median wall time | at most 3 times the baseline | Shared CI runners are noisy, and a single run on a loaded machine varies by up to 40%, so this limit is coarse on purpose. |

Baselines (Debug build, because `dotnet test` runs Debug; each is the median of five guard runs, and each guard run is
itself the median of five runs; sdk and roslyn were re-measured in this release, see [Cost of import following](#cost-of-import-following)):

| Fixture | One worker: bytes, ms | Four workers: bytes, ms |
|---|---:|---:|
| sdk | 15,206,880, 66.5 | 15,275,128, 38.6 |
| roslyn | 33,114,808, 106.8 | 33,222,552, 62.1 |
| aspnetcore | 55,029,176, 222.0 | 54,982,328, 153.4 |

The Domain guard `ProjectGraphClosureAllocationTests` stays thread-local on purpose. It checks that `Closure` on a
synthetic graph of 5,000 projects and 20,000 edges allocates only its result set plus 256 bytes, and `Closure` runs on
one thread, so the count must not include other threads.

Both guards were shown to fail with a deliberate allocation of 64 KB per project read, which is on a worker thread in
the parallel case. All six guard tests failed, then the change was reverted. A missing fixture fails the guard when
`CI` is set and skips it otherwise.

To move a baseline after a deliberate change, run the guard five times, take the median of the medians, copy the numbers
into `fixtures.json`, and say why in the commit.

```text
dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8
```

## Scale

These are synthetic solutions, not the three repositories above. `scripts/make-layered-solution.py` writes a solution of
layers of 1,000 projects; each project references five projects of the next layer, so the graph is acyclic. The
50-filter case gives each filter one layer-0 project with its dependencies and excludes the layer-3 folder, so each
selection has references to excluded projects, which produces SEL002 findings.

Measured for this change: Release builds of `ac9660a` (the library reader for `.slnx`, the commit before the own reader)
and of `74e1729` (the own `.slnx` reader), on the same machine, `generate --format json --no-animation` with one filter,
the filter folder removed before each run, `/usr/bin/time -v` for wall time and peak resident memory. The solutions were
written by `scripts/make-layered-solution.py --projects N --filters 1`. The machine is an AMD Ryzen 7 2700X (8 cores, 16
threads), 30 GiB RAM, Linux 7.0, .NET SDK 10.0.403. Another process ran on the same machine during the runs (load average
4 to 7), so the wall times carry noise.

| Case | Library reader (`ac9660a`): wall, peak RSS | Own reader (`74e1729`): wall, peak RSS |
|---|---:|---:|
| 10,000 projects, 1 filter (3 runs each) | median 13.2 s (13.3, 13.2, 11.6 s), 103 to 104 MB | median 0.89 s (0.89, 0.89, 0.91 s), 85 to 86 MB |
| 50,000 projects, 1 filter (1 run each) | 374.9 s (6 min 15 s), 208 MB | 2.9 s, 166 MB |

The 50,000-project run with the library reader finished within the 900 s limit that the run was given. The JSON report of
each size is byte-identical between the two builds (the sha256 of the 10,000-project report is the same for all six
runs, and the 50,000-project report too).

Earlier measurement with the library reader, before the findings cap and before the own reader, kept because it counts the
SEL002 findings that the cap changes. It was measured on `fb999cc` and on the commit with the cap, the same machine:

| Case | Before the cap: wall, peak RSS, SEL002, report | After the cap: wall, peak RSS, SEL002, report |
|---|---:|---:|
| 10,000 projects, 1 filter (3 runs each) | 11.3 s, 98 MB, 45, 23.9 KB | 11.3 s, 95 MB, 26, 16.7 KB |
| 50,000 projects, 1 filter (1 run each) | 368.4 s, 208 MB, 45, 204.8 KB | 366.6 s, 208 MB, 26, 197.5 KB |
| 50,000 projects, 50 filters (1 run each) | 376.6 s, 221 MB, 2,250, 10.2 MB | 367.5 s, 210 MB, 1,300, 9.9 MB |

Filter files total 6.6 KB (10k), 183 KB (50k, one filter) and 9.1 MB (50 filters). The report is the JSON document.

What the cap changes: 26 SEL002 findings per filter instead of 45 (25 plus one summary). It does not change the time,
which went into reading the solution file: the same for one filter and for 50. The 50-filter case was not measured with the
own reader.

Where the time goes. The review timed the solution file parse in `Microsoft.VisualStudio.SolutionPersistence` 1.0.52
with in-process timers (the review's numbers, not repeated here): 1.8 s at 5,000 projects, 4.5 s at 10,000, 20 s at
20,000, 130 s at 50,000, which is 98% of a 50,000-project run, and quadratic in growth. Project reading (0.46 s at
10,000) and graph building (35 ms) are linear. For `.slnx` the parse is no longer the library's: the own reader takes the
time shown in the table above, and the quadratic parse does not apply. For `.sln`, which is still read by the library,
the review's growth figures stand as measured by the review, and the parse should be reported upstream, since the slowdown
is in the package and not in slnfgen. The real repositories (206 to 608 projects) are not affected by either.

## Open questions

These measurements do not agree, so they are not settled.

- **Reading the aspnetcore solution file.** BenchmarkDotNet reports 9.7 to 12.8 ms, a plain loop over the same file
  takes 58 to 99 ms. Until this is resolved, the solution read is not treated as a hot spot.
- **The load stage in one process.** 135 to 161 ms warm on aspnetcore, while the project reads and the graph build take
  about 26 ms and 2 ms when measured separately. The gap is not explained.
- **BenchmarkDotNet generate timing.** The error bars are 70% to 770% of the mean, so only its allocation figures are used.

## Cost of import following

`followImports` (the default) evaluates the import chain of each project. The evaluator works on the slice: only the statements that can change a `ProjectReference` are evaluated, and a statement that reads only chain-level values is evaluated once per chain (see the design of the change). The edges are the same as when every statement is evaluated, and wildcards in `Include` are expanded against the disk once per run.

Before and after, in process, one `generate` run, the median of five guard runs (each the median of five runs after two warm-ups), Debug build as `dotnet test` runs it:

| Repo | Baseline before this release (slice, 65a2adc): one worker, four workers | After (this release): one worker, four workers | Change, one worker |
|---|---:|---:|---:|
| sdk | 10.24 MB, 29.7 ms; 10.25 MB, 24.2 ms | 15.21 MB, 66.5 ms; 15.28 MB, 38.6 ms | +49% allocation; wall time 2.2 times |
| roslyn | 23.80 MB, 96.6 ms; 23.80 MB, 74.4 ms | 33.11 MB, 106.8 ms; 33.22 MB, 62.1 ms | +39% allocation; wall time 1.1 times |
| aspnetcore | 55.03 MB, 222.0 ms; 54.98 MB, 153.4 ms | not re-baselined: 62.7 MB in the same runs (1.14 times the baseline, guard limit 1.25 times) | |

The sdk and roslyn baselines were re-measured once, with the new medians of five guard runs, and the guard limits did not change. The guard still limits allocation to 1.25 times the new baseline and wall time to 3 times it. The aspnetcore baseline was not changed.

Why the allocation grew: the import-following slice parses about 100 imported files once per run in sdk and about 60 in roslyn (the Directory.Build files and the Sdk targets above the projects). This release adds two costs to that: the wildcard expansion, which walks the folders under each wildcard once per run, and the named item lists that an `Exclude` reads, which are now parsed for every item group of the imported files. The split between the two was not measured separately, so the reasons above are not proven per part.

End to end, Release, `scripts/time-cli.py` with `PERF_RUNS=5`, variant `all`, fresh process per run, compared with 0.1.x (main) built the same way, measured before the wildcard change:

| Repo | main, single | slice, single | change | main, `--parallel` | slice, `--parallel` | change |
|---|---:|---:|---:|---:|---:|---:|
| sdk | 312 ms | 404 ms | +92 ms | 307 ms | 368 ms | +61 ms |
| roslyn | 345 ms | 458 ms | +113 ms | 321 ms | 407 ms | +86 ms |
| aspnetcore | 396 ms | 609 ms | +213 ms | 349 ms | 447 ms | +98 ms |

The end-to-end figures were not re-measured after the wildcard change, so they are older than the baselines above. A fresh process also compiles the evaluator's code, which is the likely remainder of the end-to-end cost. Set `"followImports": false` to get the 0.1.x cost and graph.

## Cost of the evaluation dimensions

This section covers the evaluation of the target framework, configuration, platform and operating system dimensions, the wildcard
imports, the named item lists, the SDK option and the JSON evidence. Two numbers are checked, and one is not.

### In process, Debug guard (measured 2026-12-03)

Measured on the development machine (AMD Ryzen 7 2700X, 8 cores and 16 threads, Linux 7.0, .NET SDK 10.0.403). The build is the
Debug build that `dotnet test` runs, and the runs are the two guard methods, `GenerateRun_StaysWithinTheRecordedBudget` (one worker)
and `GenerateRunWithParallelReading_StaysWithinTheRecordedBudget` (four workers). Each cell is the median of three rounds, and each
round is the median of five guard runs. The machine was not quiet: the runs were not made on an idle machine, so the wall times carry
noise. No quiet-machine control was used for these runs. Before is commit 5fec983, the last commit before the evidence work. Lean is commit 3d046d4 with the JSON evidence off, which
is what a text run does. Evidence on is the same commit with the evidence facts collected, which is what a JSON run does.

| Repo | One worker: before, lean, evidence on (MB, ms) | Four workers: before, lean, evidence on (MB, ms) |
|---|---|---|
| sdk | 16.11 MB, 69.1 ms; 16.24 MB, 69.0 ms; 16.63 MB, 77.9 ms | 16.23 MB, 39.9 ms; 16.30 MB, 39.3 ms; 16.66 MB, 43.0 ms |
| roslyn | 34.38 MB, 161.6 ms; 34.53 MB, 163.9 ms; 35.28 MB, 166.6 ms | 34.49 MB, 84.0 ms; 34.62 MB, 85.0 ms; 35.38 MB, 90.0 ms |
| aspnetcore | 63.55 MB, 401.5 ms; 63.78 MB, 404.1 ms; 68.13 MB, 438.7 ms | 63.99 MB, 180.4 ms; 64.27 MB, 178.0 ms; 68.46 MB, 202.3 ms |

The lean build changes allocation by 0.4% to 0.8% and wall time by -1.5% to +1.4% against the build before the evidence work. Evidence
on adds 2.6% to 7.2% of allocation and 3% to 13% of wall time, which is the cost of a JSON run. The per-round values are not in the
repository; the table gives their medians.

The stored baselines in `fixtures.json` were measured earlier (aspnetcore one worker: 55.03 MB and 222.0 ms). The same guard, on
the day of these runs, measured the tree at 5fec983 (before the evidence work) at 63.55 MB and 401.5 ms, so the wall times of that day are about 1.8
times the stored ones and cannot be compared with them. Allocation can: the lean build is 1.07 times the stored sdk allocation, 1.04
times the roslyn one and 1.16 times the aspnetcore one, and the evidence-on aspnetcore run is 1.24 times it.

**Targets not met.** The allocation target is 1.20 times the stored 0.2.0 baseline. The evidence-on aspnetcore run is 1.24 times it
(68.13 MB against 55.03 MB), so that target is not met; the lean build is 1.16 times it and does meet it. The wall figures above are
compared with commit 5fec983, measured on the same day, not with the stored baseline: the stored 222.0 ms and the 401.5 ms measured
that day for the same tree cannot be compared.

### End to end, framework-dependent build (measured by the maintainer, 2026-12-03)

Framework-dependent `Release` build, `generate` with the four standard filters, fresh process per run, 15 runs on a
quiet machine, compared with 0.2.0 built the same way:

| Repo | Change in median wall time |
|---|---|
| sdk | +5% to +7% |
| roslyn | +5% to +7% |
| aspnetcore, one worker | +12% (602 ms to 674 ms) |
| aspnetcore, four workers | +4% to +7% |

These are the figures that the maintainer reported for this change. The raw timing log is not in the repository.

### End to end, ReadyToRun release binaries (measured 2026-12-04)

The released linux-x64 binaries of 0.3.0 and 0.2.0 (both published with ReadyToRun) were timed by the statistics collector on the
same day, with the same collector and the same timing configuration: one filter with every project of the solution, fresh
process per run, 2 warm-up runs and 7 recorded runs per mode, median of the recorded runs. This is not the four-filter command
of the table above, so the two tables cannot be compared with each other. The timed repositories are the five of
[benchmarks](benchmarks.md). The change is the median 0.3.0 time against the median 0.2.0 time of the same day:

| Repo | single | parallelAuto | parallel4 |
|---|---|---|---|
| sdk | +10.3% (198.0 ms to 218.5 ms) | +9.3% | +5.2% |
| roslyn | +9.5% (244.8 ms to 268.0 ms) | +10.3% | +6.3% |
| aspnetcore | +25.7% (332.0 ms to 417.4 ms) | +19.4% | +11.2% |
| iot | +5.5% (224.5 ms to 236.9 ms) | +6.9% | +5.6% |
| garnet | -0.4% (155.5 ms to 154.9 ms) | +4.5% | +0.9% |

Against the 0.2.0 medians of 2026-12-03 (the stored baseline) the single-mode changes are +10.1% (sdk), +9.3% (roslyn), +24.7%
(aspnetcore), +6.1% (iot) and -0.3% (garnet). The 0.2.0 medians measured on 2026-12-04 differ from the 2026-12-03 ones by -3.1% to
+4.2% across the fifteen medians, which is the size of the day-to-day noise on this machine. The run is recorded, not asserted:
there is no target for this figure. Each timed process started with a 1-minute load average below 1.0 (0.54 for 0.2.0, 0.52 for
0.3.0) and ended with 0.74 and 0.96 (16 threads, Ryzen 7 2700X). The start-up figures in
[releasing](releasing.md) were not measured again for this change.

## Known limits

- One machine and three fixtures. The ratios may differ on other machines more than the absolute numbers.
- The guard measures Debug builds, so its absolute numbers are not the Release numbers on this page.
- The scale numbers come from synthetic solutions on one machine, and the review's numbers could not be reproduced exactly.
- Start-up is dominated by the runtime.

See [the commands](commands.md#parallel) for `--parallel` and [the architecture](architecture.md) for the stages.
