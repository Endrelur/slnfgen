#!/usr/bin/env bash
# Assertion helpers for the script tests. run.sh runs each test in its own subshell with an empty scratch folder in
# SCRATCH. An assertion that fails prints what was expected and what was found, then ends the subshell with status 1.
# shellcheck disable=SC2034  # CAPTURED_OUT, CAPTURED_STATUS and the folders are read by the test files that source this file.

# The folders that the tests run the scripts from.
scripts_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
repo_root="$(cd "$scripts_dir/.." && pwd)"

# Runs a command and keeps its combined output and exit status for the assertions below.
capture() {
    CAPTURED_OUT="$("$@" 2>&1)"
    CAPTURED_STATUS=$?
}

assert_status() {
    local expected="$1"
    if [ "$CAPTURED_STATUS" -ne "$expected" ]; then
        echo "    expected exit $expected, got $CAPTURED_STATUS"
        echo "    output: $CAPTURED_OUT"
        exit 1
    fi
}

assert_eq() {
    local expected="$1"
    local actual="$2"
    if [ "$expected" != "$actual" ]; then
        echo "    expected: [$expected]"
        echo "    actual:   [$actual]"
        exit 1
    fi
}

assert_contains() {
    local needle="$1"
    local haystack="$2"
    case "$haystack" in
        *"$needle"*) ;;
        *)
            echo "    expected to contain: [$needle]"
            echo "    actual: [$haystack]"
            exit 1
            ;;
    esac
}

assert_file() {
    if [ ! -f "$1" ]; then
        echo "    expected file: $1"
        exit 1
    fi
}

assert_no_file() {
    if [ -e "$1" ]; then
        echo "    file must not exist: $1"
        exit 1
    fi
}
