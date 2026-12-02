#!/usr/bin/env bash
# Runs every script test: each scripts/tests/test-*.sh file defines functions named test_*. Each function runs in its own
# subshell with an empty scratch folder in SCRATCH, which is removed afterwards. A test that runs longer than the time limit
# (60 seconds unless SCRIPT_TEST_TIMEOUT says otherwise) is stopped with its process group, and it fails with its name. A
# test that exits with status 77 is skipped (it prints why first) and counts neither as passed nor as failed. The exit
# status is 0 only when no test fails.
# Usage: scripts/tests/run.sh
set -uo pipefail
# Job control gives each test its own process group, so that a timeout also ends the servers that the test started.
set -m

tests_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
scratch_root="$(mktemp -d "${TMPDIR:-/tmp}/slnfgen-scripts-tests.XXXXXX")"
test_timeout="${SCRIPT_TEST_TIMEOUT:-60}"
trap 'rm -rf -- "$scratch_root"' EXIT

# shellcheck source=scripts/tests/lib.sh
source "$tests_dir/lib.sh"

passed=0
failed=0
skipped=0

# Runs one test function in its scratch folder. A watcher stops the test's process group when the time limit passes, and
# leaves a marker in the scratch root, so that a timeout is reported as a timeout and not as an ordinary failure.
run_test() {
    local test_name="$1"
    local pid
    local watcher
    local status=0
    (
        cd "$SCRATCH" && "$test_name"
    ) < /dev/null &
    pid=$!
    (
        sleep "$test_timeout"
        touch "$scratch_root/$test_name.timed-out"
        kill -TERM -- "-$pid" 2> /dev/null
        sleep 2
        kill -KILL -- "-$pid" 2> /dev/null
    ) < /dev/null > /dev/null 2>&1 &
    watcher=$!
    wait "$pid" || status=$?
    kill -KILL -- "-$watcher" 2> /dev/null || true
    wait "$watcher" 2> /dev/null || true
    if [ -e "$scratch_root/$test_name.timed-out" ]; then
        echo "    timed out after $test_timeout seconds: the test was stopped"
        return 1
    fi
    return "$status"
}

for test_file in "$tests_dir"/test-*.sh; do
    # shellcheck source=/dev/null
    source "$test_file"
    for test_name in $(compgen -A function | grep '^test_' | sort); do
        SCRATCH="$scratch_root/$test_name"
        mkdir -p -- "$SCRATCH"
        test_status=0
        run_test "$test_name" || test_status=$?
        if [ "$test_status" -eq 0 ]; then
            passed=$((passed + 1))
            echo "ok    $(basename "$test_file") $test_name"
        elif [ "$test_status" -eq 77 ]; then
            skipped=$((skipped + 1))
            echo "skip  $(basename "$test_file") $test_name"
        else
            failed=$((failed + 1))
            echo "FAIL  $(basename "$test_file") $test_name"
        fi
        rm -rf -- "$SCRATCH"
        unset -f "$test_name"
    done
done

echo "script tests: $passed passed, $failed failed, $skipped skipped"
[ "$failed" -eq 0 ]
