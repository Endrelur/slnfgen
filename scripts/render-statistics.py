#!/usr/bin/env python3
"""Renders the benchmark and accuracy statistics: four SVG charts, the marked table blocks of the documents, and --check.
Standard library only.

The single source of the numbers is docs/data/statistics.json (schema version 2, written by scripts/collect-statistics.py).
This script checks that file against the schema below, writes docs/img/timing.svg, docs/img/accuracy-recall.svg,
docs/img/accuracy-unexplained.svg and docs/img/accuracy-complete.svg, and replaces the text between statistics marker
pairs in the documents. It never changes anything outside a marker pair. The spec is
openspec/changes/benchmark-statistics/specs/statistics.md.

Usage:
  scripts/render-statistics.py [--check] [--data FILE] [--fixtures FILE] [--images DIR] [--document FILE ...]

  --check            write nothing; print each generated file that differs, exit 1 if any differs
  --data FILE        the data file (default docs/data/statistics.json)
  --fixtures FILE    the pins in fixtures.json; each repository commit must equal its pin
  --images DIR       where the SVG charts go (default docs/img)
  --document FILE    a document with marker pairs (default README.md and docs/benchmarks.md; may be repeated).
                     A file named README.md may hold only the readme-* blocks.

Exit status: 0 done (or --check found nothing to change), 1 --check found a difference, 2 refused (the data file or a
document is invalid, or the data file does not exist yet).

Schema, schemaVersion 2. Every object allows only the fields listed here; a field that is not listed is refused.
  top:          schemaVersion (2), generatedBy, repositories, runs, and an optional readme (text)
  repositories: a non-empty list of {name, url, commit, solution, properties, purposes, projectCount, note}; each commit
                equals the pin in fixtures.json
  runs:         a non-empty list sorted by tool.version ascending, with no version twice; the latest run holds every
                repository of the pins
  run:          collectedOn (a real date), tool {version, commit, buildConfiguration, runtime, binarySha256}, collector
                {script, commit}, machine (any of os, cpu, cores, threads, memoryGiB, dotnetSdk), oracle {script, sha256,
                msbuild, configurations}, provenance {warmUpRuns, recordedRuns, howToRepeat}, an optional attribution
                (message or evidence; absent means message), results
  result:       {name, commit, dotnetSdk, globalJson, evaluatedShare (0.8 or more), findingCounts,
                unreadableImportFindings (the GEN006 findings that name an import file which is missing or unreadable),
                truncatedUndefinedProperties (the GEN007 names that the run hides: the K of 'and K more'),
                timing (only for a repository with the timing purpose, in the latest run), accuracy}
  timing:       single, parallelAuto and parallel4, each {medianMs, minMs, maxMs, runs (7 or more), runsMs, command} with
                0 <= minMs <= medianMs <= maxMs and the summary values equal to the median, minimum and maximum of runsMs
  accuracy:     the counts of the run and the samples; the counts of a valid sample are whole numbers, those of an invalid
                sample are null; the totals are the sums over the valid samples. In an evidence run, unexplainedExtras and
                each sample's unexplainedExtra are required (at most the extra and platformExtra counts of the sample); in
                a message run they must be absent.
"""
import argparse
import datetime
import json
import math
import os
import re
import statistics
import sys
from pathlib import Path
from xml.sax.saxutils import escape as xml_escape

EXIT_OK = 0
EXIT_DIFFERS = 1
EXIT_REFUSED = 2

REPO_ROOT = Path(__file__).resolve().parent.parent
DEFAULT_DATA = REPO_ROOT / "docs" / "data" / "statistics.json"
DEFAULT_FIXTURES = REPO_ROOT / "fixtures.json"
DEFAULT_IMAGES = REPO_ROOT / "docs" / "img"
DEFAULT_DOCUMENTS = [REPO_ROOT / "README.md", REPO_ROOT / "docs" / "benchmarks.md"]
DATA_LABEL = "docs/data/statistics.json"
SCHEMA_VERSION = 2

CHART_FILES = ("timing.svg", "accuracy-recall.svg", "accuracy-unexplained.svg", "accuracy-complete.svg")
MODES = ("single", "parallelAuto", "parallel4")
CHARTED_MODES = ("single", "parallelAuto")
PURPOSES = ("integration", "corpus", "timing")
BUILDS = ("release-download", "published", "built")
GLOBAL_JSON_STATES = ("as written", "absent", "reduced to msbuild-sdks")
MIN_EVALUATED_SHARE = 0.8
MIN_RECORDED_RUNS = 7
MEDIAN_TOLERANCE_MS = 0.005
SHA_PATTERN = re.compile(r"[0-9a-f]{40}")
SHA256_PATTERN = re.compile(r"[0-9a-f]{64}")
NAME_PATTERN = re.compile(r"[A-Za-z0-9][A-Za-z0-9._-]*")
VERSION_PATTERN = re.compile(r"\d+(\.\d+)+")
DATE_PATTERN = re.compile(r"\d{4}-\d{2}-\d{2}")
URL_PATTERN = re.compile(r"https://github\.com/[A-Za-z0-9._/-]+")

COUNT_FIELDS = ("sampled", "validSamples", "incompleteSamples", "groundTruthProjects", "foundProjects", "missedProjects",
                "extraProjects", "platformExtraProjects", "scopeExtraProjects", "completeFilters", "explainedLevel1",
                "explainedLevel2", "unexplainedMisses", "unexplainedRunLevelOnly")
SAMPLE_COUNT_FIELDS = ("truth", "found", "missed", "extra", "platformExtra", "scopeExtra",
                       "explainedLevel1", "explainedLevel2", "unexplained")
SAMPLE_FIELDS = ("project", "valid") + SAMPLE_COUNT_FIELDS + ("complete",)
# The fields of the evidence attribution (benchmark-statistics third amendment, scenarios 54 to 58): an evidence run has them,
# a message run has none. A run without the attribution field is a message run.
ATTRIBUTIONS = ("message", "evidence")
EVIDENCE_COUNT_FIELD = "unexplainedExtras"
EVIDENCE_SAMPLE_FIELD = "unexplainedExtra"
# the sample count field -> the accuracy total that is the sum of it over the valid samples
TOTAL_OF = {"truth": "groundTruthProjects", "found": "foundProjects", "missed": "missedProjects", "extra": "extraProjects",
            "platformExtra": "platformExtraProjects", "scopeExtra": "scopeExtraProjects",
            "explainedLevel1": "explainedLevel1", "explainedLevel2": "explainedLevel2", "unexplained": "unexplainedMisses"}

