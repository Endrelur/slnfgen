#!/bin/sh
# Installs slnfgen from its GitHub release on Linux (x86_64, glibc) and macOS (arm64). It needs curl or wget, tar, and
# sha256sum or shasum, and it needs no root access. It downloads SHA256SUMS and the archive for this platform, checks the
# archive's SHA-256 digest, and only then reads the archive and puts the executable in the install folder. The downloaded
# program is not run before the digest check passes.
#
# Usage: install.sh [--version <version>] [--dir <folder>]
#        install.sh --help
# The default is the latest stable release, installed to $HOME/.local/bin. SLNFGEN_RELEASE_BASE_URL replaces the release
# base, for a mirror. It must start with https://, or be http://127.0.0.1 or http://localhost, which the tests use.
# Exit status: 0 when installed, 1 when a download, a check or the installation failed, 2 for a bad option or value.
# The release file names are described in docs/releasing.md, and install.ps1 is the Windows counterpart.
set -eu

readonly DEFAULT_RELEASE_BASE='https://github.com/Endrelur/slnfgen/releases'
readonly MAX_CHECKSUM_BYTES=1048576
readonly MAX_ARCHIVE_BYTES=209715200
# The largest executable that is extracted. It is the same 300 MiB limit as the update command.
readonly MAX_EXECUTABLE_BYTES=314572800
readonly NEWLINE='
'

requested_version=''
install_dir=''
release_base=''
base_protocol=''
rid=''
work_dir=''
install_temp=''
checksum_url=''
archive_name=''
archive_digest=''
archive_version=''
staged_executable=''
target=''
line_number=0
entry_count=0
entry_name=''
entry_digest=''
listed_names=''
listed_version=''
split_rid=''
split_version=''
download_url=''
download_target=''
download_limit=0

usage() {
    cat << 'USAGE'
Usage: install.sh [--version <version>] [--dir <folder>]

Installs slnfgen from its GitHub release into a folder you own. It needs no root access.

Options:
  --version <version>   Install this version, such as 0.1.0 or 0.2.0-rc.1. The default is the latest stable release.
  --dir <folder>        Install into this folder. The default is $HOME/.local/bin. The folder is created when needed.
  -h, --help            Show this help and exit.

Environment:
  SLNFGEN_RELEASE_BASE_URL   Use another release base, such as a mirror. It must start with https://.

Running it again installs the release over the existing file, so the same command also upgrades.
USAGE
}

fail() {
    printf 'install.sh: %s\n' "$*" >&2
    exit 1
}

usage_error() {
    printf 'install.sh: %s\n' "$*" >&2
    printf 'Run install.sh --help for the options.\n' >&2
    exit 2
}

has_command() {
    command -v "$1" > /dev/null 2>&1
}

# Makes text that came from a release file or from the downloaded program safe to print in a message: each byte outside
# printable ASCII is shown as '?', so an escape sequence or a bell cannot reach the terminal.
printable_text() {
    printf '%s' "$1" | LC_ALL=C tr -c '[:print:]' '?'
}

# A version is X.Y.Z or X.Y.Z-suffix. The character test runs first, so that a newline cannot slip past the pattern.
is_release_version() {
    case "$1" in
        '' | *[!0-9A-Za-z.-]*) return 1 ;;
    esac
    printf '%s\n' "$1" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$'
}

parse_arguments() {
    while [ "$#" -gt 0 ]; do
        case "$1" in
            --version)
                [ "$#" -ge 2 ] || usage_error "--version needs a version, such as 0.1.0"
                is_release_version "$2" || usage_error "'$2' is not a version. Use X.Y.Z or X.Y.Z-suffix, such as 0.1.0 or 0.2.0-rc.1."
                requested_version="$2"
                shift 2
                ;;
            --dir)
                [ "$#" -ge 2 ] || usage_error "--dir needs a folder"
                [ -n "$2" ] || usage_error "--dir needs a folder"
                install_dir="$2"
                shift 2
                ;;
            -h | --help)
                usage
                exit 0
                ;;
            *)
                usage_error "unknown option '$1'"
                ;;
        esac
    done
}

