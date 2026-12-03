#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir and SCRATCH are set by lib.sh and run.sh.
# Runs the Python tests of scripts/render-statistics.py. Each test here runs one TestCase class of
# scripts/tests/test_render_statistics.py, so that run.sh reports each group on its own line.

run_statistics_tests() {
    capture python3 "$scripts_dir/tests/test_render_statistics.py" "$1"
    assert_status 0
}

test_statistics_validation_refusals()
{
    run_statistics_tests ValidationTests
}

test_statistics_svg_charts()
{
    run_statistics_tests SvgTests
}

test_statistics_marker_blocks()
{
    run_statistics_tests MarkerTests
}

test_statistics_check_exit_codes()
{
    run_statistics_tests CheckTests
}

test_statistics_determinism()
{
    run_statistics_tests DeterminismTests
}

test_statistics_round_trip_from_the_collector()
{
    run_statistics_tests RoundTripTests
}
