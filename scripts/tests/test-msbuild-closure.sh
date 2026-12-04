#!/usr/bin/env bash
# shellcheck disable=SC2154  # scripts_dir, repo_root and SCRATCH are set by lib.sh and run.sh.
# Tests for scripts/msbuild_closure.py. Every test builds a small synthetic repository in its scratch folder, so the
# expected closures and defining files are written down here. The tests that evaluate projects need dotnet and skip
# (exit 77, reported as skipped by run.sh) when dotnet is not on PATH.

msbuild_tool="$scripts_dir/msbuild_closure.py"

# Skips the calling test with a clear message when dotnet is missing.
require_dotnet() {
    if ! command -v dotnet > /dev/null 2>&1; then
        echo "    skipped: dotnet is not on PATH, and this test evaluates projects with MSBuild"
        exit 77
    fi
}

# Writes a minimal SDK-style project. The optional second argument is one line of body, placed before the closing tag.
write_sdk_project() {
    local path="$1"
    local body="${2:-}"
    {
        echo '<Project Sdk="Microsoft.NET.Sdk">'
        echo '  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>'
        if [ -n "$body" ]; then
            printf '  %s\n' "$body"
        fi
        echo '</Project>'
    } > "$path"
}

# Builds the synthetic repository at $1. Its references, all evaluated by MSBuild:
#   A -> B (A.csproj), A -> Orphan (A.csproj; Orphan is in no solution)
#   B -> C (B.csproj, ReferenceOutputAssembly=false)
#   C -> E (through the explicit import chain build/chain-a.targets -> build/chain-b.targets)
#   every project except C and D -> D (Directory.Build.targets, condition on $(MSBuildProjectName))
#   Broken imports a file that does not exist (MSB4019).
make_synthetic_repo() {
    local repo="$1"
    mkdir -p "$repo/A" "$repo/B" "$repo/C" "$repo/D" "$repo/E" "$repo/Orphan" "$repo/Broken" "$repo/build"
    cat > "$repo/Synth.slnx" << 'EOF'
<Solution>
  <Project Path="A/A.csproj" />
  <Project Path="B/B.csproj" />
  <Project Path="C/C.csproj" />
  <Project Path="D/D.csproj" />
  <Project Path="E/E.csproj" />
</Solution>
EOF
    cat > "$repo/Directory.Build.targets" << 'EOF'
<Project>
  <ItemGroup Condition="'$(MSBuildProjectName)' != 'C' And '$(MSBuildProjectName)' != 'D'">
    <ProjectReference Include="$(MSBuildThisFileDirectory)D/D.csproj" />
  </ItemGroup>
</Project>
EOF
    cat > "$repo/build/chain-a.targets" << 'EOF'
<Project>
  <Import Project="chain-b.targets" />
</Project>
EOF
    cat > "$repo/build/chain-b.targets" << 'EOF'
<Project>
  <ItemGroup>
    <ProjectReference Include="$(MSBuildThisFileDirectory)../E/E.csproj" />
  </ItemGroup>
</Project>
EOF
    write_sdk_project "$repo/A/A.csproj" '<ItemGroup><ProjectReference Include="../B/B.csproj" /><ProjectReference Include="../Orphan/Orphan.csproj" /></ItemGroup>'
    write_sdk_project "$repo/B/B.csproj" '<ItemGroup><ProjectReference Include="../C/C.csproj" ReferenceOutputAssembly="false" /></ItemGroup>'
    write_sdk_project "$repo/C/C.csproj" '<Import Project="../build/chain-a.targets" />'
    write_sdk_project "$repo/D/D.csproj"
    write_sdk_project "$repo/E/E.csproj"
    write_sdk_project "$repo/Orphan/Orphan.csproj"
    write_sdk_project "$repo/Broken/Broken.csproj" '<Import Project="missing.props" />'
}

