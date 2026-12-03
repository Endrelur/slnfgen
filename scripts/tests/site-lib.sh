#!/usr/bin/env bash
# Helpers for the tests that serve a fake release tree on 127.0.0.1: scripts/tests/test-install-sh.sh and the end-to-end
# run scripts/tests/e2e-update.sh, which the install-e2e CI job runs on Linux, macOS and Windows (Git Bash). The file is
# sourced, not run. The functions that start a server set site_pid and site_base for the caller.
# shellcheck disable=SC2034  # site_pid and site_base are read by the files that source this file.

site_lib_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
site_scripts_dir="$(cd "$site_lib_dir/.." && pwd)"
site_pid=""
site_base=""
python_cmd=""

# Sets python_cmd to a Python 3 interpreter. Windows runners often have python but not python3, and python3 there can be
# a launcher stub that fails, so each candidate is run once.
find_python() {
    local candidate
    for candidate in python3 python; do
        if "$candidate" -c 'import sys; sys.exit(0 if sys.version_info[0] >= 3 else 1)' > /dev/null 2>&1; then
            python_cmd="$candidate"
            return 0
        fi
    done
    echo "no Python 3 interpreter (python3 or python) is on PATH" >&2
    return 1
}

# Changes the byte at an offset of a file to a different value, so that the file's digest always changes. A fixed
# replacement value does not: when the byte already has that value, the file stays the same and a test that expects a
# checksum failure passes the update instead (this happened on macOS, where byte 100 of the archive was already 0xFF).
change_byte_at() {
    local path="$1"
    local offset="$2"
    local original
    local replacement
    original="$(dd if="$path" bs=1 skip="$offset" count=1 2> /dev/null | od -An -tu1 | tr -d ' \n')"
    if [ -z "$original" ]; then
        echo "change_byte_at: $path has no byte at offset $offset" >&2
        return 1
    fi
    replacement=$(((original + 1) % 256))
    # shellcheck disable=SC2059  # the octal escape is the point of this format string.
    printf "\\$(printf '%03o' "$replacement")" | dd of="$path" bs=1 seek="$offset" conv=notrunc 2> /dev/null
}

# Prints the SHA-256 digest of a file, with whichever tool the system has.
digest_of() {
    if command -v sha256sum > /dev/null 2>&1; then
        sha256sum -- "$1" | cut -d ' ' -f 1
    else
        shasum -a 256 -- "$1" | cut -d ' ' -f 1
    fi
}

# Writes a fake slnfgen: a shell script that prints its version for --version. When SLNFGEN_FAKE_MARKER is set, it appends
# a line to that file each time it runs, so that a test can see whether the program was started at all.
write_fake_executable() {
    local path="$1"
    local version="$2"
    cat > "$path" << FAKE
#!/bin/sh
if [ -n "\${SLNFGEN_FAKE_MARKER:-}" ]; then
    echo ran >> "\$SLNFGEN_FAKE_MARKER"
fi
case "\$1" in
    --version) echo "$version" ;;
    *) echo "fake slnfgen \$*" ;;
esac
FAKE
    chmod 0755 -- "$path"
}

# Builds one release folder, <site>/download/v<version>, with a fake executable per platform: linux-x64 and osx-arm64 get
# "slnfgen", win-x64 gets "slnfgen.exe". The archives come from package-release.sh and SHA256SUMS from write-checksums.sh,
# the same scripts as the release workflow. With no platform names, all three are built.
build_fake_release() {
    local site="$1"
    local version="$2"
    local rid
    local publish
    shift 2
    if [ "$#" -eq 0 ]; then
        set -- linux-x64 osx-arm64 win-x64
    fi
    local release_dir="$site/download/v$version"
    mkdir -p -- "$release_dir"
    for rid in "$@"; do
        publish="$site-publish/$version/$rid"
        mkdir -p -- "$publish"
        if [ "$rid" = "win-x64" ]; then
            write_fake_executable "$publish/slnfgen.exe" "$version"
        else
            write_fake_executable "$publish/slnfgen" "$version"
        fi
        bash "$site_scripts_dir/package-release.sh" "$version" "$rid" "$publish" "$release_dir" > /dev/null
    done
    bash "$site_scripts_dir/write-checksums.sh" "$release_dir" > /dev/null
}

# Makes a version the latest release: the files of <site>/download/v<version> are copied to <site>/latest/download.
publish_latest() {
    local site="$1"
    local version="$2"
    mkdir -p -- "$site/latest/download"
    cp -- "$site/download/v$version/"* "$site/latest/download/"
}

# Writes a .tar.gz from name and content pairs. A name that starts with @ is a symbolic link to the content (its target).
# The tests use it for archives that the release tool never writes: extra members, links and names that leave the folder.
make_tar_gz() {
    if [ -z "$python_cmd" ]; then
        find_python || return 1
    fi
    "$python_cmd" - "$@" << 'PY'
import io
import sys
import tarfile

out = sys.argv[1]
pairs = sys.argv[2:]
with tarfile.open(out, "w:gz") as archive:
    for name, content in zip(pairs[0::2], pairs[1::2]):
        if name.startswith("@"):
            info = tarfile.TarInfo(name[1:])
            info.type = tarfile.SYMTYPE
            info.linkname = content
            archive.addfile(info)
        else:
            raw = content.encode("utf-8")
            info = tarfile.TarInfo(name)
            info.size = len(raw)
            info.mode = 0o755
            archive.addfile(info, io.BytesIO(raw))
PY
}

# Serves a folder on 127.0.0.1 with python's http.server, on a free port, and waits until it answers. The log is written
# next to the folder, as <folder>.server.log. The caller stops the server with stop_site.
start_site() {
    local site="$1"
    local port
    find_python || return 1
    port="$("$python_cmd" -c 'import socket; s = socket.socket(); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1]); s.close()')"
    (cd -- "$site" && exec "$python_cmd" -m http.server --bind 127.0.0.1 "$port") > "$site.server.log" 2>&1 &
    site_pid=$!
    site_base="http://127.0.0.1:$port"
    local attempt
    for attempt in $(seq 1 50); do
        if "$python_cmd" -c 'import sys, urllib.request; urllib.request.urlopen(sys.argv[1], timeout=2)' "$site_base/" > /dev/null 2>&1; then
            return 0
        fi
        sleep 0.2
    done
    echo "the local release server did not answer at $site_base" >&2
    return 1
}

stop_site() {
    if [ -n "$site_pid" ]; then
        kill "$site_pid" 2> /dev/null || true
        wait "$site_pid" 2> /dev/null || true
        site_pid=""
    fi
}