require_tools() {
    has_command tar || fail "tar is not installed."
    if ! has_command curl && ! has_command wget; then
        fail "neither curl nor wget is installed."
    fi
    # Checked before any download: a download that cannot be verified must not start.
    if ! has_command sha256sum && ! has_command shasum; then
        fail "neither sha256sum nor shasum is installed, so the download cannot be checked. Nothing was installed."
    fi
}

is_musl_linux() {
    has_command ldd || return 1
    ldd --version 2>&1 | grep -qi musl
}

detect_platform() {
    os_name="$(uname -s)"
    machine_name="$(uname -m)"
    case "$os_name:$machine_name" in
        Linux:x86_64 | Linux:amd64)
            if is_musl_linux; then
                fail "slnfgen has no build for musl Linux (Alpine). Supported: linux-x64 (glibc), osx-arm64, win-x64 (install.ps1)."
            fi
            rid='linux-x64'
            ;;
        Darwin:arm64)
            rid='osx-arm64'
            ;;
        *)
            fail "slnfgen has no build for $os_name $machine_name. Supported: linux-x64, osx-arm64, win-x64 (install.ps1)."
            ;;
    esac
}

# The base is checked before any request. An http address is allowed only for the loopback hosts that the tests use.
choose_release_base() {
    release_base="${SLNFGEN_RELEASE_BASE_URL:-$DEFAULT_RELEASE_BASE}"
    release_base="${release_base%/}"
    if printf '%s' "$release_base" | LC_ALL=C grep -q '[^[:graph:]]'; then
        usage_error "SLNFGEN_RELEASE_BASE_URL contains a space or a control character."
    fi
    # A user name, a query or a fragment would let the request reach another host than the one that reads as the base.
    case "$release_base" in
        *[@?#]*)
            usage_error "SLNFGEN_RELEASE_BASE_URL may not contain a user name, a query or a fragment: $release_base"
            ;;
    esac
    case "$release_base" in
        https://?*)
            base_protocol='=https'
            ;;
        *)
            # The host must be exactly the loopback name, followed by a port, a path or the end of the address.
            if ! printf '%s' "$release_base" | grep -Eq '^http://(127\.0\.0\.1|localhost)(:[0-9]+)?(/|$)'; then
                usage_error "SLNFGEN_RELEASE_BASE_URL must start with https:// (http://127.0.0.1 and http://localhost are for tests): $release_base"
            fi
            base_protocol='=http,https'
            ;;
    esac
}

choose_install_dir() {
    if [ -n "$install_dir" ]; then
        return 0
    fi
    [ -n "${HOME:-}" ] || fail "HOME is not set, so the default folder is unknown. Give a folder with --dir."
    install_dir="$HOME/.local/bin"
}

# Downloads a URL to a file, with the limits of this script. The body is never read beyond the limit.
download() {
    download_url="$1"
    download_target="$2"
    download_limit="$3"
    if has_command curl; then
        curl -fsSL --proto "$base_protocol" --proto-redir "$base_protocol" --max-redirs 5 \
            --connect-timeout 15 --max-time 300 --max-filesize "$download_limit" \
            -o "$download_target" "$download_url" || fail "could not download $download_url. Nothing was installed."
        check_download_size
    else
        download_with_wget
    fi
}

check_download_size() {
    download_size="$(wc -c < "$download_target" | tr -d ' ')"
    if [ "$download_size" -gt "$download_limit" ]; then
        rm -f -- "$download_target"
        fail "$download_url is larger than $download_limit bytes. Nothing was installed."
    fi
}