# Prints the closure of one start project, as the closure list of the JSON output: $1 JSON file, $2 start path.
closure_of() {
    python3 -c 'import json, sys
print(" ".join(json.load(open(sys.argv[1]))["closures"][sys.argv[2]]["closure"]))' "$1" "$2"
}

# Prints whether the closure of one start project is complete: $1 JSON file, $2 start path.
closure_complete_of() {
    python3 -c 'import json, sys
print(json.load(open(sys.argv[1]))["closures"][sys.argv[2]]["complete"])' "$1" "$2"
}

# Prints the edges of one project, one JSON object per line: $1 JSON file, $2 project path.
edges_of() {
    python3 -c 'import json, sys
for edge in json.load(open(sys.argv[1]))["edges"].get(sys.argv[2], []):
    print(json.dumps(edge, sort_keys=True))' "$1" "$2"
}

# Prints the warnings of one kind, one per line: $1 JSON file, $2 kind.
warnings_of_kind() {
    python3 -c 'import json, sys
for warning in json.load(open(sys.argv[1]))["warnings"]:
    if warning["kind"] == sys.argv[2]:
        print(json.dumps(warning, sort_keys=True))' "$1" "$2"
}

# Prints one value of the JSON output: $1 JSON file, then the keys to follow.
json_value() {
    python3 -c 'import json, sys
data = json.load(open(sys.argv[1]))
for key in sys.argv[2:]:
    data = data[key]
print(json.dumps(data, sort_keys=True))' "$@"
}

# Prints a digest of every file and folder of a tree, so that a test can show that a folder did not change.
tree_digest() {
    python3 -c 'import hashlib, os, sys
root = sys.argv[1]
digest = hashlib.sha256()
for folder, folders, files in os.walk(root):
    folders.sort()
    for name in sorted(folders + files):
        path = os.path.join(folder, name)
        digest.update(os.path.relpath(path, root).encode("utf-8"))
        if os.path.isfile(path) and not os.path.islink(path):
            with open(path, "rb") as handle:
                digest.update(handle.read())
print(digest.hexdigest())' "$1"
}

test_msbuild_closure_help_names_every_documented_option()
{
    capture python3 "$msbuild_tool" --help
    assert_status 0
    python3 -c 'import re, sys
docstring = open(sys.argv[1], encoding="utf-8").read().split(chr(34) * 3)[1]
documented = sorted(set(re.findall(r"--[a-z][a-z-]*", docstring)))
help_text = sys.argv[2]
missing = [option for option in documented if option not in help_text]
if not documented or missing:
    print("    documented options missing from --help: " + " ".join(missing))
    sys.exit(1)' "$msbuild_tool" "$CAPTURED_OUT"
}

test_msbuild_closure_usage_errors_exit_2()
{
    local repo="$SCRATCH/repo"
    make_synthetic_repo "$repo"

    capture python3 "$msbuild_tool" --solution Synth.slnx
    assert_status 2

    capture python3 "$msbuild_tool" --repo "$repo" --solution Synth.slnx --projects A/A.csproj
    assert_status 2

    capture python3 "$msbuild_tool" --repo "$repo" --solution Synth.slnx --start Nope
    assert_status 2

    capture python3 "$msbuild_tool" --repo "$repo" --projects A/A.csproj --property "Bad;Value=1"
    assert_status 2

    capture python3 "$msbuild_tool" --repo "$repo" --solution Synth.slnx --json "$repo/out.json"
    assert_status 2
    assert_no_file "$repo/out.json"
}

test_msbuild_closure_without_dotnet_exits_3()
{
    local repo="$SCRATCH/repo"
    local empty_bin="$SCRATCH/empty-bin"
    local python_path
    make_synthetic_repo "$repo"
    mkdir -p "$empty_bin"
    python_path="$(command -v python3)"

    capture env PATH="$empty_bin" "$python_path" "$msbuild_tool" --repo "$repo" --solution Synth.slnx
    assert_status 3
    assert_contains "dotnet" "$CAPTURED_OUT"
}

