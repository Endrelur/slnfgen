#!/usr/bin/env bash
# Publishes the slnfgen executable for one runtime as a self-contained single file. The release workflow and a
# developer machine both run this script, so a local publish and a release publish use the same settings.
#
# Usage: scripts/publish-release.sh <rid> <out-dir> [version]
# Supported runtime identifiers: linux-x64, win-x64, osx-arm64. The output folder must not exist or must be empty.
# The optional version (X.Y.Z or X.Y.Z-suffix) overrides the version of the build, so that a test can publish a second
# version. Without it the version comes from Directory.Build.props.
# Settings: self-contained, one file, ReadyToRun (precompiled code), trimming and ahead-of-time compilation off. Trimming
# is off because Spectre.Console.Cli uses reflection. ReadyToRun needs the crossgen2 pack from nuget.org at publish time.
# The measurements that chose the settings are in docs/releasing.md.
set -euo pipefail

readonly VERSION_PATTERN='^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

fail() {
    echo "publish-release: $*" >&2
    exit 1
}

usage() {
    echo "Usage: scripts/publish-release.sh <rid> <out-dir> [version]" >&2
    echo "Runtime identifiers: linux-x64, win-x64, osx-arm64" >&2
    exit 2
}

main() {
    [ "$#" -eq 2 ] || [ "$#" -eq 3 ] || usage
    local rid="$1"
    local out_dir="$2"
    local version="${3:-}"

    local executable_name="slnfgen"
    case "$rid" in
        linux-x64 | osx-arm64) ;;
        win-x64) executable_name="slnfgen.exe" ;;
        *) fail "unknown runtime identifier '$rid'. Use linux-x64, win-x64 or osx-arm64." ;;
    esac

    local version_property=""
    if [ -n "$version" ]; then
        [[ "$version" =~ $VERSION_PATTERN ]] || fail "version '$version' is not X.Y.Z or X.Y.Z-suffix"
        version_property="-p:Version=$version"
    fi

    if [ -e "$out_dir" ] && [ -n "$(ls -A -- "$out_dir" 2> /dev/null)" ]; then
        fail "'$out_dir' exists and is not empty. Give an empty or new folder."
    fi

    command -v dotnet > /dev/null 2>&1 || fail "the dotnet SDK is not on PATH"

    dotnet publish "$repo_root/src/SlnfGen.Cli/SlnfGen.Cli.csproj" \
        --configuration Release \
        --runtime "$rid" \
        --self-contained true \
        --output "$out_dir" \
        --nologo \
        -p:PublishSingleFile=true \
        -p:PublishTrimmed=false \
        -p:PublishAot=false \
        -p:PublishReadyToRun=true \
        -p:ContinuousIntegrationBuild=true \
        ${version_property:+"$version_property"}

    [ -f "$out_dir/$executable_name" ] || fail "the publish did not write $out_dir/$executable_name"
    echo "publish-release: wrote $out_dir/$executable_name for $rid"
}

main "$@"
