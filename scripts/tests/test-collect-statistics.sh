#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir and SCRATCH are set by lib.sh and run.sh.
# Runs the Python tests of scripts/collect-statistics.py. Each test here runs one TestCase class of
# scripts/tests/test_collect_statistics.py, so that run.sh reports each group on its own line. The collector runs against a
# fake slnfgen, a fake oracle and a fake dotnet, so no network and no dotnet are needed.

run_collect_statistics_tests() {
    capture python3 "$scripts_dir/tests/test_collect_statistics.py" "$1"
    assert_status 0
}

test_collect_statistics_collector_core()
{
    run_collect_statistics_tests CollectorTests
}

test_collect_statistics_timing()
{
    run_collect_statistics_tests CollectorTimingTests
}

test_collect_statistics_cache()
{
    run_collect_statistics_tests CacheTests
}

test_collect_statistics_truth()
{
    run_collect_statistics_tests TruthTests
}

test_collect_statistics_classify()
{
    run_collect_statistics_tests ClassifyTests
}

test_collect_statistics_explain()
{
    run_collect_statistics_tests ExplainTests
}

test_collect_statistics_parse()
{
    run_collect_statistics_tests ParseTests
}

test_collect_statistics_paths()
{
    run_collect_statistics_tests PathTests
}

test_collect_statistics_verify()
{
    run_collect_statistics_tests VerifyTests
}

test_collect_statistics_verify_timing()
{
    run_collect_statistics_tests VerifyTimingTests
}

test_collect_statistics_sandbox()
{
    run_collect_statistics_tests SandboxTests
}

test_collect_statistics_verify_cache()
{
    run_collect_statistics_tests VerifyCacheTests
}

test_collect_statistics_verify_rule()
{
    run_collect_statistics_tests VerifyTimingRuleTests
}

test_collect_statistics_sdk_fallback()
{
    run_collect_statistics_tests SdkFallbackTests
}

test_collect_statistics_options()
{
    run_collect_statistics_tests DocumentedOptionsTests
}

test_collect_statistics_evidence_runs()
{
    run_collect_statistics_tests EvidenceRunTests
}

test_collect_statistics_evidence_rule()
{
    run_collect_statistics_tests EvidenceRuleTests
}
