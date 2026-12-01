#!/usr/bin/env bash
# End-to-end check of `slnfgen update` through the real HTTP feed. It publishes the linux-x64 binary as 0.1.0 and as 0.2.0,
# packages both, writes SHA256SUMS, serves the release tree on 127.0.0.1, installs 0.1.0, and runs the update against it.
# It prints every command with its output, so the run can be pasted into a report.
#
# Not run by scripts/tests/run.sh: two publishes need the dotnet SDK and take minutes. Run it by hand before a release:
#   scripts/tests/e2e-update.sh
# Needs dotnet, python3, GNU tar and gzip, and sha256sum or shasum. It works only in a new temporary folder, which is
# removed at the end.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
work="$(mktemp -d "${TMPDIR:-/tmp}/slnfgen-e2e-update.XXXXXX")"
server_pid=""
checks=0
last_output=""

cleanup() {
    if [ -n "$server_pid" ]; then
        kill "$server_pid" 2> /dev/null || true
        wait "$server_pid" 2> /dev/null || true
    fi
    rm -rf -- "$work"
}
trap cleanup EXIT

fail() {
    echo "e2e-update: FAIL: $*" >&2
    exit 1
}

step() {
    echo
    echo "== $*"
}

# Runs a command, prints the command and its output, and fails unless the exit status is the expected one. A stack trace in
# the output always fails the run, because the command must report errors as messages.
run_expect() {
    local expected_status="$1"
    shift
    echo
    echo "\$ $*"
    local status=0
    set +e
    last_output="$("$@" 2>&1)"
    status=$?
    set -e
    printf '%s\n' "$last_output"
    echo "[exit $status]"
    checks=$((checks + 1))
    [ "$status" -eq "$expected_status" ] || fail "expected exit $expected_status, got $status"
    case "$last_output" in
        *"   at "* | *"Unhandled exception"* | *"Unexpected"*) fail "the output has a stack trace or an unexpected error" ;;
    esac
}

expect_output() {
    case "$last_output" in
        *"$1"*) ;;
        *) fail "expected the output to contain: $1" ;;
    esac
}

expect_no_output() {
    case "$last_output" in
        *"$1"*) fail "the output must not contain: $1" ;;
        *) ;;
    esac
}

require_tools() {
    local tool
    for tool in dotnet python3 tar gzip; do
        command -v "$tool" > /dev/null 2>&1 || fail "$tool is not on PATH"
    done
}

# Prints the SHA-256 digest of a file, with whichever tool the system has.
digest_of() {
    if command -v sha256sum > /dev/null 2>&1; then
        sha256sum -- "$1" | cut -d ' ' -f 1
    else
        shasum -a 256 -- "$1" | cut -d ' ' -f 1
    fi
}

# Publishes the two versions, packages them into the release tree and writes SHA256SUMS like the release workflow.
build_release_tree() {
    step "Publishing 0.1.0 and 0.2.0 for linux-x64"
    "$repo_root/scripts/publish-release.sh" linux-x64 "$work/publish/0.1.0"
    "$repo_root/scripts/publish-release.sh" linux-x64 "$work/publish/0.2.0" 0.2.0
    run_expect 0 "$work/publish/0.1.0/slnfgen" --version
    expect_output "0.1.0"
    run_expect 0 "$work/publish/0.2.0/slnfgen" --version
    expect_output "0.2.0"

    step "Packaging the release tree"
    "$repo_root/scripts/package-release.sh" 0.1.0 linux-x64 "$work/publish/0.1.0" "$work/site/download/v0.1.0"
    "$repo_root/scripts/package-release.sh" 0.2.0 linux-x64 "$work/publish/0.2.0" "$work/site/download/v0.2.0"
    "$repo_root/scripts/write-checksums.sh" "$work/site/download/v0.1.0"
    "$repo_root/scripts/write-checksums.sh" "$work/site/download/v0.2.0"
    mkdir -p -- "$work/site/latest/download"
    cp -- "$work/site/download/v0.2.0/"* "$work/site/latest/download/"
}

