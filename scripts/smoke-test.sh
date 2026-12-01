#!/usr/bin/env bash
# Smoke test for an extracted slnfgen executable. The release workflow runs it on each operating system, and it runs on
# a developer machine the same way.
#
# Usage: scripts/smoke-test.sh <path-to-executable> <expected-version>
# It checks that --version prints exactly the expected version, that --help exits 0, and that generate writes a
# filter that lists both projects of a small sample solution and that generate --check then exits 0.
# Portable: bash 3.2 and later, no GNU-only options, so it runs on Linux, macOS and Git Bash on Windows.
set -euo pipefail

readonly VERSION_PATTERN='^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'

fail() {
    echo "smoke-test: FAILED: $*" >&2
    exit 1
}

usage() {
    echo "Usage: scripts/smoke-test.sh <path-to-executable> <expected-version>" >&2
    exit 2
}

# Removes the sample folder. Runs on exit, so that a failed check does not leave files behind.
cleanup() {
    if [ -n "${sample_dir:-}" ]; then
        rm -rf -- "$sample_dir"
    fi
}

# Writes the sample: App references Core, and the filter includes App with its dependencies, so the filter must list
# both projects.
write_sample() {
    mkdir -p -- "$sample_dir/src/App" "$sample_dir/src/Core"

    cat > "$sample_dir/src/Core/Core.csproj" <<'XML'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
</Project>
XML

    cat > "$sample_dir/src/App/App.csproj" <<'XML'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../Core/Core.csproj" />
  </ItemGroup>
</Project>
XML

    cat > "$sample_dir/App.slnx" <<'XML'
<Solution>
  <Folder Name="/src/">
    <Project Path="src/App/App.csproj" />
    <Project Path="src/Core/Core.csproj" />
  </Folder>
</Solution>
XML

    cat > "$sample_dir/slnfgen.json" <<'JSON'
{
  "solution": "App.slnx",
  "filters": [
    {
      "name": "app",
      "include": [ { "project": "App", "withDependencies": true } ]
    }
  ]
}
JSON
}

# Runs the executable with the given arguments and stores the exit status in run_status and the output in run_output.
run_slnfgen() {
    local status=0
    run_output="$("$slnfgen" "$@" 2>&1)" || status=$?
    run_status="$status"
}

main() {
    [ "$#" -eq 2 ] || usage
    local executable="$1"
    local expected_version="$2"

    [[ "$expected_version" =~ $VERSION_PATTERN ]] || fail "expected version '$expected_version' is not X.Y.Z or X.Y.Z-suffix"
    [ -f "$executable" ] || fail "no file at '$executable'"

    # An absolute path, because the sample runs in another folder.
    local executable_dir
    executable_dir="$(cd -- "$(dirname -- "$executable")" && pwd)"
    slnfgen="$executable_dir/$(basename -- "$executable")"

    echo "smoke-test: $slnfgen"

    run_slnfgen --version
    [ "$run_status" -eq 0 ] || fail "--version exited with $run_status: $run_output"
    local version_output
    version_output="$(printf '%s' "$run_output" | tr -d '\r')"
    [ "$version_output" = "$expected_version" ] \
        || fail "--version printed '$version_output', expected '$expected_version'"
    echo "smoke-test: --version printed $expected_version"

    run_slnfgen --help
    [ "$run_status" -eq 0 ] || fail "--help exited with $run_status: $run_output"
    echo "smoke-test: --help exited 0"

    sample_dir="$(mktemp -d "${TMPDIR:-/tmp}/slnfgen-smoke.XXXXXX")"
    trap cleanup EXIT
    write_sample

    cd -- "$sample_dir"

    run_slnfgen generate --no-animation
    [ "$run_status" -eq 0 ] || fail "generate exited with $run_status: $run_output"
    [ -f "$sample_dir/app.slnf" ] || fail "generate did not write app.slnf"

    local filter_text
    filter_text="$(tr -d '\r' < "$sample_dir/app.slnf")"
    case "$filter_text" in
        *App.csproj*) ;;
        *) fail "app.slnf does not list App.csproj" ;;
    esac
    case "$filter_text" in
        *Core.csproj*) ;;
        *) fail "app.slnf does not list Core.csproj" ;;
    esac
    echo "smoke-test: generate wrote app.slnf with both projects"

    run_slnfgen generate --check --no-animation
    [ "$run_status" -eq 0 ] || fail "generate --check exited with $run_status: $run_output"
    echo "smoke-test: generate --check exited 0"

    echo "smoke-test: all checks passed for $expected_version"
}

slnfgen=""
sample_dir=""
run_status=0
run_output=""

main "$@"
