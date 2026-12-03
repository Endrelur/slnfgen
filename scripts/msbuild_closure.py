#!/usr/bin/env python3
"""Computes the ProjectReference closure of projects as MSBuild evaluates them, with the standard library only.

scripts/oracle_closure.py reads the XML and does not follow imports. This script asks MSBuild what it evaluates, so the
imports, Directory.Build.props and Directory.Build.targets, the conditions and the property functions are applied by
MSBuild itself. It evaluates only: it never restores, never builds and never writes inside the repository. It needs the
.NET SDK.

The projects are evaluated level by level. All start projects go into one MSBuild process first, then the projects that
their references name, and so on until no new project appears. A level is one traversal project that calls the MSBuild
task with BuildInParallel=true; a small target in each project writes its ProjectReference items, with the file that
defines each one, to a record file. A project whose record is missing is evaluated alone with -getItem, which also gives
the first line of its error.

Usage:
    scripts/msbuild_closure.py --repo DIR (--solution FILE | --projects FILE...) [--start NAME_OR_PATH ...]
                               [--property NAME=VALUE ...] [--union NAME=V1,V2 ...] [--json OUT]
                               [--mode traversal|getitem] [--stub-missing-imports] [--keep-scratch]

--repo is the repository root. --solution names a .sln or .slnx in it, and --projects lists project files in it. The
projects of the solution, or of the list, are the only ones that count towards a closure. Every entry of a solution is
evaluated whatever its extension (.csproj, .ilproj, .msbuildproj and others), except a web site address and a solution
folder. A reference to any other
project is kept in the edges and marked inScope false. --start names a start project, by path or by file name without its
extension. Without --start every project of the list is a start. --property passes a global property to every
evaluation. --union NAME=V1,V2 evaluates every combination of the values of a global property, as a solution build does
(for example Configuration=Debug,Release and Platform=x64,ARM64), and unions the edges. Each edge lists in "combinations"
the combinations that added it, written as NAME=VALUE pairs in the order of the --union options, with TargetFramework last
for an inner evaluation. A run may have at most 64 combinations. --mode traversal (the default) evaluates a level in one process; getitem runs one -getItem process per
project. --stub-missing-imports writes an empty <Project /> placeholder, in a scratch copy only, for each import that
MSBuild reports as missing (MSB4019), and lists it in warnings. --json writes the JSON to a file; without it the JSON goes
to standard output. --keep-scratch keeps the scratch folder and prints its path.

If the repository's global.json pins an SDK that is not installed, the evaluation runs in a scratch copy whose global.json
keeps only msbuild-sdks, and one line on standard error says so. Exit status: 0 on success; 1 when some project failed to
evaluate (the JSON is still written); 2 for a usage error; 3 for an environment error (no dotnet, or an SDK pin that
cannot be satisfied even in the scratch copy).
"""

import argparse
import concurrent.futures
import itertools
import json
import os
import posixpath
import re
import shutil
import subprocess
import sys
import tempfile
from collections import deque
from xml.sax.saxutils import escape as xml_escape

EXIT_OK = 0
EXIT_EVALUATION_FAILED = 1
EXIT_USAGE = 2
EXIT_ENVIRONMENT = 3

PROJECT_EXTENSIONS = (
    ".csproj",
    ".vbproj",
    ".fsproj",
    ".vcxproj",
    ".proj",
    ".ilproj",
    ".msbuildproj",
    ".esproj",
    ".shproj",
    ".sqlproj",
)
SOLUTION_FOLDER_TYPE_ID = "{2150E333-8FDC-42A3-9474-1A3956D46DE8}"
WEB_ADDRESS_PATTERN = re.compile(r"^https?://", re.IGNORECASE)
UNION_LIMIT = 64
PROPERTY_NAME_PATTERN = re.compile(r"^[A-Za-z_][A-Za-z0-9_.-]*$")
MISSING_IMPORT_PATTERN = re.compile(r'The imported project "([^"]+)" was not found')
ERROR_LINE_PATTERN = re.compile(r"error [A-Z]+[0-9]+:")
ITEM_TEXT_ESCAPES = {"%": "%25", ";": "%3B", "$": "%24", "@": "%40", "*": "%2A", "?": "%3F"}
MODES = ("traversal", "getitem")
MAX_IMPORT_STUB_ROUNDS = 20
DOTNET_TIMEOUT_SECONDS = 1800
GETITEM_WORKERS = 8
PROBE_TARGET = "MsbuildClosureWriteReferences"
BATCH_TARGET = "MsbuildClosureBatch"
PLACEHOLDER_TEXT = "<Project />\n"
SCRATCH_PREFIX = "msbuild-closure-"