start_server() {
    step "Serving the release tree on 127.0.0.1"
    port="$(python3 -c 'import socket; s = socket.socket(); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1]); s.close()')"
    (cd -- "$work/site" && exec python3 -m http.server --bind 127.0.0.1 "$port") > "$work/server.log" 2>&1 &
    server_pid=$!
    local ready=0
    for _ in $(seq 1 50); do
        if python3 -c 'import sys, urllib.request; urllib.request.urlopen(sys.argv[1], timeout=2)' \
            "http://127.0.0.1:$port/latest/download/SHA256SUMS" 2> /dev/null; then
            ready=1
            break
        fi
        sleep 0.2
    done
    [ "$ready" -eq 1 ] || fail "the local server did not answer on port $port"
    echo "serving $work/site at http://127.0.0.1:$port"
}

main() {
    require_tools
    build_release_tree
    start_server

    local slnfgen="$work/install/slnfgen"
    local port_base="http://127.0.0.1:$port"
    mkdir -p -- "$work/install"
    tar -xzf "$work/site/download/v0.1.0/slnfgen-0.1.0-linux-x64.tar.gz" -C "$work/install" slnfgen
    export SLNFGEN_RELEASE_BASE_URL="$port_base"

    step "Installed 0.1.0, updating to the latest release"
    run_expect 1 "$slnfgen" update --check
    expect_output "slnfgen 0.1.0 -> 0.2.0 available. Run 'slnfgen update' to install it."
    run_expect 0 "$slnfgen" update
    expect_output "Updated slnfgen 0.1.0 -> 0.2.0 ($slnfgen)."
    run_expect 0 "$slnfgen" --version
    expect_output "0.2.0"
    [ -x "$slnfgen" ] || fail "the updated file is not executable"
    run_expect 0 "$slnfgen" update
    expect_output "slnfgen 0.2.0 is up to date."

    step "Downgrade on request, then an update that fails its checksum"
    run_expect 0 "$slnfgen" update --version 0.1.0
    expect_output "Downgraded slnfgen 0.2.0 -> 0.1.0 ($slnfgen)."
    cp -- "$work/site/download/v0.2.0/slnfgen-0.2.0-linux-x64.tar.gz" "$work/pristine-0.2.0.tar.gz"
    printf '\377' | dd of="$work/site/download/v0.2.0/slnfgen-0.2.0-linux-x64.tar.gz" bs=1 seek=100 conv=notrunc 2> /dev/null
    local before after
    before="$(digest_of "$slnfgen")"
    run_expect 6 "$slnfgen" update --version 0.2.0
    expect_output "does not match its SHA-256 digest"
    after="$(digest_of "$slnfgen")"
    [ "$before" = "$after" ] || fail "the installed file changed after a failed checksum"
    echo "installed file sha256 before and after the failed update: $after"
    cp -- "$work/pristine-0.2.0.tar.gz" "$work/site/download/v0.2.0/slnfgen-0.2.0-linux-x64.tar.gz"

    step "Update to the latest release after the archive is restored"
    run_expect 0 "$slnfgen" update
    expect_output "Updated slnfgen 0.1.0 -> 0.2.0 ($slnfgen)."

    step "Failures that must exit 6 with a message"
    run_expect 6 "$slnfgen" update --version 9.9.9
    expect_output "Release 9.9.9 was not found at 127.0.0.1"
    run_expect 2 "$slnfgen" update --version bad
    expect_output "'bad' is not a version"

    step "A copy started through the dotnet host cannot update itself"
    dotnet build "$repo_root/src/SlnfGen.Cli/SlnfGen.Cli.csproj" --configuration Release --output "$work/dll" --nologo > /dev/null
    run_expect 6 dotnet "$work/dll/slnfgen.dll" update
    expect_output "This copy was started with 'dotnet slnfgen.dll'. Update it the way you installed it, or install the release binary."

    step "Result"
    echo "e2e-update: $checks checks passed"
}

main "$@"