# wget has no size limit of its own, so head stops the copy at the limit. The exit status of wget is written to a file,
# because a pipeline reports only the status of its last command.
download_with_wget() {
    wget_status_file="$work_dir/wget.status"
    (
        wget_exit=0
        wget -q --max-redirect=5 --timeout=300 --tries=1 -O - "$download_url" || wget_exit=$?
        printf '%s\n' "$wget_exit" > "$wget_status_file"
    ) | head -c "$((download_limit + 1))" > "$download_target"
    check_download_size
    wget_exit="$(cat "$wget_status_file")"
    if [ "$wget_exit" -ne 0 ]; then
        fail "could not download $download_url. Nothing was installed."
    fi
}

fetch_checksums() {
    if [ -n "$requested_version" ]; then
        checksum_url="$release_base/download/v$requested_version/SHA256SUMS"
    else
        checksum_url="$release_base/latest/download/SHA256SUMS"
    fi
    printf 'Downloading %s\n' "$checksum_url"
    download "$checksum_url" "$work_dir/SHA256SUMS" "$MAX_CHECKSUM_BYTES"
}

# Sets archive_name, archive_digest and archive_version for this platform from the name and version pattern of the
# release archives. The rules match ReleaseArchives in the release code: a name that is not an archive of a known
# platform, two versions in one list, and a missing archive for this platform all stop the install.
read_checksums() {
    checksums_file="$1"
    while IFS= read -r raw_line || [ -n "$raw_line" ]; do
        line_number=$((line_number + 1))
        line="$(printf '%s' "$raw_line" | tr -d '\r')"
        if [ -z "$line" ]; then
            continue
        fi
        entry_digest="$(printf '%s' "$line" | cut -c 1-64)"
        entry_separator="$(printf '%s' "$line" | cut -c 65-66)"
        entry_name="$(printf '%s' "$line" | cut -c 67-)"
        check_checksum_line_shape
        if printf '%s' "$listed_names" | grep -Fxq -- "$entry_name"; then
            fail "SHA256SUMS lists $(printable_text "$entry_name") twice. Nothing was installed."
        fi
        listed_names="$listed_names$entry_name$NEWLINE"
        entry_count=$((entry_count + 1))
        case "$entry_name" in
            slnfgen-*.tar.gz | slnfgen-*.zip) note_archive_entry ;;
        esac
    done < "$checksums_file"
    check_checksum_list
}

