#!/usr/bin/env python3
"""Collects the statistics of the benchmark corpus and writes them to docs/data/statistics.json (schema version 2).

It runs a slnfgen executable on every pinned repository of fixtures.json, and it runs the MSBuild oracle
(scripts/msbuild_closure.py) on the same repository in Debug and in Release. It compares the filters with the truth, explains
the misses and extras, and times the timed repositories. A run is attributed by the GEN006 and GEN007 messages (slnfgen
0.2.0) or by the `evidence` arrays of the findings (slnfgen 0.3.0); the first such finding of the run decides the mode, and a
mixed report is refused. The oracle results are cached outside the repository, so a new slnfgen alone
is cheap to measure. Nothing else writes numbers into the data file.

Standard library only. The collector never writes inside a checkout, never fetches, restores or builds, and never edits a
cache entry it did not create in this run. MSBuild evaluation runs the code that a repository supplies: run this only on
pinned public repositories.

Usage:
    scripts/collect-statistics.py --cli PATH --tool-commit SHA --tool-build NAME [--timing] [--refresh-oracle]
                                  [--fixtures FILE] [--checkouts DIR] [--data FILE] [--cache-dir DIR]
    scripts/collect-statistics.py --verify [--repo NAME] --cli PATH [--fixtures FILE] [--checkouts DIR] [--data FILE]
                                  [--cache-dir DIR]

Exit status: 0 success; 1 a verify check failed; 2 a usage error or a refusal (nothing written); 3 an environment problem
(no dotnet, the CLI cannot run, the SDK or the tool version differs during verify); 4 an incomplete run (nothing written).
"""

import argparse
import collections
import hashlib
import json
import os
import posixpath
import platform
import re
import shlex
import shutil
import statistics
import subprocess
import sys
import tempfile
import time

EXIT_OK = 0
EXIT_CHECK_FAILED = 1
EXIT_USAGE = 2
EXIT_ENVIRONMENT = 3
EXIT_INCOMPLETE = 4

SCHEMA_VERSION = 2
GENERATOR_NAME = "scripts/collect-statistics.py"
ORACLE_NAME = "msbuild_closure.py"
PROJECT_EXTENSIONS = (".csproj", ".vbproj", ".fsproj", ".vcxproj", ".proj")
CONFIGURATIONS = ("Debug", "Release")
PURPOSES = ("integration", "corpus", "timing")
GENERATE_PLACES = ("checkout", "cache")
BUILD_CONFIGURATIONS = ("release-download", "published", "built")
TIMING_MODES = (("single", []), ("parallelAuto", ["--parallel"]), ("parallel4", ["--parallel", "4"]))
WARM_UP_RUNS = 2
RECORDED_RUNS = 7
TIMING_TOLERANCE = 0.25  # --verify fails a timed median that moves by more than this share of the stored median
MINIMUM_EVALUATED_SHARE = 0.8
SAMPLE_COUNT = 10
OS_CONSTRUCTS = ("IsOSPlatform", "GetTargetPlatformIdentifier", "IsWindows", "IsLinux", "IsOSX", "$(OS)")
CHILD_VARIABLES = ("PATH", "HOME", "LANG", "LC_ALL", "SystemRoot", "DOTNET_ROOT")

COMMIT_PATTERN = re.compile(r"[0-9a-f]{40}")
URL_PATTERN = re.compile(r"https://github\.com/[A-Za-z0-9._/-]+")
SOLUTION_PATTERN = re.compile(r"[A-Za-z0-9_][A-Za-z0-9_./-]*")
NAME_PATTERN = re.compile(r"[A-Za-z0-9][A-Za-z0-9._-]*")
VERSION_PATTERN = re.compile(r"\d+(\.\d+)+")
DATE_PATTERN = re.compile(r"\d{4}-\d{2}-\d{2}")
SLNX_PROJECT_PATTERN = re.compile(r'<Project\s+Path="([^"]+)"')
SLN_PROJECT_PATTERN = re.compile(r'^Project\("[^"]*"\)\s*=\s*"[^"]*",\s*"([^"]+)"', re.M)
SANDBOX_SOLUTION = "all-projects.slnx"
SANDBOX_MARKER = ".sandbox.json"
GEN006_LINE = re.compile(r"^In '([^']+)' line \d+: .+$")
GEN006_COUNT = re.compile(r"^In '([^']+)': \d+ constructs could not be decided, the first at line \d+: .+$")
# An import whose file does not exist (the 'accessed' form) or cannot be read. The file named is not on disk, so no oracle
# definedBy can name it: such a finding is run-level evidence only (scenario 43, amended in revision 3 by the lead's decision).
GEN006_UNREADABLE = re.compile(r"^Imported file '([^']+)' could not be (?:accessed: No such file or directory|read)\. "
                               r"The references in that file are unknown, so a filter may lack a dependency\.$")
GEN007_ONE = re.compile(r"^Property '([^']+)' is not defined, so it counts as empty \(first used in '[^']+' \(line \d+\)\)\.?$")
GEN007_TRUNCATED = re.compile(r"^(\d+) properties are not defined, so they count as empty: (.+), and (\d+) more\.?$")
GEN007_LIST = re.compile(r"^(\d+) properties are not defined, so they count as empty: (.+?)\.?$")
# How a run attributes its misses and extras (benchmark-statistics third amendment, scenarios 54 to 59). A run in
# 'message' mode reads the GEN006 and GEN007 messages (levels 1 to 3, as in revision 3). A run in 'evidence' mode reads the
# `evidence` arrays of slnfgen 0.3.0 (accuracy-gaps scenario 5). The run's mode is decided by its first finding of the ids
# below that has the `evidence` key; every such finding of the run must agree.
ATTRIBUTION_MESSAGE = "message"
ATTRIBUTION_EVIDENCE = "evidence"
ATTRIBUTION_FINDINGS = ("GEN006", "GEN007", "GEN010")
# The kinds whose edges explain an extra project (accuracy-gaps scenario 5).
EVIDENCE_EXTRA_KINDS = ("undecidedCondition", "unsupportedFunction", "unsupportedConstruct", "operatingSystemEdge")


class CollectorRefusal(Exception):
    """A usage error or a refusal: the collector writes nothing and exits with status 2."""


class EnvironmentProblem(Exception):
    """A problem of the machine (no dotnet, the CLI or the oracle cannot run): exit status 3."""


class RepositoryFailure(Exception):
    """A repository of the corpus did not complete: the run writes nothing and exits with status 4."""


class RunContext:
    """What the explanation and the platform rules need from one run: the universe, the oracle edges per configuration
    (source -> list of (target, definedBy)), the oracle closures per configuration (project -> frozenset), the files named
    by GEN006, the properties named by GEN007, whether a GEN007 finding exists, the imports named by unreadable-import
    findings, the evidence index (evidence mode only), and a function that reads a repository file's text.

    run_level_present is the run-level evidence of level 3: a GEN007 finding or an unreadable-import finding."""

    def __init__(self, universe, edges, gen006_files, gen007_props, gen007_present, read_text, unreadable_imports=(),
                 truncated_undefined=0, evidence=None, closures=None):
        self.universe = frozenset(universe)
        self.edges = edges
        self.gen006_files = frozenset(gen006_files)
        self.gen007_props = frozenset(gen007_props)
        self.gen007_present = gen007_present
        self.read_text = read_text
        self.unreadable_imports = frozenset(unreadable_imports)
        self.truncated_undefined = truncated_undefined
        self.evidence = evidence if evidence is not None else EvidenceIndex()
        self.closures = closures or {}

    @property
    def run_level_present(self):
        return self.gen007_present or bool(self.unreadable_imports) or self.truncated_undefined > 0

    def reach(self, configuration, project):
        """The closure of a project in a configuration: the project itself when the oracle reports no closure for it."""
        return self.closures.get(configuration, {}).get(project, frozenset([project]))


class EvidenceIndex:
    """The facts of the `evidence` arrays of one run, with every path as a repository path (accuracy-gaps design, 'Evidence
    in the JSON output'): the file of any element (rule a), the sources of undefinedProperty elements and the files in their
    sites (rule b), the files of unreadableProject elements (rule c), and the (from, to) edges of the extra kinds."""

    def __init__(self):
        self.files = set()
        self.undefined_projects = set()
        self.undefined_sites = set()
        self.unreadable_projects = set()
        self.extra_edges = set()


