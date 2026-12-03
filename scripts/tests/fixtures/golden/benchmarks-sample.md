# Benchmarks (test document)

Text outside the markers stays exactly as it is.

<!-- statistics:begin timing-chart -->
![Median time of generate in milliseconds, single and parallelAuto: sample-alpha 812.4 and 641.5; sample-beta 1527.9 and 1210.5.](img/timing.svg)
<!-- statistics:end timing-chart -->

Between the blocks, also unchanged.

<!-- statistics:begin timing-table -->
Source: `repositories[].timing.<mode>` in `docs/data/statistics.json`: `medianMs` is the charted median, with `minMs`, `maxMs` and `runs`. `<mode>` is `single`, `parallelAuto` or `parallel4`. Times are in milliseconds.

| Repository | Projects | Mode | Median (ms) | Min (ms) | Max (ms) | Runs |
|---|---|---|---:|---:|---:|---:|
| sample-alpha | 42 | single | 812.4 | 790.1 | 851.7 | 7 |
| sample-alpha | 42 | parallelAuto | 641.5 | 628.3 | 660.4 | 7 |
| sample-alpha | 42 | parallel4 | 655.2 | 648.9 | 670.4 | 7 |
| sample-beta | 118 | single | 1527.9 | 1498.7 | 1541.0 | 7 |
| sample-beta | 118 | parallelAuto | 1210.5 | 1198.3 | 1231.0 | 7 |
| sample-beta | 118 | parallel4 | 1259.6 | 1248.8 | 1271.9 | 7 |
<!-- statistics:end timing-table -->

<!-- statistics:begin accuracy-chart -->
![Share of ground-truth projects found by generate: sample-alpha 84.2% (16 of 19, MSBuild-evaluated); sample-beta 96.7% (29 of 30, static upper bound).](img/accuracy.svg)
<!-- statistics:end accuracy-chart -->

<!-- statistics:begin accuracy-table -->
Source: `repositories[].accuracy` in `docs/data/statistics.json`: `groundTruthProjects`, `missedProjects` (found is the ground truth minus the misses), `sampledProjects`, `projectsWithMiss`, `controlProjectsWithMiss` and `method`. The method is MSBuild-evaluated, or a static upper bound, which is estimated from the project files and not evaluated by MSBuild.

| Repository | Method | Sampled projects | Ground-truth projects | Found | Missed | Share found | Sampled projects with a miss | Control projects with a miss |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| sample-alpha | MSBuild-evaluated | 6 | 19 | 16 | 3 | 84.2% | 2 | 0 |
| sample-beta | static upper bound | 5 | 30 | 29 | 1 | 96.7% | 1 | 0 |
<!-- statistics:end accuracy-table -->

Last line outside the markers.
