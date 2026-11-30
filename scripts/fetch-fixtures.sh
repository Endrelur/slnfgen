#!/usr/bin/env bash
# Fetches the big-repository fixtures that the integration tests run against.
#
# Each fixture is a shallow checkout of the commit pinned in fixtures.json, so every run sees the same files. A checkout
# that is already at the pinned commit is kept as it is.
#
# Usage: scripts/fetch-fixtures.sh [sdk|roslyn|aspnetcore|all]
# Environment: SLNFGEN_FIXTURES_DIR replaces the target folder, which defaults to .fixtures at the repository root.
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd "$script_dir/.." && pwd)"
pins_file="$repo_root/fixtures.json"
fixtures_dir="${SLNFGEN_FIXTURES_DIR:-$repo_root/.fixtures}"

fail() {
    echo "fetch-fixtures: $*" >&2
    exit 1
}

usage() {
    echo "Usage: scripts/fetch-fixtures.sh [sdk|roslyn|aspnetcore|all]" >&2
    exit 2
}

require_python() {
    command -v python3 >/dev/null 2>&1 || fail "python3 is required to read $pins_file"
}

# Prints one field of one pinned fixture, or fails with a message that names the missing entry.
read_pin() {
    local name="$1"
    local field="$2"
    python3 - "$pins_file" "$name" "$field" <<'PYTHON' || fail "'$name' has no '$field' in $pins_file"
import json
import sys

pins_path, name, field = sys.argv[1:4]
with open(pins_path, encoding="utf-8") as pins_file:
    pins = json.load(pins_file)
entry = pins.get(name)
if not isinstance(entry, dict) or not isinstance(entry.get(field), str):
    sys.exit(1)
print(entry[field])
PYTHON
}

# Prints the names of every pinned fixture, one per line, in file order.
list_pinned_names() {
    python3 - "$pins_file" <<'PYTHON'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as pins_file:
    for name in json.load(pins_file):
        print(name)
PYTHON
}

# Removes a target only when it lies inside the fixtures folder, so that a bad name can never delete other files.
remove_fixture_folder() {
    local target="$1"
    case "$target" in
        "$fixtures_dir"/?*) rm -rf -- "$target" ;;
        *) fail "refusing to remove '$target', which is outside $fixtures_dir" ;;
    esac
}

is_checked_out_at() {
    local target="$1"
    local commit="$2"
    [ -d "$target/.git" ] || return 1
    local head
    head="$(git -C "$target" rev-parse --verify --quiet HEAD || true)"
    [ "$head" = "$commit" ]
}

# Fetches exactly one commit with depth 1. A failed fetch leaves no partial folder behind.
clone_at_commit() {
    local name="$1"
    local url="$2"
    local commit="$3"
    local target="$4"

    echo "fetch-fixtures: fetching $name at $commit from $url"
    remove_fixture_folder "$target"
    mkdir -p -- "$target"
    if ! git -C "$target" init --quiet ||
        ! git -C "$target" remote add origin "$url" ||
        ! git -C "$target" fetch --quiet --depth 1 --no-tags origin "$commit" ||
        ! git -C "$target" -c advice.detachedHead=false checkout --quiet --detach "$commit"; then
        remove_fixture_folder "$target"
        fail "could not fetch $name at $commit from $url. Check the network, and that the pinned commit still exists."
    fi

    if ! is_checked_out_at "$target" "$commit"; then
        remove_fixture_folder "$target"
        fail "$name checked out a different commit than the pinned $commit"
    fi
}

verify_solution_exists() {
    local name="$1"
    local target="$2"
    local solution="$3"
    [ -f "$target/$solution" ] || fail "$name: solution '$solution' is missing from the checkout at $target"
}

print_fixture_size() {
    local name="$1"
    local target="$2"
    local size
    size="$(du -sh -- "$target" | cut -f1)"
    echo "fetch-fixtures: $name occupies $size at $target"
}

fetch_fixture() {
    local name="$1"
    local url commit solution target
    url="$(read_pin "$name" url)"
    commit="$(read_pin "$name" commit)"
    solution="$(read_pin "$name" solution)"
    target="$fixtures_dir/$name"

    if is_checked_out_at "$target" "$commit"; then
        echo "fetch-fixtures: $name is already at $commit, nothing to fetch"
    else
        clone_at_commit "$name" "$url" "$commit" "$target"
    fi

    verify_solution_exists "$name" "$target" "$solution"
    print_fixture_size "$name" "$target"
}

is_pinned_name() {
    local wanted="$1"
    local name
    while IFS= read -r name; do
        if [ "$name" = "$wanted" ]; then
            return 0
        fi
    done < <(list_pinned_names)
    return 1
}

main() {
    [ "$#" -eq 1 ] || usage
    local requested="$1"
    require_python
    command -v git >/dev/null 2>&1 || fail "git is required"

    local names=()
    if [ "$requested" = "all" ]; then
        mapfile -t names < <(list_pinned_names)
    elif is_pinned_name "$requested"; then
        names=("$requested")
    else
        usage
    fi

    mkdir -p -- "$fixtures_dir"
    for name in "${names[@]}"; do
        fetch_fixture "$name"
    done

    echo "fetch-fixtures: free disk space on $(df -P -- "$fixtures_dir" | awk 'NR == 2 { print $4 }') KiB"
}

main "$@"