test_msbuild_closure_unsatisfiable_sdk_pin_exits_3()
{
    local repo="$SCRATCH/repo"
    local fake_bin="$SCRATCH/fake-bin"
    make_synthetic_repo "$repo"
    mkdir -p "$fake_bin"
    printf '#!/usr/bin/env bash\necho "A compatible .NET SDK was not found." >&2\nexit 155\n' > "$fake_bin/dotnet"
    chmod +x "$fake_bin/dotnet"

    capture env PATH="$fake_bin:$PATH" python3 "$msbuild_tool" --repo "$repo" --solution Synth.slnx
    assert_status 3
    assert_contains "compatible .NET SDK was not found" "$CAPTURED_OUT"
}

test_msbuild_closure_solution_closures_and_defining_files()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    make_synthetic_repo "$repo"

    capture python3 "$msbuild_tool" --repo "$repo" --solution Synth.slnx --json "$SCRATCH/out.json"
    assert_status 0
    assert_eq "A/A.csproj B/B.csproj C/C.csproj D/D.csproj E/E.csproj" "$(closure_of "$SCRATCH/out.json" A/A.csproj)"
    assert_eq "0" "$(json_value "$SCRATCH/out.json" tool evaluatedAlone)"
    assert_eq "B/B.csproj C/C.csproj D/D.csproj E/E.csproj" "$(closure_of "$SCRATCH/out.json" B/B.csproj)"
    assert_eq "C/C.csproj D/D.csproj E/E.csproj" "$(closure_of "$SCRATCH/out.json" C/C.csproj)"
    assert_eq "D/D.csproj" "$(closure_of "$SCRATCH/out.json" D/D.csproj)"
    assert_eq "D/D.csproj E/E.csproj" "$(closure_of "$SCRATCH/out.json" E/E.csproj)"
    assert_eq "True" "$(closure_complete_of "$SCRATCH/out.json" A/A.csproj)"

    # Edges are sorted by target, then by the file that defines them.
    assert_eq '{"definedBy": "A/A.csproj", "inScope": true, "to": "B/B.csproj"}
{"definedBy": "Directory.Build.targets", "inScope": true, "to": "D/D.csproj"}
{"definedBy": "A/A.csproj", "inScope": false, "to": "Orphan/Orphan.csproj"}' "$(edges_of "$SCRATCH/out.json" A/A.csproj)"
    assert_eq '{"definedBy": "B/B.csproj", "inScope": true, "to": "C/C.csproj"}
{"definedBy": "Directory.Build.targets", "inScope": true, "to": "D/D.csproj"}' "$(edges_of "$SCRATCH/out.json" B/B.csproj)"
    assert_eq '{"definedBy": "build/chain-b.targets", "inScope": true, "to": "E/E.csproj"}' "$(edges_of "$SCRATCH/out.json" C/C.csproj)"
    assert_eq '{"definedBy": "Directory.Build.targets", "inScope": true, "to": "D/D.csproj"}' "$(edges_of "$SCRATCH/out.json" E/E.csproj)"
    assert_eq "" "$(edges_of "$SCRATCH/out.json" D/D.csproj)"
}

test_msbuild_closure_multi_targeted_project_is_evaluated_in_the_batch()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    mkdir -p "$repo/M" "$repo/N"
    write_sdk_project "$repo/N/N.csproj"
    cat > "$repo/M/M.csproj" << 'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFrameworks>net10.0;net9.0</TargetFrameworks></PropertyGroup>
  <ItemGroup Condition="'$(TargetFramework)' == 'net9.0'">
    <ProjectReference Include="../N/N.csproj" />
  </ItemGroup>
