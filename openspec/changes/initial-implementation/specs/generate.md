# Spec: generate

## Selection

For each filter, in this order:

1. Start set S: projects matched by `include` (each with its dependency closure when `withDependencies` is true). When there is no `include`, S is every project in the solution.
2. Removal set R: projects matched by `exclude` (each with its dependency closure when `withDependencies` is true).
3. Result = S minus R. Exclude always wins.

"Dependency closure" is the transitive set of `ProjectReference` targets. The closure only follows references to projects that are in the solution. References to projects outside the solution are reported as warnings, because an `.slnf` can only list projects that exist in its solution.

## Scenarios

- GIVEN include `A` with `withDependencies: false` THEN the result has only `A`.
- GIVEN include `A` with `withDependencies: true` and A -> B -> C THEN the result has A, B, C.
- GIVEN A -> B and exclude `B` THEN the result has A only, and a warning says A references excluded B.
- GIVEN exclude `B` with `withDependencies: true` and B -> C THEN both B and C are removed.
- GIVEN no include and exclude `**/*.Tests` THEN the result is every project except those.
- GIVEN a reference cycle A -> B -> A THEN generation terminates and the cycle is reported as a warning.
- GIVEN two projects with the same name in different folders THEN they are treated as different projects (identity is the full normalised path).
- GIVEN solution folders in the solution THEN they are never listed as projects.
- GIVEN a reference whose path uses an unresolvable property (for example `$(Foo)`) THEN it is reported as an unresolved reference with file and line, and generation continues.
- GIVEN a project file that fails to parse THEN it is reported, its references are treated as unknown, and generation continues. The exit code is non-zero.

## Findings

- An existing `.slnf` that cannot be read is treated as missing, reported as a warning (GEN004), and overwritten by a normal run.
- An unresolved reference is reported with the project file, the include text and the line number in the project file.
- A reference with a `Condition` is kept as an edge, and reported with a hint that says it was kept and that the condition was not evaluated.
- A reference cycle inside a filter's selection is reported once per filter that contains it (`SEL003`, naming the filter and the projects). Doctor reports each solution cycle once (`DOC030`).
- To keep output bounded: selection findings (`SEL...`) are capped at 25 per id per filter, and graph findings (`GEN...`, `DOC...` pass-through) at 1000 per id and severity per solution. Findings beyond the cap are replaced by one summary finding with the same id and severity that states how many were left out.

## Output

- The `.slnf` is JSON: `{ "solution": { "path": ..., "projects": [...] } }`.
- `solution.path` is relative to the `.slnf` location. Each project path is relative to the solution directory.
- Project paths are sorted ordinally, so output is deterministic. Separator is an escaped backslash, as Visual Studio writes it.
- Files are written atomically (temp file in the same directory, then move) and only when the content differs from what is on disk.
- Missing output directories are created.

## Modes

- `--dry-run`: no file is created or changed. Output says what would be written.
- `--diff`: for each filter, compare the new project list with the existing `.slnf` and show added and removed projects, `new file`, or `unchanged`. A changed `solution.path` is also shown. Combined with `--dry-run` it is a pure preview. Without `--dry-run` files are written and the diff is shown.
- `--check`: implies `--diff` and never writes a file. Exit code 1 when any filter differs from disk or is missing. Exit code 0 when everything is up to date.
- `--parallel [N]`: parse project files with N workers. `--parallel` without a number, or with `0`, uses the processor count. A number of 1 or more is used as given. A negative or non-numeric value is a usage error (exit code 2). Without the flag, everything runs on one thread. Output is identical either way.
- `--format json`: print one JSON document to stdout, with no animation and no colour.

## Exit codes

- 0: success.
- 1: `--check` found drift.
- 2: config error (missing, invalid, schema violation).
- 3: `doctor` found errors.
- 4: input error (solution unreadable, project parse failure).
- 5: output error (cannot write).
- 70: unexpected internal error.
- 130: cancelled by the user (Ctrl+C), following the shell convention.
- Usage errors (unknown option, invalid option value, `-v` with `-q`) exit with 2.
