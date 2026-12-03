#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir, repo_root and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/fetch-fixtures.sh: the selectors, the purpose and generate fields, and the list-only switch. The tests
# run the list-only switch, which needs no network, and check the pins validation with copies of the pins file.

fetch_tool="$scripts_dir/fetch-fixtures.sh"

# Writes a pins file with the given JSON text into the scratch folder and prints its path.
write_pins() {
    local path="$SCRATCH/pins.json"
    printf '%s\n' "$1" > "$path"
    printf '%s' "$path"
}

# A pins file with four entries: a and d are integration fixtures, b and a are corpus, c is timed only.
SAMPLE_PINS='{
  "a": {"url": "https://github.com/o/a", "commit": "1111111111111111111111111111111111111111", "solution": "a.slnx", "properties": {}, "purposes": ["integration", "corpus", "timing"]},
  "b": {"url": "https://github.com/o/b", "commit": "2222222222222222222222222222222222222222", "solution": "b.slnx", "properties": {}, "purposes": ["corpus"]},
  "c": {"url": "https://github.com/o/c", "commit": "3333333333333333333333333333333333333333", "solution": "c.slnx", "properties": {}, "purposes": ["timing"]},
  "d": {"url": "https://github.com/o/d", "commit": "4444444444444444444444444444444444444444", "solution": "d.slnx", "properties": {}, "purposes": ["integration"]}
}'

list_names() {
    # Runs the list-only switch with the given selector on the sample pins file.
    local pins
    pins="$(write_pins "$SAMPLE_PINS")"
    capture env SLNFGEN_FIXTURES_LIST_ONLY=1 SLNFGEN_FIXTURES_PINS="$pins" SLNFGEN_FIXTURES_DIR="$SCRATCH/checkouts" \
        bash "$fetch_tool" "$1"
    assert_status 0
    printf '%s' "$CAPTURED_OUT" | tr '\n' ' ' | sed 's/ *$//'
}

test_fetch_fixtures_corpus_selector_lists_every_entry_with_the_corpus_purpose()
{
    assert_eq "a b" "$(list_names corpus)"
}

test_fetch_fixtures_integration_selector_lists_only_integration_entries()
{
    assert_eq "a d" "$(list_names integration)"
}

test_fetch_fixtures_timing_selector_lists_only_timed_entries()
{
    assert_eq "a c" "$(list_names timing)"
}

test_fetch_fixtures_all_lists_every_entry_in_file_order()
{
    assert_eq "a b c d" "$(list_names all)"
}

test_fetch_fixtures_named_entry_is_listed_alone()
{
    assert_eq "c" "$(list_names c)"
}

test_fetch_fixtures_list_only_creates_no_folder()
{
    local pins
    pins="$(write_pins "$SAMPLE_PINS")"
    capture env SLNFGEN_FIXTURES_LIST_ONLY=1 SLNFGEN_FIXTURES_PINS="$pins" SLNFGEN_FIXTURES_DIR="$SCRATCH/checkouts" \
        bash "$fetch_tool" all
    assert_status 0
    assert_no_file "$SCRATCH/checkouts"
}

test_fetch_fixtures_refuses_an_unknown_purpose()
{
    local pins
    pins="$(write_pins '{"a": {"url": "https://github.com/o/a", "commit": "1111111111111111111111111111111111111111", "solution": "a.slnx", "properties": {}, "purposes": ["benchmark"]}}')"
    capture env SLNFGEN_FIXTURES_LIST_ONLY=1 SLNFGEN_FIXTURES_PINS="$pins" bash "$fetch_tool" all
    assert_status 1
    assert_contains "purposes" "$CAPTURED_OUT"
}

test_fetch_fixtures_refuses_an_unknown_generate_value()
{
    local pins
    pins="$(write_pins '{"a": {"url": "https://github.com/o/a", "commit": "1111111111111111111111111111111111111111", "solution": "a.slnx", "properties": {}, "purposes": ["corpus"], "generate": "anywhere"}}')"
    capture env SLNFGEN_FIXTURES_LIST_ONLY=1 SLNFGEN_FIXTURES_PINS="$pins" bash "$fetch_tool" all
    assert_status 1
    assert_contains "generate" "$CAPTURED_OUT"
}

test_fetch_fixtures_refuses_a_selector_that_is_not_a_name_or_purpose()
{
    local pins
    pins="$(write_pins "$SAMPLE_PINS")"
    capture env SLNFGEN_FIXTURES_LIST_ONLY=1 SLNFGEN_FIXTURES_PINS="$pins" bash "$fetch_tool" nosuch
    assert_status 2
}

test_fetch_fixtures_real_pins_hold_thirty_corpus_entries_and_five_integration_entries()
{
    capture env SLNFGEN_FIXTURES_LIST_ONLY=1 bash "$fetch_tool" corpus
    assert_status 0
    assert_eq "30" "$(printf '%s\n' "$CAPTURED_OUT" | wc -l | tr -d ' ')"
    capture env SLNFGEN_FIXTURES_LIST_ONLY=1 bash "$fetch_tool" integration
    assert_status 0
    assert_eq "aspnetcore roslyn sdk" "$(printf '%s\n' "$CAPTURED_OUT" | sort | tr '\n' ' ' | sed 's/ *$//')"
}