</Project>
EOF

    capture python3 "$msbuild_tool" --repo "$repo" --projects M/M.csproj N/N.csproj --json "$SCRATCH/out.json"
    assert_status 0
    assert_eq "M/M.csproj N/N.csproj" "$(closure_of "$SCRATCH/out.json" M/M.csproj)"
    assert_eq '{"definedBy": "M/M.csproj", "inScope": true, "to": "N/N.csproj"}' "$(edges_of "$SCRATCH/out.json" M/M.csproj)"
    assert_eq "0" "$(json_value "$SCRATCH/out.json" tool evaluatedAlone)"
}

test_msbuild_closure_projects_mode_scopes_unlisted_projects()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    make_synthetic_repo "$repo"

    capture python3 "$msbuild_tool" --repo "$repo" --projects A/A.csproj B/B.csproj C/C.csproj D/D.csproj E/E.csproj Orphan/Orphan.csproj --start A --json "$SCRATCH/out.json"
    assert_status 0
    assert_eq "A/A.csproj B/B.csproj C/C.csproj D/D.csproj E/E.csproj Orphan/Orphan.csproj" "$(closure_of "$SCRATCH/out.json" A/A.csproj)"

    capture python3 "$msbuild_tool" --repo "$repo" --solution Synth.slnx --start A --json "$SCRATCH/solution.json"
    assert_status 0
    assert_eq "A/A.csproj B/B.csproj C/C.csproj D/D.csproj E/E.csproj" "$(closure_of "$SCRATCH/solution.json" A/A.csproj)"
}

test_msbuild_closure_failing_evaluation_exits_1_and_still_writes()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    make_synthetic_repo "$repo"

    capture python3 "$msbuild_tool" --repo "$repo" --projects A/A.csproj B/B.csproj C/C.csproj D/D.csproj E/E.csproj Broken/Broken.csproj --json "$SCRATCH/out.json"
    assert_status 1
    assert_eq "A/A.csproj B/B.csproj C/C.csproj D/D.csproj E/E.csproj" "$(closure_of "$SCRATCH/out.json" A/A.csproj)"
    assert_eq "False" "$(closure_complete_of "$SCRATCH/out.json" Broken/Broken.csproj)"
    local warning
    warning="$(warnings_of_kind "$SCRATCH/out.json" evaluation-failed)"
    assert_contains '"project": "Broken/Broken.csproj"' "$warning"
    assert_contains "error MSB4019" "$warning"
    case "$warning" in
        *"$SCRATCH"*) echo "    the message names the scratch folder: $warning"; exit 1 ;;
    esac
}

test_msbuild_closure_uninstalled_sdk_pin_uses_scratch_copy()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    make_synthetic_repo "$repo"
    printf '{\n  "sdk": {\n    "version": "9.0.999",\n    "rollForward": "disable"\n  }\n}\n' > "$repo/global.json"
    cp "$repo/global.json" "$SCRATCH/global.json.before"
    local before
    before="$(tree_digest "$repo")"

    capture python3 "$msbuild_tool" --repo "$repo" --solution Synth.slnx --json "$SCRATCH/out.json"
    assert_status 0
    assert_contains "scratch copy" "$CAPTURED_OUT"
    assert_eq "A/A.csproj B/B.csproj C/C.csproj D/D.csproj E/E.csproj" "$(closure_of "$SCRATCH/out.json" A/A.csproj)"
    assert_eq '"reduced to msbuild-sdks"' "$(json_value "$SCRATCH/out.json" tool globalJson)"
    assert_eq '"scratch copy"' "$(json_value "$SCRATCH/out.json" tool workspace)"
    assert_eq "$before" "$(tree_digest "$repo")"
}

