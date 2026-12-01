#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir, repo_root and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/extract-changelog.sh, on a small changelog that the tests write.

write_changelog() {
    cat > "$SCRATCH/CHANGELOG.md" <<'MD'
# Changelog

## [Unreleased]

- Nothing yet.

## [0.2.0-rc.1] - 2026-12-10

- A release candidate.

## [0.1.0] - 2026-12-01

### Added

- The first line.
- The second line.

### Known limits

- A limit.

## [0x1x0] - 2026-01-01

- A heading that only looks like 0.1.0 when a dot matches anything.

## [0.0.9]

MD
}

extract() {
    capture env SLNFGEN_CHANGELOG="$SCRATCH/CHANGELOG.md" bash "$scripts_dir/extract-changelog.sh" "$@"
}

test_extract_changelog_prints_the_body_of_the_version_only()
{
    write_changelog
    extract 0.1.0
    assert_status 0
    assert_eq $'### Added\n\n- The first line.\n- The second line.\n\n### Known limits\n\n- A limit.' "$CAPTURED_OUT"
}

test_extract_changelog_handles_a_pre_release_heading()
{
    write_changelog
    extract 0.2.0-rc.1
    assert_status 0
    assert_eq "- A release candidate." "$CAPTURED_OUT"
}

test_extract_changelog_compares_dots_literally()
{
    cat > "$SCRATCH/CHANGELOG.md" <<'MD'
## [0x1x0]

- Only this section.

## [0.1.0]

- The real section.
MD
    extract 0.1.0
    assert_status 0
    assert_eq "- The real section." "$CAPTURED_OUT"
}

test_extract_changelog_fails_when_the_version_has_no_section()
{
    write_changelog
    extract 0.3.0
    assert_status 1
    assert_contains "has no section for 0.3.0" "$CAPTURED_OUT"
}

test_extract_changelog_fails_when_the_section_is_empty()
{
    write_changelog
    extract 0.0.9
    assert_status 1
    assert_contains "has no text" "$CAPTURED_OUT"
}

test_extract_changelog_refuses_a_version_that_is_not_semver()
{
    write_changelog
    extract v0.1.0
    assert_status 1
    assert_contains "is not X.Y.Z" "$CAPTURED_OUT"
}

test_extract_changelog_requires_one_argument()
{
    write_changelog
    extract
    assert_status 2
}

test_extract_changelog_has_notes_for_every_release_in_the_repository_changelog()
{
    # Every release heading in the real changelog must have notes, so that a release never has an empty body.
    local count=0
    local version
    while IFS= read -r version; do
        capture bash "$scripts_dir/extract-changelog.sh" "$version"
        assert_status 0
        count=$((count + 1))
    done < <(sed -n 's/^## \[\([0-9][0-9.A-Za-z-]*\)\].*$/\1/p' "$repo_root/CHANGELOG.md")
    [ "$count" -gt 0 ] || { echo "    no release heading in CHANGELOG.md"; exit 1; }
}
