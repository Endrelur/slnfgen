# Commands

`slnfgen` has five commands: `generate`, `doctor`, `init`, `schema` and `update`.

```text
slnfgen [OPTIONS] <COMMAND>
```

- `slnfgen --help` lists the commands. `slnfgen <command> --help` lists the options of one command.
- `slnfgen --version` prints the version. At the top level, `-v` means `--version`. On a command, `-v` means `--verbose`.

The examples use the sample from the [README](../README.md). Paths in the output are shortened to `/path/to/sample`, so table widths differ from a real run.

## Common options

`generate`, `doctor`, `init` and `update` share these options. Each command section below lists them again, so a reader does not need to jump.

| Option | Meaning |
|---|---|
| `-h`, `--help` | Shows the help of the command. |
| `--format text\|json` | `text` for people (the default). `json` prints one JSON document and nothing else. |
| `--no-animation` | Prints plain lines, without spinners or progress bars. |
| `-v`, `--verbose` | More detail: timings, informational findings and progress lines. |
| `-q`, `--quiet` | Only warnings, errors and the line that decides the exit code. |

`--verbose` and `--quiet` together are a usage error (exit code 2). `schema` takes no options.

## generate

Writes the `.slnf` files that the config describes, and reports what changed.

```text
slnfgen generate [config] [OPTIONS]
```

`config` defaults to `slnfgen.json` in the current folder.

