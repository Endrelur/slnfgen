#!/usr/bin/env python3
"""Renders the benchmark and accuracy statistics: SVG charts, marked table blocks, and a --check mode. Standard library only.

The single source of the numbers is docs/data/statistics.json. This script checks that file against the schema below,
writes docs/img/timing.svg and docs/img/accuracy.svg, and replaces the text between statistics marker pairs in the
documents. It never changes anything outside a marker pair. See openspec/changes/benchmark-statistics/specs/statistics.md.

Usage:
  scripts/render-statistics.py [--check] [--data FILE] [--fixtures FILE] [--images DIR] [--document FILE ...]

  --check            write nothing; print each generated file that differs, exit 1 if any differs
  --data FILE        the data file (default docs/data/statistics.json)
  --fixtures FILE    the pins (default fixtures.json); each repository commit must equal its pin
  --images DIR       where the SVG charts go (default docs/img)
  --document FILE    a document with marker pairs (default README.md and docs/benchmarks.md; may be repeated)

Exit status: 0 done (or --check found nothing to change), 1 --check found a difference, 2 refused (the data file or a
document is invalid, or the data file does not exist yet).

Schema, schemaVersion 1. Every object allows only the fields listed here; a field that is not listed is refused.
  top:          schemaVersion (1), collectedOn (YYYY-MM-DD), generatedBy, tool, machine, provenance, repositories,
                and an optional readme (text)
  tool:         version, commit (40 lowercase hex), buildConfiguration, runtime
  machine:      cpu, cores, threads, memoryGiB, os, dotnetSdk
  provenance:   collector {script, commit}, warmUpRuns, recordedRuns, howToRepeat
  repositories: a non-empty list of {name, url, commit, solution, projectCount, timing, accuracy}
  timing:       single, parallelAuto and parallel4, each {medianMs, minMs, maxMs, runs, runsMs, command}
                with 0 <= minMs <= medianMs <= maxMs, runsMs holding one value per run, and the three summary values
                equal to the median, minimum and maximum of runsMs (to 0.005 ms)
  accuracy:     {samples, method, sampledProjects, projectsWithMiss, groundTruthProjects, missedProjects,
                controlProjectsWithMiss}; samples is a list of {path, role} with role affected or control
"""
import argparse
import datetime
import json
import math
import re
import statistics
import sys
from pathlib import Path

SCHEMA_VERSION = 1
EXIT_OK = 0
EXIT_DIFFERS = 1
EXIT_REFUSED = 2

REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_DATA = REPO_ROOT / "docs" / "data" / "statistics.json"
DEFAULT_FIXTURES = REPO_ROOT / "fixtures.json"
DEFAULT_IMAGES = REPO_ROOT / "docs" / "img"
DEFAULT_DOCUMENTS = [REPO_ROOT / "README.md", REPO_ROOT / "docs" / "benchmarks.md"]
DATA_LABEL = "docs/data/statistics.json"

MODES = ("single", "parallelAuto", "parallel4")
METHODS = ("msbuild-evaluated", "static-upper-bound")
ROLES = ("affected", "control")
MEDIAN_TOLERANCE_MS = 0.005

SHA_PATTERN = re.compile(r"[0-9a-f]{40}")
NAME_PATTERN = re.compile(r"[a-z0-9][a-z0-9-]*")
DATE_PATTERN = re.compile(r"[0-9]{4}-[0-9]{2}-[0-9]{2}")

TOP_REQUIRED = ("schemaVersion", "collectedOn", "generatedBy", "tool", "machine", "provenance", "repositories")
TOP_OPTIONAL = ("readme",)
TOOL_KEYS = ("version", "commit", "buildConfiguration", "runtime")
MACHINE_KEYS = ("cpu", "cores", "threads", "memoryGiB", "os", "dotnetSdk")
PROVENANCE_KEYS = ("collector", "warmUpRuns", "recordedRuns", "howToRepeat")
COLLECTOR_KEYS = ("script", "commit")
REPOSITORY_KEYS = ("name", "url", "commit", "solution", "projectCount", "timing", "accuracy")
MODE_KEYS = ("medianMs", "minMs", "maxMs", "runs", "runsMs", "command")
ACCURACY_KEYS = (
    "samples", "method", "sampledProjects", "projectsWithMiss", "groundTruthProjects", "missedProjects",
    "controlProjectsWithMiss",
)
SAMPLE_KEYS = ("path", "role")