PROBE_TARGETS_TEXT = """<Project>
  <Target Name="MsbuildClosureWriteReferences">
    <PropertyGroup>
      <ClosureTargetFrameworks>$(TargetFrameworks.Replace(';', ','))</ClosureTargetFrameworks>
    </PropertyGroup>
    <ItemGroup>
      <ClosureRecordLine Include="P|$(TargetFramework)|$(ClosureTargetFrameworks)" />
      <ClosureRecordLine Include="@(ProjectReference->'R|%(FullPath)|%(DefiningProjectFullPath)')" />
    </ItemGroup>
    <WriteLinesToFile File="$(ClosureRecordDirectory)$(ClosureRecordId).txt" Lines="@(ClosureRecordLine)" Overwrite="true" />
  </Target>
</Project>
"""


class UsageError(Exception):
    """The command line or the repository layout cannot be used as asked."""


class EnvironmentProblem(Exception):
    """dotnet is missing, or no SDK can evaluate the repository."""


class Evaluation:
    """What one run shares: the folder that MSBuild evaluates in, the scratch folder, the options and the warnings."""

    def __init__(self, eval_root, scratch, mode, user_arguments, stub_missing_imports, universe, workers, union):
        self.eval_root = eval_root
        self.scratch = scratch
        self.records_dir = os.path.join(scratch, "records")
        self.probe_path = os.path.join(scratch, "closure-probe.targets")
        self.mode = mode
        self.user_arguments = user_arguments
        self.stub_missing_imports = stub_missing_imports
        self.universe = universe
        self.workers = workers
        self.union = union
        self.union_variants = union_combinations(union)
        self.stubs = []
        self.batch_count = 0
        self.record_count = 0
        self.evaluated_in_batch = 0
        self.evaluated_alone = 0


def parse_arguments(argv):
    """Reads the command line; argparse exits with status 2 on a syntax error."""
    parser = argparse.ArgumentParser(
        prog="msbuild_closure.py",
        description="Computes the MSBuild-evaluated ProjectReference closure of projects.",
        epilog="Exit status: 0 success, 1 some projects failed to evaluate, 2 usage error, 3 environment error.",
    )
    parser.add_argument("--repo", required=True, metavar="DIR", help="the repository root (read only)")
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("--solution", metavar="FILE", help="a .sln or .slnx file in the repository")
    source.add_argument("--projects", metavar="FILE", nargs="+", help="project files in the repository")
    parser.add_argument("--start", metavar="NAME_OR_PATH", nargs="+", help="start projects (default: every project)")
    parser.add_argument("--property", metavar="NAME=VALUE", action="append", default=[], help="a global property")
    parser.add_argument(
        "--union",
        metavar="NAME=V1,V2",
        action="append",
        default=[],
        help="evaluate every combination of these values of a global property and union the edges",
    )
    parser.add_argument("--json", metavar="OUT", help="write the JSON to this file instead of standard output")
    parser.add_argument("--mode", choices=MODES, default="traversal", help="how a level is evaluated")
    parser.add_argument(
        "--stub-missing-imports",
        action="store_true",
        help="create empty placeholders, in a scratch copy, for imports that are missing",
    )
    parser.add_argument("--keep-scratch", action="store_true", help="keep the scratch folder and print its path")
    return parser.parse_args(argv)


def is_inside(path, root):
    """Returns True when path is root or lies below it."""
    absolute_path = os.path.abspath(path)
    absolute_root = os.path.abspath(root)
    try:
        return os.path.commonpath([absolute_path, absolute_root]) == absolute_root
    except ValueError:
        return False


def repository_relative(repo, name):
    """Returns the path of a file in the repository, relative to it with forward slashes."""
    absolute = os.path.abspath(os.path.join(repo, name))
    if not is_inside(absolute, repo):
        raise UsageError("%s is outside the repository" % name)
    return os.path.relpath(absolute, repo).replace(os.sep, "/")


def read_solution_projects(solution_path):
    """Returns the entries of a .sln or .slnx file that MSBuild evaluates as projects, with forward slashes.

    Every entry is kept except a web site address and a solution folder. An entry is kept when it is a file, whatever its
    extension, or when it has the extension of an MSBuild project, so that a listed project that is missing is still
    reported by its evaluation, as before.
    """
    with open(solution_path, encoding="utf-8-sig", errors="replace") as handle:
        text = handle.read()
    if solution_path.endswith(".slnx"):
        entries = [("", path) for path in re.findall(r'<Project\s+Path="([^"]+)"', text)]
    else:
        entries = re.findall(r'^Project\("([^"]*)"\)\s*=\s*"[^"]*",\s*"([^"]+)"', text, re.M)
    folder = os.path.dirname(solution_path)
    kept = []
    for type_id, path in entries:
        if type_id.upper() == SOLUTION_FOLDER_TYPE_ID or WEB_ADDRESS_PATTERN.match(path):
            continue
        slashed = path.replace("\\", "/")
        on_disk = os.path.isfile(os.path.join(folder, *slashed.split("/")))
        if on_disk or slashed.lower().endswith(PROJECT_EXTENSIONS):
            kept.append(slashed)
    return kept


