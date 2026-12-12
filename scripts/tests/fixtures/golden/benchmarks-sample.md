# Benchmarks (test document)

Text outside the markers stays exactly as it is.

<!-- statistics:begin timing-chart -->
![Median time per timed repository, latest run 0.2.0, previous run 0.1.0.](img/timing.svg)
<!-- statistics:end timing-chart -->

Between the blocks, also unchanged.

<!-- statistics:begin timing-table -->
Source: `runs[].results[].timing` in `docs/data/statistics.json`: `medianMs`, `minMs`, `maxMs` and `runs` for each mode, for every run that holds timing.

| Run | Repository | Projects | Mode | Median (ms) | Min (ms) | Max (ms) | Runs |
| :--- | :--- | ---: | :--- | ---: | ---: | ---: | ---: |
| 0.1.0 | alpha | 40 | single | 900.0 | 860.0 | 940.0 | 7 |
| 0.1.0 | alpha | 40 | parallelAuto | 420.0 | 380.0 | 460.0 | 7 |
| 0.1.0 | alpha | 40 | parallel4 | 380.0 | 340.0 | 420.0 | 7 |
| 0.2.0 | alpha | 40 | single | 812.4 | 782.4 | 842.4 | 7 |
| 0.2.0 | alpha | 40 | parallelAuto | 351.2 | 321.2 | 381.2 | 7 |
| 0.2.0 | alpha | 40 | parallel4 | 330.0 | 300.0 | 360.0 | 7 |
<!-- statistics:end timing-table -->

<!-- statistics:begin accuracy-recall-chart -->
![Recall per repository, latest run 0.2.0, previous run 0.1.0.](img/accuracy-recall.svg)
<!-- statistics:end accuracy-recall-chart -->

<!-- statistics:begin accuracy-unexplained-chart -->
![Unexplained misses per repository, latest run 0.2.0, previous run 0.1.0.](img/accuracy-unexplained.svg)
<!-- statistics:end accuracy-unexplained-chart -->

<!-- statistics:begin accuracy-complete-chart -->
![Share of complete filters per repository, latest run 0.2.0, previous run 0.1.0.](img/accuracy-complete.svg)
<!-- statistics:end accuracy-complete-chart -->

<!-- statistics:begin accuracy-table -->
Source: `runs[-1].results[].accuracy` in `docs/data/statistics.json`: each count is the sum over the valid samples of the latest run; the samples are in `samples`.

| Repository | Sampled | Valid | Ground truth | Found | Missed | Error extra | Platform extra | Scope extra | Recall | Complete share | Explained L1 | Explained L2 | Unexplained |
| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| alpha | 3 | 2 | 9 | 8 | 1 | 0 | 1 | 0 | 88.9% | 50.0% | 1 | 0 | 0 |
| beta | 3 | 3 | 15 | 13 | 2 | 1 | 0 | 1 | 86.7% | 33.3% | 0 | 1 | 1 |
| gamma | 3 | 2 | 15 | 13 | 2 | 0 | 0 | 0 | 86.7% | 0.0% | 1 | 0 | 1 |
<!-- statistics:end accuracy-table -->

<!-- statistics:begin headline-table -->
Source: `runs[-1].results[].accuracy` in `docs/data/statistics.json`, summed over the repositories of the latest run.

| Measure | Value |
| :--- | ---: |
| Repositories | 3 |
| Valid samples | 7 |
| Ground-truth projects | 39 |
| Found | 34 |
| Missed | 5 |
| Recall (pooled) | 87.2% |
| Share of complete filters | 28.6% |
| Unexplained misses | 2 |
| Of which only level 3 would explain | 2 |
<!-- statistics:end headline-table -->

<!-- statistics:begin corpus-table -->
Source: `repositories[]` in `docs/data/statistics.json`, which holds the pins of `fixtures.json`.

| Name | Repository | Commit | Solution | Properties | Purposes | Projects | Note |
| :--- | :--- | :--- | :--- | :--- | :--- | ---: | :--- |
| alpha | example/alpha | 7940da1973 | Alpha.slnx | none | integration, corpus, timing | 40 | INVENTED: a timed repository. |
| beta | example/beta | ea6dbac73e | Beta.sln | RepoRoot=. | corpus | 12 | INVENTED: a corpus repository. |
| gamma | example/gamma | e163945c07 | generated (make-solution.py) | none | corpus | 7 | INVENTED: a generated solution. |
<!-- statistics:end corpus-table -->

Last line outside the markers.
