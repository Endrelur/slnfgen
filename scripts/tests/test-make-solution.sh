#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/make-solution.py. Each test builds a small repository in its scratch folder and compares the written
# .slnx with the text written down here.

make_solution_tool="$scripts_dir/make-solution.py"

# Writes an empty project file at the given path below the repository, creating its folders.
write_empty_project() {
    mkdir -p "$(dirname "$1")"
    : > "$1"
}

test_make_solution_lists_projects_in_sorted_order_and_skips_build_output() {
    local repo="$SCRATCH/repo"
    write_empty_project "$repo/src/zeta/Zeta.csproj"
    write_empty_project "$repo/src/Alpha/Alpha.csproj"
    write_empty_project "$repo/tests/Alpha/Alpha.csproj"
    write_empty_project "$repo/Root.csproj"
    write_empty_project "$repo/bin/Debug/Built.csproj"
    write_empty_project "$repo/obj/Generated.csproj"
    write_empty_project "$repo/.hidden/Hidden.csproj"
    write_empty_project "$repo/src/Alpha/readme.txt"

    python3 "$make_solution_tool" --repo "$repo" --output "$SCRATCH/out.slnx" > /dev/null || return 1

    cat > "$SCRATCH/expected.slnx" << 'EXPECTED'
<Solution>
  <Project Path="Root.csproj" />
  <Folder Name="/src/Alpha/">
    <Project Path="src/Alpha/Alpha.csproj" />
  </Folder>
  <Folder Name="/src/zeta/">
    <Project Path="src/zeta/Zeta.csproj" />
  </Folder>
  <Folder Name="/tests/Alpha/">
    <Project Path="tests/Alpha/Alpha.csproj" />
  </Folder>
</Solution>
EXPECTED
    diff -u "$SCRATCH/expected.slnx" "$SCRATCH/out.slnx" || return 1
}

test_make_solution_gives_the_same_bytes_on_every_run() {
    local repo="$SCRATCH/repo"
    write_empty_project "$repo/a/One.csproj"
    write_empty_project "$repo/b/One.csproj"
    python3 "$make_solution_tool" --repo "$repo" --output "$SCRATCH/first.slnx" > /dev/null || return 1
    python3 "$make_solution_tool" --repo "$repo" --output "$SCRATCH/second.slnx" > /dev/null || return 1
    cmp -s "$SCRATCH/first.slnx" "$SCRATCH/second.slnx" || {
        echo "    the two runs wrote different bytes"
        return 1
    }
}

test_make_solution_keeps_projects_with_the_same_name_in_their_own_folders() {
    local repo="$SCRATCH/repo"
    write_empty_project "$repo/a/Same.csproj"
    write_empty_project "$repo/b/Same.csproj"
    python3 "$make_solution_tool" --repo "$repo" --output "$SCRATCH/out.slnx" > /dev/null || return 1
    grep -q '<Folder Name="/a/">' "$SCRATCH/out.slnx" || return 1
    grep -q '<Folder Name="/b/">' "$SCRATCH/out.slnx" || return 1
}

test_make_solution_refuses_a_missing_repository() {
    local status=0
    python3 "$make_solution_tool" --repo "$SCRATCH/missing" --output "$SCRATCH/out.slnx" > /dev/null 2>&1 || status=$?
    [ "$status" -eq 2 ] || {
        echo "    expected exit 2, got $status"
        return 1
    }
    [ ! -e "$SCRATCH/out.slnx" ] || return 1
}

test_make_solution_fails_when_no_project_exists() {
    local repo="$SCRATCH/repo"
    mkdir -p "$repo/empty"
    local status=0
    python3 "$make_solution_tool" --repo "$repo" --output "$SCRATCH/out.slnx" > /dev/null 2>&1 || status=$?
    [ "$status" -eq 1 ] || {
        echo "    expected exit 1, got $status"
        return 1
    }
}

test_make_solution_refuses_a_folder_name_with_a_control_character() {
    local repo="$SCRATCH/repo"
    local control_folder
    control_folder="$repo/bad$(printf '\001')name"
    mkdir -p "$control_folder"
    echo '<Project Sdk="Microsoft.NET.Sdk" />' > "$control_folder/X.csproj"
    local status=0
    local stderr
    stderr="$(python3 "$make_solution_tool" --repo "$repo" --output "$SCRATCH/out.slnx" 2>&1 > /dev/null)" || status=$?
    [ "$status" -eq 2 ] || {
        echo "    expected exit 2, got $status"
        return 1
    }
    case "$stderr" in
        *"control character"*) ;;
        *)
            echo "    expected the refusal to name the control character: $stderr"
            return 1
            ;;
    esac
    [ ! -e "$SCRATCH/out.slnx" ] || return 1
}
