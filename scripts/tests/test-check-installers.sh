#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir, repo_root and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/check-installers.sh. Each test builds a small repository folder with the scripts it needs.

make_tree() {
    mkdir -p -- "$SCRATCH/tree/scripts"
}

test_check_installers_passes_when_both_installers_exist()
{
    make_tree
    : > "$SCRATCH/tree/scripts/install.sh"
    : > "$SCRATCH/tree/scripts/install.ps1"
    capture bash "$scripts_dir/check-installers.sh" "$SCRATCH/tree"
    assert_status 0
    assert_contains "scripts/install.sh and scripts/install.ps1 are present" "$CAPTURED_OUT"
}

test_check_installers_fails_and_names_the_script_that_is_missing()
{
    make_tree
    : > "$SCRATCH/tree/scripts/install.sh"
    capture bash "$scripts_dir/check-installers.sh" "$SCRATCH/tree"
    assert_status 1
    assert_contains "scripts/install.ps1 is missing" "$CAPTURED_OUT"
    case "$CAPTURED_OUT" in
        *"scripts/install.sh is missing"*) echo "    install.sh is present, so it must not be reported"; exit 1 ;;
    esac
}

test_check_installers_fails_when_both_are_missing()
{
    make_tree
    capture bash "$scripts_dir/check-installers.sh" "$SCRATCH/tree"
    assert_status 1
    assert_contains "scripts/install.sh is missing" "$CAPTURED_OUT"
    assert_contains "scripts/install.ps1 is missing" "$CAPTURED_OUT"
}

test_check_installers_refuses_a_folder_that_does_not_exist()
{
    capture bash "$scripts_dir/check-installers.sh" "$SCRATCH/absent"
    assert_status 2
    assert_contains "is not a folder" "$CAPTURED_OUT"
}

test_check_installers_refuses_two_arguments()
{
    capture bash "$scripts_dir/check-installers.sh" one two
    assert_status 2
    assert_contains "Usage: scripts/check-installers.sh" "$CAPTURED_OUT"
}
