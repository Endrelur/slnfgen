#!/usr/bin/env bash
# End-to-end check of the install scripts and `slnfgen update` through a real HTTP feed on 127.0.0.1. For this machine's
# platform it publishes the executable as 0.1.0 and as 0.2.0, packages both the way the release workflow does, serves the
# release tree, installs 0.1.0 with the platform's installer, and runs the update against the server. It prints every
# command with its output, so that a run can be pasted into a report.
#
# It runs on Linux (linux-x64), macOS (osx-arm64) and Windows under Git Bash (win-x64). On Linux and macOS the installer
# is install.sh, run with sh as the one-line install runs it. On Windows it is install.ps1, run under Windows PowerShell 5.1
# and under PowerShell 7, and the update is also checked while another process holds the executable open.
#
# Not run by scripts/tests/run.sh: two publishes need the dotnet SDK and take minutes. The install-e2e job of CI runs it,
# and it can be run by hand from the repository root:
#   scripts/tests/e2e-update.sh
# Needs dotnet, Python 3 (python3, or python on Windows), tar and gzip, and sha256sum or shasum. On Windows it also needs zip,
# powershell and pwsh. macOS needs GNU tar and GNU touch (docs/releasing.md). It works only in a new temporary folder, which
# is removed at the end.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
work="$(mktemp -d "${TMPDIR:-/tmp}/slnfgen-e2e-update.XXXXXX")"
# shellcheck source=scripts/tests/site-lib.sh
source "$repo_root/scripts/tests/site-lib.sh"

checks=0
last_status=0
last_output=""
is_windows=no
rid=""
executable_name=""
archive_extension=""
slnfgen=""
install_dir=""
holder_pid=""
ready_file=""

cleanup() {
    stop_holder
    stop_site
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

# Prints a path the way Windows programs see it, so that a message that contains the path can be matched.
native_path() {
    if [ "$is_windows" = yes ] && command -v cygpath > /dev/null 2>&1; then
        cygpath -w "$1"
    else
        printf '%s' "$1"
    fi
}

# Runs a command, prints the command and its output with the exit status, and keeps both for the checks below. A stack
# trace in the output always fails the run, because the command must report errors as messages.
run_command() {
    echo
    echo "\$ $*"
    set +e
    last_output="$("$@" 2>&1)"
    last_status=$?
    set -e
    printf '%s\n' "$last_output"
    echo "[exit $last_status]"
    checks=$((checks + 1))
    case "$last_output" in
        *"   at "* | *"Unhandled exception"* | *"Unexpected"*) fail "the output has a stack trace or an unexpected error" ;;
    esac
}

# Runs a command and fails unless its exit status is the expected one.
run_expect() {
    local expected_status="$1"
    shift
    run_command "$@"
    [ "$last_status" -eq "$expected_status" ] || fail "expected exit $expected_status, got $last_status"
}

expect_output() {
    case "$last_output" in
        *"$1"*) ;;
        *) fail "expected the output to contain: $1" ;;
    esac
}

# Checks the whole output, ignoring carriage returns, which a Windows console adds.
expect_exact_output() {
    local text
    text="$(printf '%s' "$last_output" | tr -d '\r')"
    [ "$text" = "$1" ] || fail "expected the output to be exactly [$1], got [$text]"
}

detect_platform() {
    case "$(uname -s)" in
        Linux)
            [ "$(uname -m)" = x86_64 ] || fail "this run needs an x86_64 Linux runner, found $(uname -m)"
            rid=linux-x64
            executable_name=slnfgen
            archive_extension=tar.gz
            ;;
        Darwin)
            [ "$(uname -m)" = arm64 ] || fail "this run needs an arm64 Mac, found $(uname -m)"
            rid=osx-arm64
            executable_name=slnfgen
            archive_extension=tar.gz
            ;;
        MINGW* | MSYS* | CYGWIN*)
            is_windows=yes
            rid=win-x64
            executable_name=slnfgen.exe
            archive_extension=zip
            ;;
        *)
            fail "unsupported system $(uname -s)"
            ;;
    esac
}

