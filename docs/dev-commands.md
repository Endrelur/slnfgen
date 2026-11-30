# Developer commands

Run from the repository root. The SDK comes from `global.json` (10.0.100 or later, 10.0 band).

- Build, warnings as errors: `dotnet build src/SlnfGen.slnx -warnaserror`
- Tests except Integration: `dotnet test src/SlnfGen.slnx -- --filter-not-trait "Category=Integration" --ignore-exit-code 8`
- Integration tests only: `dotnet test src/SlnfGen.slnx -- --filter-trait "Category=Integration" --ignore-exit-code 8`
- Format check: `dotnet format src/SlnfGen.slnx --verify-no-changes`
- Central package check: `scripts/check-cpm.sh`

Tests run on xUnit v3 with Microsoft.Testing.Platform. `global.json` selects that runner.

`--ignore-exit-code 8` exempts only MTP's "zero tests ran" code. A project whose filter matches nothing
(the Integration project in the first command) therefore does not fail the run. Other failures still exit non-zero.
