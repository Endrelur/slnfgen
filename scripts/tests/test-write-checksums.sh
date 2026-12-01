#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir, repo_root and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/write-checksums.sh. The archives come from package-release.sh, so the checksum file is checked
# against real archives.

make_archives() {
    local publish="$SCRATCH/publish"
    mkdir -p -- "$publish"
    printf 'fake linux executable\n' > "$publish/slnfgen"
    printf 'fake windows executable\n' > "$publish/slnfgen.exe"
    bash "$scripts_dir/package-release.sh" 0.1.0 linux-x64 "$publish" "$SCRATCH/dist" > /dev/null
    bash "$scripts_dir/package-release.sh" 0.1.0 osx-arm64 "$publish" "$SCRATCH/dist" > /dev/null
    bash "$scripts_dir/package-release.sh" 0.1.0 win-x64 "$publish" "$SCRATCH/dist" > /dev/null
}

test_write_checksums_lists_each_archive_in_sha256sum_format()
{
    make_archives
    capture bash "$scripts_dir/write-checksums.sh" "$SCRATCH/dist"
    assert_status 0
    assert_file "$SCRATCH/dist/SHA256SUMS"

    local line_pattern='^[0-9a-f]{64}  slnfgen-0\.1\.0-(linux-x64|osx-arm64|win-x64)\.(tar\.gz|zip)$'
    local names=""
    local line
    while IFS= read -r line; do
        [[ "$line" =~ $line_pattern ]] || { echo "    bad line: [$line]"; exit 1; }
        names="$names${line#*  }"$'\n'
    done < "$SCRATCH/dist/SHA256SUMS"
    assert_eq $'slnfgen-0.1.0-linux-x64.tar.gz\nslnfgen-0.1.0-osx-arm64.tar.gz\nslnfgen-0.1.0-win-x64.zip\n' "$names"
}

test_write_checksums_lines_verify_with_sha256sum()
{
    make_archives
    capture bash "$scripts_dir/write-checksums.sh" "$SCRATCH/dist"
    assert_status 0
    capture bash -c "cd '$SCRATCH/dist' && sha256sum --check --strict SHA256SUMS"
    assert_status 0
    assert_contains "OK" "$CAPTURED_OUT"
}

test_write_checksums_is_identical_when_run_again()
{
    make_archives
    capture bash "$scripts_dir/write-checksums.sh" "$SCRATCH/dist"
    assert_status 0
    cp -- "$SCRATCH/dist/SHA256SUMS" "$SCRATCH/first-SHA256SUMS"
    capture bash "$scripts_dir/write-checksums.sh" "$SCRATCH/dist"
    assert_status 0
    cmp -s -- "$SCRATCH/first-SHA256SUMS" "$SCRATCH/dist/SHA256SUMS" || { echo "    SHA256SUMS changed"; exit 1; }
}

test_write_checksums_ignores_files_that_are_not_archives()
{
    make_archives
    printf 'notes' > "$SCRATCH/dist/notes.txt"
    printf 'install' > "$SCRATCH/dist/install.sh"
    capture bash "$scripts_dir/write-checksums.sh" "$SCRATCH/dist"
    assert_status 0
    assert_eq "3" "$(wc -l < "$SCRATCH/dist/SHA256SUMS" | tr -d ' ')"
}

test_write_checksums_refuses_a_folder_without_archives()
{
    mkdir -p -- "$SCRATCH/empty"
    printf 'notes' > "$SCRATCH/empty/notes.txt"
    capture bash "$scripts_dir/write-checksums.sh" "$SCRATCH/empty"
    assert_status 1
    assert_contains "no slnfgen-*.tar.gz or slnfgen-*.zip archive" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/empty/SHA256SUMS"
}

test_write_checksums_accepts_a_relative_folder()
{
    make_archives
    capture bash -c "cd '$SCRATCH' && bash '$scripts_dir/write-checksums.sh' dist"
    assert_status 0
    assert_file "$SCRATCH/dist/SHA256SUMS"
}

# The tar.gz names are collected before the zip names, so the sort is what puts the zip first here.
test_write_checksums_sorts_the_names_of_both_archive_kinds_together()
{
    mkdir -p -- "$SCRATCH/dist"
    printf 'zip\n' > "$SCRATCH/dist/slnfgen-a.zip"
    printf 'tar\n' > "$SCRATCH/dist/slnfgen-b.tar.gz"
    capture bash "$scripts_dir/write-checksums.sh" "$SCRATCH/dist"
    assert_status 0
    local names
    names="$(sed 's/^[^ ]*  //' "$SCRATCH/dist/SHA256SUMS")"
    assert_eq $'slnfgen-a.zip\nslnfgen-b.tar.gz' "$names"
}