require_tools() {
    local tool
    for tool in dotnet tar gzip; do
        command -v "$tool" > /dev/null 2>&1 || fail "$tool is not on PATH"
    done
    if [ "$is_windows" = yes ]; then
        for tool in zip powershell pwsh; do
            command -v "$tool" > /dev/null 2>&1 || fail "$tool is not on PATH"
        done
    fi
    find_python || fail "no Python 3 interpreter"
    if ! command -v sha256sum > /dev/null 2>&1 && ! command -v shasum > /dev/null 2>&1; then
        fail "neither sha256sum nor shasum is installed"
    fi
}

# Publishes the two versions, packages them into the release tree and writes SHA256SUMS, as the release workflow does.
build_release_tree() {
    step "Publishing 0.1.0 and 0.2.0 for $rid"
    run_expect 0 "$repo_root/scripts/publish-release.sh" "$rid" "$work/publish/0.1.0" 0.1.0
    run_expect 0 "$repo_root/scripts/publish-release.sh" "$rid" "$work/publish/0.2.0" 0.2.0
    run_expect 0 "$work/publish/0.1.0/$executable_name" --version
    expect_exact_output 0.1.0
    run_expect 0 "$work/publish/0.2.0/$executable_name" --version
    expect_exact_output 0.2.0

    step "Packaging the release tree"
    local version
    for version in 0.1.0 0.2.0; do
        run_expect 0 "$repo_root/scripts/package-release.sh" "$version" "$rid" "$work/publish/$version" "$work/site/download/v$version"
        run_expect 0 "$repo_root/scripts/write-checksums.sh" "$work/site/download/v$version"
    done
    publish_latest "$work/site" 0.2.0
    run_expect 0 cat "$work/site/latest/download/SHA256SUMS"
}

start_release_server() {
    step "Serving the release tree on 127.0.0.1"
    start_site "$work/site" || fail "the local server did not start"
    echo "serving $work/site at $site_base"
}

# Installs 0.1.0 with the platform's installer. On Windows the installer runs under both PowerShell editions, so the second
# run also replaces an install that the first run made.
install_first_version() {
    step "Installing 0.1.0 with the platform installer"
    export SLNFGEN_RELEASE_BASE_URL="$site_base"
    install_dir="$work/install"
    if [ "$is_windows" = yes ]; then
        local installer
        installer="$(native_path "$repo_root/scripts/install.ps1")"
        run_expect 0 powershell -NoProfile -ExecutionPolicy Bypass -File "$installer" -Version 0.1.0 -Dir "$(native_path "$install_dir")"
        expect_output "Installed slnfgen 0.1.0"
        run_expect 0 pwsh -NoProfile -ExecutionPolicy Bypass -File "$installer" -Version 0.1.0 -Dir "$(native_path "$install_dir")"
        expect_output "Installed slnfgen 0.1.0"
    else
        run_expect 0 sh "$repo_root/scripts/install.sh" --version 0.1.0 --dir "$install_dir"
        expect_output "Installed slnfgen 0.1.0 to "
    fi
    slnfgen="$install_dir/$executable_name"
    run_expect 0 "$slnfgen" --version
    expect_exact_output 0.1.0
}

check_update_feed() {
    step "Update check, then the update to the latest release"
    run_expect 1 "$slnfgen" update --check
    expect_output "slnfgen 0.1.0 -> 0.2.0 available. Run 'slnfgen update' to install it."
    run_expect 0 "$slnfgen" update
    expect_output "Updated slnfgen 0.1.0 -> 0.2.0 ("
    run_expect 0 "$slnfgen" --version
    expect_exact_output 0.2.0
    [ -x "$slnfgen" ] || fail "the updated file is not executable"
    run_expect 0 "$slnfgen" update
    expect_output "slnfgen 0.2.0 is up to date."
}

# The latest release is made older than the installed one, as a mirror that lags behind would do. A plain update must not
# downgrade: it reports up to date, exits 0, and the installed file stays byte-identical. The latest release is then
# restored, so that the later checks see 0.2.0 as the latest again.
check_implicit_downgrade_is_refused() {
    step "A latest release older than the installed one: update reports up to date and changes nothing"
    publish_latest "$work/site" 0.1.0
    local before after
    before="$(digest_of "$slnfgen")"
    run_expect 0 "$slnfgen" update
    expect_output "slnfgen 0.2.0 is up to date."
    after="$(digest_of "$slnfgen")"
    [ "$before" = "$after" ] || fail "the installed file changed after an update to an older latest release"
    echo "installed file sha256 before and after the refused downgrade: $after"
    run_expect 0 "$slnfgen" update --check
    expect_output "slnfgen 0.2.0 is up to date."
    publish_latest "$work/site" 0.2.0
    run_expect 0 "$slnfgen" update
    expect_output "slnfgen 0.2.0 is up to date."
}

