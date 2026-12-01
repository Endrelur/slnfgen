#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir, repo_root and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/publish-release.sh that do not publish: the argument checks run before dotnet is called. A real
# publish is run by the release workflow and by hand (docs/releasing.md).

test_publish_release_refuses_an_unknown_runtime_identifier()
{
    capture bash "$scripts_dir/publish-release.sh" linux-arm64 "$SCRATCH/out"
    assert_status 1
    assert_contains "unknown runtime identifier 'linux-arm64'" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/out"
}

test_publish_release_refuses_a_folder_that_has_files()
{
    mkdir -p -- "$SCRATCH/out"
    printf 'old' > "$SCRATCH/out/slnfgen"
    capture bash "$scripts_dir/publish-release.sh" linux-x64 "$SCRATCH/out"
    assert_status 1
    assert_contains "exists and is not empty" "$CAPTURED_OUT"
    assert_eq "old" "$(cat "$SCRATCH/out/slnfgen")"
}

test_publish_release_needs_two_arguments()
{
    capture bash "$scripts_dir/publish-release.sh" linux-x64
    assert_status 2
    assert_contains "Usage: scripts/publish-release.sh <rid> <out-dir>" "$CAPTURED_OUT"
}
