#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir, repo_root and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/smoke-test.sh. The executable is a fake shell script, so the checks are exercised without a build.
# The success path uses a fake that writes the filter the real tool would write for the sample.

# Writes a fake executable. Its behaviour is chosen by the environment variables FAKE_VERSION, FAKE_HELP_STATUS,
# FAKE_OMIT_CORE and FAKE_CHECK_STATUS, which the tests set.
write_fake_executable() {
    local path="$1"
    cat > "$path" <<'SH'
#!/usr/bin/env bash
case "$1" in
    --version)
        echo "${FAKE_VERSION:-0.1.0}"
        ;;
    --help)
        echo "USAGE: fake"
        exit "${FAKE_HELP_STATUS:-0}"
        ;;
    generate)
        if [ "${2:-}" = "--check" ] || [ "${3:-}" = "--check" ]; then
            echo "Unchanged"
            exit "${FAKE_CHECK_STATUS:-0}"
        fi
        {
            echo '{'
            echo '  "projects": ['
            echo '    "src\\App\\App.csproj",'
            if [ "${FAKE_OMIT_CORE:-0}" != 1 ]; then
                echo '    "src\\Core\\Core.csproj"'
            fi
            echo '  ]'
            echo '}'
        } > app.slnf
        echo "Written"
        ;;
    *)
        exit 2
        ;;
esac
SH
    chmod 0755 "$path"
}

# Runs the smoke test with a folder for its temporary files, so that a test can see whether it removed the sample.
run_smoke() {
    local tmp_root="$SCRATCH/tmp"
    mkdir -p -- "$tmp_root"
    capture env TMPDIR="$tmp_root" bash "$scripts_dir/smoke-test.sh" "$@"
}

test_smoke_test_passes_with_a_tool_that_writes_both_projects()
{
    write_fake_executable "$SCRATCH/slnfgen"
    run_smoke "$SCRATCH/slnfgen" 0.1.0
    assert_status 0
    assert_contains "all checks passed for 0.1.0" "$CAPTURED_OUT"
    local leftovers
    leftovers="$(find "$SCRATCH/tmp" -name 'slnfgen-smoke.*' | wc -l | tr -d ' ')"
    assert_eq "0" "$leftovers"
}

test_smoke_test_accepts_a_relative_path_to_the_executable()
{
    write_fake_executable "$SCRATCH/slnfgen"
    cd -- "$SCRATCH" || return 1
    run_smoke ./slnfgen 0.1.0
    assert_status 0
}

test_smoke_test_fails_when_the_version_differs_from_the_expected_one()
{
    write_fake_executable "$SCRATCH/slnfgen"
    FAKE_VERSION=0.2.0 run_smoke "$SCRATCH/slnfgen" 0.1.0
    assert_status 1
    assert_contains "printed '0.2.0', expected '0.1.0'" "$CAPTURED_OUT"
}

test_smoke_test_fails_when_the_version_has_extra_text()
{
    write_fake_executable "$SCRATCH/slnfgen"
    FAKE_VERSION="slnfgen 0.1.0" run_smoke "$SCRATCH/slnfgen" 0.1.0
    assert_status 1
    assert_contains "expected '0.1.0'" "$CAPTURED_OUT"
}

test_smoke_test_fails_when_help_does_not_exit_zero()
{
    write_fake_executable "$SCRATCH/slnfgen"
    FAKE_HELP_STATUS=3 run_smoke "$SCRATCH/slnfgen" 0.1.0
    assert_status 1
    assert_contains "--help exited with 3" "$CAPTURED_OUT"
}

test_smoke_test_fails_when_the_filter_lacks_one_project()
{
    write_fake_executable "$SCRATCH/slnfgen"
    FAKE_OMIT_CORE=1 run_smoke "$SCRATCH/slnfgen" 0.1.0
    assert_status 1
    assert_contains "does not list Core.csproj" "$CAPTURED_OUT"
}

test_smoke_test_fails_when_check_reports_drift()
{
    write_fake_executable "$SCRATCH/slnfgen"
    FAKE_CHECK_STATUS=1 run_smoke "$SCRATCH/slnfgen" 0.1.0
    assert_status 1
    assert_contains "generate --check exited with 1" "$CAPTURED_OUT"
}

test_smoke_test_fails_when_there_is_no_executable()
{
    run_smoke "$SCRATCH/missing" 0.1.0
    assert_status 1
    assert_contains "no file at" "$CAPTURED_OUT"
}

test_smoke_test_refuses_an_expected_version_that_is_not_semver()
{
    write_fake_executable "$SCRATCH/slnfgen"
    run_smoke "$SCRATCH/slnfgen" 'v0.1.0'
    assert_status 1
    assert_contains "is not X.Y.Z" "$CAPTURED_OUT"
}

test_smoke_test_needs_two_arguments()
{
    capture bash "$scripts_dir/smoke-test.sh" "$SCRATCH/slnfgen"
    assert_status 2
}
