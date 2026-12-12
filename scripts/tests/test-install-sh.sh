#!/usr/bin/env bash
# shellcheck disable=SC2016,SC2154  # SC2016: the shim bodies are shell code for the shim, not expanded here. SC2154: scripts_dir and SCRATCH come from lib.sh and run.sh.
# shellcheck source=scripts/tests/site-lib.sh
# Tests for scripts/install.sh. Each test serves a fake release tree on 127.0.0.1 (see site-lib.sh). The archives and the
# SHA256SUMS files come from package-release.sh and write-checksums.sh, so the file names that the installer parses are the
# names that the release workflow writes. The fake executables print their version, and they record a run in a marker file.
# A test runs in a scratch folder, with HOME and TMPDIR inside it, so the real home folder is never touched.
source "$scripts_dir/tests/site-lib.sh"

# Builds 0.1.0 and 0.2.0 for every platform, with 0.2.0 as the latest release. It does not start the server.
build_standard_site() {
    build_fake_release "$SCRATCH/site" 0.1.0
    build_fake_release "$SCRATCH/site" 0.2.0
    publish_latest "$SCRATCH/site" 0.2.0
}

# Starts the server on the scratch site and stops it when the test ends.
serve_site() {
    start_site "$SCRATCH/site" || { echo "    the release server did not start"; exit 1; }
    trap stop_site EXIT
}

serve_standard_site() {
    build_standard_site
    serve_site
}

# Runs install.sh from a clean environment, with the release base of the test server or the base given first.
run_install() {
    run_install_with_base "$site_base" "$@"
}

run_install_with_base() {
    local base="$1"
    shift
    mkdir -p -- "$SCRATCH/home" "$SCRATCH/tmp"
    capture env -i PATH="${install_path:-$PATH}" HOME="$SCRATCH/home" TMPDIR="$SCRATCH/tmp" \
        SLNFGEN_FAKE_MARKER="${SLNFGEN_FAKE_MARKER:-}" SLNFGEN_RELEASE_BASE_URL="$base" sh "$scripts_dir/install.sh" "$@"
}

# Makes a folder with a command of the given name and body, to shadow the system command in a test.
make_command_shim() {
    local folder="$1"
    local name="$2"
    local body="$3"
    mkdir -p -- "$folder"
    printf '#!/bin/sh\n%s\n' "$body" > "$folder/$name"
    chmod 0755 -- "$folder/$name"
}

# Makes a folder that links the commands install.sh uses, except the named ones, and prints its path. A PATH of that folder
# hides a command, such as curl or sha256sum, without changing the system. The list is the commands the script and its
# pipelines run, so a new command in install.sh must be added here, or a test that hides nothing will say so.
path_without() {
    local folder="$SCRATCH/path-without"
    local name
    local command_path
    local hidden
    local skip
    mkdir -p -- "$folder"
    for name in sh cat chmod cp curl cut dirname grep gzip head mkdir mktemp mv rm sha256sum shasum sort tar tr uniq uname wc wget env; do
        skip=0
        for hidden in "$@"; do
            if [ "$name" = "$hidden" ]; then
                skip=1
            fi
        done
        command_path="$(command -v "$name" || true)"
        if [ "$skip" -eq 0 ] && [ -n "$command_path" ]; then
            ln -sf -- "$command_path" "$folder/$name"
        fi
    done
    printf '%s' "$folder"
}

# Replaces the archive of one platform in the 0.2.0 folder (or another version) with an archive built from the given
# name and content pairs, then rewrites SHA256SUMS so that its digest is correct. Only the checks after the digest can fail.
replace_archive() {
    local site="$1"
    local version="$2"
    local rid="$3"
    shift 3
    local folder="$site/download/v$version"
    rm -f -- "$folder/slnfgen-$version-$rid.tar.gz"
    make_tar_gz "$folder/slnfgen-$version-$rid.tar.gz" "$@"
    bash "$scripts_dir/write-checksums.sh" "$folder" > /dev/null
}

# Changes one byte of an archive, so that its digest no longer matches SHA256SUMS.
damage_archive() {
    change_byte_at "$1" 100
}