# Stops the lock holder of check_update_while_locked, if it still runs. On Windows the PID of a native process is found in
# /proc, and taskkill ends the process itself.
stop_holder() {
    if [ -n "$holder_pid" ]; then
        local winpid
        winpid="$(cat "/proc/$holder_pid/winpid" 2> /dev/null || true)"
        if [ -n "$winpid" ]; then
            taskkill //F //PID "$winpid" > /dev/null 2>&1 || true
        fi
        kill "$holder_pid" 2> /dev/null || true
        wait "$holder_pid" 2> /dev/null || true
        holder_pid=""
    fi
}

# Windows only. The holder opens the executable without the share-delete flag, which keeps the update's rename from
# succeeding while the handle is open. Two outcomes are clean: the update fails with exit 6 and the installed file is
# unchanged, or the update succeeds. Anything else fails the run. The output says which outcome happened.
check_update_while_locked() {
    step "The update while another process holds the executable open (Windows only)"
    ready_file="$work/lock-ready"
    local before
    before="$(digest_of "$slnfgen")"
    # shellcheck disable=SC2016  # the quoted text is PowerShell; its $env: names must reach powershell unexpanded.
    HOLD_PATH="$(native_path "$slnfgen")" HOLD_READY="$(native_path "$ready_file")" \
        powershell -NoProfile -NonInteractive -Command \
        '$stream = [System.IO.File]::Open($env:HOLD_PATH, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read); Set-Content -LiteralPath $env:HOLD_READY -Value locked; Start-Sleep -Seconds 300; $stream.Close()' \
        > "$work/holder.log" 2>&1 &
    holder_pid=$!
    local waited=0
    while [ ! -f "$ready_file" ] && [ "$waited" -lt 60 ]; do
        sleep 1
        waited=$((waited + 1))
    done
    [ -f "$ready_file" ] || fail "the lock holder did not start; its log: $(cat "$work/holder.log")"

    run_command "$slnfgen" update --version 0.1.0
    if [ "$last_status" -eq 6 ]; then
        expect_output "could not be accessed"
        stop_holder
        [ "$before" = "$(digest_of "$slnfgen")" ] || fail "the locked executable changed after the failed update"
        echo "outcome: the update failed cleanly with exit 6, and the installed file is unchanged (sha256 $before)"
    elif [ "$last_status" -eq 0 ]; then
        stop_holder
        echo "outcome: the update replaced the locked executable and reported success; restoring 0.2.0"
        run_expect 0 "$slnfgen" update --version 0.2.0
        expect_output "Updated slnfgen 0.1.0 -> 0.2.0 ("
    else
        stop_holder
        fail "the update while locked exited with $last_status, expected 0 or 6"
    fi
    run_expect 0 "$slnfgen" --version
    expect_exact_output 0.2.0
    rm -f -- "$ready_file"
    sleep 2
}

check_downgrade_and_tampering() {
    step "Downgrade on request, then an update that fails its checksum"
    run_expect 0 "$slnfgen" update --version 0.1.0
    expect_output "Downgraded slnfgen 0.2.0 -> 0.1.0 ("
    local archive_path="$work/site/download/v0.2.0/slnfgen-0.2.0-$rid.$archive_extension"
    cp -- "$archive_path" "$work/pristine-0.2.0"
    printf '\377' | dd of="$archive_path" bs=1 seek=100 conv=notrunc 2> /dev/null
    local before after
    before="$(digest_of "$slnfgen")"
    run_expect 6 "$slnfgen" update --version 0.2.0
    expect_output "does not match its SHA-256 digest"
    after="$(digest_of "$slnfgen")"
    [ "$before" = "$after" ] || fail "the installed file changed after a failed checksum"
    echo "installed file sha256 before and after the failed update: $after"
    cp -- "$work/pristine-0.2.0" "$archive_path"

    step "Update to the latest release after the archive is restored"
    local aside_before aside_after
    aside_before="$(aside_digest)"
    run_expect 0 "$slnfgen" update
    expect_output "Updated slnfgen 0.1.0 -> 0.2.0 ("
    if [ "$is_windows" = yes ] && [ -n "$aside_before" ]; then
        # The file left by the previous update is removed or replaced by this one: the next update cleans up the last.
        aside_after="$(aside_digest)"
        [ "$aside_before" != "$aside_after" ] || fail "the $executable_name.old left by the previous update was not removed or replaced"
        echo "stale $executable_name.old replaced: sha256 $aside_before -> ${aside_after:-removed}"
    fi
}