def project_universe(repo, options):
    """Returns the sorted repository-relative projects of the solution or of the list."""
    if options.solution:
        solution = repository_relative(repo, options.solution)
        if not os.path.isfile(os.path.join(repo, solution)):
            raise UsageError("solution not found: %s" % options.solution)
        folder = posixpath.dirname(solution)
        names = read_solution_projects(os.path.join(repo, solution))
        projects = [posixpath.normpath(posixpath.join(folder, name)) for name in names]
        outside = [project for project in projects if project == ".." or project.startswith("../")]
        if outside:
            raise UsageError("the solution lists a project outside the repository: %s" % outside[0])
    else:
        projects = []
        for name in options.projects:
            relative = repository_relative(repo, name)
            if not os.path.isfile(os.path.join(repo, relative)):
                raise UsageError("project not found: %s" % name)
            projects.append(relative)
    universe = sorted(set(projects))
    if not universe:
        raise UsageError("the solution or the project list has no projects")
    return universe


def matches_start(name, project):
    """Returns True when a --start name is the project: by path when it has a separator or an extension, else by file name."""
    normalised = name.replace("\\", "/")
    if "/" in normalised or normalised.lower().endswith(PROJECT_EXTENSIONS):
        return posixpath.normpath(normalised).lower() == project.lower()
    return posixpath.splitext(posixpath.basename(project))[0].lower() == name.lower()


def resolve_starts(names, universe):
    """Maps each --start name to exactly one project of the universe; without names every project starts."""
    if not names:
        return list(universe)
    starts = []
    for name in names:
        matches = [project for project in universe if matches_start(name, project)]
        if not matches:
            raise UsageError("start project not in the solution or the list: %s" % name)
        if len(matches) > 1:
            raise UsageError("start project name is ambiguous: %s (%s)" % (name, ", ".join(matches)))
        if matches[0] not in starts:
            starts.append(matches[0])
    return starts


def parse_union(assignments, property_names):
    """Returns the --union specs as (name, values) pairs, in the order given. Raises UsageError for a spec that cannot be used.

    A name may not repeat, may not also be set by --property, and may not be TargetFramework, whose entries the evaluation
    takes from TargetFrameworks itself. The product of the value counts may not exceed UNION_LIMIT.
    """
    specs = []
    for assignment in assignments:
        name, separator, text = assignment.partition("=")
        values = text.split(",")
        if not separator or not PROPERTY_NAME_PATTERN.match(name) or not all(values):
            raise UsageError("--union expects NAME=V1,V2: %s" % assignment)
        if any(";" in value or '"' in value or "\n" in value for value in values):
            raise UsageError("--union values cannot contain ';', quotes or new lines: %s" % assignment)
        if name == "TargetFramework":
            raise UsageError("--union cannot name TargetFramework: the target frameworks are evaluated by themselves")
        if len(set(values)) != len(values):
            raise UsageError("--union lists a value twice: %s" % assignment)
        if any(name == existing for existing, _values in specs):
            raise UsageError("--union names %s twice" % name)
        if name in property_names:
            raise UsageError("--union and --property both set %s" % name)
        specs.append((name, values))
    combinations = 1
    for _name, values in specs:
        combinations *= len(values)
    if combinations > UNION_LIMIT:
        raise UsageError("--union has %d combinations; the limit is %d" % (combinations, UNION_LIMIT))
    return specs


def union_combinations(specs):
    """Returns one variant per combination of the union values: a tuple of (name, value) pairs in the order of the specs."""
    names = [name for name, _values in specs]
    return [tuple(zip(names, combination)) for combination in itertools.product(*[values for _name, values in specs])]


def parse_properties(assignments):
    """Returns the --property assignments as MSBuild global property arguments."""
    arguments = []
    for assignment in assignments:
        name, separator, value = assignment.partition("=")
        if not separator or not PROPERTY_NAME_PATTERN.match(name):
            raise UsageError("--property expects NAME=VALUE: %s" % assignment)
        if ";" in value or "\n" in value or '"' in value:
            raise UsageError("--property values cannot contain ';', quotes or new lines: %s" % assignment)
        arguments.append("%s=%s" % (name, value))
    return arguments


def remap_repository_paths(assignments, repo, eval_root):
    """Points a global property whose value is a path under the repository at the same place in the evaluation folder.

    The evaluation runs in a scratch copy when the SDK pin cannot be met. A target that a property such as RepoRoot builds from
    the repository path lies outside the copy then, and it would not match the projects of the repository. A relative value, and
    a value outside the repository, are passed on as written.
    """
    if os.path.abspath(eval_root) == os.path.abspath(repo):
        return assignments
    remapped = []
    for assignment in assignments:
        name, separator, value = assignment.partition("=")
        if separator and os.path.isabs(value) and is_inside(value, repo):
            trailing = value.endswith(("/", os.sep))
            mapped = os.path.join(eval_root, os.path.relpath(os.path.abspath(value), repo))
            if trailing:
                mapped += os.sep
            value = mapped
        remapped.append(name + separator + value)
    return remapped


