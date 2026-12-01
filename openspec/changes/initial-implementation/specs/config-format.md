# Spec: config file format

Default file name: `slnfgen.json`, discovered in the current directory when no path is given. All relative paths inside the file are relative to the directory of the config file, including a `properties` value that is a path (see below).

## Shape

```json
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

## Fields

- `solution` (required): path to a `.sln` or `.slnx`. Default solution for all filters.
- `properties` (optional): MSBuild-style property values used to resolve `$(Name)` in `ProjectReference` paths. Each value is substituted as text, the way MSBuild substitutes it. A value is a path when it is `.` or `..`, starts with `/`, `\` or a drive letter such as `C:`, or contains `/` or `\`. A path is resolved against the folder of the config file, and it becomes an absolute folder with a trailing separator, so `"RepoRoot": "."` is the config folder and `"RepoRoot": ".."` is its parent. Any other value is used as written: `"Release"` stays `Release`, and a bare name such as `src` is text, not a path. Names are case-insensitive. Built-ins: `MSBuildThisFileDirectory` (the project folder, with a trailing slash) and `MSBuildProjectDirectory` (the project folder, without one).
- `filters` (required, at least one). Each filter has:
  - `name` (required, unique, case-insensitive): used for the default file name and in messages.
  - `solution` (optional): overrides the top-level solution for this filter.
  - `output.directory` (optional): default is the config file directory. Created when missing.
  - `output.fileName` (optional): default `<name>.slnf`. Must end in `.slnf`. Must not contain a path separator.
  - `include` (optional list): the whitelist. When empty or missing, every project in the solution is the starting set.
  - `exclude` (optional list): the blacklist.
  - Entry: `project` (required) and `withDependencies` (optional, default `false`).

## Scenarios

- GIVEN a valid config WHEN it is loaded THEN every field above is available as a typed model and unknown properties are reported as errors with their JSON path, for example `$.filters[1].colour`. A value of the wrong type is reported with its JSON path too.
- GIVEN a config in a subfolder of the solution folder with `"RepoRoot": ".."` and a reference `$(RepoRoot)src\B\B.csproj` THEN the reference resolves to the solution's `src/B/B.csproj`, and the property is not taken from the solution folder.
- GIVEN a config without `solution` and a filter without `solution` THEN loading fails with a config error naming the filter.
- GIVEN two filters with the same name (ignoring case) THEN loading fails.
- GIVEN `output.fileName` with a path separator or without the `.slnf` extension THEN loading fails.
- GIVEN a filter with its own `solution` THEN that filter is generated against that solution and its `.slnf` points to it.
- GIVEN a config with comments or trailing commas THEN it loads (JSONC tolerated).
- GIVEN a JSON Schema is emitted by `slnfgen schema` THEN it validates the example above and rejects an unknown property.

## Matching rules

- A `project` value with no `/` and no `*` is an exact project name match (file name without extension), case-insensitive.
- A value containing `/` or `*` is a glob matched against the project path relative to the solution directory, using forward slashes, with and without the project file extension. `**` spans directories.
- A pattern that matches no project is a warning (SEL001) in `generate` and an error-level finding in `doctor`.

## Validation of the config file

- `output.fileName` is a plain file name that ends in `.slnf`. It must not contain a path separator, `:`, a control character or a Unicode format character (such as a right-to-left override), and its base name must not be a Windows device name (`CON`, `PRN`, `AUX`, `NUL`, `COM1` to `COM9`, `LPT1` to `LPT9`, case-insensitive, with any extension). A filter `name` follows the same character rules, and the default file name `<name>.slnf` is checked like an explicit `fileName` (a filter named `CON` needs an explicit `output.fileName`).
- A key that appears twice in the same JSON object is an error (exit 2, with the JSON path). It is never resolved by letting the last one win.
- A reference path that is longer than 4096 characters after property expansion is reported as an unresolved reference (`GEN002`, with a shortened text) and is not followed. Messages that echo a path or reference show at most 200 characters.
- A filter `name` is a plain name: it must not contain `/`, `\`, `..` as a segment, a rooted path or control characters. (It becomes the default file name, so a path in it would write outside the output directory.)
- After resolving, no two filters of one config may write the same output file (compared ignoring case); this is a config error that names both filters.
- A `null` filter, include entry, exclude entry or property value is a config error (exit 2), never an unexpected internal error.
- The config file, the solution file, project files and existing `.slnf` files must be regular files. A path that resolves to a device, a pipe or a directory is an error (config error for the config file, input error otherwise). When the target of a write, an existing `.slnf`, is a device, a pipe or a directory, it is never replaced: the run fails with an output error (exit 5) naming the path. A regular `.slnf` that is too large or not valid is reported as `GEN004` and replaced, and each of these inputs has a size limit (config and `.slnf`: 10 MB; solution and project files: 100 MB), so a hostile or broken path cannot hang or exhaust memory.