# ---------------------------------------------------------------- pure rules

def truth_of(debug_closure, release_closure):
    """The truth of a start: the union of its Debug and Release closures."""
    return set(debug_closure) | set(release_closure)


def sample_starts(projects):
    """The starts of a repository: every project when there are fewer than ten, else the projects at indexes
    floor(i * n / 10), in the order of the lower-cased path."""
    ordered = sorted(projects, key=lambda path: (path.lower(), path))
    count = len(ordered)
    if count < SAMPLE_COUNT:
        return ordered
    return [ordered[(index * count) // SAMPLE_COUNT] for index in range(SAMPLE_COUNT)]


def oracle_key(commit, universe, properties, configuration, oracle_sha256, sdk, stub_missing_imports=False,
               oracle_input=None):
    """The cache key of one oracle run: the SHA-256 of the fields that decide its output. oracle_input is the list of
    arguments that name the projects (--projects and the universe, or --solution and a name), so that a run given another
    list of projects never shares an entry with this one."""
    payload = {
        "commit": commit,
        "configuration": configuration,
        "oracleInput": list(oracle_input or []),
        "oracleSha256": oracle_sha256,
        "properties": {name: properties[name] for name in sorted(properties)},
        "sdk": sdk,
        "stubMissingImports": bool(stub_missing_imports),
        "universe": sorted(universe),
    }
    text = json.dumps(payload, sort_keys=True, separators=(",", ":"))
    return hashlib.sha256(text.encode("utf-8")).hexdigest()


def repo_path(raw, solution_dir, checkout):
    """A path written in a .slnf file or a finding message, relative to the solution folder, as a repository path with
    forward slashes."""
    joined = os.path.normpath(os.path.join(solution_dir, raw.replace("\\", "/")))
    return os.path.relpath(joined, checkout).replace(os.sep, "/")


def uses_property(text, name):
    return ("$(%s)" % name) in text or ("$(%s." % name) in text


PROPERTY_REFERENCE = re.compile(r"\$\(([A-Za-z_][A-Za-z0-9_]*)[).]")


def property_references(text):
    """Every property name that the text reads, as $(NAME) or $(NAME.)."""
    return set(PROPERTY_REFERENCE.findall(text))


def platform_extra(extra, context):
    """True when a GEN006 file holds an operating-system construct and names the extra project's file (case-insensitive)."""
    file_name = posixpath.basename(extra).lower()
    for name in sorted(context.gen006_files):
        text = context.read_text(name)
        if any(construct in text for construct in OS_CONSTRUCTS) and file_name in text.lower():
            return True
    return False


def explain_miss(missed, truth, context):
    """The explanation level of a miss: 1 when every defining file has a GEN006 finding, 2 when every defining file is
    explained at level 1 or reads a GEN007 property, and None otherwise."""
    defining = set()
    for configuration in CONFIGURATIONS:
        for source, rows in context.edges.get(configuration, {}).items():
            if source in truth:
                defining.update(defined for target, defined in rows if target == missed)
    if not defining:
        return None
    if all(name in context.gen006_files for name in defining):
        return 1
    if context.gen007_props and all(explained_at_level_two(name, context) for name in defining):
        return 2
    return None


def explained_at_level_two(name, context):
    """A defining file is explained at level 2 when it reads a property that a GEN007 finding shows. When the run hides
    some undefined property names (GEN007 'and K more'), a file that reads any other property might be read through a hidden
    name, so it is not explained at level 2 (scenario 43, amended by the lead's decision)."""
    if name in context.gen006_files:
        return True
    text = context.read_text(name)
    if not any(uses_property(text, prop) for prop in context.gen007_props):
        return False
    if context.truncated_undefined and property_references(text) - context.gen007_props:
        return False
    return True


def explain_by_evidence(missed, closures, filter_set, context):
    """The level of a missed project under the evidence rule (accuracy-gaps scenario 5), or None.

    An edge explains the miss when it lies on a reference path from the start to the project in some configuration: its
    source is reached from the start and is in slnfgen's filter, and its target reaches the project (the edge need not end
    at the project). Level 1 when the edge's defining file is named by an evidence element, or its source has an
    unreadableProject element; level 2 when its source is in the projects, or its defining file in the sites, of an
    undefinedProperty element. The best level over all such edges counts."""
    level = None
    evidence = context.evidence
    for configuration in CONFIGURATIONS:
        table = context.edges.get(configuration, {})
        for source in sorted(closures[configuration] & filter_set):
            for target, defined in table.get(source, []):
                if missed not in context.reach(configuration, target):
                    continue
                if defined in evidence.files or source in evidence.unreadable_projects:
                    return 1
                if source in evidence.undefined_projects or defined in evidence.undefined_sites:
                    level = 2
    return level


def extra_explained_by_evidence(extra, filter_set, context):
    """An extra project is explained when an evidence edge of an undecided construct or an operating-system edge leads into
    it from a project of slnfgen's filter (accuracy-gaps scenario 5)."""
    return any(target == extra and source in filter_set for source, target in context.evidence.extra_edges)


def evidence_of(findings, solution_dir, checkout):
    """The evidence index of a run's findings. Every path is made a repository path from the solution folder, as the
    messages' paths are. An element that is not an object is ignored, and so is a list that is not a list."""
    index = EvidenceIndex()

    def paths(values):
        if not isinstance(values, list):
            return []
        return [repo_path(value, solution_dir, checkout) for value in values if isinstance(value, str) and value]

    for finding in findings:
        elements = finding.get("evidence", [])
        if not isinstance(elements, list):
            continue
        for element in elements:
            # A marker of the element cap ({"kind": "truncated", "omitted": N}) is not a fact, so it is skipped.
            if not isinstance(element, dict) or element.get("kind") == "truncated":
                continue
            file_paths = paths([element.get("file")])
            index.files.update(file_paths)
            if element.get("kind") == "undefinedProperty":
                index.undefined_projects.update(paths(element.get("projects")))
                sites = element.get("sites")
                if isinstance(sites, list):
                    index.undefined_sites.update(paths([site.get("file") for site in sites if isinstance(site, dict)]))
            if element.get("kind") == "unreadableProject":
                index.unreadable_projects.update(file_paths)
            if element.get("kind") in EVIDENCE_EXTRA_KINDS and isinstance(element.get("edges"), list):
                for edge in element["edges"]:
                    if isinstance(edge, dict):
                        source, target = paths([edge.get("from")]), paths([edge.get("to")])
                        if source and target:
                            index.extra_edges.add((source[0], target[0]))
    return index


def decide_attribution(reports):
    """The attribution of a run from its reports, in repository order: (name, findings) pairs. The first finding of
    GEN006, GEN007 or GEN010 decides: evidence when it has the `evidence` key, message otherwise. Every such finding must
    agree, or the report is mixed and the collection is refused (exit 2). None when no such finding exists."""
    decided = None
    first = ("", "")
    for name, findings in reports:
        for finding in findings:
            if finding.get("id") not in ATTRIBUTION_FINDINGS:
                continue
            mode = ATTRIBUTION_EVIDENCE if "evidence" in finding else ATTRIBUTION_MESSAGE
            if decided is None:
                decided, first = mode, (finding.get("id"), name)
            elif mode != decided:
                raise CollectorRefusal(
                    "mixed report: a %s finding of %s %s the 'evidence' key, but the run is in %s mode, set by the first "
                    "attribution finding (%s of %s); the collector refuses a mixed report: %s" % (
                        finding.get("id"), name, "has" if mode == ATTRIBUTION_EVIDENCE else "has no", decided,
                        first[0], first[1], finding.get("message", "")))
    return decided


def classify_sample(start, closure_debug, closure_release, complete_debug, complete_release, filter_projects, context,
                    attribution=ATTRIBUTION_MESSAGE):
    """One sample: the counts of the ground truth section. An incomplete closure makes the sample invalid, and every count
    is then None. In evidence mode a miss is explained by the evidence rule, and each extra of the universe that no
    evidence edge explains is counted as an unexplained extra."""
    if not (complete_debug and complete_release):
        return {key: None for key in sample_keys(attribution)} | {"project": start, "valid": False}
    truth = truth_of(closure_debug, closure_release)
    filter_set = set(filter_projects)
    missed = truth - filter_set
    extras = filter_set - truth
    scope = [name for name in extras if name not in context.universe]
    in_universe = [name for name in extras if name in context.universe]
    platform = [name for name in in_universe if platform_extra(name, context)]
    error = [name for name in in_universe if name not in platform]
    level_one = level_two = unexplained = 0
    closures = {"Debug": closure_debug, "Release": closure_release}
    for name in missed:
        if attribution == ATTRIBUTION_EVIDENCE:
            level = explain_by_evidence(name, closures, filter_set, context)
        else:
            level = explain_miss(name, truth, context)
        if level == 1:
            level_one += 1
        elif level == 2:
            level_two += 1
        else:
            unexplained += 1
    result = {
        "project": start,
        "valid": True,
        "truth": len(truth),
        "found": len(truth & filter_set),
        "missed": len(missed),
        "extra": len(error),
        "platformExtra": len(platform),
        "scopeExtra": len(scope),
        "complete": not missed and not error,
        "explainedLevel1": level_one,
        "explainedLevel2": level_two,
        "unexplained": unexplained,
    }
    if attribution == ATTRIBUTION_EVIDENCE:
        result["unexplainedExtra"] = sum(1 for name in in_universe
                                         if not extra_explained_by_evidence(name, filter_set, context))
    return result


SAMPLE_KEYS = ("truth", "found", "missed", "extra", "platformExtra", "scopeExtra", "complete",
               "explainedLevel1", "explainedLevel2", "unexplained")


def sample_keys(attribution):
    """The count keys of a sample: evidence mode adds the unexplained extras."""
    return SAMPLE_KEYS + (("unexplainedExtra",) if attribution == ATTRIBUTION_EVIDENCE else ())


def aggregate(samples, run_has_gen007, attribution=ATTRIBUTION_MESSAGE):
    """The accuracy block of one repository, from its samples. Only valid samples count towards the totals. The unexplained
    extras are in evidence mode only; a message-mode block has no such key."""
    valid = [sample for sample in samples if sample["valid"]]

    def total(field):
        return sum(sample[field] for sample in valid)

    unexplained = total("unexplained")
    fields = [
        ("sampled", len(samples)),
        ("validSamples", len(valid)),
        ("incompleteSamples", len(samples) - len(valid)),
        ("groundTruthProjects", total("truth")),
        ("foundProjects", total("found")),
        ("missedProjects", total("missed")),
        ("extraProjects", total("extra")),
        ("platformExtraProjects", total("platformExtra")),
        ("scopeExtraProjects", total("scopeExtra")),
        ("completeFilters", sum(1 for sample in valid if sample["complete"])),
        ("explainedLevel1", total("explainedLevel1")),
        ("explainedLevel2", total("explainedLevel2")),
        ("unexplainedMisses", unexplained),
        ("unexplainedRunLevelOnly", unexplained if run_has_gen007 else 0),
    ]
    if attribution == ATTRIBUTION_EVIDENCE:
        fields.append(("unexplainedExtras", total("unexplainedExtra")))
    fields.append(("samples", [ordered_sample(sample, attribution) for sample in samples]))
    return collections.OrderedDict(fields)


def ordered_sample(sample, attribution=ATTRIBUTION_MESSAGE):
    order = ("project", "valid", "truth", "found", "missed", "extra", "platformExtra", "scopeExtra", "complete",
             "explainedLevel1", "explainedLevel2", "unexplained") + \
        (("unexplainedExtra",) if attribution == ATTRIBUTION_EVIDENCE else ())
    return collections.OrderedDict((key, sample[key]) for key in order)


def parse_message(finding_id, message):
    """Reads a GEN006 or GEN007 message in one of the known wordings. GEN006 gives the quoted file as written. GEN007 gives
    the list of property names. Any other wording is refused, so a miss is never classified on a guess."""
    if finding_id == "GEN006":
        for pattern in (GEN006_LINE, GEN006_COUNT):
            match = pattern.match(message)
            if match:
                return "GEN006", match.group(1)
        match = GEN006_UNREADABLE.match(message)
        if match:
            return "UNREADABLE", match.group(1)
        raise CollectorRefusal("unknown GEN006 wording, the collector does not classify it: %s" % message)
    if finding_id == "GEN007":
        match = GEN007_ONE.match(message)
        if match:
            return "GEN007", [match.group(1)]
        match = GEN007_TRUNCATED.match(message)
        if match:
            shown = match.group(2).split(", ")
            if int(match.group(1)) != len(shown) + int(match.group(3)):
                raise CollectorRefusal("the GEN007 count does not add up to the names shown and the hidden ones, so the "
                                       "collector does not classify it: %s" % message)
            return "GEN007_TRUNCATED", (shown, int(match.group(3)))
        match = GEN007_LIST.match(message)
        if match and int(match.group(1)) == len(match.group(2).split(", ")):
            return "GEN007", match.group(2).split(", ")
        raise CollectorRefusal("unknown GEN007 wording, the collector does not classify it: %s" % message)
    raise ValueError("parse_message reads GEN006 and GEN007 only")


def solution_project_paths(solution_path):
    """The Path values of a .sln or .slnx file as written, with forward slashes, filtered to the project extensions."""
    with open(solution_path, encoding="utf-8-sig", errors="replace") as handle:
        text = handle.read()
    if solution_path.endswith(".slnx"):
        paths = SLNX_PROJECT_PATTERN.findall(text)
    else:
        paths = SLN_PROJECT_PATTERN.findall(text)
    return [path.replace("\\", "/") for path in paths if path.lower().endswith(PROJECT_EXTENSIONS)]


def universe_of_solution(checkout, solution):
    """The sorted repository paths of the projects that a solution lists. The solution is relative to the checkout or
    absolute, and a project listed outside the checkout is refused, as the oracle refuses it."""
    solution_path = os.path.abspath(os.path.join(checkout, solution))
    if not os.path.isfile(solution_path):
        raise CollectorRefusal("solution not found: %s" % solution)
    solution_dir = os.path.dirname(solution_path)
    projects = set()
    for raw in solution_project_paths(solution_path):
        joined = os.path.normpath(os.path.join(solution_dir, raw))
        relative = os.path.relpath(joined, checkout).replace(os.sep, "/")
        if relative == ".." or relative.startswith("../"):
            raise CollectorRefusal("the solution lists a project outside the repository: %s" % raw)
        projects.add(relative)
    if not projects:
        raise CollectorRefusal("the solution %s has no projects" % solution)
    return sorted(projects)


def slnfgen_config(solution_path, config_dir, properties, checkout, filters):
    """The configuration file of slnfgen. Property values are paths relative to the checkout in the pin; the file states them
    relative to its own folder, with a trailing slash."""
    relative_solution = os.path.relpath(solution_path, config_dir).replace(os.sep, "/")
    config = {"filters": filters, "solution": relative_solution}
    if properties:
        config["properties"] = {name: config_property_value(value, checkout, config_dir) for name, value in properties.items()}
    return config


def config_property_value(value, checkout, config_dir):
    absolute = os.path.normpath(os.path.join(checkout, value))
    relative = os.path.relpath(absolute, config_dir).replace(os.sep, "/")
    return relative if relative.endswith("/") else relative + "/"


def oracle_property_value(value, checkout):
    absolute = os.path.normpath(os.path.join(checkout, value)).replace(os.sep, "/")
    return absolute if absolute.endswith("/") else absolute + "/"


# ---------------------------------------------------------------- processes and files

def command_for(path):
    """A .py tool runs with this interpreter, so that the collector works where a script is not executable."""
    if path.lower().endswith(".py"):
        return [sys.executable, path]
    return [path]


def child_environment(cache):
    """The only variables that a child process receives: the allowlist, and the folders of the cache."""
    environment = {name: os.environ[name] for name in CHILD_VARIABLES if name in os.environ}
    environment.update({
        "TMPDIR": os.path.join(cache, "tmp"),
        "DOTNET_CLI_HOME": os.path.join(cache, "dotnet-home"),
        "NUGET_PACKAGES": os.path.join(cache, "nuget"),
        "DOTNET_CLI_TELEMETRY_OPTOUT": "1",
        "DOTNET_NOLOGO": "1",
    })
    return environment


def run_process(argv, cwd, environment, what):
    try:
        return subprocess.run(argv, cwd=cwd, env=environment, capture_output=True, text=True, encoding="utf-8",
                              errors="replace", check=False)
    except OSError as problem:
        raise EnvironmentProblem("cannot run %s: %s" % (what, problem.strerror or problem))


def git_output(checkout, *arguments):
    result = subprocess.run(["git", "--no-optional-locks", "-C", checkout] + list(arguments), capture_output=True, text=True,
                            encoding="utf-8", errors="replace", check=False)
    return result.returncode, result.stdout


def read_text(path):
    try:
        with open(path, encoding="utf-8-sig", errors="replace") as handle:
            return handle.read()
    except OSError:
        return ""


def write_text(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)


def read_json(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def write_json(path, value):
    write_text(path, json.dumps(value, indent=2, sort_keys=False, ensure_ascii=False) + "\n")


def sha256_of_file(path):
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        for block in iter(lambda: handle.read(1 << 16), b""):
            digest.update(block)
    return digest.hexdigest()


def default_cache_dir():
    if sys.platform == "darwin":
        base = os.path.join(os.path.expanduser("~"), "Library", "Caches")
    elif os.name == "nt":
        base = os.environ.get("LOCALAPPDATA") or os.path.join(os.path.expanduser("~"), "AppData", "Local")
    else:
        base = os.environ.get("XDG_CACHE_HOME") or os.path.join(os.path.expanduser("~"), ".cache")
    return os.path.join(base, "slnfgen-statistics")


def is_inside(path, folder):
    relative = os.path.relpath(path, folder)
    return relative == "." or not (relative == ".." or relative.startswith(".." + os.sep) or os.path.isabs(relative))


# ---------------------------------------------------------------- pins, checkouts and cache

def load_pins(path):
    """Reads fixtures.json and checks every entry the collector uses. Returns the entries in file order."""
    try:
        pins = read_json(path)
    except (OSError, ValueError) as problem:
        raise CollectorRefusal("cannot read the pins file %s: %s" % (path, problem))
    if not isinstance(pins, dict) or not pins:
        raise CollectorRefusal("the pins file must hold a JSON object with at least one entry")
    for name, entry in pins.items():
        problems = pin_problems(name, entry)
        if problems:
            raise CollectorRefusal("; ".join(problems))
    return pins


def pin_problems(name, entry):
    if not NAME_PATTERN.fullmatch(name):
        return ["'%s' is not a valid name" % name]
    if not isinstance(entry, dict):
        return ["'%s' must be a JSON object" % name]
    problems = []
    if not isinstance(entry.get("url"), str) or not URL_PATTERN.fullmatch(entry["url"]):
        problems.append("'%s' url must be an https GitHub URL" % name)
    if not isinstance(entry.get("commit"), str) or not COMMIT_PATTERN.fullmatch(entry["commit"]):
        problems.append("'%s' commit must be 40 lowercase hexadecimal characters" % name)
    solution = entry.get("solution")
    if not isinstance(solution, str) or not SOLUTION_PATTERN.fullmatch(solution) or ".." in solution.split("/"):
        problems.append("'%s' solution must be a relative path without '..'" % name)
    properties = entry.get("properties", {})
    if not isinstance(properties, dict) or not all(isinstance(value, str) for value in properties.values()):
        problems.append("'%s' properties must be an object of strings" % name)
    elif any(key.lower() == "configuration" for key in properties):
        problems.append("'%s' sets Configuration, which the collector never sets (the oracle is run in Debug and Release)" % name)
    oracle = entry.get("oracle", {})
    if not isinstance(oracle, dict) or not set(oracle) <= {"stubMissingImports"} or \
            not all(isinstance(value, bool) for value in oracle.values()):
        problems.append("'%s' oracle must be an object whose only key is stubMissingImports, a boolean" % name)
    purposes = entry.get("purposes", [])
    if not isinstance(purposes, list) or not all(purpose in PURPOSES for purpose in purposes):
        problems.append("'%s' purposes must be a list of %s" % (name, ", ".join(PURPOSES)))
    if entry.get("generate") not in (None,) + GENERATE_PLACES:
        problems.append("'%s' generate must be checkout or cache" % name)
    return problems


def check_checkout(name, entry, checkouts):
    """A checkout is used only when its HEAD is the pin and git status prints nothing. Nothing is fetched or re-pinned."""
    folder = os.path.join(checkouts, name)
    if not os.path.isdir(os.path.join(folder, ".git")) and not os.path.isfile(os.path.join(folder, ".git")):
        raise CollectorRefusal("the checkout of '%s' is missing at %s (run scripts/fetch-fixtures.sh %s)" % (name, folder, name))
    code, head = git_output(folder, "rev-parse", "HEAD")
    if code != 0 or head.strip() != entry["commit"]:
        raise CollectorRefusal("the checkout of '%s' is at %s, not at the pin %s" % (name, head.strip() or "no commit", entry["commit"]))
    code, status = git_output(folder, "status", "--porcelain")
    if code != 0 or status.strip():
        raise CollectorRefusal("the checkout of '%s' has changes or untracked files; it must be clean" % name)
    return os.path.abspath(folder)


def check_cache_location(cache, repo_root, checkouts):
    """A cache folder inside the repository or inside a checkout is refused."""
    real_cache = os.path.realpath(cache)
    protected = [repo_root, checkouts]
    if os.path.isdir(checkouts):
        protected += [os.path.join(checkouts, child) for child in os.listdir(checkouts)]
    for folder in protected:
        if is_inside(real_cache, os.path.realpath(folder)):
            raise CollectorRefusal("the cache folder %s is inside %s; choose a folder outside the repository and its checkouts" % (cache, folder))
    return os.path.abspath(cache)


def prepare_cache(cache):
    for sub in ("oracle", "runs", "timing", "generated", "tmp", "dotnet-home", "nuget"):
        os.makedirs(os.path.join(cache, sub), exist_ok=True)


def read_tool_version(cli, cache, args):
    result = run_process(command_for(cli) + ["--version"], cache, child_environment(cache), "the CLI")
    if result.returncode != 0:
        raise EnvironmentProblem("the CLI exited with %d for --version: %s" % (result.returncode, result.stderr.strip()[-300:]))
    tokens = result.stdout.strip().split()
    version = tokens[-1] if tokens else ""
    if not VERSION_PATTERN.fullmatch(version):
        raise EnvironmentProblem("the CLI printed no dotted version for --version: %r" % result.stdout.strip())
    return version


def sdk_version(dotnet, checkout, cache):
    """The SDK that dotnet --version reports in the checkout, with the minimal environment. When the checkout's global.json
    pins an SDK that is not installed, the oracle evaluates a scratch copy whose global.json keeps only msbuild-sdks
    (scripts/msbuild_closure.py); the SDK reported here is then the SDK of that same scratch copy, probed outside the
    checkout in the cache."""
    result = run_process(command_for(dotnet) + ["--version"], checkout, child_environment(cache), "dotnet")
    if result.returncode == 0 and result.stdout.strip():
        return result.stdout.strip().splitlines()[0].strip()
    probe = os.path.join(cache, "sdk-probe", hashlib.sha1(os.path.abspath(checkout).encode("utf-8")).hexdigest()[:12])
    shutil.rmtree(probe, ignore_errors=True)
    os.makedirs(probe)
    reduced = reduced_global_json(checkout)
    if reduced is not None:
        write_json(os.path.join(probe, "global.json"), reduced)
    result = run_process(command_for(dotnet) + ["--version"], probe, child_environment(cache), "dotnet")
    if result.returncode != 0 or not result.stdout.strip():
        raise EnvironmentProblem("dotnet --version failed in %s and in its scratch copy: %s"
                                 % (checkout, result.stderr.strip()[-300:]))
    return result.stdout.strip().splitlines()[0].strip()


def reduced_global_json(checkout):
    """The global.json of the checkout reduced to its msbuild-sdks entries, or None when there is none to keep."""
    path = os.path.join(checkout, "global.json")
    if not os.path.isfile(path):
        return None
    try:
        data = read_json(path)
    except ValueError:
        return None
    if isinstance(data, dict) and "msbuild-sdks" in data:
        return {"msbuild-sdks": data["msbuild-sdks"]}
    return None


class Settings:
    """The options of one run, with the paths resolved."""

    def __init__(self, args):
        self.repo_root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        self.cli = args.cli
        self.fixtures = os.path.abspath(args.fixtures)
        self.checkouts = os.path.abspath(args.checkouts)
        self.data = os.path.abspath(args.data)
        self.cache = check_cache_location(args.cache_dir or default_cache_dir(), self.repo_root, self.checkouts)
        self.refresh = bool(args.refresh_oracle)
        self.timing = bool(args.timing)
        self.oracle = os.path.abspath(args.oracle)
        self.make_solution = os.path.abspath(args.make_solution)
        self.dotnet = args.dotnet
        self.oracle_sha256 = sha256_of_file(self.oracle) if os.path.isfile(self.oracle) else None
        self.argv = sys.argv[1:]


def load_data(path):
    """The data file, or None when it does not exist. A file of another schema is refused."""
    if not os.path.exists(path):
        return None
    try:
        data = read_json(path)
    except ValueError as problem:
        raise CollectorRefusal("the data file %s is not valid JSON: %s" % (path, problem))
    if data.get("schemaVersion") != SCHEMA_VERSION:
        raise CollectorRefusal("the data file %s has schemaVersion %r; the collector writes schema %d" % (path, data.get("schemaVersion"), SCHEMA_VERSION))
    return data


def version_key(version):
    return tuple(int(part) for part in version.split("."))


# ---------------------------------------------------------------- one repository

def sandbox_folder(name, settings):
    return os.path.join(settings.cache, "sandbox", name)


def make_sandbox(name, entry, checkout, settings):
    """Returns the sandbox of an entry with generate cache: a copy of the checkout without .git, in the cache, with the
    all-projects solution at its root. Its paths are the repository's own, so no start pattern climbs out of the solution
    folder (the released slnfgen matches no such pattern). make-solution.py only reads the checkout. The copy is reused
    while the commit and the solution text are unchanged; otherwise it is made again.

    The sandbox costs about the size of the checkout on disk (45 MB for dotnet/extensions); it is never inside a checkout."""
    cache = settings.cache
    folder = os.path.join(cache, "generated", name)
    os.makedirs(folder, exist_ok=True)
    repo_file = os.path.join(folder, "repo-relative.slnx")
    result = run_process(command_for(settings.make_solution) + ["--repo", checkout, "--output", repo_file],
                         cache, child_environment(cache), "make-solution.py")
    if result.returncode != 0:
        raise RepositoryFailure("make-solution.py failed for %s: %s" % (name, result.stderr.strip()[-300:]))
    text = read_text(repo_file)
    wanted = {"commit": entry["commit"], "solutionSha256": hashlib.sha256(text.encode("utf-8")).hexdigest()}
    sandbox = sandbox_folder(name, settings)
    marker = os.path.join(sandbox, SANDBOX_MARKER)
    if os.path.isfile(marker) and read_json(marker) == wanted and os.path.isfile(os.path.join(sandbox, SANDBOX_SOLUTION)):
        return sandbox
    shutil.rmtree(sandbox, ignore_errors=True)
    os.makedirs(os.path.dirname(sandbox), exist_ok=True)
    shutil.copytree(checkout, sandbox, ignore=shutil.ignore_patterns(".git"), symlinks=True)
    write_text(os.path.join(sandbox, SANDBOX_SOLUTION), text)
    write_json(marker, wanted)
    return sandbox


def timing_root(name, entry, checkout, settings):
    """The folder that the timing configuration is written against: the sandbox for generate cache, else the checkout."""
    return sandbox_folder(name, settings) if entry.get("generate") == "cache" else checkout


def oracle_arguments(checkout, solution_argument, json_path, properties, configuration, stub_missing_imports=False):
    arguments = ["--repo", checkout] + solution_argument + ["--json", json_path]
    for name in sorted(properties):
        arguments += ["--property", "%s=%s" % (name, oracle_property_value(properties[name], checkout))]
    if configuration == "Release":
        arguments += ["--property", "Configuration=Release"]
    if stub_missing_imports:
        arguments.append("--stub-missing-imports")  # only for an entry whose oracle setting asks for it (scenario 53)
    return arguments


def oracle_setting(entry, key):
    """An optional oracle setting of a pin (scenario 53): False when the pin does not set it."""
    return bool((entry.get("oracle") or {}).get(key, False))


def progress(line):
    """A line of the progress log on standard error: the oracle seconds of each run, for the T3 report. It is not data."""
    print(line, file=sys.stderr, flush=True)


def run_oracle(name, entry, checkout, universe, solution_argument, configuration, sdk, settings):
    """One oracle run, from the cache when its key is there. Only exit status 0 and 1 are kept; other statuses stop."""
    stub = oracle_setting(entry, "stubMissingImports")
    key = oracle_key(entry["commit"], universe, entry.get("properties", {}), configuration, settings.oracle_sha256, sdk, stub,
                     oracle_input=solution_argument)
    entry_path = os.path.join(settings.cache, "oracle", key + ".json")
    if os.path.exists(entry_path) and not settings.refresh:
        cached = read_json(entry_path)
        progress("%s oracle %s: 0.0 s (cache)" % (name, configuration))
        return cached["exitCode"], cached["oracle"]
    scratch_json = os.path.join(settings.cache, "tmp", "oracle-%s-%s.json" % (name, key[:16]))
    if os.path.exists(scratch_json):
        os.remove(scratch_json)
    arguments = oracle_arguments(checkout, solution_argument, scratch_json, entry.get("properties", {}), configuration, stub)
    started = time.perf_counter()
    result = run_process(command_for(settings.oracle) + arguments, os.path.join(settings.cache, "tmp"),
                         child_environment(settings.cache), "the oracle")
    progress("%s oracle %s: %.1f s (run)" % (name, configuration, time.perf_counter() - started))
    if result.returncode not in (0, 1):
        raise EnvironmentProblem("the oracle exited with %d for %s (%s): %s" % (
            result.returncode, name, configuration, result.stderr.strip()[-400:]))
    if not os.path.exists(scratch_json):
        raise EnvironmentProblem("the oracle exited with %d for %s (%s) and wrote no JSON" % (result.returncode, name, configuration))
    oracle_output = read_json(scratch_json)
    os.remove(scratch_json)
    write_json(entry_path, {"key": {
        "commit": entry["commit"],
        "configuration": configuration,
        "oracleInput": list(solution_argument),
        "oracleSha256": settings.oracle_sha256,
        "properties": {k: entry.get("properties", {})[k] for k in sorted(entry.get("properties", {}))},
        "sdk": sdk,
        "universe": sorted(universe),
    }, "exitCode": result.returncode, "oracle": oracle_output})
    return result.returncode, oracle_output


def closure_of(oracle_output, start):
    record = oracle_output["closures"][start]
    return set(record["closure"]), bool(record["complete"])


def run_cli_generate(name, config_path, settings, run_folder):
    """One slnfgen run for the configuration: returns the report, after the exit-status and SEL001 rules."""
    result = run_process(command_for(settings.cli) + ["generate", config_path, "--format", "json"], run_folder,
                         child_environment(settings.cache), "the CLI")
    try:
        report = json.loads(result.stdout)
    except ValueError:
        raise RepositoryFailure("the CLI printed no JSON report for %s (exit %d): %s" % (name, result.returncode, result.stderr.strip()[-300:]))
    findings = report.get("findings", [])
    if any(finding.get("id") == "SEL001" for finding in findings):
        raise CollectorRefusal("%s: a start pattern matches no project or more than one (SEL001); this is a bug in the pattern choice" % name)
    errors = [finding for finding in findings if finding.get("severity") == "error"]
    written = all(os.path.isfile(filter_report.get("outputPath", "")) for filter_report in report.get("filters", []))
    accepted = result.returncode == 0 or (result.returncode == 4 and all(finding.get("id") == "GEN003" for finding in errors))
    if not accepted or not written:
        raise RepositoryFailure("the CLI exited with %d for %s and the filters are %s" % (
            result.returncode, name, "written" if written else "incomplete"))
    return report


def read_filter_projects(path, solution_dir, checkout):
    document = read_json(path)
    return {repo_path(project, solution_dir, checkout) for project in document["solution"]["projects"]}


def measure_repository(name, entry, checkout, settings):
    """Runs the oracle in Debug and Release and the CLI once with one filter per sample. Nothing is classified here: the
    attribution of the run is decided over every repository (decide_attribution), then each one is classified by
    classify_repository. Returns the raw measurement."""
    cache = settings.cache
    if entry.get("generate") == "cache":
        checkout = make_sandbox(name, entry, checkout, settings)  # the oracle and the CLI never run on the checkout
        solution_path = os.path.join(checkout, SANDBOX_SOLUTION)
        universe = universe_of_solution(checkout, SANDBOX_SOLUTION)
        solution_argument = ["--projects"] + universe
    else:
        solution_path = os.path.join(checkout, entry["solution"])
        universe = universe_of_solution(checkout, entry["solution"])
        # The oracle gets the universe projects only. A solution may list entries that are not projects of the universe
        # (a .shproj, a .sqlproj, a .wixproj); the oracle evaluates every entry of a solution, so --solution would make
        # it evaluate and fail on them. The closures are then the universe's, and the key check below still applies.
        solution_argument = ["--projects"] + universe
    solution_dir = os.path.dirname(solution_path)
    sdk = sdk_version(settings.dotnet, checkout, cache)
    _, debug = run_oracle(name, entry, checkout, universe, solution_argument, "Debug", sdk, settings)
    _, release = run_oracle(name, entry, checkout, universe, solution_argument, "Release", sdk, settings)
    for oracle_output in (debug, release):
        if set(oracle_output["closures"]) != set(universe):
            raise CollectorRefusal("the oracle's closures of %s do not cover the solution's projects" % name)

    starts = sample_starts(universe)
    run_folder = os.path.join(cache, "runs", name)
    out_folder = os.path.join(run_folder, "out")
    shutil.rmtree(out_folder, ignore_errors=True)
    filters = []
    for index, start in enumerate(starts):
        pattern = pattern_of(start, universe, solution_dir, checkout)
        filters.append({"include": [{"project": pattern, "withDependencies": True}], "name": "s%03d" % index,
                        "output": {"directory": "out"}})
    config = slnfgen_config(solution_path, run_folder, entry.get("properties", {}), checkout, filters)
    config_path = os.path.join(run_folder, "slnfgen.json")
    write_json(config_path, config)
    report = run_cli_generate(name, config_path, settings, run_folder)

    by_name = {filter_report["name"]: filter_report for filter_report in report.get("filters", [])}
    filter_sets = {}
    for index, start in enumerate(starts):
        filter_report = by_name.get("s%03d" % index)
        if filter_report is None:
            raise RepositoryFailure("the CLI report has no filter for %s" % start)
        filter_sets[start] = read_filter_projects(filter_report["outputPath"], solution_dir, checkout)
        if start not in filter_sets[start]:
            raise CollectorRefusal("the filter of %s does not contain the start itself; the pattern is wrong" % start)

    findings = report.get("findings", [])
    evaluated = evaluated_share(universe, debug)
    if evaluated < MINIMUM_EVALUATED_SHARE:
        raise CollectorRefusal("%s: only %.3f of the projects evaluate; a repository below %.1f is not in the corpus" % (
            name, evaluated, MINIMUM_EVALUATED_SHARE))
    return {
        "name": name,
        "commit": entry["commit"],
        "findings": findings,
        "universe": universe,
        "starts": starts,
        "filterSets": filter_sets,
        "solutionDir": solution_dir,
        "checkout": checkout,
        "debug": debug,
        "release": release,
        "evaluatedShare": round(evaluated, 3),
    }


def classify_repository(raw, attribution):
    """The result block of one repository, classified under the run's attribution (message or evidence), from the raw
    measurement of measure_repository. The universe and the MSBuild version come back under '_universe' and '_msbuild'."""
    debug, release = raw["debug"], raw["release"]
    context = build_context(raw["universe"], debug, release, raw["findings"], raw["solutionDir"], raw["checkout"])
    samples = []
    for start in raw["starts"]:
        closure_debug, complete_debug = closure_of(debug, start)
        closure_release, complete_release = closure_of(release, start)
        samples.append(classify_sample(start, closure_debug, closure_release, complete_debug, complete_release,
                                       raw["filterSets"][start], context, attribution))
    accuracy = aggregate(samples, context.run_level_present, attribution)
    findings = raw["findings"]
    counts = collections.Counter(finding.get("id", "") for finding in findings)
    return {
        "name": raw["name"],
        "commit": raw["commit"],
        "dotnetSdk": debug["tool"]["dotnet"],
        "globalJson": debug["tool"]["globalJson"],
        "evaluatedShare": raw["evaluatedShare"],
        "findingCounts": {key: counts[key] for key in sorted(counts)},
        "unreadableImportFindings": sum(1 for finding in findings if finding.get("id") == "GEN006" and
                                        parse_message("GEN006", finding.get("message", ""))[0] == "UNREADABLE"),
        "truncatedUndefinedProperties": context.truncated_undefined,
        "accuracy": accuracy,
        "_universe": raw["universe"],
        "_msbuild": debug["tool"].get("msbuild"),
    }


def pattern_of(start, universe, solution_dir, checkout):
    """The name of a start without its extension when it is unique in the universe, else its path from the solution folder.
    With a sandbox the solution folder is the sandbox root, so the path never climbs out of it (no '..'); the released
    slnfgen matches such a pattern only when it stays inside the solution folder.
    """
    base = posixpath.basename(start)
    stem = os.path.splitext(base)[0]
    same = [other for other in universe if os.path.splitext(posixpath.basename(other))[0] == stem]
    if len(same) == 1:
        return stem
    return os.path.relpath(os.path.join(checkout, start), solution_dir).replace(os.sep, "/")


def build_context(universe, debug, release, findings, solution_dir, checkout):
    edges = {}
    closures = {}
    for configuration, oracle_output in (("Debug", debug), ("Release", release)):
        table = {}
        for source, rows in oracle_output.get("edges", {}).items():
            table[source] = [(row["to"], row["definedBy"]) for row in rows]
        edges[configuration] = table
        closures[configuration] = {name: frozenset(record["closure"])
                                   for name, record in oracle_output.get("closures", {}).items()}
    gen006, gen007, unreadable = set(), set(), set()
    truncated = 0
    for finding in findings:
        if finding.get("id") in ("GEN006", "GEN007"):
            kind, value = parse_message(finding["id"], finding.get("message", ""))
            if kind == "GEN006":
                gen006.add(repo_path(value, solution_dir, checkout))
            elif kind == "UNREADABLE":
                unreadable.add(repo_path(value, solution_dir, checkout))
            elif kind == "GEN007_TRUNCATED":
                names, hidden = value
                gen007.update(names)
                truncated += hidden
            else:
                gen007.update(value)
    cache = {}

    def reader(relative):
        if relative not in cache:
            path = os.path.join(checkout, relative)
            # an unreadable import names a file that is not on disk: it has no text
            cache[relative] = read_text(path) if os.path.isfile(path) else ""
        return cache[relative]

    return RunContext(universe, edges, gen006, gen007, any(f.get("id") == "GEN007" for f in findings), reader,
                      unreadable_imports=unreadable, truncated_undefined=truncated,
                      evidence=evidence_of(findings, solution_dir, checkout), closures=closures)


def evaluated_share(universe, debug):
    failed = {warning["project"] for warning in debug.get("warnings", []) if warning.get("kind") == "evaluation-failed"}
    return (len(universe) - len(failed & set(universe))) / float(len(universe))


def timing_solution(name, entry, checkout, settings):
    """The solution that the timing configuration names: the sandbox's all-projects solution, or the checkout's."""
    return os.path.join(timing_root(name, entry, checkout, settings), SANDBOX_SOLUTION if entry.get("generate") == "cache"
                        else entry["solution"])


def measure_timing(name, entry, checkout, solution_path, settings):
    """Times the CLI on the timing configuration, in fresh processes: two warm-up runs and seven recorded runs per mode."""
    folder = os.path.join(settings.cache, "timing", name)
    os.makedirs(folder, exist_ok=True)
    config = slnfgen_config(solution_path, folder, entry.get("properties", {}), checkout,
                            [{"name": "all", "output": {"directory": "out"}}])
    config_path = os.path.join(folder, "slnfgen.json")
    write_json(config_path, config)
    timing = collections.OrderedDict()
    shown_cli = os.path.basename(settings.cli)
    for mode, extra in TIMING_MODES:
        runs = []
        arguments = command_for(settings.cli) + ["generate", config_path, "--format", "json"] + extra
        for index in range(WARM_UP_RUNS + RECORDED_RUNS):
            started = time.perf_counter()
            result = run_process(arguments, folder, child_environment(settings.cache), "the CLI")
            elapsed = (time.perf_counter() - started) * 1000.0
            if result.returncode != 0:
                raise RepositoryFailure("timing run of %s failed with exit %d" % (name, result.returncode))
            if index >= WARM_UP_RUNS:
                runs.append(round(elapsed, 3))
        timing[mode] = collections.OrderedDict([
            ("medianMs", round(statistics.median(runs), 3)),
            ("minMs", min(runs)),
            ("maxMs", max(runs)),
            ("runs", len(runs)),
            ("runsMs", runs),
            ("command", " ".join([shown_cli, "generate", "<cache>/timing/%s/slnfgen.json" % name, "--format", "json"] + extra)),
        ])
    return timing


def tool_facts(settings, version):
    return collections.OrderedDict([
        ("version", version),
        ("commit", settings.tool_commit),
        ("buildConfiguration", settings.tool_build),
        ("runtime", "%s-%s" % (platform.system().lower(), platform.machine().lower())),
        ("binarySha256", sha256_of_file(settings.cli_file)),
    ])


def machine_facts(settings):
    facts = collections.OrderedDict()
    facts["os"] = platform.platform()
    cpu, cores = read_cpu_facts()
    if cpu:
        facts["cpu"] = cpu
    if cores:
        facts["cores"] = cores
    threads = os.cpu_count()
    if threads:
        facts["threads"] = threads
    memory = read_memory_gib()
    if memory is not None:
        facts["memoryGiB"] = memory
    result = run_process(command_for(settings.dotnet) + ["--version"], settings.cache, child_environment(settings.cache), "dotnet")
    if result.returncode == 0 and result.stdout.strip():
        facts["dotnetSdk"] = result.stdout.strip().splitlines()[0].strip()
    return facts


def read_cpu_facts():
    try:
        with open("/proc/cpuinfo", encoding="utf-8", errors="replace") as handle:
            lines = handle.read().splitlines()
    except OSError:
        return None, None
    model = next((line.split(":", 1)[1].strip() for line in lines if line.startswith("model name")), None)
    pairs = set()
    physical = core = None
    for line in lines + [""]:
        if line.startswith("physical id"):
            physical = line.split(":", 1)[1].strip()
        elif line.startswith("core id"):
            core = line.split(":", 1)[1].strip()
        elif not line.strip() and core is not None:
            pairs.add((physical, core))
            physical = core = None
    return model, len(pairs) or None


def read_memory_gib():
    try:
        with open("/proc/meminfo", encoding="utf-8", errors="replace") as handle:
            for line in handle:
                if line.startswith("MemTotal:"):
                    return round(int(line.split()[1]) / 1048576.0, 1)
    except (OSError, ValueError, IndexError):
        return None
    return None


# ---------------------------------------------------------------- commands

def collect_command(settings, args):
    if not args.tool_commit or not COMMIT_PATTERN.fullmatch(args.tool_commit):
        raise CollectorRefusal("--tool-commit is required: 40 lowercase hexadecimal characters of the tool's commit")
    if args.tool_build not in BUILD_CONFIGURATIONS:
        raise CollectorRefusal("--tool-build is required: one of %s" % ", ".join(BUILD_CONFIGURATIONS))
    if args.collected_on and not DATE_PATTERN.fullmatch(args.collected_on):
        raise CollectorRefusal("--collected-on must be YYYY-MM-DD")
    pins = load_pins(settings.fixtures)
    if any("timing" in entry.get("purposes", []) for entry in pins.values()) and not settings.timing:
        raise CollectorRefusal("a repository has the timing purpose: the collection needs --timing")
    prepare_cache(settings.cache)
    data = load_data(settings.data)
    version = read_tool_version(settings.cli, settings.cache, args)
    if data is not None and any(run["tool"]["version"] == version for run in data.get("runs", [])):
        raise CollectorRefusal("the data file already holds a run for tool version %s; a run is never replaced" % version)
    checkouts = {name: check_checkout(name, entry, settings.checkouts) for name, entry in pins.items()}
    try:
        collector_commit = git_output(settings.repo_root, "rev-parse", "HEAD")[1].strip()
    except OSError as problem:
        raise EnvironmentProblem("cannot run git: %s" % problem)
    if not COMMIT_PATTERN.fullmatch(collector_commit):
        raise CollectorRefusal("the collector's commit cannot be read; it is recorded in every run")
    settings.tool_commit = args.tool_commit
    settings.tool_build = args.tool_build
    settings.cli_file = settings.cli
    dotnet_facts = machine_facts(settings)

    repositories, results = [], []
    shared = {}
    raws = [(name, entry, measure_repository(name, entry, checkouts[name], settings)) for name, entry in pins.items()]
    attribution = decide_attribution([(name, raw["findings"]) for name, _entry, raw in raws]) or ATTRIBUTION_MESSAGE
    for name, entry, raw in raws:
        measured = classify_repository(raw, attribution)
        universe = measured.pop("_universe")
        msbuild = measured.pop("_msbuild")
        shared.setdefault("msbuild", msbuild)
        if "timing" in entry.get("purposes", []) and settings.timing:
            measured_timing = measure_timing(name, entry, timing_root(name, entry, checkouts[name], settings),
                                             timing_solution(name, entry, checkouts[name], settings),
                                             settings)
            ordered = collections.OrderedDict()
            for key in ("name", "commit", "dotnetSdk", "globalJson", "evaluatedShare", "findingCounts", "unreadableImportFindings",
                        "truncatedUndefinedProperties"):
                ordered[key] = measured[key]
            ordered["timing"] = measured_timing
            ordered["accuracy"] = measured["accuracy"]
            results.append(ordered)
        else:
            results.append(measured)
        repositories.append(repository_record(name, entry, len(universe)))

    if data is None:
        data = {"schemaVersion": SCHEMA_VERSION, "generatedBy": GENERATOR_NAME}
    data["repositories"] = repositories
    run = collections.OrderedDict([
        ("collectedOn", args.collected_on or time.strftime("%Y-%m-%d")),
        ("tool", tool_facts(settings, version)),
        ("collector", collections.OrderedDict([("script", GENERATOR_NAME), ("commit", collector_commit)])),
        ("machine", dotnet_facts),
        ("oracle", collections.OrderedDict([
            ("script", ORACLE_NAME),
            ("sha256", settings.oracle_sha256),
            ("msbuild", shared.get("msbuild")),
            ("configurations", list(CONFIGURATIONS)),
        ])),
        ("provenance", collections.OrderedDict([
            ("warmUpRuns", WARM_UP_RUNS if settings.timing else 0),
            ("recordedRuns", RECORDED_RUNS if settings.timing else 0),
            ("howToRepeat", "python3 %s %s" % (GENERATOR_NAME, " ".join(shlex.quote(item) for item in settings.argv))),
        ])),
        ("attribution", attribution),
        ("results", results),
    ])
    runs = [existing for existing in data.get("runs", [])] + [run]
    data["runs"] = sorted(runs, key=lambda item: version_key(item["tool"]["version"]))
    write_json(settings.data, data)
    return EXIT_OK


def repository_record(name, entry, project_count):
    solution = "generated (make-solution.py)" if entry.get("generate") == "cache" else entry["solution"]
    return collections.OrderedDict([
        ("name", name),
        ("url", entry["url"]),
        ("commit", entry["commit"]),
        ("solution", solution),
        ("properties", entry.get("properties", {})),
        ("purposes", entry.get("purposes", [])),
        ("projectCount", project_count),
        ("note", entry.get("note", "")),
    ])


def verify_command(settings, args):
    data = load_data(settings.data)
    if data is None or not data.get("runs"):
        raise CollectorRefusal("nothing to verify: %s holds no run" % settings.data)
    # --verify repeats the measurement in a fresh cache that it deletes afterwards: no entry of the stored run is read or
    # written, and the data file is never written.
    fresh = tempfile.mkdtemp(prefix="slnfgen-verify-")
    try:
        settings.cache = check_cache_location(fresh, settings.repo_root, settings.checkouts)
        prepare_cache(settings.cache)
        return verify_against(settings, args, data)
    finally:
        shutil.rmtree(fresh, ignore_errors=True)


def within_timing_tolerance(stored_ms, new_ms):
    """The 25 percent rule of --verify: the new median is within TIMING_TOLERANCE of the stored median, boundary included."""
    return abs(new_ms - stored_ms) <= TIMING_TOLERANCE * stored_ms


def verify_against(settings, args, data):
    latest = data["runs"][-1]
    version = read_tool_version(settings.cli, settings.cache, args)
    if version != latest["tool"]["version"]:
        raise EnvironmentProblem("the CLI reports %s but the latest run is %s" % (version, latest["tool"]["version"]))
    pins = load_pins(settings.fixtures)
    stored_results = {result["name"]: result for result in latest["results"]}
    names = [args.repo] if args.repo else list(stored_results)
    for name in names:
        if name not in pins or name not in stored_results:
            raise CollectorRefusal("%s is not a repository of the latest run" % name)
    settings.tool_commit = latest["tool"]["commit"]
    settings.tool_build = latest["tool"]["buildConfiguration"]
    settings.cli_file = settings.cli
    failures = 0
    for name in names:
        entry = pins[name]
        stored = stored_results[name]
        checkout = check_checkout(name, entry, settings.checkouts)
        raw = measure_repository(name, entry, checkout, settings)
        stored_attribution = latest.get("attribution", ATTRIBUTION_MESSAGE)  # a run without the field is a message run
        decided = decide_attribution([(name, raw["findings"])])
        measured = classify_repository(raw, stored_attribution)
        measured.pop("_universe")
        measured.pop("_msbuild")
        if measured["dotnetSdk"] != stored["dotnetSdk"]:
            raise EnvironmentProblem("%s: the oracle reports SDK %s; the run stored %s" % (name, measured["dotnetSdk"], stored["dotnetSdk"]))
        if decided is not None and decided != stored_attribution:
            failures += 1
            print("%s attribution: stored %s, new %s" % (name, stored_attribution, decided))
        else:
            failures += compare_accuracy(name, stored["accuracy"], measured["accuracy"])
        for key in ("unreadableImportFindings", "truncatedUndefinedProperties"):
            if measured[key] != stored.get(key):
                failures += 1
                print("%s %s: stored %s, new %s" % (name, key, stored.get(key), measured[key]))
        if "timing" in stored:
            fresh = measure_timing(name, entry, timing_root(name, entry, checkout, settings),
                                   timing_solution(name, entry, checkout, settings), settings)
            for mode, value in stored["timing"].items():
                difference = (fresh[mode]["medianMs"] - value["medianMs"]) / value["medianMs"]
                ok = within_timing_tolerance(value["medianMs"], fresh[mode]["medianMs"])
                failures += 0 if ok else 1
                print("%s timing.%s.medianMs: stored %s, new %s, difference %+.1f%% %s" % (
                    name, mode, value["medianMs"], fresh[mode]["medianMs"], difference * 100, "ok" if ok else "FAILED"))
    print("verify: %d check(s) failed" % failures if failures else "verify: every check passed")
    return EXIT_CHECK_FAILED if failures else EXIT_OK


def compare_accuracy(name, stored, measured):
    """Prints the stored value, the new value and the difference of every count; returns the number of mismatches."""
    failures = 0
    for key in stored:
        if key == "samples":
            continue
        if stored[key] != measured[key]:
            failures += 1
            print("%s accuracy.%s: stored %s, new %s, difference %s" % (name, key, stored[key], measured[key], _difference(stored[key], measured[key])))
    for old, new in zip(stored["samples"], measured["samples"]):
        for key in old:
            if old[key] != new[key]:
                failures += 1
                print("%s sample %s %s: stored %s, new %s" % (name, old["project"], key, old[key], new[key]))
    if not failures:
        print("%s: every accuracy count matches (%d samples)" % (name, len(stored["samples"])))
    return failures


def _difference(stored, new):
    if isinstance(stored, (int, float)) and isinstance(new, (int, float)):
        return new - stored
    return "not comparable"


# ---------------------------------------------------------------- arguments

def build_parser():
    parser = argparse.ArgumentParser(
        prog="collect-statistics.py",
        description="Collects the benchmark statistics and writes docs/data/statistics.json (schema version 2).",
        epilog="Exit status: 0 success; 1 a verify check failed; 2 usage error or refusal; 3 environment problem; "
               "4 incomplete run. Running MSBuild evaluation runs the code of the repository: use pinned public repositories. "
               "Disk: a generate cache entry copies its checkout into the cache (dotnet/extensions: about 45 MB).")
    parser.add_argument("--cli", metavar="PATH", help="the slnfgen executable (required for a collection and for --verify)")
    parser.add_argument("--tool-commit", metavar="SHA", help="the commit of the tool that --cli was built from (required for a collection)")
    parser.add_argument("--tool-build", metavar="NAME", choices=BUILD_CONFIGURATIONS,
                        help="how the CLI was obtained: release-download, published or built (required for a collection)")
    parser.add_argument("--fixtures", metavar="FILE", default="fixtures.json", help="the pins file (default: fixtures.json)")
    parser.add_argument("--checkouts", metavar="DIR", default=".fixtures", help="the folder of the checkouts (default: .fixtures)")
    parser.add_argument("--data", metavar="FILE", default="docs/data/statistics.json",
                        help="the data file (default: docs/data/statistics.json)")
    parser.add_argument("--cache-dir", metavar="DIR", help="the oracle, run and sandbox cache, outside the repository "
                        "(default: $XDG_CACHE_HOME/slnfgen-statistics or ~/.cache/slnfgen-statistics). A repository with "
                        "generate cache is copied into <cache>/sandbox, about the size of its checkout on disk "
                        "(45 MB for dotnet/extensions); the copy is reused while its commit is unchanged.")
    parser.add_argument("--refresh-oracle", action="store_true", help="run the oracle again and overwrite its cache entries")
    parser.add_argument("--timing", action="store_true", help="time the repositories with the timing purpose")
    parser.add_argument("--verify", action="store_true", help="repeat the measurement of the latest run and compare it; writes nothing")
    parser.add_argument("--repo", metavar="NAME", help="with --verify: check one repository only")
    parser.add_argument("--oracle", metavar="PATH", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), ORACLE_NAME),
                        help=argparse.SUPPRESS)
    parser.add_argument("--make-solution", metavar="PATH",
                        default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "make-solution.py"), help=argparse.SUPPRESS)
    parser.add_argument("--dotnet", metavar="PATH", default="dotnet", help=argparse.SUPPRESS)
    parser.add_argument("--collected-on", metavar="YYYY-MM-DD", help="the date recorded in the run (default: today)")
    return parser


def main(argv):
    parser = build_parser()
    args = parser.parse_args(argv)
    try:
        if args.verify:
            if not args.cli:
                raise CollectorRefusal("--verify needs --cli")
            settings = Settings(args)
            return verify_command(settings, args)
        if args.repo:
            raise CollectorRefusal("--repo is for --verify only; a collection covers the whole corpus")
        if not args.cli:
            raise CollectorRefusal("--cli is required for a collection")
        settings = Settings(args)
        return collect_command(settings, args)
    except CollectorRefusal as problem:
        print("collect-statistics: refused: %s" % problem, file=sys.stderr)
        return EXIT_USAGE
    except EnvironmentProblem as problem:
        print("collect-statistics: environment problem: %s" % problem, file=sys.stderr)
        return EXIT_ENVIRONMENT
    except RepositoryFailure as problem:
        print("collect-statistics: the run is incomplete and nothing was written: %s" % problem, file=sys.stderr)
        return EXIT_INCOMPLETE


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
