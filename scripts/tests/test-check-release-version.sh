#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir, repo_root and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/check-release-version.sh. Each test writes its own props file in the scratch folder.

# Writes a props file with the given <Version> lines. Each argument is one <Version> element.
write_props() {
    local path="$1"
    shift
    {
        echo '<Project>'
        echo '    <PropertyGroup>'
        local version
        for version in "$@"; do
            echo "        <Version>$version</Version>"
        done
        echo '    </PropertyGroup>'
        echo '</Project>'
    } > "$path"
}

check_release_version() {
    capture env SLNFGEN_BUILD_PROPS="$SCRATCH/Directory.Build.props" bash "$scripts_dir/check-release-version.sh" "$@"
}

test_check_release_version_accepts_a_matching_tag()
{
    write_props "$SCRATCH/Directory.Build.props" 0.1.0
    check_release_version v0.1.0
    assert_status 0
    assert_eq $'version=0.1.0\nprerelease=false' "$CAPTURED_OUT"
}

test_check_release_version_names_both_values_when_the_tag_differs()
{
    write_props "$SCRATCH/Directory.Build.props" 0.1.0
    check_release_version v0.2.0
    assert_status 1
    assert_contains "0.2.0" "$CAPTURED_OUT"
    assert_contains "0.1.0" "$CAPTURED_OUT"
}

test_check_release_version_rejects_malformed_tags()
{
    write_props "$SCRATCH/Directory.Build.props" 0.1.0
    local tag
    for tag in "0.1.0" "v0.1" "v1.2.3.4" "vx.y.z" "release-0.1.0" "v0.1.0-" "" "V0.1.0"; do
        check_release_version "$tag"
        assert_status 1
    done
}

test_check_release_version_marks_a_suffixed_tag_as_a_prerelease()
{
    write_props "$SCRATCH/Directory.Build.props" 0.2.0-rc.1
    check_release_version v0.2.0-rc.1
    assert_status 0
    assert_eq $'version=0.2.0-rc.1\nprerelease=true' "$CAPTURED_OUT"
}

test_check_release_version_does_not_run_shell_metacharacters_in_a_tag()
{
    write_props "$SCRATCH/Directory.Build.props" 0.1.0
    local tag
    # shellcheck disable=SC2016  # the backticks and dollar signs are literal characters in a tag.
    local -a tags=(
        "v0.1.0;touch marker"
        "v0.1.0 && touch marker"
        "v0.1.0|touch marker"
        "v0.1.0\$(touch marker)"
        'v0.1.0`touch marker`'
        $'v0.1.0\ntouch marker'
        "v0.1.0 marker"
        "v0.1.0*"
        "v0.1.0\$HOME"
    )
    for tag in "${tags[@]}"; do
        check_release_version "$tag"
        assert_status 1
        assert_no_file "$SCRATCH/marker"
    done
}

test_check_release_version_props_only_prints_the_props_version()
{
    write_props "$SCRATCH/Directory.Build.props" 0.3.0
    check_release_version --props-only
    assert_status 0
    assert_eq $'version=0.3.0\nprerelease=false' "$CAPTURED_OUT"
}

test_check_release_version_refuses_props_with_two_version_elements()
{
    write_props "$SCRATCH/Directory.Build.props" 0.1.0 0.1.0
    check_release_version v0.1.0
    assert_status 1
    assert_contains "exactly one <Version>" "$CAPTURED_OUT"
}

test_check_release_version_refuses_props_without_a_version()
{
    write_props "$SCRATCH/Directory.Build.props"
    check_release_version v0.1.0
    assert_status 1
    assert_contains "exactly one <Version>" "$CAPTURED_OUT"
}

test_check_release_version_refuses_a_props_version_that_is_not_semver()
{
    write_props "$SCRATCH/Directory.Build.props" 0.1
    check_release_version v0.1
    assert_status 1
    assert_contains "is not X.Y.Z" "$CAPTURED_OUT"
}

test_check_release_version_reads_the_repository_props_file()
{
    capture bash "$scripts_dir/check-release-version.sh" --props-only
    assert_status 0
    assert_contains "version=" "$CAPTURED_OUT"
    assert_contains "prerelease=" "$CAPTURED_OUT"
}

test_check_release_version_requires_one_argument()
{
    capture bash "$scripts_dir/check-release-version.sh"
    assert_status 2
}
