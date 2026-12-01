#!/usr/bin/env bash
# Prints the notes of one version from CHANGELOG.md, for the body of a GitHub release.
#
# Usage: scripts/extract-changelog.sh <version>
# The section starts at the heading "## [<version>]", with or without a date after " - ", and ends before the next
# "## " heading. The heading is not printed. Blank lines at the start and the end are removed. The version is compared
# as text, so its dots match only dots.
# Environment: SLNFGEN_CHANGELOG replaces the file, so that the parser can be tested on a copy.
set -euo pipefail

readonly VERSION_PATTERN='^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
changelog="${SLNFGEN_CHANGELOG:-$repo_root/CHANGELOG.md}"

fail() {
    echo "extract-changelog: $*" >&2
    exit 1
}

usage() {
    echo "Usage: scripts/extract-changelog.sh <version>" >&2
    exit 2
}

[ "$#" -eq 1 ] || usage
version="$1"
[[ "$version" =~ $VERSION_PATTERN ]] || fail "version '$version' is not X.Y.Z or X.Y.Z-suffix"
[ -f "$changelog" ] || fail "'$changelog' does not exist"

# Exit status 2 means the heading is missing, 3 means the section has no text.
section_status=0
notes="$(awk -v version="$version" '
    function is_blank(text) {
        return text ~ /^[[:space:]]*$/
    }
    BEGIN {
        heading = "## [" version "]"
        state = 0
        count = 0
    }
    state == 0 {
        if ($0 == heading || index($0, heading " - ") == 1) {
            state = 1
            found = 1
        }
        next
    }
    /^## / {
        exit
    }
    {
        count++
        lines[count] = $0
    }
    END {
        if (!found) {
            exit 2
        }
        first = 1
        while (first <= count && is_blank(lines[first])) {
            first++
        }
        last = count
        while (last >= first && is_blank(lines[last])) {
            last--
        }
        if (first > last) {
            exit 3
        }
        for (i = first; i <= last; i++) {
            print lines[i]
        }
    }
' "$changelog")" || section_status=$?

case "$section_status" in
    0) printf '%s\n' "$notes" ;;
    2) fail "$changelog has no section for $version. Add a '## [$version]' heading." ;;
    3) fail "the section for $version in $changelog has no text" ;;
    *) fail "could not read $changelog" ;;
esac
