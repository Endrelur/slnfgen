# Commands

`slnfgen` has four commands: `generate`, `doctor`, `init` and `schema`.

```text
slnfgen [OPTIONS] <COMMAND>
```

- `slnfgen --help` lists the commands. `slnfgen <command> --help` lists its options.
- `slnfgen --version` prints the version. At the top level, `-v` means `--version`. On a command, `-v` means `--verbose`.

Examples below use the sample from the [README](../README.md). Paths in the output are shortened.

## Options shared by generate, doctor and init

| Option | Meaning |
|---|---|
| `--format text\|json` | `text` for people (the default). `json` prints one JSON document and nothing else. |
| `--no-animation` | Print plain lines, without spinners or progress bars. |
| `-v`, `--verbose` | More detail: timings, informational findings and progress lines. |
| `-q`, `--quiet` | Only warnings, errors and the line that decides the exit code. |
| `-h`, `--help` | Shows the help of the command. |

`--verbose` and `--quiet` together are a usage error (exit code 2). `schema` takes no options.

## generate

Writes the `.slnf` files that the config describes, and reports what changed.

```text
slnfgen generate [config] [OPTIONS]
```

`config` defaults to `slnfgen.json` in the current folder.

| Option | Meaning |
|---|---|
| `--dry-run` | Show what would be written. Write no file. |
| `--diff` | Show the projects each filter adds and removes, compared with the file on disk. Files are still written unless `--dry-run` is set. |
| `--check` | Write no file. Exit with 1 when a filter differs from disk or is missing. Implies `--dry-run` and `--diff`. |
| `--parallel [N]` | Read project files with N workers. See [parallel](#parallel). |

### Example

```text
$ slnfgen init
Created /path/to/sample/slnfgen.json
Solution: /path/to/sample/Sample.slnx
Next: run slnfgen generate to write the filters.

$ slnfgen generate
┌─────────┬──────────┬──────────────┬──────────────────────────────────────────┐
│ Filter  │ Projects │ Status       │ Output                                   │
├─────────┼──────────┼──────────────┼──────────────────────────────────────────┤
│ default │ 2        │ New, written │ /path/to/sample/default.slnf             │
└─────────┴──────────┴──────────────┴──────────────────────────────────────────┘
```

Run it again and the status is `Unchanged`. The file is not touched.

### Check mode in CI

```text
$ slnfgen generate --check
┌─────────┬──────────┬───────────┬──────────────────────────────────────────┐
│ Filter  │ Projects │ Status    │ Output                                   │
├─────────┼──────────┼───────────┼──────────────────────────────────────────┤
│ default │ 2        │ Unchanged │ /path/to/sample/default.slnf             │
└─────────┴──────────┴───────────┴──────────────────────────────────────────┘
default: unchanged
[exit 0]
```

When a project is added to the solution, the same command shows the drift and exits with 1:

```text
$ slnfgen generate --check
...
tests: new file
  + src/Core.Tests/Core.Tests.csproj
Drift: 1 filter differs from disk or missing. Run generate without --check to update them.
[exit 1]
```

Exit code 4 wins over exit code 1. A run that has an error finding is not a complete run, so its drift result is not reported. See [exit codes](#exit-codes).

### Diff

`--diff` adds one block per filter:

```text
tests: new file
  + src/Core.Tests/Core.Tests.csproj
```

Lines start with `+` for a project added and `-` for a project removed. The status word is `unchanged`, `changed` or `new file`.

### Status values in the table

| Status | Meaning |
|---|---|
| `New, written` | The file did not exist and was written. |
| `Changed, written` | The file existed with other content and was written. |
| `Unchanged` | The file on disk already has this content. |
| `New, would write` | With `--dry-run` or `--check`: the file would be created. |
| `Changed, would write` | With `--dry-run` or `--check`: the file would be replaced. |

### JSON output

`--format json` prints one document:

```json
{
  "filters": [
    {
      "name": "default",
      "outputPath": "/path/to/sample/default.slnf",
      "projectCount": 2,
      "change": "unchanged",
      "written": "unchanged",
      "added": [],
      "removed": [],
      "solutionPathChanged": false
    }
  ],
  "findings": [],
  "hasDrift": false
}
```

- `change` is `new`, `changed` or `unchanged`.
- `written` is `written`, `unchanged`, or `null` when nothing was written (for example with `--check`).
- `findings` is a list of `{ "id", "severity", "message", "hint" }`. `severity` is `info`, `warning` or `error`.

## doctor

Checks the config, the solutions, the project graph and the filters. It writes no file.

```text
slnfgen doctor [config] [OPTIONS]
```

Each check prints one line: `OK`, `WARN` or `ERROR`, then the finding id and the message. A hint line follows when there is one.

### Example

```text
$ slnfgen doctor
OK    DOC001 Running on .NET 10.0.14.
OK    DOC001 The dotnet SDK is installed.
OK    DOC001 Output is not a terminal, so animations are off.
OK    DOC010 Config 'slnfgen.json' loads with 1 filter(s).
OK    DOC020 Solution '/path/to/sample/Sample.slnx' loads with 3 project(s).
OK    DOC021 All 3 project(s) of solution '/path/to/sample/Sample.slnx' exist.
OK    DOC030 The dependency graph of '/path/to/sample/Sample.slnx' is complete, acyclic and has unique project names.
OK    DOC040 Every pattern of filter 'default' matches a project.
OK    DOC041 The exclusions of filter 'default' break no reference.
OK    DOC042 Output directory '/path/to/sample' can be written to.
OK    DOC043 Filter file '/path/to/sample/default.slnf' lists only projects of its solution.
Summary: 11 ok, 0 warning(s), 0 error(s).
[exit 0]
```

A warning does not change the exit code. An error does (exit 3). The full list of finding ids is in [troubleshooting](troubleshooting.md).

### JSON output

```json
{
  "findings": [
    {
      "id": "DOC010",
      "severity": "info",
      "message": "Config 'slnfgen.json' loads with 1 filter(s).",
      "hint": null
    }
  ],
  "hasErrors": false
}
```

## init

Creates a starter config file for one solution.

```text
slnfgen init [name] [OPTIONS]
```

| Option | Meaning |
|---|---|
| `name` | File name to create. Default `slnfgen.json`. |
| `-s`, `--solution <SOLUTION>` | The `.sln` or `.slnx` the file points at. Needed when the folder holds more than one. |
| `-o`, `--output <DIRECTORY>` | Folder to create the file in. Default: the current folder. |

Without `--solution`, `init` looks for `.sln` or `.slnx` files in the current folder. It uses the only one it finds. If there are none, or several, it stops with an error.

The starter config has one filter, `default`. It lists every project except names that contain `Tests`:

```json
{
  "$schema": "https://raw.githubusercontent.com/Endrelur/slnfgen/main/schema/slnfgen.schema.json",
  "solution": "Sample.slnx",
  "properties": {},
  "filters": [
    {
      "name": "default",
      "include": [],
      "exclude": [
        {
          "project": "**/*Tests*",
          "withDependencies": false
        }
      ]
    }
  ]
}
```

### Example

```text
$ slnfgen init -s Sample.slnx mine.json
Created /path/to/sample/mine.json
Solution: /path/to/sample/Sample.slnx
Next: run slnfgen generate to write the filters.
```

## schema

Prints the JSON Schema of the config format to standard output. It takes no options.

```text
$ slnfgen schema > slnfgen.schema.json
```

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Success. |
| 1 | `generate --check` found a filter that differs from disk or is missing. |
| 2 | Config error: the file is missing or invalid, or an option has a bad value. |
| 3 | `doctor` found at least one error. |
| 4 | Input error: a solution cannot be read or found, a project file cannot be read, or a generate run has an error finding. |
| 5 | Output error: a `.slnf` file or its folder cannot be written. |
| 70 | Unexpected internal error. Run with `-v` for details. |
| 130 | The run was cancelled with Ctrl+C. |

Warnings never change the exit code.

### Usage errors

Unknown options, a bad `--format` value, `--verbose` with `--quiet`, and a bad `--parallel` value all exit with 2:

```text
$ slnfgen generate --bogus
Error: Unknown option 'bogus'.
[exit 2]

$ slnfgen generate --parallel -1
Error: --parallel cannot be negative. Use 0 or no number for the processor count.
[exit 2]
```

## Errors in JSON

When a command fails with `--format json`, stdout holds one error document:

```json
{
  "error": {
    "code": "confignotfound",
    "message": "Config file '/path/to/cfg/none.json' does not exist. Create it with 'slnfgen init', or pass the path of an existing configuration file.",
    "path": "/path/to/cfg/none.json"
  }
}
```

The codes are the error categories in lower case: `confignotfound`, `configinvalid`, `solutionnotfound`, `solutionunreadable`, `projectunreadable`, `filternotfound`, `filterunreadable`, `outputwritefailed`, `invalidargument`, `unexpected`.

Usage errors (unknown options and so on) are printed as text even when `--format json` is given, because the parser rejects them before the command runs.

## Parallel

- `--parallel` with no number, or `--parallel 0`, uses one worker per processor.
- `--parallel N` with N of 1 or more uses N workers.
- Without the flag, everything runs on one thread.
- A negative number or a value that is not a whole number is a usage error (exit 2).
- Only the reading of project files is parallel. The graph and the selection are single-threaded. The output is the same either way: the run with `--parallel 3` reported `Unchanged` for files written by a run without it.

Put the config path before `--parallel`. Otherwise the parser reads the path as the number:

```text
$ slnfgen generate --parallel slnfgen.json
Error: --parallel expects a whole number, for example --parallel 4
[exit 2]
```

## Animations and plain output

Spinners and progress bars are shown only when all of these hold:

- the output is an interactive terminal,
- `--no-animation`, `--format json` and `--quiet` are not used,
- the `CI` environment variable is not set,
- the `NO_COLOR` environment variable is not set.

Otherwise the output is plain lines with the same information. Plain output is never wrapped, so a long path stays on one line.

## Known limits

- The `--check` example above is from a sample repository. The CI workflow for this repository is not part of this page.
- The Ctrl+C exit code (130) was not run by hand in the verification for this page. It is covered by a unit test.
- The examples show `dotnet` runs of the built tool. A published tool is not available yet. See the [README](../README.md#roadmap).
