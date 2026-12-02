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
# The pins file can be replaced for a test with SLNFGEN_FIXTURES_PINS, so that the validation can be exercised on a copy.
pins_file="${SLNFGEN_FIXTURES_PINS:-$repo_root/fixtures.json}"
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

# Checks every entry of the pins file before anything is fetched or removed. A name, commit, URL or solution path in
# another form could point a removal outside the fixtures folder or pass an option to git.
validate_pins() {
    python3 - "$pins_file" <<'PYTHON' || fail "$pins_file has an invalid entry, see the messages above"
import json
import re
import sys

NAME = re.compile(r"[A-Za-z0-9][A-Za-z0-9._-]*")
COMMIT = re.compile(r"[0-9a-f]{40}")
URL = re.compile(r"https://github\.com/[A-Za-z0-9._/-]+")
SOLUTION = re.compile(r"[A-Za-z0-9_][A-Za-z0-9_./-]*")


def problems_of(entry_name, entry):
    if not isinstance(entry, dict):
        return [f"'{entry_name}' must be a JSON object"]
    found = []
    url = entry.get("url")
    if not isinstance(url, str) or not URL.fullmatch(url):
        found.append(f"'{entry_name}' url must start with https://github.com/ and hold only letters, digits, dots, dashes, underscores and slashes")
    commit = entry.get("commit")
    if not isinstance(commit, str) or not COMMIT.fullmatch(commit):
        found.append(f"'{entry_name}' commit must be 40 lowercase hexadecimal characters")
    solution = entry.get("solution")
    if not isinstance(solution, str) or not SOLUTION.fullmatch(solution) or ".." in solution.split("/"):
        found.append(f"'{entry_name}' solution must be a relative path without '..' segments")
    return found


pins_path = sys.argv[1]
with open(pins_path, encoding="utf-8") as pins_file:
    pins = json.load(pins_file)
if not isinstance(pins, dict):
    sys.stderr.write("fetch-fixtures: the pins file must hold a JSON object\n")
    sys.exit(1)

errors = []
for entry_name, entry in pins.items():
    if not NAME.fullmatch(entry_name):
        errors.append(f"name '{entry_name}' must start with a letter or digit and hold only letters, digits, dots, dashes and underscores; '.' and '..' are not allowed")
    errors.extend(problems_of(entry_name, entry))

for error in errors:
    sys.stderr.write(f"fetch-fixtures: {error}\n")
sys.exit(1 if errors else 0)
PYTHON
}

# Removes a fixture folder only when it is a direct child of the fixtures folder. Both paths are resolved first, so a
# name, or a symbolic link, that leads anywhere else is refused and nothing is removed.
remove_fixture_folder() {
    local target="$1"
    local root resolved
    root="$(realpath -m -- "$fixtures_dir")"
    resolved="$(realpath -m -- "$target")"
    if [ "$(dirname -- "$resolved")" != "$root" ] || [ "$resolved" = "$root" ]; then
        fail "refusing to remove '$target': it is not a folder directly inside $fixtures_dir"
    fi
    rm -rf -- "$target"
}

# A checkout counts only when HEAD is the pinned commit and nothing in it is modified or untracked. Files that git ignores
# are not listed by status, so build output in a fixture does not force a fetch.
is_checked_out_at() {
    local target="$1"
    local commit="$2"
    [ -d "$target/.git" ] || return 1
    local head
    head="$(git -C "$target" rev-parse --verify --quiet HEAD || true)"
    [ "$head" = "$commit" ] || return 1
    [ -z "$(git -C "$target" status --porcelain)" ]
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
        ! git -C "$target" fetch --quiet --depth 1 --no-tags -- origin "$commit" ||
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

    if [ "$name" = "iot" ]; then
        generate_iot_solution "$target" "$solution"
    fi

    verify_solution_exists "$name" "$target" "$solution"
    print_fixture_size "$name" "$target"
}

# dotnet/iot has no single solution. The synthetic one lists every project under the checkout, and it is generated here, not
# committed. Git ignores it through .git/info/exclude, so the checkout still counts as clean and is not fetched again.
generate_iot_solution() {
    local target="$1"
    local solution="$2"
    python3 "$script_dir/make-solution.py" --repo "$target" --output "$target/$solution" || fail "could not write $solution for iot"
    local exclude_file="$target/.git/info/exclude"
    if ! grep -qxF "/$solution" "$exclude_file" 2> /dev/null; then
        printf '/%s\n' "$solution" >> "$exclude_file"
    fi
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
    validate_pins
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
