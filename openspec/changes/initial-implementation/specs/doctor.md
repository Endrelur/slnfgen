# Spec: doctor

`slnfgen doctor [config]` runs read-only checks and prints each as OK, warning, or error with a one-line fix hint. It never writes files. Exit code 3 when any error is found, otherwise 0 (warnings do not fail). A missing or invalid config is reported as a finding (DOC010), so `doctor` exits 3 for it, where `generate` exits 2.

## Checks

Environment:

- .NET runtime version and `dotnet` SDK presence (warning if missing, since the tool itself does not need the SDK).
- Whether output is a terminal and whether animations are enabled.

Config:

- Config file found, parses, matches the schema.
- Filter names unique, output file names valid.

Solution:

- Each referenced solution exists and loads (`.sln` or `.slnx`).
- Every project listed in the solution exists on disk.
- Project files that fail to parse.

Graph:

- References that point outside the solution.
- References with unresolved properties or globs.
- Reference cycles.
- Duplicate project names.

Filters:

- Include or exclude patterns that match nothing.
- Exclusions that remove a project an included project references (the slnf may not build).
- Output directory writable.
- Existing `.slnf` files whose project list is stale compared to the solution (projects that no longer exist).

## Scenarios

- GIVEN a healthy config and solution THEN every check is OK and the exit code is 0.
- GIVEN an include pattern that matches nothing THEN doctor reports an error naming the filter and pattern.
- GIVEN an exclusion that breaks a reference THEN doctor reports a warning naming both projects.
- GIVEN a missing solution file THEN doctor reports one error and skips the checks that depend on it, instead of repeating the error.
- GIVEN `--format json` THEN the report is a JSON object `{ "findings": [ { id, severity, message, hint } ], "hasErrors": bool }`. Severity is one of `info`, `ok`, `warning`, `error`.