# Appends a gzip member with an empty deflate block and a file comment, so that an archive reaches an exact size. Gzip
# readers, and tar behind them, accept the members in sequence, and the comment has no length limit.
pad_archive_to_size() {
    local path="$1"
    local size="$2"
    find_python || return 1
    "$python_cmd" - "$path" "$size" << 'PY'
import os
import struct
import sys

path, size = sys.argv[1], int(sys.argv[2])
padding = size - os.path.getsize(path)
comment_length = padding - 24
if comment_length < 0:
    sys.exit("the archive is already larger than the requested size")
member = (
    b"\x1f\x8b\x08\x10\x00\x00\x00\x00\x00\xff"
    + b"x" * comment_length + b"\x00"
    + b"\x01\x00\x00\xff\xff"
    + struct.pack("<II", 0, 0)
)
with open(path, "ab") as archive:
    archive.write(member)
PY
}

# Writes a gzip-compressed tar with one member named slnfgen whose content is that many zero bytes. The file is small when
# compressed, and large when it is extracted.
write_zero_bomb() {
    local path="$1"
    local size="$2"
    find_python || return 1
    "$python_cmd" - "$path" "$size" << 'PY'
import io
import sys
import tarfile

class Zeros(io.RawIOBase):
    def __init__(self, count):
        self.left = count

    def readable(self):
        return True

    def readinto(self, buffer):
        count = min(len(buffer), self.left)
        buffer[:count] = bytes(count)
        self.left -= count
        return count

path, size = sys.argv[1], int(sys.argv[2])
info = tarfile.TarInfo("slnfgen")
info.size = size
info.mode = 0o755
with tarfile.open(path, "w:gz") as archive:
    archive.addfile(info, Zeros(size))
PY
}

# Rebuilds the checksum file of the 0.2.0 folder after an archive of it changed, and publishes that release as the latest.
refresh_latest_checksums() {
    bash "$scripts_dir/write-checksums.sh" "$SCRATCH/site/download/v0.2.0" > /dev/null
    publish_latest "$SCRATCH/site" 0.2.0
}

assert_only_slnfgen_in() {
    assert_eq "slnfgen" "$(ls -A -- "$1")"
}

assert_no_leftovers() {
    assert_eq "" "$(ls -A -- "$SCRATCH/tmp")"
}

test_install_sh_installs_the_latest_release_into_the_folder()
{
    serve_standard_site
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_contains "Installed slnfgen 0.2.0 to $SCRATCH/bin/slnfgen" "$CAPTURED_OUT"
    assert_eq "0.2.0" "$("$SCRATCH/bin/slnfgen" --version)"
    [ -x "$SCRATCH/bin/slnfgen" ] || { echo "    the installed file is not executable"; exit 1; }
    assert_only_slnfgen_in "$SCRATCH/bin"
    assert_no_leftovers
}

test_install_sh_installs_the_version_it_is_asked_for()
{
    serve_standard_site
    run_install --version 0.1.0 --dir "$SCRATCH/bin"
    assert_status 0
    assert_contains "Installed slnfgen 0.1.0 to" "$CAPTURED_OUT"
    assert_eq "0.1.0" "$("$SCRATCH/bin/slnfgen" --version)"
}

test_install_sh_installs_a_prerelease_only_when_it_is_asked_for()
{
    build_standard_site
    build_fake_release "$SCRATCH/site" 0.3.0-rc.1
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_eq "0.2.0" "$("$SCRATCH/bin/slnfgen" --version)"
    run_install --version 0.3.0-rc.1 --dir "$SCRATCH/bin"
    assert_status 0
    assert_eq "0.3.0-rc.1" "$("$SCRATCH/bin/slnfgen" --version)"
}

test_install_sh_installs_into_the_home_folder_when_no_dir_is_given()
{
    serve_standard_site
    run_install
    assert_status 0
    assert_file "$SCRATCH/home/.local/bin/slnfgen"
    assert_contains "Installed slnfgen 0.2.0 to $SCRATCH/home/.local/bin/slnfgen" "$CAPTURED_OUT"
}

test_install_sh_upgrades_an_existing_install_when_it_runs_again()
{
    serve_standard_site
    run_install --version 0.1.0 --dir "$SCRATCH/bin"
    assert_status 0
    assert_eq "0.1.0" "$("$SCRATCH/bin/slnfgen" --version)"
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_eq "0.2.0" "$("$SCRATCH/bin/slnfgen" --version)"
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_contains "Installed slnfgen 0.2.0" "$CAPTURED_OUT"
    assert_only_slnfgen_in "$SCRATCH/bin"
}

