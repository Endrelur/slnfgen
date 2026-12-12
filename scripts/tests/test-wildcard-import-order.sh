#!/usr/bin/env bash
# shellcheck disable=SC2154  # SCRATCH is set by run.sh; the helpers come from lib.sh.
# Tests for wildcard imports against MSBuild itself (accuracy-gaps T6, scenarios 54 and 55): the order in which MSBuild reads the files
# that a wildcard matches, and an empty match. Each test writes a hand-made project in its scratch folder and asks MSBuild what it read,
# with a minimal environment. They need dotnet and skip (exit 77, reported as skipped by run.sh) when it is not on PATH.

# Skips the calling test with a clear message when dotnet is missing.
require_dotnet_for_wildcard_imports() {
    if ! command -v dotnet > /dev/null 2>&1; then
        echo "    skipped: dotnet is not on PATH, and this test asks MSBuild what it imports"
        exit 77
    fi
}

# Runs MSBuild on a project with a minimal environment, so that the result does not depend on the caller's settings. The build
# server and the node reuse are off, so that no server notice is printed next to the value.
msbuild_minimal() {
    env -i HOME="$HOME" PATH="$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 LANG=C.UTF-8 \
        TMPDIR="$SCRATCH" DOTNET_CLI_HOME="$SCRATCH/dotnet-home" NUGET_PACKAGES="$SCRATCH/nuget" \
        DOTNET_CLI_USE_MSBUILD_SERVER=0 MSBUILDDISABLENODEREUSE=1 \
        dotnet msbuild "$@" -nologo -nodeReuse:false
}

# The last line of the captured output: the value that -getProperty prints, after any notice that MSBuild wrote before it.
last_line_of_capture() {
    printf '%s\n' "$CAPTURED_OUT" | tail -n 1
}

# Writes a props file that appends its own relative path to Seen, so that the value of Seen lists the files in the order they were read.
write_seen_props() {
    local path="$1"
    local name="$2"
    mkdir -p "$(dirname "$path")"
    # shellcheck disable=SC2016  # $(Seen) is an MSBuild property, not a shell expansion.
    printf '<Project>\n  <PropertyGroup>\n    <Seen>$(Seen)|%s</Seen>\n  </PropertyGroup>\n</Project>\n' "$name" > "$path"
}

test_wildcard_import_reads_matches_in_case_insensitive_ordinal_order_of_the_full_path()
{
    require_dotnet_for_wildcard_imports
    # The names that tell the orders apart: ordinal order would read Z.props before a.props and _u.props before the letters;
    # the file name alone would read b.props before a/zzz.props. MSBuild's own sequence is the expected value.
    write_seen_props build/a.props a.props
    write_seen_props build/a/zzz.props a/zzz.props
    write_seen_props build/b.props b.props
    write_seen_props build/B2.props B2.props
    write_seen_props build/Z.props Z.props
    write_seen_props build/z/inner.props z/inner.props
    write_seen_props build/_u.props _u.props
    printf '<Project>\n  <PropertyGroup>\n    <Seen />\n  </PropertyGroup>\n  <Import Project="build/**/*.props" />\n  <Target Name="Show" />\n</Project>\n' > P.csproj

    capture msbuild_minimal P.csproj -getProperty:Seen
    assert_status 0

    assert_eq "|a.props|a/zzz.props|b.props|B2.props|Z.props|z/inner.props|_u.props" "$(last_line_of_capture)"
}

test_wildcard_import_matching_nothing_imports_nothing_and_is_silent()
{
    require_dotnet_for_wildcard_imports
    # The import matches no file: MSBuild evaluates the project without an error or a warning, and Seen keeps its value.
    write_seen_props build/a.props a.props
    printf '<Project>\n  <PropertyGroup>\n    <Seen>start</Seen>\n  </PropertyGroup>\n  <Import Project="build/none/*.props" />\n  <Target Name="Show" />\n</Project>\n' > P.csproj

    capture msbuild_minimal P.csproj -getProperty:Seen
    assert_status 0
    assert_eq "start" "$(last_line_of_capture)"

    capture msbuild_minimal P.csproj -verbosity:normal
    assert_status 0
    case "$CAPTURED_OUT" in
        *"warning"* | *"error"*)
            echo "    MSBuild reported a warning or an error for an empty match:"
            echo "$CAPTURED_OUT" | head -5
            exit 1
            ;;
    esac
}
