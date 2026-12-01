# Tasks: benchmark and accuracy statistics

Rules for every task: write the failing test first. Targeted check passes. `bash scripts/tests/run.sh` exits 0. Commit per task. One writer per branch, `feat/benchmark-statistics`.

## T1: schema, renderer, tests
- `docs/data/statistics.json` schema (as in the spec) with a small fixture copy under `scripts/tests/fixtures/`. `scripts/render-statistics.py` with validation, SVG charts, marker replacement, `--check`.
- Check: `bash scripts/tests/run.sh`, `python3 scripts/render-statistics.py --check`.
- Done: scenarios 1 to 10 and test items in 19 pass. Golden files committed. Output identical on a second run.

## T2: collector and real data
- Pin `dotnet/iot` and `microsoft/garnet` in `fixtures.json` and `scripts/fetch-fixtures.sh`. `scripts/collect-statistics.py` and `docs/data/accuracy-samples.json` (from the import scan report). Run it on this machine with the Release build and fill `docs/data/statistics.json`.
- Check: the collector's own tests with a fake CLI; a real run whose log is kept.
- Add `--verify` (scenario 23). Record `runsMs`, `command` and `provenance` (scenarios in Data file).
- Done: scenarios 11 to 14 and 23. The data file has five repositories. No number was typed by hand.

## T3: documents and CI
- `docs/benchmarks.md`, README block, links from `docs/performance.md`, notes in `docs/dev-commands.md` and `docs/releasing.md`, CI step in the lint job and the Windows job, repository test (20).
- Write the "How these numbers were made" and "Repeat it" sections (scenarios 21, 22, 25, 26) and the script test for scenario 24. Run the Repeat-it block yourself from a fresh clone in scratch, and keep the log: it must reach a regenerated data file, and `--verify` must pass.
- Check: `bash scripts/lint-workflows.sh`, unit tests (Documentation category), `python3 scripts/render-statistics.py --check`.
- Done: scenarios 15 to 18 and 21 to 26. A person who has not seen the project can follow the page. The rendered pages looked at in a browser or an SVG viewer, with a screenshot kept as evidence.

## Review
- Spec auditor and test skeptic on the final SHA. At most two fix rounds.