check_checksum_line_shape() {
    case "$entry_digest" in
        *[!0-9a-f]* | '') fail_checksum_format ;;
    esac
    [ "${#entry_digest}" -eq 64 ] || fail_checksum_format
    case "$entry_separator" in
        '  ' | ' *') ;;
        *) fail_checksum_format ;;
    esac
    case "$entry_name" in
        '' | */* | *\\*) fail_checksum_format ;;
    esac
}

fail_checksum_format() {
    fail "SHA256SUMS line $line_number is not in the sha256sum format: a digest, two spaces and a file name. Nothing was installed."
}

# Splits slnfgen-<version>-<rid>.<ext> into split_version and split_rid. It returns 1 for any other name.
split_archive_name() {
    split_rest="${1#slnfgen-}"
    case "$split_rest" in
        *-linux-x64.tar.gz) split_rid='linux-x64'; split_suffix='-linux-x64.tar.gz' ;;
        *-osx-arm64.tar.gz) split_rid='osx-arm64'; split_suffix='-osx-arm64.tar.gz' ;;
        *-win-x64.zip) split_rid='win-x64'; split_suffix='-win-x64.zip' ;;
        *) return 1 ;;
    esac
    split_version="${split_rest%"$split_suffix"}"
    is_release_version "$split_version"
}

note_archive_entry() {
    split_archive_name "$entry_name" \
        || fail "SHA256SUMS lists '$(printable_text "$entry_name")', which is not a slnfgen archive name for a supported platform. Nothing was installed."
    if [ -z "$listed_version" ]; then
        listed_version="$split_version"
    elif [ "$listed_version" != "$split_version" ]; then
        fail "SHA256SUMS lists archives of more than one version ($listed_version and $split_version). The release is damaged. Nothing was installed."
    fi
    if [ "$split_rid" = "$rid" ]; then
        archive_name="$entry_name"
        archive_digest="$entry_digest"
        archive_version="$split_version"
    fi
}

check_checksum_list() {
    if [ "$entry_count" -eq 0 ]; then
        fail "SHA256SUMS lists no files. Nothing was installed."
    fi
    if [ -n "$requested_version" ]; then
        if [ -n "$listed_version" ] && [ "$listed_version" != "$requested_version" ]; then
            fail "Release $requested_version lists archives for $listed_version. Nothing was installed."
        fi
        if [ -z "$archive_name" ]; then
            fail "Release $requested_version lists no archive for $rid. Nothing was installed."
        fi
        return 0
    fi
    case "$listed_version" in
        *-*)
            fail "The latest release is the pre-release $listed_version. install.sh installs stable releases. Use --version to install a pre-release."
            ;;
    esac
    if [ -z "$archive_name" ]; then
        fail "The latest release lists no archive for $rid. Nothing was installed."
    fi
}

fetch_archive() {
    archive_url="$release_base/download/v$archive_version/$archive_name"
    printf 'Downloading %s\n' "$archive_url"
    download "$archive_url" "$work_dir/$archive_name" "$MAX_ARCHIVE_BYTES"
}

sha256_of() {
    if has_command sha256sum; then
        sha256sum -- "$1" | cut -d ' ' -f 1
    else
        shasum -a 256 -- "$1" | cut -d ' ' -f 1
    fi
}

verify_archive_digest() {
    actual_digest="$(sha256_of "$work_dir/$archive_name")"
    if [ "$actual_digest" != "$archive_digest" ]; then
        fail "The download of $archive_name does not match its SHA-256 digest in SHA256SUMS. Nothing was installed. Run install.sh again. If it repeats, report it, because the release may be damaged."
    fi
}

# The archive holds the executable, LICENSE and README.md, as build-release packages it. Each name may appear once, and
# nothing else may be in the archive. The listing runs before anything is extracted, so a member with a path that leaves
# the folder, a link, or an extra file is refused while nothing is written.
check_archive_members() {
    members_file="$work_dir/members.txt"
    verbose_file="$work_dir/members-verbose.txt"
    tar -tzf "$work_dir/$archive_name" > "$members_file" 2> /dev/null \
        || fail "The archive $archive_name is not a readable .tar.gz. Nothing was installed."
    tar -tvzf "$work_dir/$archive_name" > "$verbose_file" 2> /dev/null \
        || fail "The archive $archive_name is not a readable .tar.gz. Nothing was installed."
    while IFS= read -r member_name; do
        case "$member_name" in
            slnfgen | LICENSE | README.md) ;;
            *) fail_archive_members ;;
        esac
    done < "$members_file"
    if [ -n "$(sort "$members_file" | uniq -d)" ] || ! grep -qx 'slnfgen' "$members_file"; then
        fail_archive_members
    fi
    if grep -vq '^-' "$verbose_file"; then
        fail "The slnfgen or a document in the archive $archive_name is not a regular file. Nothing was installed."
    fi
}

fail_archive_members() {
    fail "The archive $archive_name must hold slnfgen, LICENSE and README.md, each once, and nothing else. It holds: $(printable_text "$(tr '\n' ' ' < "$members_file")"). Nothing was installed."
}

# The member goes to stdout and through head, which stops it at one byte over the limit, so a member of any size cannot fill
# the folder. tar stops when head closes the pipe. The status of tar is written to a file, because a pipeline reports only
# the status of its last command, as download_with_wget does. The size is checked on the written file. head -c is in GNU,
# BSD and busybox, the systems that the installer runs on.
extract_executable() {
    extract_dir="$work_dir/extract"
    mkdir -p -- "$extract_dir"
    staged_executable="$extract_dir/slnfgen"
    extract_status_file="$work_dir/extract.status"
    (
        extract_exit=0
        tar -xzOf "$work_dir/$archive_name" slnfgen 2> /dev/null || extract_exit=$?
        printf '%s\n' "$extract_exit" > "$extract_status_file"
    ) | head -c "$((MAX_EXECUTABLE_BYTES + 1))" > "$staged_executable"
    extracted_size="$(wc -c < "$staged_executable" | tr -d ' ')"
    if [ "$extracted_size" -gt "$MAX_EXECUTABLE_BYTES" ]; then
        rm -f -- "$staged_executable"
        fail "the slnfgen in the archive is larger than $MAX_EXECUTABLE_BYTES bytes. Nothing was installed."
    fi
    if [ "$(cat "$extract_status_file")" -ne 0 ]; then
        fail "could not extract slnfgen from $archive_name. Nothing was installed."
    fi
    chmod 755 -- "$staged_executable"
}

# The first run of the downloaded program. It happens only after the digest and the archive listing passed, and before
# the install folder is touched, so a broken new build cannot replace a working install.
check_staged_version() {
    staged_output="$("$staged_executable" --version 2>&1)" \
        || fail "the new slnfgen did not run: $(printable_text "$staged_output"). Nothing was installed."
    if [ "$(printf '%s' "$staged_output" | tr -d '\r')" != "$archive_version" ]; then
        fail "the archive holds slnfgen '$(printable_text "$staged_output")', not $archive_version. Nothing was installed."
    fi
}

# Copies the file next to the target and renames it over the target, so that a reader sees the old file or the new one.
install_executable() {
    mkdir -p -- "$install_dir" || fail "could not create $install_dir. Nothing was installed. Choose another folder with --dir."
    install_dir="$(cd -- "$install_dir" && pwd)"
    target="$install_dir/slnfgen"
    if [ -d "$target" ]; then
        fail "$target is a folder. Nothing was installed. Choose another folder with --dir."
    fi
    # mktemp creates the name exclusively, so a symlink that someone planted at a guessable name cannot receive the copy.
    install_temp="$(mktemp "$install_dir/.slnfgen-install.XXXXXX")" \
        || fail "could not create a file in $install_dir. Nothing was installed. Choose another folder with --dir."
    cp -- "$staged_executable" "$install_temp" \
        || fail "could not write to $install_dir. Nothing was installed. Choose another folder with --dir."
    chmod 755 -- "$install_temp"
    mv -f -- "$install_temp" "$target" || fail "could not replace $target. Nothing was installed."
    install_temp=''
}

check_installed_version() {
    installed_output="$("$target" --version 2>&1)" || fail "the installed $target did not run: $installed_output"
    if [ "$(printf '%s' "$installed_output" | tr -d '\r')" != "$archive_version" ]; then
        fail "the installed $target reports '$installed_output', not $archive_version."
    fi
}

print_path_hint() {
    case ":$PATH:" in
        *":$install_dir:"*) ;;
        *)
            printf 'Note: %s is not on your PATH. Add this line to your shell profile, then open a new terminal:\n' "$install_dir"
            printf '  export PATH="%s:\044PATH"\n' "$install_dir"
            ;;
    esac
}

cleanup() {
    if [ -n "${install_temp:-}" ]; then
        rm -f -- "$install_temp"
    fi
    if [ -n "${work_dir:-}" ]; then
        rm -rf -- "$work_dir"
    fi
}

main() {
    parse_arguments "$@"
    require_tools
    detect_platform
    choose_release_base
    choose_install_dir

    work_dir="$(mktemp -d "${TMPDIR:-/tmp}/slnfgen-install.XXXXXX")"
    trap cleanup EXIT
    trap 'exit 130' INT
    trap 'exit 143' TERM

    fetch_checksums
    read_checksums "$work_dir/SHA256SUMS"
    fetch_archive
    verify_archive_digest
    check_archive_members
    extract_executable
    check_staged_version
    install_executable
    check_installed_version
    printf 'Installed slnfgen %s to %s/slnfgen\n' "$archive_version" "$install_dir"
    print_path_hint
}

main "$@"