# Publishes 0.3.0, which is not the latest release, with a program that prints 'not a program' instead of its version. On
# Windows the file is text under the name slnfgen.exe, which Windows cannot start. Both must be refused before the install.
build_broken_release() {
    step "A release whose program does not run (0.3.0, not the latest)"
    local publish="$work/publish/0.3.0/$rid"
    mkdir -p -- "$publish"
    printf '#!/bin/sh\necho "not a program"\n' > "$publish/$executable_name"
    chmod 0755 -- "$publish/$executable_name"
    run_expect 0 "$repo_root/scripts/package-release.sh" 0.3.0 "$rid" "$publish" "$work/site/download/v0.3.0"
    run_expect 0 "$repo_root/scripts/write-checksums.sh" "$work/site/download/v0.3.0"
}

check_broken_program_is_refused() {
    step "An update to a program that does not run exits 6 and leaves the installed file byte-identical"
    local before after
    before="$(digest_of "$slnfgen")"
    run_expect 6 "$slnfgen" update --version 0.3.0
    expect_output "The downloaded program does not run on this machine:"
    if [ "$is_windows" = yes ]; then
        expect_output "could not be started"
    else
        expect_output "it printed 'not a program' instead of 0.3.0."
    fi
    after="$(digest_of "$slnfgen")"
    [ "$before" = "$after" ] || fail "the installed file changed after a program that does not run"
    echo "installed file sha256 before and after the refused update: $after"
    run_expect 0 "$slnfgen" --version
    expect_exact_output 0.2.0
    check_install_folder_holds_only_the_program
}

# The install folder holds the program. On Windows an update renames the running program to $executable_name.old, and the
# next update removes it, so that name is allowed there, and only there. The listing is printed on failure.
check_install_folder_holds_only_the_program() {
    local listing name
    listing="$(ls -A -- "$install_dir")"
    while IFS= read -r name; do
        case "$name" in
            "$executable_name") ;;
            "$executable_name.old")
                [ "$is_windows" = yes ] || fail "the install folder holds files other than $executable_name: [$listing]"
                ;;
            *) fail "the install folder holds files other than $executable_name: [$listing]" ;;
        esac
    done <<< "$listing"
    [ -f "$slnfgen" ] || fail "the install folder does not hold $executable_name: [$listing]"
}

# Prints the digest of the file that a Windows update leaves beside the installed program, or nothing when there is none.
aside_digest() {
    if [ -f "$slnfgen.old" ]; then
        digest_of "$slnfgen.old"
    fi
}

check_failures_with_messages() {
    step "Failures that must exit 6 or 2 with a message"
    run_expect 6 "$slnfgen" update --version 9.9.9
    expect_output "Release 9.9.9 was not found at 127.0.0.1"
    run_expect 2 "$slnfgen" update --version bad
    expect_output "'bad' is not a version"
}

check_dotnet_copy_cannot_update() {
    step "A copy started through the dotnet host cannot update itself"
    run_expect 0 dotnet build "$repo_root/src/SlnfGen.Cli/SlnfGen.Cli.csproj" --configuration Release --output "$work/dll" --nologo
    run_expect 6 dotnet "$work/dll/slnfgen.dll" update
    expect_output "This copy was started with 'dotnet slnfgen.dll'. Update it the way you installed it, or install the release binary."
}

main() {
    detect_platform
    require_tools
    echo "e2e-update: platform $rid, executable $executable_name"
    build_release_tree
    start_release_server
    install_first_version
    check_update_feed
    check_implicit_downgrade_is_refused
    if [ "$is_windows" = yes ]; then
        check_update_while_locked
    fi
    check_downgrade_and_tampering
    build_broken_release
    check_broken_program_is_refused
    check_failures_with_messages
    check_dotnet_copy_cannot_update

    step "Result"
    echo "e2e-update: $checks checks passed on $rid"
}

main "$@"