def dotnet_environment():
    """Returns the environment for every dotnet call: no build server, no telemetry, English messages."""
    environment = dict(os.environ)
    environment.update(
        {
            "MSBUILDUSESERVER": "0",
            "DOTNET_CLI_TELEMETRY_OPTOUT": "1",
            "DOTNET_NOLOGO": "1",
            "DOTNET_CLI_UI_LANGUAGE": "en",
            "VSLANG": "1033",
        }
    )
    return environment


def run_dotnet(arguments, cwd):
    """Runs dotnet and returns (exit code, stdout, stderr). Raises EnvironmentProblem when dotnet cannot start."""
    try:
        completed = subprocess.run(
            ["dotnet"] + arguments,
            cwd=cwd,
            env=dotnet_environment(),
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            check=False,
            timeout=DOTNET_TIMEOUT_SECONDS,
        )
    except FileNotFoundError:
        raise EnvironmentProblem("dotnet was not found on PATH; install the .NET SDK, version 10 or later")
    except subprocess.TimeoutExpired:
        raise EnvironmentProblem("dotnet did not finish within %d seconds" % DOTNET_TIMEOUT_SECONDS)
    return completed.returncode, completed.stdout, completed.stderr


def first_error_line(text):
    """Returns the first MSBuild error line of the text, else the first line that names a missing SDK, else the first line."""
    lines = [line.strip() for line in text.splitlines() if line.strip()]
    for line in lines:
        if ERROR_LINE_PATTERN.search(line):
            return line
    for line in lines:
        if "SDK" in line and "found" in line:
            return line
    return lines[0] if lines else "no output"


def probe_sdk(folder):
    """Returns (True, SDK version) when dotnet resolves an SDK in the folder, else (False, the first error line)."""
    code, stdout, stderr = run_dotnet(["--version"], folder)
    if code == 0:
        return True, stdout.strip()
    return False, first_error_line(stdout + "\n" + stderr)


def msbuild_version(folder):
    """Returns the MSBuild version that the SDK in the folder brings."""
    code, stdout, _stderr = run_dotnet(["msbuild", "-version", "-nologo"], folder)
    lines = [line.strip() for line in stdout.splitlines() if line.strip()]
    return lines[-1] if code == 0 and lines else "unknown"


def reduced_global_json_text(original_path):
    """Returns a global.json that keeps only the msbuild-sdks entries, so that dotnet picks an installed SDK."""
    try:
        with open(original_path, encoding="utf-8") as handle:
            data = json.load(handle)
    except (OSError, ValueError):
        data = {}
    reduced = {}
    if isinstance(data, dict) and "msbuild-sdks" in data:
        reduced["msbuild-sdks"] = data["msbuild-sdks"]
    return json.dumps(reduced, indent=2, sort_keys=True) + "\n"


def link_into(source, destination):
    """Links a file or folder of the repository into the scratch copy; copies when links are not allowed."""
    try:
        os.symlink(source, destination, target_is_directory=os.path.isdir(source))
    except (OSError, NotImplementedError):
        if os.path.isdir(source):
            shutil.copytree(source, destination, symlinks=True)
        else:
            shutil.copy2(source, destination)


def build_shadow(repo, shadow, reduce_global_json):
    """Mirrors the repository into the shadow folder: folders are real, files and .git are links into the repository.

    Because folders are real, a placeholder written into the shadow folder never reaches the repository. When
    reduce_global_json is true, the root global.json is replaced by a reduced copy.
    """
    os.makedirs(shadow)
    root_global_json = os.path.join(repo, "global.json")
    for folder, folder_names, file_names in os.walk(repo):
        target_folder = os.path.join(shadow, os.path.relpath(folder, repo))
        os.makedirs(target_folder, exist_ok=True)
        for name in list(folder_names):
            source = os.path.join(folder, name)
            if name == ".git" or os.path.islink(source):
                link_into(source, os.path.join(target_folder, name))
                folder_names.remove(name)
        for name in file_names:
            source = os.path.join(folder, name)
            if reduce_global_json and source == root_global_json:
                continue
            link_into(source, os.path.join(target_folder, name))
    if reduce_global_json and os.path.isfile(root_global_json):
        with open(os.path.join(shadow, "global.json"), "w", encoding="utf-8", newline="\n") as handle:
            handle.write(reduced_global_json_text(root_global_json))