BLOCKS_IN_BENCHMARKS = ("timing-chart", "timing-table", "accuracy-recall-chart", "accuracy-unexplained-chart",
                        "accuracy-complete-chart", "accuracy-table", "headline-table", "corpus-table")
BLOCKS_IN_README = ("readme-chart", "readme-table")
BLOCK_NAMES = BLOCKS_IN_BENCHMARKS + BLOCKS_IN_README
MARKER_PATTERN = re.compile(r"<!-- statistics:(begin|end) ([a-z0-9-]+) -->")

CHART_WIDTH = 800
TIMING_HEIGHT = 480
ACCURACY_TOP = 104
ACCURACY_ROW = 44
LABEL_X = 10
BAR_X = 250
BAR_WIDTH_PX = 380
BAR_HEIGHT = 16
BACKGROUND = "#ffffff"
INK = "#1f2328"
MUTED = "#57606a"
GRID = "#d0d7de"
FONT = "Helvetica, Arial, sans-serif"
LATEST_COLORS = {"single": "#0550ae", "parallelAuto": "#1a7f37"}
PREVIOUS_COLORS = {"single": "#9ec5f0", "parallelAuto": "#a8dcb5"}
ACCURACY_COLORS = {
    "recall": ("#0550ae", "#9ec5f0"),
    "unexplained": ("#cf222e", "#ffaba8"),
    "complete": ("#1a7f37", "#a8dcb5"),
}
ACCURACY_TITLES = {
    "recall": ("Recall per repository (%)", "Recall in percent of the ground-truth projects"),
    "unexplained": ("Unexplained misses per repository", "Unexplained misses (count)"),
    "complete": ("Share of complete filters per repository (%)", "Share of complete filters, percent of the valid samples"),
}
ACCURACY_CHART_FILES = {"recall": "accuracy-recall.svg", "unexplained": "accuracy-unexplained.svg",
                        "complete": "accuracy-complete.svg"}


# ---------------------------------------------------------------- validation

def add_problem(problems, json_path, message):
    problems.append(f"{json_path or '(top level)'}: {message}")


def join_key(path, key):
    return f"{path}.{key}" if path else key


def is_whole(value):
    return isinstance(value, int) and not isinstance(value, bool)


