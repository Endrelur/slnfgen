#!/usr/bin/env bash
# Packages a self-contained publish folder into the release archive for one platform.
#
# Usage: scripts/package-release.sh <version> <rid> <publish-dir> <out-dir>
# Supported <rid> values: linux-x64 and osx-arm64 (a .tar.gz), win-x64 (a .zip).
# The archive is named slnfgen-<version>-<rid>.<ext> and holds the executable, LICENSE and README.md at its root.
#
# Reproducibility: entries are sorted, owned by user and group 0, and have a fixed modification time taken from
# SOURCE_DATE_EPOCH (default 2026-01-01T00:00:00Z). The gzip header holds no name and no time. Needs GNU tar and GNU
# touch, which the Linux runners of the release workflow have.
set -euo pipefail

readonly VERSION_PATTERN='^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'
readonly DEFAULT_SOURCE_DATE_EPOCH=1767225600

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

fail() {
    echo "package-release: $*" >&2
    exit 1
}

usage() {
    echo "Usage: scripts/package-release.sh <version> <rid> <publish-dir> <out-dir>" >&2
    exit 2
}

# Sets archive_extension and executable_name for a runtime identifier, or fails for an unknown one.
select_platform() {
    case "$1" in
        linux-x64 | osx-arm64)
            archive_extension="tar.gz"
            executable_name="slnfgen"
            ;;
        win-x64)
            archive_extension="zip"
            executable_name="slnfgen.exe"
            ;;
        *)
            fail "unknown runtime identifier '$1'. Use linux-x64, osx-arm64 or win-x64."
            ;;
    esac
}

# Copies the executable and the documents into the staging folder, with fixed modes and times.
stage_files() {
    local publish_dir="$1"
    local stage_dir="$2"
    local epoch="$3"
    cp -- "$publish_dir/$executable_name" "$stage_dir/$executable_name"
    cp -- "$repo_root/LICENSE" "$stage_dir/LICENSE"
    cp -- "$repo_root/README.md" "$stage_dir/README.md"
    chmod 0755 -- "$stage_dir/$executable_name"
    chmod 0644 -- "$stage_dir/LICENSE" "$stage_dir/README.md"
    touch -d "@$epoch" -- "$stage_dir/$executable_name" "$stage_dir/LICENSE" "$stage_dir/README.md"
}

write_tar_gz() {
    local stage_dir="$1"
    local epoch="$2"
    local archive="$3"
    tar --sort=name --mtime="@$epoch" --owner=0 --group=0 --numeric-owner \
        -cf - -C "$stage_dir" LICENSE README.md "$executable_name" | gzip -n -9 > "$archive"
}

write_zip() {
    local stage_dir="$1"
    local archive="$2"
    (
        cd -- "$stage_dir"
        TZ=UTC zip -X -D -q -9 "$archive" LICENSE README.md "$executable_name"
    )
}

main() {
    [ "$#" -eq 4 ] || usage

    local version="$1"
    local rid="$2"
    local publish_dir="$3"
    local out_dir="$4"

    [[ "$version" =~ $VERSION_PATTERN ]] || fail "version '$version' is not X.Y.Z or X.Y.Z-suffix"
    select_platform "$rid"

    [ -d "$publish_dir" ] || fail "publish folder '$publish_dir' does not exist"
    [ -f "$publish_dir/$executable_name" ] || fail "'$publish_dir' has no $executable_name file"
    [ -f "$repo_root/LICENSE" ] || fail "LICENSE is missing from the repository root"
    [ -f "$repo_root/README.md" ] || fail "README.md is missing from the repository root"

    tar --version 2> /dev/null | head -n 1 | grep -q 'GNU tar' \
        || fail "GNU tar is required for a reproducible archive. On macOS, install gnu-tar and put it first on PATH."

    local epoch="${SOURCE_DATE_EPOCH:-$DEFAULT_SOURCE_DATE_EPOCH}"
    [[ "$epoch" =~ ^[0-9]+$ ]] || fail "SOURCE_DATE_EPOCH '$epoch' is not a number of seconds"

    local stage_dir
    stage_dir="$(mktemp -d "${TMPDIR:-/tmp}/slnfgen-package.XXXXXX")"
    # The path is expanded now, because the local variable is gone when the shell exits.
    # shellcheck disable=SC2064
    trap "rm -rf -- '$stage_dir'" EXIT

    stage_files "$publish_dir" "$stage_dir" "$epoch"

    mkdir -p -- "$out_dir"
    out_dir="$(cd -- "$out_dir" && pwd)"
    local archive_name="slnfgen-$version-$rid.$archive_extension"
    local archive="$out_dir/$archive_name"
    rm -f -- "$archive"

    if [ "$archive_extension" = "zip" ]; then
        write_zip "$stage_dir" "$archive"
    else
        write_tar_gz "$stage_dir" "$epoch" "$archive"
    fi

    echo "package-release: wrote $archive"
}

main "$@"