test_msbuild_closure_stubs_missing_imports_in_scratch_copy()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    make_synthetic_repo "$repo"
    mkdir -p "$repo/Stub"
    # shellcheck disable=SC2016  # the MSBuild property is written as text in the project file
    write_sdk_project "$repo/Stub/Stub.csproj" '<Import Project="$(MSBuildThisFileDirectory)../artifacts/bin/GenerateFiles/Directory.Build.props" />'

    capture python3 "$msbuild_tool" --repo "$repo" --projects Stub/Stub.csproj D/D.csproj --json "$SCRATCH/without.json"
    assert_status 1
    assert_eq "False" "$(closure_complete_of "$SCRATCH/without.json" Stub/Stub.csproj)"

    capture python3 "$msbuild_tool" --repo "$repo" --projects Stub/Stub.csproj D/D.csproj --stub-missing-imports --json "$SCRATCH/out.json"
    assert_status 0
    assert_eq "D/D.csproj Stub/Stub.csproj" "$(closure_of "$SCRATCH/out.json" Stub/Stub.csproj)"
    assert_eq "True" "$(closure_complete_of "$SCRATCH/out.json" Stub/Stub.csproj)"
    assert_contains '"path": "artifacts/bin/GenerateFiles/Directory.Build.props"' "$(warnings_of_kind "$SCRATCH/out.json" stub-import)"
    assert_no_file "$repo/artifacts/bin/GenerateFiles/Directory.Build.props"
    assert_no_file "$repo/artifacts"
}

test_msbuild_closure_output_is_deterministic_and_repository_is_unchanged()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    make_synthetic_repo "$repo"
    local before
    before="$(tree_digest "$repo")"

    capture python3 "$msbuild_tool" --repo "$repo" --solution Synth.slnx --json "$SCRATCH/first.json"
    assert_status 0
    capture python3 "$msbuild_tool" --repo "$repo" --solution Synth.slnx --json "$SCRATCH/second.json"
    assert_status 0
    capture cmp "$SCRATCH/first.json" "$SCRATCH/second.json"
    assert_status 0
    assert_eq "$before" "$(tree_digest "$repo")"
}

test_msbuild_closure_absolute_repository_property_is_mapped_into_the_scratch_copy()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    make_synthetic_repo "$repo"
    printf '{\n  "sdk": {\n    "version": "9.0.999",\n    "rollForward": "disable"\n  }\n}\n' > "$repo/global.json"
    mkdir -p "$repo/P"
    # shellcheck disable=SC2016  # the MSBuild property must stay literal in the project file
    write_sdk_project "$repo/P/P.csproj" '<ItemGroup><ProjectReference Include="$(RepoRoot)B/B.csproj" /></ItemGroup>'

    capture python3 "$msbuild_tool" --repo "$repo" --projects P/P.csproj B/B.csproj --start P/P.csproj \
        --property "RepoRoot=$repo/" --json "$SCRATCH/out.json"
    assert_status 0
    assert_eq '"scratch copy"' "$(json_value "$SCRATCH/out.json" tool workspace)"
    assert_eq "B/B.csproj P/P.csproj" "$(closure_of "$SCRATCH/out.json" P/P.csproj)"
}

test_msbuild_closure_stub_never_writes_through_a_symlink()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    local outside="$SCRATCH/outside"
    make_synthetic_repo "$repo"
    mkdir -p "$outside"
    ln -s "$outside" "$repo/linked"
    printf '<Project>\n  <Import Project="linked/Missing.props" />\n</Project>\n' > "$repo/Directory.Build.props"
    mkdir -p "$repo/Stub"
    write_sdk_project "$repo/Stub/Stub.csproj"

    capture python3 "$msbuild_tool" --repo "$repo" --projects Stub/Stub.csproj --stub-missing-imports --json "$SCRATCH/out.json"
    assert_no_file "$outside/Missing.props"
}

test_msbuild_closure_json_refuses_a_link_as_its_target()
{
    local target="$SCRATCH/keep.txt"
    printf 'keep\n' > "$target"
    ln -s "$target" "$SCRATCH/link.json"
    mkdir -p "$SCRATCH/empty-repo"

    capture python3 "$msbuild_tool" --repo "$SCRATCH/empty-repo" --projects X/X.csproj --json "$SCRATCH/link.json"
    assert_status 2
    assert_contains "--json must name a regular file, not a link, a folder, a device or a pipe: $SCRATCH/link.json" "$CAPTURED_OUT"
    assert_eq "keep" "$(cat "$target")"
}