| Option | Meaning |
|---|---|
| `-h`, `--help` | Shows the help of the command. |
| `--format text\|json` | `text` for people (the default). `json` prints one JSON document. |
| `--no-animation` | Prints plain lines, without spinners or progress bars. |
| `-v`, `--verbose` | More detail: timings, informational findings and progress lines. |
| `-q`, `--quiet` | Only warnings, errors and the line that decides the exit code. |
| `--dry-run` | Shows what would be written. Writes no file. |
| `--diff` | Shows the projects each filter adds and removes, compared with the file on disk. Files are still written unless `--dry-run` is set. |
| `--check` | Implies `--diff` and never writes a file. Exits with 1 when a filter differs from disk or is missing. |
| `--parallel [N]` | Reads project files with N workers. See [parallel](#parallel). |

### Example

After `init` (see [init](#init)), this writes the filter:

```text
$ slnfgen generate
┌─────────┬──────────┬──────────────┬──────────────────────────────┐
│ Filter  │ Projects │ Status       │ Output                       │
├─────────┼──────────┼──────────────┼──────────────────────────────┤
│ default │ 2        │ New, written │ /path/to/sample/default.slnf │
└─────────┴──────────┴──────────────┴──────────────────────────────┘
[exit 0]
```

Run it again and the status is `Unchanged`. The file is not touched:

```text
$ slnfgen generate
┌─────────┬──────────┬───────────┬──────────────────────────────┐
│ Filter  │ Projects │ Status    │ Output                       │
├─────────┼──────────┼───────────┼──────────────────────────────┤
│ default │ 2        │ Unchanged │ /path/to/sample/default.slnf │
└─────────┴──────────┴───────────┴──────────────────────────────┘
[exit 0]
```

### Check mode in CI

`--check` writes nothing. It exits with 1 when a file on disk is missing or differs from the config. Put it in a CI step to stop a pull request that changes the solution but leaves its filters stale.

```text
$ slnfgen generate --check
┌─────────┬──────────┬──────────────────┬──────────────────────────────┐
│ Filter  │ Projects │ Status           │ Output                       │
├─────────┼──────────┼──────────────────┼──────────────────────────────┤
│ default │ 2        │ New, would write │ /path/to/sample/default.slnf │
└─────────┴──────────┴──────────────────┴──────────────────────────────┘
default: new file
  + src/App/App.csproj
  + src/Core/Core.csproj
Drift: 1 filter differs from disk or missing. Run generate without --check to update them.
[exit 1]
```

Exit code 4 wins over exit code 1. A run with an error finding is not a complete run, so it exits 4 even when filters drift; the `Drift:` line is still printed. See [exit codes](#exit-codes).

### Diff

`--diff` adds a block for each filter that changed. Lines start with `+` for a project added and `-` for a project removed.

```text
default: new file
  + src/App/App.csproj
  + src/Core/Core.csproj
```

The word after the filter name is `unchanged`, `changed` or `new file`.

### Status values in the table

| Status | Meaning |
|---|---|
| `New, written` | The file did not exist and was written. |
| `Changed, written` | The file existed with other content and was written. |
| `Unchanged` | The file on disk already has this content. |
| `New, would write` | With `--dry-run` or `--check`: the file would be created. |
| `Changed, would write` | With `--dry-run` or `--check`: the file would be replaced. |

### JSON output

`--format json` prints one document. This is the real output for the sample:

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
- `hasDrift` is true when a filter differed from disk before this run, even when the run then wrote the file.
- `written` is `written`, `unchanged`, or `null` when nothing was written (for example with `--check`).
- `findings` is a list of `{ "id", "severity", "message", "hint" }`, and it can also have `details` and `evidence`. `severity` is `info`, `warning` or `error`. The `details` array is written for a summary finding (see below), and the key is left out for the other findings. `evidence` is described in [Evidence in JSON findings](#evidence-in-json-findings).

### Evidence in JSON findings

Besides `id`, `severity`, `message` and `hint`, a finding can have two more keys in the JSON output. Text output shows neither.

- `details` is a list of strings. It is present on a summary finding: a GEN006 per file with more than one construct, a GEN007 with more than one name, and a GEN009 that names properties. The key is left out for the other findings.
- `evidence` is a list of the facts behind the finding. It is present, possibly as `[]`, for GEN002, GEN003, GEN006, GEN007, GEN008,
  GEN009 and GEN010, and it is left out for the other ids.

Each element of `evidence` has these fields. A field that does not apply is `null` or an empty list.

| Field | Type | Meaning |
|---|---|---|
| `kind` | string | The kind of construct: `undecidedCondition`, `unsupportedFunction`, `unsupportedConstruct`, `undefinedProperty`, `unreadImport`, `importLimit`, `wildcardLimit`, `dimensionLimit`, `operatingSystemEdge`, `solutionEntry`, `sdkNotRead` or `unreadableProject`. |
| `file` | string | The file that holds the construct. A path inside the solution folder is relative to it. A file outside it is shown with `..` segments, and its evidence gives no size, kind or reason. |
| `line` | integer | The line of the construct, or `0` when it is not known. |
| `properties` | array of strings | The property names that the construct reads, sorted; at most 50 (then `truncated` is `true`). |
| `function` | string or `null` | The function that is not supported. It is set only for `unsupportedFunction`. |
| `dimension` | object or `null` | `{ "name", "values" }`. It is set only for `operatingSystemEdge`, where `name` is `operatingSystem` and `values` are the operating systems that add the edge, sorted. In this version `operatingSystem` is the only dimension name. |
| `sites` | array of `{ "file", "line" }` | The places that read a property. At most 50, sorted by file and then line. |
| `siteCount` | integer | The exact number of sites, so that a cut list can be told from a complete one. |
| `projects` | array of strings | The projects whose evaluation reached the construct. At most 20: the 20 that sort first in ordinal order. |
| `projectCount` | integer | The exact number of projects that reached the construct. |
| `edges` | array of `{ "from", "to" }` | The edges that the construct keeps or adds. At most 50, sorted by `from` and then `to`. |
| `edgeCount` | integer | The exact number of edges. |
| `truncated` | boolean | `true` when one of this element's lists (`properties`, `sites`, `projects` or `edges`) was cut at its cap. It says nothing about the finding. |

The elements of one finding are sorted by file, then line, then kind, and there are at most 200 of them. When a finding has more,
its `evidence` array ends with one marker object, `{ "kind": "truncated", "omitted": N }`, where `N` is the exact number of
elements that are not shown. The marker is not a fact: it has no `file`, and a consumer reads it by its `kind` and skips it.

The sites of a property
(GEN007) are the places that read it, and each property is one element. The evidence is collected only for `--format json`, so a text
run does not pay for it.

**Stability.** From 0.3.0, an existing evidence field keeps its name and its meaning. New kinds, dimension names and fields may be
added in a later release. A consumer must ignore a kind, a dimension name or a field that it does not know, and must skip an element
without a `file`, such as the truncation marker.

This is the real output for one GEN010 finding, from a small example solution in which one project references another only under
Windows:

```json
{
  "id": "GEN010",
  "severity": "info",
  "message": "Reference 'Win/Win.csproj' in 'App/App.csproj' is kept: it exists only under windows, and the other operating systems do not add it.",
  "hint": "Set 'operatingSystems' in the configuration to evaluate only the operating system that the build runs on.",
  "evidence": [
    {
      "kind": "operatingSystemEdge",
      "file": "App/App.csproj",
      "line": 0,
      "properties": [],
      "function": null,
      "dimension": {
        "name": "operatingSystem",
        "values": [
          "windows"
        ]
      },
      "sites": [],
      "siteCount": 0,
      "projects": [
        "App/App.csproj"
      ],
      "projectCount": 1,
      "edges": [
        {
          "from": "App/App.csproj",
          "to": "Win/Win.csproj"
        }
      ],
      "edgeCount": 1,
      "truncated": false
    }
  ]
}
```

## doctor

Checks the config, the solutions, the project graph and the filters. It writes no file.

```text
slnfgen doctor [config] [OPTIONS]
```

`config` defaults to `slnfgen.json` in the current folder.

| Option | Meaning |
|---|---|
| `-h`, `--help` | Shows the help of the command. |
| `--format text\|json` | `text` for people (the default). `json` prints one JSON document. |
| `--no-animation` | Prints plain lines, without spinners or progress bars. |
| `-v`, `--verbose` | More detail: timings, informational findings and progress lines. |
| `-q`, `--quiet` | Only warnings and errors. A clean run prints nothing and exits with 0. |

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

A warning does not change the exit code. An error does (exit 3). The finding ids are listed in [troubleshooting](troubleshooting.md).

### JSON output

The start of the real output for the sample. Two findings are shown, then the rest is cut:

```json
{
  "findings": [
    {
      "id": "DOC001",
      "severity": "info",
      "message": "Running on .NET 10.0.14.",
      "hint": null
    },
    {
      "id": "DOC001",
      "severity": "info",
      "message": "The dotnet SDK is installed.",
      "hint": null
    },
    ...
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
| `name` | The file name to create. Default: `slnfgen.json`. |
| `-h`, `--help` | Shows the help of the command. |
| `--format text\|json` | `text` for people (the default). `json` prints `configPath` and `solutionPath`. |
| `--no-animation` | Prints plain lines, without spinners or progress bars. |
| `-v`, `--verbose` | More detail: timings, informational findings and progress lines. |
| `-q`, `--quiet` | Prints nothing on success. Errors are still shown. |
| `-s`, `--solution <SOLUTION>` | The `.sln` or `.slnx` file that the config points at. Needed when the folder holds more than one. |
| `-o`, `--output <DIRECTORY>` | The folder to create the file in. Default: the current folder. |

Without `--solution`, `init` looks for `.sln` and `.slnx` files in the current folder. It uses the only one it finds. With no solution, or with several, it stops with an error.

`init` never overwrites a file. When the file exists, it stops with exit code 2. Choose another name.

The starter config has one filter, `default`. It has no `include` or `exclude` rules, so it lists every project of the solution. Add an `exclude` rule to leave projects out:

```json
{
  "$schema": "https://raw.githubusercontent.com/Endrelur/slnfgen/main/schema/slnfgen.schema.json",
  "solution": "Sample.slnx",
  "properties": {},
  "filters": [
    {
      "name": "default",
      "include": [],
      "exclude": []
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
[exit 0]
```

## schema

Prints the JSON Schema of the config format to standard output. Its only option is `-h`, `--help`.

```text
$ slnfgen schema > slnfgen.schema.json
```

The output starts like this:

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "type": "object",
  "properties": {
    "$schema": {
      "type": [
```

Passing `--format` is a usage error:

```text
$ slnfgen schema --format json
Error: Unknown option 'format'.

       schema --format json
              ^^^^^^^^ Unknown option

[exit 2]
```

## update

```text
slnfgen update [OPTIONS]
slnfgen update --check [OPTIONS]
slnfgen update --version <VERSION> [OPTIONS]
```

Installs the latest stable release of `slnfgen` in place, or the version that `--version` names. It reads only the release files, never the GitHub API: `SHA256SUMS` and the archive for this platform, both over HTTPS. It checks the archive's SHA-256 digest against `SHA256SUMS`, extracts the executable, and then replaces the running file. A missing entry or a digest mismatch stops the run before anything is replaced.

| Option | Meaning |
|---|---|
| `--check` | Only report. Exits with 1 when a different release exists. Changes nothing. |
| `--version <VERSION>` | Install this version, such as `0.2.0` or `0.3.0-rc.1`. An older version is installed only when it is named this way, and a pre-release is installed only this way. With `--check`, the check compares with this version. |
| `-v`, `-q`, `--format`, `--no-animation` | The shared options, as for the other commands. |
| `-h`, `--help` | Shows the help of the command. |

### Example

```text
$ slnfgen update --check
slnfgen 0.1.0 -> 0.2.0 available. Run 'slnfgen update' to install it.
[exit 1]

$ slnfgen update
Updated slnfgen 0.1.0 -> 0.2.0 (/home/you/.local/bin/slnfgen).

$ slnfgen update
slnfgen 0.2.0 is up to date.
```

### Limits

- Only the single-file release binary can update itself. A copy started with `dotnet slnfgen.dll`, or a build from a build folder, exits with 6 and says how it was started.
- The folder of the executable must accept new files. A user folder such as `~/.local/bin` needs no `sudo`.
- The release base is `https://github.com/Endrelur/slnfgen/releases`. `SLNFGEN_RELEASE_BASE_URL` can replace it. It must start with `https://`, except `http://127.0.0.1` and `http://localhost`, which are for tests. It may not contain a user name, a query or a fragment (`@`, `?`, `#`). A bad value exits with 2 and names the variable.
- The new program runs once with `--version` before it replaces the installed file. It gets no input, may print at most 4 KiB, and has 10 seconds. Its output must be exactly the version of the release. A program that fails this check is refused, and the installed file is unchanged.
- Each download has one total time limit, from the request to its last byte: 60 seconds for `SHA256SUMS` and 300 seconds for the archive. A download that is slower than its limit stops, and nothing is replaced.
- `HTTPS_PROXY` and `HTTP_PROXY` are honoured, as for any .NET HTTP client.
- On Windows the running file is renamed to `slnfgen.exe.old` before the new file is moved in. The next update removes the old file.
- The install scripts ([install.md](install.md)) put a copy in place that `update` can replace. A build from source cannot be updated this way.

### Update failures

Each of these exits with 6. The installed file is unchanged.

| Message starts with | Cause | What to do |
|---|---|---|
| `slnfgen cannot find its own executable` | The process path is not known. | Start slnfgen from its installed path. |
| `This copy was started with 'dotnet` | The copy runs through the dotnet host. | Update it the way it was installed, or install the release binary. |
| `This copy is named` | The file is not named `slnfgen` or `slnfgen.exe`. | Install the release binary under its name. |
| `This copy runs from` | The copy is a build output, not the single-file release. | Install the release binary. |
| `The folder '...' does not accept new files` | The folder is not writable for this user. | Install into a folder you own with the install script. No `sudo` is needed. |
| `There is no slnfgen release build for` | There is no archive for this OS and architecture. | Use a supported platform: linux-x64, win-x64 or osx-arm64. |
| `The latest release lists no archive for`, `Release ... lists no archive for`, `Release ... has no archive named`, `Release ... was not found`, `No stable release was found` | The release, or its archive for this platform, does not exist. | Check the version with `--check`, or wait for a release. |
| `The download of ... does not match its SHA-256 digest` | The download is damaged or was changed. Nothing was replaced. | Run the command again. If it repeats, report it. Do not install that file by hand. |
| `The release server answered with HTTP` | The server returned an error status. | Run again later. |
| `... could not be reached: ...` | The network, the proxy, or the release host failed. | Check the network and the proxy settings. |
| `The release server sent too many redirects`, `A redirect to an address that is not allowed was refused` | The server redirected somewhere slnfgen does not accept. | Check `SLNFGEN_RELEASE_BASE_URL` and the proxy. |
| `The archive ...`, `The executable in the archive ...` | The archive is not valid, holds a link or an unsafe path, or is larger than the limit. | Run again. If it repeats, report it. |
| `The downloaded program does not run on this machine:` | The new program did not start (for example, it needs a newer glibc, or it is for another processor), exited with an error, printed another version, or went past its output or time limit. | Install the release again with the install script. If it repeats, report the release. The installed file is unchanged. |
| `The release download timed out after N seconds` | The download did not finish within its time limit: 60 seconds for `SHA256SUMS`, 300 seconds for the archive. | Run again, on a faster connection if you have one. Nothing was changed. |
| `... from the release server is larger than` | The download is larger than the limit. | Run again. If it repeats, report it. |
| `Executable '...' could not be accessed`, `The new executable could not be moved in` | The installed file could not be replaced. The original is kept. | Check the file is not locked by another process, then run again. |

## Exit codes

| Code | Meaning |
|---|---|
| 0 | Success. |
| 1 | `generate --check` found a filter that differs from disk or is missing. `update --check` found a different release. |
| 2 | Config error: the file is missing or invalid, or an option has a bad value. |
| 3 | `doctor` found at least one error. |
| 4 | Input error: a solution cannot be read or found, a project file cannot be read, or a `generate` run has an error finding. |
| 5 | Output error: a `.slnf` file or its folder cannot be written, or the `.slnf` path is a folder, a device or a named pipe. |
| 6 | Update failed: the release feed is unreachable or has no asset for this platform, the download does not match its checksum, the executable is not a self-contained install, its folder is not writable, or the replacement failed. The installed file is unchanged. |
| 70 | Unexpected internal error. Run with `-v` for the details. |
| 130 | The run was cancelled with Ctrl+C. |

Warnings never change the exit code.

### Usage errors

An unknown option, a bad value, or `--verbose` with `--quiet` is a usage error. It exits with 2:

```text
$ slnfgen generate --parallel -1
Error: --parallel cannot be negative. Use 0 or no number for the processor count.
[exit 2]
```

Usage errors are printed as text even when `--format json` is given, because the parser rejects them before the command runs.

## Errors in JSON

When a command fails with `--format json`, stdout holds one error document. `doctor` is the exception: a configuration that it cannot load is the error finding `DOC010` in its findings document (`hasErrors: true`), and it exits 3. This is the real output for a config path that does not exist:

```json
{
  "error": {
    "code": "confignotfound",
    "message": "Config file \u0027/path/to/sample/nope.json\u0027 does not exist. Create it with \u0027slnfgen init\u0027, or pass the path of an existing configuration file.",
    "path": "/path/to/sample/nope.json"
  }
}
```

The codes are the error categories in lower case: `confignotfound`, `configinvalid`, `solutionnotfound`, `solutionunreadable`, `projectunreadable`, `filternotfound`, `filterunreadable`, `outputwritefailed`, `invalidargument`, `unexpected`.

## Parallel

`--parallel [N]` reads the project files with several workers.

- `--parallel` with no number, or `--parallel 0`, uses one worker per processor.
- `--parallel N` with N of 1 or more uses N workers.
- Without the flag, everything runs on one thread.
- A negative number, or a value that is not a whole number, is a usage error (exit 2).
- Only reading the project files is parallel. The graph and the selection are single-threaded, so the files written are the same either way. In a check run on the sample, a bare `--parallel` run and a `--parallel 0` run both reported `Unchanged` for files that a run without the flag had written.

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

Otherwise the output is plain lines with the same information. Plain output is not wrapped, so a long path stays on one line.

## Known limits

- The Ctrl+C exit code (130) and the internal error code (70) were not triggered by hand. Both are covered by unit tests.
- The spinner and the progress bars were not seen in an interactive terminal during the check. The rules above come from the code.
- The examples call the built tool. There is no published package yet. See the [README](../README.md#roadmap).
