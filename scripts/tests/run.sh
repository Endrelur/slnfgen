#!/usr/bin/env bash
# Runs every script test: each scripts/tests/test-*.sh file defines functions named test_*. Each function runs in its own
# subshell with an empty scratch folder in SCRATCH, which is removed afterwards. The exit status is 0 only when every
# test passes.
# Usage: scripts/tests/run.sh
set -uo pipefail

tests_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
scratch_root="$(mktemp -d "${TMPDIR:-/tmp}/slnfgen-scripts-tests.XXXXXX")"
trap 'rm -rf -- "$scratch_root"' EXIT

# shellcheck source=scripts/tests/lib.sh
source "$tests_dir/lib.sh"

passed=0
failed=0

for test_file in "$tests_dir"/test-*.sh; do
    # shellcheck source=/dev/null
    source "$test_file"
    for test_name in $(compgen -A function | grep '^test_' | sort); do
        SCRATCH="$scratch_root/$test_name"
        mkdir -p -- "$SCRATCH"
        if (
            cd "$SCRATCH" && "$test_name"
        ); then
            passed=$((passed + 1))
            echo "ok    $(basename "$test_file") $test_name"
        else
            failed=$((failed + 1))
            echo "FAIL  $(basename "$test_file") $test_name"
        fi
        rm -rf -- "$SCRATCH"
        unset -f "$test_name"
    done
done

echo "script tests: $passed passed, $failed failed"
[ "$failed" -eq 0 ]
