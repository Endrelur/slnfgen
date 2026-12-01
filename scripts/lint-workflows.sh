#!/usr/bin/env bash
# Lints the GitHub Actions workflows with a pinned actionlint release, so that CI and a developer machine run the same binary.
#
# The release archive is checked against its pinned SHA-256 digest when it is downloaded, and the unpacked binary is
# checked against its own pinned digest on every run, so a binary that was changed after installation is never run.
# The binary lives in a per-user folder that only its owner can read and write.
# Usage: scripts/lint-workflows.sh
set -euo pipefail

readonly ACTIONLINT_VERSION="1.7.12"
readonly ACTIONLINT_ARCHIVE="actionlint_${ACTIONLINT_VERSION}_linux_amd64.tar.gz"
readonly ACTIONLINT_ARCHIVE_SHA256="8aca8db96f1b94770f1b0d72b6dddcb1ebb8123cb3712530b08cc387b349a3d8"
readonly ACTIONLINT_BINARY_SHA256="c872d6db8c6bf83a8eaa704fc93999f027d55dffbc63b8a6abdccb47df5f4cd4"
readonly ACTIONLINT_URL="https://github.com/rhysd/actionlint/releases/download/v${ACTIONLINT_VERSION}/${ACTIONLINT_ARCHIVE}"

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cache_root="${XDG_CACHE_HOME:-$HOME/.cache}/slnfgen/tools"
tools_dir="${cache_root}/actionlint-${ACTIONLINT_VERSION}"
actionlint_binary="${tools_dir}/actionlint"

fail() {
    echo "lint-workflows: $*" >&2
    exit 1
}

# Creates the per-user folder with owner-only permissions, and refuses a folder that someone else owns.
prepare_tools_dir() {
    umask 077
    mkdir -p -- "$cache_root"
    mkdir -p -- "$tools_dir"
    chmod 0700 -- "$cache_root" "$tools_dir"
    [ -O "$tools_dir" ] || fail "$tools_dir is not owned by the current user. Remove it and run again."
}

# Downloads the archive, checks its digest, and unpacks the binary into the folder.
install_actionlint() {
    local archive="${tools_dir}/${ACTIONLINT_ARCHIVE}"
    curl --fail --silent --show-error --location --output "$archive" "$ACTIONLINT_URL"
    echo "${ACTIONLINT_ARCHIVE_SHA256}  ${archive}" | sha256sum --check --quiet || {
        rm -f -- "$archive"
        fail "the actionlint archive does not match the pinned SHA-256 digest."
    }
    tar -xzf "$archive" -C "$tools_dir" actionlint
    rm -f -- "$archive"
    chmod 0700 -- "$actionlint_binary"
}

# Checks the binary against its pinned digest. This runs on every lint, not only after a download, so that a changed
# binary is refused. The folder is not repaired automatically: the user removes the binary and runs again.
verify_actionlint() {
    echo "${ACTIONLINT_BINARY_SHA256}  ${actionlint_binary}" | sha256sum --check --quiet || {
        fail "the cached actionlint at $actionlint_binary does not match the pinned SHA-256 digest. Delete the folder $tools_dir and run again."
    }
}

prepare_tools_dir
if [ ! -e "$actionlint_binary" ]; then
    install_actionlint
fi
verify_actionlint

cd "$repo_root"
"$actionlint_binary"
echo "lint-workflows: actionlint ${ACTIONLINT_VERSION} found no problems in .github/workflows."