# Marks a field that is absent. check_object reports absent required fields once; the other checks skip them.
MISSING = object()


def field(obj, key):
    """Returns the value of a field, or MISSING when the object has no such field."""
    return obj.get(key, MISSING)


def child_path(parent, key):
    """Returns the JSON path of an object field."""
    return f"{parent}.{key}"


def item_path(parent, index):
    """Returns the JSON path of a list item."""
    return f"{parent}[{index}]"


def is_number(value):
    """Tells whether a value is a finite JSON number, and not a boolean."""
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def is_whole(value):
    """Tells whether a value is a JSON whole number, and not a boolean."""
    return isinstance(value, int) and not isinstance(value, bool)


def add_problem(problems, json_path, message):
    """Records one problem with the JSON path where it was found."""
    problems.append(f"{json_path}: {message}")


def check_object(problems, value, json_path, required, optional=()):
    """Checks that a value is an object with the required fields and no field outside the schema."""
    if not isinstance(value, dict):
        add_problem(problems, json_path, "must be an object")
        return False
    for key in required:
        if key not in value:
            add_problem(problems, child_path(json_path, key), "is required")
    allowed = set(required) | set(optional)
    for key in value:
        if key not in allowed:
            add_problem(problems, child_path(json_path, key), "is not a known field")
    return True


def check_text(problems, value, json_path):
    """Checks that a field is a text that is not empty."""
    if value is MISSING:
        return
    if not isinstance(value, str) or value.strip() == "":
        add_problem(problems, json_path, f"must be a non-empty text, found {value!r}")


def check_https_url(problems, value, json_path):
    """Checks that a field is an https address."""
    if value is MISSING:
        return
    if not isinstance(value, str) or not value.startswith("https://"):
        add_problem(problems, json_path, f"must be an https address, found {value!r}")


def check_integer(problems, value, json_path, minimum):
    """Checks that a field is a whole number at or above the minimum."""
    if value is MISSING:
        return
    if not is_whole(value):
        add_problem(problems, json_path, f"must be a whole number, found {value!r}")
    elif value < minimum:
        add_problem(problems, json_path, f"must be at least {minimum}, found {value}")


def check_number(problems, value, json_path, minimum):
    """Checks that a field is a finite number at or above the minimum."""
    if value is MISSING:
        return
    if not is_number(value):
        add_problem(problems, json_path, f"must be a finite number, found {value!r}")
    elif value < minimum:
        add_problem(problems, json_path, f"must be at least {minimum}, found {value}")


def check_sha(problems, value, json_path):
    """Checks that a field is a full commit SHA: 40 lowercase hexadecimal characters. Returns whether it is one."""
    if value is MISSING:
        return False
    if not isinstance(value, str) or SHA_PATTERN.fullmatch(value) is None:
        add_problem(problems, json_path, f"must be 40 lowercase hexadecimal characters, found {value!r}")
        return False
    return True


def check_choice(problems, value, json_path, choices):
    """Checks that a field is one of the allowed choices."""
    if value is MISSING:
        return
    if value not in choices:
        add_problem(problems, json_path, f"must be one of {', '.join(choices)}, found {value!r}")


def check_schema_version(problems, value):
    """Checks that the file declares the one schema version this renderer reads."""
    if value is MISSING:
        return
    if not is_whole(value) or value != SCHEMA_VERSION:
        add_problem(problems, "$.schemaVersion",
                    f"must be {SCHEMA_VERSION}, the only version this renderer reads; found {value!r}")


def check_collected_on(problems, value):
    """Checks that the collection date is a real calendar date written YYYY-MM-DD."""
    if value is MISSING:
        return
    try:
        if not isinstance(value, str) or DATE_PATTERN.fullmatch(value) is None:
            raise ValueError(value)
        datetime.date.fromisoformat(value)
    except ValueError:
        add_problem(problems, "$.collectedOn", f"must be a date written YYYY-MM-DD, found {value!r}")


def check_tool(problems, tool):
    """Checks the tool block: the version and commit of the CLI that was measured."""
    if check_object(problems, tool, "$.tool", TOOL_KEYS):
        check_text(problems, field(tool, "version"), "$.tool.version")
        check_sha(problems, field(tool, "commit"), "$.tool.commit")
        check_text(problems, field(tool, "buildConfiguration"), "$.tool.buildConfiguration")
        check_text(problems, field(tool, "runtime"), "$.tool.runtime")


