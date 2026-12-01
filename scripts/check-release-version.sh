#!/usr/bin/env bash
# Checks that a release tag names the same version as <Version> in Directory.Build.props, before anything is built.
#
# Usage: scripts/check-release-version.sh <tag>
#        scripts/check-release-version.sh --props-only
# Output on success: key=value lines for $GITHUB_OUTPUT, version=<version without the v> and prerelease=<true|false>.
# The tag is matched against a pattern and never run, evaluated or expanded.
# Environment: SLNFGEN_BUILD_PROPS replaces the props file, so that the checks can be tested on a copy.
set -euo pipefail

readonly TAG_PATTERN='^v[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'
readonly VERSION_PATTERN='^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
props_file="${SLNFGEN_BUILD_PROPS:-$repo_root/Directory.Build.props}"

fail() {
    echo "check-release-version: $*" >&2
    exit 1
}

usage() {
    echo "Usage: scripts/check-release-version.sh <tag> | --props-only" >&2
    exit 2
}

# Prints the text of the single <Version> element of the props file, or fails when there is not exactly one.
read_props_version() {
    [ -f "$props_file" ] || fail "$props_file does not exist"
    local matches
    matches="$(sed -n 's#^[[:space:]]*<Version>\([^<]*\)</Version>[[:space:]]*$#\1#p' "$props_file")"
    local count
    count="$(printf '%s' "$matches" | grep -c . || true)"
    [ "$count" -eq 1 ] || fail "$props_file must have exactly one <Version> element, found $count"
    printf '%s\n' "$matches"
}

# Prints the key=value lines for a version. A version with a suffix is a pre-release.
print_outputs() {
    local version="$1"
    local prerelease=false
    if [[ "$version" == *-* ]]; then
        prerelease=true
    fi
    printf 'version=%s\n' "$version"
    printf 'prerelease=%s\n' "$prerelease"
}

main() {
    [ "$#" -eq 1 ] || usage

    local props_version
    props_version="$(read_props_version)"
    [[ "$props_version" =~ $VERSION_PATTERN ]] \
        || fail "<Version> '$props_version' in $props_file is not X.Y.Z or X.Y.Z-suffix"

    if [ "$1" = "--props-only" ]; then
        print_outputs "$props_version"
        return 0
    fi

    local tag="$1"
    if ! [[ "$tag" =~ $TAG_PATTERN ]]; then
        fail "tag $(printf '%q' "$tag") is not vX.Y.Z or vX.Y.Z-suffix"
    fi

    local tag_version="${tag#v}"
    if [ "$tag_version" != "$props_version" ]; then
        fail "tag $tag names version $tag_version, but <Version> in Directory.Build.props is $props_version. Make them the same before tagging."
    fi

    print_outputs "$tag_version"
}

main "$@"