def is_number(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def check_object(problems, value, json_path, required, optional=()):
    """Checks that value is an object with the required keys and no other keys. Returns True only when it is an object
    that holds every required key, so that a caller may read the required keys after it."""
    if not isinstance(value, dict):
        add_problem(problems, json_path, "must be an object")
        return False
    complete = True
    for key in required:
        if key not in value:
            add_problem(problems, join_key(json_path, key), "missing required field")
            complete = False
    for key in value:
        if key not in required and key not in optional:
            add_problem(problems, join_key(json_path, key), "unknown field; the schema does not allow it")
    return complete


def check_text(problems, value, json_path):
    if not isinstance(value, str) or not value.strip():
        add_problem(problems, json_path, "must be non-empty text")


def check_sha(problems, value, json_path, pattern=SHA_PATTERN, length=40):
    if not isinstance(value, str) or not pattern.fullmatch(value):
        add_problem(problems, json_path, f"must be {length} lowercase hexadecimal characters")


def check_count(problems, value, json_path):
    if not is_whole(value) or value < 0:
        add_problem(problems, json_path, "must be a whole number of 0 or more")
        return False
    return True


def check_number(problems, value, json_path, minimum=None, maximum=None):
    if not is_number(value):
        add_problem(problems, json_path, "must be a finite number")
        return False
    if minimum is not None and value < minimum:
        add_problem(problems, json_path, f"must be {minimum} or more")
        return False
    if maximum is not None and value > maximum:
        add_problem(problems, json_path, f"must be {maximum} or less")
        return False
    return True


def validate_statistics(data, pins):
    """Returns the list of problems, each 'json.path: message'. An empty list means the data is valid."""
    problems = []
    if not check_object(problems, data, "", ("schemaVersion", "generatedBy", "repositories", "runs"), ("readme",)):
        return problems
    version = data["schemaVersion"]
    if version == 1:
        add_problem(problems, "schemaVersion", "schema 1 is refused: the collector writes schema 2; "
                                               "regenerate the data with scripts/collect-statistics.py")
        return problems
    if version != SCHEMA_VERSION:
        add_problem(problems, "schemaVersion", f"must be {SCHEMA_VERSION}")
        return problems
    check_text(problems, data["generatedBy"], "generatedBy")
    names = check_repositories(problems, data["repositories"], pins)
    runs = data["runs"]
    if not isinstance(runs, list) or not runs:
        add_problem(problems, "runs", "must be a non-empty list of runs")
        return problems
    versions = [check_run(problems, run, f"runs[{index}]", names) for index, run in enumerate(runs)]
    usable = [version for version in versions if version is not None]
    if usable != sorted(usable) or len({tuple(v) for v in usable}) != len(usable):
        add_problem(problems, "runs", "must be sorted by tool.version ascending, with no version twice")
    check_latest(problems, runs[-1], f"runs[{len(runs) - 1}]", data["repositories"])
    return problems


def check_repositories(problems, repositories, pins):
    """Checks the repositories against the pins. Returns the list of names, or None when the list is not usable."""
    if not isinstance(repositories, list) or not repositories:
        add_problem(problems, "repositories", "must be a non-empty list")
        return None
    names = []
    for index, repository in enumerate(repositories):
        path = f"repositories[{index}]"
        if not check_object(problems, repository, path,
                            ("name", "url", "commit", "solution", "properties", "purposes", "projectCount", "note")):
            continue
        name = repository["name"]
        names.append(name)
        if not isinstance(name, str) or not NAME_PATTERN.fullmatch(name):
            add_problem(problems, join_key(path, "name"), "must be a repository name")
        if not isinstance(repository["url"], str) or not URL_PATTERN.fullmatch(repository["url"]):
            add_problem(problems, join_key(path, "url"), "must be an https GitHub URL")
        check_sha(problems, repository["commit"], join_key(path, "commit"))
        check_text(problems, repository["solution"], join_key(path, "solution"))
        if not isinstance(repository["properties"], dict):
            add_problem(problems, join_key(path, "properties"), "must be an object")
        if not isinstance(repository["purposes"], list) or not all(p in PURPOSES for p in repository["purposes"]):
            add_problem(problems, join_key(path, "purposes"), f"must be a list of {', '.join(PURPOSES)}")
        check_count(problems, repository["projectCount"], join_key(path, "projectCount"))
        check_text(problems, repository["note"], join_key(path, "note"))
        pin = pins.get(name) if isinstance(name, str) else None
        if pin is None:
            add_problem(problems, join_key(path, "name"), f"{name!r} is not a fixture in fixtures.json")
        elif pin.get("commit") != repository["commit"]:
            add_problem(problems, join_key(path, "commit"), "does not equal the pin in fixtures.json")
    if len(set(names)) != len(names):
        add_problem(problems, "repositories", "repository names must be unique")
    return names


def check_run(problems, run, path, names):
    """Checks one run. Returns its version as a list of ints, or None when the version is not usable."""
    if not check_object(problems, run, path, ("collectedOn", "tool", "collector", "machine", "oracle", "provenance", "results"),
                        ("attribution",)):
        return None
    attribution = run.get("attribution", "message")
    if attribution not in ATTRIBUTIONS:
        add_problem(problems, join_key(path, "attribution"), f"must be one of {', '.join(ATTRIBUTIONS)}")
        attribution = "message"
    collected = run["collectedOn"]
    if not isinstance(collected, str) or not DATE_PATTERN.fullmatch(collected):
        add_problem(problems, join_key(path, "collectedOn"), "must be a date, YYYY-MM-DD")
    else:
        try:
            datetime.date.fromisoformat(collected)
        except ValueError:
            add_problem(problems, join_key(path, "collectedOn"), "is not a real date")
    version = check_tool(problems, run["tool"], join_key(path, "tool"))
    if check_object(problems, run["collector"], join_key(path, "collector"), ("script", "commit")):
        check_text(problems, run["collector"]["script"], join_key(path, "collector.script"))
        check_sha(problems, run["collector"]["commit"], join_key(path, "collector.commit"))
    check_machine(problems, run["machine"], join_key(path, "machine"))
    check_oracle(problems, run["oracle"], join_key(path, "oracle"))
    if check_object(problems, run["provenance"], join_key(path, "provenance"), ("warmUpRuns", "recordedRuns", "howToRepeat")):
        check_count(problems, run["provenance"]["warmUpRuns"], join_key(path, "provenance.warmUpRuns"))
        check_count(problems, run["provenance"]["recordedRuns"], join_key(path, "provenance.recordedRuns"))
        check_text(problems, run["provenance"]["howToRepeat"], join_key(path, "provenance.howToRepeat"))
    results = run["results"]
    if not isinstance(results, list):
        add_problem(problems, join_key(path, "results"), "must be a list")
        return version
    seen = []
    for index, result in enumerate(results):
        seen.append(check_result(problems, result, f"{path}.results[{index}]", names, attribution))
    if len(set(seen)) != len(seen):
        add_problem(problems, join_key(path, "results"), "repository names must be unique in a run")
    return version


def check_tool(problems, tool, path):
    if not check_object(problems, tool, path, ("version", "commit", "buildConfiguration", "runtime", "binarySha256")):
        return None
    version = tool["version"]
    if not isinstance(version, str) or not VERSION_PATTERN.fullmatch(version):
        add_problem(problems, join_key(path, "version"), "must be a dotted version such as 0.2.0")
        version = None
    check_sha(problems, tool["commit"], join_key(path, "commit"))
    if tool["buildConfiguration"] not in BUILDS:
        add_problem(problems, join_key(path, "buildConfiguration"), f"must be one of {', '.join(BUILDS)}")
    check_text(problems, tool["runtime"], join_key(path, "runtime"))
    check_sha(problems, tool["binarySha256"], join_key(path, "binarySha256"), SHA256_PATTERN, 64)
    return [int(part) for part in version.split(".")] if version else None


def check_machine(problems, machine, path):
    if not check_object(problems, machine, path, (), ("os", "cpu", "cores", "threads", "memoryGiB", "dotnetSdk")):
        return
    for key in ("os", "cpu", "dotnetSdk"):
        if key in machine:
            check_text(problems, machine[key], join_key(path, key))
    for key in ("cores", "threads"):
        if key in machine:
            check_count(problems, machine[key], join_key(path, key))
    if "memoryGiB" in machine:
        check_number(problems, machine["memoryGiB"], join_key(path, "memoryGiB"), minimum=0)


def check_oracle(problems, oracle, path):
    if not check_object(problems, oracle, path, ("script", "sha256", "msbuild", "configurations")):
        return
    check_text(problems, oracle["script"], join_key(path, "script"))
    check_sha(problems, oracle["sha256"], join_key(path, "sha256"), SHA256_PATTERN, 64)
    check_text(problems, oracle["msbuild"], join_key(path, "msbuild"))
    if oracle["configurations"] != ["Debug", "Release"]:
        add_problem(problems, join_key(path, "configurations"), "must be [\"Debug\", \"Release\"]")


def check_result(problems, result, path, names, attribution="message"):
    """Checks one repository result of a run. Returns its name, or None."""
    if not check_object(problems, result, path, ("name", "commit", "dotnetSdk", "globalJson", "evaluatedShare",
                                                  "findingCounts", "unreadableImportFindings", "truncatedUndefinedProperties",
                                                  "accuracy"), ("timing",)):
        return None
    name = result["name"]
    if names is not None and name not in names:
        add_problem(problems, join_key(path, "name"), "is not a repository of the pins")
    check_sha(problems, result["commit"], join_key(path, "commit"))
    check_text(problems, result["dotnetSdk"], join_key(path, "dotnetSdk"))
    if result["globalJson"] not in GLOBAL_JSON_STATES:
        add_problem(problems, join_key(path, "globalJson"), f"must be one of {', '.join(GLOBAL_JSON_STATES)}")
    if check_number(problems, result["evaluatedShare"], join_key(path, "evaluatedShare"), 0, 1) and \
            result["evaluatedShare"] < MIN_EVALUATED_SHARE:
        add_problem(problems, join_key(path, "evaluatedShare"),
                    f"is below {MIN_EVALUATED_SHARE}: such a repository is not usable and is not in the corpus")
    if isinstance(result["findingCounts"], dict):
        for finding_id, count in result["findingCounts"].items():
            check_count(problems, count, join_key(join_key(path, "findingCounts"), finding_id))
    else:
        add_problem(problems, join_key(path, "findingCounts"), "must be an object")
    check_count(problems, result["unreadableImportFindings"], join_key(path, "unreadableImportFindings"))
    check_count(problems, result["truncatedUndefinedProperties"], join_key(path, "truncatedUndefinedProperties"))
    if "timing" in result:
        check_timing(problems, result["timing"], join_key(path, "timing"))
    check_accuracy(problems, result["accuracy"], join_key(path, "accuracy"), attribution)
    return name


def check_timing(problems, timing, path):
    if check_object(problems, timing, path, MODES):
        for mode in MODES:
            check_mode(problems, timing[mode], join_key(path, mode))


def check_mode(problems, mode, path):
    if not check_object(problems, mode, path, ("medianMs", "minMs", "maxMs", "runs", "runsMs", "command")):
        return
    numeric = [check_number(problems, mode[key], join_key(path, key), minimum=0) for key in ("medianMs", "minMs", "maxMs")]
    runs_ok = check_count(problems, mode["runs"], join_key(path, "runs"))
    if runs_ok and mode["runs"] < MIN_RECORDED_RUNS:
        add_problem(problems, join_key(path, "runs"), f"must be {MIN_RECORDED_RUNS} or more recorded runs")
    check_text(problems, mode["command"], join_key(path, "command"))
    runs_ms = mode["runsMs"]
    if not isinstance(runs_ms, list) or not all(is_number(v) and v >= 0 for v in runs_ms):
        add_problem(problems, join_key(path, "runsMs"), "must be a list of times of 0 or more")
        return
    if runs_ok and len(runs_ms) != mode["runs"]:
        add_problem(problems, join_key(path, "runsMs"), "must hold one value per recorded run")
        return
    if not all(numeric) or not runs_ms:
        return
    if not mode["minMs"] <= mode["medianMs"] <= mode["maxMs"]:
        add_problem(problems, join_key(path, "minMs"), "must satisfy minMs <= medianMs <= maxMs")
    for key, expected in (("medianMs", statistics.median(runs_ms)), ("minMs", min(runs_ms)), ("maxMs", max(runs_ms))):
        if abs(mode[key] - expected) > MEDIAN_TOLERANCE_MS:
            add_problem(problems, join_key(path, key), f"must equal the {key[:-2]} of runsMs ({expected:.3f})")


def check_accuracy(problems, accuracy, path, attribution="message"):
    evidence = attribution == "evidence"
    required = COUNT_FIELDS + ((EVIDENCE_COUNT_FIELD,) if evidence else ()) + ("samples",)
    if not check_object(problems, accuracy, path, required):
        return
    for field in required[:-1]:
        check_count(problems, accuracy[field], join_key(path, field))
    samples = accuracy["samples"]
    if not isinstance(samples, list):
        add_problem(problems, join_key(path, "samples"), "must be a list")
        return
    valid = [sample for index, sample in enumerate(samples)
             if check_sample(problems, sample, f"{path}.samples[{index}]", attribution)]
    if is_whole(accuracy["sampled"]) and accuracy["sampled"] != len(samples):
        add_problem(problems, join_key(path, "sampled"), f"must equal the {len(samples)} samples listed")
    if is_whole(accuracy["validSamples"]) and accuracy["validSamples"] != len(valid):
        add_problem(problems, join_key(path, "validSamples"), f"must equal the {len(valid)} valid samples")
    if is_whole(accuracy["incompleteSamples"]) and is_whole(accuracy["sampled"]) and \
            accuracy["incompleteSamples"] != accuracy["sampled"] - len(valid):
        add_problem(problems, join_key(path, "incompleteSamples"), "must equal sampled minus validSamples")
    for field in SAMPLE_COUNT_FIELDS:
        total = sum(sample[field] for sample in valid if is_whole(sample[field]))
        if is_whole(accuracy[TOTAL_OF[field]]) and accuracy[TOTAL_OF[field]] != total:
            add_problem(problems, join_key(path, TOTAL_OF[field]), f"must be the sum over the valid samples ({total})")
    if evidence and is_whole(accuracy[EVIDENCE_COUNT_FIELD]):
        total = sum(sample[EVIDENCE_SAMPLE_FIELD] for sample in valid if is_whole(sample[EVIDENCE_SAMPLE_FIELD]))
        if accuracy[EVIDENCE_COUNT_FIELD] != total:
            add_problem(problems, join_key(path, EVIDENCE_COUNT_FIELD), f"must be the sum over the valid samples ({total})")
    complete_total = sum(1 for sample in valid if sample["complete"] is True)
    if is_whole(accuracy["completeFilters"]) and accuracy["completeFilters"] != complete_total:
        add_problem(problems, join_key(path, "completeFilters"), f"must be the {complete_total} complete valid samples")
    if is_whole(accuracy["missedProjects"]) and is_whole(accuracy["groundTruthProjects"]) and \
            accuracy["missedProjects"] > accuracy["groundTruthProjects"]:
        add_problem(problems, join_key(path, "missedProjects"), "must not exceed groundTruthProjects")
    if is_whole(accuracy["unexplainedRunLevelOnly"]) and is_whole(accuracy["unexplainedMisses"]) and \
            accuracy["unexplainedRunLevelOnly"] > accuracy["unexplainedMisses"]:
        add_problem(problems, join_key(path, "unexplainedRunLevelOnly"), "must not exceed unexplainedMisses")


def check_sample(problems, sample, path, attribution="message"):
    """Checks one sample. Returns True when it is a valid sample."""
    extra_fields = (EVIDENCE_SAMPLE_FIELD,) if attribution == "evidence" else ()
    if not check_object(problems, sample, path, SAMPLE_FIELDS + extra_fields):
        return False
    check_text(problems, sample["project"], join_key(path, "project"))
    if not isinstance(sample["valid"], bool):
        add_problem(problems, join_key(path, "valid"), "must be true or false")
        return False
    if not sample["valid"]:
        for field in SAMPLE_COUNT_FIELDS + ("complete",) + extra_fields:
            if sample[field] is not None:
                add_problem(problems, join_key(path, field), "must be null for a sample that is not valid")
        return False
    for field in SAMPLE_COUNT_FIELDS + extra_fields:
        check_count(problems, sample[field], join_key(path, field))
    if not isinstance(sample["complete"], bool):
        add_problem(problems, join_key(path, "complete"), "must be true or false for a valid sample")
        return True
    if not all(is_whole(sample[field]) for field in SAMPLE_COUNT_FIELDS):
        return True
    if sample["truth"] != sample["found"] + sample["missed"]:
        add_problem(problems, join_key(path, "truth"), "must equal found plus missed")
    if sample["missed"] > sample["truth"]:
        add_problem(problems, join_key(path, "missed"), "must not exceed truth")
    if sample["explainedLevel1"] + sample["explainedLevel2"] + sample["unexplained"] != sample["missed"]:
        add_problem(problems, join_key(path, "unexplained"),
                    "explainedLevel1 + explainedLevel2 + unexplained must equal missed")
    if sample["complete"] != (sample["missed"] == 0 and sample["extra"] == 0):
        add_problem(problems, join_key(path, "complete"),
                    "must be true exactly when no project is missed and no error extra")
    if extra_fields and is_whole(sample[EVIDENCE_SAMPLE_FIELD]) and \
            sample[EVIDENCE_SAMPLE_FIELD] > sample["extra"] + sample["platformExtra"]:
        add_problem(problems, join_key(path, EVIDENCE_SAMPLE_FIELD),
                    "must not exceed the extra and platformExtra counts of the sample (the extras of the universe)")
    return True


def check_latest(problems, run, path, repositories):
    """The latest run holds every repository of the pins, each at its pinned commit, with timing exactly where it is due."""
    results = run.get("results") if isinstance(run, dict) else None
    if not isinstance(results, list) or not isinstance(repositories, list):
        return
    by_name = {repo["name"]: repo for repo in repositories if isinstance(repo, dict) and "name" in repo}
    names = [result.get("name") for result in results if isinstance(result, dict)]
    for name in sorted(set(by_name) - set(names)):
        add_problem(problems, join_key(path, "results"), f"holds no result for the repository {name}")
    for name in sorted(set(names) - set(by_name)):
        add_problem(problems, join_key(path, "results"), f"holds a result for {name}, which is not a repository of the pins")
    for index, result in enumerate(results):
        repo = by_name.get(result.get("name")) if isinstance(result, dict) else None
        if repo is None:
            continue
        where = f"{path}.results[{index}]"
        if result.get("commit") != repo.get("commit"):
            add_problem(problems, join_key(where, "commit"), "must equal the pinned commit of the latest run")
        timed = "timing" in repo.get("purposes", [])
        if timed and "timing" not in result:
            add_problem(problems, join_key(where, "timing"), "missing: the repository has the timing purpose")
        if not timed and "timing" in result:
            add_problem(problems, join_key(where, "timing"), "present: the repository has no timing purpose")


# ---------------------------------------------------------------- derived values

def run_pair(data):
    """Returns (latest, previous): the latest run and the one before it (None when there is only one run)."""
    runs = data["runs"]
    return runs[-1], (runs[-2] if len(runs) >= 2 else None)


def version_of(run):
    return run["tool"]["version"]


def results_by_name(run):
    return {result["name"]: result for result in run["results"]} if run else {}


def repository_index(data):
    return {repo["name"]: repo for repo in data["repositories"]}


def pin_changed(latest_result, previous_result):
    return previous_result is not None and previous_result["commit"] != latest_result["commit"]


def label_of(name, changed):
    return f"{name} (pin changed)" if changed else name


def percent(part, whole):
    return 100.0 * part / whole if whole else 0.0


def recall_of(accuracy):
    return percent(accuracy["foundProjects"], accuracy["groundTruthProjects"])


def complete_share_of(accuracy):
    return percent(accuracy["completeFilters"], accuracy["validSamples"])


def format_ms(value):
    return f"{value:.1f}"


def format_percent(value):
    return f"{value:.1f}%"


def pooled(run):
    return {field: sum(result["accuracy"][field] for result in run["results"]) for field in COUNT_FIELDS}


def accuracy_value(kind, accuracy):
    """Returns (value, label) of one accuracy measure for one repository."""
    if kind == "recall":
        value = recall_of(accuracy)
        return value, f"{format_percent(value)} ({accuracy['foundProjects']}/{accuracy['groundTruthProjects']})"
    if kind == "unexplained":
        return accuracy["unexplainedMisses"], str(accuracy["unexplainedMisses"])
    value = complete_share_of(accuracy)
    return value, f"{format_percent(value)} ({accuracy['completeFilters']}/{accuracy['validSamples']})"


def accuracy_rows(data, kind):
    """The rows of one accuracy chart: (name, value, label, previous value, previous label, pin changed), sorted by value
    descending and then by name ascending."""
    latest, previous = run_pair(data)
    previous_results = results_by_name(previous)
    rows = []
    for result in latest["results"]:
        value, label = accuracy_value(kind, result["accuracy"])
        before = previous_results.get(result["name"])
        previous_value, previous_label = (None, None)
        if before is not None:
            previous_value, previous_label = accuracy_value(kind, before["accuracy"])
        rows.append((result["name"], value, label, previous_value, previous_label, pin_changed(result, before)))
    rows.sort(key=lambda row: (-row[1], row[0]))
    return rows


# ---------------------------------------------------------------- SVG

def esc(text):
    return xml_escape(text, {'"': "&quot;"})


def svg_text(x, y, text, size=13, anchor="start", weight="normal", fill=INK, css_class=None):
    klass = f' class="{css_class}"' if css_class else ""
    return (f'<text x="{x:.1f}" y="{y:.1f}" font-family="{FONT}" font-size="{size}" text-anchor="{anchor}" '
            f'font-weight="{weight}" fill="{fill}"{klass}>{esc(text)}</text>')


def svg_rect(x, y, width, height, fill, css_class):
    return f'<rect class="{css_class}" x="{x:.1f}" y="{y:.1f}" width="{width:.1f}" height="{height:.1f}" fill="{fill}"/>'


def svg_document(title, description, height, body):
    lines = [
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {CHART_WIDTH} {height}" '
        f'width="{CHART_WIDTH}" height="{height}" role="img">',
        f"<title>{esc(title)}</title>",
        f"<desc>{esc(description)}</desc>",
        f'<rect width="{CHART_WIDTH}" height="{height}" fill="{BACKGROUND}"/>',
    ]
    lines.extend(body)
    lines.append("</svg>")
    return "\n".join(lines) + "\n"


def timing_groups(data):
    """The timed repositories of the latest run, by name: (name, pin changed, entries). An entry is (run kind, version,
    mode, median in ms)."""
    latest, previous = run_pair(data)
    previous_results = results_by_name(previous)
    groups = []
    for result in sorted(latest["results"], key=lambda r: r["name"]):
        if "timing" not in result:
            continue
        before = previous_results.get(result["name"])
        entries = [("latest", version_of(latest), mode, result["timing"][mode]["medianMs"]) for mode in CHARTED_MODES]
        if before is not None and "timing" in before:
            entries += [("previous", version_of(previous), mode, before["timing"][mode]["medianMs"]) for mode in CHARTED_MODES]
        groups.append((result["name"], pin_changed(result, before), entries))
    return groups


def nice_ceiling(maximum):
    if maximum <= 0:
        return 1.0
    magnitude = 10 ** math.floor(math.log10(maximum))
    for step in (1, 2, 2.5, 5, 10):
        if step * magnitude >= maximum:
            return step * magnitude
    return 10 * magnitude


def render_timing_svg(data):
    groups = timing_groups(data)
    latest, previous = run_pair(data)
    top = nice_ceiling(max([entry[3] for _name, _changed, entries in groups for entry in entries] or [1.0]))
    plot_left, plot_right, plot_top, plot_bottom = 90, 770, 130, 400
    body = [svg_text(LABEL_X, 30, "Median time per timed repository (ms)", size=16, weight="bold")]
    legend = [("latest", version_of(latest), mode) for mode in CHARTED_MODES]
    if previous is not None:
        legend += [("previous", version_of(previous), mode) for mode in CHARTED_MODES]
    legend_x = LABEL_X
    for kind, version, mode in legend:
        colors = LATEST_COLORS if kind == "latest" else PREVIOUS_COLORS
        text = f"{kind} {version} {mode}"
        body.append(svg_rect(legend_x, 48, 12, 12, colors[mode], "swatch"))
        body.append(svg_text(legend_x + 16, 58, text, size=12, fill=MUTED))
        legend_x += 16 + 7 * len(text) + 14
    for tick in range(5):
        value = top * tick / 4.0
        y = plot_bottom - (plot_bottom - plot_top) * tick / 4.0
        body.append(f'<line x1="{plot_left}" y1="{y:.1f}" x2="{plot_right}" y2="{y:.1f}" stroke="{GRID}"/>')
        body.append(svg_text(plot_left - 8, y + 4, f"{value:.0f}", size=11, anchor="end", fill=MUTED))
    slot = (plot_right - plot_left) / max(1, len(groups))
    bar_width = 26
    for group_index, (name, changed, entries) in enumerate(groups):
        center = plot_left + slot * (group_index + 0.5)
        start_x = center - (len(entries) * (bar_width + 4) - 4) / 2.0
        for entry_index, (kind, _version, mode, value) in enumerate(entries):
            height = (plot_bottom - plot_top) * value / top
            x = start_x + entry_index * (bar_width + 4)
            colors = LATEST_COLORS if kind == "latest" else PREVIOUS_COLORS
            body.append(svg_rect(x, plot_bottom - height, bar_width, height, colors[mode], f"bar {kind} {mode}"))
            body.append(svg_text(x + bar_width / 2.0, plot_bottom - height - 5, format_ms(value), size=11, anchor="middle"))
        body.append(svg_text(center, plot_bottom + 20, label_of(name, changed), size=13, anchor="middle", css_class="row-label"))
    if groups:
        parts = []
        for name, _changed, entries in groups:
            values = ", ".join(f"{kind} {version} {mode} {format_ms(value)} ms" for kind, version, mode, value in entries)
            parts.append(f"{name}: {values}")
        description = "Median milliseconds per timed repository. " + "; ".join(parts) + "."
    else:
        description = "No repository has the timing purpose in the latest run."
    return svg_document("Timing: median time per timed repository", description, TIMING_HEIGHT, body)


def render_accuracy_svg(data, kind):
    rows = accuracy_rows(data, kind)
    latest, previous = run_pair(data)
    title, axis = ACCURACY_TITLES[kind]
    top = float(max([row[1] for row in rows] + [row[3] or 0 for row in rows] + [1])) if kind == "unexplained" else 100.0
    height = ACCURACY_TOP + max(1, len(rows)) * ACCURACY_ROW + 56
    latest_color, previous_color = ACCURACY_COLORS[kind]
    body = [svg_text(LABEL_X, 30, title, size=16, weight="bold")]
    body.append(svg_rect(LABEL_X, 46, 12, 12, latest_color, "swatch"))
    body.append(svg_text(LABEL_X + 18, 57, f"latest {version_of(latest)}", size=12, fill=MUTED))
    if previous is not None:
        body.append(svg_rect(LABEL_X + 150, 46, 12, 12, previous_color, "swatch"))
        body.append(svg_text(LABEL_X + 168, 57, f"previous {version_of(previous)}", size=12, fill=MUTED))
    for tick in range(5):
        x = BAR_X + BAR_WIDTH_PX * tick / 4.0
        body.append(f'<line x1="{x:.1f}" y1="{ACCURACY_TOP - 6}" x2="{x:.1f}" y2="{height - 40}" stroke="{GRID}"/>')
        body.append(svg_text(x, height - 22, f"{top * tick / 4.0:.0f}", size=11, anchor="middle", fill=MUTED))
    body.append(svg_text(BAR_X + BAR_WIDTH_PX, height - 6, axis, size=11, anchor="end", fill=MUTED))
    for index, (name, value, label, previous_value, previous_label, changed) in enumerate(rows):
        row_top = ACCURACY_TOP + index * ACCURACY_ROW
        body.append(svg_text(LABEL_X, row_top + 14, label_of(name, changed), size=13, css_class="row-label"))
        width = BAR_WIDTH_PX * value / top
        body.append(svg_rect(BAR_X, row_top, width, BAR_HEIGHT, latest_color, "bar latest"))
        body.append(svg_text(BAR_X + width + 6, row_top + 13, label, size=12))
        if previous is not None and previous_value is not None:
            width = BAR_WIDTH_PX * previous_value / top
            body.append(svg_rect(BAR_X, row_top + 18, width, BAR_HEIGHT, previous_color, "bar previous"))
            body.append(svg_text(BAR_X + width + 6, row_top + 31, f"{version_of(previous)} {previous_label}", size=12, fill=MUTED))
    if rows:
        parts = []
        for name, _value, label, _previous_value, previous_label, _changed in rows:
            text = f"{name} {label} in {version_of(latest)}"
            if previous_label is not None:
                text += f"; {version_of(previous)} {previous_label}"
            parts.append(text)
        description = f"{axis}, per repository, latest run {version_of(latest)}: " + "; ".join(parts) + "."
    else:
        description = "No repository in the latest run."
    return svg_document(title, description, height, body)


def chart_files(data, images_dir):
    """The four chart files, as (path, text)."""
    files = [(images_dir / "timing.svg", render_timing_svg(data))]
    for kind in ("recall", "unexplained", "complete"):
        files.append((images_dir / ACCURACY_CHART_FILES[kind], render_accuracy_svg(data, kind)))
    return files


# ---------------------------------------------------------------- markdown blocks

def image_reference(images_dir, document, name):
    """The path of a chart as the document must write it: relative to the document's folder, with forward slashes."""
    return os.path.relpath((images_dir / name).resolve(), document.resolve().parent).replace(os.sep, "/")


def markdown_table(headers, rows, right_aligned):
    def cell(text):
        return str(text).replace("|", "\\|")
    lines = ["| " + " | ".join(headers) + " |"]
    lines.append("| " + " | ".join("---:" if right else ":---" for right in right_aligned) + " |")
    lines.extend("| " + " | ".join(cell(value) for value in row) + " |" for row in rows)
    return lines


TIMING_CAPTION = ("Source: `runs[].results[].timing` in `docs/data/statistics.json`: `medianMs`, `minMs`, `maxMs` and `runs` for "
                  "each mode, for every run that holds timing.")
ACCURACY_CAPTION = ("Source: `runs[-1].results[].accuracy` in `docs/data/statistics.json`: each count is the sum over the valid "
                    "samples of the latest run; the samples are in `samples`.")
HEADLINE_CAPTION = ("Source: `runs[-1].results[].accuracy` in `docs/data/statistics.json`, summed over the repositories of the "
                    "latest run.")
CORPUS_CAPTION = "Source: `repositories[]` in `docs/data/statistics.json`, which holds the pins of `fixtures.json`."


def timing_table_lines(data):
    projects = {name: repo["projectCount"] for name, repo in repository_index(data).items()}
    rows = []
    for run in data["runs"]:
        for result in sorted(run["results"], key=lambda r: r["name"]):
            if "timing" not in result:
                continue
            for mode in MODES:
                value = result["timing"][mode]
                rows.append((version_of(run), result["name"], projects[result["name"]], mode, format_ms(value["medianMs"]),
                             format_ms(value["minMs"]), format_ms(value["maxMs"]), value["runs"]))
    headers = ("Run", "Repository", "Projects", "Mode", "Median (ms)", "Min (ms)", "Max (ms)", "Runs")
    return [TIMING_CAPTION, ""] + markdown_table(headers, rows, (False, False, True, False, True, True, True, True))


def accuracy_table_lines(data):
    latest, _previous = run_pair(data)
    rows = []
    for result in sorted(latest["results"], key=lambda r: r["name"]):
        a = result["accuracy"]
        rows.append((result["name"], a["sampled"], a["validSamples"], a["groundTruthProjects"], a["foundProjects"],
                     a["missedProjects"], a["extraProjects"], a["platformExtraProjects"], a["scopeExtraProjects"],
                     format_percent(recall_of(a)), format_percent(complete_share_of(a)), a["explainedLevel1"],
                     a["explainedLevel2"], a["unexplainedMisses"]))
    headers = ("Repository", "Sampled", "Valid", "Ground truth", "Found", "Missed", "Error extra", "Platform extra",
               "Scope extra", "Recall", "Complete share", "Explained L1", "Explained L2", "Unexplained")
    return [ACCURACY_CAPTION, ""] + markdown_table(headers, rows, (False,) + (True,) * 8 + (True,) * 5)


def headline_rows(data):
    latest, _previous = run_pair(data)
    totals = pooled(latest)
    return [
        ("Repositories", len(latest["results"])),
        ("Valid samples", totals["validSamples"]),
        ("Ground-truth projects", totals["groundTruthProjects"]),
        ("Found", totals["foundProjects"]),
        ("Missed", totals["missedProjects"]),
        ("Recall (pooled)", format_percent(percent(totals["foundProjects"], totals["groundTruthProjects"]))),
        ("Share of complete filters", format_percent(percent(totals["completeFilters"], totals["validSamples"]))),
        ("Unexplained misses", totals["unexplainedMisses"]),
        ("Of which only level 3 would explain", totals["unexplainedRunLevelOnly"]),
    ]


def headline_table_lines(data):
    return [HEADLINE_CAPTION, ""] + markdown_table(("Measure", "Value"), headline_rows(data), (False, True))


def corpus_table_lines(data):
    rows = []
    for repo in data["repositories"]:
        repository = repo["url"].replace("https://github.com/", "")
        properties = ", ".join(f"{k}={v}" for k, v in sorted(repo["properties"].items())) or "none"
        rows.append((repo["name"], repository, repo["commit"][:10], repo["solution"], properties,
                     ", ".join(repo["purposes"]), repo["projectCount"], repo["note"]))
    headers = ("Name", "Repository", "Commit", "Solution", "Properties", "Purposes", "Projects", "Note")
    return [CORPUS_CAPTION, ""] + markdown_table(headers, rows, (False,) * 6 + (True, False))


def chart_alt_text(data, kind):
    latest, previous = run_pair(data)
    title = {"timing": "Median time per timed repository", "recall": "Recall per repository",
             "unexplained": "Unexplained misses per repository",
             "complete": "Share of complete filters per repository"}[kind]
    tail = f", previous run {version_of(previous)}" if previous is not None else ""
    return f"{title}, latest run {version_of(latest)}{tail}."


def readme_alt_text(data):
    latest, _previous = run_pair(data)
    rows = accuracy_rows(data, "recall")
    highest, lowest = rows[0], rows[-1]
    unexplained = pooled(latest)["unexplainedMisses"]
    return (f"Recall per repository in run {version_of(latest)}: highest recall {highest[0]} {format_percent(highest[1])}, "
            f"lowest recall {lowest[0]} {format_percent(lowest[1])}; {unexplained} unexplained misses in the run.")


def build_blocks(data, images_dir, document):
    """Returns the lines of every block name, for one document."""
    def image(kind, name):
        return [f"![{chart_alt_text(data, kind)}]({image_reference(images_dir, document, name)})"]
    return {
        "timing-chart": image("timing", "timing.svg"),
        "timing-table": timing_table_lines(data),
        "accuracy-recall-chart": image("recall", "accuracy-recall.svg"),
        "accuracy-unexplained-chart": image("unexplained", "accuracy-unexplained.svg"),
        "accuracy-complete-chart": image("complete", "accuracy-complete.svg"),
        "accuracy-table": accuracy_table_lines(data),
        "headline-table": headline_table_lines(data),
        "corpus-table": corpus_table_lines(data),
        "readme-chart": [f"![{readme_alt_text(data)}]({image_reference(images_dir, document, 'accuracy-recall.svg')})"],
        "readme-table": headline_table_lines(data),
    }


# ---------------------------------------------------------------- documents and the run

def scan_markers(lines, label, allowed):
    """Finds the marker pairs of one document. Returns (pairs, problems); pairs maps a name to its two line indexes."""
    pairs = {}
    problems = []
    seen = set()
    open_name = None
    open_index = None
    for index, line in enumerate(lines):
        match = MARKER_PATTERN.fullmatch(line.strip())
        if match is None:
            continue
        kind, name = match.groups()
        where = f"{label}:{index + 1}"
        if name not in BLOCK_NAMES:
            add_problem(problems, where, f"unknown statistics block {name!r}; the blocks are {', '.join(BLOCK_NAMES)}")
        elif name not in allowed:
            add_problem(problems, where, f"block {name!r} is not allowed in {label.split('/')[-1]}")
        elif kind == "begin":
            if open_name is not None:
                add_problem(problems, where, f"begin {name} while block {open_name} (line {open_index + 1}) is still open")
            elif name in seen:
                add_problem(problems, where, f"duplicate block {name!r}: it is already in this document")
            else:
                seen.add(name)
                open_name, open_index = name, index
        elif name != open_name:
            open_note = f" (block {open_name} is open)" if open_name is not None else ""
            add_problem(problems, where, f"end {name} does not close an open block{open_note}")
        else:
            pairs[name] = (open_index, index)
            open_name = None
    if open_name is not None:
        add_problem(problems, f"{label}:{open_index + 1}", f"begin {open_name} has no end marker")
    if not seen and not problems:
        add_problem(problems, label, "has no statistics block: the document must hold at least one marker pair")
    return pairs, problems


def replace_blocks(text, pairs, blocks):
    """Returns the text with the lines between each marker pair replaced. The marker lines and all other lines stay."""
    lines = text.split("\n")
    result = []
    position = 0
    for name, (begin, end) in sorted(pairs.items(), key=lambda item: item[1][0]):
        result.extend(lines[position:begin + 1])
        result.extend(blocks[name])
        position = end
    result.extend(lines[position:])
    return "\n".join(result)


def display_path(path):
    try:
        return path.resolve().relative_to(REPO_ROOT).as_posix()
    except ValueError:
        return path.as_posix()


def plan_document(path, data, images_dir):
    """Returns (new text, problems) for one document. Nothing is written here."""
    label = display_path(path)
    try:
        with open(path, encoding="utf-8", newline="") as handle:
            text = handle.read()
    except OSError as error:
        return None, [f"{label}: cannot be read ({error.strerror})"]
    allowed = BLOCKS_IN_README if path.name == "README.md" else BLOCKS_IN_BENCHMARKS
    pairs, problems = scan_markers(text.split("\n"), label, allowed)
    if problems:
        return None, problems
    return replace_blocks(text, pairs, build_blocks(data, images_dir, path)), []


def plan_run(data, documents, images_dir):
    """Returns (files, problems): each generated file as (path, text), and the reasons the run is refused."""
    files = chart_files(data, images_dir)
    problems = []
    for document in documents:
        text, document_problems = plan_document(document, data, images_dir)
        problems.extend(document_problems)
        if text is not None:
            files.append((document, text))
    return files, problems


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


def read_bytes_or_none(path):
    return path.read_bytes() if path.is_file() else None


def write_text_file(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)


def report_problems(problems, heading):
    print(f"error: {heading}", file=sys.stderr)
    for problem in problems:
        print(f"  {problem}", file=sys.stderr)


def report_missing_data(args):
    generated = [name for name in CHART_FILES if (args.images / name).is_file()]
    if not args.check:
        print(f"error: {DATA_LABEL} does not exist yet, so there is no measured data to render. Nothing was written.",
              file=sys.stderr)
        return EXIT_REFUSED
    if generated:
        print(f"error: {DATA_LABEL} does not exist yet, but {', '.join(generated)} exists in {display_path(args.images)}; "
              "a generated file cannot be checked without its data.", file=sys.stderr)
        return EXIT_REFUSED
    print(f"{DATA_LABEL} does not exist yet and no generated file exists: nothing to check.")
    return EXIT_OK


def report_differences(files):
    differing = [path for path, text in files if read_bytes_or_none(path) != text.encode("utf-8")]
    for path in differing:
        print(f"differs: {display_path(path)}")
    if differing:
        return EXIT_DIFFERS
    print("up to date: every generated file matches the data")
    return EXIT_OK


def main(argv):
    args = parse_arguments(argv)
    if not args.data.is_file():
        return report_missing_data(args)
    data, error = load_json_file(args.data, display_path(args.data))
    if error is not None:
        print(f"error: {error}", file=sys.stderr)
        return EXIT_REFUSED
    pins, error = load_json_file(args.fixtures, display_path(args.fixtures))
    if error is not None:
        print(f"error: {error}", file=sys.stderr)
        return EXIT_REFUSED
    problems = validate_statistics(data, pins)
    if problems:
        report_problems(problems, f"{DATA_LABEL} is refused; nothing was written:")
        return EXIT_REFUSED
    files, problems = plan_run(data, args.document, args.images)
    if problems:
        report_problems(problems, "a document is refused; nothing was written:")
        return EXIT_REFUSED
    if args.check:
        return report_differences(files)
    for path, text in files:
        write_text_file(path, text)
        print(f"wrote {display_path(path)}")
    return EXIT_OK


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
