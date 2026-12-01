#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir, repo_root and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/package-release.sh. The publish folder is a fake with small files, so the archive layout, contents
# and reproducibility are checked without a real build.

make_publish_dir() {
    local dir="$1"
    mkdir -p -- "$dir"
    printf 'fake linux executable\n' > "$dir/slnfgen"
    printf 'fake windows executable\n' > "$dir/slnfgen.exe"
}

test_package_release_writes_a_tar_gz_with_the_executable_and_documents()
{
    make_publish_dir "$SCRATCH/publish"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 linux-x64 "$SCRATCH/publish" "$SCRATCH/out"
    assert_status 0
    local archive="$SCRATCH/out/slnfgen-0.1.0-linux-x64.tar.gz"
    assert_file "$archive"

    local listing
    listing="$(tar -tzf "$archive" | LC_ALL=C sort)"
    assert_eq $'LICENSE\nREADME.md\nslnfgen' "$listing"

    mkdir -p "$SCRATCH/extracted"
    tar -xzf "$archive" -C "$SCRATCH/extracted"
    assert_eq "fake linux executable" "$(cat "$SCRATCH/extracted/slnfgen")"
    cmp -s -- "$SCRATCH/extracted/LICENSE" "$repo_root/LICENSE" || { echo "    LICENSE differs"; exit 1; }
    cmp -s -- "$SCRATCH/extracted/README.md" "$repo_root/README.md" || { echo "    README.md differs"; exit 1; }
    [ -x "$SCRATCH/extracted/slnfgen" ] || { echo "    the executable is not executable after extraction"; exit 1; }
}

# Every member of a tar.gz is owned by user 0 and group 0, so an archive does not carry the packager's account.
test_package_release_owns_every_member_by_root()
{
    make_publish_dir "$SCRATCH/publish"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 linux-x64 "$SCRATCH/publish" "$SCRATCH/out"
    assert_status 0
    local line
    local owner
    local members=0
    while IFS= read -r line; do
        # Fields of tar -tv: mode, owner/group, size, date, time, name.
        read -r _mode owner _rest <<< "$line"
        assert_eq "0/0" "$owner"
        members=$((members + 1))
    done < <(tar -tvzf "$SCRATCH/out/slnfgen-0.1.0-linux-x64.tar.gz")
    assert_eq "3" "$members"
}

test_package_release_names_the_osx_archive_with_its_runtime_identifier()
{
    make_publish_dir "$SCRATCH/publish"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 osx-arm64 "$SCRATCH/publish" "$SCRATCH/out"
    assert_status 0
    assert_file "$SCRATCH/out/slnfgen-0.1.0-osx-arm64.tar.gz"
}

test_package_release_writes_a_zip_with_the_windows_executable()
{
    make_publish_dir "$SCRATCH/publish"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 win-x64 "$SCRATCH/publish" "$SCRATCH/out"
    assert_status 0
    local archive="$SCRATCH/out/slnfgen-0.1.0-win-x64.zip"
    assert_file "$archive"

    local listing
    listing="$(unzip -Z1 "$archive" | LC_ALL=C sort)"
    assert_eq $'LICENSE\nREADME.md\nslnfgen.exe' "$listing"

    mkdir -p "$SCRATCH/extracted"
    unzip -q "$archive" -d "$SCRATCH/extracted"
    assert_eq "fake windows executable" "$(cat "$SCRATCH/extracted/slnfgen.exe")"
    cmp -s -- "$SCRATCH/extracted/LICENSE" "$repo_root/LICENSE" || { echo "    LICENSE differs"; exit 1; }
    cmp -s -- "$SCRATCH/extracted/README.md" "$repo_root/README.md" || { echo "    README.md differs"; exit 1; }
}

test_package_release_is_byte_for_byte_reproducible()
{
    make_publish_dir "$SCRATCH/publish"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 linux-x64 "$SCRATCH/publish" "$SCRATCH/first"
    assert_status 0
    capture bash "$scripts_dir/package-release.sh" 0.1.0 win-x64 "$SCRATCH/publish" "$SCRATCH/first"
    assert_status 0

    # The files change their modification times and their modes between the runs. The archives must not change.
    sleep 1
    touch -- "$SCRATCH/publish/slnfgen" "$SCRATCH/publish/slnfgen.exe"
    chmod 0600 -- "$SCRATCH/publish/slnfgen"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 linux-x64 "$SCRATCH/publish" "$SCRATCH/second"
    assert_status 0
    capture bash "$scripts_dir/package-release.sh" 0.1.0 win-x64 "$SCRATCH/publish" "$SCRATCH/second"
    assert_status 0

    cmp -s -- "$SCRATCH/first/slnfgen-0.1.0-linux-x64.tar.gz" "$SCRATCH/second/slnfgen-0.1.0-linux-x64.tar.gz" \
        || { echo "    tar.gz differs between runs"; exit 1; }
    cmp -s -- "$SCRATCH/first/slnfgen-0.1.0-win-x64.zip" "$SCRATCH/second/slnfgen-0.1.0-win-x64.zip" \
        || { echo "    zip differs between runs"; exit 1; }
}

test_package_release_rewrites_an_archive_that_already_exists()
{
    make_publish_dir "$SCRATCH/publish"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 linux-x64 "$SCRATCH/publish" "$SCRATCH/out"
    assert_status 0
    printf 'stale' > "$SCRATCH/out/slnfgen-0.1.0-linux-x64.tar.gz"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 linux-x64 "$SCRATCH/publish" "$SCRATCH/out"
    assert_status 0
    local listing
    listing="$(tar -tzf "$SCRATCH/out/slnfgen-0.1.0-linux-x64.tar.gz" | LC_ALL=C sort)"
    assert_eq $'LICENSE\nREADME.md\nslnfgen' "$listing"
}

test_package_release_refuses_an_unknown_runtime_identifier()
{
    make_publish_dir "$SCRATCH/publish"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 linux-arm64 "$SCRATCH/publish" "$SCRATCH/out"
    assert_status 1
    assert_contains "unknown runtime identifier" "$CAPTURED_OUT"
}

test_package_release_refuses_a_version_that_is_not_semver()
{
    make_publish_dir "$SCRATCH/publish"
    capture bash "$scripts_dir/package-release.sh" v0.1.0 linux-x64 "$SCRATCH/publish" "$SCRATCH/out"
    assert_status 1
    assert_contains "is not X.Y.Z" "$CAPTURED_OUT"
}

test_package_release_refuses_a_publish_folder_without_the_executable()
{
    make_publish_dir "$SCRATCH/publish"
    rm -f -- "$SCRATCH/publish/slnfgen.exe"
    capture bash "$scripts_dir/package-release.sh" 0.1.0 win-x64 "$SCRATCH/publish" "$SCRATCH/out"
    assert_status 1
    assert_contains "has no slnfgen.exe" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/out/slnfgen-0.1.0-win-x64.zip"
}

test_package_release_needs_the_argument_count()
{
    capture bash "$scripts_dir/package-release.sh" 0.1.0 linux-x64
    assert_status 2
}
