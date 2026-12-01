# Spec: benchmark and accuracy statistics

## Data file

`docs/data/statistics.json`:

- `schemaVersion` (integer, 1), `collectedOn` (a date, `YYYY-MM-DD`; it is data, not a timestamp in a generated file), `generatedBy` (script name), `tool` (`version`, `commit`, `buildConfiguration`, `runtime`), `machine` (`cpu`, `cores`, `threads`, `memoryGiB`, `os`, `dotnetSdk`).
- `provenance`: `collector` (script and its git commit), `warmUpRuns`, `recordedRuns`, `howToRepeat` (the one command line that repeats the whole collection).
- `repositories`: a list. Each entry has `name`, `url`, `commit` (full SHA, equal to the pin in `fixtures.json`), `solution`, `projectCount`, `timing` and `accuracy`.
- `timing` has one object per mode (`single`, `parallelAuto`, `parallel4`). Each has `medianMs`, `minMs`, `maxMs`, `runs` and `runsMs` (every recorded run in milliseconds, so a reader can recompute the median) and `command` (the exact command line that was timed, with the config path relative to the repository). Runs are fresh processes after two warm-up runs.
- `accuracy` has `samples` (the list of sampled project paths, each marked `affected` or `control`, so the sample is visible and repeatable), `method` (`msbuild-evaluated` or `static-upper-bound`), `sampledProjects`, `projectsWithMiss`, `groundTruthProjects` (sum over the sample), `missedProjects` and `controlProjectsWithMiss`. The upper-bound method is labelled as such in every table and chart.

Scenarios:

1. A data file with a missing required field, a negative time, `minMs` greater than `medianMs`, a commit that is not 40 hexadecimal characters, or an unknown `schemaVersion` is refused by the renderer with the JSON path of the problem and exit code 2.
2. A commit in the data file that differs from the pin in `fixtures.json` is refused.
3. `accuracy.missedProjects` greater than `accuracy.groundTruthProjects` is refused.

## Renderer

`scripts/render-statistics.py [--check]`:

4. It writes `docs/img/timing.svg` (grouped bars: median time per repository for `single` and `parallelAuto`) and `docs/img/accuracy.svg` (per repository, the share of ground-truth projects in the sample that slnfgen found).
5. Each SVG is well-formed XML, starts with a `<title>` and a `<desc>` that state the numbers in words, shows the value on each bar, has a fixed `viewBox`, and is readable on both a light and a dark GitHub theme.
6. It replaces only the text between `<!-- statistics:begin NAME -->` and `<!-- statistics:end NAME -->` in `docs/benchmarks.md` and `README.md`. A marker pair that is missing, duplicated or unbalanced is refused. Text outside the markers is never changed.
7. The tables repeat every charted number, so the data is available as text.
8. Output is deterministic: the same data file gives byte-identical files on Linux, macOS and Windows (LF line endings, fixed number formatting, no timestamp, no locale).
9. `--check` writes nothing, prints the name of each file that differs, and exits 1 if any differs and 0 if none.
10. It needs no package that is not in the Python standard library.

## Collector

`scripts/collect-statistics.py`:

11. It runs the given CLI executable on each pinned repository for each mode with at least 7 recorded runs after 2 warm-ups, and records the median, minimum and maximum.
12. It writes the machine and tool facts it can read (`uname`, CPU model, memory, `dotnet --version`, the executable's `--version`, the git commit of the repository it runs from). It never invents a value, and it refuses to write a field it could not read.
13. For accuracy it takes a sample of projects from a list in `docs/data/accuracy-samples.json` (project path, and whether the project is expected to be affected by an import or is a control), runs `generate` with dependencies, and compares the closure with the ground truth from MSBuild evaluation. If MSBuild evaluation fails for a repository, it records the static upper bound and labels it so, never silently.
14. It writes the data file only when every repository completed. A partial run writes nothing and exits with a non-zero code.

## Documents

15. `docs/benchmarks.md` has: the machine and method, the timing chart and table, the accuracy chart and table with the sample and its method, how to refresh the data, and the limits (one machine, one build, one date, a sample and not every project).
16. The README has the timing chart and a short table between markers, with a link to `docs/benchmarks.md`. Image `alt` text states the main result.
17. `docs/dev-commands.md` and `docs/releasing.md` say how and when to refresh (before a release, on the maintainer's machine). `docs/performance.md` links to `docs/benchmarks.md` and does not repeat the end-to-end table.
18. CI runs `python3 scripts/render-statistics.py --check` and the generator's tests in the lint job, on Linux. The Windows job runs the generator's tests as well, so the byte-identical claim is checked.

## Tests

19. Python tests in `scripts/tests/` (run by `scripts/tests/run.sh`): validation refusals (1 to 3), a golden file for each SVG and for the table blocks from a small fixture data file, marker handling (6), determinism (run twice, compare bytes), `--check` exit codes (9), well-formedness and `<title>`/`<desc>` (5).
20. A repository test (xUnit, Documentation category) checks that every image the README and `docs/benchmarks.md` reference exists, and that every `statistics.json` repository commit equals the `fixtures.json` pin.

## Understand and reproduce

21. `docs/benchmarks.md` has a section "How these numbers were made", in plain language, in this order: what is measured and what is not; the machine; prerequisites (SDK version from `global.json`, Python 3, git, about 3 GiB of disk); how the repositories are fetched at the pinned commits; how the CLI is built (`dotnet publish` with the settings of the release) or downloaded (a released version, with its checksum); how a time is taken (fresh process, 2 warm-ups, at least 7 recorded runs, the median is charted); how accuracy is measured, with one worked example of a miss (the importing file, the project that is missing, how MSBuild reports it); what a number means and does not mean.
22. The same section has a "Repeat it" block with the exact commands, in order, that go from a clean clone to a regenerated data file, and a plain statement of how much the numbers may differ on another machine (a ratio between modes holds; absolute milliseconds do not).
23. `scripts/collect-statistics.py --verify [--repo NAME]` repeats the measurement for one or all repositories and compares each result with the stored value. It prints stored value, new value and difference, and exits 0 when every median is within the stated tolerance (default 25% for time, exact for project counts and accuracy), and 1 otherwise. It never writes the data file.
24. `scripts/collect-statistics.py --help` and the Repeat-it block use the same option names, and a script test fails if the block mentions an option or script that does not exist.
25. The accuracy samples are listed in `docs/data/accuracy-samples.json` with a one-line reason for each project (why it is expected to be affected, or why it is a control), and `docs/benchmarks.md` links to the file.
26. Every table in `docs/benchmarks.md` has a caption line that names the source field in `statistics.json`, so a reader can go from a number to the data and then to the command that produced it.