def prepare_workspace(repo, scratch, stub_missing_imports):
    """Chooses the folder to evaluate in: the repository, or a scratch copy when the SDK pin or the stubs need one.

    Returns (folder to evaluate in, state of global.json for the output, SDK version).
    """
    pin_ok, detail = probe_sdk(repo)
    shadow = os.path.join(scratch, "shadow")
    if pin_ok and not stub_missing_imports:
        return repo, "as written" if os.path.isfile(os.path.join(repo, "global.json")) else "absent", detail
    global_json_state = "absent"
    if os.path.isfile(os.path.join(repo, "global.json")):
        global_json_state = "as written"
    if not pin_ok:
        print(
            "global.json pins an SDK that is not installed (%s); evaluating a scratch copy with global.json "
            "reduced to msbuild-sdks" % detail,
            file=sys.stderr,
        )
        global_json_state = "reduced to msbuild-sdks"
    else:
        print("evaluating a scratch copy so that missing imports can be stubbed; the repository is not written",
              file=sys.stderr)
    build_shadow(repo, shadow, reduce_global_json=not pin_ok)
    shadow_ok, shadow_detail = probe_sdk(shadow)
    if not shadow_ok:
        raise EnvironmentProblem("the SDK pin cannot be satisfied, even in a scratch copy: %s" % shadow_detail)
    return shadow, global_json_state, shadow_detail


def output_path(eval_root, path):
    """Returns a path for the output: relative to the evaluation folder when it lies there, else as written."""
    normalised = os.path.normpath(path)
    if is_inside(normalised, eval_root):
        return os.path.relpath(normalised, eval_root).replace(os.sep, "/")
    return normalised.replace(os.sep, "/")


def sanitize(text, eval_root):
    """Removes the evaluation folder from a message, so that the output does not depend on the scratch folder."""
    prefix = os.path.abspath(eval_root) + os.sep
    return text.replace(prefix, "")


def escape_item_text(text):
    """Escapes the characters that MSBuild reads as syntax inside an item Include."""
    pieces = []
    for character in text:
        pieces.append(ITEM_TEXT_ESCAPES.get(character, character))
    return "".join(pieces)


def batch_project_text(entries):
    """Returns the traversal project: one ClosureBatch item per project, each with its record id and global properties."""
    lines = ["<Project>", "  <ItemGroup>"]
    for project_path, properties in entries:
        include = xml_escape(escape_item_text(project_path), {'"': "&quot;"})
        lines.append('    <ClosureBatch Include="%s">' % include)
        lines.append("      <Properties>%s</Properties>" % xml_escape(";".join(properties)))
        lines.append("    </ClosureBatch>")
    lines.extend(
        [
            "  </ItemGroup>",
            '  <Target Name="%s">' % BATCH_TARGET,
            '    <MSBuild Projects="@(ClosureBatch)" Targets="%s" BuildInParallel="true" ContinueOnError="WarnAndContinue" />'
            % PROBE_TARGET,
            "  </Target>",
            "</Project>",
            "",
        ]
    )
    return "\n".join(lines)


def read_record(path):
    """Reads a record file: the P line with the framework properties, then one R line per ProjectReference.

    The probe writes TargetFrameworks with commas, because MSBuild splits item text on semicolons; they are restored here.
    Returns None when the file does not hold a complete record.
    """
    with open(path, encoding="utf-8") as handle:
        lines = handle.read().splitlines()
    if not lines or not lines[0].startswith("P|"):
        return None
    _kind, framework, frameworks = lines[0].split("|", 2)
    frameworks = frameworks.replace(",", ";")
    references = []
    for line in lines[1:]:
        if line.startswith("R|"):
            _kind, target, defining = line.split("|", 2)
            references.append((target, defining))
    return {"targetFramework": framework, "targetFrameworks": frameworks, "references": references}