def check_machine(problems, machine):
    """Checks the machine block: the facts a reader needs to compare numbers."""
    if check_object(problems, machine, "$.machine", MACHINE_KEYS):
        check_text(problems, field(machine, "cpu"), "$.machine.cpu")
        check_integer(problems, field(machine, "cores"), "$.machine.cores", 1)
        check_integer(problems, field(machine, "threads"), "$.machine.threads", 1)
        check_number(problems, field(machine, "memoryGiB"), "$.machine.memoryGiB", 0)
        check_text(problems, field(machine, "os"), "$.machine.os")
        check_text(problems, field(machine, "dotnetSdk"), "$.machine.dotnetSdk")


def check_provenance(problems, provenance):
    """Checks the provenance block: which collector ran, and how many runs it took."""
    if check_object(problems, provenance, "$.provenance", PROVENANCE_KEYS):
        collector = field(provenance, "collector")
        collector_path = "$.provenance.collector"
        if check_object(problems, collector, collector_path, COLLECTOR_KEYS):
            check_text(problems, field(collector, "script"), "$.provenance.collector.script")
            check_sha(problems, field(collector, "commit"), "$.provenance.collector.commit")
        check_integer(problems, field(provenance, "warmUpRuns"), "$.provenance.warmUpRuns", 0)
        check_integer(problems, field(provenance, "recordedRuns"), "$.provenance.recordedRuns", 1)
        check_text(problems, field(provenance, "howToRepeat"), "$.provenance.howToRepeat")


def check_mode_summary(problems, mode, json_path):
    """Checks the three summary times of one mode: each is a time, and min <= median <= max."""
    check_number(problems, field(mode, "medianMs"), child_path(json_path, "medianMs"), 0)
    check_number(problems, field(mode, "minMs"), child_path(json_path, "minMs"), 0)
    check_number(problems, field(mode, "maxMs"), child_path(json_path, "maxMs"), 0)
    median, minimum, maximum = (field(mode, key) for key in ("medianMs", "minMs", "maxMs"))
    if not (is_number(median) and is_number(minimum) and is_number(maximum)):
        return
    if minimum > median:
        add_problem(problems, child_path(json_path, "minMs"), f"must not be greater than medianMs ({median})")
    if maximum < median:
        add_problem(problems, child_path(json_path, "maxMs"), f"must not be less than medianMs ({median})")


def check_mode_runs(problems, mode, json_path):
    """Checks the recorded runs of one mode, and that the summary times are the statistics of those runs."""
    runs = field(mode, "runs")
    runs_ms = field(mode, "runsMs")
    runs_path = child_path(json_path, "runsMs")
    check_integer(problems, runs, child_path(json_path, "runs"), 1)
    if runs_ms is MISSING:
        return
    if not isinstance(runs_ms, list):
        add_problem(problems, runs_path, f"must be a list of times in milliseconds, found {runs_ms!r}")
        return
    for index, value in enumerate(runs_ms):
        check_number(problems, value, item_path(runs_path, index), 0)
    if is_whole(runs) and len(runs_ms) != runs:
        add_problem(problems, runs_path, f"must have one value per run ({runs}), found {len(runs_ms)}")
    if not runs_ms or not all(is_number(value) for value in runs_ms):
        return
    recomputed = {"medianMs": statistics.median(runs_ms), "minMs": min(runs_ms), "maxMs": max(runs_ms)}
    for key, expected in recomputed.items():
        stored = field(mode, key)
        if is_number(stored) and abs(stored - expected) > MEDIAN_TOLERANCE_MS:
            add_problem(problems, child_path(json_path, key),
                        f"must be the {key[:-2]} of runsMs ({expected}), found {stored}")


def check_mode(problems, mode, json_path):
    """Checks one timing mode: its summary, its recorded runs and the command that was timed."""
    if not check_object(problems, mode, json_path, MODE_KEYS):
        return
    check_mode_summary(problems, mode, json_path)
    check_mode_runs(problems, mode, json_path)
    check_text(problems, field(mode, "command"), child_path(json_path, "command"))


def check_timing(problems, timing, json_path):
    """Checks the timing block: one object for each of the three modes."""
    if check_object(problems, timing, json_path, MODES):
        for mode in MODES:
            check_mode(problems, timing[mode], child_path(json_path, mode))


