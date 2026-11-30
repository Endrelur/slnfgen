#!/usr/bin/env bash
# Lints the GitHub Actions workflows with a pinned actionlint release, so that CI and a developer machine run the same binary.
#
# The archive is downloaded into a scratch folder and checked against the SHA-256 digest pinned below before it is unpacked.
# Usage: scripts/lint-workflows.sh
set -euo pipefail

readonly ACTIONLINT_VERSION="1.7.12"
readonly ACTIONLINT_ARCHIVE="actionlint_${ACTIONLINT_VERSION}_linux_amd64.tar.gz"
readonly ACTIONLINT_SHA256="8aca8db96f1b94770f1b0d72b6dddcb1ebb8123cb3712530b08cc387b349a3d8"
readonly ACTIONLINT_URL="https://github.com/rhysd/actionlint/releases/download/v${ACTIONLINT_VERSION}/${ACTIONLINT_ARCHIVE}"

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
tools_dir="${TMPDIR:-/tmp}/slnfgen-tools/actionlint-${ACTIONLINT_VERSION}"
actionlint_binary="${tools_dir}/actionlint"

install_actionlint() {
    if [ -x "$actionlint_binary" ]; then
        return 0
    fi

    mkdir -p -- "$tools_dir"
    local archive="${tools_dir}/${ACTIONLINT_ARCHIVE}"
    curl --fail --silent --show-error --location --output "$archive" "$ACTIONLINT_URL"
    echo "${ACTIONLINT_SHA256}  ${archive}" | sha256sum --check --quiet || {
        rm -f -- "$archive"
        echo "lint-workflows: the actionlint archive does not match the pinned SHA-256 digest." >&2
        exit 1
    }
    tar -xzf "$archive" -C "$tools_dir" actionlint
}

install_actionlint
cd "$repo_root"
"$actionlint_binary"
echo "lint-workflows: actionlint ${ACTIONLINT_VERSION} found no problems in .github/workflows."