def run_traversal(evaluation, keys):
    """Evaluates the keys in one MSBuild process. Returns the records that were written and the process output."""
    evaluation.batch_count += 1
    entries = []
    record_ids = {}
    for project, variant in keys:
        evaluation.record_count += 1
        record_ids[(project, variant)] = evaluation.record_count
        properties = ["ClosureRecordId=%d" % evaluation.record_count] + ["%s=%s" % pair for pair in variant]
        entries.append((os.path.join(evaluation.eval_root, project), properties))
    batch_path = os.path.join(evaluation.scratch, "batch-%03d.proj" % evaluation.batch_count)
    with open(batch_path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(batch_project_text(entries))
    arguments = [
        "msbuild",
        batch_path,
        "-nologo",
        "-nodeReuse:false",
        "-t:" + BATCH_TARGET,
        "-p:ClosureRecordDirectory=" + evaluation.records_dir + os.sep,
        "-p:CustomAfterMicrosoftCommonTargets=" + evaluation.probe_path,
        "-p:CustomAfterMicrosoftCommonCrossTargetingTargets=" + evaluation.probe_path,
    ] + evaluation.user_arguments
    code, stdout, stderr = run_dotnet(arguments, evaluation.eval_root)
    records = {}
    for key, record_id in record_ids.items():
        record_file = os.path.join(evaluation.records_dir, "%d.txt" % record_id)
        record = read_record(record_file) if os.path.isfile(record_file) else None
        if record is not None:
            records[key] = record
    return records, stdout + "\n" + stderr


def single_record(evaluation, key):
    """Evaluates one key with -getItem. Returns (record, None) or (None, the error text)."""
    project, variant = key
    arguments = [
        "msbuild",
        os.path.join(evaluation.eval_root, project),
        "-nologo",
        "-nodeReuse:false",
        "-getProperty:TargetFramework",
        "-getProperty:TargetFrameworks",
        "-getItem:ProjectReference",
    ] + ["-p:%s=%s" % pair for pair in variant] + evaluation.user_arguments
    code, stdout, stderr = run_dotnet(arguments, evaluation.eval_root)
    if code != 0 or "{" not in stdout:
        return None, stdout + "\n" + stderr
    try:
        data = json.loads(stdout[stdout.index("{"):])
    except ValueError:
        return None, "unexpected -getItem output for %s\n%s" % (project, stdout)
    properties = data.get("Properties", {})
    references = []
    for item in data.get("Items", {}).get("ProjectReference", []):
        target = item.get("FullPath") or item.get("Identity") or ""
        defining = item.get("DefiningProjectFullPath") or os.path.join(evaluation.eval_root, project)
        references.append((target, defining))
    record = {
        "targetFramework": properties.get("TargetFramework", ""),
        "targetFrameworks": properties.get("TargetFrameworks", ""),
        "references": references,
    }
    return record, None


def run_each(evaluation, keys):
    """Evaluates each key in its own -getItem process, several at a time. Returns (records, error texts)."""
    records = {}
    errors = {}
    with concurrent.futures.ThreadPoolExecutor(max_workers=evaluation.workers) as pool:
        outcomes = list(pool.map(lambda key: (key, single_record(evaluation, key)), keys))
    for key, (record, error_text) in outcomes:
        if record is None:
            errors[key] = error_text
        else:
            records[key] = record
    return records, errors


def missing_import_paths(text):
    """Returns the sorted, distinct paths that MSBuild reports as missing imports in the text."""
    return sorted({os.path.normpath(path) for path in MISSING_IMPORT_PATTERN.findall(text)})


def inside_through_links(path, root):
    """Returns True when the nearest existing folder above path lies inside the root once links are followed.

    A link inside the scratch copy that points outside it is found here, before any folder is created below it.
    """
    folder = os.path.dirname(path)
    while not os.path.lexists(folder) and os.path.dirname(folder) != folder:
        folder = os.path.dirname(folder)
    return is_inside(os.path.realpath(folder), os.path.realpath(root))


def write_placeholder(path):
    """Creates the placeholder file. It never follows a link and never replaces an existing file.

    Raises OSError when the path exists or is a link, so the caller can report it.
    """
    flags = os.O_WRONLY | os.O_CREAT | os.O_EXCL | getattr(os, "O_NOFOLLOW", 0)
    file_descriptor = os.open(path, flags, 0o644)
    with os.fdopen(file_descriptor, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(PLACEHOLDER_TEXT)


def add_placeholders(evaluation, evidence):
    """Writes an empty <Project /> placeholder for each reported missing import inside the scratch copy.

    Returns how many were written. A path outside the scratch copy, one that already exists, and one whose folder is a link
    to a place outside the scratch copy is never written; the last is reported on standard error.
    """
    written = 0
    for path in missing_import_paths(evidence):
        if not os.path.isabs(path) or not is_inside(path, evaluation.eval_root) or os.path.lexists(path):
            continue
        if not inside_through_links(path, evaluation.eval_root):
            print("warning: not writing a placeholder for %s: its folder is a link outside the scratch copy" % path,
                  file=sys.stderr)
            continue
        os.makedirs(os.path.dirname(path), exist_ok=True)
        try:
            write_placeholder(path)
        except OSError as problem:
            print("warning: not writing a placeholder for %s: %s" % (path, problem.strerror or problem), file=sys.stderr)
            continue
        evaluation.stubs.append(output_path(evaluation.eval_root, path))
        written += 1
    return written


def evaluate_keys(evaluation, keys):
    """Evaluates the keys of one level. Returns (records, errors): errors maps each key that still fails to its error text.

    In stub mode a level whose missing imports were placeholdered is evaluated again, for the keys that failed.
    """
    records = {}
    pending = list(keys)
    errors = {}
    for _attempt in range(MAX_IMPORT_STUB_ROUNDS):
        if not pending:
            break
        if evaluation.mode == "traversal":
            found, evidence = run_traversal(evaluation, pending)
            evaluation.evaluated_in_batch += len(found)
            errors = {}
        else:
            found, errors = run_each(evaluation, pending)
            evaluation.evaluated_alone += len(found)
            evidence = "\n".join(errors.values())
        records.update(found)
        pending = [key for key in pending if key not in found]
        if not pending or not evaluation.stub_missing_imports or add_placeholders(evaluation, evidence) == 0:
            break
    if pending and evaluation.mode == "traversal":
        found, errors = run_each(evaluation, pending)
        evaluation.evaluated_alone += len(found)
        records.update(found)
    still_failing = [key for key in pending if key not in records]
    return records, {key: errors[key] for key in still_failing}


def framework_variants(record):
    """Returns the extra property sets to evaluate for a multi-targeted project: one TargetFramework per entry."""
    if record["targetFramework"] or not record["targetFrameworks"]:
        return []
    return [(("TargetFramework", framework),) for framework in record["targetFrameworks"].split(";") if framework]


def variant_label(variant):
    """Returns the text that names a variant in the output, or an empty string for the default evaluation."""
    return ",".join("%s=%s" % pair for pair in variant)


def has_target_framework(variant):
    """Returns True when the variant is an inner evaluation, with TargetFramework set."""
    return any(name == "TargetFramework" for name, _value in variant)


def union_part(variant):
    """Returns the variant without its target framework: a reference takes the union values of its referencing evaluation."""
    return tuple(pair for pair in variant if pair[0] != "TargetFramework")


def evaluate_closure(evaluation, starts):
    """Walks the references level by level from the starts. Returns (records, errors) keyed by (project, variant).

    Each start is evaluated under every union combination. A referenced project is evaluated under the union values of the
    referencing evaluation, as MSBuild passes the global properties of a solution build to its references.
    """
    records = {}
    errors = {}
    queued = {(start, variant) for start in starts for variant in evaluation.union_variants}
    level = sorted(queued)
    while level:
        found, failed = evaluate_keys(evaluation, level)
        records.update(found)
        errors.update(failed)
        level = []
        for (project, variant), record in sorted(found.items()):
            for target, _defining in record["references"]:
                key = (output_path(evaluation.eval_root, target), union_part(variant))
                if key[0] in evaluation.universe and key not in queued:
                    queued.add(key)
                    level.append(key)
            if not has_target_framework(variant):
                for extra in framework_variants(record):
                    key = (project, variant + extra)
                    queued.add(key)
                    level.append(key)
    return records, errors


def closure_of(start, edges, universe):
    """Returns (closure, the set of projects reached) for one start, following only edges whose target is in the universe."""
    seen = {start}
    queue = deque([start])
    while queue:
        current = queue.popleft()
        for target, _defining in edges.get(current, []):
            if target in universe and target not in seen:
                seen.add(target)
                queue.append(target)
    return sorted(seen)


def build_report(evaluation, starts, records, errors, tool):
    """Builds the output: closures, edges per project, the tool block and the warnings."""
    edges = {}
    labels = {}
    for (project, variant), record in records.items():
        for target, defining in record["references"]:
            edge = (output_path(evaluation.eval_root, target), output_path(evaluation.eval_root, defining))
            edges.setdefault(project, set()).add(edge)
            labels.setdefault(project, {}).setdefault(edge, set()).add(variant_label(variant))
    failed_projects = {project for project, _variant in errors}
    closures = {}
    for start in starts:
        closure = closure_of(start, edges, evaluation.universe)
        closures[start] = {
            "closure": closure,
            "complete": not any(project in failed_projects for project in closure),
        }
    edge_rows = {}
    for project in sorted(edges):
        rows = []
        for target, defining in sorted(edges[project], key=lambda edge: (edge[0], edge[1])):
            row = {"definedBy": defining, "inScope": target in evaluation.universe, "to": target}
            if evaluation.union:
                row["combinations"] = sorted(labels[project][(target, defining)])
            rows.append(row)
        edge_rows[project] = rows
    warnings = []
    for (project, variant), error_text in sorted(errors.items()):
        warnings.append(
            {
                "kind": "evaluation-failed",
                "message": first_error_line(sanitize(error_text, evaluation.eval_root)),
                "project": project,
                "variant": variant_label(variant),
            }
        )
    for stub in evaluation.stubs:
        warnings.append(
            {
                "kind": "stub-import",
                "message": "created an empty <Project /> placeholder for an import that MSBuild reports as missing",
                "path": stub,
            }
        )
    warnings.sort(key=lambda warning: json.dumps(warning, sort_keys=True))
    return {
        "closures": closures,
        "edges": edge_rows,
        "tool": tool,
        "warnings": warnings,
    }


def write_scratch_files(evaluation):
    """Creates the scratch folders and the probe target that the traversal calls."""
    os.makedirs(evaluation.records_dir, exist_ok=True)
    with open(evaluation.probe_path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(PROBE_TARGETS_TEXT)


def check_json_target(path, repo):
    """Refuses a --json target inside the repository, also when a link leads there, and a target that is not a regular file.

    The parent folder and the target are compared after every link is followed, so a folder link into the repository cannot
    make the tool overwrite a file of the repository.
    """
    absolute = os.path.abspath(path)
    real_repo = os.path.realpath(repo)
    real_parent = os.path.realpath(os.path.dirname(absolute))
    if is_inside(absolute, repo) or is_inside(real_parent, real_repo) or is_inside(os.path.realpath(absolute), real_repo):
        raise UsageError("--json must not be inside the repository, also through a link: %s" % path)
    if os.path.lexists(absolute) and (os.path.islink(absolute) or not os.path.isfile(absolute)):
        raise UsageError("--json must name a regular file, not a link, a folder, a device or a pipe: %s" % path)


def run_closure(options, scratch):
    """Runs the whole computation in the scratch folder. Returns (exit code, JSON text)."""
    repo = os.path.abspath(options.repo)
    if not os.path.isdir(repo):
        raise UsageError("repository folder not found: %s" % options.repo)
    union_specs = parse_union(options.union, {assignment.partition("=")[0] for assignment in options.property})
    if options.json:
        check_json_target(options.json, repo)
    if is_inside(scratch, repo):
        raise EnvironmentProblem("the scratch folder is inside the repository; set TMPDIR to a folder outside it")
    universe = project_universe(repo, options)
    starts = resolve_starts(options.start, universe)
    eval_root, global_json_state, dotnet_version = prepare_workspace(repo, scratch, options.stub_missing_imports)
    print("dotnet SDK used: %s" % dotnet_version, file=sys.stderr)
    if global_json_state == "absent":
        print("warning: no global.json pins an SDK, so the SDK above evaluates the projects; a repository that expects another "
              "SDK can give other closures (MSB4019)", file=sys.stderr)
    assignments = remap_repository_paths(parse_properties(options.property), repo, eval_root)
    user_arguments = ["-p:" + assignment for assignment in assignments]
    evaluation = Evaluation(
        eval_root=eval_root,
        scratch=scratch,
        mode=options.mode,
        user_arguments=user_arguments,
        stub_missing_imports=options.stub_missing_imports,
        universe=set(universe),
        workers=GETITEM_WORKERS,
        union=union_specs,
    )
    write_scratch_files(evaluation)
    records, errors = evaluate_closure(evaluation, starts)
    tool = {
        "dotnet": dotnet_version,
        "evaluation": options.mode,
        "globalJson": global_json_state,
        "msbuild": msbuild_version(eval_root),
        "environment": {"DOTNET_CLI_TELEMETRY_OPTOUT": "1", "MSBUILDUSESERVER": "0", "nodeReuse": False},
        "workspace": "repository" if eval_root == repo else "scratch copy",
        "union": ["%s=%s" % (name, ",".join(values)) for name, values in union_specs],
        "evaluatedAlone": evaluation.evaluated_alone,
        "evaluatedInBatch": evaluation.evaluated_in_batch,
    }
    report = build_report(evaluation, starts, records, errors, tool)
    text = json.dumps(report, indent=2, sort_keys=True, ensure_ascii=True) + "\n"
    return (EXIT_EVALUATION_FAILED if errors else EXIT_OK), text


def write_output(json_path, text):
    """Writes the JSON to the --json file, or to standard output when no file was given."""
    if not json_path:
        sys.stdout.write(text)
        return
    try:
        # O_NOFOLLOW: a link put in place after the checks is not written through.
        flags = os.O_WRONLY | os.O_CREAT | os.O_TRUNC | getattr(os, "O_NOFOLLOW", 0)
        file_descriptor = os.open(json_path, flags, 0o644)
        with os.fdopen(file_descriptor, "w", encoding="utf-8", newline="\n") as handle:
            handle.write(text)
    except OSError as problem:
        raise UsageError("cannot write %s: %s" % (json_path, problem.strerror))


def main(argv):
    """Runs the tool and returns its exit status."""
    try:
        options = parse_arguments(argv)
    except SystemExit as exit_request:
        return exit_request.code
    scratch = tempfile.mkdtemp(prefix=SCRATCH_PREFIX)
    try:
        code, text = run_closure(options, scratch)
        write_output(options.json, text)
        return code
    except UsageError as problem:
        print("msbuild_closure.py: error: %s" % problem, file=sys.stderr)
        return EXIT_USAGE
    except EnvironmentProblem as problem:
        print("msbuild_closure.py: environment error: %s" % problem, file=sys.stderr)
        return EXIT_ENVIRONMENT
    finally:
        if options.keep_scratch:
            print("scratch folder kept: %s" % scratch, file=sys.stderr)
        else:
            shutil.rmtree(scratch, ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
