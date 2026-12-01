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
- A value containing `/` or `*` is a glob matched against the project path relative to the solution directory, using forward slashes. `**` spans directories.
- A pattern that matches no project is a warning in `generate` and an error-level finding in `doctor`.
