#!/usr/bin/env bash
# Checks that the install scripts are in the repository. The release workflow runs it for a tag before anything is built,
# and again before the release is created, so that a release without installers cannot be published.
#
# Usage: scripts/check-installers.sh [repo-root]
# With no argument it checks the repository that holds this script. Exit status: 0 when both scripts exist, 1 when one is
# missing (the message names it), 2 for a bad argument.
set -euo pipefail

usage() {
    echo "Usage: scripts/check-installers.sh [repo-root]" >&2
    exit 2
}

[ "$#" -le 1 ] || usage

default_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
root="${1:-$default_root}"
[ -d "$root" ] || { echo "check-installers: '$root' is not a folder" >&2; exit 2; }

missing=0
for installer in install.sh install.ps1; do
    if [ ! -f "$root/scripts/$installer" ]; then
        echo "::error::scripts/$installer is missing. A release without the install scripts is a bug. See docs/releasing.md." >&2
        missing=1
    fi
done

if [ "$missing" -ne 0 ]; then
    exit 1
fi
echo "check-installers: scripts/install.sh and scripts/install.ps1 are present"