test_msbuild_closure_json_refuses_a_target_whose_folder_is_a_link_into_the_repository()
{
    local repo="$SCRATCH/linked-repo"
    mkdir -p "$repo"
    printf 'keep\n' > "$repo/Sol.slnx"
    ln -s "$repo" "$SCRATCH/jlink"

    capture python3 "$msbuild_tool" --repo "$repo" --projects X/X.csproj --json "$SCRATCH/jlink/Sol.slnx"
    assert_status 2
    assert_contains "--json must not be inside the repository" "$CAPTURED_OUT"
    assert_eq "keep" "$(cat "$repo/Sol.slnx")"
}

test_msbuild_closure_json_refuses_a_new_file_in_a_folder_linked_into_the_repository()
{
    local repo="$SCRATCH/linked-repo2"
    mkdir -p "$repo/sub"
    ln -s "$repo/sub" "$SCRATCH/jlink2"

    capture python3 "$msbuild_tool" --repo "$repo" --projects X/X.csproj --json "$SCRATCH/jlink2/new.json"
    assert_status 2
    assert_contains "--json must not be inside the repository" "$CAPTURED_OUT"
    assert_no_file "$repo/sub/new.json"
}

# Writes the configuration repository: Directory.Build.props sets SeenInProps under Debug, and adds a reference of A under
# Debug (Analyzers), under Release (RelOnly) and when SeenInProps is set (PropsSeen). The SDK sets Configuration after this
# file, so the default evaluation sees Debug only in the item conditions, and never SeenInProps.
make_configuration_repo() {
    local repo="$1"
    mkdir -p "$repo/A" "$repo/Analyzers" "$repo/RelOnly" "$repo/PropsSeen"
    cat > "$repo/Directory.Build.props" << 'EOF'
<Project>
  <PropertyGroup Condition="'$(Configuration)' == 'Debug'"><SeenInProps>true</SeenInProps></PropertyGroup>
  <ItemGroup Condition="'$(MSBuildProjectName)' == 'A' and '$(Configuration)' == 'Debug'">
    <ProjectReference Include="$(MSBuildThisFileDirectory)Analyzers/Analyzers.csproj" />
  </ItemGroup>
  <ItemGroup Condition="'$(MSBuildProjectName)' == 'A' and '$(Configuration)' == 'Release'">
    <ProjectReference Include="$(MSBuildThisFileDirectory)RelOnly/RelOnly.csproj" />
  </ItemGroup>
  <ItemGroup Condition="'$(MSBuildProjectName)' == 'A' and '$(SeenInProps)' == 'true'">
    <ProjectReference Include="$(MSBuildThisFileDirectory)PropsSeen/PropsSeen.csproj" />
  </ItemGroup>
</Project>
EOF
    write_sdk_project "$repo/A/A.csproj"
    write_sdk_project "$repo/Analyzers/Analyzers.csproj"
    write_sdk_project "$repo/RelOnly/RelOnly.csproj"
    write_sdk_project "$repo/PropsSeen/PropsSeen.csproj"
}