def check_sample(problems, sample, json_path):
    """Checks one sampled project: its path and whether it is an affected project or a control."""
    if check_object(problems, sample, json_path, SAMPLE_KEYS):
        check_text(problems, field(sample, "path"), child_path(json_path, "path"))
        check_choice(problems, field(sample, "role"), child_path(json_path, "role"), ROLES)


def check_accuracy_counts(problems, accuracy, json_path):
    """Checks the counts of the accuracy block against each other, so that a miss cannot exceed its ground truth."""
    samples = accuracy["samples"]
    sampled = field(accuracy, "sampledProjects")
    with_miss = field(accuracy, "projectsWithMiss")
    ground_truth = field(accuracy, "groundTruthProjects")
    missed = field(accuracy, "missedProjects")
    control_miss = field(accuracy, "controlProjectsWithMiss")
    control_count = sum(1 for sample in samples if isinstance(sample, dict) and sample.get("role") == "control")
    if is_whole(sampled) and sampled != len(samples):
        add_problem(problems, child_path(json_path, "sampledProjects"),
                    f"must equal the number of samples ({len(samples)}), found {sampled}")
    if is_whole(sampled) and is_whole(with_miss) and with_miss > sampled:
        add_problem(problems, child_path(json_path, "projectsWithMiss"),
                    f"must not be greater than sampledProjects ({sampled}), found {with_miss}")
    if is_whole(ground_truth) and is_whole(missed) and missed > ground_truth:
        add_problem(problems, child_path(json_path, "missedProjects"),
                    f"must not be greater than groundTruthProjects ({ground_truth}), found {missed}")
    if is_whole(control_miss) and control_miss > control_count:
        add_problem(problems, child_path(json_path, "controlProjectsWithMiss"),
                    f"must not be greater than the number of control samples ({control_count}), found {control_miss}")


def check_accuracy(problems, accuracy, json_path):
    """Checks the accuracy block: the sample, the method, and the counts of projects found and missed."""
    if not check_object(problems, accuracy, json_path, ACCURACY_KEYS):
        return
    samples = field(accuracy, "samples")
    samples_path = child_path(json_path, "samples")
    if not isinstance(samples, list) or not samples:
        add_problem(problems, samples_path, "must be a non-empty list")
    else:
        for index, sample in enumerate(samples):
            check_sample(problems, sample, item_path(samples_path, index))
    check_choice(problems, field(accuracy, "method"), child_path(json_path, "method"), METHODS)
    check_integer(problems, field(accuracy, "sampledProjects"), child_path(json_path, "sampledProjects"), 1)
    check_integer(problems, field(accuracy, "projectsWithMiss"), child_path(json_path, "projectsWithMiss"), 0)
    check_integer(problems, field(accuracy, "groundTruthProjects"), child_path(json_path, "groundTruthProjects"), 1)
    check_integer(problems, field(accuracy, "missedProjects"), child_path(json_path, "missedProjects"), 0)
    check_integer(problems, field(accuracy, "controlProjectsWithMiss"),
                  child_path(json_path, "controlProjectsWithMiss"), 0)
    if isinstance(samples, list):
        check_accuracy_counts(problems, accuracy, json_path)


def check_pin(problems, name, commit, json_path, pins):
    """Checks that a repository is pinned in fixtures.json, and that its commit is the pinned commit."""
    if name not in pins:
        add_problem(problems, child_path(json_path, "name"), f"{name!r} is not pinned in fixtures.json")
        return
    pinned = pins[name].get("commit")
    if commit != pinned:
        add_problem(problems, child_path(json_path, "commit"),
                    f"must equal the pin in fixtures.json ({pinned}), found {commit}")