test_install_sh_refuses_a_checksum_mismatch_and_keeps_the_installed_file()
{
    serve_site_after_damage
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "does not match its SHA-256 digest" "$CAPTURED_OUT"
    assert_eq "$before_digest" "$(digest_of "$SCRATCH/bin/slnfgen")"
    assert_eq "0.1.0" "$("$SCRATCH/bin/slnfgen" --version)"
    assert_only_slnfgen_in "$SCRATCH/bin"
    assert_no_leftovers
    assert_no_file "$SCRATCH/ran"
}

# Installs 0.1.0, then damages the 0.2.0 archive, so a later install of the latest release must fail its check. The
# marker records a run of any downloaded program, which must not happen.
serve_site_after_damage() {
    SLNFGEN_FAKE_MARKER="$SCRATCH/ran"
    serve_standard_site
    run_install --version 0.1.0 --dir "$SCRATCH/bin"
    assert_status 0
    rm -f -- "$SCRATCH/ran"
    before_digest="$(digest_of "$SCRATCH/bin/slnfgen")"
    damage_archive "$SCRATCH/site/download/v0.2.0/slnfgen-0.2.0-linux-x64.tar.gz"
    publish_latest "$SCRATCH/site" 0.2.0
}

test_install_sh_refuses_a_release_with_no_archive_for_this_platform()
{
    build_fake_release "$SCRATCH/site" 0.2.0 osx-arm64 win-x64
    publish_latest "$SCRATCH/site" 0.2.0
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "The latest release lists no archive for linux-x64" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_refuses_a_checksum_list_with_two_versions()
{
    build_standard_site
    cat "$SCRATCH/site/download/v0.1.0/SHA256SUMS" "$SCRATCH/site/download/v0.2.0/SHA256SUMS" \
        > "$SCRATCH/site/latest/download/SHA256SUMS"
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "lists archives of more than one version (0.1.0 and 0.2.0)" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_refuses_an_oversized_checksum_file()
{
    build_standard_site
    { cat "$SCRATCH/site/latest/download/SHA256SUMS"; head -c 1048577 /dev/zero | tr '\0' '\n'; } > "$SCRATCH/big"
    mv -f -- "$SCRATCH/big" "$SCRATCH/site/latest/download/SHA256SUMS"
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "SHA256SUMS" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
    assert_no_leftovers
}

test_install_sh_refuses_an_oversized_checksum_file_when_it_uses_wget()
{
    build_standard_site
    { cat "$SCRATCH/site/latest/download/SHA256SUMS"; head -c 1048577 /dev/zero | tr '\0' '\n'; } > "$SCRATCH/big"
    mv -f -- "$SCRATCH/big" "$SCRATCH/site/latest/download/SHA256SUMS"
    serve_site
    install_path="$(path_without curl)"
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "is larger than 1048576 bytes" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_installs_with_wget_when_curl_is_missing()
{
    serve_standard_site
    install_path="$(path_without curl)"
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_contains "Installed slnfgen 0.2.0" "$CAPTURED_OUT"
    assert_eq "0.2.0" "$("$SCRATCH/bin/slnfgen" --version)"
}

test_install_sh_accepts_a_checksum_file_of_exactly_the_limit()
{
    build_standard_site
    local size
    size="$(wc -c < "$SCRATCH/site/latest/download/SHA256SUMS")"
    # One long line of an unrelated name fills the rest. Blank lines would also reach the limit, but each line costs the
    # installer a process, so a file of a million of them would take minutes.
    local filler=$((1048576 - size - 64 - 2 - 1))
    { cat "$SCRATCH/site/latest/download/SHA256SUMS"; printf '%064d  ' 0; head -c "$filler" /dev/zero | tr '\0' 'x'; printf '\n'; } > "$SCRATCH/exact"
    mv -f -- "$SCRATCH/exact" "$SCRATCH/site/latest/download/SHA256SUMS"
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_contains "Installed slnfgen 0.2.0" "$CAPTURED_OUT"
}

test_install_sh_accepts_an_archive_of_exactly_the_limit()
{
    build_standard_site
    local archive="$SCRATCH/site/download/v0.2.0/slnfgen-0.2.0-linux-x64.tar.gz"
    pad_archive_to_size "$archive" 209715200
    assert_eq "209715200" "$(wc -c < "$archive" | tr -d ' ')"
    refresh_latest_checksums
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_contains "Installed slnfgen 0.2.0" "$CAPTURED_OUT"
}

test_install_sh_refuses_an_archive_one_byte_over_the_limit()
{
    build_standard_site
    local archive="$SCRATCH/site/download/v0.2.0/slnfgen-0.2.0-linux-x64.tar.gz"
    pad_archive_to_size "$archive" 209715201
    refresh_latest_checksums
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "slnfgen-0.2.0-linux-x64.tar.gz" "$CAPTURED_OUT"
    assert_contains "Nothing was installed" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
    assert_no_leftovers
}

# A line whose name holds a folder part is refused as a format error, and the name is not used.
test_install_sh_refuses_a_checksum_name_with_a_folder_part()
{
    build_standard_site
    local name
    for name in 'sub/other.txt' 'sub\other.txt'; do
        cp -- "$SCRATCH/site/latest/download/SHA256SUMS" "$SCRATCH/sums.bak"
        printf '%s  %s\n' "$(printf '0%.0s' {1..64})" "$name" >> "$SCRATCH/site/latest/download/SHA256SUMS"
        serve_site
        run_install --dir "$SCRATCH/bin"
        assert_status 1
        assert_contains "is not in the sha256sum format" "$CAPTURED_OUT"
        assert_no_file "$SCRATCH/bin/slnfgen"
        cp -- "$SCRATCH/sums.bak" "$SCRATCH/site/latest/download/SHA256SUMS"
        stop_site
    done
}

# A digest must be 64 hex digits, so a line with 63 or 65 of them is not in the format, and the line is refused.
test_install_sh_refuses_a_digest_that_is_not_64_hex_digits()
{
    build_standard_site
    local digits
    for digits in 63 65; do
        cp -- "$SCRATCH/site/latest/download/SHA256SUMS" "$SCRATCH/sums.bak"
        printf '%s  %s\n' "$(printf 'a%.0s' $(seq 1 "$digits"))" "other.txt" >> "$SCRATCH/site/latest/download/SHA256SUMS"
        serve_site
        run_install --dir "$SCRATCH/bin"
        assert_status 1
        assert_contains "is not in the sha256sum format" "$CAPTURED_OUT"
        assert_no_file "$SCRATCH/bin/slnfgen"
        cp -- "$SCRATCH/sums.bak" "$SCRATCH/site/latest/download/SHA256SUMS"
        stop_site
    done
}

# A name with a suffix after the extension is not an archive name, so it is not listed as one: the release has no linux archive.
test_install_sh_refuses_an_archive_name_with_a_suffix_after_the_extension()
{
    build_standard_site
    sed -i 's/slnfgen-0\.2\.0-linux-x64\.tar\.gz$/slnfgen-0.2.0-linux-x64.tar.gz.evil/' "$SCRATCH/site/latest/download/SHA256SUMS"
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "The latest release lists no archive for linux-x64. Nothing was installed." "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_refuses_an_archive_with_two_slnfgen_members()
{
    build_standard_site
    replace_archive "$SCRATCH/site" 0.2.0 linux-x64 slnfgen "#!/bin/sh" slnfgen "#!/bin/sh"
    publish_latest "$SCRATCH/site" 0.2.0
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "must hold slnfgen, LICENSE and README.md, each once" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
    assert_no_leftovers
}

# The digest is checked before the archive is listed or extracted. The archive here is a 64 MiB zero file that is small
# when compressed, and its digest is wrong. A shim records every tar call, and none may happen.
test_install_sh_checks_the_digest_before_it_lists_or_extracts_the_archive()
{
    build_standard_site
    local archive="$SCRATCH/site/download/v0.2.0/slnfgen-0.2.0-linux-x64.tar.gz"
    rm -f -- "$archive"
    write_zero_bomb "$archive" 67108864
    refresh_latest_checksums
    damage_archive "$archive"
    local real_tar
    real_tar="$(command -v tar)"
    make_command_shim "$SCRATCH/shim" tar "echo \"\$*\" >> \"$SCRATCH/tar.log\"; exec \"$real_tar\" \"\$@\""
    install_path="$SCRATCH/shim:$(path_without tar)"
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "does not match its SHA-256 digest" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/tar.log"
    assert_no_file "$SCRATCH/bin/slnfgen"
    assert_no_leftovers
}

test_install_sh_refuses_an_archive_with_an_extra_member()
{
    build_standard_site
    replace_archive "$SCRATCH/site" 0.2.0 linux-x64 slnfgen "#!/bin/sh" extra.txt "extra"
    publish_latest "$SCRATCH/site" 0.2.0
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "must hold slnfgen, LICENSE and README.md, each once, and nothing else. It holds: slnfgen extra.txt" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
    assert_no_leftovers
}

test_install_sh_refuses_an_archive_with_a_member_that_leaves_the_folder()
{
    build_standard_site
    replace_archive "$SCRATCH/site" 0.2.0 linux-x64 ../escaped "escaped"
    publish_latest "$SCRATCH/site" 0.2.0
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "must hold slnfgen, LICENSE and README.md" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
    assert_no_leftovers
}

test_install_sh_refuses_an_archive_whose_slnfgen_is_a_link()
{
    build_standard_site
    replace_archive "$SCRATCH/site" 0.2.0 linux-x64 @slnfgen /bin/sh
    publish_latest "$SCRATCH/site" 0.2.0
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "is not a regular file" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
    assert_no_leftovers
}

test_install_sh_refuses_an_archive_that_reports_another_version()
{
    build_standard_site
    replace_archive "$SCRATCH/site" 0.2.0 linux-x64 slnfgen "$(printf '#!/bin/sh\necho 0.1.0\n')"
    publish_latest "$SCRATCH/site" 0.2.0
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "the archive holds slnfgen '0.1.0', not 0.2.0" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_refuses_a_latest_release_that_is_a_prerelease()
{
    build_fake_release "$SCRATCH/site" 0.3.0-rc.1
    publish_latest "$SCRATCH/site" 0.3.0-rc.1
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "The latest release is the pre-release 0.3.0-rc.1" "$CAPTURED_OUT"
}

test_install_sh_reports_a_version_that_does_not_exist()
{
    serve_standard_site
    run_install --version 9.9.9 --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "could not download" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_refuses_a_malformed_checksum_line()
{
    build_standard_site
    printf 'this line is not a checksum\n' >> "$SCRATCH/site/latest/download/SHA256SUMS"
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "is not in the sha256sum format" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_refuses_a_release_base_that_is_not_https()
{
    local base
    for base in "http://example.com/releases" "ftp://example.com/releases" "https:/example.com" "/tmp/releases" "https://x y"; do
        run_install_with_base "$base" --dir "$SCRATCH/bin"
        assert_status 2
        assert_contains "SLNFGEN_RELEASE_BASE_URL" "$CAPTURED_OUT"
    done
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_refuses_a_version_that_is_not_exact()
{
    local version
    for version in "1.2" "v0.1.0" "0.1.0;rm" "" "0.1.0 "; do
        run_install --version "$version" --dir "$SCRATCH/bin"
        assert_status 2
        assert_contains "is not a version" "$CAPTURED_OUT"
    done
    run_install --version
    assert_status 2
    assert_contains "--version needs a version" "$CAPTURED_OUT"
}

test_install_sh_prints_its_usage_and_refuses_an_unknown_option()
{
    run_install --help
    assert_status 0
    assert_contains "Usage: install.sh [--version <version>] [--dir <folder>]" "$CAPTURED_OUT"
    run_install --bogus
    assert_status 2
    assert_contains "unknown option '--bogus'" "$CAPTURED_OUT"
}

test_install_sh_refuses_a_platform_without_a_build()
{
    serve_standard_site
    make_command_shim "$SCRATCH/shim" uname 'case "$1" in -s) echo Linux ;; -m) echo aarch64 ;; esac'
    install_path="$SCRATCH/shim:$PATH"
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_eq "install.sh: slnfgen has no build for Linux aarch64. Supported: linux-x64, osx-arm64, win-x64 (install.ps1)." \
        "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_installs_the_macos_archive_on_arm64_macos()
{
    serve_standard_site
    make_command_shim "$SCRATCH/shim" uname 'case "$1" in -s) echo Darwin ;; -m) echo arm64 ;; esac'
    install_path="$SCRATCH/shim:$PATH"
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_contains "Installed slnfgen 0.2.0" "$CAPTURED_OUT"
    assert_contains "GET /download/v0.2.0/slnfgen-0.2.0-osx-arm64.tar.gz" "$(cat "$SCRATCH/site.server.log")"
}

test_install_sh_refuses_musl_linux_with_a_clear_message()
{
    serve_standard_site
    make_command_shim "$SCRATCH/shim" uname 'case "$1" in -s) echo Linux ;; -m) echo x86_64 ;; esac'
    make_command_shim "$SCRATCH/shim" ldd 'echo "musl libc (x86_64)"; exit 1'
    install_path="$SCRATCH/shim:$PATH"
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "slnfgen has no build for musl Linux (Alpine)" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
}

test_install_sh_prints_the_path_hint_only_when_the_folder_is_not_on_path()
{
    serve_standard_site
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_contains "is not on your PATH" "$CAPTURED_OUT"
    assert_contains "export PATH=\"$SCRATCH/bin:\$PATH\"" "$CAPTURED_OUT"
    install_path="$SCRATCH/bin:$PATH"
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    case "$CAPTURED_OUT" in
        *"export PATH"*) echo "    the hint was printed although the folder is on PATH"; exit 1 ;;
    esac
}

test_install_sh_fails_closed_without_a_sha256_tool()
{
    serve_standard_site
    install_path="$(path_without sha256sum shasum)"
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "neither sha256sum nor shasum is installed" "$CAPTURED_OUT"
    assert_no_file "$SCRATCH/bin/slnfgen"
    assert_no_leftovers
}

test_install_sh_contains_no_sudo()
{
    capture grep -qi sudo "$scripts_dir/install.sh"
    assert_status 1
}

test_install_sh_parses_as_posix_sh()
{
    capture sh -n "$scripts_dir/install.sh"
    assert_status 0
    if command -v dash > /dev/null 2>&1; then
        capture dash -n "$scripts_dir/install.sh"
        assert_status 0
        capture dash "$scripts_dir/install.sh" --help
        assert_status 0
    fi
}

# The one-liner of the docs, curl ... | sh -s -- --version 0.1.0 --dir <folder>, run against the local release. sh reads the
# script from the pipe, and the arguments after -s -- reach the script. The release attaches install.sh, so the test serves it.
test_install_sh_runs_from_a_pipe_with_arguments()
{
    build_standard_site
    cp -- "$scripts_dir/install.sh" "$SCRATCH/site/install.sh"
    serve_site
    mkdir -p -- "$SCRATCH/home" "$SCRATCH/tmp"
    capture env -i PATH="$PATH" HOME="$SCRATCH/home" TMPDIR="$SCRATCH/tmp" SLNFGEN_RELEASE_BASE_URL="$site_base" \
        sh -c 'curl -fsSL "$SLNFGEN_RELEASE_BASE_URL/install.sh" | sh -s -- --version 0.1.0 --dir "$1"' sh "$SCRATCH/bin"
    assert_status 0
    assert_contains "Installed slnfgen 0.1.0 to $SCRATCH/bin/slnfgen" "$CAPTURED_OUT"
    assert_eq "0.1.0" "$("$SCRATCH/bin/slnfgen" --version)"
    assert_only_slnfgen_in "$SCRATCH/bin"
    assert_no_leftovers
}

# The archive names are written by package-release.sh and parsed by install.sh. This test builds all three platforms with the
# packager, then checks that the checksum list holds the names the packager wrote and that the installer requests the one for
# this platform by exactly that name. A change to one side alone fails here.
test_install_sh_reads_the_archive_names_that_package_release_writes()
{
    build_standard_site
    serve_site
    local written
    written="$(cd "$SCRATCH/site/download/v0.2.0" && ls slnfgen-0.2.0-*)"
    assert_eq $'slnfgen-0.2.0-linux-x64.tar.gz\nslnfgen-0.2.0-osx-arm64.tar.gz\nslnfgen-0.2.0-win-x64.zip' "$written"
    assert_eq "$written" "$(cut -c 67- "$SCRATCH/site/download/v0.2.0/SHA256SUMS")"
    run_install --dir "$SCRATCH/bin"
    assert_status 0
    assert_contains "GET /download/v0.2.0/slnfgen-0.2.0-linux-x64.tar.gz" "$(cat "$SCRATCH/site.server.log")"
}

# A planted symlink at the temporary name must not redirect the copy. The shim stands in for an attacker who creates the
# name before cp runs: it links the destination of cp to a victim file when no file exists there yet. Creating the file
# with mktemp, which refuses an existing name, leaves nothing for the attacker to plant.
test_install_sh_does_not_write_through_a_planted_symlink()
{
    serve_standard_site
    local victim="$SCRATCH/victim.txt"
    local real_cp
    real_cp="$(command -v cp)"
    printf 'keep me\n' > "$victim"
    mkdir -p -- "$SCRATCH/shim" "$SCRATCH/bin"
    cat > "$SCRATCH/shim/cp" << SHIM
#!/bin/sh
for dest in "\$@"; do :; done
if [ ! -e "\$dest" ] && [ ! -L "\$dest" ]; then ln -s -- "$victim" "\$dest"; fi
exec "$real_cp" "\$@"
SHIM
    chmod 0755 -- "$SCRATCH/shim/cp"
    install_path="$SCRATCH/shim:$PATH"
    run_install --dir "$SCRATCH/bin"
    assert_eq "keep me" "$(cat -- "$victim")"
    [ ! -L "$SCRATCH/bin/slnfgen" ] || { echo "    the installed slnfgen is a symlink"; exit 1; }
    assert_eq "0.2.0" "$("$SCRATCH/bin/slnfgen" --version)"
}

# Writes a .tar.gz whose slnfgen member is the given number of zero bytes. The bytes are streamed, so the test does not hold
# them in memory. A few hundred mebibytes of zeros compress to a few hundred kilobytes, the shape of a gzip bomb.
make_zero_filled_tar_gz() {
    local path="$1"
    local size="$2"
    if [ -z "$python_cmd" ]; then
        find_python || return 1
    fi
    "$python_cmd" - "$path" "$size" << 'PY'
import gzip
import io
import sys
import tarfile


class Zeros(io.RawIOBase):
    def __init__(self, count):
        self.left = count

    def readable(self):
        return True

    def readinto(self, buffer):
        count = min(len(buffer), self.left)
        buffer[:count] = bytes(count)
        self.left -= count
        return count


path, size = sys.argv[1], int(sys.argv[2])
with gzip.open(path, "wb") as gz:
    with tarfile.open(fileobj=gz, mode="w") as tar:
        info = tarfile.TarInfo("slnfgen")
        info.size = size
        info.mode = 0o755
        tar.addfile(info, Zeros(size))
PY
}

# Replaces the linux-x64 archive of 0.2.0 with a zero-filled member of the given size, rewrites SHA256SUMS so that the digest
# is correct, and publishes 0.2.0 as the latest release. Only the size of the executable can make the install fail.
replace_with_zero_filled_member() {
    local site="$1"
    local size="$2"
    local folder="$site/download/v0.2.0"
    rm -f -- "$folder/slnfgen-0.2.0-linux-x64.tar.gz"
    make_zero_filled_tar_gz "$folder/slnfgen-0.2.0-linux-x64.tar.gz" "$size"
    bash "$scripts_dir/write-checksums.sh" "$folder" > /dev/null
    publish_latest "$site" 0.2.0
}

# Runs install.sh in the background and samples the size of the scratch temporary folder while it runs. Sets peak_kib to the
# largest size seen, and CAPTURED_OUT and CAPTURED_STATUS as run_install does.
run_install_sampling_peak()
{
    mkdir -p -- "$SCRATCH/home" "$SCRATCH/tmp"
    (
        env -i PATH="$PATH" HOME="$SCRATCH/home" TMPDIR="$SCRATCH/tmp" SLNFGEN_RELEASE_BASE_URL="$site_base" \
            sh "$scripts_dir/install.sh" "$@" > "$SCRATCH/install.out" 2>&1
        echo $? > "$SCRATCH/install.status"
    ) &
    local runner=$!
    peak_kib=0
    while kill -0 "$runner" 2> /dev/null; do
        local now
        now="$(du -sk -- "$SCRATCH/tmp" | cut -f 1)"
        if [ "$now" -gt "$peak_kib" ]; then
            peak_kib="$now"
        fi
        sleep 0.05
    done
    wait "$runner" 2> /dev/null || true
    CAPTURED_OUT="$(cat -- "$SCRATCH/install.out")"
    CAPTURED_STATUS="$(cat -- "$SCRATCH/install.status")"
}

# An executable that is larger than the limit is refused while it is extracted, so the scratch folder never holds more than
# the limit. The limit is 300 MiB, and the archive is far below its own 200 MiB limit, so only the executable check can refuse it.
test_install_sh_refuses_an_executable_larger_than_the_limit_and_keeps_the_disk_small()
{
    build_standard_site
    replace_with_zero_filled_member "$SCRATCH/site" 419430400
    serve_site
    mkdir -p -- "$SCRATCH/bin"
    printf 'previous\n' > "$SCRATCH/bin/slnfgen"
    run_install_sampling_peak --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "is larger than 314572800 bytes" "$CAPTURED_OUT"
    assert_eq "previous" "$(cat -- "$SCRATCH/bin/slnfgen")"
    assert_only_slnfgen_in "$SCRATCH/bin"
    assert_no_leftovers
    if [ "$peak_kib" -gt 317440 ]; then
        echo "    the scratch folder reached $peak_kib KiB, above the 310 MiB bound"
        exit 1
    fi
}

# A release base is an address, nothing more. A user name, a query or a fragment is refused, and a loopback host must be
# exactly 127.0.0.1 or localhost. Each address below looks like an allowed one to a prefix test. None may reach the server.
test_install_sh_refuses_release_bases_with_a_user_name_a_query_a_fragment_or_a_lookalike_host()
{
    serve_standard_site
    local base
    for base in \
        "http://127.0.0.1.evil.com" \
        "http://localhost@evil.com" \
        "http://127.0.0.1:80@evil" \
        "http://127.0.0.1:x@evil.example:8931/ok" \
        "https://user:pw@github.com/Endrelur/slnfgen/releases" \
        "https://x/?a=b" \
        "https://x/#f"; do
        run_install_with_base "$base" --dir "$SCRATCH/bin"
        if [ "$CAPTURED_STATUS" -ne 2 ]; then
            echo "    base [$base]: expected exit 2, got $CAPTURED_STATUS"
            echo "    output: $CAPTURED_OUT"
            exit 1
        fi
    done
    assert_no_file "$SCRATCH/bin/slnfgen"
    # The server answers GET / once when it starts, so only the release paths count as a request from the installer.
    if grep -Eq 'GET /(latest|download)/' "$SCRATCH/site.server.log"; then
        echo "    a request reached the local server, so a refused base was used:"
        cat -- "$SCRATCH/site.server.log"
        exit 1
    fi
}

# Text that comes from the server, such as a name in SHA256SUMS or the output of the downloaded program, is printed in error
# messages. An escape sequence or a bell in it must not reach the terminal, so each such byte is shown as '?'.
test_install_sh_prints_no_control_bytes_from_the_release_files()
{
    build_standard_site
    serve_site
    local bad_name
    bad_name="$(printf 'slnfgen-\033\007.tar.gz')"
    printf '%064d  %s\n' 0 "$bad_name" >> "$SCRATCH/site/latest/download/SHA256SUMS"
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "is not a slnfgen archive name" "$CAPTURED_OUT"
    assert_no_control_bytes

    stop_site
    build_standard_site
    local program=$'#!/bin/sh\nprintf \'\\033[31mhi\\007\\n\'\n'
    replace_archive "$SCRATCH/site" 0.2.0 linux-x64 slnfgen "$program"
    publish_latest "$SCRATCH/site" 0.2.0
    serve_site
    run_install --dir "$SCRATCH/bin"
    assert_status 1
    assert_contains "the archive holds slnfgen" "$CAPTURED_OUT"
    assert_no_control_bytes
}

assert_no_control_bytes()
{
    case "$CAPTURED_OUT" in
        *$'\033'* | *$'\007'*)
            echo "    the output holds an escape or a bell byte: $(printf '%s' "$CAPTURED_OUT" | od -c | head -3)"
            exit 1
            ;;
    esac
}

test_change_byte_at_always_changes_the_file_also_when_the_byte_is_already_ff()
{
    local value
    local before
    for value in 000 101 377; do
        head -c 200 /dev/zero > "$SCRATCH/blob"
        # shellcheck disable=SC2059  # the octal escape is the point of this format string.
        printf "\\$value" | dd of="$SCRATCH/blob" bs=1 seek=100 conv=notrunc 2> /dev/null
        before="$(digest_of "$SCRATCH/blob")"
        change_byte_at "$SCRATCH/blob" 100 || { echo "    change_byte_at failed for the byte $value"; exit 1; }
        if [ "$before" = "$(digest_of "$SCRATCH/blob")" ]; then
            echo "    the file stayed the same when its byte was $value"
            exit 1
        fi
        if [ "$(wc -c < "$SCRATCH/blob" | tr -d ' ')" != 200 ]; then
            echo "    the file size changed"
            exit 1
        fi
    done
}
