#!/usr/bin/env bash
# Writes SHA256SUMS for the release archives in a folder, in the format of sha256sum: one line per archive, the digest,
# two spaces and the file name, with no folder, sorted by name.
#
# Usage: scripts/write-checksums.sh <dir>
# The archives are the files named slnfgen-*.tar.gz and slnfgen-*.zip that sit directly in the folder. An existing
# SHA256SUMS in the folder is replaced.
set -euo pipefail

fail() {
    echo "write-checksums: $*" >&2
    exit 1
}

usage() {
    echo "Usage: scripts/write-checksums.sh <dir>" >&2
    exit 2
}

# Prints the digest of each file in the current folder, in the format of sha256sum.
hash_files() {
    if command -v sha256sum > /dev/null 2>&1; then
        sha256sum -- "$@"
    elif command -v shasum > /dev/null 2>&1; then
        shasum -a 256 -- "$@"
    else
        fail "neither sha256sum nor shasum is installed"
    fi
}

main() {
    [ "$#" -eq 1 ] || usage
    local dir="$1"
    [ -d "$dir" ] || fail "'$dir' is not a folder"

    local -a archive_names=()
    local path
    shopt -s nullglob
    for path in "$dir"/slnfgen-*.tar.gz "$dir"/slnfgen-*.zip; do
        if [ -f "$path" ]; then
            archive_names+=("${path##*/}")
        fi
    done
    shopt -u nullglob

    [ "${#archive_names[@]}" -gt 0 ] || fail "no slnfgen-*.tar.gz or slnfgen-*.zip archive in '$dir'"

    local -a sorted_names=()
    local name
    while IFS= read -r name; do
        sorted_names+=("$name")
    done < <(printf '%s\n' "${archive_names[@]}" | LC_ALL=C sort)

    local temp_file="$dir/.SHA256SUMS.tmp.$$"
    (
        cd -- "$dir"
        hash_files "${sorted_names[@]}" > "$temp_file"
    )
    mv -f -- "$temp_file" "$dir/SHA256SUMS"
    echo "write-checksums: wrote $dir/SHA256SUMS with ${#sorted_names[@]} entries"
}

main "$@"