test_msbuild_closure_union_sees_configuration_from_the_first_statement()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    local projects=(A/A.csproj Analyzers/Analyzers.csproj PropsSeen/PropsSeen.csproj RelOnly/RelOnly.csproj)
    make_configuration_repo "$repo"

    capture python3 "$msbuild_tool" --repo "$repo" --projects "${projects[@]}" --start A --json "$SCRATCH/default.json"
    assert_status 0
    assert_eq "A/A.csproj Analyzers/Analyzers.csproj" "$(closure_of "$SCRATCH/default.json" A/A.csproj)"
    assert_eq "[]" "$(json_value "$SCRATCH/default.json" tool union)"

    capture python3 "$msbuild_tool" --repo "$repo" --projects "${projects[@]}" --start A \
        --union Configuration=Debug,Release --json "$SCRATCH/union.json"
    assert_status 0
    assert_eq "A/A.csproj Analyzers/Analyzers.csproj PropsSeen/PropsSeen.csproj RelOnly/RelOnly.csproj" \
        "$(closure_of "$SCRATCH/union.json" A/A.csproj)"
    assert_eq '["Configuration=Debug,Release"]' "$(json_value "$SCRATCH/union.json" tool union)"
    # Each edge names the combinations that added it, and the file that defines it.
    assert_eq '{"combinations": ["Configuration=Debug"], "definedBy": "Directory.Build.props", "inScope": true, "to": "Analyzers/Analyzers.csproj"}
{"combinations": ["Configuration=Debug"], "definedBy": "Directory.Build.props", "inScope": true, "to": "PropsSeen/PropsSeen.csproj"}
{"combinations": ["Configuration=Release"], "definedBy": "Directory.Build.props", "inScope": true, "to": "RelOnly/RelOnly.csproj"}' \
        "$(edges_of "$SCRATCH/union.json" A/A.csproj)"
}

test_msbuild_closure_union_varies_platform_and_target_frameworks()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    mkdir -p "$repo/P" "$repo/Q" "$repo/M" "$repo/N"
    cat > "$repo/P/P.csproj" << 'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup Condition="'$(Platform)' == 'ARM64'">
    <ProjectReference Include="../Q/Q.csproj" />
  </ItemGroup>
</Project>
EOF
    write_sdk_project "$repo/Q/Q.csproj"
    write_sdk_project "$repo/N/N.csproj"
    cat > "$repo/M/M.csproj" << 'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFrameworks>net10.0;net9.0</TargetFrameworks></PropertyGroup>
  <ItemGroup Condition="'$(TargetFramework)' == 'net9.0'">
    <ProjectReference Include="../N/N.csproj" />
  </ItemGroup>
</Project>
EOF

    capture python3 "$msbuild_tool" --repo "$repo" --projects P/P.csproj Q/Q.csproj M/M.csproj N/N.csproj \
        --union Platform=x64,ARM64 --json "$SCRATCH/out.json"
    assert_status 0
    assert_eq "P/P.csproj Q/Q.csproj" "$(closure_of "$SCRATCH/out.json" P/P.csproj)"
    assert_eq '{"combinations": ["Platform=ARM64"], "definedBy": "P/P.csproj", "inScope": true, "to": "Q/Q.csproj"}' \
        "$(edges_of "$SCRATCH/out.json" P/P.csproj)"
    # The inner evaluation of M for net9.0 runs under each platform, and the edge names both combinations.
    assert_eq "M/M.csproj N/N.csproj" "$(closure_of "$SCRATCH/out.json" M/M.csproj)"
    assert_eq '{"combinations": ["Platform=ARM64,TargetFramework=net9.0", "Platform=x64,TargetFramework=net9.0"], "definedBy": "M/M.csproj", "inScope": true, "to": "N/N.csproj"}' \
        "$(edges_of "$SCRATCH/out.json" M/M.csproj)"
}

