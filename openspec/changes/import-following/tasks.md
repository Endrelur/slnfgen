# Tasks: follow ProjectReferences that come from imports

Rules for every task: write the failing test first. Targeted check passes. `dotnet build src/SlnfGen.slnx -warnaserror` exits 0 with 0 warnings. Commit per task, author Endrelur. One writer per branch, `feat/import-following`. Read first: AGENTS.md, the research notes in the proposal, and the files named in `research-code.8hJj/NOTES.md`.

## T1: discovery, cache, GEN005 and the switch
- `IProjectReferenceReaderFactory`, the import discoverer, `ImportedFileCache`, bounded reads, cycle and limit handling, GEN005 and GEN006 for read problems, `followImports` in the config, the schema (regenerate and keep the freshness test green) and the docs.
- Check: unit tests for scenarios 1 to 6, 23, 24, 31 (discovery part); byte-identity test (32).
- Done: with the default still `false` in this task, output is byte-identical to 0.1.1 except GEN005. Doc tests green. The silent garnet case now prints GEN005 (real run on the pinned garnet clone, output kept).

## T2: the evaluator
- `PropertyEnvironment`, `ConditionEvaluator` (tri-state), `FunctionExpander`, framework table, item processing with `Include`, `Remove` and metadata, edges through the existing resolve path, GEN006 and GEN007, `<Target>` exclusion. Default `followImports` becomes `true`.
- Check: unit tests for scenarios 7 to 17, 21, 22 and 31. The regression guard.
- Done: garnet closure complete on a real run. Performance numbers measured and recorded.

## T3: wildcards, oracle, integration tests, docs
- `WildcardExpander` (scenarios 18 to 20). `scripts/msbuild_closure.py` (26) with a script test using a tiny sample. Pins for garnet and iot in `fixtures.json` and `scripts/fetch-fixtures.sh`; the integration tests (27, 28); re-measure `fixtures.json` baselines; docs: `docs/troubleshooting.md` (new ids), `docs/configuration.md` (`followImports`, `properties` guidance), `docs/architecture.md`, `docs/performance.md`, `README.md`, `skills/slnfgen/SKILL.md`, `CHANGELOG.md` (25).
- Check: the integration command in `docs/dev-commands.md`, all unit and script tests, format, CPM, actionlint.
- Done: the measured accuracy numbers in scenarios 27 and 28, printed. Spec revised with the measured aspnetcore number for scenario 28.

Status of T3 (revision 3): wildcards, pins, the synthetic iot solution, the accuracy samples, the accuracy tests, the one-time re-baseline of sdk and roslyn and the docs are done. The measured numbers are in scenarios 27 and 28 of the spec.

## Review
- Spec auditor, test skeptic and security adversary on the final SHA. At most two fix rounds. Then a draft PR, CI green, your merge, and the release as 0.2.0.