def check_repository(problems, repository, json_path, pins):
    """Checks one repository entry: its identity, its pin, its project count, its timing and its accuracy."""
    if not check_object(problems, repository, json_path, REPOSITORY_KEYS):
        return
    name = field(repository, "name")
    name_ok = isinstance(name, str) and NAME_PATTERN.fullmatch(name) is not None
    if not name_ok:
        add_problem(problems, child_path(json_path, "name"),
                    f"must be lowercase letters, digits and hyphens, found {name!r}")
    commit = field(repository, "commit")
    commit_ok = check_sha(problems, commit, child_path(json_path, "commit"))
    if name_ok and commit_ok:
        check_pin(problems, name, commit, json_path, pins)
    check_https_url(problems, field(repository, "url"), child_path(json_path, "url"))
    check_text(problems, field(repository, "solution"), child_path(json_path, "solution"))
    check_integer(problems, field(repository, "projectCount"), child_path(json_path, "projectCount"), 0)
    if "timing" in repository:
        check_timing(problems, repository["timing"], child_path(json_path, "timing"))
    if "accuracy" in repository:
        check_accuracy(problems, repository["accuracy"], child_path(json_path, "accuracy"))


def check_repositories(problems, repositories, pins):
    """Checks the list of repositories: non-empty, and each name at most once."""
    if not isinstance(repositories, list) or not repositories:
        add_problem(problems, "$.repositories", "must be a non-empty list")
        return
    seen_names = set()
    for index, repository in enumerate(repositories):
        repository_path = item_path("$.repositories", index)
        check_repository(problems, repository, repository_path, pins)
        name = field(repository, "name") if isinstance(repository, dict) else MISSING
        if isinstance(name, str):
            if name in seen_names:
                add_problem(problems, child_path(repository_path, "name"), f"{name!r} appears more than once")
            seen_names.add(name)


def validate_statistics(data, pins):
    """Returns every problem in the data file as 'JSON path: message'. An empty list means the file is valid."""
    problems = []
    if not check_object(problems, data, "$", TOP_REQUIRED, TOP_OPTIONAL):
        return problems
    check_schema_version(problems, field(data, "schemaVersion"))
    check_collected_on(problems, field(data, "collectedOn"))
    check_text(problems, field(data, "generatedBy"), "$.generatedBy")
    check_text(problems, field(data, "readme"), "$.readme")
    if "tool" in data:
        check_tool(problems, data["tool"])
    if "machine" in data:
        check_machine(problems, data["machine"])
    if "provenance" in data:
        check_provenance(problems, data["provenance"])
    if "repositories" in data:
        check_repositories(problems, data["repositories"], pins)
    return problems


def load_json_file(path, label):
    """Reads one JSON file. Returns (value, None), or (None, message) when the file is missing or not JSON."""
    try:
        with open(path, encoding="utf-8") as handle:
            return json.load(handle), None
    except OSError as error:
        return None, f"{label}: cannot be read ({error.strerror})"
    except json.JSONDecodeError as error:
        return None, f"{label}: not valid JSON at line {error.lineno}, column {error.colno}: {error.msg}"


def parse_arguments(argv):
    """Reads the command line. The documents default to the two statistics documents."""
    parser = argparse.ArgumentParser(description="Render the benchmark statistics: charts, tables and --check.")
    parser.add_argument("--check", action="store_true", help="write nothing; exit 1 when a generated file differs")
    parser.add_argument("--data", type=Path, default=DEFAULT_DATA, help="the statistics data file")
    parser.add_argument("--fixtures", type=Path, default=DEFAULT_FIXTURES, help="the pins in fixtures.json")
    parser.add_argument("--images", type=Path, default=DEFAULT_IMAGES, help="the folder for the SVG charts")
    parser.add_argument("--document", type=Path, action="append", default=None, help="a document with marker pairs")
    args = parser.parse_args(argv)
    if args.document is None:
        args.document = list(DEFAULT_DOCUMENTS)
    return args


def report_problems(problems, label):
    """Prints every problem on standard error, under the file it belongs to."""
    print(f"error: {label} is refused:", file=sys.stderr)
    for problem in problems:
        print(f"  {problem}", file=sys.stderr)


def main(argv):
    """Runs the renderer and returns the exit status."""
    args = parse_arguments(argv)
    data, error = load_json_file(args.data, args.data.as_posix())
    if error is not None:
        print(f"error: {error}", file=sys.stderr)
        return EXIT_REFUSED
    pins, error = load_json_file(args.fixtures, args.fixtures.as_posix())
    if error is not None:
        print(f"error: {error}", file=sys.stderr)
        return EXIT_REFUSED
    problems = validate_statistics(data, pins)
    if problems:
        report_problems(problems, DATA_LABEL)
        return EXIT_REFUSED
    print(f"{args.data.as_posix()}: valid (schema version {SCHEMA_VERSION})")
    return EXIT_OK


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