test_msbuild_closure_union_usage_errors_exit_2()
{
    local repo="$SCRATCH/repo"
    local bad
    local values
    make_synthetic_repo "$repo"

    # Each case names its own message, so that a usage error from argparse (which also says --union) does not pass.
    for bad in "Configuration|--union expects NAME=V1,V2" "Configuration=|--union expects NAME=V1,V2" \
        "Configuration=Debug,,Release|--union expects NAME=V1,V2" "Bad;Name=1,2|--union expects NAME=V1,V2" \
        "Configuration=Debug,Debug|--union lists a value twice" \
        "TargetFramework=net8.0,net9.0|--union cannot name TargetFramework"; do
        capture python3 "$msbuild_tool" --repo "$repo" --projects A/A.csproj --union "${bad%%|*}"
        assert_status 2
        assert_contains "${bad#*|}" "$CAPTURED_OUT"
    done

    capture python3 "$msbuild_tool" --repo "$repo" --projects A/A.csproj --union Configuration=Debug --union Configuration=Release
    assert_status 2
    assert_contains "--union names Configuration twice" "$CAPTURED_OUT"

    capture python3 "$msbuild_tool" --repo "$repo" --projects A/A.csproj --union Configuration=Debug --property Configuration=Release
    assert_status 2
    assert_contains "--union and --property both set Configuration" "$CAPTURED_OUT"

    # 65 values of one property are more than the 64 combinations that one project may need.
    values="$(seq -s, -f 'c%g' 1 65)"
    capture python3 "$msbuild_tool" --repo "$repo" --projects A/A.csproj --union "Configuration=$values"
    assert_status 2
    assert_contains "--union has 65 combinations; the limit is 64" "$CAPTURED_OUT"
}

# Prints the start projects of the closures of the JSON output, sorted: $1 JSON file.
starts_of() {
    python3 -c 'import json, sys
print(" ".join(sorted(json.load(open(sys.argv[1]))["closures"])))' "$1"
}

test_msbuild_closure_solution_evaluates_every_project_file_entry()
{
    require_dotnet
    local repo="$SCRATCH/repo"
    mkdir -p "$repo/Core" "$repo/Lib" "$repo/Stub"
    write_sdk_project "$repo/Core/Core.csproj"
    # An MSBuild project with an extension that the solution reader used to drop.
    cat > "$repo/Lib/Lib.msbuildproj" << 'EOF_PROJECT'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup><ProjectReference Include="../Core/Core.csproj" /></ItemGroup>
</Project>
EOF_PROJECT
    cat > "$repo/Stub/Stub.ilproj" << 'EOF_PROJECT'
<Project>
  <ItemGroup><ProjectReference Include="../Core/Core.csproj" /></ItemGroup>
</Project>
EOF_PROJECT
    # A web site entry (its path is an address) and a solution folder are listed, and neither is a project file.
    cat > "$repo/Web.sln" << 'EOF_SOLUTION'
Microsoft Visual Studio Solution File, Format Version 12.00
Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Core", "Core\Core.csproj", "{11111111-1111-1111-1111-111111111111}"
EndProject
Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Lib", "Lib\Lib.msbuildproj", "{22222222-2222-2222-2222-222222222222}"
EndProject
Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Stub", "Stub\Stub.ilproj", "{33333333-3333-3333-3333-333333333333}"
EndProject
Project("{E24C65DC-7377-472B-9ABA-BC803B73C61A}") = "Web", "http://localhost:3961", "{44444444-4444-4444-4444-444444444444}"
EndProject
Project("{2150E333-8FDC-42A3-9474-1A3956D46DE8}") = "Tests", "Tests", "{55555555-5555-5555-5555-555555555555}"
EndProject
Global
EndGlobal
EOF_SOLUTION

    capture python3 "$msbuild_tool" --repo "$repo" --solution Web.sln --json "$SCRATCH/out.json"
    assert_status 0
    assert_eq "Core/Core.csproj Lib/Lib.msbuildproj Stub/Stub.ilproj" "$(starts_of "$SCRATCH/out.json")"
    assert_eq "Core/Core.csproj Stub/Stub.ilproj" "$(closure_of "$SCRATCH/out.json" Stub/Stub.ilproj)"
    assert_eq "Core/Core.csproj Lib/Lib.msbuildproj" "$(closure_of "$SCRATCH/out.json" Lib/Lib.msbuildproj)"

    # A start by file name finds the entry of an extension that the solution used to drop.
    capture python3 "$msbuild_tool" --repo "$repo" --solution Web.sln --start Stub --json "$SCRATCH/one.json"
    assert_status 0
    assert_eq "Stub/Stub.ilproj" "$(starts_of "$SCRATCH/one.json")"
}
