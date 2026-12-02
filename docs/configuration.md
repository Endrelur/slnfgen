# Configuration

The config file says which projects each solution filter lists.

- The default name is `slnfgen.json`. `generate` and `doctor` read it from the current folder when you give no path.
- `init` creates it.
- Relative paths are relative to the folder of the config file. This includes a `properties` value that is a path (see below).

## Example

```json slnfgen-config
{
  "$schema": "https://raw.githubusercontent.com/Endrelur/slnfgen/main/schema/slnfgen.schema.json",
  "solution": "src/MyApp.slnx",
  "properties": { "RepoRoot": "." },
  "filters": [
    {
      "name": "backend",
      "output": { "directory": "filters", "fileName": "backend.slnf" },
      "include": [
        { "project": "MyApp.Api", "withDependencies": true },
        { "project": "src/Shared/**", "withDependencies": false }
      ],
      "exclude": [
        { "project": "**/*.Tests", "withDependencies": false }
      ]
    }
  ]
}
```

## Top-level fields

| Field | Type | Required | Default | Meaning |
|---|---|---|---|---|
| `$schema` | string | no | none | Lets editors check the file. slnfgen ignores it. |
| `solution` | string | yes, unless every filter has its own `solution` | none | Path to a `.sln` or `.slnx` file. Used by every filter that has no `solution`. |
| `properties` | object of strings | no | `{}` | Values for `$(Name)` in `ProjectReference` paths. Names are case-insensitive. |
| `followImports` | boolean | no | `true` | Whether `ProjectReference` items in imported files are followed, as MSBuild evaluates them. `false` keeps the 0.1.x graph: the references are not followed and each file is reported as `GEN005`. See [Imported files](#imported-files). |
| `filters` | array | yes, at least one | none | The filters to generate. |

## Imported files

slnfgen evaluates the `Directory.Build.props` and `Directory.Build.targets` that MSBuild imports for each project, the explicit `<Import>` elements of those files and of the project, and the `ProjectReference` items they declare. Properties are read in document order, a condition is decided true, false or unknown, and an item is kept when its condition cannot be decided. An undefined property counts as empty and is reported as `GEN007`. A wildcard in `Include` is expanded against the disk from the project folder, once per run; only the matched files that are projects of the solution become edges, and a wildcard that matches more than 50,000 files is reported as `GEN006`. Not evaluated, and reported as `GEN006` or `GEN002`: item transforms (`@()`, `%()`), function calls other than the supported ones, and targets. Environment variables and properties that the SDK defines are not read.

Set `"followImports": false` to keep the 0.1.x graph; the imported references are then reported as `GEN005` and not followed.

Limits on imported files: each file is read with the 10 MB limit and keeps at most 1,000 `Import` elements (the rest are not read, and a `GEN006` says so). A project reaches at most 64 files and at most 16 levels of imports, and visits at most 1,000 `Import` elements in all its files. A wildcard with more than 64 segments from its first wildcard on is not expanded (`GEN006`). Imports may name files outside the repository, as MSBuild reads them, so a property or a value from such a file can appear in a finding or a path. A failure about such a file says only that it could not be read. Set a value under `properties` for a property that a condition or a reference depends on: a value in `properties` wins over every file.

## Filter fields

| Field | Type | Required | Default | Meaning |
|---|---|---|---|---|
| `name` | string | yes | none | Unique, compared without case. Used as the default file name and in messages. Must not be blank. Must be a plain name: no `/`, no `\`, no `:`, no control or Unicode format characters, and not `.` or `..`. A name that would make a Windows device file name (`CON`, `NUL`, `COM1`, `LPT1` and so on) is refused when it is the default file name. A name with a folder in it is rejected, because it would write outside the output folder. |
| `solution` | string | no | top-level `solution` | Solution for this filter only. The generated file points at it. |
| `output.directory` | string | no | the config folder | Folder for the `.slnf` file. It is created when missing. |
| `output.fileName` | string | no | `<name>.slnf` | File name. Must end in `.slnf`. Must not contain `/`, `\`, `:`, control or Unicode format characters. Its base name must not be a Windows device name (`CON`, `PRN`, `AUX`, `NUL`, `COM1` to `COM9`, `LPT1` to `LPT9`), in any case and with any extension. |
| `include` | list of rules | no | empty | Projects that start the filter. When empty, every project of the solution starts it. |
| `exclude` | list of rules | no | empty | Projects removed from the filter. |

## Rule fields

Each entry in `include` and `exclude` has these fields.

| Field | Type | Required | Default | Meaning |
|---|---|---|---|---|
| `project` | string | yes | none | A project name, a path, or a glob. Must not be blank. |
| `withDependencies` | boolean | no | `false` | Also apply the rule to the projects this project references, all the way down. |

## Matching a `project` value

- No `/`, no `\` and no `*`: exact match on the project file name without its extension. Case is ignored. `App` matches `src/App/App.csproj`.
- Anything else: a glob, matched against the project path relative to the solution folder. Forward and back slashes both work. `**` matches any number of folders. Case is ignored.
- A pattern that matches no project is a warning in `generate` (`SEL001`) and an error in `doctor` (`SEL001`).

## Selection

For each filter, in this order:

1. Start set: the projects matched by `include`. Each match also brings its dependencies when `withDependencies` is true. When `include` is empty, the start set is every project in the solution.
2. Removal set: the projects matched by `exclude`, with their dependencies when `withDependencies` is true.
3. Result: the start set minus the removal set. **Exclude always wins.**

Two rules that matter in practice:

- Dependencies are followed only to projects that are in the solution. A reference to a project outside the solution is reported as `GEN001` and not added.
- A reference cycle does not hang the run. It is reported as `SEL003` and generation continues.

This filter keeps `App` but removes `Core`, which `App` references. The result is one project and a warning:

```json slnfgen-config
{
  "solution": "Sample.slnx",
  "filters": [
    {
      "name": "app",
      "include": [ { "project": "App", "withDependencies": true } ],
      "exclude": [ { "project": "Core", "withDependencies": false } ]
    }
  ]
}
```

The warning is `SEL002`: `App` references `Core`, which filter `app` excludes. See [troubleshooting](troubleshooting.md).

## Output files

- The file name is `output.fileName`, or `<name>.slnf` when it is not set.
- The folder is `output.directory`, relative to the config file. It defaults to the config folder.
- No two filters may write the same file. The full path is compared without case, so `same.slnf` and `SAME.slnf` in one folder are one file. A configuration that does this is an error that names both filters.
- Inside the `.slnf`, `solution.path` is relative to the `.slnf` file. Project paths are relative to the solution folder and use escaped backslashes, as Visual Studio writes them.

## Properties and `$(Name)`

A `ProjectReference` path such as `$(RepoRoot)\src\Core\Core.csproj` needs a value for `RepoRoot`. Give it in `properties`:

```json slnfgen-config
{
  "solution": "Sample.slnx",
  "properties": { "RepoRoot": "." },
  "filters": [
    {
      "name": "all",
      "include": [ { "project": "App", "withDependencies": true } ]
    }
  ]
}
```

The value is text that replaces `$(RepoRoot)` in the project file, as MSBuild does. slnfgen reads it in one of two ways, depending on what the value looks like.

**A path** is a value that is `.` or `..`, starts with `/`, `\` or a drive letter such as `C:`, or contains `/` or `\`. A path is relative to the **folder of the config file**, like every other path in this file. slnfgen turns it into an absolute folder with a trailing separator. Absolute values keep their location.

**Any other value** is used exactly as written. A value with no separator, other than `.` and `..`, is text. The name `src` is not a path: `$(RepoRoot)\Core.csproj` then becomes `src\Core.csproj`, relative to the referencing project. To mean a folder, write `./src` or `src/`.

Examples, with the config file in `/work/app/`:

| `properties` value | Text that replaces `$(Name)` |
|---|---|
| `"."` | `/work/app/` |
| `".."` | `/work/` |
| `"src/"` | `/work/app/src/` |
| `"/opt/repo"` | `/opt/repo/` |
| `"Release"` | `Release` |
| `"src"` | `src` |

A config in a subfolder of the solution folder is the common case where this matters. With the config in `build/slnfgen.json` and the solution in its parent folder, `"RepoRoot": ".."` is the solution folder:

```json slnfgen-config
{
  "solution": "../App.slnx",
  "properties": { "RepoRoot": ".." },
  "filters": [
    { "name": "all" }
  ]
}
```

- Two names are built in. `$(MSBuildThisFileDirectory)` is the folder of the project file, with a trailing slash. `$(MSBuildProjectDirectory)` is the folder of the project file, without one.
- Substitution is textual, so a value without a trailing separator joins to the characters that follow it. Use a path value with a trailing separator, or write the separator in the project file.
- Trade-off of `properties`: `RepoRoot` alone is enough for most references. A reference whose condition reads a property that the SDK or Arcade defines, such as `TargetFramework`, needs that property here too. On dotnet/aspnetcore, `RepoRoot` alone finds 80 of 87 projects in the affected samples (92%), and adding `TargetFramework` finds 119 of 120 projects over all samples (99.2%); see the accuracy tests.
- A name that is not defined counts as empty. When a statement that can change a `ProjectReference` reads it, it is reported as one `GEN007` warning per run that gives the count and the first ten names; `-v` and the JSON `details` list every name with its first use. Set it under `properties` if the value matters.
- Environment variables are not read. A name such as `TF_BUILD` is undefined unless it is set under `properties`, so the output does not depend on the machine it runs on. For CI behaviour, set it under `properties`.
- A `properties` value applies to every project of the solution, not only to the one that needs it. For a value that is specific to one project, define it in that project file instead. This is a known trade-off until per-project evaluation is available. For example, a global `TargetFramework` gives an extra edge to a netstandard project that a build would not reference.
- A reference longer than 4096 characters after expansion is not followed. It gives a `GEN002` warning that says it is too long.

## A filter with its own solution

A filter can name a different solution. Its `.slnf` points at that solution.

```json slnfgen-config
{
  "filters": [
    {
      "name": "other",
      "solution": "sub/Other.slnx",
      "output": { "directory": "out" }
    }
  ]
}
```

## Comments and trailing commas

The file may contain `//` and `/* */` comments and trailing commas.

```json slnfgen-config
{
  // The solution for every filter that does not name its own.
  "solution": "Sample.slnx",
  "filters": [
    {
      "name": "core-only", /* a block comment */
      "include": [ { "project": "Core" }, ],
    },
  ],
}
```

Unknown property names are errors. The message gives the JSON path of the property and its name, for example
`does not match the expected format at $.filters[1].colour: the property 'colour' is not part of the format.`
A value of the wrong type gets the same kind of message, with its path. A syntax error keeps the parser's line and column.
A property name that appears twice in the same object is an error too. The message names the property, for example
`the property 'name' appears more than once in the same object`.

## Null values

`null` is valid JSON, so the parser accepts it, but the format does not allow it where a value is expected. A `null` filter, a `null` entry in `include` or `exclude`, a `null` value in `properties`, or `"filters": null` is a configuration error with its JSON path, such as `$.filters[0].include[0]`. It exits with code 2.

## Files slnfgen reads

The config file, the `.slnf` files, the solution and the project files must be regular files: not a folder, a device such as `/dev/zero`, a named pipe or a socket. Each is also checked against a size limit before it is read:

| File | Limit |
|---|---|
| Config file and `.slnf` files | 10 MB |
| Solution and project files | 100 MB |

A path that breaks either rule is an error that names the path and the reason. A configuration problem exits with code 2. A solution or project problem exits with code 4. An unreadable `.slnf` is treated as missing, and `generate` reports it as `GEN004`.

The `.slnf` path that `generate` writes is checked too. A folder, a device or a named pipe at that path stops the run with exit code 5, in `--dry-run` and `--check` as well, because a write would replace it.

## Schema

`slnfgen schema` prints the JSON Schema of this format. The committed copy is [`schema/slnfgen.schema.json`](../schema/slnfgen.schema.json). The schema rejects unknown properties. It does not check the rules that need code: the `solution` rule, unique names, and file name rules.

## Known limits

- Wildcards in `Include` are not expanded (`GEN002`). Item transforms and targets are not evaluated. Conditions use the supported functions only; the others give `GEN006` when they can change a reference. Environment variables are not read (see `GEN007`). The evaluator evaluates only the statements that can change a `ProjectReference` (the slice), once per import chain where it can; `generate` still costs a little more than with `followImports` set to `false`; see [Performance](performance.md#cost-of-import-following). See [Imported files](#imported-files) and [architecture](architecture.md).
- The `$schema` URL in `init` output points at the `main` branch of the GitHub repository. This was not checked against a published file.
