#!/usr/bin/env bash
# Fails when a PackageReference in any project or MSBuild file sets a version.
# Central package management keeps every version in Directory.Packages.props.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

report_versioned_references() {
    local file="$1"
    awk -v display="${file#"$repo_root"/}" '
        /<PackageReference[ \t>\/]/ { inside = 1 }
        inside && /[ \t]Version(Override)?[ \t]*=/ {
            print display ":" FNR ": PackageReference sets a version: " $0
            found = 1
        }
        inside && /<Version(Override)?>/ {
            print display ":" FNR ": PackageReference sets a version: " $0
            found = 1
        }
        inside && (/\/>/ || /<\/PackageReference>/) { inside = 0 }
        END { exit found ? 1 : 0 }
    ' "$file"
}

violation_count=0
while IFS= read -r -d '' file; do
    if ! report_versioned_references "$file"; then
        violation_count=$((violation_count + 1))
    fi
done < <(find "$repo_root" \( -name bin -o -name obj -o -name .git -o -name .fixtures \) -prune -o \
    \( -name '*.csproj' -o -name '*.props' -o -name '*.targets' \) -type f -print0)

if [ "$violation_count" -gt 0 ]; then
    echo "check-cpm: $violation_count file(s) set a PackageReference version. Move the version to Directory.Packages.props." >&2
    exit 1
fi

echo "check-cpm: no PackageReference sets a version."
